---
name: add-feature-slice
description: Add a vertical slice (one use case with its handler and tests) to this service, started by an HTTP request. Use when asked to add a feature, use case, operation, route or API endpoint; for a reaction to an event use add-event.
---

# Add a feature slice

A slice is one file under `Event-Driven-Architecture.Api/Features/<Feature>/` that owns one use case. Read `AGENTS.md` first.
The reference slices are `Event-Driven-Architecture.Api/Features/Orders/PlaceOrder.cs` (a write) and
`Event-Driven-Architecture.Api/Features/Orders/GetOrder.cs` (a read).

1. **Name it** `<Verb><Thing>` (`CancelOrder`) and pick the feature folder (`Orders`). The namespace is
   `Event_Driven_Architecture.Api.Features.<Feature>`.
2. **Write the file** as one `public static class <Verb><Thing>` with nested types:
   - For a write, `public sealed record Command(...)`: only what the client chooses, never an id or a time that the server
     sets. `public sealed class Validator : AbstractValidator<Command>` reuses the entity's maximum lengths.
   - `public sealed record Response(...)`.
   - `public sealed class Handler(...) : ISliceHandler` with a `Handle` method that returns typed results
     (`TypedResults.Ok`, `TypedResults.Accepted`, `Problems.NotFound`, `Problems.Conflict`). Take `AppDbContext` from the
     constructor, and use `AsNoTracking()` to read.
   - A write also takes `IUnitOfWork`, and calls `CommitAsync` once, at the end. Never call `SaveChangesAsync`.
   - `public sealed class Endpoint : IEndpoint` that maps one route, with `.WithName(nameof(<Verb><Thing>))`,
     `.WithTags("<Feature>")`, and `.WithValidation<Command>()` when there is a validator.
3. **Does anything else care that it happened?** Publish an event: follow the `add-event` skill. Never call another
   feature's code.
4. **New data?** Add or change the entity, then follow the `add-ef-migration` skill.
5. **Do not register anything.** The handler and endpoint are found by reflection.
6. **Test it** in `Event-Driven-Architecture.Tests/UnitTests/`: the handler's success and each problem result, as
   `SliceHandlerTests.cs` does, and the validator, as `EntityTests.cs` does.
7. **Verify** with `dotnet build` (0 warnings) and `dotnet test`, or the `factory` MCP server's `verify_service`.
