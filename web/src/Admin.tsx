import { useRef, useState, type ReactNode } from "react";
import { Download, FlaskConical, Plus } from "lucide-react";
import { date, label, request, searchPath, useLoad, type Audit, type Page, type Session, type Staff } from "./api";
import { Badge, Button, Empty, ErrorBox, Field, flag, Form, Heading, LinkButton, Load, Modal, Pagination, Panel, Select, Table, value } from "./ui";
import { AuditTable } from "./Workflow";

export function AuditCenter({ staff, caseId }: { staff: Session; caseId?: string }) {
  const [page, setPage] = useState(1);
  const [correlation, setCorrelation] = useState("");
  const audits = useLoad<Page<Audit>>(searchPath("/api/audit", { page, caseId, correlation }));
  return <><Heading title="Audit center" description="Trace staff actions and automated case transitions."
    actions={caseId && <LinkButton href="#/audit">Show all case history</LinkButton>} />
    <Panel><div className="padded"><Form submit="Filter audit" onSubmit={async form => { setCorrelation(value(form, "correlation").trim()); setPage(1); }}>
      <Field title="Correlation ID"><input name="correlation" maxLength={100} /></Field>
    </Form></div>
      <Load result={audits}>{data => <><AuditTable rows={data.items} staff={staff} showTrace />
        <Pagination result={data} onPage={setPage} /></>}</Load></Panel></>;
}

export function Users({ staff }: { staff: Session }) {
  const team = useLoad<Staff[]>("/api/staff");
  const [selected, setSelected] = useState<Staff>();
  const [mode, setMode] = useState("");
  const roles = ["Clinic Administrator", "Doctor / Reviewer", "Patient Coordinator", "Front Desk Staff", "Read-only Analyst"];
  if (staff.clinicRole === "System Administrator") roles.unshift("System Administrator");
  const close = () => { setMode(""); team.reload(); };
  return <><Heading title="User management" description="Control staff access to clinic records and operations."
    actions={<Button kind="primary" onClick={() => { setSelected(undefined); setMode("New staff account"); }}><Plus size={16} /> New staff account</Button>} />
    <Panel><Load result={team}>{items => <Table headers={["Staff member", "Role", "Status", "Actions"]}>{items.map(item => <tr key={item.id}>
      <td><strong>{item.displayName}</strong><small>{item.email}</small></td><td>{item.clinicRole}</td><td><Badge value={item.enabled ? "Enabled" : "Disabled"} /></td>
      <td>{(item.clinicRole !== "System Administrator" || staff.clinicRole === "System Administrator") && <div className="small-actions">
        <Button onClick={() => { setSelected(item); setMode("Edit staff account"); }}>Edit</Button>
        {item.id !== staff.id && <Button onClick={() => { setSelected(item); setMode("Reset staff password"); }}>Reset password</Button>}</div>}</td>
    </tr>)}</Table>}</Load></Panel>
    {mode && <Modal title={mode} onClose={() => setMode("")}>
      {mode === "Reset staff password" && selected ? <Form submit="Reset password" onSubmit={async form => {
        await request(`/api/staff/${selected.id}/password`, "POST", { password: value(form, "password") }); close();
      }}><p>Reset the password for {selected.displayName}.</p><Field title="Temporary password"><input type="password" name="password" minLength={12} required autoComplete="new-password" /></Field></Form>
        : <Form submit={selected ? "Save account" : "Create account"} onSubmit={async form => {
          const self = selected?.id === staff.id;
          const account = { displayName: value(form, "name"), role: self ? staff.clinicRole : value(form, "role"),
            enabled: self || flag(form, "enabled"), email: value(form, "email"), password: value(form, "password") };
          await request(selected ? `/api/staff/${selected.id}` : "/api/staff", selected ? "PUT" : "POST", account); close();
        }}><Field title="Display name"><input name="name" defaultValue={selected?.displayName} required /></Field>
          {selected?.id !== staff.id && <Field title="Role"><Select name="role" values={roles} initial={selected?.clinicRole ?? "Patient Coordinator"} /></Field>}
          {selected ? selected.id !== staff.id && <label className="checkbox"><input type="checkbox" name="enabled" defaultChecked={selected.enabled} /> Account enabled</label>
            : <><Field title="Email"><input type="email" name="email" required /></Field>
              <Field title="Temporary password"><input type="password" name="password" required minLength={12} autoComplete="new-password" /></Field></>}
        </Form>}
    </Modal>}
  </>;
}

