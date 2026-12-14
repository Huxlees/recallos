using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RecallOS.Api.Domain;

namespace RecallOS.Api.Data;

public static class DemoData
{
    private const string EmailSuffix = "@recallos.test";
    public static readonly Guid MainClinicId = Guid.Parse("21ef0462-b192-481b-95a4-732cee2c0b54");
    public static readonly Guid OtherClinicId = Guid.Parse("ad84c945-fc5b-4e86-97c4-25304460d94b");
    public const string DefaultPassword = "RecallDemo2026!";

    public static bool IsFixtureEmail(string? email) =>
        email?.EndsWith(EmailSuffix, StringComparison.OrdinalIgnoreCase) == true;

    public static async Task SeedAsync(RecallDb db, UserManager<Staff> users, TimeProvider clock, CancellationToken token)
    {
        if (await db.Clinics.AnyAsync(token))
            return;

        var now = Rules.Now(clock);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var clinic = new Clinic { Id = MainClinicId, OrganizationId = MainClinicId, Name = "Aster Community Clinic", TimeZone = "Asia/Kolkata" };
        var otherClinic = new Clinic { Id = OtherClinicId, OrganizationId = OtherClinicId, Name = "Juniper Demo Clinic", TimeZone = "Etc/UTC" };
        db.Clinics.AddRange(clinic, otherClinic);
        var policy = AddDefaults(db, clinic.Id, now);
        AddDefaults(db, otherClinic.Id, now);
        await db.SaveChangesAsync(token);

        var admin = await CreateUser(users, clinic.Id, "admin", "Maya Rao", StaffRoles.ClinicAdmin);
        await CreateUser(users, clinic.Id, "system", "Avery Bell", StaffRoles.SystemAdmin);
        var coordinator = await CreateUser(users, clinic.Id, "coordinator", "Samira Patel", StaffRoles.Coordinator);
        await CreateUser(users, clinic.Id, "reviewer", "Jordan Ellis", StaffRoles.Reviewer);
        await CreateUser(users, clinic.Id, "frontdesk", "Noor Das", StaffRoles.FrontDesk);
        await CreateUser(users, clinic.Id, "analyst", "Alex Chen", StaffRoles.Analyst);
        await CreateUser(users, otherClinic.Id, "juniper", "Toni Reed", StaffRoles.ClinicAdmin);
        AddScenarios(db, clinic.Id, policy.Id, coordinator.Id, now);
        db.Patients.Add(new Patient
        {
            ClinicId = otherClinic.Id, ExternalId = "JUN-001", Name = "Juniper Sample Patient",
            Email = "juniper@example.test", Phone = "+12025550199", Consent = true, CreatedAt = now, UpdatedAt = now
        });
        db.Audit.Add(new AuditEvent
        {
            ClinicId = clinic.Id, Actor = admin.DisplayName, Action = "Demo seeded", Target = clinic.Id.ToString(),
            Reason = "Created synthetic clinic records and default policies.", At = now, CorrelationId = "bootstrap"
        });
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
    }

    private static WorkflowPolicy AddDefaults(RecallDb db, Guid clinicId, long now)
    {
        var policy = new WorkflowPolicy { ClinicId = clinicId, Version = 1, Name = "Standard recovery", Active = true, CreatedAt = now };
        db.Policies.Add(policy);
        foreach (var channel in Enum.GetValues<Channel>())
            db.Templates.Add(new MessageTemplate
            {
                ClinicId = clinicId, Channel = channel, Name = $"{channel} follow-up",
                Body = "Hello {{patient}}, {{clinic}} is checking in about your follow-up due {{due_date}}. Please reply to request a callback or reschedule."
            });
        return policy;
    }

    public static void AddScenarios(RecallDb db, Guid clinicId, Guid policyId, string assigneeId, long now)
    {
        string[] firstNames = ["Aditi", "Amara", "Eden", "Isha", "Jules", "Kai", "Leah", "Milan", "Nora", "Riya"];
        string[] lastNames = ["Bell", "Chen", "Das", "Ellis", "Fernandez", "Khan", "Lee", "Mehta", "Patel", "Rao"];
        string[] titles = ["Review after consultation", "Diagnostic follow-up", "Referral confirmation", "Callback request", "Administrative check-in"];
        var categories = Enum.GetValues<FollowUpCategory>();

        for (var index = 0; index < 100; index++)
        {
            var patient = new Patient
            {
                ClinicId = clinicId, ExternalId = $"SYN-{index + 1:000}",
                Name = $"{firstNames[index % firstNames.Length]} {lastNames[index / firstNames.Length]}",
                Email = $"patient-{index + 1:000}@example.test", Phone = $"+1202555{100 + index:0000}",
                PreferredChannel = (Channel)(index % 3), Consent = index % 17 != 16,
                CreatedAt = now - Rules.Minutes(14400), UpdatedAt = now
            };
            var due = now + Rules.Minutes((index - 35) * 120);
            db.Patients.Add(patient);
            db.FollowUps.Add(new FollowUp
            {
                ClinicId = clinicId, PatientId = patient.Id, PolicyId = policyId, AssigneeId = assigneeId,
                Title = titles[index % titles.Length], Category = categories[index % categories.Length],
                Priority = index % 7 == 0 ? Priority.High : index % 3 == 0 ? Priority.Routine : Priority.Standard,
                State = CaseState.Pending, DueAt = due, NextActionAt = due, CreatedAt = patient.CreatedAt, UpdatedAt = now
            });
        }
    }

    private static async Task<Staff> CreateUser(UserManager<Staff> users, Guid clinicId, string name, string displayName, string role)
    {
        var address = name + EmailSuffix;
        var account = new Staff { UserName = address, Email = address, DisplayName = displayName, ClinicRole = role, ClinicId = clinicId };
        var result = await users.CreateAsync(account, DefaultPassword);
        if (!result.Succeeded)
            throw new InvalidOperationException($"Could not seed {name}: {string.Join(", ", result.Errors.Select(error => error.Code))}");
        return account;
    }
}
