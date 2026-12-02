using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Shouldly;
using SupportTickets.Api.Models;
using SupportTickets.Api.Repositories;
using SupportTickets.Api.Services;
using SupportTickets.Tests.TestHelpers;
using Xunit.Abstractions;

namespace SupportTickets.Tests;

public class PerformanceTests
{
    private readonly ITestOutputHelper _output;

    public PerformanceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static string FixturePath(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", name);

    [Fact]
    public async Task Benchmark_SingleTicketCreationLatency_Under50msAverage()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        // Warmup
        await client.PostAsJsonAsync("/tickets", new
        {
            customer_id = "WARMUP",
            customer_email = "warmup@example.com",
            customer_name = "Warmup",
            subject = "Warmup ticket",
            description = "Warmup description for JIT stabilization."
        });

        var sw = Stopwatch.StartNew();
        for (var i = 0; i < 50; i++)
        {
            var resp = await client.PostAsJsonAsync("/tickets", new
            {
                customer_id = $"PERF-{i}",
                customer_email = $"perf.{i}@example.com",
                customer_name = $"Perf User {i}",
                subject = $"Performance test ticket #{i}",
                description = $"Automated performance benchmark ticket payload number {i}."
            });
            resp.StatusCode.ShouldBe(HttpStatusCode.Created);
        }
        sw.Stop();

        var avgMs = sw.Elapsed.TotalMilliseconds / 50.0;
        _output.WriteLine($"[BENCHMARK] Single POST /tickets average over 50 requests: {avgMs:F2} ms (total {sw.Elapsed.TotalMilliseconds:F2} ms)");
        avgMs.ShouldBeLessThan(50.0);
    }

    [Fact]
    public async Task Benchmark_BulkImport50CsvTickets_Under500ms()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var bytes = await File.ReadAllBytesAsync(FixturePath("sample_tickets.csv"));

        // Warmup endpoint
        await client.GetAsync("/health");

        var sw = Stopwatch.StartNew();
        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        form.Add(fileContent, "file", "sample_tickets.csv");

        var resp = await client.PostAsync("/tickets/import?auto_classify=true", form);
        sw.Stop();

        resp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var summary = (await resp.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions))!;
        summary.TotalRecords.ShouldBe(50); summary.Successful.ShouldBe(50); summary.Failed.ShouldBe(0); summary.SkippedDuplicates.ShouldBe(0);
        _output.WriteLine($"[BENCHMARK] Bulk CSV import (50 tickets + auto-classify): {sw.Elapsed.TotalMilliseconds:F2} ms");
        sw.Elapsed.TotalMilliseconds.ShouldBeLessThan(500.0);
    }

    [Fact]
    public async Task Benchmark_BulkImport100TicketsAllFormats_Under1000ms()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        await client.GetAsync("/health");

        var csv = await File.ReadAllBytesAsync(FixturePath("sample_tickets.csv"));
        var json = await File.ReadAllBytesAsync(FixturePath("sample_tickets.json"));
        var xml = await File.ReadAllBytesAsync(FixturePath("sample_tickets.xml"));

        var sw = Stopwatch.StartNew();
        foreach (var (bytes, name, mime) in new[] { (csv, "sample_tickets.csv", "text/csv"), (json, "sample_tickets.json", "application/json"), (xml, "sample_tickets.xml", "application/xml") })
        {
            using var form = new MultipartFormDataContent();
            var content = new ByteArrayContent(bytes);
            content.Headers.ContentType = new MediaTypeHeaderValue(mime);
            form.Add(content, "file", name);
            var resp = await client.PostAsync("/tickets/import?auto_classify=true", form);
            resp.StatusCode.ShouldBe(HttpStatusCode.OK);
            var summary = (await resp.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions))!;
            var expected = name.EndsWith("csv") ? 50 : name.EndsWith("json") ? 20 : 30;
            summary.TotalRecords.ShouldBe(expected); summary.Successful.ShouldBe(expected);
            summary.Failed.ShouldBe(0); summary.SkippedDuplicates.ShouldBe(0);
        }
        sw.Stop();

        _output.WriteLine($"[BENCHMARK] Combined 100-ticket import (CSV+JSON+XML + auto-classify): {sw.Elapsed.TotalMilliseconds:F2} ms");
        sw.Elapsed.TotalMilliseconds.ShouldBeLessThan(1000.0);
    }

    [Fact]
    public async Task Benchmark_FilteredListingOver500Tickets_Under100ms()
    {
        using var factory = new CustomWebApplicationFactory();
        var repo = (InMemoryTicketRepository)factory.Services.GetService(typeof(ITicketRepository))!;
        for (var i = 0; i < 500; i++)
        {
            repo.Add(new Ticket
            {
                Id = Guid.NewGuid(),
                CustomerId = $"B-{i}",
                CustomerEmail = $"b{i}@example.com",
                CustomerName = $"User {i}",
                Subject = i % 5 == 0 ? $"Billing invoice #{i}" : $"General issue #{i}",
                Description = "Benchmark ticket seeded directly into repository for list filtering.",
                Category = i % 5 == 0 ? TicketCategory.BillingQuestion : TicketCategory.TechnicalIssue,
                Priority = i % 2 == 0 ? TicketPriority.High : TicketPriority.Medium,
                Status = TicketStatus.New,
                CreatedAt = DateTime.UtcNow.AddMinutes(-i),
                UpdatedAt = DateTime.UtcNow
            });
        }

        using var client = factory.CreateClient();
        await client.GetAsync("/tickets"); // warmup

        var sw = Stopwatch.StartNew();
        var filtered = await client.GetFromJsonAsync<List<Ticket>>(
            "/tickets?category=billing_question&priority=high&status=new&search=invoice",
            CustomWebApplicationFactory.ApiJsonOptions);
        sw.Stop();

        filtered!.Count.ShouldBe(50);
        filtered.Select(t => t.CustomerId).Order().ShouldBe(Enumerable.Range(0, 50).Select(i => $"B-{i * 10}").Order());
        filtered.ShouldAllBe(t => t.Category == TicketCategory.BillingQuestion && t.Priority == TicketPriority.High && t.Status == TicketStatus.New && t.Subject.Contains("invoice"));
        _output.WriteLine($"[BENCHMARK] Filtered GET /tickets over 500 records: {sw.Elapsed.TotalMilliseconds:F2} ms");
        sw.Elapsed.TotalMilliseconds.ShouldBeLessThan(100.0);
    }

    [Fact]
    public void Benchmark_100AutoClassifications_Under200ms()
    {
        var classifier = new AutoClassificationService(new FakeLogger<AutoClassificationService>());
        var sample = new Ticket
        {
            Id = Guid.NewGuid(),
            CustomerId = "C-BENCH",
            CustomerEmail = "bench@example.com",
            CustomerName = "Bench",
            Subject = "CRITICAL production down: 2FA login returns 500 error",
            Description = "Cannot access workspace after password reset; server error timeout blocking team ASAP."
        };

        classifier.Classify(sample); // warmup

        var sw = Stopwatch.StartNew();
        for (var i = 0; i < 100; i++)
        {
            classifier.Classify(sample);
        }
        sw.Stop();

        _output.WriteLine($"[BENCHMARK] 100 consecutive auto-classifications: {sw.Elapsed.TotalMilliseconds:F2} ms");
        sw.Elapsed.TotalMilliseconds.ShouldBeLessThan(200.0);
    }
}
