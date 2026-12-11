using System.Globalization;
using System.Text.Json;

namespace RecallOS.Api.Domain;

public interface IOptionalReplyProvider
{
    Classification? Predict(string text);
}

public sealed class ValidatedReplyClassifier(BaselineClassifier baseline, IEnumerable<IOptionalReplyProvider> providers) : IReplyClassifier
{
    public Classification Classify(string text)
    {
        var fallback = baseline.Classify(text);
        if (fallback.Intent == ReplyIntent.OptOut)
            return fallback;

        foreach (var provider in providers)
        {
            Classification? candidate;
            try
            {
                candidate = provider.Predict(text);
            }
            catch (Exception error) when (error is HttpRequestException or TimeoutException or JsonException)
            {
                continue;
            }

            if (candidate is null || !IsValid(candidate, text))
                continue;
            if (candidate.Confidence < 70 || (fallback.Confidence >= 90 && candidate.Intent != fallback.Intent))
                return new(ReplyIntent.Ambiguous, Math.Min(candidate.Confidence, 69), ReviewAction.Escalate,
                    "The provider's result is uncertain or conflicts with the baseline. Staff review is required.", fallback.ExplicitDate);

            return candidate;
        }
        return fallback;
    }

    private static bool IsValid(Classification candidate, string source)
    {
        if (candidate.Confidence is < 0 or > 100 || string.IsNullOrWhiteSpace(candidate.Explanation) || candidate.Explanation.Length > 300)
            return false;

        var expectedAction = candidate.Intent switch
        {
            ReplyIntent.Acknowledged => ReviewAction.Acknowledge,
            ReplyIntent.Callback => ReviewAction.Callback,
            ReplyIntent.Reschedule or ReplyIntent.UnableToAttend => ReviewAction.Reschedule,
            ReplyIntent.ReportsCompleted => ReviewAction.VerifyOutcome,
            ReplyIntent.OptOut => ReviewAction.OptOut,
            ReplyIntent.Declined or ReplyIntent.Question or ReplyIntent.Ambiguous or ReplyIntent.Unrecognized => ReviewAction.Escalate,
            _ => (ReviewAction?)null
        };
        return candidate.SuggestedAction == expectedAction && (candidate.ExplicitDate is null ||
            (DateOnly.TryParseExact(candidate.ExplicitDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) &&
             source.Contains(candidate.ExplicitDate, StringComparison.Ordinal)));
    }
}
