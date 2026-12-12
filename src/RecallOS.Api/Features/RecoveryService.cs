using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using RecallOS.Api.Data;
using RecallOS.Api.Domain;

namespace RecallOS.Api.Features;

public sealed class RecoveryService(RecallDb db, TimeProvider clock, IReplyClassifier classifier, ICommunicationAdapter adapter)
{
    private long Now => Rules.Now(clock);

    public async Task<FollowUp> FindCase(Guid id, CancellationToken token) =>
        await CasesWithPolicy().SingleOrDefaultAsync(item => item.Id == id, token) ?? throw new DomainError("Follow-up was not found.", 404);

    private IQueryable<FollowUp> CasesWithPolicy() => db.FollowUps.Include(item => item.Patient).Include(item => item.Policy);

    public async Task<int> RunDueAsync(Guid? clinicId, int limit, CancellationToken token)
    {
        var now = Now;
        var cases = await db.FollowUps.AsNoTracking()
            .Where(item => (clinicId == null || item.ClinicId == clinicId) && !item.Paused && item.NextActionAt <= now &&
                (item.State == CaseState.Pending || item.State == CaseState.AwaitingResponse))
            .OrderBy(item => item.NextActionAt).ThenBy(item => item.Id).Select(item => item.Id).Take(limit).ToListAsync(token);
        var processed = 0;
        foreach (var id in cases)
        {
            db.ChangeTracker.Clear();
            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
                var followUp = await CasesWithPolicy().SingleOrDefaultAsync(item => item.Id == id, token);
                if (followUp is null || followUp.Paused || followUp.NextActionAt is null || followUp.NextActionAt > now ||
                    followUp.State is not (CaseState.Pending or CaseState.AwaitingResponse))
                    continue;

                await ProcessDueAsync(followUp, now, token);
                await db.SaveChangesAsync(token);
                await transaction.CommitAsync(token);
                processed++;
            }
            catch (Exception error) when (IsConcurrentWrite(error))
            {
                // The next scan rereads due work after the competing transaction has settled.
                db.ChangeTracker.Clear();
            }
        }
        return processed;
    }

    private async Task ProcessDueAsync(FollowUp followUp, long now, CancellationToken token)
    {
        var clinic = await db.Clinics.SingleAsync(item => item.Id == followUp.ClinicId, token);
        var correlation = $"recovery-{followUp.Id:N}-{followUp.Version}";
        var channel = followUp.Patient.PreferredChannel;
        const string actor = "Recovery engine";
        if (followUp.DueAt < now)
            await Alert(followUp.ClinicId, followUp.Id, "Overdue", followUp.Id.ToString(), "Follow-up is overdue", token);
        try
        {
            if (!CanContact(followUp.Patient, clinic, channel))
                await EscalateAsync(followUp, "Consent, contact details, or clinic messaging settings require review.", actor, correlation, token);
            else if (followUp.AttemptCount >= followUp.Policy.MaxAttempts)
                await EscalateAsync(followUp, "The policy's contact attempts were exhausted.", actor, correlation, token);
            else if (followUp.Policy.RequireApproval)
                Move(followUp, CaseState.ReadyForContact, null, "Contact approval requested", actor, correlation, "The policy requires staff approval.");
            else
                await PrepareAttempt(followUp, clinic, channel, $"worker-{followUp.Id:N}-{followUp.AttemptCount + 1}", false, actor, correlation, token);
            followUp.RecoveryFailures = 0;
        }
        catch (DomainError)
        {
            followUp.RecoveryFailures++;
            const string reason = "Recovery configuration prevented the action. Check the case policy and message template.";
            Audit(followUp.ClinicId, followUp.Id, actor, correlation, "Recovery action failed", followUp.Id.ToString(), reason);
            await Alert(followUp.ClinicId, followUp.Id, "Recovery failure", followUp.Id.ToString(), reason, token);
            if (followUp.RecoveryFailures >= 3)
                await EscalateAsync(followUp, reason, actor, correlation, token);
            else
                Move(followUp, CaseState.Pending, now + Rules.Minutes(followUp.RecoveryFailures * 2), "Recovery retry queued", actor, correlation, reason);
        }
    }

    internal static bool IsConcurrentWrite(Exception error) =>
        error is DbUpdateConcurrencyException ||
        error.GetBaseException() is PostgresException
        { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected };

    public async Task<ContactAttempt> DispatchAsync(Guid id, ContactForm form, StaffSession actor, CancellationToken token)
    {
        var key = Rules.Text(form.OperationKey, "Operation key", 100);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var saved = await db.Attempts.AsNoTracking().SingleOrDefaultAsync(item => item.OperationKey == key, token);
        if (saved is not null)
        {
            if (saved.CaseId != id || saved.Channel != form.Channel ||
                (saved.Delivery == DeliveryStatus.SimulatedFailed) != form.SimulateFailure ||
                !MatchesPreview(saved.Body, form.PreviewDigest))
                throw new DomainError("The operation key belongs to another request.", 409);
            return saved;
        }

        var followUp = await FindCase(id, token);
        var clinic = await CheckDispatchAsync(followUp, form.Channel, token);
        var attempt = await PrepareAttempt(followUp, clinic, form.Channel, key, form.SimulateFailure,
            actor.Name, actor.CorrelationId, token, form.PreviewDigest);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return attempt;
    }

    public async Task<ContactPreview> PreviewContactAsync(Guid id, CancellationToken token)
    {
        var followUp = await FindCase(id, token);
        var channel = followUp.Patient.PreferredChannel;
        var clinic = await CheckDispatchAsync(followUp, channel, token);
        var body = await RenderContactAsync(followUp, clinic, channel, token);
        return new(body, channel, ContactDigest(body));
    }

    private async Task<Clinic> CheckDispatchAsync(FollowUp followUp, Channel channel, CancellationToken token)
    {
        if (followUp.State != CaseState.ReadyForContact || followUp.Paused)
            throw new DomainError("An active case awaiting contact approval is required.", 409);
        if (followUp.AttemptCount >= followUp.Policy.MaxAttempts)
            throw new DomainError("The policy's attempt limit has been reached.", 409);

        var clinic = await db.Clinics.SingleAsync(item => item.Id == followUp.ClinicId, token);
        if (!CanContact(followUp.Patient, clinic, channel))
            throw new DomainError("Clinic settings, consent, contact preference, or contact details prevent this attempt.", 409);
        return clinic;
    }

    public async Task<(PatientReply Reply, bool Replayed)> ReceiveAsync(ReplyForm form, StaffSession actor, CancellationToken token)
    {
        var eventId = Rules.Text(form.EventId, "Event ID", 100);
        var body = Rules.Text(form.Body, "Reply", 2000);
        var externalId = Rules.Text(form.PatientExternalId, "Patient external ID", 80, false).ToUpperInvariant();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var existing = await db.Replies.AsNoTracking().SingleOrDefaultAsync(item => item.ExternalEventId == eventId, token);
        if (existing is not null)
        {
            if (existing.Body != body || existing.SourceCaseId != form.CaseId || existing.SourcePatientExternalId != externalId)
                throw new DomainError("The event ID is already in use.", 409);
            return (existing, true);
        }

        var followUp = form.CaseId is { } id
            ? await db.FollowUps.Include(item => item.Patient).SingleOrDefaultAsync(item => item.Id == id, token) : null;
        if (followUp is not null && !string.Equals(followUp.Patient.ExternalId,
                externalId, StringComparison.OrdinalIgnoreCase))
            followUp = null;

        var classification = classifier.Classify(body);
        var reply = new PatientReply
        {
            ClinicId = actor.ClinicId, CaseId = followUp?.Id, SourceCaseId = form.CaseId, SourcePatientExternalId = externalId,
            ExternalEventId = eventId, Body = body,
            Intent = classification.Intent, Confidence = classification.Confidence, SuggestedAction = classification.SuggestedAction,
            Explanation = classification.Explanation, ExplicitDate = classification.ExplicitDate,
            ReceivedAt = Now, AssigneeId = followUp?.AssigneeId
        };
        db.Replies.Add(reply);
        await Alert(actor.ClinicId, followUp?.Id, "Response review", reply.Id.ToString(), "Patient reply is awaiting review", token);
        Audit(actor.ClinicId, followUp?.Id, actor.Name, actor.CorrelationId, "Reply received", reply.Id.ToString(),
            followUp is null ? "Patient match requires staff attention." : "Reply awaits staff review.");
        if (followUp is { State: not (CaseState.Closed or CaseState.Cancelled) })
            Move(followUp, CaseState.NeedsReview, null, "Review requested", actor.Name, actor.CorrelationId, "A reply was matched to the case.");
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return (reply, false);
    }

    public async Task<PatientReply> ReviewAsync(Guid id, ReviewForm form, StaffSession actor, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var reply = await db.Replies.SingleOrDefaultAsync(item => item.Id == id, token) ??
            throw new DomainError("Reply was not found.", 404);
        if (reply.ReviewedAt is not null)
            throw new DomainError("This reply has already been reviewed.", 409);
        var reason = Rules.Text(form.Note, "Review note", 1000);
        if (reply.CaseId is not { } caseId)
            throw new DomainError("Confirm the patient match before approving an action.");
        var followUp = await FindCase(caseId, token);
        if (CaseTransitions.IsTerminal(followUp.State) && form.Action != ReviewAction.OptOut)
            throw new DomainError("Only a contact opt-out can modify a closed case's patient record.", 409);

        reply.ReviewedAt = Now;
        reply.ReviewedBy = actor.Name;
        reply.ApprovedAction = form.Action;
        reply.ReviewedIntent = form.Intent;
        reply.ReviewNote = reason;
        switch (form.Action)
        {
            case ReviewAction.OptOut:
                followUp.Patient.Consent = false;
                followUp.Patient.UpdatedAt = Now;
                if (!CaseTransitions.IsTerminal(followUp.State))
                    await EscalateAsync(followUp, "Contact consent was withdrawn. Verify an appropriate outcome.", actor.Name, actor.CorrelationId, token);
                break;
            case ReviewAction.Callback:
                AddTask(followUp, "Schedule callback", reason, false);
                SetUpdated(followUp);
                break;
            case ReviewAction.Reschedule:
                AddTask(followUp, "Reschedule appointment", reason, false);
                SetUpdated(followUp);
                break;
            case ReviewAction.VerifyOutcome:
                AddTask(followUp, "Verify reported completion", reason, false);
                SetUpdated(followUp);
                break;
            case ReviewAction.Escalate:
                await EscalateAsync(followUp, reason, actor.Name, actor.CorrelationId, token);
                break;
            case ReviewAction.Acknowledge:
                SetUpdated(followUp);
                break;
        }
        Audit(actor.ClinicId, followUp.Id, actor.Name, actor.CorrelationId, "Reply reviewed", reply.Id.ToString(),
            $"{form.Intent} · {form.Action}");
        try
        {
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }
        catch (Exception error) when (IsConcurrentWrite(error))
        {
            throw new DomainError("Another staff action changed this reply. Refresh the inbox before reviewing it.", 409);
        }
        return reply;
    }

    public async Task<Appointment> ScheduleAsync(Guid caseId, ScheduleForm form, StaffSession actor, CancellationToken token)
    {
        var starts = Rules.At(form.StartsAt);
        var ends = Rules.At(form.EndsAt);
        if (starts <= Now || ends <= starts || ends - starts > Rules.Minutes(480))
            throw new DomainError("Choose a future start and end of up to eight hours.");
        var staffId = Rules.Text(form.StaffId, "Staff member", 100);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var followUp = await FindCase(caseId, token);
        EnsureOpen(followUp);
        if (!await db.Users.AnyAsync(item => item.Id == staffId && item.Enabled, token))
            throw new DomainError("Choose active staff from this clinic.");
        var appointment = form.AppointmentId is { } appointmentId
            ? await db.Appointments.SingleOrDefaultAsync(item => item.Id == appointmentId && item.CaseId == caseId &&
                item.Status == AppointmentStatus.Scheduled, token) ?? throw new DomainError("Active appointment was not found.", 404)
            : new Appointment { ClinicId = actor.ClinicId, CaseId = caseId };
        if (await db.Appointments.AnyAsync(item => item.Id != appointment.Id && item.Status == AppointmentStatus.Scheduled &&
                (item.StaffId == staffId || item.CaseId == caseId) && item.StartsAt < ends && starts < item.EndsAt, token))
            throw new DomainError("That slot overlaps with a booking for the staff member or case.", 409);

        appointment.StaffId = staffId;
        appointment.Kind = form.Kind;
        appointment.Status = AppointmentStatus.Scheduled;
        appointment.StartsAt = starts;
        appointment.EndsAt = ends;
        if (form.AppointmentId is null)
            db.Appointments.Add(appointment);
        Move(followUp, CaseState.Scheduled, null, form.AppointmentId is null ? "Appointment scheduled" : "Appointment rescheduled",
            actor.Name, actor.CorrelationId, form.Kind.ToString());
        try
        {
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }
        catch (Exception error) when (IsConcurrentWrite(error))
        {
            throw new DomainError("A competing booking changed this slot. Refresh the calendar and choose a free time.", 409);
        }
        return appointment;
    }

    public async Task<Appointment> UpdateAppointmentStatusAsync(Guid id, AppointmentStatusForm form, StaffSession actor, CancellationToken token)
    {
        var booking = await db.Appointments.SingleOrDefaultAsync(item => item.Id == id, token)
            ?? throw new DomainError("Appointment was not found.", 404);
        if (booking.Status != AppointmentStatus.Scheduled || form.Status == AppointmentStatus.Scheduled)
            throw new DomainError("Choose an action for an active booking.", 409);
        if (form.Status == AppointmentStatus.Completed && booking.StartsAt > Now)
            throw new DomainError("The booking has not started yet.", 409);
        var reason = Rules.Text(form.Reason, "Reason", 300);
        var followUp = await FindCase(booking.CaseId, token);
        booking.Status = form.Status;
        var action = $"Booking {form.Status.ToString().ToLowerInvariant()}";
        if (followUp.State == CaseState.Scheduled)
            Move(followUp, CaseState.NeedsReview, null, action, actor.Name, actor.CorrelationId, reason);
        else
            Audit(actor.ClinicId, booking.CaseId, actor.Name, actor.CorrelationId, action, id.ToString(), reason);
        await db.SaveChangesAsync(token);
        return booking;
    }

    public async Task<VerifiedOutcome> VerifyAsync(Guid caseId, OutcomeForm form, StaffSession actor, CancellationToken token)
    {
        var followUp = await FindCase(caseId, token);
        EnsureOpen(followUp);
        var evidence = Rules.Text(form.Evidence, "Evidence reference", 300);
        var source = Rules.Text(form.Source, "Verification source", 200);
        if (form.Kind == OutcomeKind.AppointmentScheduled &&
            !await db.Appointments.AnyAsync(item => item.CaseId == caseId && item.Status == AppointmentStatus.Scheduled, token))
            throw new DomainError("Record an appointment before verifying that it was scheduled.", 409);
        var outcome = new VerifiedOutcome
        {
            ClinicId = actor.ClinicId, CaseId = caseId, Kind = form.Kind, Evidence = evidence,
            Source = source, VerifiedBy = actor.Name, VerifiedAt = Now
        };
        db.Outcomes.Add(outcome);
        var tasks = await db.Tasks.Where(item => item.CaseId == caseId && item.ResolvedAt == null).ToListAsync(token);
        foreach (var task in tasks)
        {
            task.ResolvedAt = Now;
            task.Resolution = "Case outcome verified.";
        }
        Move(followUp, CaseState.Closed, null, "Outcome verified", actor.Name, actor.CorrelationId, form.Kind.ToString());
        await db.SaveChangesAsync(token);
        return outcome;
    }

    public async Task EscalateAsync(FollowUp followUp, string reason, string actor, string correlationId, CancellationToken token)
    {
        Move(followUp, CaseState.Escalated, null, "Case escalated", actor, correlationId, reason);
        if (!await db.Tasks.AnyAsync(item => item.CaseId == followUp.Id && item.Escalated && item.ResolvedAt == null, token))
        {
            // Force the case version check when two requests reopen an escalation within the same clock tick.
            db.Entry(followUp).Property(item => item.UpdatedAt).IsModified = true;
            AddTask(followUp, "Review escalated follow-up", reason, true);
        }
    }

    public void Move(FollowUp followUp, CaseState to, long? next, string action, string actor, string correlation, string reason)
    {
        var previous = followUp.State;
        if (!CaseTransitions.CanMove(previous, to))
            throw new DomainError("The requested transition is unavailable in this case state.", 409);
        followUp.State = to;
        followUp.NextActionAt = next;
        SetUpdated(followUp);
        Audit(followUp.ClinicId, followUp.Id, actor, correlation, action, followUp.Id.ToString(), reason,
            previous.ToString(), to.ToString());
    }

    public void Audit(Guid clinicId, Guid? caseId, string actor, string correlation, string action,
        string target, string reason, string? from = null, string? to = null) =>
        db.Audit.Add(new AuditEvent
        {
            ClinicId = clinicId, CaseId = caseId, Actor = actor, Action = action, Target = target, Reason = reason,
            CorrelationId = correlation, FromState = from, ToState = to, At = Now
        });

    public async Task Alert(Guid clinicId, Guid? caseId, string kind, string target, string title, CancellationToken token)
    {
        if (!await db.Alerts.AnyAsync(item => item.ClinicId == clinicId && item.Kind == kind && item.TargetKey == target, token))
            db.Alerts.Add(new OperationalAlert { ClinicId = clinicId, CaseId = caseId, Kind = kind, TargetKey = target, Title = title, RaisedAt = Now });
    }

    public void AddTask(FollowUp followUp, string title, string reason, bool escalated) =>
        db.Tasks.Add(new WorkTask
        {
            ClinicId = followUp.ClinicId, CaseId = followUp.Id, Title = title, Reason = reason, Escalated = escalated,
            AssigneeId = followUp.AssigneeId, Priority = escalated ? Priority.High : followUp.Priority, CreatedAt = Now,
            DueAt = Now + Rules.Minutes(escalated ? 240 : 1440)
        });

    public static void EnsureOpen(FollowUp followUp)
    {
        if (CaseTransitions.IsTerminal(followUp.State))
            throw new DomainError("This follow-up is closed.", 409);
    }

    private void SetUpdated(FollowUp followUp) => followUp.UpdatedAt = Now;

    internal static bool CanContact(Patient patient, Clinic clinic, Channel channel) =>
        clinic.OutreachEnabled && patient.Consent && channel == patient.PreferredChannel && Rules.ContactValid(patient, channel);

    private async Task<string> RenderContactAsync(FollowUp followUp, Clinic clinic, Channel channel, CancellationToken token)
    {
        var template = await db.Templates.OrderBy(item => item.Name).ThenBy(item => item.Id)
            .FirstOrDefaultAsync(item => item.ClinicId == followUp.ClinicId && item.Channel == channel, token)
            ?? throw new DomainError("Configure a template for the patient's preferred channel.", 409);
        return Rules.RenderTemplate(template.Body, followUp.Patient, followUp, clinic);
    }

    private static string ContactDigest(string body) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body)));

    private static bool MatchesPreview(string body, string? digest) =>
        digest is null || string.Equals(ContactDigest(body), digest, StringComparison.Ordinal);

    private async Task<ContactAttempt> PrepareAttempt(FollowUp followUp, Clinic clinic, Channel channel, string key,
        bool simulateFailure, string actor, string correlation, CancellationToken token, string? previewDigest = null)
    {
        var body = await RenderContactAsync(followUp, clinic, channel, token);
        if (!MatchesPreview(body, previewDigest))
            throw new DomainError("The message changed after preview. Refresh the draft before approving.", 409);
        var delivery = adapter.Record(new(channel, key, body, simulateFailure));
        var attempt = new ContactAttempt
        {
            ClinicId = followUp.ClinicId, CaseId = followUp.Id, Number = ++followUp.AttemptCount, OperationKey = key,
            Channel = channel, Delivery = delivery,
            Body = body, ApprovedBy = actor, CreatedAt = Now
        };
        db.Attempts.Add(attempt);
        Audit(followUp.ClinicId, followUp.Id, actor, correlation, "Contact attempt recorded", attempt.Id.ToString(), attempt.Delivery.ToString());
        var failed = attempt.Delivery == DeliveryStatus.SimulatedFailed;
        if (failed && attempt.Number >= followUp.Policy.MaxAttempts)
        {
            const string reason = "Simulated delivery failed and attempts were exhausted.";
            if (followUp.Policy.EscalateOnFailure)
                await EscalateAsync(followUp, reason, actor, correlation, token);
            else
            {
                AddTask(followUp, "Review failed contact", reason, false);
                Move(followUp, CaseState.NeedsReview, null, "Contact needs review", actor, correlation, reason);
            }
        }
        else
            Move(followUp, failed ? CaseState.Pending : CaseState.AwaitingResponse,
                Now + Rules.Minutes(followUp.Policy.RetryMinutes * attempt.Number), "Recovery action scheduled", actor, correlation,
                failed ? "Awaiting retry after simulated failure." : "Awaiting a response.");
        return attempt;
    }
}

public sealed record ContactForm(string OperationKey, Channel Channel, bool SimulateFailure, string? PreviewDigest = null);
public sealed record ContactPreview(string Body, Channel Channel, string Digest);
public sealed record ReplyForm(Guid? CaseId, string? PatientExternalId, string EventId, string Body);
public sealed record ReviewForm(ReplyIntent Intent, ReviewAction Action, string Note);
public sealed record ScheduleForm(string StaffId, AppointmentKind Kind, DateTimeOffset StartsAt, DateTimeOffset EndsAt, Guid? AppointmentId);
public sealed record OutcomeForm(OutcomeKind Kind, string Evidence, string Source);
