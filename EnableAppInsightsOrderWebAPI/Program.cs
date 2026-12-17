using Azure.Monitor.OpenTelemetry.AspNetCore;
using OpenTelemetry.Resources;
using System.Diagnostics;
using System.Diagnostics.Metrics;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

//builder.Services.AddOpenTelemetry().UseAzureMonitor();


builder.Services.AddOpenTelemetry()
    .UseAzureMonitor(options =>
    {
        options.ConnectionString =
            builder.Configuration["ApplicationInsights:ConnectionString"];

        // 1.0 = collect everything. Lower it in high-traffic production apps.
        options.SamplingRatio = 1.0f;
    })
    // Shows up as the node name on the Application Map
    .ConfigureResource(resource => resource.AddService("orders-api"))
    // Our own spans and metrics
    .WithTracing(tracing => tracing.AddSource(OrdersTelemetry.SourceName))
    .WithMetrics(metrics => metrics.AddMeter(OrdersTelemetry.SourceName));


var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();


app.MapGet("/", () => "Hello DotNetMirror!");

app.MapGet("/orders/{id:int}", async (int id, ILogger<Program> logger) =>
{
    // Custom span, appears inside the request in the end-to-end view
    using var activity = OrdersTelemetry.Source.StartActivity("LoadOrder");
    activity?.SetTag("order.id", id);

    logger.LogInformation("Fetching order {OrderId}", id);

    await Task.Delay(Random.Shared.Next(50, 300)); // simulate work
    OrdersTelemetry.OrdersViewed.Add(1);

    return Results.Ok(new { id, status = "Shipped" });
});

app.MapGet("/orders/fail", (ILogger<Program> logger) =>
{
    logger.LogWarning("About to simulate a failure");
    throw new InvalidOperationException("Payment gateway timed out (demo)");
});

app.Run();


// Central place for our custom telemetry primitives
static class OrdersTelemetry
{
    public const string SourceName = "DotNetMirror.Orders";

    public static readonly ActivitySource Source = new(SourceName);

    private static readonly Meter Meter = new(SourceName);
    public static readonly Counter<int> OrdersViewed =
        Meter.CreateCounter<int>("orders.viewed");
}