type Clinic = { name: string; timeZone: string; outreachEnabled: boolean };

export function Settings({ staff }: { staff: Session }) {
  const clinic = useLoad<Clinic>(staff.canAdmin ? "/api/settings" : null);
  const [notice, setNotice] = useState("");
  return <><Heading title="Settings" description="Manage your password and clinic preferences." />
    {notice && <p className="message" role="status">{notice}</p>}
    <div className="two-columns">
      <Panel title="Change your password"><div className="padded"><Form submit="Change password" onSubmit={async form => {
        await request("/api/auth/password", "POST", { current: value(form, "current"), newPassword: value(form, "new") });
        setNotice("Password changed.");
      }}><Field title="Current password"><input name="current" type="password" required autoComplete="current-password" /></Field>
        <Field title="New password"><input name="new" type="password" minLength={12} required autoComplete="new-password" /></Field></Form></div>
      </Panel>
      {staff.canAdmin && <Panel title="Clinic defaults"><div className="padded"><Load result={clinic}>{data => <Form submit="Save clinic settings" onSubmit={async form => {
        await request("/api/settings", "PUT", { name: value(form, "name"), timeZone: value(form, "zone"), outreachEnabled: flag(form, "outreach") });
        setNotice("Clinic settings saved."); clinic.reload();
      }}><Field title="Clinic name"><input name="name" defaultValue={data.name} required /></Field>
        <Field title="Timezone"><input name="zone" defaultValue={data.timeZone} required /></Field>
        <label className="checkbox"><input name="outreach" type="checkbox" defaultChecked={data.outreachEnabled} /> Enable local outreach</label>
      </Form>}</Load></div></Panel>}
    </div>
  </>;
}

type ImportResult = { rows: number; valid: number; imported: number; errors: { row: number; error: string }[] };
const sampleCsv: Record<string, string> = {
  patients: "ExternalId,Name,Email,Phone,PreferredChannel,Consent\nCSV-001,Sample Patient,sample@example.test,+12025550100,Sms,true",
  cases: "ImportId,PatientExternalId,Title,Category,Priority,DueAt\nCSV-C01,SYN-001,Sample callback,Callback,Standard,2027-01-20T10:00:00+05:30",
};

