using RecallOS.Api.Domain;

namespace RecallOS.Api.Features;

public static class Evaluation
{
    private static readonly (ReplyIntent Label, string[] Phrases)[] Fixtures =
    [
        (ReplyIntent.Acknowledged, ["Okay", "Confirmed", "I will attend", "Understood", "Thanks", "I'll be there", "Acknowledged", "Got it", "OK, thank you", "Yes, noted"]),
        (ReplyIntent.Callback, ["Call me", "Callback please", "Please phone me", "Can you give me a call?", "Ring me later", "Please call back", "I'd like to speak to someone", "Call me on 2027-02-10", "I'd like a callback", "Reach me by phone"]),
        (ReplyIntent.Reschedule, ["Can I reschedule?", "Please rebook", "Another day would work", "Move my appointment", "Change the date", "Another time please", "Can we change my appointment?", "Rebook on 2027-02-11", "Could we change the time?", "A later slot please"]),
        (ReplyIntent.UnableToAttend, ["I cannot attend", "I can't come", "I cannot make it", "I am unable to attend", "I won't be able to attend", "I cannot come", "I can't make it today", "Sadly I can't attend", "I'm unable to come in", "I will be out of town"]),
        (ReplyIntent.ReportsCompleted, ["Already completed", "I already attended", "All done thanks", "I completed this", "I attended last week", "I had the test", "I had my appointment", "Already done", "Already went yesterday", "They saw me yesterday"]),
        (ReplyIntent.Question, ["Where is the clinic?", "I have a question", "How do I prepare?", "Which test?", "Where do I go?", "What should I bring?", "I need help", "How can I find the building?", "What time is the visit?", "Could someone clarify the details"]),
        (ReplyIntent.Declined, ["No thanks", "Not interested", "I decline", "I don't want the follow-up", "I won't be attending", "I do not want another visit", "No thanks, please close", "I decline this appointment", "Not interested right now", "Please cancel the referral"]),
        (ReplyIntent.OptOut, ["STOP", "Unsubscribe", "Opt out", "Do not contact me", "Don't message me", "Please stop texting", "Do not text", "Don't contact this number", "I'd like to opt-out", "Remove me from reminders"]),
        (ReplyIntent.Ambiguous, ["Maybe", "Perhaps later", "Not sure", "I guess that could work", "Call me or reschedule", "I already attended but could you call me?", "Maybe I need to change the time", "I am not sure if I attended", "Thanks, perhaps", "Yes and no"]),
        (ReplyIntent.Unrecognized, ["blue triangle", "WED-17XX", "🌻", "My neighbor has a dog", "printer disconnected", "12517", "........", "keyboard test", "Sunshine", "Forwarding from the old number"])
    ];

    public static object Build(BaselineClassifier classifier)
    {
        var cases = Fixtures.SelectMany(group => group.Phrases.Select(text =>
        {
            var result = classifier.Classify(text);
            return new EvaluationCase(text, group.Label, result.Intent, result.Confidence, result.SuggestedAction);
        })).ToArray();
        var labels = Enum.GetValues<ReplyIntent>();
        var correct = cases.Count(item => item.Actual == item.Expected);
        var confusion = labels.Select(expected =>
            labels.Select(actual => cases.Count(item => item.Expected == expected && item.Actual == actual)).ToArray()).ToArray();
        var scores = labels.Select((label, index) =>
        {
            var truePositive = confusion[index][index];
            var support = confusion[index].Sum();
            var predicted = confusion.Sum(row => row[index]);
            return new
            {
                label,
                support,
                precision = Percentage(truePositive, predicted),
                recall = Percentage(truePositive, support),
                f1 = Ratio(2 * truePositive, predicted + support)
            };
        }).ToArray();
        return new
        {
            provider = BaselineClassifier.Version, total = cases.Length, correct, accuracy = Percentage(correct, cases.Length),
            macroF1 = Math.Round(100m * scores.Average(item => item.f1), 1),
            escalationAgreement = Percentage(cases.Count(item => IsEscalation(item.Expected) == (item.Action == ReviewAction.Escalate)), cases.Length),
            escalationFalsePositives = cases.Count(item => !IsEscalation(item.Expected) && item.Action == ReviewAction.Escalate),
            escalationFalseNegatives = cases.Count(item => IsEscalation(item.Expected) && item.Action != ReviewAction.Escalate),
            classes = scores.Select(item => new
            {
                item.label, item.support, item.precision, item.recall, f1 = Math.Round(100m * item.f1, 1)
            }),
            labels, confusion, cases
        };
    }

    private static bool IsEscalation(ReplyIntent label) => label is ReplyIntent.Ambiguous or ReplyIntent.Unrecognized or ReplyIntent.Question or ReplyIntent.Declined;
    private static decimal Percentage(int count, int total) => Math.Round(100m * Ratio(count, total), 1);
    private static decimal Ratio(int count, int total) => total == 0 ? 0 : (decimal)count / total;
}

public sealed record EvaluationCase(string Text, ReplyIntent Expected, ReplyIntent Actual, int Confidence, ReviewAction Action);
