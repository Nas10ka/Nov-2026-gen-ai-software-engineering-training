using Shouldly;
using SupportTickets.Api.Models;
using SupportTickets.Api.Repositories;
using SupportTickets.Api.Services;
using SupportTickets.Tests.TestHelpers;

namespace SupportTickets.Tests;

public class ServiceConcurrencyTests
{
    private sealed class CoordinatedRepository : ITicketRepository, IDisposable
    {
        public InMemoryTicketRepository Inner { get; } = new();
        public Barrier? UpdateStart { get; set; }
        public TaskCompletionSource? BeforeWrite { get; set; }
        public ManualResetEventSlim Release { get; } = new();
        public int Count => Inner.Count;
        public Ticket Add(Ticket ticket) => Inner.Add(ticket);
        public bool TryAddUnique(Ticket ticket, bool allowDuplicates, out Guid existingTicketId) => Inner.TryAddUnique(ticket, allowDuplicates, out existingTicketId);
        public Ticket? GetById(Guid id)
        {
            var snapshot = Inner.GetById(id);
            // A read/modify/write implementation must expose both stale snapshots before either write.
            SynchronizeUpdates();
            return snapshot;
        }
        public IReadOnlyList<Ticket> GetAll(TicketCategory? category = null, TicketPriority? priority = null, TicketStatus? status = null, string? assignedTo = null, string? search = null) => Inner.GetAll(category, priority, status, assignedTo, search);
        public Ticket? Update(Ticket ticket) { PauseWrite(); return Inner.Update(ticket); }
        public Ticket? Update(Guid id, Func<Ticket, Ticket?> transform)
        {
            SynchronizeUpdates(); PauseWrite();
            return Inner.Update(id, transform);
        }
        public bool Delete(Guid id) => Inner.Delete(id);
        private void SynchronizeUpdates()
        {
            if (UpdateStart is not null && !UpdateStart.SignalAndWait(TimeSpan.FromSeconds(10)))
                throw new TimeoutException("Concurrent update did not arrive.");
        }
        private void PauseWrite()
        {
            if (BeforeWrite is null) return;
            BeforeWrite.TrySetResult();
            if (!Release.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException("Write was not released.");
        }
        public void Dispose() { UpdateStart?.Dispose(); Release.Dispose(); }
    }

    private static Ticket Make() => new() { Id = Guid.NewGuid(), CustomerEmail = "c@example.com", Subject = "Invoice", Description = "Description long enough." };
    private static TicketService Service(ITicketRepository repo) => new(repo, new AutoClassificationService(new FakeLogger<AutoClassificationService>()));

    [Fact]
    public async Task ConcurrentPatchRequests_UseLatestStoredFields()
    {
        using var repo = new CoordinatedRepository { UpdateStart = new Barrier(2) };
        var ticket = repo.Inner.Add(Make()); var service = Service(repo);
        var subject = Task.Run(() => service.Update(ticket.Id, new() { Subject = "Changed" }));
        var assignee = Task.Run(() => service.Update(ticket.Id, new() { AssignedTo = "Agent" }));
        var results = await Task.WhenAll(subject, assignee);
        results.ShouldAllBe(r => r.Validation.IsValid && !r.NotFound);
        var saved = repo.Inner.GetById(ticket.Id)!;
        saved.Subject.ShouldBe("Changed"); saved.AssignedTo.ShouldBe("Agent");
    }

    [Fact]
    public async Task DeleteBeforeClassificationCommit_ReturnsNotFoundWithoutResurrection()
    {
        using var repo = new CoordinatedRepository { BeforeWrite = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        var ticket = repo.Inner.Add(Make()); var service = Service(repo);
        var classification = Task.Run(() => service.AutoClassify(ticket.Id));
        try
        {
            await repo.BeforeWrite.Task.WaitAsync(TimeSpan.FromSeconds(10));
            service.Delete(ticket.Id).ShouldBeTrue();
        }
        finally { repo.Release.Set(); }
        (await classification).ShouldBeNull();
        repo.Inner.GetById(ticket.Id).ShouldBeNull(); repo.Count.ShouldBe(0);
    }
}
