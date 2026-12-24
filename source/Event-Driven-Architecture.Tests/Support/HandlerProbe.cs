using System.Collections.Concurrent;
using Event_Driven_Architecture.Domain.Messaging;
#if (SharedPackages)
using Vercuski.BuildingBlocks.AspNetCore.Correlation;
#else
using Event_Driven_Architecture.Infrastructure.Correlation;
#endif

namespace Event_Driven_Architecture.Tests.Support;

/// <summary>
/// Watches the event handlers of a running service, and makes them fail on demand.
/// </summary>
internal sealed class HandlerProbe
{
    private readonly ConcurrentDictionary<(Type Event, Guid Order), int> _failuresLeft = new();
    private readonly ConcurrentQueue<Call> _calls = new();

    /// <summary>One run of a handler.</summary>
    public sealed record Call(Type Event, Guid Order, string CorrelationId);

    /// <summary>Gets every run so far for an order.</summary>
    public IReadOnlyList<Call> CallsFor<TEvent>(Guid order)
    {
        return [.. _calls.Where(call => call.Event == typeof(TEvent) && call.Order == order)];
    }

    /// <summary>Gets or sets how many times each handler fails for an order it has not seen before.</summary>
    public int FailuresPerOrder { get; set; }

    /// <summary>Forgets the failures that are still to come.</summary>
    public void Reset() => _failuresLeft.Clear();

    internal void Record(Type eventType, Guid order, string correlationId)
    {
        _calls.Enqueue(new Call(eventType, order, correlationId));
    }

    internal bool ShouldFail(Type eventType, Guid order)
    {
        return _failuresLeft.AddOrUpdate((eventType, order), _ => FailuresPerOrder - 1, (_, left) => left - 1) >= 0;
    }
}

/// <summary>Wraps an event handler with the <see cref="HandlerProbe"/>.</summary>
internal sealed class ProbedHandler<TEvent>(IEventHandler<TEvent> inner, HandlerProbe probe, CorrelationIdAccessor correlation, Func<TEvent, Guid> order)
    : IEventHandler<TEvent>
    where TEvent : class
{
    public async Task HandleAsync(TEvent message, CancellationToken cancellationToken)
    {
        probe.Record(typeof(TEvent), order(message), correlation.CorrelationId);
        if (probe.ShouldFail(typeof(TEvent), order(message)))
        {
            throw new InvalidOperationException("This failure was requested by a test.");
        }

        await inner.HandleAsync(message, cancellationToken);
    }
}
