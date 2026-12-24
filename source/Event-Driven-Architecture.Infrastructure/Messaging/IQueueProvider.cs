using Wolverine;

namespace Event_Driven_Architecture.Infrastructure.Messaging;

/// <summary>
/// Isolates what is specific to one message broker. To support another broker, implement this interface and add
/// the class to <see cref="QueueProviders.All"/>.
/// </summary>
public interface IQueueProvider
{
    /// <summary>
    /// Gets the name that selects this provider in <c>Messaging:Provider</c>, matched case-insensitively.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Connects to the broker and routes the topology's events: each published event to its own topic or
    /// exchange, and each subscribed event to a queue that belongs to this service.
    /// </summary>
    /// <param name="options">The messaging options to add the broker to.</param>
    /// <param name="topology">The events to route, and the names to use.</param>
    void Configure(WolverineOptions options, QueueTopology topology);

    /// <summary>
    /// Connects to the broker, for the health check. Throws when it cannot be reached.
    /// </summary>
    /// <param name="topology">The connection and the events.</param>
    /// <param name="cancellationToken">A token that cancels the attempt.</param>
    /// <returns>A task that completes when the broker has answered.</returns>
    Task CheckConnectionAsync(QueueTopology topology, CancellationToken cancellationToken);
}
