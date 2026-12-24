namespace Event_Driven_Architecture.Domain.Entities;

/// <summary>
/// Where an order is in its workflow.
/// </summary>
public enum OrderStatus
{
    /// <summary>The order was accepted, and its stock is not reserved yet.</summary>
    Placed,

    /// <summary>Stock is reserved for the order.</summary>
    Confirmed,
}
