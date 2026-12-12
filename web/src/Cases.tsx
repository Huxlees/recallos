import { useState } from "react";
import { Check, ClipboardCheck, MailCheck, MessageSquareText, Plus, Search } from "lucide-react";
import {
  categories, channels, date, isoLocal, label, localInstant, outcomeKinds, priorities, request, searchPath, states, useLoad,
  type Appointment, type Attempt, type Audit, type CaseRow, type Page, type Patient, type Policy, type Reply, type Session, type Staff, type Task,
} from "./api";
import { CaseTable } from "./Dashboard";
import { Badge, Button, Empty, Field, flag, Form, Heading, LinkButton, Load, Modal, Pagination, Panel, Select, Table, value } from "./ui";

export function Patients({ staff }: { staff: Session }) {
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [create, setCreate] = useState(false);
  const patients = useLoad<Page<Patient>>(searchPath("/api/patients", { q: search, page }));
  return <><Heading title="Patients" description="Manage patient records, contact preferences, and follow-up history."
    actions={staff.canCoordinate && <Button kind="primary" onClick={() => setCreate(true)}><Plus size={17} /> New patient</Button>} />
    <Panel><div className="filters"><SearchField value={search} onChange={text => { setSearch(text); setPage(1); }} placeholder="Search patients" /></div>
      <Load result={patients}>{result => <>{result.items.length ? <Table headers={["Patient", "Contact", "Preferred channel", "Consent"]}>
        {result.items.map(item => <tr key={item.id}><td><a className="record-title" href={`#/patients/${item.id}`}>{item.name}</a><small>{item.externalId}</small></td>
          <td>{item.email || item.phone || "—"}</td><td>{label(item.preferredChannel)}</td>
          <td><Badge value={item.consent ? "Granted" : "On hold"} tone={item.consent ? "green" : "amber"} /></td></tr>)}</Table>
        : <Empty text="No patients match your search." />}<Pagination result={result} onPage={setPage} /></>}</Load></Panel>
    {create && <Modal title="New patient" onClose={() => setCreate(false)}><PatientForm done={patient => { setCreate(false); location.hash = `/patients/${patient.id}`; }} /></Modal>}
  </>;
}

export function PatientProfile({ staff, id }: { staff: Session; id: string }) {
  const [edit, setEdit] = useState(false);
  const profile = useLoad<{ patient: Patient; cases: Pick<CaseRow, "id" | "title" | "dueAt" | "state" | "priority">[];
    timeline: Pick<Audit, "id" | "caseId" | "action" | "actor" | "at" | "reason">[] }>(`/api/patients/${id}`);
  return <Load result={profile}>{({ patient, cases, timeline }) => <>
    <Heading title={patient.name} description={patient.externalId} back="#/patients" actions={staff.canCoordinate && <>
      <Button onClick={() => setEdit(true)}>Edit patient</Button><LinkButton href={`#/cases/new?patient=${patient.id}`} primary><Plus size={17} /> New follow-up</LinkButton>
    </>} />
    <Panel title="Patient details"><dl className="facts">
      <div><dt>Email</dt><dd>{patient.email || "—"}</dd></div><div><dt>Phone</dt><dd>{patient.phone || "—"}</dd></div>
      <div><dt>Preferred channel</dt><dd>{label(patient.preferredChannel)}</dd></div><div><dt>Consent</dt><dd><Badge value={patient.consent ? "Granted" : "On hold"} tone={patient.consent ? "green" : "amber"} /></dd></div></dl></Panel>
    <Panel title="Follow-up history">{cases.length ? <Table headers={["Follow-up", "Priority", "Status", "Due"]}>{cases.map(item => <tr key={item.id}>
      <td><a className="record-title" href={`#/cases/${item.id}`}>{item.title}</a></td><td><Badge value={item.priority} /></td><td><Badge value={item.state} /></td><td>{date(item.dueAt, staff.timeZone)}</td>
    </tr>)}</Table> : <Empty text="No follow-ups have been recorded for this patient." />}</Panel>
    <Panel title="Patient timeline">{timeline.length ? <Table headers={["Event", "Recorded by", "Time"]}>{timeline.map(event => <tr key={event.id}>
      <td>{event.caseId ? <a className="record-title" href={`#/cases/${event.caseId}`}>{event.action}</a> : <strong>{event.action}</strong>}<small>{event.reason}</small></td>
      <td>{event.actor}</td><td>{date(event.at, staff.timeZone, true)}</td>
    </tr>)}</Table> : <Empty text="No patient activity recorded." />}</Panel>
    {edit && <Modal title="Edit patient" onClose={() => setEdit(false)}><PatientForm patient={patient} done={() => { setEdit(false); profile.reload(); }} /></Modal>}
  </>}</Load>;
}

