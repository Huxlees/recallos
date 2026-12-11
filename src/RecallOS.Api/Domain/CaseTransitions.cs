namespace RecallOS.Api.Domain;

public static class CaseTransitions
{
    public static bool IsTerminal(CaseState state) => state is CaseState.Closed or CaseState.Cancelled;

    public static bool CanMove(CaseState from, CaseState to)
    {
        if (IsTerminal(from))
            return false;
        if (from == to)
            return true;

        return to switch
        {
            CaseState.NeedsReview or CaseState.Scheduled or CaseState.Escalated or CaseState.Closed or CaseState.Cancelled => true,
            CaseState.Pending => from is CaseState.ReadyForContact or CaseState.AwaitingResponse,
            CaseState.ReadyForContact => from is CaseState.Pending or CaseState.AwaitingResponse,
            CaseState.AwaitingResponse => from is CaseState.Pending or CaseState.ReadyForContact,
            _ => false
        };
    }
}
