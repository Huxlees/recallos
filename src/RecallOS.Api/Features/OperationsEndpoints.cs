using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RecallOS.Api.Data;
using RecallOS.Api.Domain;

namespace RecallOS.Api.Features;

public static class OperationsEndpoints
{
    public static void Map(RouteGroupBuilder api, bool demoMode)
    {
        api.MapGet("/dashboard", Dashboard);
        api.MapGet("/analytics", Analytics);
        api.MapGet("/notifications", async (HttpContext context, RecallDb db, CancellationToken token) =>
        {
            var actor = StaffSession.From(context);
            actor.CaseAccess();
            var coordinator = StaffRoles.CanCoordinate(actor.Role);
            return await db.Alerts.AsNoTracking().Where(item => item.AcknowledgedAt == null &&
                (coordinator || item.Kind == "Overdue")).OrderByDescending(item => item.RaisedAt).ThenBy(item => item.Id).Take(30).ToListAsync(token);
        });
        api.MapPost("/notifications/{id:guid}/acknowledge", async (Guid id, HttpContext context, RecallDb db, RecoveryService recovery,
            TimeProvider clock, CancellationToken token) =>
        {
            var actor = StaffSession.From(context);
            actor.Coordinate();
            var item = await db.Alerts.SingleOrDefaultAsync(alert => alert.Id == id, token)
                ?? throw new DomainError("Notification was not found.", 404);
            if (item.AcknowledgedAt is null)
            {
                item.AcknowledgedAt = Rules.Now(clock);
                item.AcknowledgedBy = actor.Name;
                recovery.Audit(actor.ClinicId, item.CaseId, actor.Name, actor.CorrelationId,
                    "Notification acknowledged", id.ToString(), item.Kind);
                await db.SaveChangesAsync(token);
            }
            return Results.NoContent();
        });
        api.MapGet("/analytics/export", async (DateTimeOffset? from, DateTimeOffset? to, FollowUpCategory? category, string? staff,
            HttpContext context, RecallDb db, TimeProvider clock, CancellationToken token) =>
        {
            StaffSession.From(context).Admin();
            var report = await Reports.Build(db, clock, from, to, category, staff, token);
            return Results.File(CsvData.Bytes(Reports.CsvRows(report)),
                "text/csv; charset=utf-8", "recallos-operations.csv");
        });
        api.MapGet("/staff", async (HttpContext context, RecallDb db, CancellationToken token) =>
        {
            var actor = StaffSession.From(context);
            actor.CaseAccess();
            return await db.Users.AsNoTracking().Where(item => item.Enabled || StaffRoles.CanAdmin(actor.Role))
                .OrderBy(item => item.DisplayName).Select(item => new
                { item.Id, item.DisplayName, item.ClinicRole, item.Enabled, CanCoordinate = StaffRoles.CanCoordinate(item.ClinicRole),
                    Email = StaffRoles.CanAdmin(actor.Role) ? item.Email : null })
                .ToListAsync(token);
        });
        api.MapPost("/staff", CreateStaff);
        api.MapPut("/staff/{id}", UpdateStaff);
        api.MapPost("/staff/{id}/password", ResetStaffPassword);

        api.MapGet("/recovery", async (HttpContext context, RecallDb db, WorkerStatus worker, CancellationToken token) =>
        {
            StaffSession.From(context).Coordinate();
            var events = await db.Audit.AsNoTracking().Where(item => item.Actor == "Recovery engine")
                .OrderByDescending(item => item.At).ThenBy(item => item.Id).Take(60).ToListAsync(token);
            var failedCases = await db.FollowUps.CountAsync(item => item.RecoveryFailures > 0, token);
            return new { status = worker.Status, worker.LastSuccessfulCycleAt, failedCases, events };
        });
        api.MapPost("/recovery/run", async (HttpContext context, RecoveryService recovery, CancellationToken token) =>
        {
            var actor = StaffSession.From(context);
            actor.Coordinate();
            return new { processed = await recovery.RunDueAsync(actor.ClinicId, 100, token) };
        });

        api.MapGet("/replies", async (Guid? id, ReplyIntent? intent, int? maxConfidence, bool? pending, int? page, HttpContext context,
            RecallDb db, CancellationToken token) =>
        {
            StaffSession.From(context).Coordinate();
            var query = db.Replies.AsNoTracking().AsQueryable();
            if (id is not null)
                query = query.Where(item => item.Id == id);
            if (intent is not null)
                query = query.Where(item => item.Intent == intent);
            if (maxConfidence is not null)
                query = query.Where(item => item.Confidence <= maxConfidence);
            if (pending == true)
                query = query.Where(item => item.ReviewedAt == null);
            return await CaseEndpoints.Page(query.OrderByDescending(item => item.ReceivedAt).ThenBy(item => item.Id), page, token);
        });
        api.MapPost("/replies", async (ReplyForm form, HttpContext context, RecoveryService recovery, CancellationToken token) =>
        {
            var actor = StaffSession.From(context);
            actor.Coordinate();
            var (reply, replayed) = await recovery.ReceiveAsync(form, actor, token);
            return new { reply, replayed };
        });
        api.MapPost("/replies/{id:guid}/review", async (Guid id, ReviewForm form, HttpContext context,
            RecoveryService recovery, CancellationToken token) =>
        {
            var actor = StaffSession.From(context);
            actor.Coordinate();
            return await recovery.ReviewAsync(id, form, actor, token);
        });
        api.MapPost("/replies/{id:guid}/assign", async (Guid id, AssigneeForm form, HttpContext context, RecallDb db,
            RecoveryService recovery, CancellationToken token) =>
        {
            var actor = StaffSession.From(context);
            actor.Coordinate();
            var reply = await db.Replies.SingleOrDefaultAsync(item => item.Id == id, token) ?? throw new DomainError("Reply was not found.", 404);
            if (reply.ReviewedAt is not null)
                throw new DomainError("This response review is complete.", 409);
            var owner = await db.Users.SingleOrDefaultAsync(item => item.Id == form.StaffId && item.Enabled, token);
            if (owner is null || !StaffRoles.CanCoordinate(owner.ClinicRole))
                throw new DomainError("Choose an active reviewer or coordinator from this clinic.");
            reply.AssigneeId = form.StaffId;
            recovery.Audit(actor.ClinicId, reply.CaseId, actor.Name, actor.CorrelationId, "Reply assigned", id.ToString(),
                $"Assigned to {owner.DisplayName}.");
            await db.SaveChangesAsync(token);
            return reply;
        });
        api.MapPost("/replies/{id:guid}/match", async (Guid id, ReplyMatchForm form, HttpContext context, RecallDb db,
            RecoveryService recovery, CancellationToken token) =>
        {
            var actor = StaffSession.From(context);
            actor.Coordinate();
            var reply = await db.Replies.SingleOrDefaultAsync(item => item.Id == id, token)
                ?? throw new DomainError("Reply was not found.", 404);
            if (reply.CaseId is not null || reply.ReviewedAt is not null)
                throw new DomainError("Only an unmatched, unreviewed reply can be linked.", 409);
            var followUp = await recovery.FindCase(form.CaseId, token);
            var externalId = Rules.Text(form.PatientExternalId, "Patient external ID", 80);
            if (!string.Equals(externalId, followUp.Patient.ExternalId, StringComparison.OrdinalIgnoreCase))
                throw new DomainError("The selected case does not belong to the confirmed patient.", 409);
            var reason = Rules.Text(form.Reason, "Match reason", 300);
            reply.CaseId = followUp.Id;
            reply.AssigneeId ??= followUp.AssigneeId;
            recovery.Audit(actor.ClinicId, followUp.Id, actor.Name, actor.CorrelationId, "Reply matched", id.ToString(), reason);
            if (followUp.State is not (CaseState.Closed or CaseState.Cancelled))
                recovery.Move(followUp, CaseState.NeedsReview, null, "Review requested", actor.Name, actor.CorrelationId, "Staff confirmed the patient match.");
            await db.SaveChangesAsync(token);
            return reply;
        });

        api.MapGet("/templates", async (HttpContext context, RecallDb db, CancellationToken token) =>
        {
            StaffSession.From(context).Coordinate();
            return await db.Templates.AsNoTracking().OrderBy(item => item.Name).ToListAsync(token);
        });
        api.MapPut("/templates/{id:guid}", SaveTemplate);
        api.MapPost("/templates/{id:guid}/preview", PreviewTemplate);
        api.MapGet("/attempts", async (int? page, HttpContext context, RecallDb db, CancellationToken token) =>
        {
            StaffSession.From(context).Coordinate();
            return await CaseEndpoints.Page(db.Attempts.AsNoTracking().OrderByDescending(item => item.CreatedAt).ThenBy(item => item.Id)
                .Select(item => new { item.Id, item.CaseId, item.Number, item.Channel, item.Delivery, item.ApprovedBy, item.CreatedAt }), page, token);
        });

        api.MapGet("/tasks", async (bool? escalated, bool? open, bool? overdue, int? page, HttpContext context,
            RecallDb db, TimeProvider clock, CancellationToken token) =>
        {
            StaffSession.From(context).Coordinate();
            var query = db.Tasks.AsNoTracking().AsQueryable();
            if (escalated is not null)
                query = query.Where(item => item.Escalated == escalated);
            if (open == true)
                query = query.Where(item => item.ResolvedAt == null);
            if (overdue == true)
            {
                var now = Rules.Now(clock);
                query = query.Where(item => item.ResolvedAt == null && item.DueAt < now);
            }
            return await CaseEndpoints.Page(query.OrderBy(item => item.ResolvedAt != null).ThenByDescending(item => item.Priority)
                .ThenBy(item => item.DueAt).ThenBy(item => item.Id), page, token);
        });
        api.MapPut("/tasks/{id:guid}", UpdateTask);
        api.MapGet("/appointments", async (HttpContext context, RecallDb db, CancellationToken token) =>
        {
            StaffSession.From(context).Schedule();
            return await db.Appointments.AsNoTracking().OrderByDescending(item => item.StartsAt).Take(150).ToListAsync(token);
        });
        api.MapPut("/appointments/{id:guid}/status", AppointmentStatusUpdate);

        api.MapGet("/policies", async (HttpContext context, RecallDb db, CancellationToken token) =>
        {
            StaffSession.From(context).Coordinate();
            return await db.Policies.AsNoTracking().OrderByDescending(item => item.Version).ToListAsync(token);
        });
        api.MapPost("/policies/preview", PreviewPolicy);
        api.MapPost("/policies", ActivatePolicy);
        api.MapGet("/audit", async (Guid? caseId, string? correlation, int? page, HttpContext context, RecallDb db, CancellationToken token) =>
        {
            StaffSession.From(context).Admin();
            var query = db.Audit.AsNoTracking().AsQueryable();
            if (caseId is not null)
                query = query.Where(item => item.CaseId == caseId);
            var trace = Rules.Text(correlation, "Correlation ID", 100, required: false);
            if (trace.Length > 0)
                query = query.Where(item => item.CorrelationId == trace);
            return await CaseEndpoints.Page(query.OrderByDescending(item => item.At).ThenBy(item => item.Id), page, token);
        });
        api.MapGet("/settings", async (HttpContext context, RecallDb db, CancellationToken token) =>
        {
            StaffSession.From(context).Admin();
            return await db.Clinics.AsNoTracking().SingleAsync(token);
        });
        api.MapPut("/settings", SaveSettings);
        IntegrationEndpoints.Map(api, demoMode);
    }

