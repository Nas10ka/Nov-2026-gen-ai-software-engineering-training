using System.Collections.Concurrent;
using SupportTickets.Api.Models;

namespace SupportTickets.Api.Services;

public sealed class InMemoryImportIdempotencyStore : IImportIdempotencyStore
{
    private readonly ConcurrentDictionary<string, ImportIdempotencyEntry> _entries = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();

    public bool TryBegin(string key, out ImportIdempotencyEntry? existing)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var found))
            {
                existing = found;
                return false;
            }

            _entries[key] = new ImportIdempotencyEntry
            {
                State = IdempotencyState.InProgress,
                UpdatedAt = DateTime.UtcNow
            };
            existing = null;
            return true;
        }
    }

    public void MarkCompleted(string key, BulkImportResult result)
    {
        lock (_gate)
        {
            _entries[key] = new ImportIdempotencyEntry
            {
                State = IdempotencyState.Completed,
                Result = result,
                UpdatedAt = DateTime.UtcNow
            };
        }
    }

    public void Abandon(string key)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var found) && found.State == IdempotencyState.InProgress)
            {
                _entries.TryRemove(key, out _);
            }
        }
    }
}
