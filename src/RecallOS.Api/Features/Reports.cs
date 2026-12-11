using Microsoft.EntityFrameworkCore;
using RecallOS.Api.Data;
using RecallOS.Api.Domain;

namespace RecallOS.Api.Features;

public static class Reports
{
    public static async Task<OperationalReport> Build(RecallDb db, TimeProvider clock, DateTimeOffset? from, DateTimeOffset? to,
        FollowUpCategory? category, string? staff, CancellationToken token)
    {
        if (from > to)
            throw new DomainError("The start of the reporting window must precede its end.");
        var now = Rules.Now(clock);
        var today = clock.GetUtcNow().UtcDateTime.Date;
        var query = db.FollowUps.AsNoTracking().AsQueryable();
        if (from is { } start)
            query = query.Where(item => item.CreatedAt >= start.ToUnixTimeMilliseconds());
        if (to is { } end)
            query = query.Where(item => item.CreatedAt <= end.ToUnixTimeMilliseconds());
        if (category is not null)
            query = query.Where(item => item.Category == category);
        if (!string.IsNullOrEmpty(staff))
            query = query.Where(item => item.AssigneeId == staff);

        var ids = query.Select(item => item.Id);
        var cases = await query.Select(item => new
        { item.Id, item.State, item.DueAt, item.UpdatedAt, item.Paused, item.AssigneeId }).ToListAsync(token);
        var attempts = await db.Attempts.AsNoTracking().Where(item => ids.Contains(item.CaseId))
            .Select(item => new { item.CaseId, item.Delivery, item.CreatedAt }).ToListAsync(token);
        var replies = await db.Replies.AsNoTracking().Where(item => item.CaseId.HasValue && ids.Contains(item.CaseId.Value))
            .Select(item => new { item.CaseId, item.ReviewedAt }).ToListAsync(token);
        var unmatched = from is null && to is null && category is null && string.IsNullOrEmpty(staff)
            ? await db.Replies.CountAsync(item => item.CaseId == null && item.ReviewedAt == null, token) : 0;
        var outcomes = await db.Outcomes.AsNoTracking().Where(item => ids.Contains(item.CaseId))
            .Select(item => new { item.Kind, item.VerifiedAt, item.CaseId }).ToListAsync(token);
        var bookings = await db.Appointments.AsNoTracking().Where(item => ids.Contains(item.CaseId))
            .Select(item => new { item.CaseId, item.Status, item.Kind }).ToListAsync(token);
        var tasks = await db.Tasks.AsNoTracking().Where(item => ids.Contains(item.CaseId))
            .Select(item => new { item.Escalated, item.ResolvedAt }).ToListAsync(token);
        var names = await db.Users.AsNoTracking().Select(item => new { item.Id, item.DisplayName })
            .ToDictionaryAsync(item => item.Id, item => item.DisplayName, token);
        var active = cases.Where(item => item.State is not (CaseState.Closed or CaseState.Cancelled)).ToArray();
        var verified = outcomes.Where(item => item.Kind is OutcomeKind.FollowUpCompleted or OutcomeKind.CallbackCompleted).ToArray();
        var overdueDates = cases.Where(item => item.DueAt < now).ToDictionary(item => item.Id, item => item.DueAt);
        var recovered = verified.Count(item => overdueDates.TryGetValue(item.CaseId, out var due) && item.VerifiedAt >= due);
        var rate = overdueDates.Count == 0 ? 0 : Math.Round(100m * recovered / overdueDates.Count, 1);
        var byReply = replies.Select(item => item.CaseId).ToHashSet();

        return new OperationalReport(
            cases.Count, active.Length, active.Count(item => item.DueAt < now),
            active.Count(item => item.DueAt >= now && item.DueAt < now + Rules.Minutes(1440)),
            replies.Count(item => item.ReviewedAt is null) + unmatched, tasks.Count(item => item.Escalated && item.ResolvedAt is null),
            verified.Length, rate,
            [new("Contact attempts", attempts.Count),
             new("Simulated deliveries", attempts.Count(item => item.Delivery == DeliveryStatus.SimulatedDelivered)),
             new("Replies received", replies.Count),
             new("Contacted cases without reply", attempts.Select(item => item.CaseId).Distinct().Count(id => !byReply.Contains(id))),
             new("Escalations recorded", tasks.Count(item => item.Escalated)),
             new("Callbacks booked", bookings.Count(item => item.Kind == AppointmentKind.Callback && item.Status != AppointmentStatus.Cancelled)),
             new("Active bookings", bookings.Count(item => item.Status == AppointmentStatus.Scheduled)),
             new("Verified completions", verified.Length),
             new("Unable to contact", outcomes.Count(item => item.Kind == OutcomeKind.Unreachable))],
            outcomes.GroupBy(item => item.Kind).OrderBy(group => group.Key)
                .Select(group => new Metric(group.Key.ToString(), group.Count())).ToArray(),
            active.GroupBy(item => item.AssigneeId).Select(group => new Metric(group.Key is not null && names.TryGetValue(group.Key, out var name)
                ? name : "Unassigned", group.Count())).OrderByDescending(item => item.Count).ToArray(),
            Enumerable.Range(0, 7).Select(offset => today.AddDays(offset - 6)).Select(day =>
            {
                var start = new DateTimeOffset(day).ToUnixTimeMilliseconds();
                var end = start + Rules.Minutes(1440);
                return new TrendPoint(day.ToString("ddd"), attempts.Count(item => item.CreatedAt >= start && item.CreatedAt < end),
                    verified.Count(item => item.VerifiedAt >= start && item.VerifiedAt < end));
            }).ToArray());
    }
}

public sealed record Metric(string Label, int Count);
public sealed record TrendPoint(string Day, int Attempts, int Verified);
public sealed record OperationalReport(int Total, int Active, int Overdue, int DueSoon, int PendingReview, int Escalations,
    int Verified, decimal RecoveryRate, Metric[] Funnel, Metric[] Outcomes, Metric[] Workload, TrendPoint[] Trend);
