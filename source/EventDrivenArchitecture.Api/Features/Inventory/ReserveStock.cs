using EventDrivenArchitecture.Contracts.Inventory;
using EventDrivenArchitecture.Contracts.Orders;
using EventDrivenArchitecture.Domain.Entities;
using EventDrivenArchitecture.Domain.Messaging;
using EventDrivenArchitecture.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventDrivenArchitecture.Api.Features.Inventory;

/// <summary>
/// Vertical slice for <see cref="OrderPlaced"/>: reserves stock and publishes <see cref="StockReserved"/>.
/// </summary>
/// <remarks>
/// It knows the event, not the Orders feature that published it. Inventory could move to its own service without
/// a change here.
/// </remarks>
public static class ReserveStock
{
    /// <summary>Reserves the stock.</summary>
    /// <param name="database">The service's database.</param>
    /// <param name="events">Publishes the event.</param>
    /// <param name="unitOfWork">Commits the reservation and the event together.</param>
    public sealed class Handler(AppDbContext database, IEventPublisher events, IUnitOfWork unitOfWork) : IEventHandler<OrderPlaced>
    {
        /// <inheritdoc />
        public async Task HandleAsync(OrderPlaced message, CancellationToken cancellationToken)
        {
            // The reservation and its event were committed together, so if one exists there is nothing left to do.
            if (await database.StockReservations.AnyAsync(reservation => reservation.OrderId == message.OrderId, cancellationToken))
            {
                return;
            }

            var reservation = StockReservation.Create(message.OrderId, message.Sku, message.Quantity);
            database.StockReservations.Add(reservation);
            await events.PublishAsync(new StockReserved(message.OrderId, reservation.Id), cancellationToken);
            await unitOfWork.CommitAsync(cancellationToken);
        }
    }
}
