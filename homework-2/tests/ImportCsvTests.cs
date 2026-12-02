using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Shouldly;
using SupportTickets.Api.Models;
using SupportTickets.Tests.TestHelpers;

namespace SupportTickets.Tests;

public class ImportCsvTests
{
    private static string FixturePath(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", name);

    private static MultipartFormDataContent CreateFileForm(byte[] bytes, string fileName, string contentType = "text/csv")
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(fileContent, "file", fileName);
        return form;
    }

    [Fact]
    public async Task ImportSampleCsv50Tickets_SucceedsAll50AndPreservesTagsAndMetadata()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var bytes = await File.ReadAllBytesAsync(FixturePath("sample_tickets.csv"));
        using var form = CreateFileForm(bytes, "sample_tickets.csv");

        var resp = await client.PostAsync("/tickets/import", form);
        resp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var summary = await resp.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions);
        summary.ShouldNotBeNull();
        summary.TotalRecords.ShouldBe(50);
        summary.Successful.ShouldBe(50);
        summary.Failed.ShouldBe(0);
        summary.ImportedTicketIds.Count.ShouldBe(50);

        var tickets = await client.GetFromJsonAsync<List<Ticket>>("/tickets", CustomWebApplicationFactory.ApiJsonOptions);
        tickets!.Count.ShouldBe(50);
        tickets.ShouldContain(t => t.Tags.Count >= 2);
        tickets.ShouldContain(t => t.Description.Contains(", urgent review requested"));
    }

    [Fact]
    public async Task ImportInvalidCsv_ReturnsPartialSuccessAndRowErrors()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var bytes = await File.ReadAllBytesAsync(FixturePath("invalid_tickets.csv"));
        using var form = CreateFileForm(bytes, "invalid_tickets.csv");

        var resp = await client.PostAsync("/tickets/import", form);
        resp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var summary = await resp.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions);
        summary.ShouldNotBeNull();
        summary.TotalRecords.ShouldBe(5);
        summary.Successful.ShouldBe(2);
        summary.Failed.ShouldBe(3);
        summary.Errors.Select(e => e.RecordIndex).ShouldBe([2, 3, 4]);
    }

    [Fact]
    public async Task ImportMalformedCsv_Returns400()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var bytes = await File.ReadAllBytesAsync(FixturePath("malformed.csv"));
        using var form = CreateFileForm(bytes, "malformed.csv");

        var resp = await client.PostAsync("/tickets/import", form);
        resp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ImportEmptyOrHeaderOnlyCsv_Returns400()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        using var emptyForm = CreateFileForm(Array.Empty<byte>(), "empty.csv");
        (await client.PostAsync("/tickets/import", emptyForm)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var headerOnly = Encoding.UTF8.GetBytes("customer_id,customer_email,customer_name,subject,description\n");
        using var headerForm = CreateFileForm(headerOnly, "header_only.csv");
        (await client.PostAsync("/tickets/import", headerForm)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ImportCsvMissingRequiredHeader_Returns400()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var badCsv = Encoding.UTF8.GetBytes("customer_id,customer_name,subject\nC1,Alice,Hello\n");
        using var form = CreateFileForm(badCsv, "missing_headers.csv");

        var resp = await client.PostAsync("/tickets/import", form);
        resp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ImportCsvWithUtf8BomAndAutoClassify_ClassifiesAndSupportsRawBody()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var csvText = "customer_id,customer_email,customer_name,subject,description\n" +
                      "C-BOM,bom.user@example.com,BOM User,\"Critical production down, urgent\",Server error 500 timeout across services.\n";
        var bomBytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csvText)).ToArray();

        using var rawContent = new ByteArrayContent(bomBytes);
        rawContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");

        var resp = await client.PostAsync("/tickets/import?format=csv&auto_classify=true", rawContent);
        resp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var summary = await resp.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions);
        summary!.Successful.ShouldBe(1);

        var ticket = await client.GetFromJsonAsync<Ticket>($"/tickets/{summary.ImportedTicketIds[0]}", CustomWebApplicationFactory.ApiJsonOptions);
        ticket!.Category.ShouldBe(TicketCategory.TechnicalIssue);
        ticket.Priority.ShouldBe(TicketPriority.Urgent);
        ticket.ClassificationConfidence.ShouldNotBeNull();
    }
    [Fact]
    public async Task QuotedMultilineFieldsAndNormalizedHeaders_PreserveExactValues()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        const string csv = " CUSTOMER_ID , CUSTOMER_EMAIL , CUSTOMER_NAME , SUBJECT , DESCRIPTION \r\nC,a@example.com,User,\"Invoice, question\",\"First line\r\nSecond line long enough.\"\r\n";
        var response = await client.PostAsync("/tickets/import?format=csv", new StringContent(csv, System.Text.Encoding.UTF8, "text/csv"));
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
        var summary = (await response.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions))!;
        summary.Successful.ShouldBe(1); summary.Failed.ShouldBe(0);
        var ticket = (await client.GetFromJsonAsync<SupportTickets.Api.Models.Ticket>($"/tickets/{summary.ImportedTicketIds.Single()}", CustomWebApplicationFactory.ApiJsonOptions))!;
        ticket.CustomerId.ShouldBe("C"); ticket.Subject.ShouldBe("Invoice, question");
        ticket.Description.ShouldBe("First line\r\nSecond line long enough.");
    }
}
