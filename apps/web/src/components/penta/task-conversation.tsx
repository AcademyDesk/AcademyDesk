"use client";

import Link from "next/link";
import { createPortal } from "react-dom";
import { useEffect, useRef, useState } from "react";
import { apiUrl, portalAccessToken, portalSessionEpoch, portalSessionChangedEvent, portalSignOutEvent, isPortalSignOutEvent } from "@/lib/api";
import { createTaskConversation, initialTaskView, taskKind, type TaskStep, type TaskOperation } from "@/lib/penta-task-conversation";
import { usePentaTaskProjection, usePentaTaskReviewTarget } from "./penta-workspace-context";
import { PentaGlyph } from "./penta-glyph";
import s from "./task-conversation.module.css";
import GroundedQueryResult from "./grounded-query-result";

const names: Record<string, string> = { students: "Student intake", teachers: "New teacher", batches: "New batch", enrollments: "Enrollment", "enrollment-updates": "Enrollment update", "enrollment-transfers": "Enrollment transfer", "class-sessions": "New class", "class-reschedules": "Reschedule class", payments: "Payment record" };
const fieldLabel = (key: string) => ({ amountExact: "Amount received", balanceBeforeExact: "Balance before payment", balanceAfterExact: "Balance after payment", invoiceNumber: "Invoice number", currency: "Currency", method: "Payment method", StartUtc: "Start time (UTC)", EndUtc: "End time (UTC)", startUtc: "Start time (UTC)", endUtc: "End time (UTC)" } as Record<string, string>)[key] ?? key.replace(/(?<=[a-z])(?=[A-Z])/g, " ").replace(/Id$/, "");
const fieldText = (value: unknown) => value === null ? "Not provided" : typeof value === "boolean" ? value ? "Yes" : "No" : String(value);
export default function TaskConversation({ academyId, active, safetyChanged }: { academyId: string; active: boolean; safetyChanged?: (blocked: boolean) => void }) {
  const [view, setView] = useState(initialTaskView), [prompt, setPrompt] = useState("");
  const [selected, setSelected] = useState<string | null>(null), [reviewedBinding, setReviewedBinding] = useState("");
  const [search, setSearch] = useState(""), [choices, setChoices] = useState<{ id: string; label: string }[]>([]);
  const [lookup, setLookup] = useState(false), [lookupNotice, setLookupNotice] = useState("");
  const driver = useRef<ReturnType<typeof createTaskConversation> | null>(null);
  const transcript = useRef<HTMLDivElement>(null);
  const publish = usePentaTaskProjection(), target = usePentaTaskReviewTarget();
  const [wide, setWide] = useState(false);
  useEffect(() => { const media = window.matchMedia("(min-width:1391px)"); const change = () => setWide(media.matches); change(); media.addEventListener("change", change); return () => media.removeEventListener("change", change); }, []);
  useEffect(() => { safetyChanged?.(view.busy || view.phase === "unknown" || view.operations.some(o => ["Prepared", "Authorized"].includes(o.status))); }, [safetyChanged, view.busy, view.phase, view.operations]);
  useEffect(() => {
    const bearer = portalAccessToken("AcademyAdmin"), epoch = portalSessionEpoch("AcademyAdmin"); if (!bearer || !epoch) return;
    const abort = new AbortController();
    const current = () => !abort.signal.aborted && portalAccessToken("AcademyAdmin") === bearer && portalSessionEpoch("AcademyAdmin") === epoch;
    const invalidate = () => { abort.abort(); setPrompt(""); setChoices([]); setView({ ...initialTaskView, phase: "closed", notice: "Your session changed. Sign in again to continue." }); };
    const d = createTaskConversation({ academyId, epoch, current, signal: abort.signal,
      send: (path, method, body) => fetch(`${apiUrl}/api/academies/${academyId}/penta/chat${path}`, { method, cache: "no-store", credentials: "omit", redirect: "error", referrerPolicy: "no-referrer", signal: abort.signal,
        headers: { Authorization: `Bearer ${bearer}`, Accept: "application/json", ...(body === undefined ? {} : { "Content-Type": "application/json" }) }, body: body === undefined ? undefined : JSON.stringify(body) }) }, () => window.sessionStorage, setView);
    driver.current = d;
    const changed = (e: Event) => { if ((e as CustomEvent).detail === "AcademyAdmin") invalidate(); };
    const stored = (e: StorageEvent) => { if (isPortalSignOutEvent(e, "AcademyAdmin") || !current()) invalidate(); };
    const focused = () => { if (!current()) invalidate(); };
    const separate = () => { if (active) void d.start(); };
    window.addEventListener(portalSessionChangedEvent, changed); window.addEventListener(portalSignOutEvent, changed);
    window.addEventListener("storage", stored); window.addEventListener("focus", focused); window.addEventListener("penta-request-new-conversation", separate);
    void d.initialise();
    return () => { abort.abort(); d.dispose(); driver.current = null;
      window.removeEventListener(portalSessionChangedEvent, changed); window.removeEventListener(portalSignOutEvent, changed);
      window.removeEventListener("storage", stored); window.removeEventListener("focus", focused); window.removeEventListener("penta-request-new-conversation", separate); };
  }, [academyId, active]);
  useEffect(() => {
    if (active) publish?.({ available: view.available, busy: view.busy, phase: view.phase, turns: view.turns,
      tasks: view.tasks, operations: view.operations, notice: view.notice });
    return () => { if (active) publish?.(null); };
  }, [active, publish, view]);
  useEffect(() => { if (transcript.current) transcript.current.scrollTop = transcript.current.scrollHeight; }, [view.turns.length, view.operations.length, view.busy]);
  const activeStep = view.tasks.find(step => step.id === selected) ?? view.tasks.find(step => step.status !== "succeeded") ?? view.tasks.at(-1);
  const operation = activeStep ? view.operations.find(o => o.step === activeStep.id) : undefined;
  const binding = operation ? `${operation.request}:${operation.revision}:${operation.payloadHash}:${JSON.stringify(operation.referenceLabels ?? {})}` : "";
  const reviewed = binding !== "" && reviewedBinding === binding;
  const blocked = view.operations.some(o => ["Prepared", "Authorized"].includes(o.status));
  const disabled = view.busy || !view.available || view.phase !== "idle";
  const nextReference = activeStep?.issues.find(issue => issue.field && (["CourseId", "BranchId", "TeacherId", "EnrollmentId", "TargetBatchId", "SessionId", "InvoiceId"].includes(issue.field) || issue.field === "BatchId" && activeStep?.tool_key === "AcademyDesk.ClassSession.Create"));
  const choose = (step: TaskStep) => { setSelected(step.id); setSearch(""); setChoices([]); setLookupNotice(""); };
  async function findReferences() {
    if (!nextReference || lookup || !driver.current) return;
    setLookup(true); setLookupNotice("");
    try { const entity = nextReference.field === "InvoiceId" ? "invoice" : nextReference.field === "CourseId" ? "course" : nextReference.field === "BranchId" ? "branch" : nextReference.field === "TeacherId" ? "teacher" : nextReference.field === "EnrollmentId" ? "enrollment" : nextReference.field === "SessionId" ? "class-session" : nextReference.field === "BatchId" ? "class-batch" : "batch";
      setChoices(await driver.current.references(entity, search)); }
    catch { setChoices([]); setLookupNotice("References could not be verified. Try again or check Manual."); } finally { setLookup(false); }
  }
  const doAction = (action: "prepare" | "approve" | "execute" | "cancel") => { if (activeStep) void driver.current?.act(activeStep, action); };
  function savedLink(o: TaskOperation) { return o.kind === "payments" ? "/payments" : o.kind === "students" ? `/student-management?studentId=${o.recordId}` : o.kind === "teachers" ? "/teachers" : o.kind === "batches" ? "/batch-setup" : o.kind === "class-sessions" || o.kind === "class-reschedules" ? "/schedule" : "/enrollments"; }
  const review = view.tasks.length > 0 && <aside className={`${s.review} ${wide && target ? s.portalReview : ""}`} aria-label="Task details and approval">
        <header><span className={s.eyebrow}>YOUR ACTION PLAN</span><h2>{view.tasks.filter(t => t.status === "succeeded").length} of {view.tasks.length} saved</h2></header>
        <ol className={s.steps}>{view.tasks.map((step, i) => <li key={step.id}><button type="button" aria-current={activeStep?.id === step.id ? "step" : undefined} onClick={() => choose(step)}><span>{step.status === "succeeded" ? "✓" : i + 1}</span><strong>{names[taskKind(step.tool_key) ?? ""] ?? "Other task"}<small>{step.status === "succeeded" ? "Saved · receipt verified" : step.status === "waiting-for-dependencies" ? "Waiting for earlier tasks" : step.issues.length ? "Needs details" : "Ready for review"}</small></strong></button></li>)}</ol>
        {activeStep && <div className={s.detail}><h3>{names[taskKind(activeStep.tool_key) ?? ""] ?? "Task details"}</h3>
          {taskKind(activeStep.tool_key) === "payments" && <p>Record money already received. Check the invoice, currency, exact amount and remaining balance before approving. This records a receipt; it does not transfer money.</p>}
          {["class-sessions", "class-reschedules"].includes(taskKind(activeStep.tool_key) ?? "") && <p>Review exact UTC start and end times. Online and hybrid classes use an HTTPS meeting link; in-person classes use a room. Moving a class keeps its batch and assignments.</p>}
          {activeStep.issues.length > 0 && <div className={s.questions}><strong>Before we continue</strong><ul>{activeStep.issues.map((issue, i) => <li key={i}>{issue.field ? fieldLabel(issue.field) : issue.message}</li>)}</ul><p>Reply in the conversation with the missing details. Optional details may be left blank.</p></div>}
          {nextReference && <form className={s.references} onSubmit={e => { e.preventDefault(); void findReferences(); }}><label htmlFor="penta-reference">Find {fieldLabel(nextReference.field!).toLowerCase()}</label><div><input id="penta-reference" value={search} onChange={e => setSearch(e.currentTarget.value)} maxLength={80} disabled={disabled} /><button type="submit" disabled={disabled || lookup}>{lookup ? "Finding…" : "Find"}</button></div>{lookupNotice && <p role="status">{lookupNotice}</p>}{choices.map(choice => <button type="button" key={choice.id} disabled={disabled || blocked} onClick={() => { setPrompt(`For task ${activeStep.id}, set ${nextReference.field} to ${choice.id} (${choice.label}).`); document.getElementById("penta-task-prompt")?.focus(); }}>{choice.label}</button>)}</form>}
          {activeStep.depends_on.length > 0 && <p className={s.dependency}>Uses verified results from earlier tasks. Record IDs are resolved by the host.</p>}
          <dl>{Object.entries(operation?.fields ?? activeStep.fields).filter(([key,value]) => value !== null || operation?.kind === "enrollment-updates" && ["endDate", "lifecycleReason"].includes(key) || operation && ["class-sessions", "class-reschedules"].includes(operation.kind) && ["roomName", "meetingLink"].includes(key)).map(([key, field]) => {
            const value = field !== null && typeof field === "object" && "value" in field ? (field as { value: unknown }).value : field;
            return <div key={key}><dt>{fieldLabel(key)}</dt><dd>{operation?.referenceLabels?.[key] ?? (value === null && operation && ["enrollment-updates", "class-reschedules"].includes(operation.kind) ? "None after this change" : fieldText(value))}</dd></div>;
          })}</dl>
          {operation?.referenceLabels && <details className={s.recordReferences}><summary>Record references</summary>{(operation.kind === "batches" || operation.kind === "enrollment-updates" || operation.kind === "enrollment-transfers" || operation.kind === "class-sessions" || operation.kind === "class-reschedules") && <p>Names captured at review time. These record IDs identify the exact selections.</p>}{Object.keys(operation.referenceLabels).map(key => <p key={key}>{fieldLabel(key)}: <code>{fieldText(operation.fields[key])}</code></p>)}</details>}
          {operation?.status === "Prepared" && <><label className={s.consent}><input type="checkbox" checked={reviewed} onChange={e => setReviewedBinding(e.currentTarget.checked ? binding : "")} disabled={disabled} /><span>I reviewed these exact details{operation.kind === "students" ? ", including guardian access. Login accounts are not created here." : operation.kind === "teachers" ? ". This creates a teacher record without a login account." : "."}</span></label><button type="button" className={s.primary} disabled={disabled || !reviewed} onClick={() => doAction("approve")}>Approve these details</button></>}
          {operation?.status === "Authorized" && <><p>Approved. Save this reviewed action when ready.</p><button type="button" className={s.primary} disabled={disabled} onClick={() => doAction("execute")}>Save {names[operation.kind].toLowerCase()}</button></>}
          {operation && ["Prepared", "Authorized"].includes(operation.status) && <button type="button" disabled={disabled} onClick={() => doAction("cancel")}>Cancel pending action</button>}
          {(!operation || ["Cancelled", "Expired"].includes(operation.status)) && activeStep.status === "ready-for-host-validation" && view.tools.includes(activeStep.tool_key) && <button type="button" className={s.primary} disabled={disabled || blocked} onClick={() => doAction("prepare")}>Review exact changes</button>}
          {activeStep.status === "waiting-for-dependencies" && <p>Finish the earlier tasks first. PENTA will use their verified results.</p>}
        </div>}
      </aside>;
  return <section className={s.workspace} aria-label="Operational AI conversation" aria-busy={view.busy}>
    <div className={s.header}><span><PentaGlyph name="shield" />{view.unified ? "Your connected academy conversation" : "Protected academy actions"}</span><small>Review before saving · Manual always available</small></div>
    <div className={s.canvas}>
      <div className={s.conversation}>
        <div className={s.transcript} ref={transcript} aria-live="polite" aria-relevant="additions">
          {!view.turns.length && <div className={s.welcome}><PentaGlyph name="spark" /><h2>{view.unified ? "What would you like to work on?" : "From an idea to a finished task."}</h2><p>Tell PENTA what you need. It keeps related tasks together, asks for missing details, and brings the exact changes back for your approval.</p>
            <button type="button" disabled={disabled} onClick={() => { setPrompt("Create a new student, create a new batch, and enroll the student in that batch."); document.getElementById("penta-task-prompt")?.focus(); }}>New student → batch → enrollment <span aria-hidden="true">↗</span></button></div>}
          {view.turns.map(turn => <article key={turn.requestId} id={`penta-task-turn-${turn.requestId}`} className={s.turn}>
            <div className={s.user}><small>You</small><p>{turn.inputText}</p></div>
            <div className={s.answer}><strong><PentaGlyph name="spark" />PENTA AI</strong><p>{turn.message}</p>{turn.query && <GroundedQueryResult receipt={turn.query} active={turn.version === view.version} disabled={disabled || blocked} open={position => void driver.current?.send(`Open result ${position}`)} />}</div>
          </article>)}
          {view.operations.filter(o => o.status === "Succeeded").map(o => <div className={s.saved} key={o.request}><PentaGlyph name="receipt" /><div><strong>{o.label}</strong><p>Saved and verified. <Link href={savedLink(o)}>Open in Manual ↗</Link></p><small>Receipt {o.receiptId}</small></div></div>)}
          {view.busy && <p role="status" className={s.status}>PENTA is checking the current academy state…</p>}
          {view.notice && <p role="status" className={s.status}>{view.notice}</p>}
        </div>
        <form className={s.composer} onSubmit={e => { e.preventDefault(); const value = prompt; void driver.current?.send(value).then(sent => { if (sent) setPrompt(current => current === value ? "" : current); }); }}>
          <label htmlFor="penta-task-prompt">Message PENTA AI</label>
          <textarea id="penta-task-prompt" value={prompt} onChange={e => setPrompt(e.currentTarget.value)} rows={3} maxLength={2000} autoComplete="off" disabled={disabled || blocked}
            placeholder={blocked ? "Review or cancel the pending action before changing details…" : view.unified ? "Ask a question, find a record, or describe what needs to happen…" : "Describe the student, teacher, batch or enrollment you need…"}
            onKeyDown={e => { if (e.key === "Enter" && !e.shiftKey && !e.nativeEvent.isComposing) { e.preventDefault(); if (!disabled && !blocked && prompt.trim()) e.currentTarget.form?.requestSubmit(); } }} />
          <div><small>Only approved host actions can save academy records.</small><button type="submit" disabled={disabled || blocked || !prompt.trim()} aria-label="Send task prompt"><PentaGlyph name="arrow" /></button></div>
        </form>
        <div className={s.controls}>{view.conversation && <button type="button" disabled={view.busy} onClick={() => void driver.current?.recover()}>Recover saved action status</button>}<Link href="/dashboard">Open Manual workspace</Link></div>
      </div>
      {review && (wide && target ? createPortal(review, target) : review)}
    </div>
  </section>;
}
