---
name: add-event
description: Add an event to this service, publish it, or handle one, including an event from another service. Use when one part should react to something another part did, or when an event's content has to change.
---

# Add an event

Read the *Events* section of `AGENTS.md` first. Steps 1 and 2 define the event. Then do step 3, step 4 or both.

1. **Write the record** in `Event-Driven-Architecture.Contracts/<Feature>/<Event>.cs`: a `public sealed record` in the past
   tense (`OrderCancelled`), with ids and the few values that consumers need. Use only .NET types, never an entity.
2. **Name it** in `Event-Driven-Architecture.Api/EventCatalogRegistration.cs`: `.Add<OrderCancelled>("orders.order-cancelled.v1")`.
   For an event from another service, use exactly the name that service publishes.
3. **Publish it** in the slice where it happens: take `IEventPublisher` and `IUnitOfWork`, call `PublishAsync`, and then
   `CommitAsync` once. See `Event-Driven-Architecture.Api/Features/Orders/PlaceOrder.cs`.
4. **Handle it** in a new slice, `Event-Driven-Architecture.Api/Features/<Feature>/<Verb><Thing>.cs`, with
   `public sealed class Handler(...) : IEventHandler<OrderCancelled>`. See
   `Event-Driven-Architecture.Api/Features/Inventory/ReserveStock.cs`. It is found automatically.
   - **Is the event already handled in this service?** Then it can't have a second handler. Publish a further event from the
     first one, and handle that.
   - **Make it safe to run twice:** return early when the work is already done. Give new rows a unique index on the id from
     the event, for two copies that arrive at the same moment.
   - **It may arrive early or late.** Events have no order, so check the state you find.
   - **Throw only if trying again can help.** Otherwise log a warning and return.
5. **Test it** in `Event-Driven-Architecture.Tests/UnitTests/SliceHandlerTests.cs`: the publisher commits the event
   (`RecordingEventBus.Committed`), and the handler gives the same result when it runs twice. For a new workflow, add a flow
   test to `Event-Driven-Architecture.Tests/FlowTests/OrderFlowTests.cs`. To count a handler's runs there, add an `AddProbe`
   line for its event to `Event-Driven-Architecture.Tests/Support/ServiceFactory.cs`.
6. **Verify** with `dotnet build` (0 warnings) and `dotnet test`, or the `factory` MCP server's `verify_service`.

## Change an existing event

Add optional members only: messages without them may still be waiting in the queue. For anything else, write a new record,
name it with `.v2`, and publish both until every consumer has moved. Then remove the first one.
