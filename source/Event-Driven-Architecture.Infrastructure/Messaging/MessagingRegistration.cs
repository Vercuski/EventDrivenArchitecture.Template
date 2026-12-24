using System.Reflection;
using Event_Driven_Architecture.Domain.Messaging;
using Event_Driven_Architecture.Infrastructure.Persistence;
using JasperFx;
using JasperFx.CodeGeneration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace Event_Driven_Architecture.Infrastructure.Messaging;

/// <summary>
/// Registers the database, the outbox and the queue.
/// </summary>
internal static class MessagingRegistration
{
    /// <summary>The name of the database's connection string.</summary>
    public const string DatabaseConnectionStringName = "Database";

    /// <summary>
    /// Registers <see cref="AppDbContext"/>, <see cref="IEventPublisher"/>, <see cref="IUnitOfWork"/> and every
    /// <see cref="IEventHandler{TEvent}"/> in an assembly, and connects them to the configured queue provider.
    /// </summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="catalog">The events the service publishes or handles.</param>
    /// <param name="handlerAssembly">The assembly that holds the event handlers.</param>
    /// <exception cref="InvalidOperationException">
    /// A setting is missing, a handled event is not in the catalog, or an event has more than one handler.
    /// </exception>
    public static void AddMessaging(this IHostApplicationBuilder builder, EventCatalog catalog, Assembly handlerAssembly)
    {
        var settings = builder.Configuration.GetSection(MessagingOptions.SectionName).Get<MessagingOptions>() ?? new MessagingOptions();
        System.ComponentModel.DataAnnotations.Validator.ValidateObject(settings, new(settings), validateAllProperties: true);

        var database = GetConnectionString(builder.Configuration, DatabaseConnectionStringName);
        var provider = QueueProviders.Get(settings.Provider);
        var handlers = FindHandlers(handlerAssembly);
        var topology = new QueueTopology(
            GetConnectionString(builder.Configuration, MessagingOptions.ConnectionStringName),
            builder.Configuration.GetConnectionString(MessagingOptions.ManagementConnectionStringName),
            settings.ServiceName,
            settings.AutoProvision,
            [.. catalog.Events.Select(entry => new EventRoute(entry.Key, entry.Value))],
            [.. handlers.Keys.Select(eventType => new EventRoute(eventType, catalog.GetName(eventType)))]);

        builder.Services.AddSingleton(catalog);
        builder.Services.AddSingleton(provider);
        builder.Services.AddSingleton(topology);
        builder.Services.AddDbContextWithWolverineIntegration<AppDbContext>(
            options => options.UseDatabase(database), DatabaseEngine.GetMessagingSchema(database));
        builder.Services.AddScoped<EventBus>();
        builder.Services.AddScoped<IEventPublisher>(services => services.GetRequiredService<EventBus>());
        builder.Services.AddScoped<IUnitOfWork>(services => services.GetRequiredService<EventBus>());
        foreach (var (eventType, handlerType) in handlers)
        {
            builder.Services.AddScoped(typeof(IEventHandler<>).MakeGenericType(eventType), handlerType);
        }

        builder.UseWolverine(options =>
        {
            options.ServiceName = settings.ServiceName;
            options.ApplicationAssembly = handlerAssembly;

            // EventDispatcher is ordinary code, so Wolverine has nothing to generate and needs no compiler at run time.
            options.CodeGeneration.TypeLoadMode = TypeLoadMode.Static;

            // The outbox and inbox. Every event is saved before it is sent, and again before it is handled.
            options.PersistMessages(database);
            options.UseEntityFrameworkCoreTransactions();
            options.Policies.UseDurableOutboxOnAllSendingEndpoints();
            options.Policies.UseDurableInboxOnAllListeners();
            options.AutoBuildMessageStorageOnStartup = settings.AutoProvision ? AutoCreate.CreateOrUpdate : AutoCreate.None;

            // A trace of this background check every few seconds would hide the events.
            options.Durability.NodeAssignmentHealthCheckTracingEnabled = false;

            // Events always go through the queue, also when this service handles them itself.
            options.Policies.DisableConventionalLocalRouting();
            options.Discovery.DisableConventionalDiscovery();
            foreach (var (eventType, name) in topology.Published)
            {
                options.RegisterMessageType(eventType, name);

                // Dead letters are stored under the type's full name, and are looked up by it when they are replayed.
                options.RegisterMessageType(eventType, eventType.FullName!);
            }

            foreach (var eventType in handlers.Keys)
            {
                var dispatcher = Activator.CreateInstance(typeof(EventDispatcher<>).MakeGenericType(eventType))!;
                options.AddMessageHandler(eventType, (IMessageHandler)dispatcher);
            }

            if (settings.RetryDelays.Count > 0)
            {
                options.OnAnyException().RetryWithCooldown([.. settings.RetryDelays]).Then.MoveToErrorQueue();
            }

            provider.Configure(options, topology);
        });
    }

    /// <summary>
    /// Finds the event handlers in an assembly.
    /// </summary>
    /// <param name="assembly">The assembly to search.</param>
    /// <returns>The handler type of each event type.</returns>
    /// <exception cref="InvalidOperationException">An event has more than one handler.</exception>
    internal static IReadOnlyDictionary<Type, Type> FindHandlers(Assembly assembly)
    {
        var pairs =
            from type in assembly.GetTypes()
            where type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
            from contract in type.GetInterfaces()
            where contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IEventHandler<>)
            select (Event: contract.GetGenericArguments()[0], Handler: type);

        var handlers = new Dictionary<Type, Type>();
        foreach (var (eventType, handlerType) in pairs)
        {
            if (!handlers.TryAdd(eventType, handlerType))
            {
                // They would share one queue, so a failure in one would rerun both.
                throw new InvalidOperationException(
                    $"{eventType.Name} has two handlers, {handlers[eventType].FullName} and {handlerType.FullName}. "
                    + "A service handles an event once: publish a further event for the second reaction.");
            }
        }

        return handlers;
    }

    private static string GetConnectionString(IConfiguration configuration, string name)
    {
        var value = configuration.GetConnectionString(name);
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"The connection string '{name}' is missing. Set ConnectionStrings:{name}.")
            : value;
    }
}
