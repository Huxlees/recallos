import { cloneElement, isValidElement, useId, useState, type FormEvent, type ReactNode } from "react";
import { ArrowLeft, ArrowRight, ChevronLeft, ChevronRight, CircleAlert, Inbox, LoaderCircle, X } from "lucide-react";
import { label, type Page } from "./api";

export function Badge({ value, tone }: { value: string; tone?: string }) {
  const color = tone ?? ({
    Pending: "slate", ReadyForContact: "amber", AwaitingResponse: "blue", NeedsReview: "violet", Scheduled: "blue",
    Escalated: "red", Closed: "green", Cancelled: "slate", High: "red", Standard: "blue", Routine: "slate",
    Enabled: "green", Disabled: "slate", SimulatedDelivered: "green", SimulatedFailed: "red",
  } as Record<string, string>)[value] ?? "slate";
  return <span className={`badge ${color}`}><i />{label(value)}</span>;
}

export function Button({ children, kind = "secondary", type = "button", onClick, disabled }: {
  children: ReactNode; kind?: "primary" | "secondary" | "danger" | "quiet"; type?: "button" | "submit";
  onClick?: () => void; disabled?: boolean;
}) {
  return <button className={`button ${kind}`} type={type} onClick={onClick} disabled={disabled}>{children}</button>;
}

export function LinkButton({ href, children, primary }: { href: string; children: ReactNode; primary?: boolean }) {
  return <a className={`button ${primary ? "primary" : "secondary"}`} href={href}>{children}</a>;
}

export function Heading({ title, description, actions, back }: { title: string; description?: string; actions?: ReactNode; back?: string }) {
  return <div className="page-heading">
    <div>{back && <a className="back-link" href={back}><ArrowLeft size={15} /> Back</a>}<h1>{title}</h1>{description && <p>{description}</p>}</div>
    {actions && <div className="heading-actions">{actions}</div>}
  </div>;
}

export function Panel({ title, description, action, children, flat }: {
  title?: string; description?: string; action?: ReactNode; children: ReactNode; flat?: boolean;
}) {
  return <section className={`panel${flat ? " flat" : ""}`}>
    {(title || action) && <div className="panel-head"><div>{title && <h2>{title}</h2>}{description && <p>{description}</p>}</div>{action}</div>}
    {children}
  </section>;
}

export function Empty({ text = "There are no records to display." }: { text?: string }) {
  return <div className="empty"><span><Inbox size={21} /></span><p>{text}</p></div>;
}

export function ErrorBox({ error, retry }: { error: string; retry?: () => void }) {
  return <div className="error" role="alert"><CircleAlert size={18} /><span>{error}</span>{retry && <Button onClick={retry}>Try again</Button>}</div>;
}

export function Load<T>({ result, children }: {
  result: { busy: boolean; error?: string; data?: T; reload: () => void }; children: (data: T) => ReactNode;
}) {
  if (result.busy) return <div className="loading" role="status"><LoaderCircle className="spin" size={20} /> Loading</div>;
  if (result.error) return <ErrorBox error={result.error} retry={result.reload} />;
  return result.data === undefined ? null : children(result.data);
}

export function Field({ title, children }: { title: string; children: ReactNode }) {
  const id = useId();
  return <div className="field"><label htmlFor={id}>{title}</label>
    {isValidElement<{ id?: string }>(children) ? cloneElement(children, { id }) : children}
  </div>;
}

export function Select({ id, name, values, initial, blank, required }: {
  id?: string; name: string; values: string[]; initial?: string; blank?: string; required?: boolean;
}) {
  return <select id={id} name={name} defaultValue={initial ?? (blank ? "" : values[0])} required={required}>
    {blank && <option value="">{blank}</option>}
    {values.map(value => <option key={value} value={value}>{label(value)}</option>)}
  </select>;
}

export function Form({ children, submit, caption, disabled, onSubmit }: {
  children: ReactNode; submit: string; caption?: ReactNode; disabled?: boolean; onSubmit: (values: FormData) => Promise<void>;
}) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  async function send(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy || disabled) return;
    const values = new FormData(event.currentTarget);
    setError("");
    setBusy(true);
    try { await onSubmit(values); }
    catch (failure) { setError(failure instanceof Error ? failure.message : String(failure)); }
    finally { setBusy(false); }
  }
  return <form onSubmit={send} className="form">
    {children}{error && <ErrorBox error={error} />}
    <div className="form-actions"><Button type="submit" kind="primary" disabled={busy || disabled}>{busy ? "Working…" : submit}</Button>{caption}</div>
  </form>;
}

export function Modal({ title, onClose, children }: { title: string; onClose: () => void; children: ReactNode }) {
  const titleId = useId();
  return <dialog className="modal" aria-labelledby={titleId} ref={element => { if (element && !element.open) element.showModal(); }}
    onCancel={event => { event.preventDefault(); onClose(); }}>
    <div className="modal-head"><h2 id={titleId}>{title}</h2><button aria-label="Close dialog" className="icon-button" onClick={onClose}><X size={18} /></button></div>
    <div className="modal-body">{children}</div>
  </dialog>;
}

export function Pagination<T>({ result, onPage }: { result: Page<T>; onPage: (page: number) => void }) {
  return <div className="pagination"><span>{result.total ? `${(result.page - 1) * result.pageSize + 1}–${(result.page - 1) * result.pageSize + result.items.length} of ${result.total}` : "0 records"}</span>
    <div><button aria-label="Previous page" className="icon-button" disabled={result.page <= 1} onClick={() => onPage(result.page - 1)}><ChevronLeft size={18} /></button>
    <button aria-label="Next page" className="icon-button" disabled={result.page * result.pageSize >= result.total} onClick={() => onPage(result.page + 1)}><ChevronRight size={18} /></button></div>
  </div>;
}

export function Table({ headers, children }: { headers: string[]; children: ReactNode }) {
  return <div className="table-scroll"><table><thead><tr>{headers.map(heading => <th key={heading} scope="col">{heading}</th>)}</tr></thead><tbody>{children}</tbody></table></div>;
}

export function TextLink({ href, children }: { href: string; children: ReactNode }) {
  return <a href={href} className="text-link">{children}<ArrowRight size={15} /></a>;
}

export const value = (data: FormData, key: string) => String(data.get(key) ?? "");
export const flag = (data: FormData, key: string) => data.has(key);
