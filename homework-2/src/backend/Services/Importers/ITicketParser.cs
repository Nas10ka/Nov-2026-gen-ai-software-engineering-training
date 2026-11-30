using SupportTickets.Api.Models;

namespace SupportTickets.Api.Services.Importers;

public interface ITicketParser
{
    string Format { get; }
    IReadOnlyList<CreateTicketRequest> Parse(Stream stream);
}
