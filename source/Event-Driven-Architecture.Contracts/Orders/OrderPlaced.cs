namespace Event_Driven_Architecture.Contracts.Orders;

/// <summary>
/// A customer placed an order. Published as <c>orders.order-placed.v1</c>.
/// </summary>
/// <remarks>
/// Only ever add optional members. A breaking change is a new record with a new version in its name,
/// published beside this one until every consumer has moved.
/// </remarks>
/// <param name="OrderId">The order that was placed.</param>
/// <param name="Sku">The product that was ordered.</param>
/// <param name="Quantity">How many were ordered.</param>
/// <param name="PlacedAt">When the order was placed.</param>
public sealed record OrderPlaced(Guid OrderId, string Sku, int Quantity, DateTimeOffset PlacedAt);
