using Event_Driven_Architecture.Api.Common;
using Event_Driven_Architecture.Domain.Entities;
using Event_Driven_Architecture.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Event_Driven_Architecture.Api.Features.Orders;

/// <summary>
/// Vertical slice for <c>GET /orders/{id}</c>: shows an order and how far it has come.
/// </summary>
public static class GetOrder
{
    /// <summary>The response body.</summary>
    /// <param name="Id">The order.</param>
    /// <param name="Sku">The product that was ordered.</param>
    /// <param name="Quantity">How many were ordered.</param>
    /// <param name="Status">Where the order is in its workflow.</param>
    public sealed record Response(Guid Id, string Sku, int Quantity, OrderStatus Status);

    /// <summary>Reads the order.</summary>
    /// <param name="database">The service's database.</param>
    public sealed class Handler(AppDbContext database) : ISliceHandler
    {
        /// <summary>Finds an order.</summary>
        /// <param name="id">The order to find.</param>
        /// <param name="cancellationToken">A token that cancels the operation.</param>
        /// <returns><c>200 OK</c> with the order, or <c>404 Not Found</c>.</returns>
        public async Task<Results<Ok<Response>, NotFound<ProblemDetails>>> Handle(Guid id, CancellationToken cancellationToken)
        {
            var order = await database.Orders.AsNoTracking()
                .Where(order => order.Id == id)
                .Select(order => new Response(order.Id, order.Sku, order.Quantity, order.Status))
                .FirstOrDefaultAsync(cancellationToken);

            return order is null
                ? Problems.NotFound("Order not found", $"There is no order {id}.")
                : TypedResults.Ok(order);
        }
    }

    /// <summary>Maps <c>GET /orders/{id}</c>.</summary>
    public sealed class Endpoint : IEndpoint
    {
        /// <inheritdoc />
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapGet(
                    "/orders/{id:guid}",
                    (Guid id, Handler handler, CancellationToken cancellationToken) => handler.Handle(id, cancellationToken))
                .WithName(nameof(GetOrder))
                .WithTags("Orders");
        }
    }
}