function PatientForm({ patient, done }: { patient?: Patient; done: (saved: Patient) => void }) {
  return <Form submit={patient ? "Save changes" : "Create patient"} onSubmit={async data => done(await request<Patient>(patient ? `/api/patients/${patient.id}` : "/api/patients",
    patient ? "PUT" : "POST", { name: value(data, "name"), externalId: value(data, "externalId"), email: value(data, "email"),
      phone: value(data, "phone"), preferredChannel: value(data, "channel"), consent: flag(data, "consent") }))}>
    <Field title="Patient name"><input name="name" required maxLength={120} defaultValue={patient?.name} /></Field>
    <Field title="External ID"><input name="externalId" required maxLength={80} defaultValue={patient?.externalId} /></Field>
    <div className="field-grid"><Field title="Email"><input name="email" type="email" defaultValue={patient?.email} /></Field>
      <Field title="Phone"><input name="phone" type="tel" placeholder="+12025550199" defaultValue={patient?.phone} /></Field></div>
    <Field title="Preferred channel"><Select name="channel" values={channels} initial={patient?.preferredChannel} /></Field>
    <label className="checkbox"><input type="checkbox" name="consent" defaultChecked={patient?.consent} /> Contact consent granted</label>
  </Form>;
}

export function WorkQueue({ staff, params }: { staff: Session; params: URLSearchParams }) {
  const [q, setQuery] = useState("");
  const [status, setStatus] = useState("");
  const [overdue, setOverdue] = useState(params.get("overdue") === "true");
  const [dueSoon, setDueSoon] = useState(params.get("dueSoon") === "true");
  const [page, setPage] = useState(1);
  const result = useLoad<Page<CaseRow>>(searchPath("/api/cases", { q, page, overdue, dueSoon, state: status }));
  return <><Heading title="Follow-up work queue" description="Find, assign, and track follow-up cases."
    actions={staff.canCoordinate && <LinkButton href="#/cases/new" primary><Plus size={17} /> New follow-up</LinkButton>} />
    <Panel><div className="filters"><SearchField value={q} onChange={text => { setQuery(text); setPage(1); }} placeholder="Search by patient or follow-up" />
      <select value={status} aria-label="Case status" onChange={event => { setStatus(event.target.value); setPage(1); }}><option value="">All statuses</option>
        {states.map(state => <option key={state} value={state}>{label(state)}</option>)}</select>
      <label className="checkbox"><input type="checkbox" checked={overdue} onChange={event => { setOverdue(event.target.checked); setDueSoon(false); setPage(1); }} /> Overdue only</label>
      <label className="checkbox"><input type="checkbox" checked={dueSoon} onChange={event => { setDueSoon(event.target.checked); setOverdue(false); setPage(1); }} /> Due in 24 hours</label></div>
      <Load result={result}>{data => <><CaseTable rows={data.items} staff={staff} /><Pagination result={data} onPage={setPage} /></>}</Load>
    </Panel></>;
}

type CaseDetailsData = {
  followUp: Omit<CaseRow, "patient" | "externalId"> & { patient: Patient; policy: Policy; version: number };
  attempts: Attempt[]; replies: Reply[]; appointments: Appointment[]; tasks: Task[]; audit: Audit[];
  notes: { id: string; author: string; body: string; createdAt: number }[];
  outcome: { kind: string; source: string; evidence: string; verifiedBy: string; verifiedAt: number } | null;
};

export function CaseFormPage({ patientId }: { patientId?: string }) {
  return <><Heading title="New follow-up" description="Create a follow-up and set an owner and due time." back="#/cases" />
    <Panel title="Follow-up details"><div className="padded"><FollowUpForm patientId={patientId} done={id => { location.hash = `/cases/${id}`; }} /></div></Panel></>;
}

