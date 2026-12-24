namespace Event_Driven_Architecture.Infrastructure.Messaging;

/// <summary>
/// What a queue provider has to connect: the broker, this service, and its events.
/// </summary>
/// <param name="ConnectionString">The broker's connection string.</param>
/// <param name="ManagementConnectionString">
/// The connection string for creating queues, where the broker has a separate one; otherwise <see langword="null"/>.
/// Only the Azure Service Bus emulator needs it.
/// </param>
/// <param name="ServiceName">The name of this service.</param>
/// <param name="AutoProvision">Whether to create missing queues, topics and exchanges.</param>
/// <param name="Published">Every event the service can publish.</param>
/// <param name="Subscribed">The events the service has a handler for.</param>
public sealed record QueueTopology(
    string ConnectionString,
    string? ManagementConnectionString,
    string ServiceName,
    bool AutoProvision,
    IReadOnlyList<EventRoute> Published,
    IReadOnlyList<EventRoute> Subscribed);

/// <summary>
/// An event type and its name on the queue.
/// </summary>
/// <param name="EventType">The .NET type.</param>
/// <param name="Name">The name, such as <c>orders.order-placed.v1</c>.</param>
public sealed record EventRoute(Type EventType, string Name);
