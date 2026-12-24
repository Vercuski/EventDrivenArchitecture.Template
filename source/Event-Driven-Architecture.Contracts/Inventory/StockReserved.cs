namespace Event_Driven_Architecture.Contracts.Inventory;

/// <summary>
/// Stock was set aside for an order. Published as <c>inventory.stock-reserved.v1</c>.
/// </summary>
/// <param name="OrderId">The order the stock is for.</param>
/// <param name="ReservationId">The reservation that holds the stock.</param>
public sealed record StockReserved(Guid OrderId, Guid ReservationId);
