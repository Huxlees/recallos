import { useRef, useState } from "react";
import { ChevronLeft, ChevronRight, FlaskConical, Play, Plus } from "lucide-react";
import {
  actions, date, intents, label, request, searchPath, useLoad,
  type Appointment, type Attempt, type Audit, type Page, type Policy, type Reply, type Session, type Staff, type Task,
} from "./api";
import { ScheduleForm, StaffSelect } from "./Cases";
import { Badge, Button, Empty, Field, flag, Form, Heading, LinkButton, Load, Modal, Pagination, Panel, Select, Table, value } from "./ui";

export function Inbox({ staff, params }: { staff: Session; params: URLSearchParams }) {
  const [page, setPage] = useState(1);
  const [pending, setPending] = useState(false);
  const [filter, setFilter] = useState("");
  const [lowConfidence, setLowConfidence] = useState(false);
  const [mode, setMode] = useState<"simulate" | "review" | "assign" | "match" | null>(null);
  const [selected, select] = useState<Reply | null>(null);
  const [eventId, setEventId] = useState("");
  const [message, setMessage] = useState("");
  const replyId = params.get("reply") ?? undefined;
  const replies = useLoad<Page<Reply>>(searchPath("/api/replies", { id: replyId, page, pending, intent: filter, maxConfidence: lowConfidence ? 69 : undefined }));
  const staffList = useLoad<Staff[]>("/api/staff");
  const close = () => { setMode(null); replies.reload(); };
  return <><Heading title="Response inbox" description="Review administrative intent and route patient replies to staff."
    actions={staff.demoMode && <Button kind="primary" onClick={() => { setEventId(crypto.randomUUID()); setMode("simulate"); }}><FlaskConical size={17} /> Simulate reply</Button>} />
    {message && <p className="message" role="status">{message}</p>}
    <Panel><div className="filters">
      {replyId && <LinkButton href="#/inbox">Show all replies</LinkButton>}
      <select value={filter} aria-label="Filter by intent" onChange={event => { setFilter(event.target.value); setPage(1); }}><option value="">All intents</option>
        {intents.map(intent => <option key={intent} value={intent}>{label(intent)}</option>)}</select>
      <label className="checkbox"><input type="checkbox" checked={pending} onChange={event => { setPending(event.target.checked); setPage(1); }} /> Awaiting review</label>
      <label className="checkbox"><input type="checkbox" checked={lowConfidence} onChange={event => { setLowConfidence(event.target.checked); setPage(1); }} /> Low confidence</label>
    </div><Load result={replies}>{data => <>{data.items.length ? <Table headers={["Reply", "Classifier suggestion", "Owner", "Review"]}>{data.items.map(item => <tr key={item.id}>
      <td><strong>{item.body}</strong><small>{date(item.receivedAt, staff.timeZone, true)} · {item.caseId ? <a href={`#/cases/${item.caseId}`}>Open case</a> : "Unmatched patient"}</small></td>
      <td><Badge value={item.intent} tone="violet" /><small>{item.confidence}% confidence · {label(item.suggestedAction)}</small></td>
      <td>{item.assigneeId ? staffList.data?.find(member => member.id === item.assigneeId)?.displayName ?? "Assigned" : "Unassigned"}</td>
      <td>{item.reviewedAt ? <><Badge value="Reviewed" tone="green" /><small>{label(item.reviewedIntent ?? item.intent)} · {label(item.approvedAction ?? "Reviewed")}</small>
        <small>{item.reviewedBy} · {date(item.reviewedAt, staff.timeZone, true)}</small><small>{item.reviewNote}</small></> : <div className="small-actions">
        {item.caseId && <Button onClick={() => { select(item); setMode("review"); }}>Review</Button>}
        <Button onClick={() => { select(item); setMode("assign"); }}>Assign</Button>
        {!item.caseId && <Button onClick={() => { select(item); setMode("match"); }}>Match patient</Button>}</div>}</td>
    </tr>)}</Table> : <Empty text="No replies match this view." />}<Pagination result={data} onPage={setPage} /></>}</Load></Panel>
    {mode && <Modal title={{ simulate: "Simulate patient reply", assign: "Assign response", review: "Review response", match: "Match patient" }[mode]} onClose={() => setMode(null)}>
      {mode === "simulate" ? <Form submit="Record simulated reply" onSubmit={async form => {
        const result = await request<{ replayed: boolean; reply: Reply }>("/api/replies", "POST",
          { caseId: value(form, "case") || null, patientExternalId: value(form, "patient"), eventId: value(form, "event"), body: value(form, "body") });
        setMessage(result.replayed ? "The existing response was reused." : result.reply.caseId ? "Simulated reply recorded." : "Unmatched reply added for review.");
        close();
      }}><Field title="Follow-up ID"><input name="case" defaultValue={params.get("case") ?? ""} /></Field>
        <Field title="Patient external ID"><input name="patient" defaultValue={params.get("patient") ?? ""} /></Field>
        <Field title="Event ID"><input name="event" defaultValue={eventId} required /></Field><Field title="Patient reply"><textarea name="body" required maxLength={2000} /></Field></Form>
        : selected && (mode === "match" ? <Form submit="Link reply" onSubmit={async form => {
          await request(`/api/replies/${selected.id}/match`, "POST", { caseId: value(form, "case"), patientExternalId: value(form, "patient"), reason: value(form, "reason") });
          setMessage("Reply linked for staff review."); close();
        }}><Field title="Follow-up ID"><input name="case" required /></Field><Field title="Patient external ID"><input name="patient" required /></Field>
          <Field title="Match reason"><textarea name="reason" maxLength={300} required /></Field></Form>
          : mode === "assign" ? <Form submit="Assign response" onSubmit={async form => {
          await request(`/api/replies/${selected.id}/assign`, "POST", { staffId: value(form, "staff") }); close();
        }}><Load result={staffList}>{members => <StaffSelect staff={members.filter(member => member.enabled && member.canCoordinate)} initial={selected.assigneeId ?? ""} required />}</Load></Form>
          : <Form submit="Record review" onSubmit={async form => {
            await request(`/api/replies/${selected.id}/review`, "POST", { intent: value(form, "intent"), action: value(form, "action"), note: value(form, "note") });
            setMessage("Response review recorded."); close();
          }}><blockquote>{selected.body}</blockquote><p>{selected.explanation} {selected.explicitDate && `Date mentioned: ${selected.explicitDate}`}</p>
            <div className="field-grid"><Field title="Reviewed intent"><Select name="intent" values={intents} initial={selected.intent} /></Field>
              <Field title="Approved action"><Select name="action" values={actions} initial={selected.suggestedAction} /></Field></div>
            <Field title="Review note"><textarea name="note" required maxLength={1000} /></Field></Form>)}
    </Modal>}</>;
}

