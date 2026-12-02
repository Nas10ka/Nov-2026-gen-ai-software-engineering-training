using System.Net.Mail;
using System.Text.RegularExpressions;
using SupportTickets.Api.Models;

namespace SupportTickets.Api.Validators;

public sealed class TicketValidationResult
{
    public bool IsValid => Errors.Count == 0;
    public Dictionary<string, List<string>> Errors { get; } = new(StringComparer.OrdinalIgnoreCase);

    public void AddError(string field, string message)
    {
        if (!Errors.TryGetValue(field, out var list))
        {
            list = new List<string>();
            Errors[field] = list;
        }
        list.Add(message);
    }
}

public static partial class TicketValidator
{
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]{2,}$", RegexOptions.Compiled)]
    private static partial Regex EmailRegex();

    public static TicketValidationResult ValidateCreate(
        CreateTicketRequest? request,
        out Ticket? ticket)
    {
        var result = new TicketValidationResult();
        ticket = null;

        if (request is null)
        {
            result.AddError("record", "Ticket record must be an object, not null.");
            return result;
        }

        var customerId = NormalizeRequiredString(request.CustomerId, "customer_id", "Customer ID is required.", result);
        var customerEmail = ValidateEmail(request.CustomerEmail, result);
        var customerName = NormalizeRequiredString(request.CustomerName, "customer_name", "Customer name is required.", result);
        var subject = ValidateLength(request.Subject, "subject", 1, 200, "Subject", result);
        var description = ValidateLength(request.Description, "description", 10, 2000, "Description", result);

        var category = TicketCategory.Other;
        if (request.Category is not null && !EnumParsing.TryParseCategory(request.Category, out category))
        {
            result.AddError("category", $"Invalid category '{request.Category}'. Allowed: account_access, technical_issue, billing_question, feature_request, bug_report, other.");
        }

        var priority = TicketPriority.Medium;
        if (request.Priority is not null && !EnumParsing.TryParsePriority(request.Priority, out priority))
        {
            result.AddError("priority", $"Invalid priority '{request.Priority}'. Allowed: urgent, high, medium, low.");
        }

        var status = TicketStatus.New;
        if (request.Status is not null && !EnumParsing.TryParseStatus(request.Status, out status))
        {
            result.AddError("status", $"Invalid status '{request.Status}'. Allowed: new, in_progress, waiting_customer, resolved, closed.");
        }

        var metadata = ValidateMetadata(request.Metadata, result);
        var tags = NormalizeTags(request.Tags);
        var assignedTo = string.IsNullOrWhiteSpace(request.AssignedTo) ? null : request.AssignedTo.Trim();

        if (!result.IsValid)
        {
            return result;
        }

        var now = DateTime.UtcNow;
        ticket = new Ticket
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId!,
            CustomerEmail = customerEmail!,
            CustomerName = customerName!,
            Subject = subject!,
            Description = description!,
            Category = category,
            Priority = priority,
            Status = status,
            CreatedAt = now,
            UpdatedAt = now,
            ResolvedAt = status == TicketStatus.Resolved ? now : null,
            AssignedTo = assignedTo,
            Tags = tags,
            Metadata = metadata
        };

        return result;
    }

    public static TicketValidationResult ValidateUpdate(
        UpdateTicketRequest request,
        Ticket existing,
        out Ticket? updated)
    {
        var result = new TicketValidationResult();
        updated = null;

        var customerId = request.CustomerId is not null
            ? NormalizeRequiredString(request.CustomerId, "customer_id", "Customer ID cannot be empty.", result)
            : existing.CustomerId;

        var customerEmail = request.CustomerEmail is not null
            ? ValidateEmail(request.CustomerEmail, result)
            : existing.CustomerEmail;

        var customerName = request.CustomerName is not null
            ? NormalizeRequiredString(request.CustomerName, "customer_name", "Customer name cannot be empty.", result)
            : existing.CustomerName;

        var subject = request.Subject is not null
            ? ValidateLength(request.Subject, "subject", 1, 200, "Subject", result)
            : existing.Subject;

        var description = request.Description is not null
            ? ValidateLength(request.Description, "description", 10, 2000, "Description", result)
            : existing.Description;

        var category = existing.Category;
        if (request.Category is not null && !EnumParsing.TryParseCategory(request.Category, out category))
        {
            result.AddError("category", $"Invalid category '{request.Category}'.");
        }

        var priority = existing.Priority;
        if (request.Priority is not null && !EnumParsing.TryParsePriority(request.Priority, out priority))
        {
            result.AddError("priority", $"Invalid priority '{request.Priority}'.");
        }

        var status = existing.Status;
        if (request.Status is not null && !EnumParsing.TryParseStatus(request.Status, out status))
        {
            result.AddError("status", $"Invalid status '{request.Status}'.");
        }

        var metadata = existing.Metadata.Clone();
        if (request.Metadata is not null)
        {
            if (request.Metadata.Source is not null)
            {
                if (EnumParsing.TryParseSource(request.Metadata.Source, out var source))
                {
                    metadata.Source = source;
                }
                else
                {
                    result.AddError("metadata.source", $"Invalid metadata source '{request.Metadata.Source}'.");
                }
            }

            if (request.Metadata.DeviceType is not null)
            {
                if (EnumParsing.TryParseDeviceType(request.Metadata.DeviceType, out var deviceType))
                {
                    metadata.DeviceType = deviceType;
                }
                else
                {
                    result.AddError("metadata.device_type", $"Invalid metadata device_type '{request.Metadata.DeviceType}'.");
                }
            }

            if (request.Metadata.Browser is not null)
            {
                metadata.Browser = string.IsNullOrWhiteSpace(request.Metadata.Browser)
                    ? "Unknown"
                    : request.Metadata.Browser.Trim();
            }
        }

        if (!result.IsValid)
        {
            return result;
        }

        var clone = existing.Clone();
        clone.CustomerId = customerId!;
        clone.CustomerEmail = customerEmail!;
        clone.CustomerName = customerName!;
        clone.Subject = subject!;
        clone.Description = description!;
        clone.Category = category;
        clone.Priority = priority;
        clone.Status = status;
        clone.Metadata = metadata;
        clone.Tags = request.Tags is not null ? NormalizeTags(request.Tags) : clone.Tags;

        if (request.ClearAssignedTo)
        {
            clone.AssignedTo = null;
        }
        else if (request.AssignedTo is not null)
        {
            clone.AssignedTo = string.IsNullOrWhiteSpace(request.AssignedTo) ? null : request.AssignedTo.Trim();
        }

        updated = clone;
        return result;
    }

    private static string? NormalizeRequiredString(
        string? value,
        string field,
        string errorMessage,
        TicketValidationResult result)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            result.AddError(field, errorMessage);
            return null;
        }
        return value.Trim();
    }

    private static string? ValidateEmail(string? email, TicketValidationResult result)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            result.AddError("customer_email", "Customer email is required.");
            return null;
        }

        var trimmed = email.Trim();
        if (!EmailRegex().IsMatch(trimmed) || !MailAddress.TryCreate(trimmed, out var parsed) || !string.Equals(parsed.Address, trimmed, StringComparison.OrdinalIgnoreCase))
        {
            result.AddError("customer_email", $"Invalid email address '{trimmed}'.");
            return null;
        }

        return trimmed;
    }

    private static string? ValidateLength(
        string? value,
        string field,
        int min,
        int max,
        string label,
        TicketValidationResult result)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            result.AddError(field, $"{label} is required and must be between {min} and {max} characters.");
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length < min || trimmed.Length > max)
        {
            result.AddError(field, $"{label} must be between {min} and {max} characters (received {trimmed.Length}).");
            return null;
        }

        return trimmed;
    }

    private static TicketMetadata ValidateMetadata(TicketMetadataDto? dto, TicketValidationResult result)
    {
        var metadata = new TicketMetadata();
        if (dto is null)
        {
            return metadata;
        }

        if (dto.Source is not null)
        {
            if (EnumParsing.TryParseSource(dto.Source, out var source))
            {
                metadata.Source = source;
            }
            else
            {
                result.AddError("metadata.source", $"Invalid source '{dto.Source}'. Allowed: web_form, email, api, chat, phone.");
            }
        }

        if (dto.DeviceType is not null)
        {
            if (EnumParsing.TryParseDeviceType(dto.DeviceType, out var deviceType))
            {
                metadata.DeviceType = deviceType;
            }
            else
            {
                result.AddError("metadata.device_type", $"Invalid device_type '{dto.DeviceType}'. Allowed: desktop, mobile, tablet.");
            }
        }

        if (!string.IsNullOrWhiteSpace(dto.Browser))
        {
            metadata.Browser = dto.Browser.Trim();
        }

        return metadata;
    }

    public static List<string> NormalizeTags(IEnumerable<string>? tags)
    {
        if (tags is null)
        {
            return new List<string>();
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var normalized = new List<string>();
        foreach (var raw in tags)
        {
            var trimmed = raw?.Trim();
            if (!string.IsNullOrEmpty(trimmed) && seen.Add(trimmed))
            {
                normalized.Add(trimmed);
            }
        }
        return normalized;
    }
}