export function Integrations() {
  const integration = useLoad<{ timeZone: string; adapters: {
    name: string; mode: string; status: string; detail: string; lastActivityAt: number | null; lastResult: string | null; link: string | null;
  }[] }>("/api/integrations");
  const [kind, setKind] = useState("patients");
  const [csv, setCsv] = useState("");
  const [preview, setPreview] = useState<ImportResult>();
  const [committable, setCommittable] = useState(false);
  const [fileError, setFileError] = useState("");
  const revision = useRef(0);
  const invalidate = () => { revision.current++; setPreview(undefined); setCommittable(false); setFileError(""); };
  return <><Heading title="Integration center" description="Import and export clinic data and review the local adapters."
    actions={<LinkButton href="/openapi/v1.json">OpenAPI contract</LinkButton>} />
    <Panel title="Configured adapters" action={<LinkButton href="#/settings">Clinic settings</LinkButton>}>
      <Load result={integration}>{data => <Table headers={["Adapter", "Mode", "Status", "Latest activity"]}>
        {data.adapters.map(item => <tr key={item.name}><td>{item.link ? <a className="record-title" href={item.link}>{item.name}</a> : <strong>{item.name}</strong>}
          <small>{item.detail}</small></td><td><Badge value={item.mode} tone="blue" /></td>
          <td><Badge value={item.status} tone={item.status === "Available" ? "green" : "amber"} /></td>
          <td>{item.lastActivityAt === null ? "No activity recorded" : <><strong>{label(item.lastResult ?? "Activity recorded")}</strong>
            <small>{date(item.lastActivityAt, data.timeZone, true)}</small></>}</td></tr>)}</Table>}</Load>
    </Panel>
    <Panel title="CSV import and export" action={<LinkButton href={`/api/exports/${kind}`}><Download size={16} /> Export {kind}</LinkButton>}>
      <div className="padded"><Form submit="Validate CSV" onSubmit={async () => {
        const validatedRevision = revision.current;
        const report = await request<ImportResult>(`/api/imports/${kind}`, "POST", { csv, commit: false });
        if (validatedRevision === revision.current) {
          setPreview(report);
          setCommittable(report.errors.length === 0);
        }
      }}>
        <Field title="Record type"><select value={kind} onChange={event => { setKind(event.target.value); invalidate(); }}>
          <option value="patients">Patients</option><option value="cases">Follow-ups</option></select></Field>
        <Field title="CSV file"><input type="file" accept=".csv,text/csv" onChange={async event => {
          const file = event.target.files?.[0];
          invalidate();
          if (!file) return;
          setCsv("");
          const fileRevision = revision.current;
          try {
            if (file.size > 800_000) throw new Error("The selected CSV is too large.");
            const content = await file.text();
            if (fileRevision === revision.current) setCsv(content.slice(0, 200001));
          } catch (error) {
            if (fileRevision === revision.current) {
              setCsv("");
              setFileError(error instanceof Error ? error.message : "The selected CSV could not be read.");
            }
          }
        }} /></Field>
        {fileError && <ErrorBox error={fileError} />}
        <Field title="CSV content"><textarea value={csv} onChange={event => { setCsv(event.target.value); invalidate(); }} rows={6} required /></Field>
        <Button onClick={() => { setCsv(sampleCsv[kind]); invalidate(); }}>Load synthetic sample</Button>
      </Form>
      {preview && <div className="stack">
        <p className="message" role="status">{preview.valid} of {preview.rows} valid · {preview.imported} imported</p>
        {!!preview.errors.length && <Table headers={["Row", "Error"]}>{preview.errors.map(error => <tr key={error.row}><td>{error.row}</td><td>{error.error}</td></tr>)}</Table>}
        {committable && <Form submit="Import validated rows" onSubmit={async () => {
          const committedRevision = revision.current;
          const report = await request<ImportResult>(`/api/imports/${kind}`, "POST", { csv, commit: true });
          if (committedRevision === revision.current) {
            setPreview(report);
            setCommittable(false);
            if (report.imported > 0) integration.reload();
          }
        }}><p>The server revalidates rows before committing the import.</p></Form>}
      </div>}</div>
    </Panel>
  </>;
}

type EvaluationData = { provider: string; total: number; correct: number; accuracy: number; macroF1: number; escalationAgreement: number; escalationFalsePositives: number;
  escalationFalseNegatives: number;
  classes: { label: string; support: number; precision: number; recall: number; f1: number }[]; labels: string[]; confusion: number[][];
  cases: { text: string; expected: string; actual: string; confidence: number }[] };
type Classification = { intent: string; confidence: number; suggestedAction: string; explanation: string; explicitDate: string | null;
  requiresReview: boolean };

