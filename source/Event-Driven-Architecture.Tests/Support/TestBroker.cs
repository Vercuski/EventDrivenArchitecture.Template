using System.Net;
using System.Net.Sockets;

namespace Event_Driven_Architecture.Tests.Support;

/// <summary>
/// A real message broker in a container. Each queue provider has one, so the same flow tests run on all of them.
/// </summary>
internal abstract class TestBroker : IAsyncDisposable
{
    /// <summary>Gets the connection string the service uses.</summary>
    public abstract string ConnectionString { get; }

    /// <summary>Gets the connection string for creating queues, if the broker has a separate one.</summary>
    public virtual string? ManagementConnectionString => null;

    /// <summary>Creates the broker for a provider.</summary>
    /// <param name="provider">The value of <c>Messaging:Provider</c>.</param>
    public static TestBroker Create(string provider)
    {
        return provider switch
        {
            "RabbitMQ" => new RabbitMqTestBroker(),
            "AzureServiceBus" => new AzureServiceBusTestBroker(),
            _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, "Add a TestBroker for this provider."),
        };
    }

    /// <summary>Starts the broker, or starts it again on the same port after <see cref="StopAsync"/>.</summary>
    public abstract Task StartAsync();

    /// <summary>Stops the broker, as in an outage.</summary>
    public abstract Task StopAsync();

    /// <summary>Starts keeping copies of an event's messages. Call it once the service has created the event's topic.</summary>
    /// <param name="eventName">The event's name.</param>
    public abstract Task TapAsync(string eventName);

    /// <summary>Sends an exact copy of a message that was sent before, as a broker does when an acknowledgement gets lost.</summary>
    /// <param name="eventName">The event's name.</param>
    /// <param name="bodyContains">Text that identifies the message.</param>
    public abstract Task RedeliverAsync(string eventName, string bodyContains);

    /// <inheritdoc />
    public abstract ValueTask DisposeAsync();

    /// <summary>Finds a free port. A fixed host port is what lets clients reconnect after a restart.</summary>
    protected static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
