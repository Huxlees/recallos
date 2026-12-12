using System.Globalization;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace RecallOS.Api.Domain;

public sealed class DomainError(string message, int status = 400) : Exception(message)
{
    public int Status { get; } = status;
}

public static partial class Rules
{
    public static long Now(TimeProvider clock) => clock.GetUtcNow().ToUnixTimeMilliseconds();
    public static long At(DateTimeOffset value) => value.ToUnixTimeMilliseconds();
    public static long Minutes(int minutes) => (long)minutes * 60_000;

    public static string BrowserTimeZone(string value) =>
        TimeZoneInfo.TryConvertWindowsIdToIanaId(value, out var iana) ? iana : value;

    public static string Text(string? value, string label, int max, bool required = true)
    {
        var text = value?.Trim() ?? "";
        if (text.Length > max || (required && text.Length == 0))
            throw new DomainError(required ? $"{label} must contain 1 to {max} characters." : $"{label} must contain at most {max} characters.");
        return text;
    }

    public static T Defined<T>(T value, string label) where T : struct, Enum =>
        Enum.IsDefined(value) ? value : throw new DomainError($"Choose a valid {label}.");

    public static bool ContactValid(Patient patient, Channel channel) => channel switch
    {
        Channel.Sms => PhonePattern().IsMatch(patient.Phone),
        Channel.Email => MailAddress.TryCreate(patient.Email, out var email) && email.Address == patient.Email,
        Channel.Manual => true,
        _ => false
    };

    public static string RenderTemplate(string body, Patient patient, FollowUp followUp, Clinic clinic)
    {
        var variables = TemplateVariable();
        var literal = variables.Replace(body, "");
        if (literal.Contains("{{", StringComparison.Ordinal) || literal.Contains("}}", StringComparison.Ordinal))
            throw new DomainError("Template variables must use paired braces, such as {{patient}}.");

        var due = TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(followUp.DueAt),
            TimeZoneInfo.FindSystemTimeZoneById(clinic.TimeZone));
        return variables.Replace(body, match => match.Groups[1].Value switch
        {
            "patient" => Text(patient.Name, "Patient name for template", 120),
            "clinic" => Text(clinic.Name, "Clinic name for template", 150),
            "due_date" => due.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
            var name => throw new DomainError($"Unknown template variable '{name}'.")
        });
    }

    [GeneratedRegex(@"^\+[1-9][0-9]{7,14}$")]
    private static partial Regex PhonePattern();

    [GeneratedRegex(@"(?<!\{)\{\{\s*([^{}]+?)\s*\}\}(?!\})")]
    private static partial Regex TemplateVariable();
}
