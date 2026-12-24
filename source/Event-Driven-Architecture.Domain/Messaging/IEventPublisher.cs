namespace Event_Driven_Architecture.Domain.Messaging;

/// <summary>
/// Publishes events to every service that is interested in them, whichever queue provider is configured.
/// </summary>
public interface IEventPublisher
{
    /// <summary>
    /// Adds an event to the current unit of work. Nothing is sent until <see cref="IUnitOfWork.CommitAsync"/>
    /// succeeds, so an event never announces a change that was not saved.
    /// </summary>
    /// <typeparam name="TEvent">The event type. It must be in the service's event catalog.</typeparam>
    /// <param name="message">The event.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>A task that completes when the event has been added.</returns>
    /// <exception cref="InvalidOperationException">The event type is not in the event catalog.</exception>
    Task PublishAsync<TEvent>(TEvent message, CancellationToken cancellationToken = default)
        where TEvent : class;
}