export function Recovery({ staff }: { staff: Session }) {
  const recovery = useLoad<{ status: string; lastSuccessfulCycleAt: number | null; failedCases: number; events: Audit[] }>("/api/recovery");
  const [run, setRun] = useState(false);
  const [result, setResult] = useState("");
  return <><Heading title="Recovery automation" description="Run the clinic's recovery policy and inspect recorded decisions."
    actions={<Button kind="primary" onClick={() => setRun(true)}><Play size={16} /> Run due checks</Button>} />
    {result && <p className="message" role="status">{result}</p>}
    <Load result={recovery}>{data => <>
      <Panel title="Worker status" action={<Badge value={data.status} tone={data.status === "healthy" ? "green" : "amber"} />}>
        <dl className="facts"><div><dt>Last successful automated cycle</dt>
          <dd>{data.lastSuccessfulCycleAt === null ? "No cycle recorded" : date(data.lastSuccessfulCycleAt, staff.timeZone, true)}</dd></div>
          <div><dt>Cases with retained recovery failures</dt><dd>{data.failedCases}</dd></div></dl>
      </Panel>
      <Panel title="Workflow history"><AuditTable rows={data.events} staff={staff} /></Panel>
    </>}</Load>
    {run && <Modal title="Run due checks" onClose={() => setRun(false)}><Form submit="Run recovery" onSubmit={async () => {
      const outcome = await request<{ processed: number }>("/api/recovery/run", "POST");
      setResult(`${outcome.processed} cases processed.`); setRun(false); recovery.reload();
    }}><p>Evaluate up to 100 due cases against their assigned policies.</p></Form></Modal>}
  </>;
}

type Template = { id: string; name: string; channel: string; body: string };

