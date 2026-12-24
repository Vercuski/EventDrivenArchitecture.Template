using Event_Driven_Architecture.Contracts.Inventory;
using Event_Driven_Architecture.Contracts.Orders;
using Event_Driven_Architecture.Domain.Messaging;
#if (SharedPackages)
using Vercuski.BuildingBlocks.AspNetCore.Correlation;
#else
using Event_Driven_Architecture.Infrastructure.Correlation;
#endif
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Event_Driven_Architecture.Tests.Support;

/// <summary>
/// Runs the real service, in the Production environment, against a real database and queue.
/// </summary>
internal sealed class ServiceFactory(string provider, string database, TestBroker broker) : WebApplicationFactory<Program>
{
    /// <summary>Gets the watcher of the event handlers.</summary>
    public HandlerProbe Probe { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("ConnectionStrings:Database", database);
        builder.UseSetting("ConnectionStrings:Queue", broker.ConnectionString);
        builder.UseSetting("ConnectionStrings:QueueManagement", broker.ManagementConnectionString);
        builder.UseSetting("Messaging:Provider", provider);
        builder.UseSetting("Messaging:RetryDelays:0", "00:00:00.100");
        builder.UseSetting("Messaging:RetryDelays:1", "00:00:00.200");
        builder.UseSetting("Messaging:RetryDelays:2", "00:00:00.300");
        builder.ConfigureTestServices(services =>
        {
            AddProbe<OrderPlaced>(services, message => message.OrderId);
            AddProbe<StockReserved>(services, message => message.OrderId);
        });
    }

    private void AddProbe<TEvent>(IServiceCollection services, Func<TEvent, Guid> order)
        where TEvent : class
    {
        var handlerType = services.Single(service => service.ServiceType == typeof(IEventHandler<TEvent>)).ImplementationType!;
        services.AddScoped<IEventHandler<TEvent>>(provider => new ProbedHandler<TEvent>(
            (IEventHandler<TEvent>)ActivatorUtilities.CreateInstance(provider, handlerType),
            Probe,
            provider.GetRequiredService<CorrelationIdAccessor>(),
            order));
    }
}
