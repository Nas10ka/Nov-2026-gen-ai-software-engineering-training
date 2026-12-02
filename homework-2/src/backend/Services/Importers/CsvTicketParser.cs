using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using SupportTickets.Api.Models;

namespace SupportTickets.Api.Services.Importers;

public sealed class CsvTicketParser : ITicketParser
{
    private static readonly string[] RequiredHeaders =
    [
        "customer_id",
        "customer_email",
        "customer_name",
        "subject",
        "description"
    ];

    public string Format => "csv";

    public IReadOnlyList<CreateTicketRequest> Parse(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var content = reader.ReadToEnd();
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new FormatException("CSV file is empty.");
        }

        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = true,
            PrepareHeaderForMatch = args => args.Header.Trim().ToLowerInvariant(),
            TrimOptions = TrimOptions.Trim,
            IgnoreBlankLines = true,
            BadDataFound = args => throw new FormatException($"Malformed CSV syntax near row {args.Context.Parser?.Row ?? 0}."),
            MissingFieldFound = null
        };

        using var stringReader = new StringReader(content);
        using var csv = new CsvReader(stringReader, config);

        try
        {
            if (!csv.Read() || !csv.ReadHeader() || csv.HeaderRecord is null)
            {
                throw new FormatException("CSV file is missing a header row.");
            }

            var headers = csv.HeaderRecord
                .Select(h => h.Trim().ToLowerInvariant())
                .ToArray();

            var missingHeaders = RequiredHeaders
                .Where(req => !headers.Contains(req, StringComparer.OrdinalIgnoreCase))
                .ToList();

            if (missingHeaders.Count > 0)
            {
                throw new FormatException($"CSV is missing required header(s): {string.Join(", ", missingHeaders)}.");
            }

            var records = new List<CreateTicketRequest>();
            while (csv.Read())
            {
                if (csv.Parser.Count != headers.Length)
                {
                    throw new FormatException($"Malformed CSV row {csv.Parser.Row}: expected {headers.Length} columns, found {csv.Parser.Count}.");
                }

                var tagsRaw = NullIfEmpty(GetOptionalField(csv, "tags"));
                var tags = string.IsNullOrEmpty(tagsRaw)
                    ? new List<string>()
                    : tagsRaw.Split([';', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

                var source = NullIfEmpty(GetOptionalField(csv, "source"));
                var browser = NullIfEmpty(GetOptionalField(csv, "browser"));
                var deviceType = NullIfEmpty(GetOptionalField(csv, "device_type"));

                TicketMetadataDto? metadata = (source is not null || browser is not null || deviceType is not null)
                    ? new TicketMetadataDto
                    {
                        Source = source,
                        Browser = browser,
                        DeviceType = deviceType
                    }
                    : null;

                records.Add(new CreateTicketRequest
                {
                    CustomerId = GetOptionalField(csv, "customer_id"),
                    CustomerEmail = GetOptionalField(csv, "customer_email"),
                    CustomerName = GetOptionalField(csv, "customer_name"),
                    Subject = GetOptionalField(csv, "subject"),
                    Description = GetOptionalField(csv, "description"),
                    Category = NullIfEmpty(GetOptionalField(csv, "category")),
                    Priority = NullIfEmpty(GetOptionalField(csv, "priority")),
                    Status = NullIfEmpty(GetOptionalField(csv, "status")),
                    AssignedTo = NullIfEmpty(GetOptionalField(csv, "assigned_to")),
                    Tags = tags,
                    Metadata = metadata
                });
            }

            if (records.Count == 0)
            {
                throw new FormatException("CSV file contains headers but no ticket records.");
            }

            return records;
        }
        catch (CsvHelperException ex)
        {
            throw new FormatException($"Malformed CSV file: {ex.Message}", ex);
        }
    }

    private static string? GetOptionalField(CsvReader csv, string name)
    {
        return csv.TryGetField<string>(name, out var value) ? value : null;
    }

    private static string? NullIfEmpty(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
