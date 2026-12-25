# Event-Driven Architecture Template

A `dotnet new` template for a .NET 11 service that publishes and handles events through a queue you can swap:
**RabbitMQ** by default, or **Azure Service Bus**. Your code never sees which one it is.

```bash
dotnet new install Vercuski.EventDriven.Templates
dotnet new eda -n MyCompany.Orders
```

| Option | Choices | Default |
|--------|---------|---------|
| Queue (`--queue`, `-q`) | `RabbitMQ`, `AzureServiceBus` | `RabbitMQ` |
| Database (`--database`, `-db`) | `SqlServer`, `PostgreSql`, `MySql` | `SqlServer` |
| Aspire (`--aspire`) | `true`, `false` | `false` |
| CI/CD (`--ci`) | `none`, `github` | `none` |
| CodeQL (`--codeql`), with `--ci github` | `true`, `false` | `true` |
| Coding agent files (`--agents`) | `none`, `generic`, `claude` | `none` |
| Shared packages (`--shared-packages`) | `true`, `false` | `false` |
| Source generators and analyzers (`--source-generators`) | `true`, `false` | `false` |

The queue option sets what the service is configured for. The solution contains both providers, so you can switch later
without changing code. The database option leaves the other engines out. On MySQL, the database's name may contain only
letters, digits and underscores.

## What it does

The sample follows an order. Each step reacts to the event before it, and no step calls another.

| Step | Trigger | Result |
|------|---------|--------|
| `PlaceOrder` | `POST /orders` | Saves the order, publishes `OrderPlaced`, answers `202 Accepted` |
| `ReserveStock` | `OrderPlaced` | Saves a stock reservation, publishes `StockReserved` |
| `ConfirmOrder` | `StockReserved` | Marks the order as confirmed |
| `GetOrder` | `GET /orders/{id}` | Shows the order's status |

One service plays both sides here. Because the steps share only events, you can move `Inventory` to its own service
without changing `Orders`.

```
MyCompany.Orders/
├─ MyCompany.Orders.Contracts/       The events. No dependencies, so other services can reference it.
├─ MyCompany.Orders.Domain/          Entities, and the messaging interfaces your code uses.
├─ MyCompany.Orders.Infrastructure/  Database, outbox, queue providers, health checks, correlation IDs.
├─ MyCompany.Orders.Api/             The feature slices (Features/<Feature>/<UseCase>.cs) and the host.
├─ MyCompany.Orders.Tests/           Architecture, unit and order flow tests.
└─ compose.yaml                      The database and queue for local development.
```

## Run it

You need the .NET 11 SDK and Docker. In the solution's folder, choose a password for the local database (for SQL Server
at least 8 characters, with upper case, lower case and digits), and put it in the connection string from
`appsettings.json`. For SQL Server:

```bash
export DB_PASSWORD='<password>'
export ConnectionStrings__Database="Server=localhost;Database=Orders;User ID=sa;Password=$DB_PASSWORD;Encrypt=True;TrustServerCertificate=True"
```

In PowerShell, set the same two variables with `$env:DB_PASSWORD = '...'` and `$env:ConnectionStrings__Database = "..."`.

Start the database and queue, create the tables, and run the service:

```bash
docker compose up --detach --wait
dotnet tool install --global dotnet-ef
dotnet restore
dotnet ef migrations add Initial -p MyCompany.Orders.Infrastructure -s MyCompany.Orders.Api -o Persistence/Migrations
dotnet ef database update -p MyCompany.Orders.Infrastructure -s MyCompany.Orders.Api
dotnet run --project MyCompany.Orders.Api --launch-profile http
```

Open the address it prints, followed by `/scalar`. Place an order, and get it again: its status is `Confirmed`.
RabbitMQ's own page is at http://localhost:15672 (`guest` / `guest`).

