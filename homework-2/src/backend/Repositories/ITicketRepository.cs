using SupportTickets.Api.Models;

namespace SupportTickets.Api.Repositories;

public interface ITicketRepository
{
    Ticket Add(Ticket ticket);
    bool TryAddUnique(Ticket ticket, bool allowDuplicates, out Guid existingTicketId);
    Ticket? GetById(Guid id);
    IReadOnlyList<Ticket> GetAll(
        TicketCategory? category = null,
        TicketPriority? priority = null,
        TicketStatus? status = null,
        string? assignedTo = null,
        string? search = null);
    Ticket? Update(Ticket ticket);
    Ticket? Update(Guid id, Func<Ticket, Ticket?> transform);
    bool Delete(Guid id);
    int Count { get; }
}
