using System.Globalization;
using System.Text.RegularExpressions;

namespace RecallOS.Api.Domain;

public sealed record Classification(ReplyIntent Intent, int Confidence, ReviewAction SuggestedAction, string Explanation, string? ExplicitDate)
{
    public bool RequiresReview => true;
}

public interface IReplyClassifier
{
    Classification Classify(string text);
}

public sealed partial class BaselineClassifier : IReplyClassifier
{
    private static readonly (ReplyIntent Intent, ReviewAction Action, Regex Pattern)[] Signals =
    [
        (ReplyIntent.OptOut, ReviewAction.OptOut, Rule(@"\b(stop|unsubscribe|opt[ -]?out|do not (text|contact|message)|don't (text|contact|message))\b")),
        (ReplyIntent.Callback, ReviewAction.Callback, Rule(@"\b(call( me| back)|callback|phone me|ring me|give me a call|speak (to|with) someone)\b")),
        (ReplyIntent.Reschedule, ReviewAction.Reschedule, Rule(@"\b(reschedule|rebook|another (day|date|time)|move (it|my appointment|the appointment)|change (the|my) (date|time|appointment))\b")),
        (ReplyIntent.UnableToAttend, ReviewAction.Reschedule, Rule(@"\b(cannot (make it|attend|come)|can't (make it|attend|come)|unable to (make it|attend|come)|won't be able to (attend|come))\b")),
        (ReplyIntent.ReportsCompleted, ReviewAction.VerifyOutcome, Rule(@"\b(already (done|completed|attended|went|had)|i (completed|attended)|had (the|my) (test|appointment)|all done)\b")),
        (ReplyIntent.Question, ReviewAction.Escalate, Rule(@"(\b(question|what should|where (is|do)|how (do|can|should)|which (test|appointment)|need (help|advice))\b|\?)")),
        (ReplyIntent.Declined, ReviewAction.Escalate, Rule(@"\b(decline|not interested|no thanks|do not want|don't want|won't be attending)\b")),
        (ReplyIntent.Acknowledged, ReviewAction.Acknowledge, Rule(@"\b(ok|okay|thanks|thank you|confirmed|understood|acknowledged|i will attend|i'll be there)\b"))
    ];

    public const string Version = "baseline-en-v1";

    public Classification Classify(string text)
    {
        var cleaned = text.Trim().Replace('’', '\'');
        var explicitDate = IsoDatePattern().Matches(cleaned).Select(match => match.Value)
            .FirstOrDefault(date => DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _));
        var hits = Signals.Where(signal => signal.Pattern.IsMatch(cleaned)).ToArray();
        if (hits.Any(signal => signal.Intent == ReplyIntent.OptOut))
            return new(ReplyIntent.OptOut, 98, ReviewAction.OptOut, "Matched an explicit contact preference.", explicitDate);

        var substantive = hits.Where(signal => signal.Intent != ReplyIntent.Acknowledged).ToArray();
        if (substantive.Any(signal => signal.Intent != ReplyIntent.Question))
            substantive = substantive.Where(signal => signal.Intent != ReplyIntent.Question).ToArray();
        if (substantive.Length == 2 && substantive.Any(signal => signal.Intent == ReplyIntent.Reschedule)
            && substantive.Any(signal => signal.Intent == ReplyIntent.UnableToAttend))
            substantive = substantive.Where(signal => signal.Intent == ReplyIntent.Reschedule).ToArray();

        if (substantive.Length > 1 || AmbiguityPattern().IsMatch(cleaned))
            return new(ReplyIntent.Ambiguous, 38, ReviewAction.Escalate, "Detected competing intent signals or unresolved timing.", explicitDate);
        if (substantive.Length == 1)
        {
            var signal = substantive[0];
            return new(signal.Intent, 92, signal.Action, "Matched a structured administrative intent.", explicitDate);
        }
        return hits.Length == 1
            ? new(ReplyIntent.Acknowledged, 90, ReviewAction.Acknowledge, "Matched acknowledgement language.", explicitDate)
            : new(ReplyIntent.Unrecognized, 25, ReviewAction.Escalate, "No supported intent was matched.", explicitDate);
    }

    private static Regex Rule(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(200));

    [GeneratedRegex(@"\b\d{4}-\d{2}-\d{2}\b")]
    private static partial Regex IsoDatePattern();

    [GeneratedRegex(@"\b(maybe|not sure|perhaps|i guess)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AmbiguityPattern();
}
