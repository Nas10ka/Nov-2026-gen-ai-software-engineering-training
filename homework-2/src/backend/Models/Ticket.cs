namespace SupportTickets.Api.Models;

public sealed class Ticket
{
    public Guid Id { get; set; }
    public string CustomerId { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public TicketCategory Category { get; set; } = TicketCategory.Other;
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
    public TicketStatus Status { get; set; } = TicketStatus.New;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public string? AssignedTo { get; set; }
    public List<string> Tags { get; set; } = new();
    public TicketMetadata Metadata { get; set; } = new();

    public double? ClassificationConfidence { get; set; }
    public string? ClassificationReasoning { get; set; }
    public List<string> ClassificationKeywords { get; set; } = new();
    public bool ClassificationOverridden { get; set; }

    public Ticket Clone() => new()
    {
        Id = Id,
        CustomerId = CustomerId,
        CustomerEmail = CustomerEmail,
        CustomerName = CustomerName,
        Subject = Subject,
        Description = Description,
        Category = Category,
        Priority = Priority,
        Status = Status,
        CreatedAt = CreatedAt,
        UpdatedAt = UpdatedAt,
        ResolvedAt = ResolvedAt,
        AssignedTo = AssignedTo,
        Tags = new List<string>(Tags),
        Metadata = Metadata.Clone(),
        ClassificationConfidence = ClassificationConfidence,
        ClassificationReasoning = ClassificationReasoning,
        ClassificationKeywords = new List<string>(ClassificationKeywords),
        ClassificationOverridden = ClassificationOverridden
    };
}
