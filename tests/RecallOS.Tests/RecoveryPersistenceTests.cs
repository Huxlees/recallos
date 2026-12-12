using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RecallOS.Api.Data;
using RecallOS.Api.Domain;
using RecallOS.Api.Features;

namespace RecallOS.Tests;

public sealed class RecoveryPersistenceTests
{
    [Fact]
    public async Task ParallelWorkersAndAReopenedDatabaseKeepOneAttemptAndThePinnedPolicy()
    {
        var directory = Directory.CreateTempSubdirectory("recallos-recovery-");
        var database = Path.Combine(directory.FullName, "synthetic.db");
        var connection = new SqliteConnectionStringBuilder { DataSource = database, Pooling = false }.ConnectionString;
        var clinicId = Guid.NewGuid();
        var clock = new RecoveryClock(new DateTimeOffset(2026, 12, 11, 0, 0, 0, TimeSpan.Zero));
        var now = Rules.Now(clock);
        var patient = new Patient
        {
            ClinicId = clinicId, ExternalId = "RECOVERY-FILE", Name = "Synthetic Restart Patient",
            PreferredChannel = Channel.Sms, Phone = "+12025550100", Consent = true
        };
        var policy = new WorkflowPolicy
        {
            ClinicId = clinicId, Version = 1, Name = "Original policy", RequireApproval = false, RetryMinutes = 10, MaxAttempts = 2
        };
        var due = Case("Eligible", now - Rules.Minutes(1));
        var future = Case("Future", now + Rules.Minutes(30));
        var paused = Case("Paused", now - Rules.Minutes(1));
        paused.Paused = true;

        try
        {
            await using (var setup = OpenDatabase())
            {
                await setup.Database.MigrateAsync();
                setup.Clinics.Add(new Clinic { Id = clinicId, OrganizationId = clinicId, Name = "Synthetic Restart Clinic" });
                setup.Patients.Add(patient);
                setup.Policies.AddRange(policy, new WorkflowPolicy
                {
                    ClinicId = clinicId, Version = 2, Name = "Active policy", Active = true, RequireApproval = true, RetryMinutes = 60
                });
                setup.Templates.Add(new MessageTemplate { ClinicId = clinicId, Channel = Channel.Sms, Name = "SMS", Body = "Follow-up for {{patient}}." });
                setup.FollowUps.AddRange(due, future, paused);
                await setup.SaveChangesAsync();
            }

            using (var interruption = new CancellationTokenSource())
            {
                await using var interruptedDb = OpenDatabase();
                var interrupted = new RecoveryService(interruptedDb, clock, new BaselineClassifier(), new InterruptedAdapter(interruption));
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => interrupted.RunDueAsync(clinicId, 10, interruption.Token));
            }
            await using (var afterInterruption = OpenDatabase())
            {
                Assert.Empty(await afterInterruption.Attempts.ToArrayAsync());
                var restored = await Worker(afterInterruption).FindCase(due.Id, CancellationToken.None);
                Assert.Equal(CaseState.Pending, restored.State);
                Assert.Equal(due.NextActionAt, restored.NextActionAt);
            }

            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var first = RunWorker();
            var second = RunWorker();
            start.SetResult();
            Assert.Equal(1, (await Task.WhenAll(first, second)).Sum());

            await using var reopened = OpenDatabase();
            var worker = Worker(reopened);
            var persisted = await worker.FindCase(due.Id, CancellationToken.None);
            Assert.Equal(CaseState.AwaitingResponse, persisted.State);
            Assert.Equal(policy.Id, persisted.PolicyId);
            Assert.Equal(now + Rules.Minutes(10), persisted.NextActionAt);
            Assert.Equal(0, await worker.RunDueAsync(clinicId, 10, CancellationToken.None));
            Assert.Equal(due.Id, (await reopened.Attempts.SingleAsync()).CaseId);
            Assert.Equal(CaseState.Pending, (await worker.FindCase(future.Id, CancellationToken.None)).State);
            Assert.True((await worker.FindCase(paused.Id, CancellationToken.None)).Paused);

            clock.Advance(TimeSpan.FromMinutes(10));
            Assert.Equal(1, await worker.RunDueAsync(clinicId, 10, CancellationToken.None));
            Assert.Equal(new[] { 1, 2 }, await reopened.Attempts.OrderBy(item => item.Number).Select(item => item.Number).ToArrayAsync());

            async Task<int> RunWorker()
            {
                await start.Task;
                await using var workerDb = OpenDatabase();
                return await Worker(workerDb).RunDueAsync(clinicId, 10, CancellationToken.None);
            }
        }
        finally
        {
            File.Delete(database);
            directory.Delete();
        }

        SqliteRecallDb OpenDatabase() => new(new DbContextOptionsBuilder<SqliteRecallDb>().UseSqlite(connection).Options,
            new ClinicScope { Id = clinicId });

        RecoveryService Worker(RecallDb db) => new(db, clock, new BaselineClassifier(), new LocalCommunicationAdapter());

        FollowUp Case(string title, long dueAt) => new()
        {
            ClinicId = clinicId, PatientId = patient.Id, PolicyId = policy.Id, Title = title,
            State = CaseState.Pending, DueAt = dueAt, NextActionAt = dueAt
        };
    }

    private sealed class RecoveryClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public void Advance(TimeSpan elapsed) => now += elapsed;
    }

    private sealed class InterruptedAdapter(CancellationTokenSource interruption) : ICommunicationAdapter
    {
        public DeliveryStatus Record(CommunicationRequest request)
        {
            interruption.Cancel();
            return DeliveryStatus.SimulatedDelivered;
        }
    }
}
