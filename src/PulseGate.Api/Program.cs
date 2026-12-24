using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Prometheus;
using PulseGate.Api.Models;
using PulseGate.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "PulseGate API",
        Version = "v1",
        Description = ".NET 8 API Uptime & Latency Monitor with Prometheus metrics and Kubernetes probes."
    });
});

builder.Services.AddHttpClient("PulseGateProber", client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("PulseGate-Monitor/1.0");
});

builder.Services.AddSingleton<ITargetStore, InMemoryTargetStore>();
builder.Services.AddSingleton<IEndpointProber, EndpointProber>();
builder.Services.AddHostedService<TargetMonitorWorker>();

builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy("PulseGate process is running"), tags: ["live"])
    .AddCheck("store", () => HealthCheckResult.Healthy("Target store is ready"), tags: ["ready"]);

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseSwagger();
app.UseSwaggerUI();
app.UseHttpMetrics();

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("live")
});

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

app.MapMetrics();

app.MapGet("/api/info", () => Results.Ok(new
{
    service = "PulseGate.Api",
    version = Environment.GetEnvironmentVariable("APP_VERSION") ?? "1.0.0-local",
    environment = app.Environment.EnvironmentName,
    hostname = Environment.MachineName,
    timestampUtc = DateTime.UtcNow
}))
.WithName("GetServiceInfo")
.WithOpenApi();

app.MapGet("/api/targets", (ITargetStore store) => Results.Ok(store.GetAll()))
    .WithName("GetTargets")
    .WithOpenApi();

app.MapGet("/api/targets/{id:guid}", (Guid id, ITargetStore store) =>
{
    var target = store.GetById(id);
    return target is not null ? Results.Ok(target) : Results.NotFound();
})
.WithName("GetTargetById")
.WithOpenApi();

app.MapGet("/api/targets/{id:guid}/history", (Guid id, ITargetStore store) =>
{
    var target = store.GetById(id);
    return target is not null ? Results.Ok(store.GetHistory(id)) : Results.NotFound();
})
.WithName("GetTargetHistory")
.WithOpenApi();

app.MapPost("/api/targets", async (RegisterTargetRequest request, ITargetStore store, IEndpointProber prober, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Name) ||
        !Uri.TryCreate(request.Url, UriKind.Absolute, out var uri) ||
        (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["request"] = ["Valid Name and absolute http/https Url are required."]
        });
    }

    var created = store.Add(request);
    var probed = await prober.ProbeAsync(created.Id, ct);
    return Results.Created($"/api/targets/{created.Id}", probed ?? created);
})
.WithName("RegisterTarget")
.WithOpenApi();

app.MapPost("/api/targets/{id:guid}/probe", async (Guid id, IEndpointProber prober, CancellationToken ct) =>
{
    var result = await prober.ProbeAsync(id, ct);
    return result is not null ? Results.Ok(result) : Results.NotFound();
})
.WithName("ProbeTarget")
.WithOpenApi();

app.MapDelete("/api/targets/{id:guid}", (Guid id, ITargetStore store) =>
    store.Remove(id) ? Results.NoContent() : Results.NotFound())
.WithName("DeleteTarget")
.WithOpenApi();

app.Run();

public partial class Program { }
