using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using SupportTickets.Api.Models;
using SupportTickets.Api.Repositories;
using SupportTickets.Api.Services;
using SupportTickets.Api.Services.Importers;
using SupportTickets.Tests.TestHelpers;

namespace SupportTickets.Tests;

public class AuditRegressionTests
{
    private static Ticket Make(string subject = "Part|One", string description = "Two remains long enough.") => new()
    {
        Id = Guid.NewGuid(), CustomerId = "C", CustomerEmail = "same@example.com",
        CustomerName = "User", Subject = subject, Description = description,
        Tags = ["original"], ClassificationKeywords = ["keyword"], Metadata = new() { Browser = "Browser" }
    };

    [Fact]
    public void Fingerprints_EncodeTupleAndPreserveNormalization()
    {
        var repo = new InMemoryTicketRepository();
        repo.TryAddUnique(Make(), false, out _).ShouldBeTrue();
        repo.TryAddUnique(Make("Part", "One|Two remains long enough."), false, out _).ShouldBeTrue();
        repo.TryAddUnique(Make(" PART|ONE ", " TWO REMAINS LONG ENOUGH. "), false, out _).ShouldBeFalse();
        repo.TryAddUnique(Make("Distinct"), false, out _).ShouldBeTrue();
        repo.Count.ShouldBe(3);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DuplicateOwnership_SurvivesOwnerDeletionOrContentUpdate(bool update)
    {
        var repo = new InMemoryTicketRepository();
        var owner = repo.Add(Make());
        var survivor = Make();
        repo.TryAddUnique(survivor, true, out _).ShouldBeTrue();
        if (update) { owner.Subject = "Changed"; repo.Update(owner); }
        else repo.Delete(owner.Id).ShouldBeTrue();
        repo.TryAddUnique(Make(), false, out var existing).ShouldBeFalse();
        existing.ShouldBe(survivor.Id);
        repo.Delete(survivor.Id).ShouldBeTrue();
        repo.TryAddUnique(Make(), false, out _).ShouldBeTrue();
        if (update) repo.TryAddUnique(Make("Changed"), false, out _).ShouldBeFalse();
    }

    [Fact]
    public void Repository_DeepCopiesSuppliedAndReturnedCollections()
    {
        var repo = new InMemoryTicketRepository();
        var source = Make();
        var returned = repo.Add(source);
        source.Tags.Clear(); source.Metadata.Browser = "changed"; source.ClassificationKeywords.Clear();
        returned.Tags.Clear(); returned.Metadata.Browser = "changed"; returned.ClassificationKeywords.Clear();
        var fetched = repo.GetById(source.Id)!;
        fetched.Tags.ShouldBe(["original"]); fetched.Metadata.Browser.ShouldBe("Browser");
        fetched.ClassificationKeywords.ShouldBe(["keyword"]);
        fetched.Tags.Clear(); fetched.Metadata.Browser = "other"; fetched.ClassificationKeywords.Clear();
        var listed = repo.GetAll().Single();
        listed.Tags.ShouldBe(["original"]); listed.Metadata.Browser.ShouldBe("Browser");
        listed.ClassificationKeywords.ShouldBe(["keyword"]);
        listed.Tags.Clear(); listed.Metadata.Browser = "other"; listed.ClassificationKeywords.Clear();
        repo.GetById(source.Id)!.Tags.ShouldBe(["original"]);
    }

    [Fact]
    public async Task ConcurrentUniqueImports_OnlyOneInsert()
    {
        var repo = new InMemoryTicketRepository();
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, 24).Select(async index =>
        {
            await start.Task;
            return repo.TryAddUnique(Make(), false, out _);
        }).ToArray();
        start.SetResult();
        (await Task.WhenAll(tasks)).Count(success => success).ShouldBe(1);
        repo.Count.ShouldBe(1);
    }

    private const string Row = """{"customer_id":"C","customer_email":"c@example.com","customer_name":"User","subject":"Subject","description":"Description long enough.","tags":["one","two"],"metadata":{"source":"email","browser":"Firefox","device_type":"mobile"}}""";

