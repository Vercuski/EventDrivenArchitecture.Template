using Event_Driven_Architecture.Infrastructure.Messaging.Providers;

namespace Event_Driven_Architecture.Infrastructure.Messaging;

/// <summary>
/// The queue providers this service can be configured with.
/// </summary>
public static class QueueProviders
{
    /// <summary>Gets the available providers. Add your own here.</summary>
    public static IReadOnlyList<IQueueProvider> All { get; } = [new RabbitMqQueueProvider(), new AzureServiceBusQueueProvider()];

    /// <summary>
    /// Gets a provider by name.
    /// </summary>
    /// <param name="name">The value of <c>Messaging:Provider</c>.</param>
    /// <returns>The provider.</returns>
    /// <exception cref="NotSupportedException">There is no such provider. The message lists those there are.</exception>
    public static IQueueProvider Get(string name)
    {
        return All.FirstOrDefault(provider => provider.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new NotSupportedException(
                $"Queue provider '{name}' is not supported. Set Messaging:Provider to one of: {string.Join(", ", All.Select(provider => provider.Name))}.");
    }
}
