using Event_Driven_Architecture.Api.Common;
using Event_Driven_Architecture.Contracts.Orders;
using Event_Driven_Architecture.Domain.Entities;
using Event_Driven_Architecture.Domain.Messaging;
using Event_Driven_Architecture.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Event_Driven_Architecture.Api.Features.Orders;

/// <summary>
/// Vertical slice for <c>POST /orders</c>: saves an order and publishes <see cref="OrderPlaced"/>.
/// </summary>
/// <remarks>
/// It answers <c>202 Accepted</c>, because the order is only confirmed later, when the events have run their
/// course. The client follows it at <c>GET /orders/{id}</c>.
/// </remarks>
public static class PlaceOrder
{
    /// <summary>The request body.</summary>
    /// <param name="Sku">The product to order.</param>
    /// <param name="Quantity">How many to order.</param>
    public sealed record Command(string Sku, int Quantity);

    /// <summary>The response body.</summary>
    /// <param name="Id">The new order.</param>
    public sealed record Response(Guid Id);

    /// <summary>The validation rules for <see cref="Command"/>.</summary>
    public sealed class Validator : AbstractValidator<Command>
    {
        /// <summary>Defines the rules.</summary>
        public Validator()
        {
            RuleFor(command => command.Sku).NotEmpty().MaximumLength(Order.SkuMaxLength);
            RuleFor(command => command.Quantity).GreaterThan(0);
        }
    }

    /// <summary>Places the order.</summary>
    /// <param name="database">The service's database.</param>
    /// <param name="events">Publishes the event.</param>
    /// <param name="unitOfWork">Commits the order and the event together.</param>
    /// <param name="clock">Supplies the current time.</param>
    public sealed class Handler(AppDbContext database, IEventPublisher events, IUnitOfWork unitOfWork, TimeProvider clock) : ISliceHandler
    {
        /// <summary>Saves the order and publishes the event, in one transaction.</summary>
        /// <param name="command">The order to place.</param>
        /// <param name="cancellationToken">A token that cancels the operation.</param>
        /// <returns><c>202 Accepted</c> with the location of the order.</returns>
        public async Task<Accepted<Response>> Handle(Command command, CancellationToken cancellationToken)
        {
            var order = Order.Place(command.Sku, command.Quantity, clock.GetUtcNow());
            database.Orders.Add(order);
            await events.PublishAsync(new OrderPlaced(order.Id, order.Sku, order.Quantity, order.PlacedAt), cancellationToken);
            await unitOfWork.CommitAsync(cancellationToken);

            return TypedResults.Accepted($"/orders/{order.Id}", new Response(order.Id));
        }
    }

    /// <summary>Maps <c>POST /orders</c>.</summary>
    public sealed class Endpoint : IEndpoint
    {
        /// <inheritdoc />
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            app.MapPost(
                    "/orders",
                    (Command command, Handler handler, CancellationToken cancellationToken) => handler.Handle(command, cancellationToken))
                .WithName(nameof(PlaceOrder))
                .WithTags("Orders")
                .WithValidation<Command>();
        }
    }
}
