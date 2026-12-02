using Shouldly;
using SupportTickets.Api.Models;
using SupportTickets.Api.Validators;

namespace SupportTickets.Tests;

public class TicketModelTests
{
    private static CreateTicketRequest ValidRequest() => new()
    {
        CustomerId = "CUST-100",
        CustomerEmail = "jane.doe@example.com",
        CustomerName = "Jane Doe",
        Subject = "Cannot log in after password reset",
        Description = "After resetting my password, the login form still rejects my credentials.",
        Category = "account_access",
        Priority = "high",
        Status = "new",
        AssignedTo = "agent_sam",
        Tags = ["login", "password"],
        Metadata = new TicketMetadataDto
        {
            Source = "web_form",
            Browser = "Chrome 130",
            DeviceType = "desktop"
        }
    };

    [Fact]
    public void ValidCreateRequest_PassesValidationAndSetsDefaults()
    {
        var result = TicketValidator.ValidateCreate(ValidRequest(), out var ticket);

        result.IsValid.ShouldBeTrue();
        ticket.ShouldNotBeNull();
        ticket.Id.ShouldNotBe(Guid.Empty);
        ticket.CustomerEmail.ShouldBe("jane.doe@example.com");
        ticket.Category.ShouldBe(TicketCategory.AccountAccess);
        ticket.Priority.ShouldBe(TicketPriority.High);
        ticket.Status.ShouldBe(TicketStatus.New);
        ticket.ResolvedAt.ShouldBeNull();
        ticket.Metadata.Source.ShouldBe(TicketSource.WebForm);
        ticket.Metadata.DeviceType.ShouldBe(DeviceType.Desktop);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("plainaddress")]
    [InlineData("missing-at.com")]
    [InlineData("user@nodot")]
    [InlineData("user@domain.c")]
    [InlineData("two@@example.com")]
    [InlineData("user name@example.com")]
    public void InvalidEmails_FailValidation(string badEmail)
    {
        var req = ValidRequest();
        req.CustomerEmail = badEmail;

        var result = TicketValidator.ValidateCreate(req, out var ticket);

        result.IsValid.ShouldBeFalse();
        ticket.ShouldBeNull();
        result.Errors.ShouldContainKey("customer_email");
    }

