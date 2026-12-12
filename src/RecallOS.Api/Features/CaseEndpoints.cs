using Microsoft.EntityFrameworkCore;
using RecallOS.Api.Data;
using RecallOS.Api.Domain;

namespace RecallOS.Api.Features;

public static class CaseEndpoints
{
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/patients", async (string? q, int? page, HttpContext context, RecallDb db, CancellationToken token) =>
        {
            StaffSession.From(context).PatientAccess();
            var query = db.Patients.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = Rules.Text(q, "Search", 120).ToLowerInvariant();
                query = query.Where(item => item.Name.ToLower().Contains(term) || item.ExternalId.ToLower().Contains(term)
                    || item.Email.ToLower().Contains(term) || item.Phone.Contains(term));
            }
            return await Page(query.OrderBy(item => item.Name).ThenBy(item => item.Id), page, token);
        });
        api.MapGet("/patients/{id:guid}", async (Guid id, HttpContext context, RecallDb db, CancellationToken token) =>
        {
            StaffSession.From(context).PatientAccess();
            var patient = await db.Patients.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, token)
                ?? throw new DomainError("Patient was not found.", 404);
            var cases = await db.FollowUps.AsNoTracking().Where(item => item.PatientId == id).OrderByDescending(item => item.CreatedAt)
                .Select(item => new { item.Id, item.Title, item.DueAt, item.State, item.Priority }).ToListAsync(token);
            var caseIds = db.FollowUps.AsNoTracking().Where(item => item.PatientId == id).Select(item => item.Id);
            var patientTarget = id.ToString();
            var timeline = await db.Audit.AsNoTracking().Where(item => item.CaseId.HasValue && caseIds.Contains(item.CaseId.Value) ||
                item.CaseId == null && item.Target == patientTarget).OrderByDescending(item => item.At).ThenBy(item => item.Id)
                .Take(100).Select(item => new { item.Id, item.CaseId, item.Action, item.Actor, item.At, item.Reason }).ToListAsync(token);
            return new { patient, cases, timeline };
        });
        api.MapPost("/patients", (PatientForm form, HttpContext context, RecallDb db, RecoveryService recovery, TimeProvider clock, CancellationToken token) =>
            SavePatient(null, form, StaffSession.From(context), db, recovery, clock, token));
        api.MapPut("/patients/{id:guid}", (Guid id, PatientForm form, HttpContext context, RecallDb db, RecoveryService recovery, TimeProvider clock, CancellationToken token) =>
            SavePatient(id, form, StaffSession.From(context), db, recovery, clock, token));

        api.MapGet("/cases", async (string? q, CaseState? state, bool? overdue, bool? dueSoon, int? page, HttpContext context, RecallDb db, TimeProvider clock, CancellationToken token) =>
        {
            StaffSession.From(context).CaseAccess();
            var query = db.FollowUps.AsNoTracking().AsQueryable();
            if (state is not null)
                query = query.Where(item => item.State == state);
            if (overdue == true)
            {
                var now = Rules.Now(clock);
                query = query.Where(item => item.DueAt < now && item.State != CaseState.Closed && item.State != CaseState.Cancelled);
            }
            if (dueSoon == true)
            {
                var now = Rules.Now(clock);
                var end = now + Rules.Minutes(1440);
                query = query.Where(item => item.DueAt >= now && item.DueAt < end && item.State != CaseState.Closed && item.State != CaseState.Cancelled);
            }
            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = Rules.Text(q, "Search", 120).ToLowerInvariant();
                query = query.Where(item => item.Title.ToLower().Contains(term) || item.Patient.Name.ToLower().Contains(term)
                    || item.Patient.ExternalId.ToLower().Contains(term));
            }
            return await Page(query.OrderBy(item => item.DueAt).ThenBy(item => item.Id).Select(item => new
            {
                item.Id, item.Title, item.PatientId, patient = item.Patient.Name, item.Patient.ExternalId, item.Category,
                item.Priority, item.State, item.DueAt, item.Paused, item.AssigneeId, item.AttemptCount
            }), page, token);
        });
        api.MapGet("/cases/{id:guid}", async (Guid id, HttpContext context, RecallDb db, RecoveryService recovery, CancellationToken token) =>
        {
            var actor = StaffSession.From(context);
            actor.CaseAccess();
            var followUp = await recovery.FindCase(id, token);
            var appointments = await db.Appointments.AsNoTracking().Where(item => item.CaseId == id).OrderBy(item => item.StartsAt).ToListAsync(token);
            if (actor.Role == StaffRoles.FrontDesk)
                return (object)new
                {
                    followUp = new
                    {
                        followUp.Id, followUp.PatientId, followUp.Title, followUp.Category, followUp.Priority, followUp.State,
                        followUp.Paused, followUp.DueAt, patient = new { followUp.Patient.Name, followUp.Patient.ExternalId }
                    },
                    appointments, attempts = Array.Empty<object>(), replies = Array.Empty<object>(), notes = Array.Empty<object>(),
                    tasks = Array.Empty<object>(), audit = Array.Empty<object>(), outcome = (object?)null
                };
            var attempts = await db.Attempts.AsNoTracking().Where(item => item.CaseId == id).OrderByDescending(item => item.CreatedAt).ToListAsync(token);
            var replies = await db.Replies.AsNoTracking().Where(item => item.CaseId == id).OrderByDescending(item => item.ReceivedAt).ToListAsync(token);
            var notes = await db.Notes.AsNoTracking().Where(item => item.CaseId == id).OrderByDescending(item => item.CreatedAt).ToListAsync(token);
            var tasks = await db.Tasks.AsNoTracking().Where(item => item.CaseId == id).OrderByDescending(item => item.CreatedAt).ToListAsync(token);
            var outcome = await db.Outcomes.AsNoTracking().SingleOrDefaultAsync(item => item.CaseId == id, token);
            var audit = await db.Audit.AsNoTracking().Where(item => item.CaseId == id).OrderByDescending(item => item.At).Take(60).ToListAsync(token);
            return new { followUp, attempts, replies, notes, tasks, appointments, outcome, audit };
        });
        api.MapPost("/cases", (CaseForm form, HttpContext context, RecallDb db, RecoveryService recovery, TimeProvider clock, CancellationToken token) =>
            SaveCase(null, form, StaffSession.From(context), db, recovery, clock, token));
        api.MapPut("/cases/{id:guid}", (Guid id, CaseForm form, HttpContext context, RecallDb db, RecoveryService recovery, TimeProvider clock, CancellationToken token) =>
            SaveCase(id, form, StaffSession.From(context), db, recovery, clock, token));
        api.MapPost("/cases/{id:guid}/actions/{action}", async (Guid id, string action, ReasonForm form, HttpContext context,
            RecallDb db, RecoveryService recovery, TimeProvider clock, CancellationToken token) =>
        {
            var actor = StaffSession.From(context);
            actor.Coordinate();
            var followUp = await recovery.FindCase(id, token);
            RecoveryService.EnsureOpen(followUp);
            var reason = Rules.Text(form.Reason, "Reason", 300);
            var now = Rules.Now(clock);
            switch (action)
            {
                case "pause" when !followUp.Paused:
                    followUp.Paused = true;
                    recovery.Move(followUp, followUp.State, followUp.NextActionAt, "Case paused", actor.Name, actor.CorrelationId, reason);
                    break;
                case "resume" when followUp.Paused:
                    followUp.Paused = false;
                    recovery.Move(followUp, followUp.State, followUp.NextActionAt, "Case resumed", actor.Name, actor.CorrelationId, reason);
                    break;
                case "cancel":
                    recovery.Move(followUp, CaseState.Cancelled, null, "Case cancelled", actor.Name, actor.CorrelationId, reason);
                    break;
                case "escalate":
                    await recovery.EscalateAsync(followUp, reason, actor.Name, actor.CorrelationId, token);
                    break;
                case "review-contact" when !followUp.Paused && followUp.State == CaseState.Pending:
                    recovery.Move(followUp, CaseState.ReadyForContact, null, "Manual contact requested", actor.Name, actor.CorrelationId, reason);
                    break;
                case "retry" when !followUp.Paused && followUp.AttemptCount < followUp.Policy.MaxAttempts &&
                                      followUp.State is CaseState.Pending or CaseState.AwaitingResponse:
                    recovery.Move(followUp, CaseState.Pending, now, "Retry queued", actor.Name, actor.CorrelationId, reason);
                    break;
                default:
                    throw new DomainError("The action is unavailable in this case state.", 409);
            }
            await db.SaveChangesAsync(token);
            return new { followUp.Id, followUp.State, followUp.Paused };
        });
        api.MapPost("/cases/{id:guid}/notes", async (Guid id, NoteForm form, HttpContext context,
            RecallDb db, RecoveryService recovery, TimeProvider clock, CancellationToken token) =>
        {
            var actor = StaffSession.From(context);
            actor.Coordinate();
            var followUp = await recovery.FindCase(id, token);
            var note = new CaseNote
            {
                ClinicId = actor.ClinicId, CaseId = followUp.Id, Body = Rules.Text(form.Body, "Note", 1000),
                Author = actor.Name, CreatedAt = Rules.Now(clock)
            };
            db.Notes.Add(note);
            recovery.Audit(actor.ClinicId, id, actor.Name, actor.CorrelationId, "Note added", note.Id.ToString(), "Staff note recorded.");
            await db.SaveChangesAsync(token);
            return note;
        });
        api.MapGet("/cases/{id:guid}/contact-preview", (Guid id, HttpContext context, RecoveryService recovery, CancellationToken token) =>
        {
            StaffSession.From(context).Coordinate();
            return recovery.PreviewContactAsync(id, token);
        });
        api.MapPost("/cases/{id:guid}/contact", async (Guid id, ContactForm form, HttpContext context, RecoveryService recovery, CancellationToken token) =>
        {
            var actor = StaffSession.From(context);
            actor.Coordinate();
            return await recovery.DispatchAsync(id, form, actor, token);
        });
        api.MapPost("/cases/{id:guid}/schedule", async (Guid id, ScheduleForm form, HttpContext context, RecoveryService recovery, CancellationToken token) =>
        {
            var actor = StaffSession.From(context);
            actor.Schedule();
            return await recovery.ScheduleAsync(id, form, actor, token);
        });
        api.MapPost("/cases/{id:guid}/outcomes", async (Guid id, OutcomeForm form, HttpContext context, RecoveryService recovery, CancellationToken token) =>
        {
            var actor = StaffSession.From(context);
            actor.Verify();
            return await recovery.VerifyAsync(id, form, actor, token);
        });
    }

    public static async Task<PageResult<T>> Page<T>(IQueryable<T> query, int? page, CancellationToken token)
    {
        const int limit = 20;
        var current = Math.Clamp(page ?? 1, 1, 100_000);
        return new(await query.Skip((current - 1) * limit).Take(limit).ToListAsync(token), await query.CountAsync(token), current, limit);
    }

    private static async Task<Patient> SavePatient(Guid? id, PatientForm form, StaffSession actor, RecallDb db,
        RecoveryService recovery, TimeProvider clock, CancellationToken token)
    {
        actor.Coordinate();
        var externalId = Rules.Text(form.ExternalId, "External ID", 80).ToUpperInvariant();
        if (await db.Patients.AnyAsync(item => item.ExternalId == externalId && item.Id != id, token))
            throw new DomainError("A patient already uses that external ID.", 409);
        var now = Rules.Now(clock);
        var patient = id is { } patientId
            ? await db.Patients.SingleOrDefaultAsync(item => item.Id == patientId, token) ?? throw new DomainError("Patient was not found.", 404)
            : new Patient { ClinicId = actor.ClinicId, CreatedAt = now };
        var consentChanged = patient.Consent != form.Consent;
        var channelChanged = patient.PreferredChannel != form.PreferredChannel;
        patient.Name = Rules.Text(form.Name, "Name", 120);
        patient.ExternalId = externalId;
        patient.Email = Rules.Text(form.Email, "Email", 254, false);
        patient.Phone = Rules.Text(form.Phone, "Phone", 20, false);
        patient.Consent = form.Consent;
        patient.PreferredChannel = form.PreferredChannel;
        patient.UpdatedAt = now;
        if ((!string.IsNullOrEmpty(patient.Email) && !Rules.ContactValid(patient, Channel.Email)) ||
            (!string.IsNullOrEmpty(patient.Phone) && !Rules.ContactValid(patient, Channel.Sms)))
            throw new DomainError("Enter a valid email address and international phone number when provided.");
        if (form.Consent && !Rules.ContactValid(patient, form.PreferredChannel))
            throw new DomainError("Enter contact details for the preferred channel.");
        if (id is null)
            db.Patients.Add(patient);
        recovery.Audit(actor.ClinicId, null, actor.Name, actor.CorrelationId, id is null ? "Patient created" : "Patient updated",
            patient.Id.ToString(), "Patient details saved.");
        if (id is null || consentChanged)
            recovery.Audit(actor.ClinicId, null, actor.Name, actor.CorrelationId, "Contact consent recorded", patient.Id.ToString(),
                patient.Consent ? "Contact consent granted." : "Contact consent withheld.");
        if (id is null || channelChanged)
            recovery.Audit(actor.ClinicId, null, actor.Name, actor.CorrelationId, "Contact preference recorded", patient.Id.ToString(),
                $"Preferred channel set to {patient.PreferredChannel}.");
        await db.SaveChangesAsync(token);
        return patient;
    }

    private static async Task<object> SaveCase(Guid? id, CaseForm form, StaffSession actor, RecallDb db,
        RecoveryService recovery, TimeProvider clock, CancellationToken token)
    {
        actor.Coordinate();
        if (form.DueAt == default)
            throw new DomainError("Enter a valid follow-up due time.");
        if (!await db.Patients.AnyAsync(item => item.Id == form.PatientId, token))
            throw new DomainError("Choose a patient from this clinic.");
        if (!string.IsNullOrWhiteSpace(form.AssigneeId))
        {
            var role = await db.Users.Where(item => item.Id == form.AssigneeId && item.Enabled)
                .Select(item => item.ClinicRole).SingleOrDefaultAsync(token);
            if (role is null || !StaffRoles.CanSchedule(role))
                throw new DomainError("Choose active staff from this clinic who can work on follow-ups.");
        }
        var now = Rules.Now(clock);
        var followUp = id is { } caseId ? await recovery.FindCase(caseId, token) :
            new FollowUp { ClinicId = actor.ClinicId, State = CaseState.Pending, CreatedAt = now };
        RecoveryService.EnsureOpen(followUp);
        if (id is not null && form.Version != followUp.Version)
            throw new DomainError("The follow-up has changed. Refresh it before saving your edits.", 409);
        if (id is not null && followUp.PatientId != form.PatientId)
            throw new DomainError("The patient on an existing case is fixed.", 409);
        var policy = id is null
            ? await db.Policies.Where(item => item.Active).OrderByDescending(item => item.Version).FirstOrDefaultAsync(token)
                ?? throw new DomainError("Activate a workflow policy first.", 409)
            : followUp.Policy;
        followUp.PolicyId = policy.Id;
        followUp.PatientId = form.PatientId;
        var dueAt = Rules.At(form.DueAt);
        if (followUp.State == CaseState.Pending && followUp.AttemptCount == 0 && (id is null || dueAt != followUp.DueAt))
            followUp.NextActionAt = dueAt - Rules.Minutes(policy.LeadMinutes);
        followUp.DueAt = dueAt;
        followUp.Title = Rules.Text(form.Title, "Title", 160);
        followUp.Category = form.Category;
        followUp.Priority = form.Priority;
        var assignee = string.IsNullOrWhiteSpace(form.AssigneeId) ? null : form.AssigneeId;
        var reassigned = id is not null && assignee != followUp.AssigneeId;
        followUp.AssigneeId = assignee;
        followUp.UpdatedAt = now;
        if (id is null)
            db.FollowUps.Add(followUp);
        recovery.Audit(actor.ClinicId, followUp.Id, actor.Name, actor.CorrelationId, id is null ? "Case created" : "Case updated",
            followUp.Id.ToString(), "Follow-up details saved.");
        if (reassigned)
            recovery.Audit(actor.ClinicId, followUp.Id, actor.Name, actor.CorrelationId, "Case reassigned", followUp.Id.ToString(),
                assignee is null ? "Follow-up owner cleared." : "Follow-up owner changed.");
        await db.SaveChangesAsync(token);
        return new { followUp.Id, followUp.State };
    }
}

public sealed record PageResult<T>(List<T> Items, int Total, int Page, int PageSize);
public sealed record PatientForm(string ExternalId, string Name, string? Email, string? Phone, Channel PreferredChannel, bool Consent);
public sealed record CaseForm(Guid PatientId, string Title, FollowUpCategory Category, Priority Priority, DateTimeOffset DueAt, string? AssigneeId,
    int? Version = null);
public sealed record ReasonForm(string Reason);
public sealed record NoteForm(string Body);