With `--queue AzureServiceBus`, `compose.yaml` runs Microsoft's
[emulator](https://github.com/Azure/azure-service-bus-emulator-installer/blob/main/EMULATOR_EULA.txt), whose license you
accept by starting it.

### Run it with Aspire

With `--aspire`, one command starts the database, the queue and the service, and opens a dashboard with their logs,
metrics and traces. One trace shows a request and every event it caused.

```bash
dotnet run --project MyCompany.Orders.AppHost
```

The database starts without tables, and keeps its data between runs. Copy `ConnectionStrings__Database` from the `api`
resource's environment variables in the dashboard, and create the tables with it:

```bash
dotnet ef migrations add Initial -p MyCompany.Orders.Infrastructure -s MyCompany.Orders.Api -o Persistence/Migrations
dotnet ef database update -p MyCompany.Orders.Infrastructure -s MyCompany.Orders.Api --connection "<connection string>"
```

Outside Aspire, set `OTEL_EXPORTER_OTLP_ENDPOINT` to send the same telemetry to any OpenTelemetry collector.

## What you can rely on

The order flow tests check each of these on both queue providers, with a real queue and database.

- **No lost events.** An event is saved in the same transaction as your data (the outbox) and sent afterwards. If the
  queue is down, requests still succeed and the events follow when it is back.
- **Repeated messages are ignored.** The service remembers the messages it has handled (the inbox).
- **Failures are retried**, with the waits in `Messaging:RetryDelays`. After the last one the event becomes a *dead
  letter*, in the table `wolverine_dead_letters` (in the `messaging` schema, or on MySQL next to your own tables). Fix the cause, set `replayable` to true on the row, and the
  service handles the event again.
- **One correlation ID** follows a request through every event it causes, and is on every log entry.

A crash after a handler commits, but before its message is marked as handled, runs that handler again. So write handlers
that can run twice, as `ReserveStock` does by looking for its reservation first.

## Choose the queue

| Setting | RabbitMQ | Azure Service Bus |
|---------|----------|-------------------|
| `Messaging:Provider` | `RabbitMQ` | `AzureServiceBus` |
| `ConnectionStrings:Queue` | `amqp://user:password@host:5672` | The namespace's connection string |

Azure Service Bus needs the Standard tier or higher, because events use topics.

| Setting | Meaning |
|---------|---------|
| `Messaging:ServiceName` | Part of this service's queue names. **Every service needs its own name**; two that share one also share, and so miss, each other's events. |
| `Messaging:AutoProvision` | Creates missing queues and the `messaging` tables at startup. Turn it off if the service may not create them. |
| `ConnectionStrings:QueueManagement` | Only for the Azure Service Bus emulator, which creates topics through a second port. |

### Add another provider

1. Implement `IQueueProvider` in `Infrastructure/Messaging/Providers`. [Wolverine](https://wolverinefx.net), the library
   underneath, already supports Kafka, Amazon SQS and others.
2. Add it to `QueueProviders.All`.
3. Add a `TestBroker` for it and a `[TestFixture]` line to `OrderFlowTests`, and the same tests run on your provider.

An architecture test keeps Wolverine and the brokers out of the `Api`, `Domain` and `Contracts` projects.

## Add an event

1. Add a record to `Contracts`.
2. Name it in `EventCatalogRegistration`, such as `orders.order-cancelled.v1`. Other services see this name, not the
   .NET type, so you can rename or move the type freely. Publish a breaking change as a new event ending in `.v2`.
3. Publish it with `IEventPublisher.PublishAsync`, then save with `IUnitOfWork.CommitAsync`. Nothing is sent without the commit.
4. Handle it with a class that implements `IEventHandler<TEvent>` in a feature. It is found automatically.

A service has one handler per event, and a second one stops it at startup. For a second reaction, publish a further event.

## Health

- `/health` reports the database and the queue. Without the queue it is `Degraded` but still answers `200`, because the
  service keeps working. Without the database it answers `503`.
- `/health/live` checks nothing, for liveness probes.

## Test and build

```bash
dotnet test                                   # everything; needs Docker
dotnet test --filter TestCategory!=Docker     # only the fast tests
docker build . -f MyCompany.Orders.Api/Dockerfile -t orders-api
```

The tests run on both queues, so they also start the Azure Service Bus emulator and accept its license. The first run
downloads about 3 GB of images.

The version comes from git tags such as `v1.0.0`, through [MinVer](https://github.com/adamralph/minver).

## Build and deploy with GitHub Actions

`--ci github` adds a pipeline built from the [Software Factory](https://github.com/Vercuski/SoftwareFactory)'s reusable
workflows, pinned to one release:

| When | What runs |
|------|-----------|
| Pull request | Build, all tests with coverage, a check for vulnerable packages, CodeQL, and a scan of the service's image |
| Push to `main` | The same, then the image is published to GitHub Container Registry and deployed to staging |
| Tag `v1.2.3` | The same, then production once a reviewer approves |

It deploys over SSH to a Docker host that you provide, with `deploy/docker-compose.yml`: the service, its database and
RabbitMQ. With `--queue AzureServiceBus` it uses your own namespace instead of RabbitMQ. A deployment that doesn't become
healthy is rolled back. `deploy/README.md` lists the secrets and the setup.

CodeQL needs GitHub Advanced Security on a private repository. Use `--codeql false` without it.

## Use the shared packages

By default the solution contains all of its code. With `--shared-packages`, the entity base class, correlation IDs, health
check responses and version reporting come from the Software Factory's
[`Vercuski.BuildingBlocks.*`](https://www.nuget.org/packages?q=Vercuski.BuildingBlocks) packages instead. Fixes to them
then arrive as package updates. The messaging code always stays in the solution, so you can change it.

## Use the source generators and analyzers

With `--source-generators`:

- Your editor and the build report architecture violations, such as a slice that uses the messaging library or another
  feature's types. The rules are in `.editorconfig`.
- Endpoints, request handlers and validators are registered by code written at compile time. Event handlers are still found
  at startup, because the service also needs their event types to subscribe to the queue.

Both come from the Software Factory's `Vercuski.BuildingBlocks.Analyzers` and `Vercuski.BuildingBlocks.Generators` packages.

## Work with coding agents

`--agents` adds instructions that match the options you chose:

- `generic` adds `AGENTS.md`, which most coding agents read, with the layers, the rules for events, the commands and the
  definition of done. It also adds `.mcp.json`, which starts the
  [Software Factory](https://github.com/Vercuski/SoftwareFactory)'s MCP server, so an agent can build and test the service.
- `claude` also adds `CLAUDE.md` and skills for Claude Code: `add-feature-slice`, `add-event` and `add-ef-migration`,
  and `fix-analyzer-findings` with `--source-generators`.

`AGENTS.md` ends with an optional section for planning larger features with
[GitHub Spec Kit](https://github.com/github/spec-kit) and the Software Factory's `factory-eda` preset. The template itself
doesn't depend on Spec Kit.

## Work on the template

`source/` is the template and also a working solution, so you can open, run and test it as it is. It uses SQL Server
unless you pass `-p:TemplateDatabase=PostgreSql` or `MySql`; `source/Directory.Build.props` lists the other options. In `appsettings*.json` and `compose.yaml`, lines that start
with `//~` or `#~` belong to an option that is not the default.

To check a generated solution:

```bash
dotnet new install ./source --force
template/verify-template.sh postgresql --database PostgreSql
template/smoke-aspire.sh postgresql --database PostgreSql      # starts it with Aspire
```

Checking `--ci github` needs [actionlint](https://github.com/rhysd/actionlint).

The package's version comes from git tags. To release it:

1. Add its notes to [Version history](#version-history), and merge them. nuget.org shows the README of the tagged commit.
2. Push a tag such as `v1.0.0` on `main`.
3. When the *Template* workflow of that tag is green, download its `template-package` artifact.
4. Upload the `.nupkg` from it to [nuget.org](https://www.nuget.org/packages/manage/upload).

## Version history

### v1.0.2 (2026-12-25)

- The template has its own icon on nuget.org and in Visual Studio. The generated solution does not change.

### v1.0.1 (2026-12-25)

- **`--agents`**: `AGENTS.md` ends with an optional *Spec-driven development* section, with the commands that set up
  GitHub Spec Kit and the Software Factory's `factory-eda` preset. Nothing else in the generated solution changes.

### v1.0.0 (2026-12-24)

The first release.

- **The service** publishes and handles events in vertical slices. An outbox and inbox are on by default. See
  [What you can rely on](#what-you-can-rely-on).
- **`--queue`**: RabbitMQ or Azure Service Bus, behind interfaces that let you add another provider.
- **`--database`**: SQL Server, PostgreSQL or MySQL, with EF Core.
- **`--aspire`** starts the service, its database and its queue together for local development.
- **`--ci github`** adds a pipeline that builds, scans and deploys the service, with CodeQL unless you pass
  `--codeql false`.
- **`--agents`** adds instructions and skills for coding agents.
- **`--shared-packages`** and **`--source-generators`** use the Software Factory's `Vercuski.BuildingBlocks` packages.

The queue code is tested against RabbitMQ and the Azure Service Bus emulator, not against a real Azure namespace.

## License

[MIT](https://github.com/Vercuski/EventDrivenArchitecture.Template/blob/main/LICENSE)
