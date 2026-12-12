using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RecallOS.Api.Data;
using RecallOS.Api.Domain;

namespace RecallOS.Api.Features;

public static class IntegrationEndpoints
{
    private static readonly string[] PatientHeader = ["ExternalId", "Name", "Email", "Phone", "PreferredChannel", "Consent"];
    private static readonly string[] CaseHeader = ["ImportId", "PatientExternalId", "Title", "Category", "Priority", "DueAt"];

    public static void Map(RouteGroupBuilder api, bool demoMode)
    {
        api.MapGet("/integrations", async (HttpContext context, RecallDb db, CancellationToken token) =>
        {
            StaffSession.From(context).Admin();
            var clinic = await db.Clinics.AsNoTracking().SingleAsync(token);
            var latestDelivery = await db.Attempts.AsNoTracking()
                .OrderByDescending(item => item.CreatedAt).ThenBy(item => item.Id)
                .Select(item => new { item.CreatedAt, item.Delivery }).FirstOrDefaultAsync(token);
            var latestImport = await db.Audit.Where(item => item.Action == "CSV imported").MaxAsync(item => (long?)item.At, token);
            var latestBooking = await db.Audit.Where(item => item.Action == "Appointment scheduled" ||
                item.Action == "Appointment rescheduled" || item.Action == "Booking updated" ||
                item.Action == "Booking cancelled" || item.Action == "Booking completed")
                .MaxAsync(item => (long?)item.At, token);
            var latestResponse = await db.Replies.MaxAsync(item => (long?)item.ReceivedAt, token);
            return new
            {
                mode = demoMode ? "Synthetic demonstration" : "Local adapters",
                timeZone = Rules.BrowserTimeZone(clinic.TimeZone),
                adapters = new AdapterStatus[]
                {
                    new("SMS and email", "Simulation", clinic.OutreachEnabled ? "Available" : "Paused",
                        "Creates local delivery receipts and failure events.", latestDelivery?.CreatedAt, latestDelivery?.Delivery.ToString(), "#/communications"),
                    new("Clinic data", "CSV", "Available", "Validates patient and follow-up rows from a synthetic EHR or HMIS.",
                        latestImport, latestImport is null ? null : "Import committed", null),
                    new("Scheduling and calendar", "Local", "Available", "Checks bookings against the clinic's persisted schedule.",
                        latestBooking, latestBooking is null ? null : "Calendar updated", "#/scheduling"),
                    new("Inbound responses", "Simulation", "Available", "Uses the staff session and event ID deduplication.",
                        latestResponse, latestResponse is null ? null : "Reply received", "#/inbox"),
                }
            };
        });
        api.MapPost("/imports/{kind}", Import);
        api.MapGet("/exports/{kind}", Export);
        api.MapGet("/evaluation", (HttpContext context, BaselineClassifier classifier) =>
        {
            StaffSession.From(context).Coordinate();
            return Evaluation.Build(classifier);
        });
        api.MapPost("/evaluation/classify", (NoteForm form, HttpContext context, IReplyClassifier classifier) =>
        {
            StaffSession.From(context).Coordinate();
            return classifier.Classify(Rules.Text(form.Body, "Synthetic reply", 2000));
        });
        if (demoMode)
            api.MapPost("/evaluation/reset", ResetDemo);
    }