export function Communications({ staff }: { staff: Session }) {
  const [page, setPage] = useState(1);
  const [active, setActive] = useState<Template | null>(null);
  const [preview, setPreview] = useState("");
  const [draft, setDraft] = useState("");
  const attempts = useLoad<Page<Attempt>>(`/api/attempts?page=${page}`);
  const templates = useLoad<Template[]>("/api/templates");
  return <><Heading title="Communication center" description="Manage reminder templates and inspect local delivery attempts." />
    <Panel title="Message templates"><Load result={templates}>{items => <Table headers={["Template", "Channel", "Actions"]}>{items.map(item => <tr key={item.id}>
      <td><strong>{item.name}</strong></td><td>{label(item.channel)}</td>
      <td><Button onClick={() => { setPreview(""); setDraft(item.body); setActive(item); }}>{staff.canAdmin ? "Edit template" : "Preview template"}</Button></td></tr>)}</Table>}</Load></Panel>
    <Panel title="Delivery attempt history"><Load result={attempts}>{data => <>{data.items.length ? <Table headers={["Follow-up", "Channel", "Delivery", "Recorded"]}>
      {data.items.map(item => <tr key={item.id}><td><a className="record-title" href={`#/cases/${item.caseId}`}>Attempt {item.number}</a></td>
        <td>{label(item.channel)}</td><td><Badge value={item.delivery} /></td><td>{date(item.createdAt, staff.timeZone, true)}</td></tr>)}</Table>
      : <Empty text="There are no recorded attempts." />}<Pagination result={data} onPage={setPage} /></>}</Load></Panel>
    {active && <Modal title={staff.canAdmin ? "Edit template" : "Preview template"} onClose={() => setActive(null)}>
      <Form submit="Preview message" onSubmit={async () => {
        const message = await request<{ body: string }>(`/api/templates/${active.id}/preview`, "POST", { body: draft, caseId: null });
        setPreview(message.body);
      }}><Field title="Template body"><textarea value={draft} readOnly={!staff.canAdmin} maxLength={1000} onChange={event => setDraft(event.target.value)} /></Field>
        {preview && <blockquote>{preview}</blockquote>}</Form>
      {staff.canAdmin && <Form submit="Save template" onSubmit={async form => {
        await request(`/api/templates/${active.id}`, "PUT", { name: value(form, "name"), body: draft }); setActive(null); templates.reload();
      }}><Field title="Template name"><input name="name" defaultValue={active.name} required /></Field></Form>}
    </Modal>}</>;
}

export function Tasks({ staff, escalated }: { staff: Session; escalated?: boolean }) {
  const [page, setPage] = useState(1);
  const [open, setOpen] = useState(true);
  const [overdue, setOverdue] = useState(false);
  const [task, setTask] = useState<Task | null>(null);
  const tasks = useLoad<Page<Task>>(searchPath("/api/tasks", { page, escalated, open, overdue }));
  const team = useLoad<Staff[]>("/api/staff");
  const now = Date.now();
  return <><Heading title={escalated ? "Escalation center" : "Staff tasks"}
    description={escalated ? "Review cases that require staff intervention." : "Assign and resolve operational work."} />
    <Panel><div className="filters">
      <label className="checkbox"><input type="checkbox" checked={open} onChange={event => { setOpen(event.target.checked); setPage(1); }} /> Open only</label>
      <label className="checkbox"><input type="checkbox" checked={overdue} onChange={event => { setOverdue(event.target.checked); setPage(1); }} /> Overdue only</label>
    </div>
      <Load result={tasks}>{data => <>{data.items.length ? <Table headers={["Task", "Priority", "Owner", "Due time", "Status"]}>{data.items.map(item => <tr key={item.id}>
        <td><a href={`#/cases/${item.caseId}`} className="record-title">{item.title}</a><small>{item.reason}</small></td><td><Badge value={item.priority} /></td>
        <td>{team.data?.find(member => member.id === item.assigneeId)?.displayName ?? "Unassigned"}</td><td>{date(item.dueAt, staff.timeZone, true)}</td>
        <td>{item.resolvedAt ? <><Badge value="Resolved" tone="green" />{item.resolution && <small>{item.resolution}</small>}</>
          : <><Badge value={item.dueAt < now ? "Overdue" : "Open"} tone={item.dueAt < now ? "red" : "slate"} />
            {staff.canCoordinate && <Button onClick={() => setTask(item)}>Manage</Button>}</>}</td>
      </tr>)}</Table> : <Empty text="No tasks match your filters." />}<Pagination result={data} onPage={setPage} /></>}</Load></Panel>
    {task && <Modal title="Manage task" onClose={() => setTask(null)}><Form submit="Save task" onSubmit={async form => {
      await request(`/api/tasks/${task.id}`, "PUT", { staffId: value(form, "staff") || null,
        resolution: value(form, "resolution") || null, note: value(form, "note") || null });
      setTask(null); tasks.reload();
    }}><StaffSelect staff={team.data ?? []} initial={task.assigneeId ?? ""} />
      <Field title="Task note (optional)"><textarea name="note" maxLength={400} /></Field>
      <Field title="Resolution (optional)"><textarea name="resolution" maxLength={400} /></Field></Form></Modal>}
  </>;
}

