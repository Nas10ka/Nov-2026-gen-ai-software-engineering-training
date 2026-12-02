using System.Text.RegularExpressions;
using SupportTickets.Api.Models;

namespace SupportTickets.Api.Services;

public sealed class AutoClassificationService : IAutoClassificationService
{
    private readonly ILogger<AutoClassificationService> _logger;

    private static readonly (TicketCategory Category, string[] Keywords)[] CategoryRules =
    [
        (TicketCategory.AccountAccess, [
            "can't access", "cannot access", "locked out", "account locked", "reset password",
            "two-factor", "verification code", "sign in", "log in", "login", "password",
            "2fa", "mfa", "signin", "authentication", "sso"
        ]),
        (TicketCategory.BugReport, [
            "steps to reproduce", "expected behavior", "actual behavior", "stack trace",
            "broken after", "reproduction", "reproduce", "defect", "regression"
        ]),
        (TicketCategory.TechnicalIssue, [
            "production down", "server error", "not loading", "fails to", "crashes",
            "crash", "timeout", "outage", "exception", "freeze", "latency",
            "slow", "error", "bug", "500"
        ]),
        (TicketCategory.BillingQuestion, [
            "credit card", "cancel plan", "overcharged", "subscription", "payment",
            "invoice", "refund", "charged", "charge", "billing", "receipt", "pricing"
        ]),
        (TicketCategory.FeatureRequest, [
            "would be nice", "please add", "support for", "dark mode", "enhancement",
            "improvement", "suggestion", "suggest", "wishlist", "feature", "request"
        ])
    ];

    private static readonly (TicketPriority Priority, string[] Keywords)[] PriorityRules =
    [
        (TicketPriority.Urgent, ["can't access", "cannot access", "production down", "unauthorized", "critical", "security", "breach", "outage"]),
        (TicketPriority.High, ["important", "blocking", "blocked", "asap", "deadline"]),
        (TicketPriority.Low, ["nice to have", "cosmetic", "suggestion", "minor", "typo"])
    ];

    private static readonly Dictionary<string, Regex> KeywordRegexCache = BuildRegexCache();

    public AutoClassificationService(ILogger<AutoClassificationService> logger)
    {
        _logger = logger;
    }

    public ClassificationResponse Classify(Ticket ticket)
    {
        var subject = ticket.Subject ?? string.Empty;
        var description = ticket.Description ?? string.Empty;
        var combined = $"{subject}\n{description}";

        var categoryScores = new Dictionary<TicketCategory, double>();
        var categoryMatches = new Dictionary<TicketCategory, List<string>>();

        foreach (var (category, keywords) in CategoryRules)
        {
            double score = 0;
            var matched = new List<string>();

            foreach (var kw in keywords)
            {
                var regex = KeywordRegexCache[kw];
                var inSubject = regex.IsMatch(subject);
                var inDescription = regex.IsMatch(description);

                if (inSubject || inDescription)
                {
                    if (inSubject) score += 2.0;
                    if (inDescription) score += 1.0;
                    matched.Add(kw);
                }
            }

            if (score > 0)
            {
                categoryScores[category] = score;
                categoryMatches[category] = matched;
            }
        }

        TicketCategory chosenCategory;
        double confidence;
        List<string> keywordsFound;

        if (categoryScores.Count == 0)
        {
            chosenCategory = TicketCategory.Other;
            confidence = 0.30;
            keywordsFound = new List<string>();
        }
        else
        {
            var ranked = categoryScores
                .OrderByDescending(kvp => kvp.Value)
                .ThenBy(kvp => Array.FindIndex(CategoryRules, r => r.Category == kvp.Key))
                .ToList();

            chosenCategory = ranked[0].Key;
            var topScore = ranked[0].Value;
            var secondScore = ranked.Count > 1 ? ranked[1].Value : 0.0;
            var margin = topScore - secondScore;
            var marginBonus = Math.Min(margin, 3.0) * 0.035;

            confidence = Math.Round(Math.Clamp(0.55 + Math.Min(topScore, 6.0) * 0.055 + marginBonus, 0.55, 0.98), 2);
            keywordsFound = new List<string>(categoryMatches[chosenCategory]);
        }

        var (chosenPriority, priorityKeywords) = DeterminePriority(combined);
        foreach (var pk in priorityKeywords)
        {
            if (!keywordsFound.Contains(pk, StringComparer.OrdinalIgnoreCase))
            {
                keywordsFound.Add(pk);
            }
        }

        var catLabel = EnumParsing.ToSnakeCase(chosenCategory);
        var prioLabel = EnumParsing.ToSnakeCase(chosenPriority);
        var reasoning = keywordsFound.Count > 0
            ? $"Classified as '{catLabel}' with '{prioLabel}' priority based on matched keywords: {string.Join(", ", keywordsFound)}."
            : $"No specific domain keywords matched; defaulted to category '{catLabel}' and '{prioLabel}' priority.";

        var result = new ClassificationResponse
        {
            TicketId = ticket.Id,
            Category = chosenCategory,
            Priority = chosenPriority,
            Confidence = confidence,
            Reasoning = reasoning,
            KeywordsFound = keywordsFound,
            ClassifiedAt = DateTime.UtcNow
        };

        _logger.LogInformation(
            "Auto-classification decision for Ticket {TicketId}: Category={Category}, Priority={Priority}, Confidence={Confidence}, Keywords=[{Keywords}]",
            ticket.Id,
            catLabel,
            prioLabel,
            confidence,
            string.Join(", ", keywordsFound));

        return result;
    }

    public void LogManualOverride(
        Guid ticketId,
        TicketCategory previousCategory,
        TicketCategory newCategory,
        TicketPriority previousPriority,
        TicketPriority newPriority)
    {
        _logger.LogInformation(
            "Manual classification override for Ticket {TicketId}: Category {PrevCategory}->{NewCategory}, Priority {PrevPriority}->{NewPriority}",
            ticketId,
            EnumParsing.ToSnakeCase(previousCategory),
            EnumParsing.ToSnakeCase(newCategory),
            EnumParsing.ToSnakeCase(previousPriority),
            EnumParsing.ToSnakeCase(newPriority));
    }

    private static (TicketPriority Priority, List<string> Matched) DeterminePriority(string text)
    {
        foreach (var (priority, keywords) in PriorityRules)
        {
            var matched = new List<string>();
            foreach (var kw in keywords)
            {
                if (KeywordRegexCache[kw].IsMatch(text))
                {
                    matched.Add(kw);
                }
            }

            if (matched.Count > 0)
            {
                return (priority, matched);
            }
        }

        return (TicketPriority.Medium, new List<string>());
    }

    private static Dictionary<string, Regex> BuildRegexCache()
    {
        var cache = new Dictionary<string, Regex>(StringComparer.OrdinalIgnoreCase);
        var allKeywords = CategoryRules.SelectMany(r => r.Keywords)
            .Concat(PriorityRules.SelectMany(r => r.Keywords))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var kw in allKeywords)
        {
            var escaped = Regex.Escape(kw);
            cache[kw] = new Regex($@"(?<![a-z0-9]){escaped}(?![a-z0-9])", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        }

        return cache;
    }
}
