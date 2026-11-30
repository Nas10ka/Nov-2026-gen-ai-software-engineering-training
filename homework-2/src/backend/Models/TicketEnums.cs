namespace SupportTickets.Api.Models;

public enum TicketCategory
{
    AccountAccess,
    TechnicalIssue,
    BillingQuestion,
    FeatureRequest,
    BugReport,
    Other
}

public enum TicketPriority
{
    Urgent,
    High,
    Medium,
    Low
}

public enum TicketStatus
{
    New,
    InProgress,
    WaitingCustomer,
    Resolved,
    Closed
}

public enum TicketSource
{
    WebForm,
    Email,
    Api,
    Chat,
    Phone
}

public enum DeviceType
{
    Desktop,
    Mobile,
    Tablet
}

public static class EnumParsing
{
    private static readonly Dictionary<string, TicketCategory> CategoryMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["account_access"] = TicketCategory.AccountAccess,
        ["accountaccess"] = TicketCategory.AccountAccess,
        ["technical_issue"] = TicketCategory.TechnicalIssue,
        ["technicalissue"] = TicketCategory.TechnicalIssue,
        ["billing_question"] = TicketCategory.BillingQuestion,
        ["billingquestion"] = TicketCategory.BillingQuestion,
        ["feature_request"] = TicketCategory.FeatureRequest,
        ["featurerequest"] = TicketCategory.FeatureRequest,
        ["bug_report"] = TicketCategory.BugReport,
        ["bugreport"] = TicketCategory.BugReport,
        ["other"] = TicketCategory.Other
    };

    private static readonly Dictionary<string, TicketPriority> PriorityMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["urgent"] = TicketPriority.Urgent,
        ["high"] = TicketPriority.High,
        ["medium"] = TicketPriority.Medium,
        ["low"] = TicketPriority.Low
    };

    private static readonly Dictionary<string, TicketStatus> StatusMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["new"] = TicketStatus.New,
        ["in_progress"] = TicketStatus.InProgress,
        ["inprogress"] = TicketStatus.InProgress,
        ["waiting_customer"] = TicketStatus.WaitingCustomer,
        ["waitingcustomer"] = TicketStatus.WaitingCustomer,
        ["resolved"] = TicketStatus.Resolved,
        ["closed"] = TicketStatus.Closed
    };

    private static readonly Dictionary<string, TicketSource> SourceMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["web_form"] = TicketSource.WebForm,
        ["webform"] = TicketSource.WebForm,
        ["email"] = TicketSource.Email,
        ["api"] = TicketSource.Api,
        ["chat"] = TicketSource.Chat,
        ["phone"] = TicketSource.Phone
    };

    private static readonly Dictionary<string, DeviceType> DeviceMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["desktop"] = DeviceType.Desktop,
        ["mobile"] = DeviceType.Mobile,
        ["tablet"] = DeviceType.Tablet
    };

    public static bool TryParseCategory(string? value, out TicketCategory result)
    {
        if (string.IsNullOrWhiteSpace(value)) { result = default; return false; }
        return CategoryMap.TryGetValue(value.Trim(), out result);
    }

    public static bool TryParsePriority(string? value, out TicketPriority result)
    {
        if (string.IsNullOrWhiteSpace(value)) { result = default; return false; }
        return PriorityMap.TryGetValue(value.Trim(), out result);
    }

    public static bool TryParseStatus(string? value, out TicketStatus result)
    {
        if (string.IsNullOrWhiteSpace(value)) { result = default; return false; }
        return StatusMap.TryGetValue(value.Trim(), out result);
    }

    public static bool TryParseSource(string? value, out TicketSource result)
    {
        if (string.IsNullOrWhiteSpace(value)) { result = default; return false; }
        return SourceMap.TryGetValue(value.Trim(), out result);
    }

    public static bool TryParseDeviceType(string? value, out DeviceType result)
    {
        if (string.IsNullOrWhiteSpace(value)) { result = default; return false; }
        return DeviceMap.TryGetValue(value.Trim(), out result);
    }

    public static string ToSnakeCase(TicketCategory value) => value switch
    {
        TicketCategory.AccountAccess => "account_access",
        TicketCategory.TechnicalIssue => "technical_issue",
        TicketCategory.BillingQuestion => "billing_question",
        TicketCategory.FeatureRequest => "feature_request",
        TicketCategory.BugReport => "bug_report",
        _ => "other"
    };

    public static string ToSnakeCase(TicketPriority value) => value.ToString().ToLowerInvariant();

    public static string ToSnakeCase(TicketStatus value) => value switch
    {
        TicketStatus.InProgress => "in_progress",
        TicketStatus.WaitingCustomer => "waiting_customer",
        _ => value.ToString().ToLowerInvariant()
    };
}