    private static async Task<object> Dashboard(HttpContext context, RecallDb db, TimeProvider clock, CancellationToken token)
    {
        var actor = StaffSession.From(context);
        var report = await Reports.Build(db, clock, null, null, null, null, token);
        var now = Rules.Now(clock);
        var attention = actor.Role == StaffRoles.Analyst ? [] : await db.FollowUps.AsNoTracking()
            .Where(item => item.State != CaseState.Closed && item.State != CaseState.Cancelled &&
                (item.DueAt < now || item.State == CaseState.Escalated || item.State == CaseState.NeedsReview))
            .OrderByDescending(item => item.Priority).ThenBy(item => item.DueAt).Take(8)
            .Select(item => new AttentionItem(item.Id, item.Title, item.Patient.Name, item.Patient.ExternalId,
                item.Category, item.Priority, item.State, item.DueAt, item.Paused, item.AssigneeId)).ToListAsync(token);
        var activity = !StaffRoles.CanCoordinate(actor.Role) ? [] : await db.Audit.AsNoTracking().OrderByDescending(item => item.At)
            .Select(item => new ActivityItem(item.Action, item.Actor, item.At, item.CaseId)).Take(7).ToListAsync(token);
        return new { report, attention, activity };
    }

    private static Task<OperationalReport> Analytics(DateTimeOffset? from, DateTimeOffset? to, FollowUpCategory? category,
        string? staff, RecallDb db, TimeProvider clock, CancellationToken token) =>
        Reports.Build(db, clock, from, to, category, staff, token);