    private static async Task<ImportResult> Import(string kind, ImportForm form, HttpContext context, RecallDb db,
        RecoveryService recovery, TimeProvider clock, CancellationToken token)
    {
        var actor = StaffSession.From(context);
        actor.Admin();
        var isPatient = IsPatient(kind);
        var header = isPatient ? PatientHeader : CaseHeader;
        List<string[]> rows;
        try
        {
            rows = CsvData.Parse(Rules.Text(form.Csv, "CSV contents", 200_000).TrimStart('\uFEFF'));
        }
        catch (FormatException error)
        {
            throw new DomainError(error.Message);
        }
        if (rows.Count is < 2 or > 1001 || !rows[0].SequenceEqual(header, StringComparer.OrdinalIgnoreCase))
            throw new DomainError($"Provide the exact header and 1–1000 data rows. Header: {string.Join(',', header)}");

        var now = Rules.Now(clock);
        var patients = await db.Patients.AsNoTracking().Select(item => new { item.Id, item.ExternalId })
            .ToDictionaryAsync(item => item.ExternalId, item => item.Id, StringComparer.OrdinalIgnoreCase, token);
        var existing = isPatient ? new HashSet<string>(patients.Keys, StringComparer.OrdinalIgnoreCase) :
            (await db.FollowUps.AsNoTracking().Where(item => item.ImportKey != null).Select(item => item.ImportKey!).ToListAsync(token))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var policy = isPatient ? null : await db.Policies.AsNoTracking().Where(item => item.Active)
            .OrderByDescending(item => item.Version).FirstOrDefaultAsync(token) ?? throw new DomainError("Activate a policy first.", 409);
        var valid = new List<ClinicRecord>();
        var errors = new List<ImportError>();
        for (var index = 1; index < rows.Count; index++)
        {
            try
            {
                var row = rows[index];
                if (row.Length != header.Length)
                    throw new DomainError($"Expected {header.Length} columns.");
                var key = Rules.Text(row[0], "Import key", 80).ToUpperInvariant();
                if (existing.Contains(key))
                    throw new DomainError("Duplicate import key.");
                valid.Add(isPatient ? ParsePatient(row, actor.ClinicId, key, now) :
                    ParseCase(row, actor.ClinicId, key, now, patients, policy!));
                existing.Add(key);
            }
            catch (DomainError error)
            {
                errors.Add(new(index + 1, error.Message));
            }
        }

        if (form.Commit && errors.Count == 0)
        {
            db.AddRange(valid);
            recovery.Audit(actor.ClinicId, null, actor.Name, actor.CorrelationId, "CSV imported", kind, $"{valid.Count} rows committed.");
            await db.SaveChangesAsync(token);
        }
        return new(rows.Count - 1, valid.Count, form.Commit && errors.Count == 0 ? valid.Count : 0, errors);
    }

    private static async Task<IResult> Export(string kind, HttpContext context, RecallDb db, CancellationToken token)
    {
        StaffSession.From(context).Admin();
        var isPatient = IsPatient(kind);
        var rows = new List<string[]> { isPatient ? PatientHeader : CaseHeader };
        if (isPatient)
        {
            var records = await db.Patients.AsNoTracking().OrderBy(item => item.ExternalId).ToListAsync(token);
            rows.AddRange(records.Select(item => new[] { item.ExternalId, item.Name, item.Email, item.Phone, item.PreferredChannel.ToString(), item.Consent.ToString() }));
        }
        else
        {
            var records = await db.FollowUps.AsNoTracking().Include(item => item.Patient).OrderBy(item => item.DueAt).ToListAsync(token);
            rows.AddRange(records.Select(item => new[] { item.ImportKey ?? item.Id.ToString(), item.Patient.ExternalId, item.Title, item.Category.ToString(),
                item.Priority.ToString(), DateTimeOffset.FromUnixTimeMilliseconds(item.DueAt).ToString("O", CultureInfo.InvariantCulture) }));
        }
        return Results.File(CsvData.Bytes(rows), "text/csv; charset=utf-8", $"recallos-{kind}.csv");
    }

