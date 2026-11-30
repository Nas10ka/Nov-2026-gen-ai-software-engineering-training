using SupportTickets.Api.Models;

namespace SupportTickets.Api.Services;

public enum IdempotencyState
{
    InProgress,
    Completed
}

public sealed class ImportIdempotencyEntry
{
    public string PayloadIdentity { get; set; } = "";
    public IdempotencyState State { get; set; }
    public BulkImportResult? Result { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public interface IImportIdempotencyStore
{
    bool TryBegin(string key, out ImportIdempotencyEntry? existing, string payloadIdentity = "");
    void MarkCompleted(string key, BulkImportResult result);
    void Abandon(string key);
}
