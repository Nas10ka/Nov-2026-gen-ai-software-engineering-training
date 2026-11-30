using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;
using SupportTickets.Api.Models;
using SupportTickets.Api.Services.Importers;
using SupportTickets.Tests.TestHelpers;

namespace SupportTickets.Tests;

public class ConcurrencyHttpTests
{
    private sealed class GatedParser : ITicketParser, IDisposable
    {
        public string Format => "json";
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ManualResetEventSlim Release { get; } = new();
        public IReadOnlyList<CreateTicketRequest> Parse(Stream stream)
        {
            Entered.TrySetResult();
            if (!Release.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException("Test parser was not released.");
            return new JsonTicketParser().Parse(stream);
        }
        public void Dispose() => Release.Dispose();
    }

    [Fact]
    public async Task IdenticalKeyHttpRequests_ConflictPendingThenReplayWithoutDuplicateInserts()
    {
        using var gate = new GatedParser();
        using var root = new CustomWebApplicationFactory();
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<ITicketParser>(); services.AddSingleton<ITicketParser>(gate);
        }));
        using var client = factory.CreateClient();
        async Task<HttpResponseMessage> Send(string subject = "Same")
        {
            var payload = """[{"customer_id":"C","customer_email":"c@example.com","customer_name":"User","subject":"SUBJECT","description":"A sufficiently long description."}]""".Replace("SUBJECT", subject);
            using var request = new HttpRequestMessage(HttpMethod.Post, "/tickets/import?format=json&allow_duplicates=true")
            { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
            request.Headers.Add("Idempotency-Key", "concurrent-key");
            return await client.SendAsync(request);
        }
        var first = Task.Run(() => Send());
        try
        {
            await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            var pending = await Send();
            pending.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await pending.Content.ReadAsStringAsync()).ShouldContain("currently in progress");
            pending.Headers.Contains("X-Idempotent-Replay").ShouldBeFalse();
            (await Send("Changed")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        }
        finally { gate.Release.Set(); }
        var completed = await first;
        completed.StatusCode.ShouldBe(HttpStatusCode.OK);
        completed.Headers.Contains("X-Idempotent-Replay").ShouldBeFalse();
        var original = (await completed.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions))!;
        original.Successful.ShouldBe(1);
        var replay = await Send();
        replay.StatusCode.ShouldBe(HttpStatusCode.OK);
        replay.Headers.GetValues("X-Idempotent-Replay").Single().ShouldBe("true");
        var replayed = (await replay.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions))!;
        replayed.IdempotentReplay.ShouldBeTrue(); replayed.ImportedTicketIds.ShouldBe(original.ImportedTicketIds);
        var tickets = (await client.GetFromJsonAsync<List<Ticket>>("/tickets", CustomWebApplicationFactory.ApiJsonOptions))!;
        tickets.Select(t => t.Id).ShouldBe(original.ImportedTicketIds);
    }
}