export function Evaluation({ staff }: { staff: Session }) {
  const report = useLoad<EvaluationData>("/api/evaluation");
  const [classification, setClassification] = useState<Classification>();
  const [showReset, setShowReset] = useState(false);
  const [notice, setNotice] = useState("");
  return <><Heading title="Evaluation lab" description="Measure the local classifier on labeled synthetic responses."
    actions={staff.demoMode && staff.canAdmin && <Button onClick={() => setShowReset(true)}>Reset synthetic demo</Button>} />
    {notice && <p className="message" role="status">{notice}</p>}
    <Load result={report}>{data => <>
      <Panel title="Baseline results"><dl className="facts">
        <div><dt>Provider</dt><dd>{data.provider}</dd></div><div><dt>Labeled responses</dt><dd>{data.total}</dd></div>
        <div><dt>Exact intent matches</dt><dd>{data.correct} of {data.total} ({data.accuracy}%)</dd></div>
        <div><dt>Macro F1</dt><dd>{data.macroF1}%</dd></div>
        <div><dt>Escalation agreement</dt><dd>{data.escalationAgreement}%</dd></div>
        <div><dt>Escalation false positives</dt><dd>{data.escalationFalsePositives}</dd></div>
        <div><dt>Escalation false negatives</dt><dd>{data.escalationFalseNegatives}</dd></div>
      </dl><p className="padded">Results cover 100 synthetic English replies. Staff review every suggestion before it can change a case.</p></Panel>
      <div className="two-columns"><Panel title="Class performance"><Table headers={["Intent", "Support", "Precision", "Recall", "F1"]}>{data.classes.map(item =>
        <tr key={item.label}><td>{label(item.label)}</td><td>{item.support}</td><td>{item.precision}%</td><td>{item.recall}%</td><td>{item.f1}%</td></tr>)}</Table></Panel>
        <Panel title="Try a synthetic reply" action={<FlaskConical size={20} />}><div className="padded"><Form submit="Classify reply" onSubmit={async form =>
          setClassification(await request<Classification>("/api/evaluation/classify", "POST", { body: value(form, "reply") }))}>
          <Field title="Synthetic reply"><textarea name="reply" required maxLength={2000} placeholder="Could you call me tomorrow?" /></Field></Form>
          {classification && <div className="stack"><Badge value={classification.intent} tone="violet" />
            <p>{classification.confidence}% confidence · {label(classification.suggestedAction)}</p><p>{classification.explanation}</p>
            {classification.explicitDate && <p>Explicit date {classification.explicitDate}</p>}
            {classification.requiresReview && <p>Staff review required</p>}</div>}</div></Panel></div>
      <Panel title="Confusion matrix" description="Expected class by row and predicted class by column">
        <Table headers={["Expected intent", ...data.labels.map(label)]}>{data.confusion.map((row, index) => <tr key={data.labels[index]}>
          <td><strong>{label(data.labels[index])}</strong></td>{row.map((count, column) => <td key={column}>{count}</td>)}</tr>)}</Table></Panel>
      <Panel title="Misclassified responses">{data.cases.some(item => item.expected !== item.actual)
        ? <Table headers={["Synthetic reply", "Expected", "Predicted"]}>{data.cases.filter(item => item.expected !== item.actual)
          .map(item => <tr key={item.text}><td>{item.text}</td><td>{label(item.expected)}</td><td>{label(item.actual)}</td></tr>)}</Table>
        : <Empty text="Every response in this fixture matched its label." />}</Panel>
    </>}</Load>
    {showReset && <Modal title="Reset synthetic demo" onClose={() => setShowReset(false)}><Form submit="Reset synthetic demo" onSubmit={async form => {
      const result = await request<{ scenarios: number }>("/api/evaluation/reset", "POST", { reason: value(form, "reason") });
      setNotice(`${result.scenarios} synthetic cases recreated.`); setShowReset(false);
    }}><p>Reset replaces the synthetic patients and case activity for this clinic.</p><Field title="Type RESET DEMO"><input name="reason" required pattern="RESET DEMO" /></Field>
    </Form></Modal>}
  </>;
}