    private static async Task<IResult> ResetDemo(ReasonForm form, HttpContext context, RecallDb db, RecoveryService recovery,
        TimeProvider clock, CancellationToken token)
    {
        var actor = StaffSession.From(context);
        actor.Admin();
        if (actor.ClinicId != DemoData.MainClinicId || form.Reason != "RESET DEMO")
            throw new DomainError("Confirm the reset in the synthetic Aster clinic.", 409);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        await db.Replies.ExecuteDeleteAsync(token);
        await db.Attempts.ExecuteDeleteAsync(token);
        await db.Tasks.ExecuteDeleteAsync(token);
        await db.Appointments.ExecuteDeleteAsync(token);
        await db.Notes.ExecuteDeleteAsync(token);
        await db.Outcomes.ExecuteDeleteAsync(token);
        await db.Alerts.ExecuteDeleteAsync(token);
        await db.FollowUps.ExecuteDeleteAsync(token);
        await db.Patients.ExecuteDeleteAsync(token);
        var policy = await db.Policies.AsNoTracking().SingleAsync(item => item.Active, token);
        DemoData.AddScenarios(db, actor.ClinicId, policy.Id, actor.Id, Rules.Now(clock));
        recovery.Audit(actor.ClinicId, null, actor.Name, actor.CorrelationId, "Demo reset", actor.ClinicId.ToString(), "Reseeded 100 synthetic cases.");
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return Results.Ok(new { scenarios = 100 });
    }

    private static bool IsPatient(string kind) => kind switch
    {
        "patients" => true,
        "cases" => false,
        _ => throw new DomainError("Choose patients or cases.", 404)
    };

    private static Patient ParsePatient(string[] row, Guid clinic, string key, long now)
    {
        if (!Enum.TryParse<Channel>(row[4], true, out var channel) || !Enum.IsDefined(channel) ||
            !bool.TryParse(row[5], out var consent))
            throw new DomainError("Choose Sms, Email, or Manual and a true or false consent value.");
        var patient = new Patient
        {
            ClinicId = clinic, ExternalId = key, Name = Rules.Text(row[1], "Name", 120),
            Email = Rules.Text(row[2], "Email", 254, false), Phone = Rules.Text(row[3], "Phone", 20, false),
            PreferredChannel = channel, Consent = consent, CreatedAt = now, UpdatedAt = now
        };
        if (patient.Phone.StartsWith("'+", StringComparison.Ordinal))
            patient.Phone = patient.Phone[1..];
        if (consent && !Rules.ContactValid(patient, channel))
            throw new DomainError("Enter valid contact details for the consented channel.");
        return patient;
    }

    private static FollowUp ParseCase(string[] row, Guid clinic, string key, long now, Dictionary<string, Guid> patients, WorkflowPolicy policy)
    {
        if (!patients.TryGetValue(row[1].Trim(), out var id))
            throw new DomainError("Patient external ID was not found in the clinic.");
        var rawDue = row[5].Trim();
        if (!Enum.TryParse<FollowUpCategory>(row[3], true, out var category) || !Enum.IsDefined(category) ||
            !Enum.TryParse<Priority>(row[4], true, out var priority) || !Enum.IsDefined(priority) ||
            !DateTimeOffset.TryParseExact(rawDue, ["O", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK", "yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mmK"], CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var due) || !(rawDue.EndsWith('Z') || rawDue.Length > 6 && rawDue[^6] is '+' or '-'))
            throw new DomainError("Choose a valid category and priority, and include an ISO date with an explicit timezone.");
        return new FollowUp
        {
            ClinicId = clinic, ImportKey = key, PatientId = id, PolicyId = policy.Id, Title = Rules.Text(row[2], "Title", 160),
            Category = category, Priority = priority, State = CaseState.Pending, DueAt = Rules.At(due),
            NextActionAt = Rules.At(due) - Rules.Minutes(policy.LeadMinutes), CreatedAt = now, UpdatedAt = now
        };
    }
}

public sealed record AdapterStatus(string Name, string Mode, string Status, string Detail, long? LastActivityAt,
    string? LastResult, string? Link);
public sealed record ImportForm(string Csv, bool Commit);
public sealed record ImportError(int Row, string Error);
public sealed record ImportResult(int Rows, int Valid, int Imported, List<ImportError> Errors);
