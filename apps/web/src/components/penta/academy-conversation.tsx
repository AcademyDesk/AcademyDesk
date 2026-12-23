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
import GroundedQueryResult from "./grounded-query-result";
import { readPentaJson } from "@/lib/penta-onboarding-channel";
import { taskCatalogTools } from "@/lib/penta-task-conversation";
import taskStyles from "./task-conversation.module.css";

/** One entry point negotiates the actual host protocol. A missing query route
 * may retain the explicitly labelled legacy pilot, never claim query coverage. */
export default function AcademyConversation({ academyId }: { academyId: string }) {
  const [route, setRoute] = useState<"checking" | "query" | "legacy">("checking");
  const [tasksReady, setTasksReady] = useState(false), [surface, setSurface] = useState<"ask" | "act">("ask");
  const [unified, setUnified] = useState(false);
  const [taskBlocked, setTaskBlocked] = useState(false);
  useEffect(() => {
    const abort = new AbortController(), bearer = portalAccessToken("AcademyAdmin"), epoch = portalSessionEpoch("AcademyAdmin");
    const current = () => !abort.signal.aborted && portalAccessToken("AcademyAdmin") === bearer && portalSessionEpoch("AcademyAdmin") === epoch;
    const timer = setTimeout(() => abort.abort(), 6000);
    void fetch(`${apiUrl}/api/academies/${academyId}/penta/chat/tasks/catalog`, { headers: { Authorization: "Bearer " + bearer, Accept: "application/json" },
      cache: "no-store", credentials: "omit", redirect: "error", referrerPolicy: "no-referrer", signal: abort.signal }).then(async response => {
      if (!response.ok) { await response.body?.cancel(); return; }
      const value: unknown = await readPentaJson(response, abort.signal);
      const operationTools = taskCatalogTools(value);
      if (current() && operationTools !== null && operationTools.length > 0) {
        setTasksReady(true); setSurface("act");
        setUnified(typeof value === "object" && value !== null && "unifiedConversationEnabled" in value && value.unifiedConversationEnabled === true);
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
  return <>{tasksReady && !unified && <div className={taskStyles.modebar} role="group" aria-label="Conversation mode">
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
          <GroundedQueryResult receipt={turn} active={turn.version === view.session?.version} disabled={view.pending || !view.available || view.phase !== "idle"} open={position => void driver.current?.send(`Open result ${position}`)} />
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
