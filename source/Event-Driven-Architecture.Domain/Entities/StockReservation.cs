#if (SharedPackages)
using Vercuski.BuildingBlocks.Domain;
#else
using Event_Driven_Architecture.Domain.Abstractions;
#endif

namespace Event_Driven_Architecture.Domain.Entities;

/// <summary>
/// Example entity: stock set aside for an order. An order has at most one reservation.
/// </summary>
#if (SharedPackages)
public sealed class StockReservation : Entity<Guid>
#else
public sealed class StockReservation : Entity
#endif
{
    /// <summary>Used by EF Core to load rows. Application code uses <see cref="Create"/>.</summary>
    private StockReservation()
    {
    }

    /// <summary>Gets the order the stock is for.</summary>
    public Guid OrderId { get; private set; }

    /// <summary>Gets the reserved product.</summary>
    public string Sku { get; private set; } = string.Empty;

    /// <summary>Gets how many are reserved.</summary>
    public int Quantity { get; private set; }

    /// <summary>
    /// Reserves stock for an order.
    /// </summary>
    /// <param name="orderId">The order the stock is for.</param>
    /// <param name="sku">The product.</param>
    /// <param name="quantity">How many to reserve, at least one.</param>
    /// <returns>The new reservation.</returns>
    /// <exception cref="ArgumentException"><paramref name="sku"/> or <paramref name="quantity"/> is not valid.</exception>
    public static StockReservation Create(Guid orderId, string sku, int quantity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        return new StockReservation { Id = Guid.CreateVersion7(), OrderId = orderId, Sku = sku, Quantity = quantity };
    }
}
