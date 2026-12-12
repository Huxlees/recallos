import { useState } from "react";
import { Activity as ActivityIcon, ArrowUpRight, CalendarClock, CircleCheck, Clock3, Inbox, ListChecks, Plus, Radio, TriangleAlert } from "lucide-react";
import { categories, date, label, searchPath, useLoad, type Activity, type CaseRow, type Report, type Session, type Staff } from "./api";
import { Badge, Empty, Field, Form, Heading, LinkButton, Load, Panel, Select, Table, TextLink, value } from "./ui";

type DashboardData = { report: Report; attention: CaseRow[]; activity: Activity[] };

export function Dashboard({ staff }: { staff: Session }) {
  const dashboard = useLoad<DashboardData>("/api/dashboard");
  const canOpenCases = staff.clinicRole !== "Read-only Analyst";
  return <>
    <Heading title="Command center" description="Monitor follow-ups, patient responses, and cases that need attention."
      actions={staff.canCoordinate && <LinkButton href="#/cases/new" primary><Plus size={17} /> New follow-up</LinkButton>} />
    <Load result={dashboard}>{({ report, attention, activity }) => <>
      <div className="metrics">
        <Insight title="Active follow-ups" count={report.active} detail={`${report.dueSoon} due in the next 24 hours`} icon={<ListChecks size={20} />} tone="mint" href={canOpenCases ? "#/cases" : undefined} />
        <Insight title="Overdue follow-ups" count={report.overdue} detail="Cases past their due time" icon={<Clock3 size={20} />} tone="peach" href={canOpenCases ? "#/cases?overdue=true" : undefined} />
        <Insight title="Replies to review" count={report.pendingReview} detail="Awaiting staff review" icon={<Inbox size={20} />} tone="lavender" href={staff.canCoordinate ? "#/inbox" : undefined} />
        <Insight title="Verified completions" count={report.verified} detail={cohortDetail(report)} icon={<CircleCheck size={20} />} tone="mint" href="#/analytics" />
      </div>
      <div className={canOpenCases ? "dashboard-middle" : undefined}>
        <Panel title="Recovery activity" description="Contact attempts and verified completions over the last 7 days"
          action={<span className="window-tag"><CalendarClock size={15} /> Last 7 days</span>}>
          <ActivityChart trend={report.trend} />
        </Panel>
        {canOpenCases && <Panel title="Operational queues" description="Work awaiting the clinic team">
          <div className="queue-links">
            <QueueLink title="Overdue follow-ups" description="Past due and still open" count={report.overdue} href="#/cases?overdue=true" icon={<Clock3 size={19} />} tone="peach" />
            {staff.canCoordinate && <QueueLink title="Response inbox" description="Incoming replies to review" count={report.pendingReview} href="#/inbox" icon={<Inbox size={19} />} tone="lavender" />}
            {staff.canCoordinate && <QueueLink title="Open escalations" description="Exceptions assigned for review" count={report.escalations} href="#/escalations" icon={<TriangleAlert size={18} />} tone="peach" />}
            <QueueLink title="Due in the next 24 hours" description="Upcoming follow-up deadlines" count={report.dueSoon} href="#/cases?dueSoon=true" icon={<CalendarClock size={19} />} tone="mint" />
          </div>
        </Panel>}
      </div>
      {staff.clinicRole !== "Read-only Analyst" && <div className="dashboard-bottom">
        <Panel title="Needs attention" description="Open cases ranked by priority and due date" action={<TextLink href="#/cases">View work queue</TextLink>}>
          <CaseTable rows={attention} staff={staff} />
        </Panel>
        {staff.canCoordinate && <Panel title="Recent activity" description="Latest events recorded by RecallOS">
          {activity.length ? <ul className="activity-list">{activity.map((event, index) => <li key={`${event.at}-${index}`}>
            <span className="activity-dot"><ActivityIcon size={14} /></span><div>{event.caseId
              ? <a className="record-title" href={`#/cases/${event.caseId}`}>{event.action}</a> : <strong>{event.action}</strong>}
              <small>{event.actor} · {date(event.at, staff.timeZone, true)}</small></div>
          </li>)}</ul> : <Empty text="No activity has been recorded." />}
        </Panel>}
      </div>}
    </>}</Load>
  </>;
}

function Insight({ title, count, detail, icon, tone, href }: {
  title: string; count: number; detail: string; icon: React.ReactNode; tone: string; href?: string;
}) {
  const body = <>
    <div className="metric-top"><span className={`section-icon ${tone}`}>{icon}</span>{href && <ArrowUpRight size={16} />}</div>
    <p>{title}</p><strong>{count.toLocaleString()}</strong><small>{detail}</small>
  </>;
  return href ? <a className="metric-card" href={href}>{body}</a> : <div className="metric-card">{body}</div>;
}

function QueueLink({ title, description, count, href, icon, tone }: {
  title: string; description: string; count: number; href: string; icon: React.ReactNode; tone: string;
}) {
  return <a className="queue-link" href={href}><span className={`section-icon ${tone}`}>{icon}</span>
    <span><strong>{title}</strong><small>{description}</small></span><b>{count}</b><ArrowUpRight size={15} />
  </a>;
}

