using Event_Driven_Architecture.Api.Features.Inventory;
using Event_Driven_Architecture.Api.Features.Orders;
using Event_Driven_Architecture.Contracts.Inventory;
using Event_Driven_Architecture.Contracts.Orders;
using Event_Driven_Architecture.Domain.Entities;
using Event_Driven_Architecture.Tests.Support;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging.Abstractions;

namespace Event_Driven_Architecture.Tests.UnitTests;

/// <summary>Handlers are plain classes, so they are tested without a queue.</summary>
[TestFixture]
public class SliceHandlerTests
{
    private SqliteDatabase _database = null!;

    [SetUp]
    public void SetUp() => _database = new SqliteDatabase();

    [TearDown]
    public void TearDown() => _database.Dispose();

    [Test]
    public async Task PlaceOrder_Should_SaveTheOrderAndPublishTheEvent()
    {
        await using var context = _database.CreateContext();
        var bus = new RecordingEventBus(context);

        var result = await new PlaceOrder.Handler(context, bus, bus, TimeProvider.System).Handle(new("SKU-1", 2), CancellationToken.None);

        await using var check = _database.CreateContext();
        var order = check.Orders.Single();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.Location, Is.EqualTo($"/orders/{order.Id}"));
            Assert.That(order.Status, Is.EqualTo(OrderStatus.Placed));
            Assert.That(bus.Committed, Is.EqualTo(new[] { new OrderPlaced(order.Id, "SKU-1", 2, order.PlacedAt) }));
        }
    }

    [Test]
    public async Task ReserveStock_Should_DoNothingTheSecondTime()
    {
        var message = new OrderPlaced(Guid.NewGuid(), "SKU-1", 2, DateTimeOffset.UtcNow);
        var published = new List<object>();

        for (var run = 0; run < 2; run++)
        {
            await using var context = _database.CreateContext();
            var bus = new RecordingEventBus(context);
            await new ReserveStock.Handler(context, bus, bus).HandleAsync(message, CancellationToken.None);
            published.AddRange(bus.Committed);
        }

        await using var check = _database.CreateContext();
        var reservation = check.StockReservations.Single();
        Assert.That(published, Is.EqualTo(new[] { new StockReserved(message.OrderId, reservation.Id) }));
    }

    [Test]
    public async Task ConfirmOrder_Should_ConfirmTheOrder()
    {
        var order = Order.Place("SKU-1", 2, DateTimeOffset.UtcNow);
        await using (var arrange = _database.CreateContext())
        {
            arrange.Orders.Add(order);
            await arrange.SaveChangesAsync();
        }

        await using var context = _database.CreateContext();
        await ConfirmHandler(context).HandleAsync(new(order.Id, Guid.NewGuid()), CancellationToken.None);

        await using var check = _database.CreateContext();
        Assert.That(check.Orders.Single().Status, Is.EqualTo(OrderStatus.Confirmed));
    }

    [Test]
    public async Task ConfirmOrder_Should_IgnoreAnUnknownOrder()
    {
        await using var context = _database.CreateContext();

        Assert.That(
            async () => await ConfirmHandler(context).HandleAsync(new(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None),
            Throws.Nothing);
    }

    [Test]
    public async Task GetOrder_Should_AnswerNotFound_ForAnUnknownOrder()
    {
        await using var context = _database.CreateContext();

        var result = await new GetOrder.Handler(context).Handle(Guid.NewGuid(), CancellationToken.None);

        Assert.That(result.Result, Is.InstanceOf<NotFound<Microsoft.AspNetCore.Mvc.ProblemDetails>>());
    }

    private static ConfirmOrder.Handler ConfirmHandler(Infrastructure.Persistence.AppDbContext context)
    {
        return new ConfirmOrder.Handler(context, new RecordingEventBus(context), NullLogger<ConfirmOrder.Handler>.Instance);
    }
}
