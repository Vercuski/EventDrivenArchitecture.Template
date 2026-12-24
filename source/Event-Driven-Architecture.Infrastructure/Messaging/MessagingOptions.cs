using System.ComponentModel.DataAnnotations;

namespace Event_Driven_Architecture.Infrastructure.Messaging;

/// <summary>
/// The <c>Messaging</c> configuration section. The queue's connection string is <c>ConnectionStrings:Queue</c>.
/// </summary>
public sealed class MessagingOptions
{
    /// <summary>The name of the configuration section.</summary>
    public const string SectionName = "Messaging";

    /// <summary>The name of the queue's connection string.</summary>
    public const string ConnectionStringName = "Queue";

    /// <summary>The name of the optional connection string for creating queues; see <see cref="QueueTopology"/>.</summary>
    public const string ManagementConnectionStringName = "QueueManagement";

    /// <summary>Gets the name of the queue provider, such as <c>RabbitMQ</c>.</summary>
    [Required]
    public string Provider { get; init; } = string.Empty;

    /// <summary>
    /// Gets the name of this service. It is part of its queue names, so that each service gets its own copy of an
    /// event. Instances of the same service share the name, and with it the work.
    /// </summary>
    [Required]
    [RegularExpression("^[A-Za-z0-9][A-Za-z0-9._-]{0,48}[A-Za-z0-9]$", ErrorMessage = "Messaging:ServiceName must be 2 to 50 letters, digits, dots, hyphens or underscores.")]
    public string ServiceName { get; init; } = string.Empty;

    /// <summary>
    /// Gets a value indicating whether the service creates its queues and its outbox tables when it starts. Turn
    /// it off where they are created by other means, or where the service may not create them.
    /// </summary>
    public bool AutoProvision { get; init; } = true;

    /// <summary>
    /// Gets the waits before each retry of an event whose handler failed. After the last one it is dead-lettered.
    /// </summary>
    public IReadOnlyList<TimeSpan> RetryDelays { get; init; } = [];
}
