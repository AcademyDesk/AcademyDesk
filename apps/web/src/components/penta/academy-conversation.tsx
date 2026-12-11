"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { apiUrl, isPortalSignOutEvent, portalAccessToken, portalSessionChangedEvent, portalSessionEpoch, portalSignOutEvent } from "@/lib/api";
import { createQueryConversation, initialQueryView, queryEntityLabel } from "@/lib/penta-query-conversation";
import MiniConversation from "./mini-conversation";
import { PentaGlyph } from "./penta-glyph";
import { usePentaWorkspaceProjection } from "./penta-workspace-context";
import styles from "./role-penta-entry.module.css";
import TaskConversation from "./task-conversation";
import { readPentaJson } from "@/lib/penta-onboarding-channel";
import taskStyles from "./task-conversation.module.css";

/** One entry point negotiates the actual host protocol. A missing query route
 * may retain the explicitly labelled legacy pilot, never claim query coverage. */
export default function AcademyConversation({ academyId }: { academyId: string }) {
  const [route, setRoute] = useState<"checking" | "query" | "legacy">("checking");
  const [tasksReady, setTasksReady] = useState(false), [surface, setSurface] = useState<"ask" | "act">("ask");
  const [taskBlocked, setTaskBlocked] = useState(false);
  useEffect(() => {
    const abort = new AbortController(), bearer = portalAccessToken("AcademyAdmin"), epoch = portalSessionEpoch("AcademyAdmin");
    const current = () => !abort.signal.aborted && portalAccessToken("AcademyAdmin") === bearer && portalSessionEpoch("AcademyAdmin") === epoch;
    const timer = setTimeout(() => abort.abort(), 6000);
    void fetch(`${apiUrl}/api/academies/${academyId}/penta/chat/tasks/catalog`, { headers: { Authorization: "Bearer " + bearer, Accept: "application/json" },
      cache: "no-store", credentials: "omit", redirect: "error", referrerPolicy: "no-referrer", signal: abort.signal }).then(async response => {
      if (!response.ok) { await response.body?.cancel(); return; }
      const value: unknown = await readPentaJson(response, abort.signal);
      const operationTools = value !== null && typeof value === "object" && "operationTools" in value ? value.operationTools : null;
      if (current() && Array.isArray(operationTools) &&
        ["AcademyDesk.StudentOnboarding.Create", "AcademyDesk.Batch.Create", "AcademyDesk.Enrollment.Create"].every(key => operationTools.includes(key))) {
        setTasksReady(true); setSurface("act");
      }
    }).catch(() => { /* An unavailable task bridge never presents usable actions. */ }).finally(() => clearTimeout(timer));
    return () => { clearTimeout(timer); abort.abort(); };
  }, [academyId]);
  useEffect(() => {
    const abort = new AbortController(), bearer = portalAccessToken("AcademyAdmin");
    const timer = setTimeout(() => { setRoute("query"); abort.abort(); }, 6000);
    void fetch(`${apiUrl}/api/academies/${academyId}/penta/queries/health`, {
      headers: { Authorization: "Bearer " + bearer, Accept: "application/json" }, cache: "no-store",
      credentials: "omit", redirect: "error", referrerPolicy: "no-referrer", signal: abort.signal,
    }).then(async response => { await response.body?.cancel(); if (!abort.signal.aborted) setRoute(response.status === 404 ? "legacy" : "query"); })
      .catch(() => { /* uncertain availability must not downgrade the protocol */ if (!abort.signal.aborted) setRoute("query"); })
      .finally(() => clearTimeout(timer));
    return () => { clearTimeout(timer); abort.abort(); };
  }, [academyId]);
  return <>{tasksReady && <div className={taskStyles.modebar} role="group" aria-label="Conversation mode">
    <button type="button" aria-pressed={surface === "act"} disabled={taskBlocked} onClick={() => setSurface("act")}>Plan & act</button>
    <button type="button" aria-pressed={surface === "ask"} disabled={taskBlocked} onClick={() => setSurface("ask")}>Ask academy</button>
    <small>{taskBlocked ? "Finish review or recover the pending outcome before switching." : "The same academy permissions apply in both views."}</small>
  </div>}{tasksReady && surface === "act" ? <TaskConversation academyId={academyId} active safetyChanged={setTaskBlocked} /> : route === "checking" ? <p role="status">Checking the connected conversation protocol…</p>
    : route === "legacy" ? <><p className={styles.miniNotice}>Only the legacy student-fee pilot is connected here. Teacher, batch and other operations are unavailable in this pilot.</p><MiniConversation academyId={academyId} /></>
    : <QueryConversation academyId={academyId} />}</>;
}