function FollowUpForm({ current, patientId, done }: { current?: CaseDetailsData["followUp"]; patientId?: string; done: (id: string) => void }) {
  const [search, setSearch] = useState("");
  const [selectedPatient, setSelectedPatient] = useState(patientId ?? "");
  const person = useLoad<{ patient: Patient }>(patientId ? `/api/patients/${patientId}` : null);
  const patients = useLoad<Page<Patient>>(current ? null : searchPath("/api/patients", { q: search }));
  const staff = useLoad<Staff[]>("/api/staff");
  const chosen = current?.patient ?? person.data?.patient;
  const patientOptions = patients.data?.items.filter(item => item.id !== chosen?.id) ?? [];
  const hasSelection = selectedPatient === chosen?.id || patientOptions.some(item => item.id === selectedPatient);
  return <Form submit={current ? "Save changes" : "Create follow-up"} disabled={!current && !hasSelection} onSubmit={async data => {
    const result = await request<{ id: string }>(current ? `/api/cases/${current.id}` : "/api/cases", current ? "PUT" : "POST",
      { patientId: current?.patientId ?? (value(data, "patient") || patientId), title: value(data, "title"),
        category: value(data, "category"), priority: value(data, "priority"), assigneeId: value(data, "staff") || null, version: current?.version,
        dueAt: localInstant(value(data, "due"), occurrence(data)) });
    done(result.id);
  }}>
    {current ? <Field title="Patient"><input value={current.patient.name} readOnly /></Field> : <>
      <Field title="Find patient"><input value={search} onChange={event => setSearch(event.target.value)} placeholder="Search by name or external ID" /></Field>
      <Load<unknown> result={patientId && !chosen ? person : patients}>{() => null}</Load>
      <Field title="Patient"><select name="patient" value={selectedPatient} onChange={event => setSelectedPatient(event.target.value)} required>
        <option value="">Choose a patient</option>{chosen && <option value={chosen.id}>{chosen.name} · {chosen.externalId}</option>}
        {patientOptions.map(item => <option key={item.id} value={item.id}>{item.name} · {item.externalId}</option>)}
      </select></Field></>}
    <Field title="Follow-up title"><input name="title" maxLength={160} required defaultValue={current?.title} /></Field>
    <div className="field-grid"><Field title="Category"><Select name="category" values={categories} initial={current?.category} /></Field>
      <Field title="Priority"><Select name="priority" values={priorities} initial={current?.priority ?? "Standard"} /></Field></div>
    <div className="field-grid"><Field title="Due time (your local timezone)"><input name="due" type="datetime-local" required defaultValue={isoLocal(current?.dueAt ?? Date.now() + 3600_000)} /></Field>
      <StaffSelect staff={staff.data ?? []} initial={current?.assigneeId ?? ""} /></div><ClockOccurrence />
  </Form>;
}