export function Scheduling({ staff }: { staff: Session }) {
  const bookings = useLoad<Appointment[]>("/api/appointments");
  const team = useLoad<Staff[]>("/api/staff");
  const [selected, pick] = useState<Appointment | null>(null);
  const [update, setUpdate] = useState(false);
  const [week, setWeek] = useState(0);
  const close = () => { pick(null); bookings.reload(); };
  const days = calendarWeek(staff.timeZone, week);
  return <><Heading title="Scheduling" description={`Manage appointments and callbacks · ${staff.timeZone}`} />
    <Panel title="Staff calendar" description={`${days[0].label} – ${days[6].label}`}
      action={<div className="heading-actions">
        <button className="icon-button" aria-label="Previous week" onClick={() => setWeek(value => value - 1)}><ChevronLeft size={17} /></button>
        {week !== 0 && <Button onClick={() => setWeek(0)}>This week</Button>}
        <button className="icon-button" aria-label="Next week" onClick={() => setWeek(value => value + 1)}><ChevronRight size={17} /></button>
      </div>}>
      <Load result={bookings}>{items => <div className="calendar-week">
        {days.map(day => <div className="calendar-day" key={day.key}>
          <h3>{day.label}</h3>
          {items.filter(item => item.status !== "Cancelled" && calendarDate(item.startsAt, staff.timeZone) === day.key)
            .sort((left, right) => left.startsAt - right.startsAt)
            .map(item => <a className="calendar-booking" key={item.id} href={`#/cases/${item.caseId}`}>
              <strong>{new Intl.DateTimeFormat("en", { timeZone: staff.timeZone, hour: "numeric", minute: "2-digit" }).format(item.startsAt)} · {item.kind}</strong>
              <small>{team.data?.find(member => member.id === item.staffId)?.displayName ?? "Former staff"}</small>
            </a>)}
        </div>)}
      </div>}</Load>
    </Panel>
    <Panel title="Clinic bookings"><Load result={bookings}>{items => items.length ? <Table headers={["Booking", "Staff member", "Starts", "Status", "Actions"]}>
      {items.map(item => <tr key={item.id}><td><a className="record-title" href={`#/cases/${item.caseId}`}>{item.kind}</a></td>
        <td>{team.data?.find(member => member.id === item.staffId)?.displayName ?? "Former staff"}</td>
        <td>{date(item.startsAt, staff.timeZone, true)}</td><td><Badge value={item.status} /></td>
        <td>{item.status === "Scheduled" && <div className="small-actions"><Button onClick={() => { setUpdate(false); pick(item); }}>Reschedule</Button>
          <Button onClick={() => { setUpdate(true); pick(item); }}>Update status</Button></div>}</td></tr>)}</Table>
      : <Empty text="No appointments or callbacks scheduled." />}</Load></Panel>
    {selected && <Modal title={update ? "Update booking status" : "Reschedule booking"} onClose={() => pick(null)}>
      {update ? <Form submit="Update booking" onSubmit={async form => {
        await request(`/api/appointments/${selected.id}/status`, "PUT", { status: value(form, "status"), reason: value(form, "reason") }); close();
      }}><Field title="Status"><Select name="status" values={["Completed", "Cancelled"]} /></Field>
        <Field title="Reason"><input name="reason" maxLength={300} required /></Field></Form>
        : <ScheduleForm caseId={selected.caseId} staff={team.data ?? []} booking={selected} close={close} />}
    </Modal>}</>;
}

function calendarWeek(timeZone: string, offset: number) {
  const today = new Date(`${calendarDate(Date.now(), timeZone)}T12:00:00Z`);
  const weekStart = today.getUTCDate() - (today.getUTCDay() + 6) % 7 + offset * 7;
  const heading = new Intl.DateTimeFormat("en", { weekday: "short", month: "short", day: "numeric", timeZone: "UTC" });
  return Array.from({ length: 7 }, (_, index) => {
    const day = new Date(today);
    day.setUTCDate(weekStart + index);
    return { key: day.toISOString().slice(0, 10), label: heading.format(day) };
  });
}

function calendarDate(instant: number, timeZone: string) {
  const parts = new Intl.DateTimeFormat("en", { timeZone, year: "numeric", month: "2-digit", day: "2-digit" }).formatToParts(instant);
  return ["year", "month", "day"].map(part => parts.find(item => item.type === part)?.value).join("-");
}

