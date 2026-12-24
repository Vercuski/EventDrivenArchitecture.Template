namespace Event_Driven_Architecture.Domain.Messaging;

/// <summary>
/// Reacts to one type of event. Implementations are found automatically, and the service subscribes to
/// every event that has a handler.
/// </summary>
/// <remarks>
/// <para>
/// Delivery is at least once and in no particular order. A repeated message is dropped by its ID, but a crash
/// at the wrong moment can still run a handler again, so running it twice must have the same result as once.
/// </para>
/// <para>
/// An exception makes the event be retried, and then moved to the dead letters. Nothing the handler did is
/// saved unless it reached <see cref="IUnitOfWork.CommitAsync"/>.
/// </para>
/// </remarks>
/// <typeparam name="TEvent">The event type.</typeparam>
public interface IEventHandler<in TEvent>
    where TEvent : class
{
    /// <summary>
    /// Handles one event.
    /// </summary>
    /// <param name="message">The event.</param>
    /// <param name="cancellationToken">Cancelled when the service shuts down or handling times out.</param>
    /// <returns>A task that completes when the event has been handled.</returns>
    Task HandleAsync(TEvent message, CancellationToken cancellationToken);
}
