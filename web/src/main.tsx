import { createRoot } from "react-dom/client";
import { useEffect, useRef, useState } from "react";
import {
  ArrowRight, Bell, CalendarDays, ChartNoAxesColumn, ChevronDown, CircleHelp, ClipboardList, FlaskConical, History,
  Inbox as InboxIcon, LayoutDashboard, LogOut, Mail, Menu, Network, Settings as SettingsIcon, ShieldCheck, SlidersHorizontal,
  Stethoscope, TriangleAlert, Users as UsersIcon, Workflow as WorkflowIcon, X,
} from "lucide-react";
import { ApiError, login, logout, request, session, useLoad, type Session } from "./api";
import { Analytics, Dashboard } from "./Dashboard";
import { CaseDetails, CaseFormPage, PatientProfile, Patients, WorkQueue } from "./Cases";
import { Communications, Inbox, Policies, Recovery, Scheduling, Tasks } from "./Workflow";
import { AuditCenter, Evaluation, Integrations, Settings, Users } from "./Admin";
import { Button, ErrorBox, Field, Form, LinkButton, Panel, value } from "./ui";
import "./styles.css";

const routes = [
  { path: "/", label: "Command center", icon: LayoutDashboard, group: "Workspace", access: "all" },
  { path: "/patients", label: "Patients", icon: UsersIcon, group: "Workspace", access: "coordinate" },
  { path: "/cases", label: "Follow-up queue", icon: ClipboardList, group: "Workspace", access: "clinical" },
  { path: "/inbox", label: "Response inbox", icon: InboxIcon, group: "Workspace", access: "coordinate" },
  { path: "/escalations", label: "Escalations", icon: TriangleAlert, group: "Workspace", access: "coordinate" },
  { path: "/tasks", label: "Staff tasks", icon: ShieldCheck, group: "Workspace", access: "coordinate" },
  { path: "/scheduling", label: "Scheduling", icon: CalendarDays, group: "Workspace", access: "schedule" },
  { path: "/recovery", label: "Recovery automation", icon: WorkflowIcon, group: "Operations", access: "coordinate" },
  { path: "/communications", label: "Communications", icon: Mail, group: "Operations", access: "coordinate" },
  { path: "/analytics", label: "Analytics", icon: ChartNoAxesColumn, group: "Operations", access: "all" },
  { path: "/policies", label: "Workflow policies", icon: SlidersHorizontal, group: "Operations", access: "coordinate" },
  { path: "/evaluation", label: "Evaluation lab", icon: FlaskConical, group: "Operations", access: "coordinate" },
  { path: "/integrations", label: "Integrations", icon: Network, group: "Administration", access: "admin" },
  { path: "/users", label: "User management", icon: UsersIcon, group: "Administration", access: "admin" },
  { path: "/audit", label: "Audit center", icon: History, group: "Administration", access: "admin" },
  { path: "/settings", label: "Settings", icon: SettingsIcon, group: "Administration", access: "all" },
] as const;

