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

    [Fact]
    public async Task SchedulingRejectsAnOverlapAndAcceptsAnAdjacentBooking()
    {
        db.Users.Add(actor.Account);
        await db.SaveChangesAsync();
        var start = clock.GetUtcNow().AddHours(1);
        var end = start.AddMinutes(30);
        var first = await recovery.ScheduleAsync(caseId,
            new(actor.Id, AppointmentKind.Appointment, start, end, null), actor, TestContextToken);
        var conflict = await Assert.ThrowsAsync<DomainError>(() => recovery.ScheduleAsync(caseId,
            new(actor.Id, AppointmentKind.Callback, start.AddMinutes(10), end.AddMinutes(10), null), actor, TestContextToken));
        Assert.Equal(409, conflict.Status);
        var next = await recovery.ScheduleAsync(caseId,
            new(actor.Id, AppointmentKind.Callback, end, end.AddMinutes(30), null), actor, TestContextToken);
        Assert.Equal(first.EndsAt, next.StartsAt);
        Assert.Equal(2, await db.Appointments.CountAsync());
    }

    [Fact]
    public async Task StartingACallbackAllowsStaffToRecordItsCompletionForReview()
    {
        db.Users.Add(actor.Account);
        await db.SaveChangesAsync();
        var start = clock.GetUtcNow().AddHours(1);
        var appointment = await recovery.ScheduleAsync(caseId,
            new(actor.Id, AppointmentKind.Callback, start, start.AddMinutes(30), null), actor, TestContextToken);
        var complete = new AppointmentStatusForm(AppointmentStatus.Completed, "Synthetic callback attended.");
        var early = await Assert.ThrowsAsync<DomainError>(() =>
            recovery.UpdateAppointmentStatusAsync(appointment.Id, complete, actor, TestContextToken));
        Assert.Equal(409, early.Status);

        clock.Advance(TimeSpan.FromHours(1));
        await recovery.UpdateAppointmentStatusAsync(appointment.Id, complete, actor, TestContextToken);
        db.ChangeTracker.Clear();
        Assert.Equal(AppointmentStatus.Completed, (await db.Appointments.SingleAsync()).Status);
        Assert.Equal(CaseState.NeedsReview, (await recovery.FindCase(caseId, TestContextToken)).State);
        Assert.Empty(await db.Outcomes.ToArrayAsync());
        var entry = await db.Audit.SingleAsync(item => item.Action == "Booking completed");
        Assert.Equal(complete.Reason, entry.Reason);
        Assert.Equal(actor.Name, entry.Actor);
    }

    [Fact]
    public async Task RecoveryExercisesAllOneHundredSyntheticCases()
    {
        var clinic = Guid.NewGuid();
        await using var isolated = OpenContext(clinic);
        var member = new Staff { ClinicId = clinic, UserName = "fixture-coordinator", DisplayName = "Fixture reviewer", ClinicRole = StaffRoles.ClinicAdmin };
        var reviewer = new StaffSession(member, "synthetic-100");
        var policy = new WorkflowPolicy
        {
            ClinicId = clinic, Version = 1, Name = "Synthetic fixture policy", Active = true, RequireApproval = true,
            RetryMinutes = 1, MaxAttempts = 2, EscalateOnFailure = true
        };
        isolated.Clinics.Add(new Clinic { Id = clinic, OrganizationId = clinic, Name = "Synthetic Evaluation Clinic" });
        isolated.Users.Add(member);
        isolated.Policies.Add(policy);
        foreach (var channel in Enum.GetValues<Channel>())
            isolated.Templates.Add(new MessageTemplate { ClinicId = clinic, Channel = channel, Name = channel.ToString(), Body = "Synthetic follow-up for {{patient}}." });
        DemoData.AddScenarios(isolated, clinic, policy.Id, reviewer.Id, Rules.Now(clock));
        await isolated.SaveChangesAsync();
        clock.Advance(TimeSpan.FromDays(15));
        var classifier = new BaselineClassifier();
        var run = new RecoveryService(isolated, clock, classifier, new LocalCommunicationAdapter());
        Assert.Equal(100, await run.RunDueAsync(clinic, 100, TestContextToken));
        Assert.Equal(95, await isolated.FollowUps.CountAsync(item => item.State == CaseState.ReadyForContact));
        Assert.Equal(5, await isolated.FollowUps.CountAsync(item => item.State == CaseState.Escalated));
        Assert.Equal(0, await run.RunDueAsync(clinic, 100, TestContextToken));
        Assert.Equal(100, await isolated.Alerts.CountAsync(item => item.Kind == "Overdue"));

        var records = await isolated.FollowUps.AsNoTracking().Include(item => item.Patient)
            .OrderBy(item => item.Patient.ExternalId).ToListAsync();
        var blocked = new HashSet<string> { "SYN-017", "SYN-034", "SYN-051", "SYN-068", "SYN-085" };
        for (var index = 0; index < records.Count; index++)
        {
            var seeded = records[index];
            var patient = seeded.Patient;
            Assert.Equal($"SYN-{index + 1:000}", patient.ExternalId);
            if (blocked.Contains(patient.ExternalId))
            {
                Assert.Equal(CaseState.Escalated, seeded.State);
                Assert.Equal(0, seeded.AttemptCount);
                continue;
            }

            var variant = index % 6;
            if (variant != 5)
            {
                var command = new ContactForm(patient.ExternalId, patient.PreferredChannel, variant == 1);
                var attempt = await run.DispatchAsync(seeded.Id, command, reviewer, TestContextToken);
                var replay = await run.DispatchAsync(seeded.Id, command, reviewer, TestContextToken);
                Assert.Equal(attempt.Id, replay.Id);
                var delivery = variant == 1 ? DeliveryStatus.SimulatedFailed :
                    patient.PreferredChannel == Channel.Manual ? DeliveryStatus.ManualRecorded : DeliveryStatus.SimulatedDelivered;
                Assert.Equal(delivery, attempt.Delivery);
            }

            if (variant >= 2)
            {
                var (message, intent, action) = variant switch
                {
                    2 => ("I will attend.", ReplyIntent.Acknowledged, ReviewAction.Acknowledge),
                    3 => ("Please call me back.", ReplyIntent.Callback, ReviewAction.Callback),
                    4 => ("I already completed the test.", ReplyIntent.ReportsCompleted, ReviewAction.VerifyOutcome),
                    _ => ("Please stop contacting me.", ReplyIntent.OptOut, ReviewAction.OptOut)
                };
                var (reply, _) = await run.ReceiveAsync(new(seeded.Id, patient.ExternalId, patient.ExternalId, message), reviewer, TestContextToken);
                Assert.Equal(intent, reply.Intent);
                await run.ReviewAsync(reply.Id, new(intent, action, "Synthetic fixture staff decision."), reviewer, TestContextToken);
            }

            if (variant == 3)
            {
                var start = clock.GetUtcNow().AddHours(index + 1);
                await run.ScheduleAsync(seeded.Id, new(reviewer.Id, AppointmentKind.Callback, start, start.AddMinutes(30), null), reviewer, TestContextToken);
            }
            if (variant == 4)
                await run.VerifyAsync(seeded.Id, new(OutcomeKind.FollowUpCompleted, patient.ExternalId, "Synthetic fixture record"), reviewer, TestContextToken);

            var stored = await run.FindCase(seeded.Id, TestContextToken);
            var expectedState = variant switch
            {
                0 => CaseState.AwaitingResponse,
                1 => CaseState.Pending,
                2 => CaseState.NeedsReview,
                3 => CaseState.Scheduled,
                4 => CaseState.Closed,
                _ => CaseState.Escalated
            };
            Assert.True(expectedState == stored.State, $"{patient.ExternalId} expected {expectedState} but reached {stored.State}.");
            Assert.Equal(variant == 5 ? 0 : 1, stored.AttemptCount);
            Assert.Equal(variant != 5, stored.Patient.Consent);
            if (variant == 1)
                Assert.Equal(Rules.Now(clock) + Rules.Minutes(1), stored.NextActionAt);
            Assert.Equal(variant == 4, await isolated.Outcomes.AnyAsync(item => item.CaseId == seeded.Id));
        }

        Assert.Equal(79, await isolated.Attempts.CountAsync());
        Assert.Equal(16, await isolated.Appointments.CountAsync());
        Assert.Equal(15, await isolated.Outcomes.CountAsync());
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
