using RabbitMQ.Client;
using Wolverine;
using Wolverine.RabbitMQ;

namespace Event_Driven_Architecture.Infrastructure.Messaging.Providers;

/// <summary>
/// RabbitMQ. Each event has a fanout exchange with the event's name, and each service that handles it has a
/// durable queue named <c>service.event</c> bound to that exchange.
/// </summary>
/// <remarks>The connection string is an AMQP URI, such as <c>amqp://user:password@localhost:5672</c>.</remarks>
public sealed class RabbitMqQueueProvider : IQueueProvider
{
    /// <inheritdoc />
    public string Name => "RabbitMQ";

    /// <inheritdoc />
    public void Configure(WolverineOptions options, QueueTopology topology)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(topology);

        // Dead letters go to the service's database instead, the same place for every provider.
        // Events get no replies, so there is no need for a reply queue either.
        var broker = options.UseRabbitMq(new Uri(topology.ConnectionString))
            .DisableDeadLetterQueueing()
            .DisableSystemRequestReplyQueueDeclaration();
        if (topology.AutoProvision)
        {
            broker.AutoProvision();
        }

        foreach (var (eventType, name) in topology.Published)
        {
            options.PublishMessage(eventType)
                .ToRabbitExchange(name)
                .CustomizeOutgoing(envelope => envelope.MessageType = name);
        }

        foreach (var (_, name) in topology.Subscribed)
        {
            options.ListenToRabbitQueue($"{topology.ServiceName}.{name}", queue => queue.BindExchange(name));
        }
    }

    /// <inheritdoc />
    public async Task CheckConnectionAsync(QueueTopology topology, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(topology);

        var factory = new ConnectionFactory { Uri = new Uri(topology.ConnectionString) };
        await using var connection = await factory.CreateConnectionAsync(cancellationToken);
    }
}
