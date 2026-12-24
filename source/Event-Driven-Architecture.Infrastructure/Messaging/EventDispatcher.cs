using Event_Driven_Architecture.Domain.Messaging;
#if (SharedPackages)
using Vercuski.BuildingBlocks.AspNetCore.Correlation;
#else
using Event_Driven_Architecture.Infrastructure.Correlation;
#endif
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wolverine.Runtime;
using Wolverine.Runtime.Handlers;

namespace Event_Driven_Architecture.Infrastructure.Messaging;

/// <summary>
/// Connects Wolverine to the service's own <see cref="IEventHandler{TEvent}"/>: runs the handler in a new
/// scope, with the correlation ID of the request that started the workflow.
/// </summary>
/// <remarks>
/// Registering this object directly, rather than letting Wolverine discover handlers, keeps Wolverine out of the
/// slices and avoids its generated code, which would need an extra build step in production.
/// </remarks>
/// <typeparam name="TEvent">The event type.</typeparam>
internal sealed class EventDispatcher<TEvent> : MessageHandler<TEvent>
    where TEvent : class
{
    /// <inheritdoc />
    protected override async Task HandleAsync(TEvent message, MessageContext context, CancellationToken cancellation)
    {
        await using var scope = context.Runtime.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var correlationId = string.IsNullOrEmpty(context.CorrelationId) ? Guid.NewGuid().ToString() : context.CorrelationId;

        services.GetRequiredService<CorrelationIdAccessor>().Set(correlationId);
        using (services.GetRequiredService<ILogger<EventDispatcher<TEvent>>>().BeginScope("CorrelationId:{CorrelationId}", correlationId))
        {
            await services.GetRequiredService<IEventHandler<TEvent>>().HandleAsync(message, cancellation);
        }
    }
}
