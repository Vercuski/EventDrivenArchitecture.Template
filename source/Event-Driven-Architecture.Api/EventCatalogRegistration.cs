using Event_Driven_Architecture.Contracts.Inventory;
using Event_Driven_Architecture.Contracts.Orders;
using Event_Driven_Architecture.Infrastructure.Messaging;

namespace Event_Driven_Architecture.Api;

/// <summary>
/// Names every event this service publishes or handles, including events that come from other services.
/// </summary>
public static class EventCatalogRegistration
{
    /// <summary>
    /// Creates the catalog. Add a line here for each new event.
    /// </summary>
    /// <returns>The service's event catalog.</returns>
    public static EventCatalog CreateEventCatalog()
    {
        return new EventCatalog()
            .Add<OrderPlaced>("orders.order-placed.v1")
            .Add<StockReserved>("inventory.stock-reserved.v1");
    }
}