type PolicyPreview = { eligiblePending: number; eligibleContact: number; escalated: number; firstAction: string; retryWindowMinutes: number };

export function Policies({ staff }: { staff: Session }) {
  const policies = useLoad<Policy[]>("/api/policies");
  const [form, setForm] = useState(false);
  const draftRevision = useRef(0);
  const [reviewed, setReviewed] = useState<{
    draft: Omit<Policy, "id" | "active" | "version">;
    preview: PolicyPreview;
  }>();
  const invalidateReview = () => { draftRevision.current++; setReviewed(undefined); };
  return <><Heading title="Workflow policies" description="Configure case eligibility, approvals, retries, and escalation."
    actions={staff.canAdmin && <Button kind="primary" onClick={() => { invalidateReview(); setForm(true); }}><Plus size={16} /> New policy version</Button>} />
    <Panel title="Policy versions"><Load result={policies}>{items => <Table headers={["Policy", "Initial contact", "Retries", "Status"]}>{items.map(item => <tr key={item.id}>
      <td><strong>{item.name}</strong><small>Version {item.version}</small></td><td>{item.requireApproval ? "Staff approval" : "Simulated dispatch"}<small>{item.leadMinutes} minutes before due</small></td>
      <td>{item.maxAttempts} attempts · {item.retryMinutes} min base wait</td><td><Badge value={item.active ? "Active" : "Retained"} tone={item.active ? "green" : "slate"} /></td>
    </tr>)}</Table>}</Load></Panel>
    {form && <Modal title="New policy version" onClose={() => { invalidateReview(); setForm(false); }}>
      <div onChange={invalidateReview}><Form submit="Preview policy" onSubmit={async values => {
        const revision = draftRevision.current;
        const current = { name: value(values, "name"), leadMinutes: Number(value(values, "lead")), retryMinutes: Number(value(values, "retry")),
          maxAttempts: Number(value(values, "max")), requireApproval: flag(values, "approve"), escalateOnFailure: flag(values, "escalate") };
        const preview = await request<PolicyPreview>("/api/policies/preview", "POST", current);
        if (revision === draftRevision.current) setReviewed({ draft: current, preview });
      }}><Field title="Policy name"><input name="name" required /></Field><div className="field-grid">
        <Field title="Lead time (minutes)"><input type="number" name="lead" min={0} max={10080} defaultValue={0} required /></Field>
        <Field title="Retry interval (minutes)"><input type="number" name="retry" min={1} max={10080} defaultValue={1440} required /></Field>
      </div><Field title="Maximum attempts"><input type="number" name="max" min={1} max={10} defaultValue={3} required /></Field>
        <label className="checkbox"><input type="checkbox" name="approve" defaultChecked /> Require staff approval</label>
        <label className="checkbox"><input type="checkbox" name="escalate" defaultChecked /> Escalate failed final attempts</label>
      </Form></div>
      {reviewed && <Form submit="Activate previewed policy" onSubmit={async () => { await request("/api/policies", "POST", reviewed.draft); setForm(false); policies.reload(); }}>
        <p className="message">{reviewed.preview.eligiblePending} pending cases would enter the time window. For {reviewed.preview.eligibleContact}, the first action would be to {reviewed.preview.firstAction.toLowerCase()}.
          {" "}{reviewed.preview.escalated} would escalate. The retry window spans {reviewed.preview.retryWindowMinutes} minutes. Existing cases retain their policy version.</p>
      </Form>}
    </Modal>}</>;
}

export function AuditTable({ rows, staff, showTrace = false }: { rows: Audit[]; staff: Session; showTrace?: boolean }) {
  const headers = ["Event", "Actor", "Reason", showTrace ? "Recorded (UTC)" : "Recorded"];
  if (showTrace) headers.push("Target", "Correlation ID");
  return rows.length ? <Table headers={headers}>{rows.map(event => <tr key={event.id}>
    <td>{event.caseId ? <a className="record-title" href={`#/cases/${event.caseId}`}>{event.action}</a> : <strong>{event.action}</strong>}
      {event.fromState && <small>{label(event.fromState)} → {label(event.toState ?? "")}</small>}</td>
    <td>{event.actor}</td><td>{event.reason}</td><td>{showTrace ? new Date(event.at).toISOString() : date(event.at, staff.timeZone, true)}</td>
    {showTrace && <><td>{event.target}</td><td>{event.correlationId}</td></>}</tr>)}</Table> : <Empty text="No matching events have been recorded." />;
}
