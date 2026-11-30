using System.Text.Json;
using SupportTickets.Api.Models;

namespace SupportTickets.Api.Services.Importers;

public sealed class JsonTicketParser : ITicketParser
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true
    };

    public string Format => "json";

    public IReadOnlyList<CreateTicketRequest> Parse(Stream stream)
    {
        try
        {
            using var doc = JsonDocument.Parse(stream);
            JsonElement arrayElement;

            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                arrayElement = doc.RootElement;
            }
            else if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                     doc.RootElement.TryGetProperty("tickets", out var ticketsProp) &&
                     ticketsProp.ValueKind == JsonValueKind.Array)
            {
                arrayElement = ticketsProp;
            }
            else
            {
                throw new FormatException("JSON import must be a non-empty array of tickets or an object containing a 'tickets' array.");
            }

            var records = JsonSerializer.Deserialize<List<CreateTicketRequest>>(arrayElement.GetRawText(), JsonOptions);
            if (records is null || records.Count == 0)
            {
                throw new FormatException("JSON file contains no ticket records.");
            }

            return records;
        }
        catch (JsonException ex)
        {
            throw new FormatException($"Malformed JSON file: {ex.Message}", ex);
        }
    }
}
