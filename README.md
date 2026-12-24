# Event-Driven Architecture Template

A .NET 11 service that publishes and handles events through a queue you can swap: **RabbitMQ** by default, or
**Azure Service Bus**. Your code never sees which one it is.

> **Status:** this is the working solution that the `dotnet new` template will be made from. It is not on nuget.org yet.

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
source/
├─ EventDrivenArchitecture.Contracts/       The events. No dependencies, so other services can reference it.
├─ EventDrivenArchitecture.Domain/          Entities, and the messaging interfaces your code uses.
├─ EventDrivenArchitecture.Infrastructure/  Database, outbox, queue providers, health checks, correlation IDs.
├─ EventDrivenArchitecture.Api/             The feature slices (Features/<Feature>/<UseCase>.cs) and the host.
└─ EventDrivenArchitecture.Tests/           Architecture, unit and order flow tests.
```

## Run it

You need the .NET 11 SDK and Docker. In `source/`, choose a password for the local database (at least 8 characters,
with upper case, lower case and digits), then start the database and RabbitMQ:

```bash
export SQL_PASSWORD='<password>'
export ConnectionStrings__Database="Server=localhost;Database=EventDrivenArchitecture;User ID=sa;Password=$SQL_PASSWORD;Encrypt=True;TrustServerCertificate=True"
docker compose up --detach --wait
```

In PowerShell, set the same two variables with `$env:SQL_PASSWORD = '...'` and `$env:ConnectionStrings__Database = "..."`.

Create the tables, then run the service:

```bash
dotnet tool install --global dotnet-ef
dotnet ef migrations add Initial -p EventDrivenArchitecture.Infrastructure -s EventDrivenArchitecture.Api -o Persistence/Migrations
dotnet ef database update -p EventDrivenArchitecture.Infrastructure -s EventDrivenArchitecture.Api
dotnet run --project EventDrivenArchitecture.Api --launch-profile http
```

Open http://localhost:5210/scalar, place an order, and get it again: its status is `Confirmed`. RabbitMQ's own page is
at http://localhost:15672 (`guest` / `guest`).

## What you can rely on

The order flow tests check each of these on both queue providers, with a real queue and SQL Server.

- **No lost events.** An event is saved in the same transaction as your data (the outbox) and sent afterwards. If the
  queue is down, requests still succeed and the events follow when it is back.
- **Repeated messages are ignored.** The service remembers the messages it has handled (the inbox).
- **Failures are retried**, with the waits in `Messaging:RetryDelays`. After the last one the event becomes a *dead
  letter*, in the table `messaging.wolverine_dead_letters`. Fix the cause, set `replayable = 1` on the row, and the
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
docker build . -f EventDrivenArchitecture.Api/Dockerfile -t eventdrivenarchitecture-api
```

The tests accept the license of Microsoft's [Azure Service Bus emulator](https://github.com/Azure/azure-service-bus-emulator-installer/blob/main/EMULATOR_EULA.txt).
The first run downloads about 3 GB of images.

The version comes from git tags such as `v1.0.0`, through [MinVer](https://github.com/adamralph/minver).

## License

[MIT](LICENSE)
