using Microsoft.Extensions.Options;
using SupportTickets.Api.Models;

namespace SupportTickets.Api.Services;

public sealed class ImportIdempotencyOptions
{
    public int Capacity { get; set; } = 1000;
    public TimeSpan Retention { get; set; } = TimeSpan.FromHours(24);
}

public sealed class InMemoryImportIdempotencyStore : IImportIdempotencyStore
{
    private readonly Dictionary<string, ImportIdempotencyEntry> _entries = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private readonly ImportIdempotencyOptions _options;
    private readonly TimeProvider _clock;

    public InMemoryImportIdempotencyStore(IOptions<ImportIdempotencyOptions>? options = null, TimeProvider? clock = null)
    {
        _options = options?.Value ?? new();
        if (_options.Capacity <= 0 || _options.Retention <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(options), "Capacity and retention must be positive.");
        _clock = clock ?? TimeProvider.System;
    }

    public bool TryBegin(string key, out ImportIdempotencyEntry? existing, string payloadIdentity = "")
    {
        lock (_gate)
        {
            var now = _clock.GetUtcNow().UtcDateTime;
            // Pending ownership never expires. Evicting active work could process a retry twice.
            foreach (var expired in _entries.Where(p => p.Value.State == IdempotencyState.Completed &&
                         now - p.Value.UpdatedAt >= _options.Retention).Select(p => p.Key).ToArray())
                _entries.Remove(expired);

            if (_entries.TryGetValue(key, out var found))
            {
                existing = Snapshot(found);
                return false;
            }
            if (_entries.Count >= _options.Capacity)
                throw new BadHttpRequestException("Import recovery capacity reached. Retry later.", StatusCodes.Status503ServiceUnavailable);

            _entries[key] = new ImportIdempotencyEntry
            {
                PayloadIdentity = payloadIdentity,
                State = IdempotencyState.InProgress,
                UpdatedAt = now
            };
            existing = null;
            return true;
        }
    }

    public void MarkCompleted(string key, BulkImportResult result)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var entry) || entry.State != IdempotencyState.InProgress)
                throw new InvalidOperationException("Import has no active ownership.");
            entry.State = IdempotencyState.Completed;
            entry.Result = result.Clone(result.IdempotentReplay);
            entry.UpdatedAt = _clock.GetUtcNow().UtcDateTime;
        }
    }

    public void Abandon(string key)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var found) && found.State == IdempotencyState.InProgress)
                _entries.Remove(key);
        }
    }

    private static ImportIdempotencyEntry Snapshot(ImportIdempotencyEntry entry) => new()
    {
        PayloadIdentity = entry.PayloadIdentity,
        State = entry.State,
        UpdatedAt = entry.UpdatedAt,
        Result = entry.Result?.Clone(entry.Result.IdempotentReplay)
    };
}
