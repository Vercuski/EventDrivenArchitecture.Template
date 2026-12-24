using Event_Driven_Architecture.Contracts.Inventory;
using Event_Driven_Architecture.Domain.Messaging;
using Event_Driven_Architecture.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Event_Driven_Architecture.Api.Features.Orders;

/// <summary>
/// Vertical slice for <see cref="StockReserved"/>: confirms the order that the stock is for.
/// </summary>
public static class ConfirmOrder
{
    /// <summary>Confirms the order.</summary>
    /// <param name="database">The service's database.</param>
    /// <param name="unitOfWork">Commits the change.</param>
    /// <param name="logger">Reports an order that does not exist.</param>
    public sealed class Handler(AppDbContext database, IUnitOfWork unitOfWork, ILogger<Handler> logger) : IEventHandler<StockReserved>
    {
        /// <inheritdoc />
        public async Task HandleAsync(StockReserved message, CancellationToken cancellationToken)
        {
            var order = await database.Orders.FirstOrDefaultAsync(order => order.Id == message.OrderId, cancellationToken);
            if (order is null)
            {
                // Retrying can't make the order appear, so don't throw.
                logger.LogWarning("Stock was reserved for order {OrderId}, which does not exist.", message.OrderId);
                return;
            }

            order.Confirm();
            await unitOfWork.CommitAsync(cancellationToken);
        }
    }
}
