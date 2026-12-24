// Aspire AppHost: starts the database, the queue and the service together for local development, with a dashboard for
// their logs, traces and metrics. It needs Docker (or Podman). Nothing else depends on this project: the service still
// runs, tests and deploys on its own.

var builder = DistributedApplication.CreateBuilder(args);

// The data volume keeps the database between runs.
#if (HasPostgreSql)
var database = builder.AddPostgres("postgres")
    .WithDataVolume()
    .AddDatabase("servicedb");
#elif (HasMySql)
var database = builder.AddMySql("mysql")
    // Keep in step with the version in DatabaseEngine.
    .WithImageTag("8.4")
    .WithDataVolume()
    .AddDatabase("servicedb");
#else
var database = builder.AddSqlServer("sqlserver")
    .WithDataVolume()
    .AddDatabase("servicedb");
#endif

#if (HasAzureServiceBus)
// Microsoft's emulator. Aspire accepts its license for you:
// https://github.com/Azure/azure-service-bus-emulator-installer/blob/main/EMULATOR_EULA.txt
var queue = builder.AddAzureServiceBus("queue").RunAsEmulator();

// The emulator answers management requests, such as creating a topic, on another port than messages.
var management = queue.GetEndpoint("emulatorhealth");
var managementConnection = ReferenceExpression.Create(
    $"Endpoint=sb://{management.Property(EndpointProperty.Host)}:{management.Property(EndpointProperty.Port)};SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;");
#else
var queue = builder.AddRabbitMQ("queue").WithManagementPlugin();
#endif

builder.AddDotnetProject("api", "../Event-Driven-Architecture.Api/Event-Driven-Architecture.Api.csproj")
    .WithReference(database, connectionName: "Database")
    .WithReference(queue, connectionName: "Queue")
#if (HasAzureServiceBus)
    .WithEnvironment("ConnectionStrings__QueueManagement", managementConnection)
#endif
    .WaitFor(database)
    .WaitFor(queue)
    // Also checks the database and the queue.
    .WithHttpHealthCheck("/health");

builder.Build().Run();
