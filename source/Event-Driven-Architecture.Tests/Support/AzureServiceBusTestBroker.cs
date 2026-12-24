using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using DotNet.Testcontainers.Containers;
using Testcontainers.ServiceBus;

namespace Event_Driven_Architecture.Tests.Support;

/// <summary>
/// Microsoft's Azure Service Bus emulator in a container, with the SQL Server it needs. Running it accepts its
/// license (https://github.com/Azure/azure-service-bus-emulator-installer/blob/main/EMULATOR_EULA.txt).
/// </summary>
internal sealed class AzureServiceBusTestBroker : TestBroker
{
    private const string TapSubscription = "test-tap";

    private readonly ServiceBusContainer _container = new ServiceBusBuilder("mcr.microsoft.com/azure-messaging/servicebus-emulator:latest")
        .WithAcceptLicenseAgreement(true)
        .WithPortBinding(GetFreePort(), ServiceBusBuilder.ServiceBusPort)
        .WithPortBinding(GetFreePort(), ServiceBusBuilder.ServiceBusHttpPort)
        .Build();

    public override string ConnectionString => _container.GetConnectionString();

    public override string? ManagementConnectionString => _container.GetHttpConnectionString();

    // The emulator forgets its topics when it restarts, which the real service does not, so an outage pauses it instead.
    public override Task StartAsync()
    {
        return _container.State == TestcontainersStates.Paused ? _container.UnpauseAsync() : _container.StartAsync();
    }

    public override Task StopAsync() => _container.PauseAsync();

    public override async Task TapAsync(string eventName)
    {
        await new ServiceBusAdministrationClient(ManagementConnectionString).CreateSubscriptionAsync(eventName, TapSubscription);
    }

    public override async Task RedeliverAsync(string eventName, string bodyContains)
    {
        await using var client = new ServiceBusClient(ConnectionString);
        await using var receiver = client.CreateReceiver(eventName, TapSubscription);
        while (await receiver.ReceiveMessageAsync(TimeSpan.FromSeconds(5)) is { } message)
        {
            await receiver.CompleteMessageAsync(message);
            if (message.Body.ToString().Contains(bodyContains, StringComparison.Ordinal))
            {
                await using var sender = client.CreateSender(eventName);
                await sender.SendMessageAsync(new ServiceBusMessage(message));
                return;
            }
        }

        Assert.Fail($"No {eventName} message contains '{bodyContains}'.");
    }

    public override ValueTask DisposeAsync() => _container.DisposeAsync();
}