    [Theory]
    [InlineData("user+support@sub.example.co.uk")]
    [InlineData("UPPER.CASE@EXAMPLE.COM")]
    [InlineData("  trimmed@example.com  ")]
    public void ValidEdgeEmails_PassValidation(string email)
    {
        var req = ValidRequest();
        req.CustomerEmail = email;

        var result = TicketValidator.ValidateCreate(req, out var ticket);

        result.IsValid.ShouldBeTrue();
        ticket!.CustomerEmail.ShouldBe(email.Trim());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptySubject_FailsValidation(string subject)
    {
        var req = ValidRequest();
        req.Subject = subject;

        var result = TicketValidator.ValidateCreate(req, out _);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContainKey("subject");
    }

    [Fact]
    public void SubjectBoundaryLengths_1And200Pass_201Fails()
    {
        var minReq = ValidRequest();
        minReq.Subject = "A";
        TicketValidator.ValidateCreate(minReq, out _).IsValid.ShouldBeTrue();

        var maxReq = ValidRequest();
        maxReq.Subject = new string('S', 200);
        TicketValidator.ValidateCreate(maxReq, out _).IsValid.ShouldBeTrue();

        var overReq = ValidRequest();
        overReq.Subject = new string('S', 201);
        var overResult = TicketValidator.ValidateCreate(overReq, out _);
        overResult.IsValid.ShouldBeFalse();
        overResult.Errors.ShouldContainKey("subject");
    }

    [Fact]
    public void SubjectWithUnicodeAndEmoji_PassesWithin200Chars()
    {
        var req = ValidRequest();
        req.Subject = "Помилка входу 🔐 — urgent";

        var result = TicketValidator.ValidateCreate(req, out var ticket);
        result.IsValid.ShouldBeTrue();
        ticket!.Subject.ShouldContain("🔐");
    }

    [Fact]
    public void DescriptionBoundaryLengths_9Fails_10And2000Pass_2001Fails()
    {
        var tooShort = ValidRequest();
        tooShort.Description = "123456789";
        TicketValidator.ValidateCreate(tooShort, out _).IsValid.ShouldBeFalse();

        var whitespaceOnly = ValidRequest();
        whitespaceOnly.Description = new string(' ', 25);
        TicketValidator.ValidateCreate(whitespaceOnly, out _).IsValid.ShouldBeFalse();

        var minReq = ValidRequest();
        minReq.Description = "1234567890";
        TicketValidator.ValidateCreate(minReq, out _).IsValid.ShouldBeTrue();

        var maxReq = ValidRequest();
        maxReq.Description = new string('D', 2000);
        TicketValidator.ValidateCreate(maxReq, out _).IsValid.ShouldBeTrue();

        var overReq = ValidRequest();
        overReq.Description = new string('D', 2001);
        var overRes = TicketValidator.ValidateCreate(overReq, out _);
        overRes.IsValid.ShouldBeFalse();
        overRes.Errors.ShouldContainKey("description");
    }

    [Fact]
    public void MissingCustomerIdOrCustomerName_FailsValidation()
    {
        var req = ValidRequest();
        req.CustomerId = "  ";
        req.CustomerName = "";

        var result = TicketValidator.ValidateCreate(req, out _);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContainKey("customer_id");
        result.Errors.ShouldContainKey("customer_name");
    }

    [Theory]
    [InlineData("account_access", TicketCategory.AccountAccess)]
    [InlineData("TECHNICAL_ISSUE", TicketCategory.TechnicalIssue)]
    [InlineData("billing_question", TicketCategory.BillingQuestion)]
    [InlineData("feature_request", TicketCategory.FeatureRequest)]
    [InlineData("bug_report", TicketCategory.BugReport)]
    [InlineData("other", TicketCategory.Other)]
    public void AllCategories_ParseCaseInsensitively(string raw, TicketCategory expected)
    {
        var req = ValidRequest();
        req.Category = raw;

        var result = TicketValidator.ValidateCreate(req, out var ticket);
        result.IsValid.ShouldBeTrue();
        ticket!.Category.ShouldBe(expected);
    }

    [Theory]
    [InlineData("urgent", TicketPriority.Urgent)]
    [InlineData("HIGH", TicketPriority.High)]
    [InlineData("medium", TicketPriority.Medium)]
    [InlineData("low", TicketPriority.Low)]
    public void AllPriorities_ParseCaseInsensitively(string raw, TicketPriority expected)
    {
        var req = ValidRequest();
        req.Priority = raw;

        var result = TicketValidator.ValidateCreate(req, out var ticket);
        result.IsValid.ShouldBeTrue();
        ticket!.Priority.ShouldBe(expected);
    }

    [Theory]
    [InlineData("new", TicketStatus.New)]
    [InlineData("in_progress", TicketStatus.InProgress)]
    [InlineData("waiting_customer", TicketStatus.WaitingCustomer)]
    [InlineData("resolved", TicketStatus.Resolved)]
    [InlineData("closed", TicketStatus.Closed)]
    public void AllStatuses_ParseCleanly(string raw, TicketStatus expected)
    {
        var req = ValidRequest();
        req.Status = raw;

        var result = TicketValidator.ValidateCreate(req, out var ticket);
        result.IsValid.ShouldBeTrue();
        ticket!.Status.ShouldBe(expected);
        if (expected == TicketStatus.Resolved)
        {
            ticket.ResolvedAt.ShouldNotBeNull();
        }
    }

    [Fact]
    public void InvalidEnums_FailValidationWithFieldKeys()
    {
        var req = ValidRequest();
        req.Category = "nonexistent";
        req.Priority = "p0";
        req.Status = "archived";
        req.Metadata = new TicketMetadataDto { Source = "fax", DeviceType = "smartwatch" };

        var result = TicketValidator.ValidateCreate(req, out _);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContainKey("category");
        result.Errors.ShouldContainKey("priority");
        result.Errors.ShouldContainKey("status");
        result.Errors.ShouldContainKey("metadata.source");
        result.Errors.ShouldContainKey("metadata.device_type");
    }

    [Fact]
    public void OmittedOptionalFields_ApplySensibleDefaultsAndDeduplicateTags()
    {
        var req = new CreateTicketRequest
        {
            CustomerId = "C-1",
            CustomerEmail = "minimal@example.com",
            CustomerName = "Minimal User",
            Subject = "Minimal ticket",
            Description = "Minimal valid description with ten plus chars.",
            Tags = ["Login", "login", "  ", "2fa", "2FA"]
        };

        var result = TicketValidator.ValidateCreate(req, out var ticket);

        result.IsValid.ShouldBeTrue();
        ticket!.Category.ShouldBe(TicketCategory.Other);
        ticket.Priority.ShouldBe(TicketPriority.Medium);
        ticket.Status.ShouldBe(TicketStatus.New);
        ticket.AssignedTo.ShouldBeNull();
        ticket.Metadata.Source.ShouldBe(TicketSource.Api);
        ticket.Metadata.DeviceType.ShouldBe(DeviceType.Desktop);
        ticket.Metadata.Browser.ShouldBe("Unknown");
        ticket.Tags.ShouldBe(["Login", "2fa"]);
    }

    [Fact]
    public void UpdateValidation_RejectsInvalidFieldsAndPreservesValidPartialUpdates()
    {
        TicketValidator.ValidateCreate(ValidRequest(), out var existing).IsValid.ShouldBeTrue();
        existing.ShouldNotBeNull();

        var badUpdate = new UpdateTicketRequest { CustomerEmail = "bad", Subject = "" };
        var badRes = TicketValidator.ValidateUpdate(badUpdate, existing, out _);
        badRes.IsValid.ShouldBeFalse();
        badRes.Errors.ShouldContainKey("customer_email");
        badRes.Errors.ShouldContainKey("subject");

        var goodUpdate = new UpdateTicketRequest { ClearAssignedTo = true, Status = "in_progress" };
        var goodRes = TicketValidator.ValidateUpdate(goodUpdate, existing, out var updated);
        goodRes.IsValid.ShouldBeTrue();
        updated!.AssignedTo.ShouldBeNull();
        updated.Status.ShouldBe(TicketStatus.InProgress);
        updated.Subject.ShouldBe(existing.Subject);
    }
}
