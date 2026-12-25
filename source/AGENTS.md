# AGENTS.md: Event-Driven-Architecture

This service publishes and handles events through a queue, in vertical slices. These are the rules for anyone, person or
coding agent, who changes it.

<!--#if (HasAzureServiceBus) -->
The queue is **Azure Service Bus**, and the database is
<!--#else -->
The queue is **RabbitMQ**, and the database is
<!--#endif -->
<!--#if (HasPostgreSql) -->
**PostgreSQL** (EF Core).
<!--#elseif (HasMySql) -->
**MySQL** (EF Core).
<!--#else -->
**SQL Server** (EF Core).
<!--#endif -->
Features never see which queue it is: `Messaging:Provider` in the settings chooses between `RabbitMQ` and `AzureServiceBus`.

## Build, test, run

```
dotnet build                                      # 0 warnings: warnings are errors
dotnet test                                       # everything; needs Docker
dotnet test --filter "TestCategory!=Docker"       # only the fast tests: architecture and unit tests
<!--#if (IncludeAspire) -->
dotnet run --project Event-Driven-Architecture.AppHost        # the service, its database, its queue and the Aspire dashboard (needs Docker)
<!--#else -->
docker compose up --detach --wait                 # the local database and queue; needs DB_PASSWORD
dotnet run --project Event-Driven-Architecture.Api --launch-profile http
<!--#endif -->
```

<!--#if (!IncludeAspire) -->
The service reads its database from `ConnectionStrings__Database`, which needs the same password as `DB_PASSWORD`. Never
write a password into `appsettings.json`.
<!--#endif -->
The service does not create its own tables: apply the EF Core migrations first. It creates the outbox tables itself.

The unit tests use SQLite. The flow tests start a real database, and both queues, in containers.

## Layout and layers

| Project | Holds | May use |
| --- | --- | --- |
| `Event-Driven-Architecture.Contracts` | The events (`<Feature>/<Event>.cs`), which other services can reference | nothing: no other project and no package |
| `Event-Driven-Architecture.Domain` | Entities (`Entities/`) and the messaging interfaces (`Messaging/`) | nothing else in the solution; no EF Core, ASP.NET Core or queue library |
| `Event-Driven-Architecture.Infrastructure` | The database (`Persistence/`), the outbox and queue providers (`Messaging/`), health checks, versioning, correlation | Domain |
| `Event-Driven-Architecture.Api` | `Program.cs`, `EventCatalogRegistration.cs`, `Common/SliceInfrastructure.cs`, and every feature under `Features/<Feature>/` | Contracts, Domain, Infrastructure; no queue library |
| `Event-Driven-Architecture.Tests` | `ArchitectureTests/`, `UnitTests/`, `FlowTests/`, `Support/` | everything |
<!--#if (IncludeAspire) -->
| `Event-Driven-Architecture.AppHost` | The Aspire app model: the service, its database and its queue | the Api |
| `Event-Driven-Architecture.ServiceDefaults` | OpenTelemetry, service discovery, HTTP resilience | nothing else in the solution |
<!--#endif -->

<!--#if (SourceGenerators) -->
The VBB analyzers (configured in `.editorconfig`) report violations when you build, and the architecture tests in
`Event-Driven-Architecture.Tests/ArchitectureTests/` check the compiled assemblies.
<!--#else -->
The architecture tests in `Event-Driven-Architecture.Tests/ArchitectureTests/` enforce this.
<!--#endif -->
<!--#if (SharedPackages) -->

The `Entity<TId>` base class, correlation IDs, health check responses and version reporting come from the
`Vercuski.BuildingBlocks.*` packages (see `Directory.Packages.props`), not from code in this solution. Use them; do not
copy their code in.
<!--#endif -->

## Events

An event says that something happened, in the past tense (`OrderPlaced`). It is not a request to another feature.

- **Publish** with `IEventPublisher.PublishAsync`, then save with `IUnitOfWork.CommitAsync`. The commit saves the data and
  the events in one transaction, and the events are sent afterwards. Never call `SaveChangesAsync` in a slice: it would
  save the data without its events.
- **Handlers must be safe to run twice.** Delivery is at least once and in no particular order. Look for the work before
  doing it, as `Event-Driven-Architecture.Api/Features/Inventory/ReserveStock.cs` does, and back that with a unique index.
- **An exception means "try again".** The event is retried after each wait in `Messaging:RetryDelays`, then becomes a dead
  letter. When trying again can't help, log a warning and return, as
  `Event-Driven-Architecture.Api/Features/Orders/ConfirmOrder.cs` does.
- **One handler per event type** in a service; a second one stops it at startup. For another reaction, publish a further
  event and handle that.
- **The name on the queue is the contract**, not the .NET type. Every event has one in
  `Event-Driven-Architecture.Api/EventCatalogRegistration.cs`, as `area.event-name.v1`. Never change a name that is in use.
- **Change an event only by adding optional members.** A breaking change is a new record with a name ending in `.v2`,
  published beside the old one until every consumer has moved.
- **Features talk through events only.** A feature never uses another feature's types.
- Use the queue only through `IEventPublisher` and `IEventHandler<TEvent>`. Code for one broker belongs in
  `Event-Driven-Architecture.Infrastructure/Messaging/Providers/`.

## Where a change goes

- **A new use case** is a new slice: one file, `Features/<Feature>/<Verb><Thing>.cs` in the Api project, holding one
  `public static class <Verb><Thing>`. What starts it decides its nested types:
  - **An HTTP request:** `Command` (a `sealed record` with only what the client may choose), `Response`, `Validator`
    (FluentValidation), `Handler : ISliceHandler`, and `Endpoint : IEndpoint`. See
    `Event-Driven-Architecture.Api/Features/Orders/PlaceOrder.cs` for a write and
    `Event-Driven-Architecture.Api/Features/Orders/GetOrder.cs` for a read. A write that is finished by later events
    answers `202 Accepted`.
  - **An event:** only a `Handler : IEventHandler<TEvent>`. See
    `Event-Driven-Architecture.Api/Features/Inventory/ReserveStock.cs`.

  Handlers and endpoints are `sealed` and are found automatically: nothing to register by hand.
