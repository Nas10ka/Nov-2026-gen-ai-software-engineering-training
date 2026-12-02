using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Shouldly;
using SupportTickets.Api.Models;
using SupportTickets.Tests.TestHelpers;

namespace SupportTickets.Tests;

public class TicketApiTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public TicketApiTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private static object MakePayload(
        string subject = "Cannot login to dashboard",
        string description = "Password reset link returns 500 server error every time I click it.",
        string? category = "account_access",
        string? priority = "high",
        string? status = "new",
        bool autoClassify = false) => new
        {
            customer_id = $"CUST-{Guid.NewGuid():N}"[..12],
            customer_email = $"user.{Guid.NewGuid():N}"[..16] + "@example.com",
            customer_name = "Test Agent Customer",
            subject,
            description,
            category,
            priority,
            status,
            assigned_to = "agent_sam",
            tags = new[] { "api", "smoke" },
            metadata = new { source = "web_form", browser = "Chrome 130", device_type = "desktop" },
            auto_classify = autoClassify
        };

    [Fact]
    public async Task HealthEndpoint_ReturnsOk()
    {
        using var client = _factory.CreateClient();
        var response = await client.GetAsync("/health");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync();
        json.ShouldContain("\"status\":\"ok\"");
    }

    [Fact]
    public async Task PostTickets_ValidPayload_Returns201WithLocationAndSnakeCaseSchema()
    {
        using var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/tickets", MakePayload());

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.Location.ShouldNotBeNull();

        var raw = await response.Content.ReadAsStringAsync();
        raw.ShouldContain("\"customer_email\"");
        raw.ShouldContain("\"device_type\"");

        var created = JsonSerializer.Deserialize<Ticket>(raw, CustomWebApplicationFactory.ApiJsonOptions);
        created.ShouldNotBeNull();
        created.Id.ShouldNotBe(Guid.Empty);
        created.Category.ShouldBe(TicketCategory.AccountAccess);
    }

    [Fact]
    public async Task PostTickets_InvalidPayload_Returns400WithFieldErrors()
    {
        using var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/tickets", new
        {
            customer_id = "",
            customer_email = "not-valid",
            customer_name = "",
            subject = "",
            description = "short"
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadFromJsonAsync<ApiErrorResponse>(CustomWebApplicationFactory.ApiJsonOptions);
        body.ShouldNotBeNull();
        body.Details.ShouldNotBeNull();
        body.Details.ShouldContainKey("customer_email");
        body.Details.ShouldContainKey("subject");
        body.Details.ShouldContainKey("description");
    }

    [Fact]
    public async Task PostTickets_MalformedJson_Returns400()
    {
        using var client = _factory.CreateClient();
        using var content = new StringContent("{ invalid json", Encoding.UTF8, "application/json");
        var response = await client.PostAsync("/tickets", content);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PostTickets_WithAutoClassifyQuery_PopulatesClassificationMetadata()
    {
        using var client = _factory.CreateClient();
        var payload = MakePayload(
            subject: "Double charge on monthly invoice",
            description: "Please refund the duplicate credit card billing charge ASAP.",
            category: "other",
            priority: "low");

        var response = await client.PostAsJsonAsync("/tickets?auto_classify=true", payload);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        var ticket = await response.Content.ReadFromJsonAsync<Ticket>(CustomWebApplicationFactory.ApiJsonOptions);
        ticket.ShouldNotBeNull();
        ticket.Category.ShouldBe(TicketCategory.BillingQuestion);
        ticket.Priority.ShouldBe(TicketPriority.High);
        ticket.ClassificationConfidence.ShouldNotBeNull();
        ticket.ClassificationConfidence!.Value.ShouldBeGreaterThan(0.5);
        ticket.ClassificationReasoning.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task GetTickets_SupportsFilteringByCategoryPriorityStatusAndSearch()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        await client.PostAsJsonAsync("/tickets", MakePayload(subject: "UniqueBillingRefundXYZ", category: "billing_question", priority: "urgent", status: "new"));
        await client.PostAsJsonAsync("/tickets", MakePayload(subject: "OtherGeneralTicket", category: "other", priority: "low", status: "closed"));

        var filtered = await client.GetFromJsonAsync<List<Ticket>>(
            "/tickets?category=billing_question&priority=urgent&status=new&search=UniqueBillingRefundXYZ",
            CustomWebApplicationFactory.ApiJsonOptions);

        filtered.ShouldNotBeNull();
        filtered.Count.ShouldBe(1);
        filtered[0].Subject.ShouldBe("UniqueBillingRefundXYZ");

        var empty = await client.GetFromJsonAsync<List<Ticket>>(
            "/tickets?search=DoesNotExistAnywhere999",
            CustomWebApplicationFactory.ApiJsonOptions);
        empty.ShouldNotBeNull();
        empty.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetTickets_InvalidFilterEnum_Returns400()
    {
        using var client = _factory.CreateClient();
        var response = await client.GetAsync("/tickets?category=bogus_enum");
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetTicketById_Existing_NotFound_AndInvalidGuid()
    {
        using var client = _factory.CreateClient();

        var createResp = await client.PostAsJsonAsync("/tickets", MakePayload());
        var created = await createResp.Content.ReadFromJsonAsync<Ticket>(CustomWebApplicationFactory.ApiJsonOptions);

        var okResp = await client.GetAsync($"/tickets/{created!.Id}");
        okResp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var missingResp = await client.GetAsync($"/tickets/{Guid.NewGuid()}");
        missingResp.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var badGuidResp = await client.GetAsync("/tickets/not-a-uuid");
        badGuidResp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PutTicket_UpdatesFieldsTracksResolvedAtAndFlagsManualOverride()
    {
        using var client = _factory.CreateClient();
        var createResp = await client.PostAsJsonAsync("/tickets?auto_classify=true", MakePayload(
            subject: "Can't access 2FA login",
            description: "Locked out of login after two-factor code expired.",
            category: "other",
            priority: "low"));
        var created = await createResp.Content.ReadFromJsonAsync<Ticket>(CustomWebApplicationFactory.ApiJsonOptions);

        var updateResp = await client.PutAsJsonAsync($"/tickets/{created!.Id}", new
        {
            status = "resolved",
            priority = "medium",
            subject = "Updated resolved subject"
        });
        updateResp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var updated = await updateResp.Content.ReadFromJsonAsync<Ticket>(CustomWebApplicationFactory.ApiJsonOptions);
        updated.ShouldNotBeNull();
        updated.Id.ShouldBe(created.Id);
        updated.CreatedAt.ShouldBe(created.CreatedAt);
        updated.UpdatedAt.ShouldBeGreaterThanOrEqualTo(created.UpdatedAt);
        updated.ResolvedAt.ShouldNotBeNull();
        updated.ClassificationOverridden.ShouldBeTrue();

        // Reopen ticket clears resolved_at
        var reopenResp = await client.PutAsJsonAsync($"/tickets/{created.Id}", new { status = "in_progress" });
        var reopened = await reopenResp.Content.ReadFromJsonAsync<Ticket>(CustomWebApplicationFactory.ApiJsonOptions);
        reopened!.ResolvedAt.ShouldBeNull();
    }

    [Fact]
    public async Task PutTicket_NotFoundOrInvalid_Returns404Or400()
    {
        using var client = _factory.CreateClient();

        var missing = await client.PutAsJsonAsync($"/tickets/{Guid.NewGuid()}", new { subject = "New title" });
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var badGuid = await client.PutAsJsonAsync("/tickets/bad-guid", new { subject = "New title" });
        badGuid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task DeleteTicket_Returns204Then404OnSubsequentGetOrDelete()
    {
        using var client = _factory.CreateClient();
        var createResp = await client.PostAsJsonAsync("/tickets", MakePayload());
        var created = await createResp.Content.ReadFromJsonAsync<Ticket>(CustomWebApplicationFactory.ApiJsonOptions);

        var deleteResp = await client.DeleteAsync($"/tickets/{created!.Id}");
        deleteResp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var getAfter = await client.GetAsync($"/tickets/{created.Id}");
        getAfter.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var secondDelete = await client.DeleteAsync($"/tickets/{created.Id}");
        secondDelete.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PostAutoClassifyEndpoint_ReturnsClassificationAndHandlesMissingId()
    {
        using var client = _factory.CreateClient();
        var createResp = await client.PostAsJsonAsync("/tickets", MakePayload(
            subject: "Critical production down outage",
            description: "Server error 500 across all API endpoints causing outage.",
            category: "other",
            priority: "low"));
        var created = await createResp.Content.ReadFromJsonAsync<Ticket>(CustomWebApplicationFactory.ApiJsonOptions);

        var classifyResp = await client.PostAsync($"/tickets/{created!.Id}/auto-classify", null);
        classifyResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var result = await classifyResp.Content.ReadFromJsonAsync<ClassificationResponse>(CustomWebApplicationFactory.ApiJsonOptions);
        result.ShouldNotBeNull();
        result.TicketId.ShouldBe(created.Id);
        result.Category.ShouldBe(TicketCategory.TechnicalIssue);
        result.Priority.ShouldBe(TicketPriority.Urgent);
        result.KeywordsFound.ShouldContain("production down");

        var notFound = await client.PostAsync($"/tickets/{Guid.NewGuid()}/auto-classify", null);
        notFound.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task CorsHeaders_ReturnedForFrontendOrigin()
    {
        using var client = _factory.CreateClient();
        var req = new HttpRequestMessage(HttpMethod.Get, "/health");
        req.Headers.Add("Origin", "http://localhost:5173");

        var resp = await client.SendAsync(req);
        resp.StatusCode.ShouldBe(HttpStatusCode.OK);
        resp.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins).ShouldBeTrue();
        origins!.ShouldContain("http://localhost:5173");
    }
}
