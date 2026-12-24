using EventDrivenArchitecture.Contracts.Inventory;
using EventDrivenArchitecture.Contracts.Orders;
using EventDrivenArchitecture.Infrastructure.Messaging;

namespace EventDrivenArchitecture.Api;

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
