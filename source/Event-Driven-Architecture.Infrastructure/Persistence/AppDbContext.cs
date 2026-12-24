using Event_Driven_Architecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Event_Driven_Architecture.Infrastructure.Persistence;

/// <summary>
/// The service's database. It also holds the outbox and inbox tables, which is what lets an event be saved in
/// the same transaction as the change it announces.
/// </summary>
/// <param name="options">The database engine and connection.</param>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    /// <summary>Gets the orders.</summary>
    public DbSet<Order> Orders => Set<Order>();

    /// <summary>Gets the stock reservations.</summary>
    public DbSet<StockReservation> StockReservations => Set<StockReservation>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
