using Event_Driven_Architecture.Domain.Messaging;
#if (SharedPackages)
using Vercuski.BuildingBlocks.AspNetCore.Correlation;
#else
using Event_Driven_Architecture.Infrastructure.Correlation;
#endif
using Event_Driven_Architecture.Infrastructure.Persistence;
using Wolverine;
using Wolverine.EntityFrameworkCore;

namespace Event_Driven_Architecture.Infrastructure.Messaging;

/// <summary>
/// Publishes events through the transactional outbox: they are saved with the <see cref="AppDbContext"/> changes
/// of the same scope, and sent after the commit.
/// </summary>
/// <param name="outbox">The outbox of the current scope.</param>
/// <param name="catalog">The events that may be published.</param>
/// <param name="correlation">The correlation ID to pass on.</param>
internal sealed class EventBus(IDbContextOutbox<AppDbContext> outbox, EventCatalog catalog, CorrelationIdAccessor correlation)
    : IEventPublisher, IUnitOfWork
{
    /// <inheritdoc />
    public async Task PublishAsync<TEvent>(TEvent message, CancellationToken cancellationToken = default)
        where TEvent : class
    {
        ArgumentNullException.ThrowIfNull(message);
        cancellationToken.ThrowIfCancellationRequested();

        // An event without a route would be dropped silently, so refuse it here.
        _ = catalog.GetName(typeof(TEvent));

        var options = new DeliveryOptions();
        if (correlation.CorrelationId.Length > 0)
        {
            options.CorrelationId = correlation.CorrelationId;
        }

        await outbox.PublishAsync(message, options);
    }

    /// <inheritdoc />
    public Task CommitAsync(CancellationToken cancellationToken = default)
    {
        return outbox.SaveChangesAndFlushMessagesAsync(cancellationToken);
    }
}
