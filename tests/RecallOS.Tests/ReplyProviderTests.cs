using System.Text.Json;
using RecallOS.Api.Domain;

namespace RecallOS.Tests;

public sealed class ReplyProviderTests
{
    [Fact]
    public void MissingAndUnavailableProvidersUseTheBaseline()
    {
        var baseline = new BaselineClassifier();
        const string reply = "Please call me on 2027-01-12.";
        var expected = baseline.Classify(reply);
        Assert.Equal(expected, new ValidatedReplyClassifier(baseline, []).Classify(reply));
        Assert.Equal(expected, Create(() => throw new TimeoutException()).Classify(reply));
        Assert.Equal(expected, Create(() => throw new JsonException()).Classify(reply));
    }

    [Fact]
    public void MalformedConfidenceAndInventedDatesUseTheBaseline()
    {
        const string reply = "Please call me back.";
        var expected = new BaselineClassifier().Classify(reply);
        Assert.Equal(expected, Create(() => new(ReplyIntent.Callback, 140, ReviewAction.Callback, "Fixture", null)).Classify(reply));
        Assert.Equal(expected, Create(() => new(ReplyIntent.Callback, 98, ReviewAction.Callback, "Fixture", "2027-01-12")).Classify(reply));
        Assert.Equal(expected, Create(() => new(ReplyIntent.Callback, 98, ReviewAction.VerifyOutcome, "Fixture", null)).Classify(reply));
    }

    [Fact]
    public void UncertainOrConflictingPredictionsGoToReviewAndOptOutRemainsExplicit()
    {
        var uncertain = Create(() => new(ReplyIntent.Callback, 36, ReviewAction.Callback, "Fixture", null));
        var conflicting = Create(() => new(ReplyIntent.Reschedule, 95, ReviewAction.Reschedule, "Fixture", null));
        var accepted = Create(() => new(ReplyIntent.Callback, 94, ReviewAction.Callback, "Validated fixture", null));
        Assert.Equal(ReplyIntent.Ambiguous, uncertain.Classify("Call back").Intent);
        Assert.Equal(ReviewAction.Escalate, conflicting.Classify("Call back").SuggestedAction);
        Assert.Equal(ReplyIntent.OptOut, conflicting.Classify("Stop messaging me").Intent);
        var valid = accepted.Classify("Could someone phone the number above");
        Assert.Equal("Validated fixture", valid.Explanation);
        Assert.True(valid.RequiresReview);
    }

    [Theory]
    [InlineData("plz reschdule", ReplyIntent.Unrecognized)]
    [InlineData("कृपया फिर से समय बताएं", ReplyIntent.Unrecognized)]
    [InlineData("予約を変更したいです", ReplyIntent.Unrecognized)]
    [InlineData("Please call me back or move my appointment.", ReplyIntent.Ambiguous)]
    public void NoisyAndUnsupportedRepliesAlwaysRouteToStaff(string text, ReplyIntent expected)
    {
        var result = new ValidatedReplyClassifier(new BaselineClassifier(), []).Classify(text);
        Assert.Equal(expected, result.Intent);
        Assert.Equal(ReviewAction.Escalate, result.SuggestedAction);
        Assert.True(result.RequiresReview);
    }

    private static ValidatedReplyClassifier Create(Func<Classification?> prediction) =>
        new(new BaselineClassifier(), [new FakeProvider(prediction)]);

    private sealed class FakeProvider(Func<Classification?> prediction) : IOptionalReplyProvider
    {
        public Classification? Predict(string text) => prediction();
    }
}
