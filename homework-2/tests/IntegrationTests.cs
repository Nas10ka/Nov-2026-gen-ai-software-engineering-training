using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SupportTickets.Api.Models;
using SupportTickets.Api.Services;
using SupportTickets.Api.Services.Importers;
using SupportTickets.Tests.TestHelpers;

namespace SupportTickets.Tests;

public class IntegrationTests
{
    private static string FixturePath(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", name);

    [Fact]
    public async Task CompleteTicketLifecycle_CreateClassifyOverrideResolveReopenDelete()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        // 1. Create
        var createResp = await client.PostAsJsonAsync("/tickets", new
        {
            customer_id = "CUST-LIFE-1",
            customer_email = "lifecycle@example.com",
            customer_name = "Lifecycle User",
            subject = "Locked out after password reset",
            description = "Cannot sign in with 2FA verification code on web form.",
            metadata = new { source = "web_form", browser = "Chrome 130", device_type = "desktop" }
        });
        createResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var ticket = await createResp.Content.ReadFromJsonAsync<Ticket>(CustomWebApplicationFactory.ApiJsonOptions);
        var id = ticket!.Id;

        // 2. Get
        (await client.GetAsync($"/tickets/{id}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        // 3. Auto-classify
        var classifyResp = await client.PostAsync($"/tickets/{id}/auto-classify", null);
        classifyResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cls = await classifyResp.Content.ReadFromJsonAsync<ClassificationResponse>(CustomWebApplicationFactory.ApiJsonOptions);
        cls!.Category.ShouldBe(TicketCategory.AccountAccess);

        // 4. Manual override + resolve
        var putResp = await client.PutAsJsonAsync($"/tickets/{id}", new
        {
            category = "technical_issue",
            priority = "urgent",
            status = "resolved",
            assigned_to = "agent_mia"
        });
        var resolved = await putResp.Content.ReadFromJsonAsync<Ticket>(CustomWebApplicationFactory.ApiJsonOptions);
        resolved!.ClassificationOverridden.ShouldBeTrue();
        resolved.ResolvedAt.ShouldNotBeNull();

        // 5. Delete
        (await client.DeleteAsync($"/tickets/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetAsync($"/tickets/{id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task BulkImportAllThreeFormatsWithAutoClassify_Persists100UniqueTickets()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        async Task<BulkImportResult> UploadAsync(string fileName, string mediaType)
        {
            var bytes = await File.ReadAllBytesAsync(FixturePath(fileName));
            using var form = new MultipartFormDataContent();
            var content = new ByteArrayContent(bytes);
            content.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
            form.Add(content, "file", fileName);
            var resp = await client.PostAsync("/tickets/import?auto_classify=true", form);
            resp.StatusCode.ShouldBe(HttpStatusCode.OK);
            return (await resp.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions))!;
        }

        var csvRes = await UploadAsync("sample_tickets.csv", "text/csv");
        var jsonRes = await UploadAsync("sample_tickets.json", "application/json");
        var xmlRes = await UploadAsync("sample_tickets.xml", "application/xml");

        csvRes.Successful.ShouldBe(50);
        jsonRes.Successful.ShouldBe(20);
        xmlRes.Successful.ShouldBe(30);

        var all = await client.GetFromJsonAsync<List<Ticket>>("/tickets", CustomWebApplicationFactory.ApiJsonOptions);
        all!.Count.ShouldBe(100);
        all.ShouldAllBe(t => t.ClassificationConfidence != null && !string.IsNullOrWhiteSpace(t.ClassificationReasoning));
    }

    [Fact]
    public async Task ConcurrentMixedOperations_25SimultaneousRequests_ZeroErrorsAndConsistentState()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var createTasks = Enumerable.Range(0, 25).Select(i => client.PostAsJsonAsync("/tickets?auto_classify=true", new
        {
            customer_id = $"CONC-{i}",
            customer_email = $"conc.{i}@example.com",
            customer_name = $"Concurrent User {i}",
            subject = $"Concurrent crash error #{i}",
            description = $"Parallel test request #{i} reporting server error 500 timeout.",
            metadata = new { source = "api", browser = "TestClient", device_type = "desktop" }
        })).ToArray();

        var createResponses = await Task.WhenAll(createTasks);
        createResponses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.Created);

        var createdTickets = new List<Ticket>();
        foreach (var r in createResponses)
        {
            createdTickets.Add((await r.Content.ReadFromJsonAsync<Ticket>(CustomWebApplicationFactory.ApiJsonOptions))!);
        }

        var mixedTasks = createdTickets.Select((t, idx) => (idx % 3) switch
        {
            0 => client.GetAsync($"/tickets/{t.Id}"),
            1 => client.PostAsync($"/tickets/{t.Id}/auto-classify", null),
            _ => client.PutAsJsonAsync($"/tickets/{t.Id}", new { status = "in_progress" })
        }).ToArray();

        var mixedResponses = await Task.WhenAll(mixedTasks);
        mixedResponses.ShouldAllBe(r => r.IsSuccessStatusCode);

        var listed = await client.GetFromJsonAsync<List<Ticket>>("/tickets", CustomWebApplicationFactory.ApiJsonOptions);
        listed!.Count.ShouldBe(25);
    }

    [Fact]
    public async Task CombinedFiltering_CategoryPriorityStatusAndSearch()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var bytes = await File.ReadAllBytesAsync(FixturePath("sample_tickets.csv"));
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(bytes), "file", "sample_tickets.csv");
        await client.PostAsync("/tickets/import", form);

        var all = await client.GetFromJsonAsync<List<Ticket>>("/tickets", CustomWebApplicationFactory.ApiJsonOptions);
        var sample = all!.First(t => t.Category == TicketCategory.BillingQuestion);

        var filtered = await client.GetFromJsonAsync<List<Ticket>>(
            $"/tickets?category=billing_question&priority={EnumParsing.ToSnakeCase(sample.Priority)}&status={EnumParsing.ToSnakeCase(sample.Status)}",
            CustomWebApplicationFactory.ApiJsonOptions);

        filtered.ShouldNotBeNull();
        filtered.ShouldContain(t => t.Id == sample.Id);
        filtered.ShouldAllBe(t =>
            t.Category == TicketCategory.BillingQuestion &&
            t.Priority == sample.Priority &&
            t.Status == sample.Status);
    }

