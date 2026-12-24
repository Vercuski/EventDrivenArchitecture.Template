using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EventDrivenArchitecture.Contracts.Inventory;
using EventDrivenArchitecture.Contracts.Orders;
using EventDrivenArchitecture.Infrastructure.Persistence;
using EventDrivenArchitecture.Tests.Support;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

namespace EventDrivenArchitecture.Tests.FlowTests;

/// <summary>
/// Follows an order through its events, over HTTP, a real database and a real queue. The same tests run on every
/// queue provider, which is the proof that they can be swapped. They need Docker.
/// </summary>
[TestFixture("RabbitMQ", Category = "RabbitMQ")]
[TestFixture("AzureServiceBus", Category = "AzureServiceBus")]
[Category("Docker")]
[Parallelizable(ParallelScope.Self)]
public sealed class OrderFlowTests(string provider)
{
    private const string OrderPlacedName = "orders.order-placed.v1";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private readonly TestBroker _broker = TestBroker.Create(provider);
    private ServiceFactory _service = null!;
    private HttpClient _client = null!;
    private string _database = null!;

    [OneTimeSetUp]
    public async Task StartAsync()
    {
        await Task.WhenAll(_sqlServer.StartAsync(), _broker.StartAsync());
        _database = new SqlConnectionStringBuilder(_sqlServer.GetConnectionString()) { InitialCatalog = "Orders" }.ConnectionString;
        await using (var context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(_database).Options))
        {
            await context.Database.EnsureCreatedAsync();
        }

        _service = new ServiceFactory(provider, _database, _broker);
        _client = _service.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        await _broker.TapAsync(OrderPlacedName);
    }

    [OneTimeTearDown]
    public async Task StopAsync()
    {
        _client?.Dispose();
        if (_service is not null)
        {
            await _service.DisposeAsync();
        }

        await _broker.DisposeAsync();
        await _sqlServer.DisposeAsync();
    }

    [SetUp]
    public void SetUp() => _service.Probe.FailuresPerOrder = 0;

    [Test]
    public async Task AnOrder_Should_BeConfirmedByItsEvents()
    {
        var order = await PlaceOrderAsync("flow-1");

        await WaitForStatusAsync(order, "Confirmed");
        var correlationIds = _service.Probe.CallsFor<OrderPlaced>(order)
            .Concat(_service.Probe.CallsFor<StockReserved>(order))
            .Select(call => call.CorrelationId);
        Assert.That(correlationIds, Is.EqualTo(new[] { "flow-1", "flow-1" }), "Both events should carry the request's correlation ID.");
    }

    [Test]
    public async Task ARepeatedMessage_Should_BeHandledOnce()
    {
        var order = await PlaceOrderAsync();
        await WaitForStatusAsync(order, "Confirmed");

        await _broker.RedeliverAsync(OrderPlacedName, order.ToString());

        // A later order overtakes nothing, so when it is done the repeated message has been received too.
        await WaitForStatusAsync(await PlaceOrderAsync(), "Confirmed");
        await Task.Delay(TimeSpan.FromSeconds(1));
        Assert.That(_service.Probe.CallsFor<OrderPlaced>(order), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task AFailingHandler_Should_BeRetried()
    {
        _service.Probe.FailuresPerOrder = 2;

        var order = await PlaceOrderAsync();

        await WaitForStatusAsync(order, "Confirmed");
        Assert.That(_service.Probe.CallsFor<OrderPlaced>(order), Has.Count.EqualTo(3));
    }

    [Test]
    public async Task AnEventThatKeepsFailing_Should_BeDeadLettered()
    {
        _service.Probe.FailuresPerOrder = int.MaxValue;

        var order = await PlaceOrderAsync();

        Assert.That(async () => await QueryAsync("SELECT COUNT(*) FROM messaging.wolverine_dead_letters"), Is.EqualTo(1).After((int)Patience.TotalMilliseconds, 250));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(_service.Probe.CallsFor<OrderPlaced>(order), Has.Count.EqualTo(4), "One attempt and three retries.");
            Assert.That(await GetStatusAsync(order), Is.EqualTo("Placed"));
        }

        // Once the cause is fixed, a dead letter can be handled again.
        _service.Probe.FailuresPerOrder = 0;
        _service.Probe.Reset();
        await QueryAsync("UPDATE messaging.wolverine_dead_letters SET replayable = 1; SELECT 0");
        await WaitForStatusAsync(order, "Confirmed");
    }

    [Test]
    public async Task AnOutageOfTheQueue_Should_OnlyDelayTheEvents()
    {
        Assert.That(await GetHealthAsync(), Is.EqualTo((HttpStatusCode.OK, "Healthy")));

        await _broker.StopAsync();
        var order = await PlaceOrderAsync();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(await GetStatusAsync(order), Is.EqualTo("Placed"));
            Assert.That(await GetHealthAsync(), Is.EqualTo((HttpStatusCode.OK, "Degraded")));
        }

        await _broker.StartAsync();
        await WaitForStatusAsync(order, "Confirmed", TimeSpan.FromSeconds(90));
    }

    private async Task<Guid> PlaceOrderAsync(string? correlationId = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/orders") { Content = JsonContent.Create(new { sku = "SKU-1", quantity = 2 }) };
        if (correlationId is not null)
        {
            request.Headers.Add("X-Correlation-Id", correlationId);
        }

        using var response = await _client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private async Task<string?> GetStatusAsync(Guid order)
    {
        return (await _client.GetFromJsonAsync<JsonElement>($"/orders/{order}")).GetProperty("status").GetString();
    }

    private async Task WaitForStatusAsync(Guid order, string status, TimeSpan? patience = null)
    {
        var deadline = DateTime.UtcNow + (patience ?? Patience);
        while (await GetStatusAsync(order) != status)
        {
            Assert.That(DateTime.UtcNow, Is.LessThan(deadline), $"Order {order} did not become {status} in time.");
            await Task.Delay(100);
        }
    }

    private async Task<(HttpStatusCode Code, string? Status)> GetHealthAsync()
    {
        using var response = await _client.GetAsync("/health");
        return (response.StatusCode, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
    }

    private async Task<int> QueryAsync(string sql)
    {
        await using var connection = new SqlConnection(_database);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        return (int)(await command.ExecuteScalarAsync())!;
    }
}
