using Event_Driven_Architecture.Api.Features.Orders;
using Event_Driven_Architecture.Domain.Entities;

namespace Event_Driven_Architecture.Tests.UnitTests;

[TestFixture]
public class EntityTests
{
    [TestCase("", 1)]
    [TestCase("SKU-1", 0)]
    [TestCase("SKU-1", -1)]
    public void Order_Should_RejectInvalidValues(string sku, int quantity)
    {
        Assert.That(() => Order.Place(sku, quantity, DateTimeOffset.UtcNow), Throws.InstanceOf<ArgumentException>());
    }

    [Test]
    public void Order_Should_RejectATooLongSku()
    {
        Assert.That(() => Order.Place(new string('x', Order.SkuMaxLength + 1), 1, DateTimeOffset.UtcNow), Throws.InstanceOf<ArgumentException>());
    }

    [TestCase("", 1, false)]
    [TestCase("SKU-1", 0, false)]
    [TestCase("SKU-1", 1, true)]
    public void PlaceOrderValidator_Should_MatchTheEntity(string sku, int quantity, bool valid)
    {
        Assert.That(new PlaceOrder.Validator().Validate(new PlaceOrder.Command(sku, quantity)).IsValid, Is.EqualTo(valid));
    }
}
