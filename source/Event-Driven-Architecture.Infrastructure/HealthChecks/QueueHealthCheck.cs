using Event_Driven_Architecture.Infrastructure.Messaging;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace Event_Driven_Architecture.Infrastructure.HealthChecks;

/// <summary>
/// Reports whether the queue answers. Losing it is only <see cref="HealthStatus.Degraded"/>, which still answers
/// <c>200</c>: the service keeps accepting work, and the outbox sends its events when the queue is back.
/// </summary>
/// <param name="provider">The configured queue provider.</param>
/// <param name="topology">The connection and the events.</param>
/// <param name="logger">Records the connection error, which is not returned because it can reveal server names.</param>
internal sealed class QueueHealthCheck(IQueueProvider provider, QueueTopology topology, ILogger<QueueHealthCheck> logger) : IHealthCheck
{
    /// <summary>How long to wait for the queue. Shorter than the registration's timeout, which would report unhealthy.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    /// <inheritdoc />
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var data = new Dictionary<string, object> { ["provider"] = provider.Name };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            await provider.CheckConnectionAsync(topology, timeout.Token).WaitAsync(timeout.Token);
            return HealthCheckResult.Healthy("The queue is reachable.", data);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Health check could not reach the {Provider} queue.", provider.Name);
            return HealthCheckResult.Degraded("The queue is not reachable. Events are kept until it is back.", data: data);
        }
    }
}
