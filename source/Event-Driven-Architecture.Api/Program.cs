// Application entry point: configures the services and the HTTP pipeline, then runs the API and its event handlers.
// AddSlices / MapSlices find every endpoint; AddInfrastructureRegistration finds every event handler.

using System.Text.Json.Serialization;
using Event_Driven_Architecture.Api;
using Event_Driven_Architecture.Api.Common;
using Event_Driven_Architecture.Infrastructure;
#if (IncludeAspire)
using Event_Driven_Architecture.ServiceDefaults;
#endif
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddInfrastructureRegistration(EventCatalogRegistration.CreateEventCatalog(), typeof(Program).Assembly);
#if (IncludeAspire)
// After AddInfrastructureRegistration(), which clears the logging providers registered before it.
builder.AddServiceDefaults();
#endif

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
#if (SourceGenerators)
builder.Services.AddSlices();
#else
builder.Services.AddSlices(typeof(Program).Assembly);
#endif

var app = builder.Build();

// The OpenAPI document (/openapi/v1.json) and the Scalar API reference (/scalar) are for development only.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options => options.WithTitle("Event-Driven-Architecture API"));
}

// The correlation ID middleware runs first, so error responses and every log entry carry the ID.
app.UseCorrelationIdMiddleware();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.AddInfrastructureApplicationRegistration();
app.UseHttpsRedirection();

app.MapSlices();

await app.RunAsync();
