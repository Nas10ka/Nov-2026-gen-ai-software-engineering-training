using SupportTickets.Api.Models;

namespace SupportTickets.Api.Services;

public interface IAutoClassificationService
{
    ClassificationResponse Classify(Ticket ticket);
    void LogManualOverride(
        Guid ticketId,
        TicketCategory previousCategory,
        TicketCategory newCategory,
        TicketPriority previousPriority,
        TicketPriority newPriority);
}
