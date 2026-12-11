using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RecallOS.Api.Data;
using RecallOS.Api.Domain;
using RecallOS.Api.Features;

namespace RecallOS.Tests;

public sealed class RecoveryTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly Guid clinicId = Guid.NewGuid();
    private readonly Guid patientId = Guid.NewGuid();
    private readonly Guid policyId = Guid.NewGuid();
    private readonly Guid caseId = Guid.NewGuid();
    private readonly TestClock clock = new(new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero));
    private SqliteRecallDb db = null!;
    private StaffSession actor = null!;
    private RecoveryService recovery = null!;

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        db = OpenContext(clinicId);
        await db.Database.EnsureCreatedAsync();
        actor = new StaffSession(new Staff { ClinicId = clinicId, DisplayName = "Test Coordinator", ClinicRole = StaffRoles.ClinicAdmin }, "test");
        recovery = new RecoveryService(db, clock, new BaselineClassifier(), new LocalCommunicationAdapter());
        var now = Rules.Now(clock);
        db.Clinics.Add(new Clinic { Id = clinicId, OrganizationId = clinicId, Name = "Synthetic Clinic", TimeZone = "Etc/UTC" });
        db.Patients.Add(new Patient
        {
            Id = patientId, ClinicId = clinicId, ExternalId = "SYN-001", Name = "Synthetic Patient", Phone = "+12025550100",
            PreferredChannel = Channel.Sms, Consent = true
        });
        db.Policies.Add(new WorkflowPolicy
        { Id = policyId, ClinicId = clinicId, Version = 1, Name = "Policy", Active = true, RetryMinutes = 1, MaxAttempts = 2 });
        db.Templates.Add(new MessageTemplate { ClinicId = clinicId, Channel = Channel.Sms, Name = "SMS", Body = "Synthetic follow-up, {{patient}}." });
        db.FollowUps.Add(new FollowUp
        {
            Id = caseId, ClinicId = clinicId, PatientId = patientId, PolicyId = policyId, Title = "Synthetic case",
            State = CaseState.Pending, DueAt = now - 5000, NextActionAt = now - 5000
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task DispatchCanBeReplayedAndDeliveryDoesNotVerifyTheCase()
    {
        Assert.Equal(1, await recovery.RunDueAsync(clinicId, 10, TestContextToken));
        var action = new ContactForm("same-operation", Channel.Sms, false);
        var first = await recovery.DispatchAsync(caseId, action, actor, TestContextToken);
        var retry = await recovery.DispatchAsync(caseId, action, actor, TestContextToken);
        Assert.Equal(first.Id, retry.Id);
        Assert.Equal(1, await db.Attempts.CountAsync());
        Assert.Equal(CaseState.AwaitingResponse, (await recovery.FindCase(caseId, TestContextToken)).State);
        Assert.Empty(await db.Outcomes.ToListAsync());
    }

    [Fact]
    public async Task DispatchRechecksConsentAfterApprovalIsRequested()
    {
        await recovery.RunDueAsync(clinicId, 10, TestContextToken);
        (await db.Patients.SingleAsync()).Consent = false;
        await db.SaveChangesAsync();
        var blocked = await Assert.ThrowsAsync<DomainError>(() =>
            recovery.DispatchAsync(caseId, new("blocked", Channel.Sms, false), actor, TestContextToken));
        Assert.Equal(409, blocked.Status);
        Assert.Equal(0, await db.Attempts.CountAsync());
    }

    [Fact]
    public async Task RetrySurvivesAReopenedContextAndEscalatesAtTheLimit()
    {
        await recovery.RunDueAsync(clinicId, 10, TestContextToken);
        await recovery.DispatchAsync(caseId, new("attempt-one", Channel.Sms, true), actor, TestContextToken);
        clock.Advance(TimeSpan.FromMinutes(2));
        await using var reopened = OpenContext(clinicId);
        var retry = new RecoveryService(reopened, clock, new BaselineClassifier(), new LocalCommunicationAdapter());
        Assert.Equal(1, await retry.RunDueAsync(clinicId, 10, TestContextToken));
        await retry.DispatchAsync(caseId, new("attempt-two", Channel.Sms, true), actor, TestContextToken);
        Assert.Equal(CaseState.Escalated, (await retry.FindCase(caseId, TestContextToken)).State);
        Assert.Equal(2, await reopened.Attempts.CountAsync());
        Assert.True((await reopened.Tasks.SingleAsync()).Escalated);
    }

    [Fact]
    public async Task ScopedQueriesHideOtherClinics()
    {
        await using var anotherClinic = OpenContext(Guid.NewGuid());
        Assert.Empty(await anotherClinic.Patients.ToListAsync());
        Assert.Empty(await anotherClinic.FollowUps.ToListAsync());
    }

    [Fact]
    public async Task VerificationRequiresEvidenceAndDoesNotTreatSchedulingAsAttendance()
    {
        await Assert.ThrowsAsync<DomainError>(() =>
            recovery.VerifyAsync(caseId, new(OutcomeKind.FollowUpCompleted, "", "Synthetic record"), actor, TestContextToken));
        await Assert.ThrowsAsync<DomainError>(() =>
            recovery.VerifyAsync(caseId, new(OutcomeKind.AppointmentScheduled, "EV-001", "Synthetic record"), actor, TestContextToken));
        var verified = await recovery.VerifyAsync(caseId, new(OutcomeKind.FollowUpCompleted, "EV-002", "Synthetic record"), actor, TestContextToken);
        Assert.Equal("EV-002", verified.Evidence);
        Assert.Equal(CaseState.Closed, (await recovery.FindCase(caseId, TestContextToken)).State);
    }

    [Fact]
    public async Task AStaleCaseUpdateCannotOverwriteTheWinningTransition()
    {
        await using var competingContext = OpenContext(clinicId);
        var stale = await competingContext.FollowUps.SingleAsync();
        var current = await recovery.FindCase(caseId, TestContextToken);
        current.State = CaseState.Cancelled;
        await db.SaveChangesAsync();

        stale.State = CaseState.ReadyForContact;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => competingContext.SaveChangesAsync());
        Assert.Equal(CaseState.Cancelled, (await db.FollowUps.AsNoTracking().SingleAsync()).State);
    }

    [Fact]
    public async Task RecoveryFailuresRetryAndKeepOneActionableAlert()
    {
        var active = await db.Policies.SingleAsync();
        active.RequireApproval = false;
        db.Templates.Remove(await db.Templates.SingleAsync());
        await db.SaveChangesAsync();

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            Assert.Equal(1, await recovery.RunDueAsync(clinicId, 10, TestContextToken));
            var item = await db.FollowUps.AsNoTracking().SingleAsync();
            Assert.Equal(attempt, item.RecoveryFailures);
            Assert.Equal(attempt == 3 ? CaseState.Escalated : CaseState.Pending, item.State);
            clock.Advance(TimeSpan.FromMinutes(5));
        }

        Assert.Equal(1, await db.Alerts.CountAsync(item => item.Kind == "Recovery failure"));
        Assert.Equal(3, await db.Audit.CountAsync(item => item.Action == "Recovery action failed"));
        Assert.Single(await db.Tasks.ToListAsync());
    }

    [Fact]
    public async Task ReportsCountOnlyVerifiedCompletionInOverdueRecovery()
    {
        var now = Rules.Now(clock);
        for (var index = 0; index < 3; index++)
        {
            var followUp = new FollowUp { ClinicId = clinicId, PatientId = patientId, PolicyId = policyId,
                Title = $"Case {index + 1}", DueAt = now - 5000,
                State = index switch { 0 => CaseState.AwaitingResponse, 1 => CaseState.NeedsReview, _ => CaseState.Scheduled } };
            db.FollowUps.Add(followUp);
            if (index == 0)
            {
                db.Attempts.Add(new ContactAttempt { ClinicId = clinicId, CaseId = followUp.Id, Number = 1, OperationKey = "cohort-1",
                    Delivery = DeliveryStatus.SimulatedDelivered, CreatedAt = now });
                db.Attempts.Add(new ContactAttempt { ClinicId = clinicId, CaseId = followUp.Id, Number = 2, OperationKey = "cohort-2",
                    Delivery = DeliveryStatus.SimulatedDelivered, CreatedAt = now });
            }
            if (index == 1)
                db.Replies.Add(new PatientReply { ClinicId = clinicId, CaseId = followUp.Id, ExternalEventId = "cohort-reply",
                    Intent = ReplyIntent.Acknowledged, ReviewedAt = now });
            if (index == 2)
                db.Appointments.Add(new Appointment { ClinicId = clinicId, CaseId = followUp.Id, Status = AppointmentStatus.Scheduled });
        }
        await db.SaveChangesAsync();
        await recovery.VerifyAsync(caseId, new(OutcomeKind.FollowUpCompleted, "verified-fixture", "Synthetic review"), actor, TestContextToken);

        var report = await Reports.Build(db, clock, null, null, null, null, TestContextToken);
        Assert.Equal(4, report.Total);
        Assert.Equal(1, report.Verified);
        Assert.Equal(25m, report.RecoveryRate);
        Assert.Equal(2, report.Funnel.Single(metric => metric.Label == "Contact attempts").Count);
    }

    private SqliteRecallDb OpenContext(Guid clinic) => new(new DbContextOptionsBuilder<SqliteRecallDb>().UseSqlite(connection).Options, new ClinicScope { Id = clinic });
    private static CancellationToken TestContextToken => CancellationToken.None;

    public async Task DisposeAsync()
    {
        await db.DisposeAsync();
        await connection.DisposeAsync();
    }

    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public void Advance(TimeSpan elapsed) => now += elapsed;
    }
}
