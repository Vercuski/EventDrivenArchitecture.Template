using Azure.Messaging.ServiceBus;
using Wolverine;
using Wolverine.AzureServiceBus;

namespace Event_Driven_Architecture.Infrastructure.Messaging.Providers;

/// <summary>
/// Azure Service Bus. Each event has a topic with the event's name, and each service that handles it has a
/// subscription on that topic, named after the service.
/// </summary>
/// <remarks>
/// Topics need the Standard or Premium tier. With <c>Messaging:AutoProvision</c>, the connection string needs
/// Manage rights; without it, Send and Listen are enough.
/// </remarks>
public sealed class AzureServiceBusQueueProvider : IQueueProvider
{

    /// <inheritdoc />
    public string Name => "AzureServiceBus";

    /// <inheritdoc />
    public void Configure(WolverineOptions options, QueueTopology topology)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(topology);

        // The local emulator answers management requests on another port than messages.
        var broker = topology.ManagementConnectionString is { Length: > 0 } management
            ? options.UseAzureServiceBusEmulator(topology.ConnectionString, management)
            : options.UseAzureServiceBus(topology.ConnectionString);
        broker.SystemQueuesAreEnabled(false);
        if (topology.AutoProvision)
        {
            broker.AutoProvision();
        }

        foreach (var (eventType, name) in topology.Published)
        {
            options.PublishMessage(eventType)
                .ToAzureServiceBusTopic(name)
                .CustomizeOutgoing(envelope => envelope.MessageType = name);
        }

        foreach (var (_, name) in topology.Subscribed)
        {
            options.ListenToAzureServiceBusSubscription(topology.ServiceName).FromTopic(name);
        }
    }

    /// <inheritdoc />
    public async Task CheckConnectionAsync(QueueTopology topology, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(topology);
        if (topology.Published.Count == 0)
        {
            return;
        }

        // Creating a batch opens the connection to a topic without sending anything, and needs only Send rights.
        await using var client = new ServiceBusClient(topology.ConnectionString);
        await using var sender = client.CreateSender(topology.Published[0].Name);
        using var batch = await sender.CreateMessageBatchAsync(cancellationToken);
    }
}