export function QueryConversation({ academyId }: { academyId: string }) {
  const [view, setView] = useState(initialQueryView), [prompt, setPrompt] = useState("");
  const driver = useRef<ReturnType<typeof createQueryConversation> | null>(null);
  const transcript = useRef<HTMLDivElement>(null);
  const publish = usePentaWorkspaceProjection();
  useEffect(() => {publish?.({available:view.available,pending:view.pending,turns:view.turns,entities:view.entities,phase:view.phase,hasMore:view.hasMore});},[publish,view]);
  useEffect(() => () => publish?.(null),[publish]);
  useEffect(() => {
    const node = transcript.current;
    const answer = node?.lastElementChild?.querySelector<HTMLElement>('[aria-label="PENTA response"]');
    if (node && answer) node.scrollTop += answer.getBoundingClientRect().top - node.getBoundingClientRect().top;
  }, [view.turns.length, view.pending]);
  useEffect(() => {
    const bearer = portalAccessToken("AcademyAdmin"), epoch = portalSessionEpoch("AcademyAdmin");
    if (!bearer || !epoch) return;
    const abort = new AbortController();
    const current = () => !abort.signal.aborted && portalAccessToken("AcademyAdmin") === bearer && portalSessionEpoch("AcademyAdmin") === epoch;
    const clear = () => { abort.abort(); setPrompt(""); setView({ ...initialQueryView, phase: "unavailable", notice: "This account session changed. Sign in again or use Manual." }); };
    const conversation = createQueryConversation({ academyId, epoch, current, invalidate: clear, signal: abort.signal,
      send: (path, method, body) => fetch(`${apiUrl}/api/academies/${academyId}/penta/queries${path}`, {
        method, cache: "no-store", credentials: "omit", redirect: "error", referrerPolicy: "no-referrer", signal: abort.signal,
        headers: { Authorization: "Bearer " + bearer, Accept: "application/json", ...(body === undefined ? {} : { "Content-Type": "application/json" }) },
        body: body === undefined ? undefined : JSON.stringify(body),
      }),
    }, () => window.sessionStorage, setView);
    driver.current = conversation;
    const newConversation = () => {if(current())void conversation.start();};
    window.addEventListener("penta-request-new-conversation",newConversation);
    function changed(event: Event) { if ((event as CustomEvent).detail === "AcademyAdmin") clear(); }
    function check() { if (!current()) clear(); }
    function storage(event: StorageEvent) { if (isPortalSignOutEvent(event, "AcademyAdmin")) clear(); else check(); }
    window.addEventListener(portalSessionChangedEvent, changed); window.addEventListener(portalSignOutEvent, changed);
    window.addEventListener("focus", check); window.addEventListener("storage", storage);
    void conversation.initialise();
    return () => { abort.abort(); conversation.dispose(); driver.current = null;
      window.removeEventListener("penta-request-new-conversation",newConversation);
      window.removeEventListener(portalSessionChangedEvent, changed); window.removeEventListener(portalSignOutEvent, changed);
      window.removeEventListener("focus", check); window.removeEventListener("storage", storage); };
  }, [academyId]);
  return <section className={`${styles.panel} ${styles.miniWorkspace} ${styles.queryWorkspace}`} aria-label="Academy conversation">
    <div className={styles.queryHeader}>
    <div className={styles.miniIdentity}><PentaGlyph name="spark" /><strong>PENTA AI</strong><span>Connected read evaluation</span></div>
    {view.entities.length > 0 && <p className={styles.miniNotice}>Connected records: {view.entities.map(queryEntityLabel).join(", ")}. Other actions remain in guided workflows and Manual.</p>}
    {view.notice && <p role="status">{view.notice}</p>}
    {view.phase === "ready" && <button className="pui-button" type="button" disabled={view.pending} onClick={() => void driver.current?.start()}>Start conversation</button>}
    </div>
    <div ref={transcript} className={`${styles.miniTranscript} ${styles.queryTranscript}`} aria-label="Conversation messages" aria-live="polite" aria-busy={view.pending}>
      {view.hasMore && <p>Showing the latest 20 responses. Earlier responses remain in the protected conversation history.</p>}
      {view.turns.length===0 && <div className={styles.miniWelcome}><span className={styles.miniOrb}><PentaGlyph name="spark" /></span><h3>What would you like to work on?</h3><p>Find a record, explore a question, or take the next step with your academy. Connected tools and permissions determine what can be completed.</p></div>}
      {view.turns.map(turn => <div key={turn.requestId} id={"penta-turn-"+turn.requestId}>
        <div className={styles.miniUser}><span>You</span><p>{turn.inputText}</p></div>
        <section className={styles.miniAnswer} aria-label="PENTA response">
          <div className={styles.miniAnswerIdentity}><PentaGlyph name="spark" /><strong>PENTA AI</strong><span>{turn.kind === "RESULT" ? "Verified academy records" : "No action completed"}</span></div>
          <p>{turn.message}</p>
          {turn.result && <><ol>{turn.result.records.map((record, index) => <li key={record.id}>
            {turn.result!.entity === "batch" || turn.result!.entity === "session" || turn.result!.entity === "attendance" ? <><strong>{record.label}</strong> · <Link href={record.sourcePath}>{turn.result!.entity === "attendance" ? "Open Manual attendance" : turn.result!.entity === "session" ? "Open Manual schedule" : "Open Manual batch directory"}</Link></> : <Link href={record.sourcePath}>{record.label}</Link>}{record.code && <> · {record.code}</>}
            {record.attendance && <div aria-label="Stored student attendance"><p><strong>{record.attendance.status}</strong> · {record.attendance.batch}</p><p>Mark updated <time dateTime={record.attendance.markedAtUtc}>{new Date(record.attendance.markedAtUtc).toLocaleString(undefined,{timeZone:turn.result!.calendarScope!.timeZone})}</time></p></div>}
            {record.schedule && turn.result!.calendarScope ? <div aria-label="Verified class time"><p><time dateTime={record.schedule.startUtc}>{new Date(record.schedule.startUtc).toLocaleString(undefined,{timeZone:turn.result!.calendarScope.timeZone})}</time> – <time dateTime={record.schedule.endUtc}>{new Date(record.schedule.endUtc).toLocaleString(undefined,{timeZone:turn.result!.calendarScope.timeZone})}</time></p><p>{turn.result!.calendarScope.timeZone} · {record.schedule.deliveryMode} · {record.schedule.status}{record.schedule.teacher && <> · {record.schedule.teacher}</>}</p></div>
              : <p>{record.active ? "Active" : "Inactive"}{record.subjects.length > 0 && <> · {record.subjects.join(", ")}</>}</p>}
            {record.balances && (record.balances.length > 0 ? <ul aria-label="Exact outstanding balances">{record.balances.map(balance => <li key={balance.currency}>{balance.currency} {balance.outstandingExact}</li>)}</ul> : <p>No outstanding balances in this snapshot.</p>)}
            {turn.version === view.session?.version && <button className="pui-button pui-button-quiet" type="button" disabled={view.pending || !view.available || view.phase !== "idle"}
              onClick={() => void driver.current?.send(`Open result ${index + 1}`)}>Open result {index + 1} in conversation</button>}
          </li>)}</ol>{turn.result.balanceScope && <p>{turn.result.balanceScope}</p>}{turn.result.attendanceScope && <p>{turn.result.attendanceScope}</p>}<small>Source: {turn.result.entity === "student-fees" ? "Invoices / Completed + Reconciled payments / Active enrollments" : `academy ${turn.result.entity} records`} · Checked <time dateTime={turn.result.asOfUtc}>{new Date(turn.result.asOfUtc).toLocaleString()}</time></small></>}
          <small>Response reference <code>{turn.requestId}</code></small>
        </section>
      </div>)}
    </div>
    <div className={styles.queryFooter}>
    <form className={styles.financeComposer} onSubmit={event => {
      event.preventDefault(); const value = prompt; void driver.current?.send(value).then(sent => { if (sent) setPrompt(current => current === value ? "" : current); });
    }}>
      <label htmlFor="penta-academy-query">Message PENTA AI</label>
      <div className={styles.financeActions}><textarea id="penta-academy-query" rows={2} maxLength={2000} value={prompt} autoComplete="off" disabled={view.pending || !view.available || view.phase!=="idle"}
        placeholder={view.available ? "Ask PENTA about your academy…" : "AI connection unavailable — Manual remains ready"} onChange={event => setPrompt(event.currentTarget.value)} />
        <button type="submit" disabled={view.pending || !view.available || view.phase!=="idle" || !prompt.trim()}><PentaGlyph name="arrow" /><span>Send</span></button></div>
    </form>
    {view.pending && <p role="status">Checking your academy records…</p>}
    {view.pointer && (view.phase === "unknown" || view.phase === "closed") && <button className="pui-button" type="button" disabled={view.pending} onClick={() => void driver.current?.recover()}>Recover saved response</button>}
    {view.available && view.pointer && !view.pending && <button className="pui-button pui-button-quiet" type="button" onClick={() => void driver.current?.start()}>Start a separate conversation</button>}
    <Link href="/dashboard">Open Manual workspace</Link>
    </div>
  </section>;
}
