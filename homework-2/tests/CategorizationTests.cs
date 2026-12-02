using Microsoft.Extensions.Logging;
using Shouldly;
using SupportTickets.Api.Models;
using SupportTickets.Api.Repositories;
using SupportTickets.Api.Services;
using SupportTickets.Tests.TestHelpers;

namespace SupportTickets.Tests;

public class CategorizationTests
{
    private static (AutoClassificationService Service, FakeLogger<AutoClassificationService> Logger) CreateService()
    {
        var logger = new FakeLogger<AutoClassificationService>();
        return (new AutoClassificationService(logger), logger);
    }

    private static Ticket MakeTicket(string subject, string description) => new()
    {
        Id = Guid.NewGuid(),
        CustomerId = "C-1",
        CustomerEmail = "tester@example.com",
        CustomerName = "Tester",
        Subject = subject,
        Description = description,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };

    [Theory]
    [InlineData("Cannot login with 2FA", "Password reset fails and account locked out.", TicketCategory.AccountAccess)]
    [InlineData("API returns 500 error", "Dashboard timeout and server error crash when loading.", TicketCategory.TechnicalIssue)]
    [InlineData("Duplicate charge on invoice", "Please refund our last credit card billing payment.", TicketCategory.BillingQuestion)]
    [InlineData("Please add dark mode", "Feature enhancement suggestion for a dark mode theme.", TicketCategory.FeatureRequest)]
    [InlineData("Filter defect with reproduction steps", "Steps to reproduce: filter and save. Expected behavior vs actual behavior shows regression.", TicketCategory.BugReport)]
    [InlineData("Partnership webinar scheduling", "Let us coordinate an onboarding webinar next quarter.", TicketCategory.Other)]
    public void Classify_AssignsExpectedCategoryForAllSixCategories(string subject, string description, TicketCategory expected)
    {
        var (service, _) = CreateService();
        var ticket = MakeTicket(subject, description);

        var res = service.Classify(ticket);

        res.Category.ShouldBe(expected);
        res.Confidence.ShouldBeInRange(0.0, 1.0);
        res.Reasoning.ShouldNotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("CRITICAL: production down", "Security alert: can't access workspace", TicketPriority.Urgent)]
    [InlineData("Blocking release ASAP", "This issue is important for tomorrow's launch.", TicketPriority.High)]
    [InlineData("Cosmetic typo in footer", "Minor suggestion to align the icon slightly.", TicketPriority.Low)]
    [InlineData("Standard billing question", "Need a copy of our quarterly invoice PDF.", TicketPriority.Medium)]
    public void Classify_AssignsExpectedPriority(string subject, string description, TicketPriority expected)
    {
        var (service, _) = CreateService();
        var res = service.Classify(MakeTicket(subject, description));
        res.Priority.ShouldBe(expected);
    }

    [Fact]
    public void PriorityPrecedence_UrgentOverridesHighAndLow()
    {
        var (service, _) = CreateService();
        var ticket = MakeTicket(
            "Minor cosmetic issue is blocking production down",
            "Even though it started as a suggestion, it is now critical and asap.");

        var res = service.Classify(ticket);
        res.Priority.ShouldBe(TicketPriority.Urgent);
    }

    [Fact]
    public void PriorityPrecedence_HighOverridesLowWithoutUrgentWords()
    {
        var (service, _) = CreateService();
        service.Classify(MakeTicket("Minor cosmetic typo", "This is important and blocking the deadline.")).Priority.ShouldBe(TicketPriority.High);
    }

    [Fact]
    public void SubjectKeywordsCarryHigherWeightThanDescriptionKeywords()
    {
        var (service, _) = CreateService();
        var ticket = MakeTicket(
            "Invoice",
            "An error appears on the screen.");

        var res = service.Classify(ticket);
        res.Category.ShouldBe(TicketCategory.BillingQuestion);
    }

