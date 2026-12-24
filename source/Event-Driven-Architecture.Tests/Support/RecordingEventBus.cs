using Event_Driven_Architecture.Domain.Messaging;
using Event_Driven_Architecture.Infrastructure.Persistence;

namespace Event_Driven_Architecture.Tests.Support;

/// <summary>
/// Stands in for the event bus in unit tests: saves the changes and remembers the events, without a queue.
/// </summary>
internal sealed class RecordingEventBus(AppDbContext database) : IEventPublisher, IUnitOfWork
{
    private readonly List<object> _pending = [];

    /// <summary>Gets the events that were committed.</summary>
    public List<object> Committed { get; } = [];

    public Task PublishAsync<TEvent>(TEvent message, CancellationToken cancellationToken = default)
        where TEvent : class
    {
        _pending.Add(message);
        return Task.CompletedTask;
    }

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        await database.SaveChangesAsync(cancellationToken);
        Committed.AddRange(_pending);
        _pending.Clear();
    }
}
