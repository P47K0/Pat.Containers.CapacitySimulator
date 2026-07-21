using Pat.Containers.CapacitySimulator.Models;
using Pat.Containers.CapacitySimulator.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<SimulationCoordinator>();
builder.Services.AddHostedService<CapacitySimulationBackgroundService>();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

var simulation = app.MapGroup("/api/simulation");

simulation.MapPost("/start", (SimulationRequest request, SimulationCoordinator coordinator) =>
{
    var result = coordinator.TryStart(request);

    return result.Success
        ? Results.Accepted("/api/simulation/status", result.Status)
        : Results.Conflict(result);
}).AddEndpointFilter<ApiKeyFilter>();

simulation.MapPost("/stop", (SimulationCoordinator coordinator) =>
{
    var result = coordinator.TryStop();

    return result.Success
        ? Results.Ok(result.Status)
        : Results.BadRequest(result);
}).AddEndpointFilter<ApiKeyFilter>();

simulation.MapGet("/status", (SimulationCoordinator coordinator) =>
{
    return Results.Ok(coordinator.GetStatus());
});

app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    service = "capacity-simulator",
    utcTime = DateTimeOffset.UtcNow
}));


app.Run();