function Root() {
  const [staff, setStaff] = useState<Session | null | undefined>();
  const [error, setError] = useState("");
  const [route, setRoute] = useState(location.hash.slice(1) || "/");
  const lastRoute = useRef(route);
  const [menu, setMenu] = useState(false);
  const [account, setAccount] = useState(false);
  const [alerts, setAlerts] = useState(false);
  const [help, setHelp] = useState(false);
  const [path, query] = route.split("?", 2);
  const params = new URLSearchParams(query);
  const section = "/" + path.split("/")[1];

  useEffect(() => {
    session().then(setStaff).catch(failure => {
      if (!(failure instanceof ApiError) || failure.status !== 401) setError(failure.message);
      setStaff(null);
    });
    const navigate = () => {
      setRoute(location.hash.slice(1) || "/");
      setMenu(false); setAccount(false); setAlerts(false); setHelp(false);
      scrollTo(0, 0);
    };
    window.addEventListener("hashchange", navigate);
    return () => window.removeEventListener("hashchange", navigate);
  }, []);

  useEffect(() => {
    if (lastRoute.current === route) return;
    lastRoute.current = route;
    if (staff) document.getElementById("main-content")?.focus();
  }, [route, staff]);

  if (staff === undefined) return <div className="launch" role="status"><Brand /> Loading workspace</div>;
  if (staff === null) return <Login setStaff={setStaff} error={error} />;

  const visibleRoutes = routes.filter(({ access }) => access === "all" ||
    (access === "clinical" && staff.clinicRole !== "Read-only Analyst") ||
    (access === "coordinate" && staff.canCoordinate) || (access === "schedule" && staff.canSchedule) ||
    (access === "admin" && staff.canAdmin));
  const active = visibleRoutes.find(item => item.path === section);
  const id = path.split("/")[2];
  const initials = staff.displayName.split(" ").map(part => part[0]).slice(0, 2).join("").toUpperCase();
  const screen = !active ? <Panel title="Page unavailable"><div className="padded"><LinkButton href="#/">Go to command center</LinkButton></div></Panel>
    : (() => {
      switch (section) {
        case "/": return <Dashboard staff={staff} />;
        case "/patients": return id ? <PatientProfile staff={staff} id={id} /> : <Patients staff={staff} />;
        case "/cases": return id === "new" && staff.canCoordinate ? <CaseFormPage patientId={params.get("patient") ?? undefined} />
          : id ? <CaseDetails staff={staff} id={id} /> : <WorkQueue staff={staff} params={params} />;
        case "/inbox": return <Inbox staff={staff} params={params} />;
        case "/escalations": return <Tasks staff={staff} escalated />;
        case "/tasks": return <Tasks staff={staff} />;
        case "/scheduling": return <Scheduling staff={staff} />;
        case "/recovery": return <Recovery staff={staff} />;
        case "/communications": return <Communications staff={staff} />;
        case "/analytics": return <Analytics staff={staff} />;
        case "/policies": return <Policies staff={staff} />;
        case "/evaluation": return <Evaluation staff={staff} />;
        case "/integrations": return <Integrations />;
        case "/users": return <Users staff={staff} />;
        case "/audit": return <AuditCenter staff={staff} caseId={params.get("case") ?? undefined} />;
        case "/settings": return <Settings staff={staff} />;
      }
    })();

  return <div className="shell">
    <a href="#main-content" className="skip-link" onClick={event => { event.preventDefault(); document.getElementById("main-content")?.focus(); }}>Skip to content</a>
    {menu && <button className="overlay" aria-label="Close navigation" onClick={() => setMenu(false)} />}
    <aside className={`sidebar${menu ? " visible" : ""}`}>
      <div className="sidebar-brand"><Brand /><button className="icon-button mobile-control" aria-label="Close navigation" onClick={() => setMenu(false)}><X size={19} /></button></div>
      <div className="clinic"><span><Stethoscope size={17} /></span><div><strong>{staff.clinic}</strong><small>{staff.demoMode ? "Demo workspace" : "Clinic workspace"}</small></div></div>
      <nav aria-label="Main navigation">{["Workspace", "Operations", "Administration"].map(group => {
        const items = visibleRoutes.filter(item => item.group === group);
        return !!items.length && <div className="nav-group" key={group}><span>{group}</span>{items.map(item => <a href={`#${item.path}`} key={item.path}
          aria-current={section === item.path ? "page" : undefined}><item.icon size={18} strokeWidth={1.85} />{item.label}</a>)}</div>;
      })}</nav>
      <div className="sidebar-foot"><span className="sidebar-indicator" />{staff.demoMode ? "Synthetic data · Local simulation" : "Clinic operations"} </div>
    </aside>
    <div className="workspace">
      <header className="topbar">
        <div className="breadcrumbs"><button className="icon-button mobile-control" aria-label="Open navigation" onClick={() => setMenu(value => !value)}><Menu size={21} /></button>
          <span>Workspace</span><i>/</i><strong>{active?.label ?? "Unavailable"}</strong></div>
        <div className="top-controls">
          {staff.demoMode && <span className="demo-marker"><i /> Simulation mode</span>}
          {staff.clinicRole !== "Read-only Analyst" && <div className="top-dropdown"><button className="icon-button icon-top" aria-label="Operational alerts" aria-expanded={alerts}
            onClick={() => { setAlerts(value => !value); setAccount(false); setHelp(false); }}><Bell size={19} /></button>
            {alerts && <Alerts staff={staff} />}</div>}
          <div className="top-dropdown"><button className="icon-button icon-top help-toggle" aria-label="Workspace help" aria-expanded={help}
            onClick={() => { setHelp(value => !value); setAlerts(false); setAccount(false); }}><CircleHelp size={19} /></button>
            {help && <div className="dropdown help"><strong>Workspace help</strong><p>Open a case to inspect its outreach history, responses, and staff-verified outcome.</p>
              {staff.canCoordinate && <a href="#/evaluation">Open Evaluation Lab <ArrowRight size={15} /></a>}</div>}</div>
          <div className="top-dropdown"><button className="account" aria-expanded={account} aria-label="Account menu"
            onClick={() => { setAccount(value => !value); setAlerts(false); setHelp(false); }}>
            <span className="avatar">{initials}</span><span className="account-meta"><strong>{staff.displayName}</strong><small>{staff.clinicRole}</small></span><ChevronDown size={15} /></button>
            {account && <div className="dropdown"><a href="#/settings"><SettingsIcon size={16} /> Account settings</a>
              <button onClick={async () => { try { await logout(); setAccount(false); setStaff(null); } catch (failure) {
                setError(failure instanceof Error ? failure.message : String(failure));
              } }}><LogOut size={16} /> Sign out of all sessions</button></div>}</div>
        </div>
      </header>
      <main className="content" id="main-content" tabIndex={-1} key={route}>{error && <ErrorBox error={error} />}{screen}</main>
    </div>
  </div>;
}