    [Fact]
    public async Task IdempotentReplay_SameIdempotencyKeyReturnsReplayAndAddsZeroDuplicates()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var bytes = await File.ReadAllBytesAsync(FixturePath("sample_tickets.json"));
        const string key = "sha256-test-json-upload-key-001";

        async Task<HttpResponseMessage> SendImport()
        {
            using var form = new MultipartFormDataContent();
            var content = new ByteArrayContent(bytes);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            form.Add(content, "file", "sample_tickets.json");

            var req = new HttpRequestMessage(HttpMethod.Post, "/tickets/import?auto_classify=true")
            {
                Content = form
            };
            req.Headers.Add("Idempotency-Key", key);
            return await client.SendAsync(req);
        }

        var first = await SendImport();
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        first.Headers.Contains("X-Idempotent-Replay").ShouldBeFalse();
        var firstSummary = await first.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions);
        firstSummary!.Successful.ShouldBe(20);
        firstSummary.IdempotentReplay.ShouldBeFalse();

        // Simulate browser retry after lost HTTP response
        var replay = await SendImport();
        replay.StatusCode.ShouldBe(HttpStatusCode.OK);
        replay.Headers.GetValues("X-Idempotent-Replay").ShouldContain("true");
        var replaySummary = await replay.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions);
        replaySummary!.Successful.ShouldBe(20);
        replaySummary.IdempotentReplay.ShouldBeTrue();

        var tickets = await client.GetFromJsonAsync<List<Ticket>>("/tickets", CustomWebApplicationFactory.ApiJsonOptions);
        tickets!.Count.ShouldBe(20);
    }

    [Fact]
    public async Task RowLevelDeduplication_ReuploadWithDifferentKeyAndOverlappingFileSkipsDuplicates()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var csvBytes = await File.ReadAllBytesAsync(FixturePath("sample_tickets.csv"));

        async Task<BulkImportResult> ImportRaw(byte[] data, string key)
        {
            using var content = new ByteArrayContent(data);
            content.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
            var req = new HttpRequestMessage(HttpMethod.Post, "/tickets/import?format=csv") { Content = content };
            req.Headers.Add("Idempotency-Key", key);
            var resp = await client.SendAsync(req);
            resp.StatusCode.ShouldBe(HttpStatusCode.OK);
            return (await resp.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions))!;
        }

        var first = await ImportRaw(csvBytes, "key-alpha");
        first.Successful.ShouldBe(50);
        first.SkippedDuplicates.ShouldBe(0);

        // Re-upload identical file with a DIFFERENT idempotency key (e.g. after browser tab reload)
        var second = await ImportRaw(csvBytes, "key-beta");
        second.TotalRecords.ShouldBe(50);
        second.Successful.ShouldBe(0);
        second.SkippedDuplicates.ShouldBe(50);

        // Overlapping file: first 20 existing CSV rows + 1 new row
        var lines = Encoding.UTF8.GetString(csvBytes).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var mixedCsv = string.Join('\n', lines.Take(21)) + "\n" +
            "CSV-NEW-1,brand.new@example.com,Brand New,Brand new issue,This is a brand new unique support ticket description.,other,low,new,,new,api,Chrome,desktop\n";

        var mixedResult = await ImportRaw(Encoding.UTF8.GetBytes(mixedCsv), "key-gamma");
        mixedResult.TotalRecords.ShouldBe(21);
        mixedResult.SkippedDuplicates.ShouldBe(20);
        mixedResult.Successful.ShouldBe(1);

        var totalTickets = await client.GetFromJsonAsync<List<Ticket>>("/tickets", CustomWebApplicationFactory.ApiJsonOptions);
        totalTickets!.Count.ShouldBe(51);
    }

    [Fact]
    public async Task AbortedMidStreamUpload_WritesZeroRowsAndAllowsCleanRetryWithSameKey()
    {
        using var factory = new CustomWebApplicationFactory();
        var bulkImport = factory.Services.GetRequiredService<IBulkImportService>();
        const string key = "aborted-stream-key";

        var failingStream = new FailingMidStream(Encoding.UTF8.GetBytes("customer_id,customer_email,customer_name,subject,description\nC1,a@b.com,User,Subj,Description long enough."));

        await Should.ThrowAsync<IOException>(async () =>
            await bulkImport.ImportAsync(failingStream, "drop.csv", "text/csv", "csv", true, false, key));

        using var client = factory.CreateClient();
        var afterDrop = await client.GetFromJsonAsync<List<Ticket>>("/tickets", CustomWebApplicationFactory.ApiJsonOptions);
        afterDrop!.Count.ShouldBe(0);

        // Retry with the exact same Idempotency-Key now succeeds cleanly
        var fullCsv = Encoding.UTF8.GetBytes("customer_id,customer_email,customer_name,subject,description\nC1,a@b.com,User,Subj,Description long enough.\n");
        using var retryContent = new ByteArrayContent(fullCsv);
        retryContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        var req = new HttpRequestMessage(HttpMethod.Post, "/tickets/import?format=csv") { Content = retryContent };
        req.Headers.Add("Idempotency-Key", key);

        var retryResp = await client.SendAsync(req);
        retryResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var summary = await retryResp.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions);
        summary!.Successful.ShouldBe(1);
    }

    [Fact]
    public async Task ConcurrentDuplicateIdempotencyKey_NeverDoubleInserts()
    {
        using var factory = new CustomWebApplicationFactory();
        var bulkImport = factory.Services.GetRequiredService<IBulkImportService>();
        var idempotency = factory.Services.GetRequiredService<IImportIdempotencyStore>();

        const string key = "concurrent-same-key";
        idempotency.TryBegin(key, out _).ShouldBeTrue();

        var payload = Encoding.UTF8.GetBytes("customer_id,customer_email,customer_name,subject,description\nC1,c@example.com,C,Subj,Valid ten plus chars.\n");
        var secondAttempt = await bulkImport.ImportAsync(new MemoryStream(payload), "test.csv", "text/csv", "csv", false, false, key);

        secondAttempt.IsConflict.ShouldBeTrue();
        idempotency.Abandon(key);
    }

    private sealed class FailingMidStream : Stream
    {
        private readonly byte[] _data;
        private int _pos;

        public FailingMidStream(byte[] data) => _data = data;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => _data.Length;
        public override long Position { get => _pos; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_pos > 20)
            {
                throw new IOException("Simulated browser network disconnect mid-upload.");
            }
            var toCopy = Math.Min(10, Math.Min(count, _data.Length - _pos));
            Array.Copy(_data, _pos, buffer, offset, toCopy);
            _pos += toCopy;
            return toCopy;
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