    private static async Task<object> CreateStaff(StaffForm form, HttpContext context, UserManager<Staff> users,
        RecallDb db, RecoveryService recovery, CancellationToken token)
    {
        var actor = StaffSession.From(context);
        actor.Admin();
        RequireRole(actor, form.Role);
        var email = Rules.Text(form.Email, "Email", 254);
        var staff = new Staff
        {
            ClinicId = actor.ClinicId, Email = email, UserName = email, Enabled = true,
            DisplayName = Rules.Text(form.DisplayName, "Name", 120), ClinicRole = form.Role
        };
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        RequireSuccess(await users.CreateAsync(staff, Rules.Text(form.Password, "Temporary password", 256)));
        recovery.Audit(actor.ClinicId, null, actor.Name, actor.CorrelationId, "Staff added", staff.Id, "A clinic staff account was created.");
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return new { staff.Id, staff.DisplayName, staff.ClinicRole };
    }

    private static async Task<IResult> UpdateStaff(string id, StaffUpdateForm form, HttpContext context, UserManager<Staff> users,
        RecallDb db, RecoveryService recovery, CancellationToken token)
    {
        var actor = StaffSession.From(context);
        actor.Admin();
        RequireRole(actor, form.Role);
        var staff = await db.Users.SingleOrDefaultAsync(item => item.Id == id, token) ?? throw new DomainError("Staff account was not found.", 404);
        RequireRole(actor, staff.ClinicRole);
        if (id == actor.Id && (!form.Enabled || form.Role != actor.Role))
            throw new DomainError("Ask another administrator to change your own access.", 409);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        staff.DisplayName = Rules.Text(form.DisplayName, "Name", 120);
        staff.ClinicRole = form.Role;
        staff.Enabled = form.Enabled;
        RequireSuccess(await users.UpdateSecurityStampAsync(staff));
        recovery.Audit(actor.ClinicId, null, actor.Name, actor.CorrelationId, "Staff updated", staff.Id, "Staff role or account settings updated.");
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return Results.NoContent();
    }

