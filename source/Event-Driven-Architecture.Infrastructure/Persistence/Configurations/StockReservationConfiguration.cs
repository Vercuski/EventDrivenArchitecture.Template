using Event_Driven_Architecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Event_Driven_Architecture.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="StockReservation"/>.</summary>
internal sealed class StockReservationConfiguration : IEntityTypeConfiguration<StockReservation>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<StockReservation> builder)
    {
        builder.ToTable("StockReservations");
        builder.Property(reservation => reservation.Id).ValueGeneratedNever();
        builder.Property(reservation => reservation.Sku).HasMaxLength(Order.SkuMaxLength);

        // One reservation per order, even when the same event is handled twice at the same moment.
        builder.HasIndex(reservation => reservation.OrderId).IsUnique();
    }
}