export function CaseDetails({ staff, id }: { staff: Session; id: string }) {
  const detail = useLoad<CaseDetailsData>(`/api/cases/${id}`);
  const [mode, setMode] = useState("");
  const staffList = useLoad<Staff[]>(staff.canSchedule ? "/api/staff" : null);
  const close = () => { setMode(""); detail.reload(); };
  return <Load result={detail}>{data => {
    const item = data.followUp;
    const open = !["Closed", "Cancelled"].includes(item.state);
    return <>
      <Heading title={item.title} description={`${item.patient.name} · ${item.patient.externalId}`} back="#/cases"
        actions={open && staff.canCoordinate && <Button onClick={() => setMode("Edit follow-up")}>Edit follow-up</Button>} />
      <Panel title="Case overview" action={<Badge value={item.paused ? "Paused" : item.state} />}>
        <dl className="facts">
          <div><dt>Patient</dt><dd>{staff.canCoordinate ? <a className="record-title" href={`#/patients/${item.patientId}`}>{item.patient.name}</a> : item.patient.name}</dd></div>
          <div><dt>Category</dt><dd>{item.category}</dd></div><div><dt>Priority</dt><dd><Badge value={item.priority} /></dd></div>
          <div><dt>Due time</dt><dd>{date(item.dueAt, staff.timeZone, true)}</dd></div>
          {staff.canCoordinate && <><div><dt>Preferred channel</dt><dd>{label(item.patient.preferredChannel)}</dd></div>
            <div><dt>Owner</dt><dd>{staffList.data?.find(member => member.id === item.assigneeId)?.displayName ?? "Unassigned"}</dd></div>
            <div><dt>Policy</dt><dd>{item.policy.name} · v{item.policy.version}</dd></div></>}
        </dl>
        {(staff.canCoordinate || staff.canSchedule) && <div className="record-actions">
          {open && staff.canCoordinate && item.state === "ReadyForContact" && !item.paused && <Button kind="primary" onClick={() => setMode("Approve contact")}><MailCheck size={17} /> Approve contact</Button>}
          {open && staff.canCoordinate && item.state === "Pending" && !item.paused && <Button onClick={() => setMode("Request contact")}>Request contact</Button>}
          {open && staff.canSchedule && <Button onClick={() => setMode("Schedule appointment")}>Schedule</Button>}
          {open && staff.canVerify && <Button onClick={() => setMode("Verify outcome")}><ClipboardCheck size={16} /> Verify outcome</Button>}
          {staff.canCoordinate && <Button onClick={() => setMode("Add note")}>Add note</Button>}
          {open && staff.canCoordinate && <><Button onClick={() => setMode(item.paused ? "Resume case" : "Pause case")}>{item.paused ? "Resume" : "Pause"}</Button>
            <Button onClick={() => setMode("Escalate case")}>Escalate</Button>
            <Button onClick={() => setMode("Cancel case")}>Cancel case</Button></>}
        </div>}
      </Panel>
      {data.outcome && <Panel title="Verified outcome"><div className="padded outcome"><Check size={21} /><div><strong>{label(data.outcome.kind)}</strong>
        <p>{data.outcome.evidence} · {data.outcome.source}</p><small>{data.outcome.verifiedBy} · {date(data.outcome.verifiedAt, staff.timeZone, true)}</small></div></div></Panel>}
      <Panel title="Case bookings" action={staff.canSchedule && <LinkButton href="#/scheduling">Open scheduling</LinkButton>}>
        {data.appointments.length ? <Table headers={["Type", "Staff member", "Start time", "Status"]}>{data.appointments.map(item => <tr key={item.id}>
          <td>{item.kind}</td><td>{staffList.data?.find(member => member.id === item.staffId)?.displayName ?? "—"}</td>
          <td>{date(item.startsAt, staff.timeZone, true)}</td><td><Badge value={item.status} /></td>
        </tr>)}</Table> : <Empty text="There are no bookings for this case." />}
      </Panel>
      {staff.canCoordinate && <Panel title="Assigned work" action={<LinkButton href="#/tasks">Open staff tasks</LinkButton>}>
        {data.tasks.length ? <Table headers={["Task", "Owner", "Due time", "Status"]}>{data.tasks.map(item => <tr key={item.id}>
          <td><strong>{item.title}</strong><small>{item.reason}</small></td>
          <td>{staffList.data?.find(member => member.id === item.assigneeId)?.displayName ?? "Unassigned"}</td>
          <td>{date(item.dueAt, staff.timeZone, true)}</td><td><Badge value={item.resolvedAt ? "Resolved" : "Open"} tone={item.resolvedAt ? "green" : "slate"} /></td>
        </tr>)}</Table> : <Empty text="There are no tasks assigned to this case." />}
      </Panel>}
      {staff.canCoordinate && <div className="two-columns">
        <Panel title="Contact attempts">{data.attempts.length ? <Table headers={["Channel", "Delivery", "Recorded"]}>{data.attempts.map(attempt => <tr key={attempt.id}>
          <td>{label(attempt.channel)}<small>Attempt {attempt.number}</small></td><td><Badge value={attempt.delivery} /></td><td>{date(attempt.createdAt, staff.timeZone, true)}</td></tr>)}</Table>
          : <Empty text="No contact attempts have been recorded." />}</Panel>
        <Panel title="Patient responses" action={staff.canCoordinate && <LinkButton href={`#/inbox?case=${id}&patient=${encodeURIComponent(item.patient.externalId)}`}><MessageSquareText size={16} /> Open inbox</LinkButton>}>
          {data.replies.length ? <div className="padded stack">{data.replies.map(reply => <div key={reply.id}><strong>{reply.body}</strong><small>{label(reply.reviewedIntent ?? reply.intent)} · {reply.confidence}% confidence</small></div>)}</div>
            : <Empty text="No responses have been recorded." />}</Panel>
        <Panel title="Case notes">{data.notes.length ? <div className="padded stack">{data.notes.map(note => <div key={note.id}><strong>{note.body}</strong>
          <small>{note.author} · {date(note.createdAt, staff.timeZone, true)}</small></div>)}</div> : <Empty text="No staff notes." />}</Panel>
        <Panel title="Timeline" action={staff.canAdmin && <LinkButton href={`#/audit?case=${id}`}>Open audit trail</LinkButton>}>
          {data.audit.length ? <div className="padded stack">{data.audit.map(event => <div key={event.id}><strong>{event.action}</strong><small>{event.actor} · {date(event.at, staff.timeZone, true)}</small></div>)}</div>
          : <Empty text="No case activity recorded." />}</Panel>
      </div>}
      {!!mode && <Modal title={mode} onClose={() => setMode("")}>
        {mode === "Edit follow-up" ? <FollowUpForm current={item} done={close} />
          : mode === "Approve contact" ? <ContactForm item={item} close={close} demo={staff.demoMode} />
          : mode === "Schedule appointment" ? <ScheduleForm caseId={id} staff={staffList.data ?? []} close={close} />
          : mode === "Verify outcome" ? <Form submit="Verify and close" onSubmit={async form => {
            await request(`/api/cases/${id}/outcomes`, "POST", { kind: value(form, "kind"), evidence: value(form, "evidence"), source: value(form, "source") }); close();
          }}><Field title="Outcome"><Select name="kind" values={outcomeKinds} /></Field>
            <Field title="Evidence reference"><input name="evidence" required maxLength={300} /></Field><Field title="Verification source"><input name="source" required maxLength={200} /></Field></Form>
          : mode === "Add note" ? <Form submit="Save note" onSubmit={async form => {
            await request(`/api/cases/${id}/notes`, "POST", { body: value(form, "body") }); close();
          }}><Field title="Note"><textarea name="body" required maxLength={1000} /></Field></Form>
          : <Form submit={mode} onSubmit={async form => {
            const action = { "Request contact": "review-contact", "Resume case": "resume", "Pause case": "pause",
              "Escalate case": "escalate", "Cancel case": "cancel" }[mode];
            await request(`/api/cases/${id}/actions/${action}`, "POST", { reason: value(form, "reason") }); close();
          }}><Field title="Reason"><textarea name="reason" required maxLength={300} /></Field></Form>}
      </Modal>}
    </>;
  }}</Load>;
}