function Brand() {
  return <div className="brand"><span className="brand-mark"><span /><span /><span /></span><span>Recall<span>OS</span></span></div>;
}

function Login({ setStaff, error }: { setStaff: (staff: Session) => void; error: string }) {
  const configuration = useLoad<{ demoMode: boolean }>("/api/config");
  const demo = configuration.data?.demoMode ?? false;
  const [demoNotice, setNotice] = useState("");
  async function demoLogin() {
    try { setStaff(await login("admin@recallos.test", "RecallDemo2026!")); } catch (failure) {
      setNotice(failure instanceof Error ? failure.message : String(failure));
    }
  }
  return <div className="login-layout">
    <div className="login-form"><Brand /><h1>Sign in to RecallOS</h1><p>Access your clinic’s follow-up workspace.</p>
      {error && <ErrorBox error={error} />}
      <Form submit="Sign in" onSubmit={async form => setStaff(await login(value(form, "email"), value(form, "password")))}>
        <Field title="Email"><input name="email" type="email" autoComplete="username" required /></Field>
        <Field title="Password"><input name="password" type="password" autoComplete="current-password" required /></Field>
      </Form>
      {demo && <div className="demo-login"><Button onClick={demoLogin}><FlaskConical size={16} /> Use synthetic demo</Button>
        {demoNotice && <ErrorBox error={demoNotice} />}</div>}
    </div>
    <div className="login-art"><div className="orbit"><div /><div /><div /></div><div className="login-art-text">
      <span className="section-icon mint"><Stethoscope size={22} /></span><h2>Follow-up operations</h2>
      <p>Review overdue cases, coordinate the next action, and document an outcome your team can verify.</p>
    </div></div>
  </div>;
}

function Alerts({ staff }: { staff: Session }) {
  const result = useLoad<{ id: string; caseId: string | null; targetKey: string; title: string; kind: string }[]>("/api/notifications");
  const [error, setError] = useState("");
  return <div className="dropdown alerts"><strong>Operational alerts</strong>
    {error && <p role="alert">{error}</p>}
    {result.busy ? <p role="status">Loading alerts</p> : result.error ? <ErrorBox error={result.error} retry={result.reload} /> : result.data?.length ? <div className="alert-list">
      {result.data.map(item => <div key={item.id} className="alert-row">
        <a href={item.kind === "Response review" ? `#/inbox?reply=${encodeURIComponent(item.targetKey)}` : item.caseId ? `#/cases/${item.caseId}` : "#/recovery"}>{item.title}</a>
        {staff.canCoordinate && <button aria-label={`Acknowledge ${item.kind.toLowerCase()} alert`} onClick={async () => {
          try { setError(""); await request(`/api/notifications/${item.id}/acknowledge`, "POST"); result.reload(); }
          catch (failure) { setError(failure instanceof Error ? failure.message : String(failure)); }
        }}><X size={14} /></button>}
      </div>)}
    </div> : <p>No unread alerts.</p>}
    <a href="#/analytics">View analytics <ArrowRight size={15} /></a>
  </div>;
}

createRoot(document.getElementById("root")!).render(<Root />);
