using RecallOS.Api.Domain;

namespace RecallOS.Tests;

public sealed class MessageTemplateTests
{
    private static readonly Clinic Clinic = new() { Name = "Aster Demo", TimeZone = "Asia/Kolkata" };
    private static readonly Patient Patient = new() { Name = "Synthetic Patient" };
    private static readonly FollowUp FollowUp = new()
    {
        DueAt = new DateTimeOffset(2026, 12, 11, 20, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds()
    };

    [Fact]
    public void TemplateUsesAllowlistedValuesAndClinicLocalDueDate()
    {
        var rendered = Rules.RenderTemplate("{{patient}} · {{ clinic }} · {{due_date}}", Patient, FollowUp, Clinic);
        Assert.Equal("Synthetic Patient · Aster Demo · 12 Dec 2026", rendered);
    }

    [Theory]
    [InlineData("Your {{secret}}.")]
    [InlineData("Hello {{patient.")]
    [InlineData("Message ends }}")]
    [InlineData("Hello {{patient}} and {{{clinic}}}.")]
    public void TemplateRejectsUnknownOrMalformedVariables(string body)
    {
        Assert.Throws<DomainError>(() => Rules.RenderTemplate(body, Patient, FollowUp, Clinic));
    }

    [Fact]
    public void TemplateRequiresTheReferencedValue()
    {
        Assert.Throws<DomainError>(() => Rules.RenderTemplate("Hello {{patient}}", new Patient(), FollowUp, Clinic));
        Assert.Equal("Hello", Rules.RenderTemplate("Hello", new Patient(), FollowUp, Clinic));
    }
}
