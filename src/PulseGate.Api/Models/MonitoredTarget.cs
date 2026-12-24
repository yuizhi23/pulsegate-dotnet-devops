namespace PulseGate.Api.Models;

public record MonitoredTarget(
    Guid Id,
    string Name,
    string Url,
    string Environment,
    string Status,
    int? LastStatusCode,
    double? LastLatencyMs,
    DateTime? LastCheckedUtc,
    string? LastError
);

public record RegisterTargetRequest(
    string Name,
    string Url,
    string? Environment
);

public record CheckHistoryEntry(
    DateTime CheckedAtUtc,
    bool IsUp,
    int? StatusCode,
    double LatencyMs,
    string? Error
);
