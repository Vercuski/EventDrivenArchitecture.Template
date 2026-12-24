namespace Event_Driven_Architecture.Domain.Messaging;

/// <summary>
/// Commits the changes made by one endpoint or event handler.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Saves the data changes and the published events in one database transaction, then starts sending the
    /// events. If the queue is unreachable, the events stay in the database and are sent when it is back.
    /// </summary>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>A task that completes when the transaction has been committed.</returns>
    Task CommitAsync(CancellationToken cancellationToken = default);
}