    [Theory]
    [InlineData("[null]", 0, 1, 1)]
    [InlineData("[ROW,null]", 1, 1, 2)]
    [InlineData("[{},null,ROW]", 1, 2, 1)]
    [InlineData("{\"tickets\":[ROW,null]}", 1, 1, 2)]
    public async Task NullRows_ReturnStructuredErrorsAndPersistOnlyValidRows(string input, int successful, int failed, int firstError)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var response = await client.PostAsync("/tickets/import?format=json", new StringContent(input.Replace("ROW", Row), Encoding.UTF8, "application/json"));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var summary = (await response.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions))!;
        summary.Successful.ShouldBe(successful); summary.Failed.ShouldBe(failed);
        summary.Errors[0].RecordIndex.ShouldBe(firstError);
        summary.Errors.SelectMany(e => e.Errors).ShouldContain("Ticket record must be an object, not null.");
        var tickets = (await client.GetFromJsonAsync<List<Ticket>>("/tickets", CustomWebApplicationFactory.ApiJsonOptions))!;
        tickets.Count.ShouldBe(successful);
        if (successful > 0)
        {
            tickets[0].Tags.ShouldBe(["one", "two"]);
            tickets[0].Metadata.Source.ShouldBe(TicketSource.Email);
            tickets[0].Metadata.Browser.ShouldBe("Firefox");
            tickets[0].Metadata.DeviceType.ShouldBe(DeviceType.Mobile);
        }
    }

    [Theory]
    [InlineData("bytes")]
    [InlineData("classify")]
    [InlineData("duplicates")]
    [InlineData("format")]
    public async Task Idempotency_RejectsChangedPayloadOrOptions(string changed)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        async Task<HttpResponseMessage> Send(string body, string options)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/tickets/import?" + options)
            { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            request.Headers.Add("Idempotency-Key", "bound-key");
            return await client.SendAsync(request);
        }
        (await Send("[" + Row + "]", "format=json")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = changed == "bytes" ? "[" + Row.Replace("Subject", "Changed") + "]" : "[" + Row + "]";
        var options = changed switch { "classify" => "format=json&auto_classify=true", "duplicates" => "format=json&allow_duplicates=true", "format" => "format=csv", _ => "format=json" };
        var mismatch = await Send(body, options);
        mismatch.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await mismatch.Content.ReadAsStringAsync()).ShouldContain("different content or import options");
        var replay = await Send("[" + Row + "]", "format=json");
        replay.StatusCode.ShouldBe(HttpStatusCode.OK);
        replay.Headers.GetValues("X-Idempotent-Replay").Single().ShouldBe("true");
        var summary = (await replay.Content.ReadFromJsonAsync<BulkImportResult>(CustomWebApplicationFactory.ApiJsonOptions))!;
        summary.IdempotentReplay.ShouldBeTrue(); summary.Successful.ShouldBe(1);
        (await client.GetFromJsonAsync<List<Ticket>>("/tickets", CustomWebApplicationFactory.ApiJsonOptions))!.Count.ShouldBe(1);
    }

    [Fact]
    public void IdempotencyStore_ClonesInputAndEverySnapshot()
    {
        var store = new InMemoryImportIdempotencyStore();
        store.TryBegin("key", out _, "identity").ShouldBeTrue();
        store.TryBegin("key", out var pending).ShouldBeFalse();
        pending!.State = IdempotencyState.Completed; pending.PayloadIdentity = "corrupt";
        store.TryBegin("key", out pending).ShouldBeFalse();
        pending!.State.ShouldBe(IdempotencyState.InProgress); pending.PayloadIdentity.ShouldBe("identity");
        var id = Guid.NewGuid();
        var summary = new BulkImportResult { Successful = 1, ImportedTicketIds = [id], Errors = [new() { RecordIndex = 2, Errors = ["error"] }] };
        store.MarkCompleted("key", summary);
        summary.Successful = 9; summary.ImportedTicketIds.Clear(); summary.Errors[0].Errors.Clear();
        store.TryBegin("key", out var snapshot).ShouldBeFalse();
        snapshot!.Result!.Successful.ShouldBe(1); snapshot.Result.ImportedTicketIds.ShouldBe([id]);
        snapshot.Result.Errors[0].Errors.ShouldBe(["error"]);
        snapshot.Result.ImportedTicketIds.Clear(); snapshot.Result.Errors.Clear();
        store.TryBegin("key", out snapshot).ShouldBeFalse();
        snapshot!.Result!.ImportedTicketIds.ShouldBe([id]); snapshot.Result.Errors[0].Errors.ShouldBe(["error"]);
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void IdempotencyExpiry_RemovesOnlyCompletedEntriesAndEnforcesCapacity()
    {
        var clock = new Clock();
        var store = new InMemoryImportIdempotencyStore(Options.Create(new ImportIdempotencyOptions { Capacity = 2, Retention = TimeSpan.FromMinutes(1) }), clock);
        store.TryBegin("pending", out _).ShouldBeTrue(); store.TryBegin("done", out _).ShouldBeTrue();
        store.MarkCompleted("done", new());
        Should.Throw<BadHttpRequestException>(() => store.TryBegin("full", out _)).StatusCode.ShouldBe(503);
        clock.Now += TimeSpan.FromMinutes(1);
        store.TryBegin("pending", out var pending).ShouldBeFalse(); pending!.State.ShouldBe(IdempotencyState.InProgress);
        store.TryBegin("new", out _).ShouldBeTrue();
        store.Abandon("new"); store.Abandon("pending");
        store.TryBegin("pending", out _).ShouldBeTrue();
    }

    [Theory]
    [InlineData(1, 5, "byte limit")]
    [InlineData(10000, 1, "record limit")]
    public async Task ImportLimits_RejectBeforeAnyWrites(int bytes, int records, string message)
    {
        var repo = new InMemoryTicketRepository();
        var service = new BulkImportService([new JsonTicketParser()], repo,
            new AutoClassificationService(new FakeLogger<AutoClassificationService>()), new InMemoryImportIdempotencyStore(),
            new FakeLogger<BulkImportService>(), Options.Create(new ImportLimitsOptions { MaxUploadBytes = bytes, MaxRecords = records }));
        var error = await Should.ThrowAsync<FormatException>(() => service.ImportAsync(new MemoryStream(Encoding.UTF8.GetBytes("[" + Row + "," + Row + "]")), "a.json", null, null, false, true, "limits"));
        error.Message.ShouldContain(message); repo.Count.ShouldBe(0);
    }

    [Fact]
    public async Task ConcurrentUpdates_PreserveIndependentFieldsAndResolvedLifecycle()
    {
        var repo = new InMemoryTicketRepository();
        var service = new TicketService(repo, new AutoClassificationService(new FakeLogger<AutoClassificationService>()));
        var ticket = repo.Add(Make());
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var updates = new[] { new UpdateTicketRequest { Subject = "Changed subject" }, new UpdateTicketRequest { AssignedTo = "Agent" }, new UpdateTicketRequest { Status = "resolved" } };
        var tasks = updates.Select(async update => { await start.Task; return service.Update(ticket.Id, update); }).ToArray();
        start.SetResult();
        foreach (var result in await Task.WhenAll(tasks)) { result.Validation.IsValid.ShouldBeTrue(); result.NotFound.ShouldBeFalse(); }
        var saved = repo.GetById(ticket.Id)!;
        saved.Subject.ShouldBe("Changed subject"); saved.AssignedTo.ShouldBe("Agent");
        saved.Status.ShouldBe(TicketStatus.Resolved); saved.ResolvedAt.ShouldNotBeNull();
        service.Update(ticket.Id, new() { Status = "in_progress" }).Ticket!.ResolvedAt.ShouldBeNull();
        service.Delete(ticket.Id).ShouldBeTrue(); service.AutoClassify(ticket.Id).ShouldBeNull();
    }
}
