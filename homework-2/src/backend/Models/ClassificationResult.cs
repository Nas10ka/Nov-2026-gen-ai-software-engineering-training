namespace SupportTickets.Api.Models;

public sealed class ClassificationResponse
{
    public Guid TicketId { get; set; }
    public TicketCategory Category { get; set; }
    public TicketPriority Priority { get; set; }
    public double Confidence { get; set; }
    public string Reasoning { get; set; } = string.Empty;
    public List<string> KeywordsFound { get; set; } = new();
    public DateTime ClassifiedAt { get; set; }
}
