using SupportTickets.Api.Models;
using SupportTickets.Api.Repositories;
using SupportTickets.Api.Validators;

namespace SupportTickets.Api.Services.Importers;

public interface IBulkImportService
{
    Task<BulkImportExecutionResult> ImportAsync(
        Stream sourceStream,
        string? fileName,
        string? contentType,
        string? explicitFormat,
        bool autoClassify,
        bool allowDuplicates,
        string? idempotencyKey,
        CancellationToken cancellationToken = default);
}

public sealed class BulkImportExecutionResult
{
    public BulkImportResult Result { get; init; } = new();
    public bool IsConflict { get; init; }
    public string? ConflictMessage { get; init; }
}

public sealed class BulkImportService : IBulkImportService
{
    private readonly IEnumerable<ITicketParser> _parsers;
    private readonly ITicketRepository _repository;
    private readonly IAutoClassificationService _classifier;
    private readonly IImportIdempotencyStore _idempotencyStore;
    private readonly ILogger<BulkImportService> _logger;

    public BulkImportService(
        IEnumerable<ITicketParser> parsers,
        ITicketRepository repository,
        IAutoClassificationService classifier,
        IImportIdempotencyStore idempotencyStore,
        ILogger<BulkImportService> logger)
    {
        _parsers = parsers;
        _repository = repository;
        _classifier = classifier;
        _idempotencyStore = idempotencyStore;
        _logger = logger;
    }

    public async Task<BulkImportExecutionResult> ImportAsync(
        Stream sourceStream,
        string? fileName,
        string? contentType,
        string? explicitFormat,
        bool autoClassify,
        bool allowDuplicates,
        string? idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        var format = ResolveFormat(fileName, contentType, explicitFormat);
        var parser = _parsers.FirstOrDefault(p => string.Equals(p.Format, format, StringComparison.OrdinalIgnoreCase))
            ?? throw new FormatException($"Unsupported import format '{format ?? "unknown"}'. Supported formats: csv, json, xml.");

        var normalizedKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        if (normalizedKey is not null && !_idempotencyStore.TryBegin(normalizedKey, out var existing))
        {
            if (existing?.State == IdempotencyState.Completed && existing.Result is not null)
            {
                _logger.LogInformation("Idempotent import replay for key {IdempotencyKey}", normalizedKey);
                return new BulkImportExecutionResult
                {
                    Result = existing.Result.CloneAsReplay()
                };
            }

            return new BulkImportExecutionResult
            {
                IsConflict = true,
                ConflictMessage = "An import with this Idempotency-Key is currently in progress."
            };
        }

        try
        {
            // Buffer entire upload into memory before parsing or writing any tickets so aborted mid-stream transfers commit 0 records.
            using var buffer = new MemoryStream();
            await sourceStream.CopyToAsync(buffer, cancellationToken);
            if (buffer.Length == 0)
            {
                throw new FormatException("Uploaded file or request body is empty.");
            }
            buffer.Position = 0;

            var parsedRecords = parser.Parse(buffer);
            var summary = new BulkImportResult
            {
                TotalRecords = parsedRecords.Count
            };

            for (var i = 0; i < parsedRecords.Count; i++)
            {
                var validation = TicketValidator.ValidateCreate(parsedRecords[i], out var ticket);
                if (!validation.IsValid || ticket is null)
                {
                    summary.Failed++;
                    summary.Errors.Add(new ImportRowError
                    {
                        RecordIndex = i + 1,
                        Errors = validation.Errors.SelectMany(kv => kv.Value).ToList()
                    });
                    continue;
                }

                if (autoClassify)
                {
                    var classification = _classifier.Classify(ticket);
                    ticket.Category = classification.Category;
                    ticket.Priority = classification.Priority;
                    ticket.ClassificationConfidence = classification.Confidence;
                    ticket.ClassificationReasoning = classification.Reasoning;
                    ticket.ClassificationKeywords = classification.KeywordsFound;
                    ticket.ClassificationOverridden = false;
                }

                if (_repository.TryAddUnique(ticket, allowDuplicates, out _))
                {
                    summary.Successful++;
                    summary.ImportedTicketIds.Add(ticket.Id);
                }
                else
                {
                    summary.SkippedDuplicates++;
                }
            }

            if (normalizedKey is not null)
            {
                _idempotencyStore.MarkCompleted(normalizedKey, summary);
            }

            _logger.LogInformation(
                "Bulk {Format} import completed: Total={Total}, Successful={Successful}, Failed={Failed}, SkippedDuplicates={Skipped}",
                format, summary.TotalRecords, summary.Successful, summary.Failed, summary.SkippedDuplicates);

            return new BulkImportExecutionResult { Result = summary };
        }
        catch
        {
            if (normalizedKey is not null)
            {
                _idempotencyStore.Abandon(normalizedKey);
            }
            throw;
        }
    }

    public static string? ResolveFormat(string? fileName, string? contentType, string? explicitFormat)
    {
        if (!string.IsNullOrWhiteSpace(explicitFormat))
        {
            return explicitFormat.Trim().TrimStart('.').ToLowerInvariant();
        }

        if (!string.IsNullOrWhiteSpace(fileName))
        {
            var ext = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
            if (!string.IsNullOrEmpty(ext))
            {
                return ext;
            }
        }

        if (!string.IsNullOrWhiteSpace(contentType))
        {
            var media = contentType.Split(';')[0].Trim().ToLowerInvariant();
            return media switch
            {
                "text/csv" or "application/csv" => "csv",
                "application/json" or "text/json" => "json",
                "application/xml" or "text/xml" => "xml",
                _ => null
            };
        }

        return null;
    }
}
