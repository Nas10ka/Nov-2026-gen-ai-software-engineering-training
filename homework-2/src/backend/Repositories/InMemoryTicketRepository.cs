using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SupportTickets.Api.Models;

namespace SupportTickets.Api.Repositories;

public sealed class InMemoryTicketRepository : ITicketRepository
{
    private readonly ConcurrentDictionary<Guid, Ticket> _tickets = new();
    private readonly Dictionary<string, HashSet<Guid>> _fingerprints = new();
    private readonly Lock _writeLock = new();

    public int Count => _tickets.Count;

    public Ticket Add(Ticket ticket)
    {
        var copy = ticket.Clone();
        var fp = ComputeFingerprint(copy.CustomerEmail, copy.Subject, copy.Description);
        lock (_writeLock)
        {
            _tickets[copy.Id] = copy;
            AddFingerprint(fp, copy.Id);
        }
        return copy.Clone();
    }

    public bool TryAddUnique(Ticket ticket, bool allowDuplicates, out Guid existingTicketId)
    {
        var copy = ticket.Clone();
        var fp = ComputeFingerprint(copy.CustomerEmail, copy.Subject, copy.Description);

        lock (_writeLock)
        {
            if (!allowDuplicates && _fingerprints.TryGetValue(fp, out var owners))
            {
                existingTicketId = owners.First();
                return false;
            }

            _tickets[copy.Id] = copy;
            AddFingerprint(fp, copy.Id);
            existingTicketId = copy.Id;
            return true;
        }
    }

    public Ticket? GetById(Guid id)
    {
        return _tickets.TryGetValue(id, out var ticket) ? ticket.Clone() : null;
    }

    public IReadOnlyList<Ticket> GetAll(
        TicketCategory? category = null,
        TicketPriority? priority = null,
        TicketStatus? status = null,
        string? assignedTo = null,
        string? search = null)
    {
        IEnumerable<Ticket> query = _tickets.Values;

        if (category.HasValue)
        {
            query = query.Where(t => t.Category == category.Value);
        }

        if (priority.HasValue)
        {
            query = query.Where(t => t.Priority == priority.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(t => t.Status == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(assignedTo))
        {
            var agent = assignedTo.Trim();
            query = query.Where(t => string.Equals(t.AssignedTo, agent, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(t =>
                t.Subject.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                t.Description.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                t.CustomerName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                t.CustomerEmail.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                t.CustomerId.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                t.Tags.Any(tag => tag.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        return query
            .OrderByDescending(t => t.CreatedAt)
            .ThenBy(t => t.Id)
            .Select(t => t.Clone())
            .ToList();
    }

    public Ticket? Update(Ticket ticket)
    {
        lock (_writeLock)
        {
            if (!_tickets.TryGetValue(ticket.Id, out var existing))
            {
                return null;
            }

            var oldFp = ComputeFingerprint(existing.CustomerEmail, existing.Subject, existing.Description);
            var newFp = ComputeFingerprint(ticket.CustomerEmail, ticket.Subject, ticket.Description);

            if (!string.Equals(oldFp, newFp, StringComparison.Ordinal))
            {
                RemoveFingerprint(oldFp, ticket.Id);
                AddFingerprint(newFp, ticket.Id);
            }

            var copy = ticket.Clone();
            _tickets[copy.Id] = copy;
            return copy.Clone();
        }
    }

    public bool Delete(Guid id)
    {
        lock (_writeLock)
        {
            if (!_tickets.TryRemove(id, out var removed))
            {
                return false;
            }

            var fp = ComputeFingerprint(removed.CustomerEmail, removed.Subject, removed.Description);
            RemoveFingerprint(fp, id);

            return true;
        }
    }

    // Synchronous transforms serialize read/validate/write against deletes and other updates.
    // Never pass asynchronous work or external I/O into this boundary.
    public Ticket? Update(Guid id, Func<Ticket, Ticket?> transform)
    {
        lock (_writeLock)
        {
            if (!_tickets.TryGetValue(id, out var existing)) return null;
            var updated = transform(existing.Clone());
            return updated is null ? null : Update(updated);
        }
    }

    private void AddFingerprint(string fingerprint, Guid id)
    {
        if (!_fingerprints.TryGetValue(fingerprint, out var owners))
            _fingerprints[fingerprint] = owners = new HashSet<Guid>();
        owners.Add(id);
    }

    private void RemoveFingerprint(string fingerprint, Guid id)
    {
        if (_fingerprints.TryGetValue(fingerprint, out var owners))
        {
            owners.Remove(id);
            if (owners.Count == 0) _fingerprints.Remove(fingerprint);
        }
    }

    public static string ComputeFingerprint(string customerEmail, string subject, string description)
    {
        var normalized = JsonSerializer.Serialize(new[] {
            customerEmail.Trim().ToLowerInvariant(),
            subject.Trim().ToLowerInvariant(),
            description.Trim().ToLowerInvariant()
        });

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexStringLower(hash);
    }
}