    private static async Task<IResult> ResetStaffPassword(string id, ResetPasswordForm form, HttpContext context, UserManager<Staff> users,
        RecallDb db, RecoveryService recovery, CancellationToken token)
    {
        var actor = StaffSession.From(context);
        actor.Admin();
        var staff = await db.Users.SingleOrDefaultAsync(item => item.Id == id, token) ?? throw new DomainError("Staff account was not found.", 404);
        RequireRole(actor, staff.ClinicRole);
        var reset = await users.GeneratePasswordResetTokenAsync(staff);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        RequireSuccess(await users.ResetPasswordAsync(staff, reset, Rules.Text(form.Password, "Temporary password", 256)));
        recovery.Audit(actor.ClinicId, null, actor.Name, actor.CorrelationId, "Password reset", staff.Id, "Administrator reset staff password.");
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return Results.NoContent();
    }

    private static async Task<MessageTemplate> SaveTemplate(Guid id, TemplateForm form, HttpContext context, RecallDb db,
        RecoveryService recovery, CancellationToken token)
    {
        var actor = StaffSession.From(context);
        actor.Admin();
        var item = await db.Templates.SingleOrDefaultAsync(value => value.Id == id, token) ?? throw new DomainError("Template was not found.", 404);
        var clinic = await db.Clinics.SingleAsync(token);
        var body = Rules.Text(form.Body, "Template", 1000);
        Rules.RenderTemplate(body, new Patient { Name = "Sample patient" }, new FollowUp(), clinic);
        item.Name = Rules.Text(form.Name, "Name", 100);
        item.Body = body;
        recovery.Audit(actor.ClinicId, null, actor.Name, actor.CorrelationId, "Template updated", item.Id.ToString(), "Communication template saved.");
        await db.SaveChangesAsync(token);
        return item;
    }

