using System.Text;
using RabbitMQ.Client;
using Testcontainers.RabbitMq;

namespace Event_Driven_Architecture.Tests.Support;

/// <summary>RabbitMQ in a container.</summary>
internal sealed class RabbitMqTestBroker : TestBroker
{
    private const string TapQueue = "test-tap";

    private readonly RabbitMqContainer _container = new RabbitMqBuilder("rabbitmq:4-alpine")
        .WithPortBinding(GetFreePort(), RabbitMqBuilder.RabbitMqPort)
        .Build();

    public override string ConnectionString => _container.GetConnectionString();

    public override Task StartAsync() => _container.StartAsync();

    public override Task StopAsync() => _container.StopAsync();

    public override async Task TapAsync(string eventName)
    {
        await using var connection = await ConnectAsync();
        await using var channel = await connection.CreateChannelAsync();
        await channel.QueueDeclareAsync(TapQueue, durable: true, exclusive: false, autoDelete: false);
        await channel.QueueBindAsync(TapQueue, eventName, routingKey: string.Empty);
    }

    public override async Task RedeliverAsync(string eventName, string bodyContains)
    {
        await using var connection = await ConnectAsync();
        await using var channel = await connection.CreateChannelAsync();
        while (await channel.BasicGetAsync(TapQueue, autoAck: true) is { } message)
        {
            if (Encoding.UTF8.GetString(message.Body.Span).Contains(bodyContains, StringComparison.Ordinal))
            {
                await channel.BasicPublishAsync(eventName, string.Empty, mandatory: false, new BasicProperties(message.BasicProperties), message.Body);
                return;
            }
        }

        Assert.Fail($"No {eventName} message contains '{bodyContains}'.");
    }

    public override ValueTask DisposeAsync() => _container.DisposeAsync();

    private Task<IConnection> ConnectAsync()
    {
        return new ConnectionFactory { Uri = new Uri(ConnectionString) }.CreateConnectionAsync();
    }
}
