#if (SharedPackages)
using Vercuski.BuildingBlocks.Domain;
#else
using Event_Driven_Architecture.Domain.Abstractions;
#endif

namespace Event_Driven_Architecture.Domain.Entities;

/// <summary>
/// Example entity: an order that is confirmed once stock has been reserved for it.
/// </summary>
/// <remarks>Replace this type and its slices when you build real features from the template.</remarks>
#if (SharedPackages)
public sealed class Order : Entity<Guid>
#else
public sealed class Order : Entity
#endif
{
    /// <summary>The maximum length of <see cref="Sku"/>, shared by the database mapping and request validation.</summary>
    public const int SkuMaxLength = 64;

    /// <summary>Used by EF Core to load rows. Application code uses <see cref="Place"/>.</summary>
    private Order()
    {
    }

    /// <summary>Gets the product that was ordered.</summary>
    public string Sku { get; private set; } = string.Empty;

    /// <summary>Gets how many were ordered.</summary>
    public int Quantity { get; private set; }

    /// <summary>Gets where the order is in its workflow.</summary>
    public OrderStatus Status { get; private set; }

    /// <summary>Gets when the order was placed.</summary>
    public DateTimeOffset PlacedAt { get; private set; }

    /// <summary>
    /// Places a new order.
    /// </summary>
    /// <param name="sku">The product, at most <see cref="SkuMaxLength"/> characters.</param>
    /// <param name="quantity">How many to order, at least one.</param>
    /// <param name="placedAt">The current time.</param>
    /// <returns>The new order, with status <see cref="OrderStatus.Placed"/>.</returns>
    /// <exception cref="ArgumentException"><paramref name="sku"/> or <paramref name="quantity"/> is not valid.</exception>
    public static Order Place(string sku, int quantity, DateTimeOffset placedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sku.Length, SkuMaxLength, nameof(sku));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        return new Order
        {
            Id = Guid.CreateVersion7(),
            Sku = sku,
            Quantity = quantity,
            Status = OrderStatus.Placed,
            PlacedAt = placedAt,
        };
    }

    /// <summary>
    /// Confirms the order. Confirming it again changes nothing, so the event behind it may arrive twice.
    /// </summary>
    public void Confirm()
    {
        Status = OrderStatus.Confirmed;
    }
}
