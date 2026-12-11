using RecallOS.Api.Domain;

namespace RecallOS.Tests;

public sealed class CaseTransitionTests
{
    [Theory]
    [InlineData(CaseState.Pending, new[] { CaseState.Pending, CaseState.ReadyForContact, CaseState.AwaitingResponse, CaseState.NeedsReview, CaseState.Scheduled, CaseState.Escalated, CaseState.Closed, CaseState.Cancelled })]
    [InlineData(CaseState.ReadyForContact, new[] { CaseState.Pending, CaseState.ReadyForContact, CaseState.AwaitingResponse, CaseState.NeedsReview, CaseState.Scheduled, CaseState.Escalated, CaseState.Closed, CaseState.Cancelled })]
    [InlineData(CaseState.AwaitingResponse, new[] { CaseState.Pending, CaseState.ReadyForContact, CaseState.AwaitingResponse, CaseState.NeedsReview, CaseState.Scheduled, CaseState.Escalated, CaseState.Closed, CaseState.Cancelled })]
    [InlineData(CaseState.NeedsReview, new[] { CaseState.NeedsReview, CaseState.Scheduled, CaseState.Escalated, CaseState.Closed, CaseState.Cancelled })]
    [InlineData(CaseState.Scheduled, new[] { CaseState.NeedsReview, CaseState.Scheduled, CaseState.Escalated, CaseState.Closed, CaseState.Cancelled })]
    [InlineData(CaseState.Escalated, new[] { CaseState.NeedsReview, CaseState.Scheduled, CaseState.Escalated, CaseState.Closed, CaseState.Cancelled })]
    [InlineData(CaseState.Closed, new CaseState[0])]
    [InlineData(CaseState.Cancelled, new CaseState[0])]
    public void TransitionMatrixAllowsOnlySupportedDestinations(CaseState from, CaseState[] expected)
    {
        Assert.Equal(expected, Enum.GetValues<CaseState>().Where(to => CaseTransitions.CanMove(from, to)));
    }
}
