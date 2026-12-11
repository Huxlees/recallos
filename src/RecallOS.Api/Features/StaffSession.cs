using RecallOS.Api.Domain;

namespace RecallOS.Api.Features;

public sealed record StaffSession(Staff Account, string CorrelationId)
{
    public const string Key = "RecallOS.Staff";
    public string Id => Account.Id;
    public Guid ClinicId => Account.ClinicId;
    public string Name => Account.DisplayName;
    public string Role => Account.ClinicRole;

    public static StaffSession From(HttpContext context) =>
        new((Staff)context.Items[Key]!, context.TraceIdentifier);

    public void PatientAccess() => Require(StaffRoles.CanCoordinate(Role));
    public void CaseAccess() => Require(StaffRoles.CanSchedule(Role));
    public void Coordinate() => Require(StaffRoles.CanCoordinate(Role));
    public void Admin() => Require(StaffRoles.CanAdmin(Role));
    public void Verify() => Require(StaffRoles.CanVerify(Role));
    public void Schedule() => Require(StaffRoles.CanSchedule(Role));

    private static void Require(bool granted)
    {
        if (!granted)
            throw new DomainError("Your role does not allow this action.", 403);
    }
}
