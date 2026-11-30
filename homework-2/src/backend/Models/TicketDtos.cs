namespace SupportTickets.Api.Models;

public sealed class TicketMetadataDto
{
    public string? Source { get; set; }
    public string? Browser { get; set; }
    public string? DeviceType { get; set; }
}

public sealed class CreateTicketRequest
{
    public string? CustomerId { get; set; }
    public string? CustomerEmail { get; set; }
    public string? CustomerName { get; set; }
    public string? Subject { get; set; }
    public string? Description { get; set; }
    public string? Category { get; set; }
    public string? Priority { get; set; }
    public string? Status { get; set; }
    public string? AssignedTo { get; set; }
    public List<string>? Tags { get; set; }
    public TicketMetadataDto? Metadata { get; set; }
    public bool AutoClassify { get; set; }
}

public sealed class UpdateTicketRequest
{
    public string? CustomerId { get; set; }
    public string? CustomerEmail { get; set; }
    public string? CustomerName { get; set; }
    public string? Subject { get; set; }
    public string? Description { get; set; }
    public string? Category { get; set; }
    public string? Priority { get; set; }
    public string? Status { get; set; }
    public string? AssignedTo { get; set; }
    public bool ClearAssignedTo { get; set; }
    public List<string>? Tags { get; set; }
    public TicketMetadataDto? Metadata { get; set; }
}

public sealed class TicketFilterQuery
{
    public string? Category { get; set; }
    public string? Priority { get; set; }
    public string? Status { get; set; }
    public string? AssignedTo { get; set; }
    public string? Search { get; set; }
}

public sealed class ApiErrorResponse
{
    public string Error { get; set; } = string.Empty;
    public Dictionary<string, List<string>>? Details { get; set; }
    public string? TraceId { get; set; }
}