- **A new event** is a `sealed record` in `Event-Driven-Architecture.Contracts/<Feature>/`, with a line in
  `Event-Driven-Architecture.Api/EventCatalogRegistration.cs`. An event from another service needs both too, with the name
  that service publishes it under.
- **A new entity** goes in `Event-Driven-Architecture.Domain/Entities/`: `sealed`, with a private constructor, and
<!--#if (SharedPackages) -->
  derived from `Entity<Guid>`. It has a static
<!--#else -->
  derived from `Entity`. It has a static
<!--#endif -->
  factory that sets the `Guid.CreateVersion7()` id, and `const` maximum lengths that its mapping and
  the validators reuse. Map it in `Event-Driven-Architecture.Infrastructure/Persistence/Configurations/`, and add its
  `DbSet` to `Event-Driven-Architecture.Infrastructure/Persistence/AppDbContext.cs`.
<!--#if (agents == "claude") -->
- **A schema change** needs a migration: see the `add-ef-migration` skill.
<!--#else -->
- **A schema change** needs an EF Core migration of `AppDbContext`, in `Persistence/Migrations` of the Infrastructure
  project.
<!--#endif -->

Namespaces follow folders: `Event_Driven_Architecture.Api.Features.<Feature>`.

<!--#if (SourceGenerators) -->
## Architecture rules (VBB)

Warnings are errors. **Fix the code, never suppress a rule** or change the `vbb_*` settings in `.editorconfig` to make a
finding go away. The `factory` MCP server's `explain_rule` tool explains each rule.

| Rule | What it checks |
| --- | --- |
| VBB0001 | `AddSlices`, which the source generator writes, has the wrong shape |
| VBB0101 | A `[GenerateDispatch]` method has the wrong shape (not used in this service) |
| VBB0102 | A dispatched request has no handler (not used in this service) |
| VBB0103 | A dispatched request has more than one handler (not used in this service) |
| VBB1001 | A layer depends on an outer layer |
| VBB1002 | A layer uses a forbidden library, such as EF Core in the Domain or the messaging library in a slice |
| VBB1003 | A feature uses another feature's types |
| VBB1004 | An endpoint, handler or entity is not sealed |
| VBB1005 | An endpoint or handler is outside `Features` |
| VBB1006 | An endpoint, handler or validator lacks its suffix |
| VBB1007 | A command or query handler does not take its port (not used in this service) |

<!--#endif -->
## Testing expectations

- Every handler gets a unit test in `Event-Driven-Architecture.Tests/UnitTests/`, with SQLite and `RecordingEventBus`, which
  records the committed events. `Event-Driven-Architecture.Tests/UnitTests/SliceHandlerTests.cs` has the examples.
- An event handler also gets a test that runs it twice with the same event.
- A new step in a workflow gets a flow test through the real queues, like those in
  `Event-Driven-Architecture.Tests/FlowTests/OrderFlowTests.cs`. `Event-Driven-Architecture.Tests/Support/ServiceFactory.cs`
  lists the events whose handlers a flow test can watch.
- Name tests `<Unit>_Should_<Outcome>`.
- Do not weaken, skip or delete a test to make a change pass.
<!--#if (ci == "github") -->

## Build and deployment

`.github/workflows/pipeline.yml` builds, tests, scans and packages every pull request and push, and deploys `main` to
staging and `v*` tags to production with `deploy/docker-compose.yml`. `deploy/README.md` explains the environments and
secrets. Do not edit the pinned release in the pipeline's `uses:` lines as part of a feature.
<!--#endif -->

## Definition of done

<!--#if (SourceGenerators) -->
1. `dotnet build` succeeds with 0 warnings and no VBB findings.
<!--#else -->
1. `dotnet build` succeeds with 0 warnings.
<!--#endif -->
2. `dotnet test` passes, including the new tests. Without Docker, run the fast tests and say that the flow tests did not run.
3. The change follows the rules above.
4. Public types and members have XML documentation comments, like the code around them.
5. A schema change has a migration.

## MCP server

`.mcp.json` starts the Software Factory's MCP server (`dotnet tool exec Vercuski.Factory.Mcp`) on this folder. Its
`verify_service` tool runs the build and all tests, and returns the compiler findings and failed tests in structured form.
If the server is not available, run `dotnet build` and `dotnet test`.

## Spec-driven development (optional)

To plan larger features with [GitHub Spec Kit](https://github.com/github/spec-kit), install the
[`specify` CLI](https://github.github.io/spec-kit/installation.html) (Python 3.11+) and add the Software Factory's preset
for this style:

```
<!--#if (agents == "claude") -->
specify init --here --force --script py --integration claude
<!--#else -->
specify init --here --force --script py --integration <agent>    # copilot, codex, cursor-agent, claude, ... or none
<!--#endif -->
specify preset add --from https://github.com/Vercuski/SoftwareFactory/releases/download/v1.3.0/factory-eda.zip
```

Then run `/speckit-constitution`. The preset's constitution adopts this file as the service's rules, so `AGENTS.md` stays
the single source of truth. The `/speckit-*` commands run Spec Kit's scripts with `python3`, which needs PyYAML
(`python3 -m pip install pyyaml`). On Windows, `python3` is often the Microsoft Store alias, which fails with "Python was
not found" (exit code 9009).