export function ActivityChart({ trend }: { trend: Report["trend"] }) {
  const highest = Math.max(4, ...trend.flatMap(day => [day.attempts, day.verified]));
  const ceiling = Math.ceil(highest / 4) * 4;
  return <div className="chart">
    <div className="chart-legend"><span><i /> Attempts</span><span><i /> Verified completions</span></div>
    <div className="chart-grid">
      <div className="chart-scale">{[4, 3, 2, 1, 0].map(level => <span key={level}>{ceiling * level / 4}</span>)}</div>
      <div className="chart-plot">
        {trend.map((day, index) => <div className="chart-day" key={`${day.day}-${index}`} title={`${day.day}: ${day.attempts} attempts, ${day.verified} verified`}>
          <div className="chart-bars" role="img" aria-label={`${day.day}, ${day.attempts} attempts and ${day.verified} verified`}>
            <span style={{ height: `${100 * day.attempts / ceiling}%` }} /><span style={{ height: `${100 * day.verified / ceiling}%` }} />
          </div><small>{day.day}</small>
        </div>)}
      </div>
    </div>
  </div>;
}

export function CaseTable({ rows, staff }: { rows: CaseRow[]; staff: Session }) {
  if (!rows.length) return <Empty text="No follow-ups match this view." />;
  return <Table headers={["Patient / follow-up", "Priority", "Status", "Due date"]}>{rows.map(row => <tr key={row.id}>
    <td><a className="record-title" href={`#/cases/${row.id}`}>{row.patient}</a><small>{row.title} · {row.externalId}</small></td>
    <td><Badge value={row.priority} /></td><td><Badge value={row.paused ? "Paused" : row.state} /></td>
    <td className={row.dueAt < Date.now() && !["Closed", "Cancelled"].includes(row.state) ? "overdue" : ""}>{date(row.dueAt, staff.timeZone)}</td>
  </tr>)}</Table>;
}

function cohortDetail(report: Report) {
  return report.overdueCohort === 0 ? "No cases in the overdue cohort"
    : `${report.recoveredOverdue} of ${report.overdueCohort} overdue cases recovered (${report.recoveryRate}%)`;
}

export function Analytics({ staff }: { staff: Session }) {
  const [filter, setFilter] = useState<Record<string, string>>({});
  const team = useLoad<Staff[]>(staff.clinicRole === "Read-only Analyst" ? null : "/api/staff");
  const report = useLoad<Report>(searchPath("/api/analytics", filter));
  return <><Heading title="Analytics" description="Measure progress from outreach to a verified outcome."
    actions={staff.canAdmin && <LinkButton href={searchPath("/api/analytics/export", filter)}>Export report <ArrowUpRight size={17} /></LinkButton>} />
    <Panel title="Report filters" description="Dates filter when cases were created, in your browser timezone.">
      <div className="padded"><Form submit="Apply filters" onSubmit={async data => {
        const from = value(data, "from");
        const to = value(data, "to");
        setFilter({ from: from ? new Date(`${from}T00:00:00`).toISOString() : "", to: to ? new Date(`${to}T23:59:59.999`).toISOString() : "",
          category: value(data, "category"), staff: value(data, "owner") });
      }}><div className="field-grid"><Field title="From date"><input type="date" name="from" /></Field><Field title="To date"><input type="date" name="to" /></Field>
        <Field title="Category"><Select name="category" values={categories} blank="All categories" /></Field>
        {team.data && <Field title="Owner"><select name="owner"><option value="">All owners</option>{team.data.map(member => <option key={member.id} value={member.id}>{member.displayName}</option>)}</select></Field>}
      </div></Form></div>
    </Panel>
    <Load result={report}>{data => <>
      <div className="metrics"><Insight title="Total follow-ups" count={data.total} detail="Cases matching the report filters" icon={<ListChecks size={20} />} tone="mint" />
        <Insight title="Active follow-ups" count={data.active} detail="Open cases matching the report filters" icon={<Radio size={20} />} tone="lavender" />
        <Insight title="Open escalations" count={data.escalations} detail="Tasks requiring review" icon={<TriangleAlert size={20} />} tone="peach" />
        <Insight title="Verified completions" count={data.verified} detail={cohortDetail(data)} icon={<CircleCheck size={20} />} tone="mint" /></div>
      <div className="dashboard-middle"><Panel title="Recovery activity" description="Activity for the filtered cases during the last 7 days (UTC)"><ActivityChart trend={data.trend} /></Panel>
        <Panel title="Recovery funnel"><Table headers={["Stage", "Count"]}>{data.funnel.map(metric => <tr key={metric.label}><td>{metric.label}</td><td>{metric.count}</td></tr>)}</Table></Panel></div>
      <div className="two-columns"><Panel title="Verified outcomes">{data.outcomes.length
        ? <Table headers={["Outcome", "Count"]}>{data.outcomes.map(metric => <tr key={metric.label}><td>{label(metric.label)}</td><td>{metric.count}</td></tr>)}</Table>
        : <Empty text="No outcomes have been verified." />}</Panel>
        <Panel title="Open work by owner">{data.workload.length
          ? <Table headers={["Owner", "Active cases"]}>{data.workload.map(metric => <tr key={metric.label}><td>{metric.label}</td><td>{metric.count}</td></tr>)}</Table>
          : <Empty text="No open cases match these filters." />}</Panel></div>
    </>}</Load></>;
}
