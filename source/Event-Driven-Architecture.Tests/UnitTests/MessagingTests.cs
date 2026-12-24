using Event_Driven_Architecture.Contracts.Inventory;
using Event_Driven_Architecture.Contracts.Orders;
using Event_Driven_Architecture.Domain.Messaging;
using Event_Driven_Architecture.Infrastructure.Messaging;

namespace Event_Driven_Architecture.Tests.UnitTests;

[TestFixture]
public class MessagingTests
{
    [TestCase("OrderPlaced")]
    [TestCase("orders.order-placed")]
    [TestCase("orders.OrderPlaced.v1")]
    [TestCase("orders.order-placed.v0")]
    public void Catalog_Should_RejectANameWithoutAreaOrVersion(string name)
    {
        Assert.That(() => new EventCatalog().Add<OrderPlaced>(name), Throws.ArgumentException);
    }

    [Test]
    public void Catalog_Should_RejectTheSameNameOrTypeTwice()
    {
        var catalog = new EventCatalog().Add<OrderPlaced>("orders.order-placed.v1");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(() => catalog.Add<StockReserved>("orders.order-placed.v1"), Throws.ArgumentException);
            Assert.That(() => catalog.Add<OrderPlaced>("orders.order-placed.v2"), Throws.ArgumentException);
        }
    }

    [Test]
    public void Catalog_Should_ExplainAMissingEvent()
    {
        Assert.That(
            () => new EventCatalog().GetName(typeof(OrderPlaced)),
            Throws.InvalidOperationException.With.Message.Contains("catalog.Add<OrderPlaced>"));
    }

    [TestCase("rabbitmq", "RabbitMQ")]
    [TestCase("AzureServiceBus", "AzureServiceBus")]
    public void Providers_Should_BeFoundByName(string name, string expected)
    {
        Assert.That(QueueProviders.Get(name).Name, Is.EqualTo(expected));
    }

    [Test]
    public void Providers_Should_ListTheChoices_ForAnUnknownName()
    {
        Assert.That(
            () => QueueProviders.Get("Carrier pigeon"),
            Throws.InstanceOf<NotSupportedException>().With.Message.Contains("RabbitMQ, AzureServiceBus"));
    }

    [Test]
    public void FindHandlers_Should_RejectASecondHandlerForAnEvent()
    {
        // This test assembly holds the two handlers below.
        Assert.That(
            () => MessagingRegistration.FindHandlers(typeof(MessagingTests).Assembly),
            Throws.InvalidOperationException.With.Message.Contains("has two handlers"));
    }

    private sealed class FirstHandler : IEventHandler<StockReserved>
    {
        public Task HandleAsync(StockReserved message, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class SecondHandler : IEventHandler<StockReserved>
    {
        public Task HandleAsync(StockReserved message, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
