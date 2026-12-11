using Microsoft.AspNetCore.Identity;

namespace RecallOS.Api.Domain;

public interface IClinicRecord
{
    Guid ClinicId { get; set; }
}

public abstract class ClinicRecord : IClinicRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClinicId { get; set; }
}

public sealed class Clinic
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public string Name { get; set; } = "";
    public string TimeZone { get; set; } = "Etc/UTC";
    public bool OutreachEnabled { get; set; } = true;
}

public sealed class Staff : IdentityUser, IClinicRecord
{
    public Guid ClinicId { get; set; }
    public string DisplayName { get; set; } = "";
    public string ClinicRole { get; set; } = StaffRoles.Analyst;
    public bool Enabled { get; set; } = true;
}

public static class StaffRoles
{
    public const string SystemAdmin = "System Administrator";
    public const string ClinicAdmin = "Clinic Administrator";
    public const string Reviewer = "Doctor / Reviewer";
    public const string Coordinator = "Patient Coordinator";
    public const string FrontDesk = "Front Desk Staff";
    public const string Analyst = "Read-only Analyst";

    public static readonly string[] All = [SystemAdmin, ClinicAdmin, Reviewer, Coordinator, FrontDesk, Analyst];
    public static bool CanAdmin(string role) => role is SystemAdmin or ClinicAdmin;
    public static bool CanCoordinate(string role) => CanAdmin(role) || role is Reviewer or Coordinator;
    public static bool CanSchedule(string role) => CanCoordinate(role) || role is FrontDesk;
    public static bool CanVerify(string role) => CanAdmin(role) || role is Reviewer;
}

public enum Channel { Sms, Email, Manual }
public enum FollowUpCategory { Consultation, Diagnostic, Referral, Callback, Administrative }
public enum Priority { Routine, Standard, High }
public enum CaseState { Pending, ReadyForContact, AwaitingResponse, NeedsReview, Scheduled, Escalated, Closed, Cancelled }
public enum DeliveryStatus { SimulatedDelivered, SimulatedFailed, ManualRecorded }
public enum ReplyIntent { Acknowledged, Callback, Reschedule, UnableToAttend, ReportsCompleted, Question, Declined, OptOut, Ambiguous, Unrecognized }
public enum OutcomeKind { FollowUpCompleted, AppointmentScheduled, CallbackCompleted, Declined, Unreachable, ReferredForReview, Cancelled, Other }
public enum ReviewAction { Acknowledge, Callback, Reschedule, Escalate, VerifyOutcome, OptOut }
public enum AppointmentKind { Appointment, Callback }
public enum AppointmentStatus { Scheduled, Completed, Cancelled }

public sealed class Patient : ClinicRecord
{
    public string ExternalId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public Channel PreferredChannel { get; set; }
    public bool Consent { get; set; }
    public long CreatedAt { get; set; }
    public long UpdatedAt { get; set; }
}

public sealed class FollowUp : ClinicRecord
{
    public string? ImportKey { get; set; }
    public Guid PatientId { get; set; }
    public Patient Patient { get; set; } = null!;
    public Guid PolicyId { get; set; }
    public WorkflowPolicy Policy { get; set; } = null!;
    public string Title { get; set; } = "";
    public string? AssigneeId { get; set; }
    public FollowUpCategory Category { get; set; }
    public Priority Priority { get; set; }
    public CaseState State { get; set; }
    public bool Paused { get; set; }
    public long DueAt { get; set; }
    public long? NextActionAt { get; set; }
    public long CreatedAt { get; set; }
    public long UpdatedAt { get; set; }
    public int AttemptCount { get; set; }
    public int RecoveryFailures { get; set; }
    public int Version { get; set; }
}

public sealed class WorkflowPolicy : ClinicRecord
{
    public int Version { get; set; }
    public string Name { get; set; } = "";
    public bool Active { get; set; }
    public bool RequireApproval { get; set; } = true;
    public bool EscalateOnFailure { get; set; } = true;
    public int LeadMinutes { get; set; }
    public int RetryMinutes { get; set; } = 1440;
    public int MaxAttempts { get; set; } = 3;
    public long CreatedAt { get; set; }
}

public sealed class MessageTemplate : ClinicRecord
{
    public string Name { get; set; } = "";
    public Channel Channel { get; set; }
    public string Body { get; set; } = "";
}

public sealed class ContactAttempt : ClinicRecord
{
    public Guid CaseId { get; set; }
    public int Number { get; set; }
    public string OperationKey { get; set; } = "";
    public Channel Channel { get; set; }
    public DeliveryStatus Delivery { get; set; }
    public string Body { get; set; } = "";
    public string ApprovedBy { get; set; } = "";
    public long CreatedAt { get; set; }
}

public sealed class PatientReply : ClinicRecord
{
    public Guid? CaseId { get; set; }
    public Guid? SourceCaseId { get; set; }
    public string SourcePatientExternalId { get; set; } = "";
    public string ExternalEventId { get; set; } = "";
    public string Body { get; set; } = "";
    public ReplyIntent Intent { get; set; }
    public int Confidence { get; set; }
    public string Explanation { get; set; } = "";
    public string? ExplicitDate { get; set; }
    public ReviewAction SuggestedAction { get; set; }
    public ReviewAction? ApprovedAction { get; set; }
    public ReplyIntent? ReviewedIntent { get; set; }
    public string? AssigneeId { get; set; }
    public string? ReviewedBy { get; set; }
    public string? ReviewNote { get; set; }
    public long ReceivedAt { get; set; }
    public long? ReviewedAt { get; set; }
}

public sealed class WorkTask : ClinicRecord
{
    public Guid CaseId { get; set; }
    public string Title { get; set; } = "";
    public string Reason { get; set; } = "";
    public string? AssigneeId { get; set; }
    public bool Escalated { get; set; }
    public Priority Priority { get; set; }
    public long CreatedAt { get; set; }
    public long DueAt { get; set; }
    public long? ResolvedAt { get; set; }
    public string? Resolution { get; set; }
}

public sealed class Appointment : ClinicRecord
{
    public Guid CaseId { get; set; }
    public string StaffId { get; set; } = "";
    public AppointmentKind Kind { get; set; }
    public AppointmentStatus Status { get; set; }
    public long StartsAt { get; set; }
    public long EndsAt { get; set; }
}

public sealed class VerifiedOutcome : ClinicRecord
{
    public Guid CaseId { get; set; }
    public OutcomeKind Kind { get; set; }
    public string Evidence { get; set; } = "";
    public string Source { get; set; } = "";
    public string VerifiedBy { get; set; } = "";
    public long VerifiedAt { get; set; }
}

public sealed class AuditEvent : ClinicRecord
{
    public Guid? CaseId { get; set; }
    public string Actor { get; set; } = "";
    public string Action { get; set; } = "";
    public string Target { get; set; } = "";
    public string Reason { get; set; } = "";
    public string? FromState { get; set; }
    public string? ToState { get; set; }
    public string CorrelationId { get; set; } = "";
    public long At { get; set; }
}

public sealed class CaseNote : ClinicRecord
{
    public Guid CaseId { get; set; }
    public string Author { get; set; } = "";
    public string Body { get; set; } = "";
    public long CreatedAt { get; set; }
}

public sealed class OperationalAlert : ClinicRecord
{
    public Guid? CaseId { get; set; }
    public string Kind { get; set; } = "";
    public string TargetKey { get; set; } = "";
    public string Title { get; set; } = "";
    public long RaisedAt { get; set; }
    public long? AcknowledgedAt { get; set; }
    public string? AcknowledgedBy { get; set; }
}
