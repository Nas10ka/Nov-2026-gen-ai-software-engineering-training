using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Shouldly;
using SupportTickets.Api.Models;
using SupportTickets.Tests.TestHelpers;

namespace SupportTickets.Tests;

public class ImportXmlTests
{
    private static string FixturePath(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", name);

    private static MultipartFormDataContent CreateFileForm(byte[] bytes, string fileName, string mediaType = "application/xml")
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        form.Add(fileContent, "file", fileName);
        return form;
    }

    [Fact]
    public async Task ImportSampleXml30Tickets_SucceedsAll30AndPreservesTagsAndMetadata()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var bytes = await File.ReadAllBytesAsync(FixturePath("sample_tickets.xml"));
        using var form = CreateFileForm(bytes, "sample_tickets.xml");

        var resp = await client.PostAsync("/tickets/import", form);
        resp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var summary = await resp.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions);
        summary.ShouldNotBeNull();
        summary.TotalRecords.ShouldBe(30);
        summary.Successful.ShouldBe(30);
        summary.Failed.ShouldBe(0);

        var tickets = await client.GetFromJsonAsync<List<Ticket>>("/tickets", CustomWebApplicationFactory.ApiJsonOptions);
        tickets!.Count.ShouldBe(30);
        tickets.ShouldContain(t => t.Tags.Contains("xml"));
    }

    [Fact]
    public async Task ImportInvalidXml_ReturnsPartialSuccessWithErrors()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var bytes = await File.ReadAllBytesAsync(FixturePath("invalid_tickets.xml"));
        using var form = CreateFileForm(bytes, "invalid_tickets.xml");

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
    public async Task ImportMalformedXml_Returns400()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var bytes = await File.ReadAllBytesAsync(FixturePath("malformed.xml"));
        using var form = CreateFileForm(bytes, "malformed.xml");

        var resp = await client.PostAsync("/tickets/import", form);
        resp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ImportXmlWithXxeDtdPayload_RejectedSafelyWith400()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var xxe = """
        <?xml version="1.0"?>
        <!DOCTYPE foo [ <!ENTITY xxe SYSTEM "file:///etc/passwd"> ]>
        <tickets>
          <ticket>
            <customer_id>C-XXE</customer_id>
            <customer_email>xxe@example.com</customer_email>
            <customer_name>XXE Test</customer_name>
            <subject>Security probe</subject>
            <description>Attempting entity expansion &xxe; inside XML payload.</description>
          </ticket>
        </tickets>
        """;

        using var content = new StringContent(xxe, Encoding.UTF8, "application/xml");
        var resp = await client.PostAsync("/tickets/import", content);
        resp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("<orders><order/></orders>")]
    [InlineData("<tickets></tickets>")]
    public async Task ImportWrongRootOrEmptyTicketsXml_Returns400(string xml)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        using var content = new StringContent(xml, Encoding.UTF8, "application/xml");
        var resp = await client.PostAsync("/tickets/import", content);
        resp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ImportXmlEntitiesAndAutoClassify_WorkCleanly()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var xml = """
        <?xml version="1.0" encoding="utf-8"?>
        <tickets>
          <ticket>
            <customer_id>C-ENT</customer_id>
            <customer_email>ent@example.com</customer_email>
            <customer_name>Entities &amp; Co</customer_name>
            <subject>Refund &amp; invoice question</subject>
            <description><![CDATA[Payment & billing charge occurred twice on our card; urgent review needed.]]></description>
          </ticket>
        </tickets>
        """;

        using var content = new StringContent(xml, Encoding.UTF8, "application/xml");
        var resp = await client.PostAsync("/tickets/import?auto_classify=true", content);
        resp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var summary = await resp.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions);
        summary!.Successful.ShouldBe(1);

        var ticket = await client.GetFromJsonAsync<Ticket>($"/tickets/{summary.ImportedTicketIds[0]}", CustomWebApplicationFactory.ApiJsonOptions);
        ticket!.CustomerName.ShouldBe("Entities & Co");
        ticket.Category.ShouldBe(TicketCategory.BillingQuestion);
    }

    [Fact]
    public async Task ImportUnsupportedFileFormat_Returns400()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        using var form = CreateFileForm(Encoding.UTF8.GetBytes("plain text"), "notes.txt", "text/plain");
        var resp = await client.PostAsync("/tickets/import", form);
        resp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
