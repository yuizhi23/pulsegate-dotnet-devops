using System.Collections.Concurrent;
using System.Diagnostics;
using Prometheus;
using PulseGate.Api.Models;

namespace PulseGate.Api.Services;

public interface ITargetStore
{
    IReadOnlyList<MonitoredTarget> GetAll();
    MonitoredTarget? GetById(Guid id);
    MonitoredTarget Add(RegisterTargetRequest request);
    bool Remove(Guid id);
    void UpdateResult(Guid id, bool isUp, int? statusCode, double latencyMs, string? error);
    IReadOnlyList<CheckHistoryEntry> GetHistory(Guid id);
}

public sealed class InMemoryTargetStore : ITargetStore
{
    private readonly ConcurrentDictionary<Guid, MonitoredTarget> _targets = new();
    private readonly ConcurrentDictionary<Guid, ConcurrentQueue<CheckHistoryEntry>> _history = new();

    private static readonly Gauge TargetUpGauge = Metrics.CreateGauge(
        "pulsegate_target_up",
        "Whether the monitored API target is up (1) or down (0).",
        new GaugeConfiguration { LabelNames = ["name", "environment"] });

    private static readonly Gauge TargetLatencyGauge = Metrics.CreateGauge(
        "pulsegate_target_latency_ms",
        "Latest HTTP response latency in milliseconds for a monitored target.",
        new GaugeConfiguration { LabelNames = ["name", "environment"] });

    public InMemoryTargetStore()
    {
        Add(new RegisterTargetRequest("GitHub API", "https://api.github.com", "external"));
        Add(new RegisterTargetRequest("HTTPBin Status", "https://httpbin.org/status/200", "staging"));
    }

    public IReadOnlyList<MonitoredTarget> GetAll() =>
        _targets.Values.OrderBy(t => t.Name).ToList();

    public MonitoredTarget? GetById(Guid id) =>
        _targets.TryGetValue(id, out var target) ? target : null;

    public MonitoredTarget Add(RegisterTargetRequest request)
    {
        var env = string.IsNullOrWhiteSpace(request.Environment) ? "production" : request.Environment.Trim().ToLowerInvariant();
        var target = new MonitoredTarget(
            Guid.NewGuid(),
            request.Name.Trim(),
            request.Url.Trim(),
            env,
            "Pending",
            null,
            null,
            null,
            null
        );

        _targets[target.Id] = target;
        _history[target.Id] = new ConcurrentQueue<CheckHistoryEntry>();
        return target;
    }

    public bool Remove(Guid id)
    {
        if (!_targets.TryRemove(id, out var removed))
            return false;

        _history.TryRemove(id, out _);
        TargetUpGauge.RemoveLabelled(removed.Name, removed.Environment);
        TargetLatencyGauge.RemoveLabelled(removed.Name, removed.Environment);
        return true;
    }

    public void UpdateResult(Guid id, bool isUp, int? statusCode, double latencyMs, string? error)
    {
        if (!_targets.TryGetValue(id, out var current))
            return;

        var now = DateTime.UtcNow;
        var updated = current with
        {
            Status = isUp ? "Up" : "Down",
            LastStatusCode = statusCode,
            LastLatencyMs = Math.Round(latencyMs, 2),
            LastCheckedUtc = now,
            LastError = error
        };

        _targets[id] = updated;

        TargetUpGauge.WithLabels(updated.Name, updated.Environment).Set(isUp ? 1 : 0);
        TargetLatencyGauge.WithLabels(updated.Name, updated.Environment).Set(updated.LastLatencyMs ?? 0);

        var queue = _history.GetOrAdd(id, _ => new ConcurrentQueue<CheckHistoryEntry>());
        queue.Enqueue(new CheckHistoryEntry(now, isUp, statusCode, updated.LastLatencyMs ?? 0, error));
        while (queue.Count > 20 && queue.TryDequeue(out _)) { }
    }

    public IReadOnlyList<CheckHistoryEntry> GetHistory(Guid id) =>
        _history.TryGetValue(id, out var queue) ? queue.Reverse().ToList() : [];
}

public interface IEndpointProber
{
    Task<MonitoredTarget?> ProbeAsync(Guid targetId, CancellationToken ct = default);
}

public sealed class EndpointProber(
    ITargetStore store,
    IHttpClientFactory httpClientFactory,
    ILogger<EndpointProber> logger) : IEndpointProber
{
    public async Task<MonitoredTarget?> ProbeAsync(Guid targetId, CancellationToken ct = default)
    {
        var target = store.GetById(targetId);
        if (target is null) return null;

        var client = httpClientFactory.CreateClient("PulseGateProber");
        var sw = Stopwatch.StartNew();

        try
        {
            using var response = await client.GetAsync(target.Url, ct);
            sw.Stop();

            var isUp = (int)response.StatusCode is >= 200 and < 400;
            store.UpdateResult(target.Id, isUp, (int)response.StatusCode, sw.Elapsed.TotalMilliseconds,
                isUp ? null : $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}");
        }
        catch (Exception ex)
        {
            sw.Stop();
            logger.LogWarning(ex, "Probe failed for {TargetName} ({TargetUrl})", target.Name, target.Url);
            store.UpdateResult(target.Id, false, null, sw.Elapsed.TotalMilliseconds, ex.Message);
        }

        return store.GetById(targetId);
    }
}

public sealed class TargetMonitorWorker(
    ITargetStore store,
    IEndpointProber prober,
    ILogger<TargetMonitorWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("PulseGate background monitor started.");

        // Short delay so Kestrel finishes binding before initial probes run
        await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            var targets = store.GetAll();
            await Task.WhenAll(targets.Select(t => prober.ProbeAsync(t.Id, stoppingToken)));
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
    }
}
