using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Shouldly;
using SupportTickets.Api.Models;
using SupportTickets.Tests.TestHelpers;

namespace SupportTickets.Tests;

public class ImportJsonTests
{
    private static string FixturePath(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", name);

    private static MultipartFormDataContent CreateFileForm(byte[] bytes, string fileName)
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        form.Add(fileContent, "file", fileName);
        return form;
    }

    [Fact]
    public async Task ImportSampleJson20Tickets_SucceedsAll20AndPreservesMetadata()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var bytes = await File.ReadAllBytesAsync(FixturePath("sample_tickets.json"));
        using var form = CreateFileForm(bytes, "sample_tickets.json");

        var resp = await client.PostAsync("/tickets/import", form);
        resp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var summary = await resp.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions);
        summary.ShouldNotBeNull();
        summary.TotalRecords.ShouldBe(20);
        summary.Successful.ShouldBe(20);
        summary.Failed.ShouldBe(0);
    }

    [Fact]
    public async Task ImportInvalidJson_ReturnsPartialSuccessWithExactErrorIndices()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var bytes = await File.ReadAllBytesAsync(FixturePath("invalid_tickets.json"));
        using var form = CreateFileForm(bytes, "invalid_tickets.json");

        var resp = await client.PostAsync("/tickets/import", form);
        resp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var summary = await resp.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions);
        summary.ShouldNotBeNull();
        summary.TotalRecords.ShouldBe(4);
        summary.Successful.ShouldBe(1);
        summary.Failed.ShouldBe(3);
        summary.Errors.Select(e => e.RecordIndex).ShouldBe([2, 3, 4]);
    }

    [Fact]
    public async Task ImportMalformedJson_Returns400()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var bytes = await File.ReadAllBytesAsync(FixturePath("malformed.json"));
        using var form = CreateFileForm(bytes, "malformed.json");

        var resp = await client.PostAsync("/tickets/import", form);
        resp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("\"just a string\"")]
    [InlineData("12345")]
    public async Task ImportEmptyOrNonArrayJson_Returns400(string jsonBody)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        using var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        var resp = await client.PostAsync("/tickets/import?format=json", content);
        resp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ImportJsonTicketsWrapperWithAutoClassify_Succeeds()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var payload = """
        {
          "tickets": [
            {
              "customer_id": "CUST-W1",
              "customer_email": "wrapper@example.com",
              "customer_name": "Wrapper User",
              "subject": "Please add dark mode enhancement",
              "description": "A cosmetic dark mode suggestion would be nice for night shift.",
              "extra_ignored_field": "ignored"
            }
          ]
        }
        """;

        using var content = new StringContent(payload, Encoding.UTF8, "application/json");
        var resp = await client.PostAsync("/tickets/import?auto_classify=true", content);
        resp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var summary = await resp.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions);
        summary!.Successful.ShouldBe(1);

        var ticket = await client.GetFromJsonAsync<Ticket>($"/tickets/{summary.ImportedTicketIds[0]}", CustomWebApplicationFactory.ApiJsonOptions);
        ticket!.Category.ShouldBe(TicketCategory.FeatureRequest);
        ticket.Priority.ShouldBe(TicketPriority.Low);
    }
}
