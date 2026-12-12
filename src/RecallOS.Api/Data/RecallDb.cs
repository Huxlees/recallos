using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using RecallOS.Api.Domain;

namespace RecallOS.Api.Data;

public sealed class ClinicScope
{
    public Guid? Id { get; set; }
}

public abstract class RecallDb(DbContextOptions options, ClinicScope scope)
    : IdentityDbContext<Staff>(options)
{
    private Guid? CurrentClinic => scope.Id;
    public DbSet<Clinic> Clinics => Set<Clinic>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<FollowUp> FollowUps => Set<FollowUp>();
    public DbSet<WorkflowPolicy> Policies => Set<WorkflowPolicy>();
    public DbSet<MessageTemplate> Templates => Set<MessageTemplate>();
    public DbSet<ContactAttempt> Attempts => Set<ContactAttempt>();
    public DbSet<PatientReply> Replies => Set<PatientReply>();
    public DbSet<WorkTask> Tasks => Set<WorkTask>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<VerifiedOutcome> Outcomes => Set<VerifiedOutcome>();
    public DbSet<AuditEvent> Audit => Set<AuditEvent>();
    public DbSet<CaseNote> Notes => Set<CaseNote>();
    public DbSet<OperationalAlert> Alerts => Set<OperationalAlert>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<Clinic>().HasQueryFilter(item => CurrentClinic == null || item.Id == CurrentClinic);
        Scope<Staff>();
        Scope<Patient>();
        Scope<FollowUp>();
        Scope<WorkflowPolicy>();
        Scope<MessageTemplate>();
        Scope<ContactAttempt>();
        Scope<PatientReply>();
        Scope<WorkTask>();
        Scope<Appointment>();
        Scope<VerifiedOutcome>();
        Scope<AuditEvent>();
        Scope<CaseNote>();
        Scope<OperationalAlert>();

        model.Entity<Patient>().HasIndex(item => new { item.ClinicId, item.ExternalId }).IsUnique();
        model.Entity<Patient>().HasAlternateKey(item => new { item.ClinicId, item.Id });
        model.Entity<WorkflowPolicy>().HasAlternateKey(item => new { item.ClinicId, item.Id });
        model.Entity<WorkflowPolicy>().HasIndex(item => new { item.ClinicId, item.Version }).IsUnique();
        model.Entity<FollowUp>().HasAlternateKey(item => new { item.ClinicId, item.Id });
        model.Entity<FollowUp>().HasOne(item => item.Patient).WithMany()
            .HasForeignKey(item => new { item.ClinicId, item.PatientId })
            .HasPrincipalKey(item => new { item.ClinicId, item.Id }).OnDelete(DeleteBehavior.Restrict);
        model.Entity<FollowUp>().HasOne(item => item.Policy).WithMany()
            .HasForeignKey(item => new { item.ClinicId, item.PolicyId })
            .HasPrincipalKey(item => new { item.ClinicId, item.Id }).OnDelete(DeleteBehavior.Restrict);
        model.Entity<FollowUp>().Property(item => item.Version).IsConcurrencyToken();
        model.Entity<FollowUp>().HasIndex(item => new { item.ClinicId, item.State, item.DueAt });
        model.Entity<FollowUp>().HasIndex(item => new { item.ClinicId, item.ImportKey }).IsUnique();
        model.Entity<FollowUp>().HasIndex(item => new { item.Paused, item.NextActionAt });
        model.Entity<ContactAttempt>().HasIndex(item => new { item.ClinicId, item.OperationKey }).IsUnique();
        model.Entity<ContactAttempt>().HasIndex(item => new { item.ClinicId, item.CaseId, item.Number }).IsUnique();
        model.Entity<PatientReply>().HasIndex(item => new { item.ClinicId, item.ExternalEventId }).IsUnique();
        model.Entity<PatientReply>().Property(item => item.CaseId).IsConcurrencyToken();
        model.Entity<PatientReply>().Property(item => item.AssigneeId).IsConcurrencyToken();
        model.Entity<PatientReply>().Property(item => item.ReviewedAt).IsConcurrencyToken();
        model.Entity<WorkTask>().HasIndex(item => new { item.ClinicId, item.Escalated, item.ResolvedAt });
        model.Entity<Appointment>().HasIndex(item => new { item.ClinicId, item.StaffId, item.StartsAt });
        model.Entity<Appointment>().Property(item => item.Status).IsConcurrencyToken();
        model.Entity<Appointment>().Property(item => item.StartsAt).IsConcurrencyToken();
        model.Entity<VerifiedOutcome>().HasIndex(item => new { item.ClinicId, item.CaseId }).IsUnique();
        model.Entity<AuditEvent>().HasIndex(item => new { item.ClinicId, item.At });
        model.Entity<AuditEvent>().HasIndex(item => new { item.ClinicId, item.CaseId, item.At });
        model.Entity<OperationalAlert>().HasIndex(item => new { item.ClinicId, item.Kind, item.TargetKey }).IsUnique();
        model.Entity<OperationalAlert>().HasIndex(item => new { item.ClinicId, item.AcknowledgedAt, item.RaisedAt });
        model.Entity<OperationalAlert>().Property(item => item.AcknowledgedAt).IsConcurrencyToken();
        LinkCase<ContactAttempt>();
        LinkCase<PatientReply>();
        LinkCase<WorkTask>();
        LinkCase<Appointment>();
        LinkCase<VerifiedOutcome>();
        LinkCase<CaseNote>();

        void Scope<T>() where T : class, IClinicRecord =>
            model.Entity<T>().HasQueryFilter(item => CurrentClinic == null || item.ClinicId == CurrentClinic);

        void LinkCase<T>() where T : ClinicRecord =>
            model.Entity<T>().HasOne<FollowUp>().WithMany().HasForeignKey(nameof(ClinicRecord.ClinicId), "CaseId")
                .HasPrincipalKey(nameof(FollowUp.ClinicId), nameof(FollowUp.Id)).OnDelete(DeleteBehavior.Restrict);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<FollowUp>().Where(entry => entry.State == EntityState.Modified))
            entry.Entity.Version = checked(entry.OriginalValues.GetValue<int>(nameof(FollowUp.Version)) + 1);

        foreach (var entry in ChangeTracker.Entries<AuditEvent>())
            if (entry.State is EntityState.Deleted or EntityState.Modified)
                throw new InvalidOperationException("Audit events are append-only.");

        return base.SaveChangesAsync(cancellationToken);
    }
}
