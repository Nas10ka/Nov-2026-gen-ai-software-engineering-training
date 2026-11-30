using SupportTickets.Api.Models;
using SupportTickets.Api.Repositories;
using SupportTickets.Api.Validators;

namespace SupportTickets.Api.Services;

public interface ITicketService
{
    (Ticket? Ticket, TicketValidationResult Validation) Create(CreateTicketRequest request, bool autoClassify);
    Ticket? GetById(Guid id);
    (IReadOnlyList<Ticket> Tickets, TicketValidationResult Validation) GetAll(TicketFilterQuery query);
    (Ticket? Ticket, TicketValidationResult Validation, bool NotFound) Update(Guid id, UpdateTicketRequest request);
    bool Delete(Guid id);
    ClassificationResponse? AutoClassify(Guid id);
}

public sealed class TicketService : ITicketService
{
    private readonly ITicketRepository _repository;
    private readonly IAutoClassificationService _classifier;

    public TicketService(ITicketRepository repository, IAutoClassificationService classifier)
    {
        _repository = repository;
        _classifier = classifier;
    }

    public (Ticket? Ticket, TicketValidationResult Validation) Create(CreateTicketRequest request, bool autoClassify)
    {
        var validation = TicketValidator.ValidateCreate(request, out var ticket);
        if (!validation.IsValid || ticket is null)
        {
            return (null, validation);
        }

        if (autoClassify || request.AutoClassify)
        {
            ApplyClassification(ticket);
        }

        var saved = _repository.Add(ticket);
        return (saved, validation);
    }

    public Ticket? GetById(Guid id) => _repository.GetById(id);

    public (IReadOnlyList<Ticket> Tickets, TicketValidationResult Validation) GetAll(TicketFilterQuery query)
    {
        var validation = new TicketValidationResult();
        TicketCategory? category = null;
        TicketPriority? priority = null;
        TicketStatus? status = null;

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            if (EnumParsing.TryParseCategory(query.Category, out var parsedCategory))
            {
                category = parsedCategory;
            }
            else
            {
                validation.AddError("category", $"Invalid category filter '{query.Category}'.");
            }
        }

        if (!string.IsNullOrWhiteSpace(query.Priority))
        {
            if (EnumParsing.TryParsePriority(query.Priority, out var parsedPriority))
            {
                priority = parsedPriority;
            }
            else
            {
                validation.AddError("priority", $"Invalid priority filter '{query.Priority}'.");
            }
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            if (EnumParsing.TryParseStatus(query.Status, out var parsedStatus))
            {
                status = parsedStatus;
            }
            else
            {
                validation.AddError("status", $"Invalid status filter '{query.Status}'.");
            }
        }

        if (!validation.IsValid)
        {
            return (Array.Empty<Ticket>(), validation);
        }

        var tickets = _repository.GetAll(category, priority, status, query.AssignedTo, query.Search);
        return (tickets, validation);
    }

    public (Ticket? Ticket, TicketValidationResult Validation, bool NotFound) Update(Guid id, UpdateTicketRequest request)
    {
        var validation = new TicketValidationResult();
        var found = false;
        var saved = _repository.Update(id, existing =>
        {
            found = true;
            validation = TicketValidator.ValidateUpdate(request, existing, out var updated);
            if (!validation.IsValid || updated is null)
            {
                return null;
            }

            updated.UpdatedAt = DateTime.UtcNow;

            if (existing.Status != TicketStatus.Resolved && updated.Status == TicketStatus.Resolved)
            {
                updated.ResolvedAt = DateTime.UtcNow;
            }
            else if (existing.Status == TicketStatus.Resolved &&
                     updated.Status is TicketStatus.New or TicketStatus.InProgress or TicketStatus.WaitingCustomer)
            {
                updated.ResolvedAt = null;
            }

            var categoryChanged = request.Category is not null && updated.Category != existing.Category;
            var priorityChanged = request.Priority is not null && updated.Priority != existing.Priority;

            if (categoryChanged || priorityChanged)
            {
                updated.ClassificationOverridden = true;
                _classifier.LogManualOverride(id, existing.Category, updated.Category, existing.Priority, updated.Priority);
            }

            return updated;
        });
        return (saved, validation, !found);
    }

    public bool Delete(Guid id) => _repository.Delete(id);

    public ClassificationResponse? AutoClassify(Guid id)
    {
        ClassificationResponse? result = null;
        var saved = _repository.Update(id, existing =>
        {
            result = ApplyClassification(existing);
            existing.UpdatedAt = DateTime.UtcNow;
            return existing;
        });
        return saved is null ? null : result;
    }

    private ClassificationResponse ApplyClassification(Ticket ticket)
    {
        var result = _classifier.Classify(ticket);
        ticket.Category = result.Category;
        ticket.Priority = result.Priority;
        ticket.ClassificationConfidence = result.Confidence;
        ticket.ClassificationReasoning = result.Reasoning;
        ticket.ClassificationKeywords = result.KeywordsFound;
        ticket.ClassificationOverridden = false;
        return result;
    }
}