    private static async Task<IResult> PreviewTemplate(Guid id, TemplatePreviewForm form, HttpContext context, RecallDb db,
        RecoveryService recovery, CancellationToken token)
    {
        StaffSession.From(context).Coordinate();
        var template = await db.Templates.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, token)
            ?? throw new DomainError("Template was not found.", 404);
        var clinic = await db.Clinics.AsNoTracking().SingleAsync(token);
        var followUp = form.CaseId is { } caseId ? await recovery.FindCase(caseId, token) : new FollowUp
        {
            Patient = new Patient { Name = "Sample patient" }, DueAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };
        var body = string.IsNullOrWhiteSpace(form.Body) ? template.Body : Rules.Text(form.Body, "Template", 1000);
        return Results.Ok(new { body = Rules.RenderTemplate(body, followUp.Patient, followUp, clinic) });
    }

    private static async Task<WorkTask> UpdateTask(Guid id, TaskForm form, HttpContext context, RecallDb db,
        RecoveryService recovery, TimeProvider clock, CancellationToken token)
    {
        var actor = StaffSession.From(context);
        actor.Coordinate();
        var task = await db.Tasks.SingleOrDefaultAsync(item => item.Id == id, token) ?? throw new DomainError("Task was not found.", 404);
        if (task.ResolvedAt is not null)
            throw new DomainError("This task is resolved.", 409);
        if (!string.IsNullOrEmpty(form.StaffId))
        {
            await RequireStaff(db, form.StaffId, token);
            task.AssigneeId = form.StaffId;
        }
        if (!string.IsNullOrWhiteSpace(form.Resolution))
        {
            task.Resolution = Rules.Text(form.Resolution, "Resolution", 400);
            task.ResolvedAt = Rules.Now(clock);
        }
        if (!string.IsNullOrWhiteSpace(form.Note))
        {
            var note = Rules.Text(form.Note, "Task note", 400);
            recovery.Audit(actor.ClinicId, task.CaseId, actor.Name, actor.CorrelationId, "Task note added", task.Id.ToString(), note);
        }
        recovery.Audit(actor.ClinicId, task.CaseId, actor.Name, actor.CorrelationId, task.ResolvedAt is null ? "Task updated" : "Task resolved",
            task.Id.ToString(), "Staff task was updated.");
        await db.SaveChangesAsync(token);
        return task;
    }

    private static async Task<Appointment> AppointmentStatusUpdate(Guid id, AppointmentStatusForm form, HttpContext context,
        RecallDb db, RecoveryService recovery, TimeProvider clock, CancellationToken token)
    {
        var actor = StaffSession.From(context);
        actor.Schedule();
        var booking = await db.Appointments.SingleOrDefaultAsync(item => item.Id == id, token)
            ?? throw new DomainError("Appointment was not found.", 404);
        if (booking.Status != AppointmentStatus.Scheduled || form.Status == AppointmentStatus.Scheduled)
            throw new DomainError("Choose an action for an active booking.", 409);
        if (form.Status == AppointmentStatus.Completed && booking.StartsAt > Rules.Now(clock))
            throw new DomainError("The booking has not started yet.", 409);
        booking.Status = form.Status;
        var followUp = await recovery.FindCase(booking.CaseId, token);
        var reason = Rules.Text(form.Reason, "Reason", 300);
        if (followUp.State == CaseState.Scheduled)
            recovery.Move(followUp, CaseState.NeedsReview, null, $"Booking {form.Status.ToString().ToLowerInvariant()}", actor.Name, actor.CorrelationId, reason);
        else
            recovery.Audit(actor.ClinicId, booking.CaseId, actor.Name, actor.CorrelationId, "Booking updated", id.ToString(), reason);
        await db.SaveChangesAsync(token);
        return booking;
    }

    private static async Task<object> PreviewPolicy(PolicyForm form, HttpContext context, RecallDb db, TimeProvider clock, CancellationToken token)
    {
        StaffSession.From(context).Admin();
        ValidatePolicy(form);
        var clinic = await db.Clinics.AsNoTracking().SingleAsync(token);
        var threshold = Rules.Now(clock) + Rules.Minutes(form.LeadMinutes);
        var candidates = await db.FollowUps.AsNoTracking()
            .Where(item => item.State == CaseState.Pending && !item.Paused && item.DueAt <= threshold)
            .Select(item => new { item.AttemptCount, item.Patient }).ToListAsync(token);
        var canContact = candidates.Count(item => item.AttemptCount < form.MaxAttempts &&
            RecoveryService.CanContact(item.Patient, clinic, item.Patient.PreferredChannel));
        return new
        {
            eligiblePending = candidates.Count,
            eligibleContact = canContact,
            escalated = candidates.Count - canContact,
            retryWindowMinutes = form.RetryMinutes * form.MaxAttempts * (form.MaxAttempts - 1) / 2,
            firstAction = form.RequireApproval ? "Request staff approval" : "Record a simulated attempt",
            existingPoliciesRetained = true
        };
    }

    private static async Task<WorkflowPolicy> ActivatePolicy(PolicyForm form, HttpContext context, RecallDb db, RecoveryService recovery,
        TimeProvider clock, CancellationToken token)
    {
        var actor = StaffSession.From(context);
        actor.Admin();
        ValidatePolicy(form);
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, token);
            var policies = await db.Policies.ToListAsync(token);
            foreach (var previous in policies.Where(item => item.Active))
                previous.Active = false;
            var policy = new WorkflowPolicy
            {
                ClinicId = actor.ClinicId, Name = Rules.Text(form.Name, "Policy name", 120), Active = true,
                Version = policies.Select(item => item.Version).DefaultIfEmpty().Max() + 1, CreatedAt = Rules.Now(clock),
                RequireApproval = form.RequireApproval, EscalateOnFailure = form.EscalateOnFailure, LeadMinutes = form.LeadMinutes,
                RetryMinutes = form.RetryMinutes, MaxAttempts = form.MaxAttempts
            };
            db.Policies.Add(policy);
            recovery.Audit(actor.ClinicId, null, actor.Name, actor.CorrelationId, "Policy activated", policy.Id.ToString(), $"Version {policy.Version}.");
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return policy;
        }
        catch (Exception error) when (RecoveryService.IsConcurrentWrite(error))
        {
            throw new DomainError("Another administrator activated a policy. Refresh the policy history and retry.", 409);
        }
    }

    private static async Task<Clinic> SaveSettings(ClinicForm form, HttpContext context, RecallDb db, RecoveryService recovery, CancellationToken token)
    {
        var actor = StaffSession.From(context);
        actor.Admin();
        var clinic = await db.Clinics.SingleAsync(token);
        var timezone = Rules.Text(form.TimeZone, "Timezone", 100);
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(timezone, out _))
            throw new DomainError("Enter a valid timezone such as Asia/Kolkata.");
        clinic.Name = Rules.Text(form.Name, "Clinic name", 100);
        clinic.TimeZone = Rules.BrowserTimeZone(timezone);
        clinic.OutreachEnabled = form.OutreachEnabled;
        recovery.Audit(actor.ClinicId, null, actor.Name, actor.CorrelationId, "Clinic settings updated", clinic.Id.ToString(), "Clinic defaults saved.");
        await db.SaveChangesAsync(token);
        return clinic;
    }

    private static void RequireRole(StaffSession actor, string role)
    {
        if (!StaffRoles.All.Contains(role) || (role == StaffRoles.SystemAdmin && actor.Role != StaffRoles.SystemAdmin))
            throw new DomainError("You cannot assign or manage that role.", 403);
    }

    private static void RequireSuccess(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new DomainError(string.Join(" ", result.Errors.Select(error => error.Description)));
    }

    private static async Task RequireStaff(RecallDb db, string id, CancellationToken token)
    {
        if (!await db.Users.AnyAsync(item => item.Id == id && item.Enabled, token))
            throw new DomainError("Choose active staff from this clinic.");
    }

    private static void ValidatePolicy(PolicyForm form)
    {
        Rules.Text(form.Name, "Policy name", 120);
        if (form.LeadMinutes is < 0 or > 10080 || form.RetryMinutes is < 1 or > 10080 || form.MaxAttempts is < 1 or > 10)
            throw new DomainError("Use a lead of 0–10080 minutes, retry of 1–10080 minutes, and 1–10 attempts.");
    }
}

public sealed record AttentionItem(Guid Id, string Title, string Patient, string ExternalId, FollowUpCategory Category,
    Priority Priority, CaseState State, long DueAt, bool Paused, string? AssigneeId);
public sealed record ActivityItem(string Action, string Actor, long At, Guid? CaseId);
public sealed record AssigneeForm(string StaffId);
public sealed record ReplyMatchForm(Guid CaseId, string PatientExternalId, string Reason);
public sealed record StaffForm(string DisplayName, string Email, string Role, string Password);
public sealed record StaffUpdateForm(string DisplayName, string Role, bool Enabled);
public sealed record ResetPasswordForm(string Password);
public sealed record TemplateForm(string Name, string Body);
public sealed record TemplatePreviewForm(Guid? CaseId, string? Body);
public sealed record PolicyForm(string Name, bool RequireApproval, bool EscalateOnFailure, int LeadMinutes, int RetryMinutes, int MaxAttempts);
public sealed record ClinicForm(string Name, string TimeZone, bool OutreachEnabled);
public sealed record TaskForm(string? StaffId, string? Resolution, string? Note = null);
public sealed record AppointmentStatusForm(AppointmentStatus Status, string Reason);