function ContactForm({ item, close, demo }: { item: CaseDetailsData["followUp"]; close: () => void; demo: boolean }) {
  const [operationKey] = useState(() => crypto.randomUUID());
  const preview = useLoad<{ body: string; channel: string; digest: string }>(`/api/cases/${item.id}/contact-preview`);
  return <Form submit="Record simulated attempt" disabled={!preview.data} onSubmit={async data => {
    if (!preview.data) return;
    await request(`/api/cases/${item.id}/contact`, "POST", { operationKey, channel: preview.data.channel,
      simulateFailure: flag(data, "failed"), previewDigest: preview.data.digest });
    close();
  }}>
    <p>Patient preference is {label(item.patient.preferredChannel)}. RecallOS records the attempt through the local simulator.</p>
    <Load result={preview}>{message => <blockquote>{message.body}</blockquote>}</Load>
    {preview.data && <Button onClick={preview.reload}>Refresh preview</Button>}
    {demo && <label className="checkbox"><input type="checkbox" name="failed" /> Simulate unsuccessful delivery</label>}
  </Form>;
}

export function ScheduleForm({ caseId, staff, booking, close }: { caseId: string; staff: Staff[]; booking?: Appointment; close: () => void }) {
  return <Form submit={booking ? "Save booking" : "Book appointment"} onSubmit={async data => {
    await request(`/api/cases/${caseId}/schedule`, "POST", { staffId: value(data, "staff"), kind: value(data, "kind"),
      startsAt: localInstant(value(data, "start"), occurrence(data)), endsAt: localInstant(value(data, "end"), occurrence(data)),
      appointmentId: booking?.id ?? null }); close();
  }}><StaffSelect staff={staff} required initial={booking?.staffId} />
    <Field title="Booking type"><Select name="kind" values={["Appointment", "Callback"]} initial={booking?.kind} /></Field>
    <div className="field-grid"><Field title="Start (local time)"><input type="datetime-local" name="start" required defaultValue={isoLocal(booking?.startsAt ?? Date.now() + 3600_000)} /></Field>
      <Field title="End (local time)"><input type="datetime-local" name="end" required defaultValue={isoLocal(booking?.endsAt ?? Date.now() + 5400_000)} /></Field></div>
    <ClockOccurrence />
  </Form>;
}

export function StaffSelect({ staff, initial, required }: { staff: Staff[]; initial?: string; required?: boolean }) {
  return <Field title="Staff member"><select name="staff" defaultValue={initial ?? ""} required={required}>
    <option value="">Choose staff member</option>{staff.filter(item => item.enabled && item.clinicRole !== "Read-only Analyst")
      .map(item => <option key={item.id} value={item.id}>{item.displayName}</option>)}
  </select></Field>;
}

export function SearchField({ value: query, placeholder, onChange }: { value: string; placeholder: string; onChange: (value: string) => void }) {
  return <label className="search"><Search size={18} /><input type="search" aria-label={placeholder} placeholder={placeholder} value={query}
    onChange={event => onChange(event.target.value)} /></label>;
}

function ClockOccurrence() {
  return <details className="time-options"><summary>Daylight-saving options</summary>
    <Field title="When a local time repeats"><Select name="occurrence" values={["earlier", "later"]} blank="Select an occurrence if prompted" /></Field>
  </details>;
}

function occurrence(form: FormData) {
  const selection = value(form, "occurrence");
  return selection === "earlier" || selection === "later" ? selection : "";
}
