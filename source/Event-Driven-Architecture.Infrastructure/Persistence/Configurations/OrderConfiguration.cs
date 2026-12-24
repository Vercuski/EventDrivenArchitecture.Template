using Event_Driven_Architecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Event_Driven_Architecture.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="Order"/>.</summary>
internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");
        builder.Property(order => order.Id).ValueGeneratedNever();
        builder.Property(order => order.Sku).HasMaxLength(Order.SkuMaxLength);
        builder.Property(order => order.Status).HasConversion<string>().HasMaxLength(32);
    }
}
