using System.Text.RegularExpressions;

namespace Event_Driven_Architecture.Infrastructure.Messaging;

/// <summary>
/// The events this service publishes or handles, each with the stable name it has on the queue. The name, not
/// the .NET type, is the contract: a type can be renamed or copied to another service without breaking anyone.
/// </summary>
public sealed partial class EventCatalog
{
    private readonly Dictionary<Type, string> _names = [];

    /// <summary>Gets every event type and its name.</summary>
    public IReadOnlyDictionary<Type, string> Events => _names;

    /// <summary>
    /// Adds an event.
    /// </summary>
    /// <typeparam name="TEvent">The event type.</typeparam>
    /// <param name="name">
    /// The name, as <c>area.event-name.v1</c>: lower-case letters, digits and hyphens, ending in a version.
    /// </param>
    /// <returns>This catalog, for chaining.</returns>
    /// <exception cref="ArgumentException">The name is not valid, or the type or the name was already added.</exception>
    public EventCatalog Add<TEvent>(string name)
        where TEvent : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!NamePattern().IsMatch(name))
        {
            throw new ArgumentException($"'{name}' is not a valid event name. Use the form area.event-name.v1.", nameof(name));
        }

        if (_names.ContainsValue(name))
        {
            throw new ArgumentException($"The event name '{name}' is already used by another event.", nameof(name));
        }

        if (!_names.TryAdd(typeof(TEvent), name))
        {
            throw new ArgumentException($"{typeof(TEvent).Name} is already in the event catalog.");
        }

        return this;
    }

    /// <summary>
    /// Gets the name of an event type.
    /// </summary>
    /// <param name="eventType">The event type.</param>
    /// <returns>The name.</returns>
    /// <exception cref="InvalidOperationException">The type is not in the catalog.</exception>
    public string GetName(Type eventType)
    {
        ArgumentNullException.ThrowIfNull(eventType);
        return _names.TryGetValue(eventType, out var name)
            ? name
            : throw new InvalidOperationException(
                $"{eventType.Name} is not in the event catalog. Add it with catalog.Add<{eventType.Name}>(\"area.event-name.v1\").");
    }

    [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*(\.[a-z0-9]+(-[a-z0-9]+)*)+\.v[1-9][0-9]*$")]
    private static partial Regex NamePattern();
}
