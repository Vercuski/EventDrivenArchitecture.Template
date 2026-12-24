using Event_Driven_Architecture.Infrastructure.Persistence;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Event_Driven_Architecture.Infrastructure.HealthChecks;

/// <summary>
/// Reports whether the database answers. Without it the service can neither serve requests nor accept events,
/// so it is <see cref="HealthStatus.Unhealthy"/>.
/// </summary>
/// <param name="database">The service's database.</param>
internal sealed class DatabaseHealthCheck(AppDbContext database) : IHealthCheck
{
    /// <inheritdoc />
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        // Stop waiting when the token is cancelled, because drivers do not always honour it while connecting.
        return await database.Database.CanConnectAsync(cancellationToken).WaitAsync(cancellationToken)
            ? HealthCheckResult.Healthy("The database is reachable.")
            : new HealthCheckResult(context.Registration.FailureStatus, "The database is not reachable.");
    }
}
