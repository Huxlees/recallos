import { useCallback, useEffect, useState } from "react";

export type Session = {
  id: string; displayName: string; email: string; clinicRole: string; clinic: string; timeZone: string;
  demoMode: boolean; canCoordinate: boolean; canAdmin: boolean; canVerify: boolean; canSchedule: boolean; csrf: string;
};
export type Patient = { id: string; externalId: string; name: string; email: string; phone: string; preferredChannel: string; consent: boolean };
export type CaseRow = {
  id: string; patientId: string; patient: string; externalId: string; title: string; category: string; state: string; priority: string;
  dueAt: number; paused: boolean; assigneeId: string | null; attemptCount: number;
};
export type Staff = { id: string; displayName: string; clinicRole: string; enabled: boolean; canCoordinate: boolean; email: string | null };
export type Page<T> = { items: T[]; total: number; page: number; pageSize: number };
export type Metric = { label: string; count: number };
export type Report = {
  total: number; active: number; overdue: number; dueSoon: number; pendingReview: number; escalations: number;
  verified: number; overdueCohort: number; recoveredOverdue: number; recoveryRate: number;
  funnel: Metric[]; outcomes: Metric[]; workload: Metric[];
  trend: { day: string; date: string; attempts: number; verified: number }[];
};
export type Activity = { action: string; actor: string; at: number; caseId: string | null };
export type Audit = Activity & { id: string; target: string; reason: string; fromState: string | null; toState: string | null; correlationId: string };
export type Appointment = { id: string; caseId: string; staffId: string; kind: string; status: string; startsAt: number; endsAt: number };
export type Task = {
  id: string; caseId: string; title: string; reason: string; assigneeId: string | null; escalated: boolean;
  priority: string; dueAt: number; resolvedAt: number | null; resolution: string | null;
};
export type Reply = {
  id: string; caseId: string | null; body: string; intent: string; confidence: number; explanation: string;
  explicitDate: string | null; suggestedAction: string; approvedAction: string | null; reviewedIntent: string | null;
  assigneeId: string | null; receivedAt: number; reviewedAt: number | null; reviewedBy: string | null; reviewNote: string | null;
};
export type Attempt = { id: string; caseId: string; number: number; channel: string; delivery: string; approvedBy: string; createdAt: number; body?: string };
export type Policy = {
  id: string; name: string; version: number; active: boolean; requireApproval: boolean; escalateOnFailure: boolean;
  leadMinutes: number; retryMinutes: number; maxAttempts: number;
};

export class ApiError extends Error {
  constructor(public status: number, message: string) { super(message); }
}

let csrf = "";

export async function request<T>(path: string, method = "GET", body?: unknown, signal?: AbortSignal): Promise<T> {
  const response = await fetch(path, {
    method, signal, credentials: "same-origin",
    headers: method === "GET" ? undefined : { "Content-Type": "application/json", "X-Recall-CSRF": csrf },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (!response.ok) {
    const problem = await response.json().catch(() => null) as { detail?: string } | null;
    throw new ApiError(response.status, problem?.detail ?? (response.status === 401 ? "Sign in to continue." : `Request failed (${response.status}).`));
  }
  return response.status === 204 ? undefined as T : response.json() as Promise<T>;
}

export async function session() {
  const staff = await request<Session>("/api/session");
  csrf = staff.csrf;
  return staff;
}

export async function login(email: string, password: string) {
  csrf = (await request<{ token: string }>("/api/auth/csrf")).token;
  await request("/api/auth/login", "POST", { email, password });
  return session();
}

export async function logout() {
  await request("/api/auth/logout", "POST");
  csrf = "";
}

export function useLoad<T>(url: string | null) {
  const [state, setState] = useState<{ data?: T; error?: string; busy: boolean }>({ busy: Boolean(url) });
  const [version, setVersion] = useState(0);
  const reload = useCallback(() => setVersion(value => value + 1), []);

  useEffect(() => {
    if (!url) { setState({ busy: false }); return; }
    const abort = new AbortController();
    setState({ busy: true });
    request<T>(url, "GET", undefined, abort.signal)
      .then(data => setState({ data, busy: false }))
      .catch((error: Error) => { if (!abort.signal.aborted) setState({ error: error.message, busy: false }); });
    return () => abort.abort();
  }, [url, version]);
  return { ...state, reload };
}

export const categories = ["Consultation", "Diagnostic", "Referral", "Callback", "Administrative"];
export const priorities = ["Routine", "Standard", "High"];
export const states = ["Pending", "ReadyForContact", "AwaitingResponse", "NeedsReview", "Scheduled", "Escalated", "Closed", "Cancelled"];
export const channels = ["Sms", "Email", "Manual"];
export const intents = ["Acknowledged", "Callback", "Reschedule", "UnableToAttend", "ReportsCompleted", "Question", "Declined", "OptOut", "Ambiguous", "Unrecognized"];
export const actions = ["Acknowledge", "Callback", "Reschedule", "Escalate", "VerifyOutcome", "OptOut"];
export const outcomeKinds = ["FollowUpCompleted", "AppointmentScheduled", "CallbackCompleted", "Declined", "Unreachable", "ReferredForReview", "Cancelled", "Other"];

export function label(value: string) {
  if (value === "Sms") return "SMS";
  return value.replace(/([a-z])([A-Z])/g, "$1 $2");
}

export function date(value: number | null | undefined, timeZone?: string, showTime = false) {
  if (!value) return "—";
  return new Intl.DateTimeFormat("en", {
    month: "short", day: "numeric", ...(timeZone ? { timeZone } : {}),
    ...(showTime ? { hour: "numeric", minute: "2-digit" } : {}),
  }).format(value);
}

export function isoLocal(value: number) {
  const result = new Date(value);
  return new Date(value - result.getTimezoneOffset() * 60_000).toISOString().slice(0, 16);
}

export function localInstant(input: string, occurrence: "earlier" | "later" | "") {
  const parsed = new Date(input);
  if (!Number.isFinite(parsed.getTime()) || isoLocal(parsed.getTime()) !== input)
    throw new Error("Choose a valid local time. This value may fall in a daylight-saving gap.");

  const offsets = new Set([-1440, 0, 1440].map(minutes => new Date(parsed.getTime() + minutes * 60_000).getTimezoneOffset()));
  const timeAtFirstOffset = parsed.getTime() - parsed.getTimezoneOffset() * 60_000;
  const matches = [...offsets].map(offset => timeAtFirstOffset + offset * 60_000).filter(time => isoLocal(time) === input).sort((left, right) => left - right);
  if (matches.length > 1 && !occurrence)
    throw new Error("This local time repeats on your clock. Select the earlier or later occurrence.");
  return new Date(occurrence === "later" ? matches[matches.length - 1] : matches[0]).toISOString();
}

export function searchPath(path: string, values: Record<string, string | number | boolean | undefined>) {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(values)) if (value !== undefined && value !== "") params.set(key, String(value));
  return params.size ? `${path}?${params}` : path;
}