    [Fact]
    public void WordBoundariesPreventFalseSubstringMatches()
    {
        var (service, _) = CreateService();
        // "associate" contains "sso", "catalog" contains "log", "terror" contains "error"
        var ticket = MakeTicket(
            "Associate catalog onboarding",
            "No terror here, just scheduling an onboarding introduction for our new team.");

        var res = service.Classify(ticket);
        res.Category.ShouldBe(TicketCategory.Other);
        res.KeywordsFound.ShouldBeEmpty();
        res.KeywordsFound.ShouldNotContain("sso");
        res.KeywordsFound.ShouldNotContain("error");
    }

    [Fact]
    public void FallbackOther_HasLowConfidenceAndNonEmptyReasoning()
    {
        var (service, _) = CreateService();
        var res = service.Classify(MakeTicket("Hello team", "Looking forward to our quarterly check-in meeting next week."));

        res.Category.ShouldBe(TicketCategory.Other);
        res.Priority.ShouldBe(TicketPriority.Medium);
        res.Confidence.ShouldBe(0.30);
        res.KeywordsFound.ShouldBeEmpty();
        res.Reasoning.ShouldContain("defaulted");
    }

    [Fact]
    public void ClassifyAndManualOverride_LogDecisionsViaILogger()
    {
        var (service, logger) = CreateService();
        var repo = new InMemoryTicketRepository();
        var ticketService = new TicketService(repo, service);

        var (created, validation) = ticketService.Create(new CreateTicketRequest
        {
            CustomerId = "C-LOG",
            CustomerEmail = "log@example.com",
            CustomerName = "Logger Test",
            Subject = "2FA login problem",
            Description = "Cannot sign in because verification code fails.",
            AutoClassify = true
        }, autoClassify: true);

        validation.IsValid.ShouldBeTrue();
        created!.Category.ShouldBe(TicketCategory.AccountAccess);
        created.ClassificationOverridden.ShouldBeFalse();

        var (updated, _, notFound) = ticketService.Update(created.Id, new UpdateTicketRequest
        {
            Category = "technical_issue",
            Priority = "urgent"
        });
        notFound.ShouldBeFalse();
        updated!.ClassificationOverridden.ShouldBeTrue();

        var logs = logger.Entries.ToArray();
        logs.Count(e => e.Level == LogLevel.Information && e.Message.Contains("Auto-classification decision")).ShouldBe(1);
        logs.Count(e => e.Level == LogLevel.Information && e.Message.Contains("Manual classification override")).ShouldBe(1);
        var decision = logs.Single(e => e.Message.Contains("Auto-classification decision")).Properties;
        decision["TicketId"].ShouldBe(created.Id);
        decision["Category"].ShouldBe("account_access");
        decision["Priority"].ShouldBe("medium");
        decision["Confidence"].ShouldBe(created.ClassificationConfidence);
        decision["Keywords"].ShouldBe(string.Join(", ", created.ClassificationKeywords));
        var manual = logs.Single(e => e.Message.Contains("Manual classification override")).Properties;
        manual["TicketId"].ShouldBe(created.Id);
        manual["PrevCategory"].ShouldBe("account_access"); manual["NewCategory"].ShouldBe("technical_issue");
        manual["PrevPriority"].ShouldBe("medium"); manual["NewPriority"].ShouldBe("urgent");
    }

    [Fact]
    public void ReRunningAutoClassifyAfterManualOverride_ClearsOverrideFlag()
    {
        var (service, _) = CreateService();
        var repo = new InMemoryTicketRepository();
        var ticketService = new TicketService(repo, service);

        var (created, _) = ticketService.Create(new CreateTicketRequest
        {
            CustomerId = "C-OVR",
            CustomerEmail = "ovr@example.com",
            CustomerName = "Override User",
            Subject = "Payment invoice duplicate",
            Description = "Charged twice on credit card subscription.",
            AutoClassify = true
        }, true);

        ticketService.Update(created!.Id, new UpdateTicketRequest { Category = "other" });
        repo.GetById(created.Id)!.ClassificationOverridden.ShouldBeTrue();

        var reclassified = ticketService.AutoClassify(created.Id);
        reclassified.ShouldNotBeNull();
        reclassified.Category.ShouldBe(TicketCategory.BillingQuestion);
        repo.GetById(created.Id)!.ClassificationOverridden.ShouldBeFalse();
    }
}
