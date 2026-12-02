namespace SupportTickets.Api.Models;

public sealed class ImportRowError
{
    public int RecordIndex { get; set; }
    public List<string> Errors { get; set; } = new();
}

public sealed class BulkImportResult
{
    public int TotalRecords { get; set; }
    public int Successful { get; set; }
    public int Failed { get; set; }
    public int SkippedDuplicates { get; set; }
    public bool IdempotentReplay { get; set; }
    public List<Guid> ImportedTicketIds { get; set; } = new();
    public List<ImportRowError> Errors { get; set; } = new();

    public BulkImportResult CloneAsReplay() => Clone(true);

    public BulkImportResult Clone(bool replay = false) => new()
    {
        TotalRecords = TotalRecords,
        Successful = Successful,
        Failed = Failed,
        SkippedDuplicates = SkippedDuplicates,
        IdempotentReplay = replay,
        ImportedTicketIds = new List<Guid>(ImportedTicketIds),
        Errors = Errors.Select(e => new ImportRowError
        {
            RecordIndex = e.RecordIndex,
            Errors = new List<string>(e.Errors)
        }).ToList()
    };
}
