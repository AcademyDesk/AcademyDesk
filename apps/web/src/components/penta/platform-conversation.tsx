"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import PentaWorkspaceShell from "./penta-workspace-shell";
import { apiUrl, isPortalSignOutEvent, portalAccessToken, portalSessionChangedEvent, portalSessionEpoch, portalSignOutEvent } from "@/lib/api";
import { readPentaJson } from "@/lib/penta-onboarding-channel";
import { platformAnswer, platformConversationReady, platformPrompt, platformQuestionAnswer, platformReady, type PlatformRead } from "@/lib/penta-platform-reads";
import styles from "./role-penta-entry.module.css";

const workspace = "Platform";
const headings: Record<PlatformRead, string> = { health: "Platform health", onboarding: "Academy onboarding", support: "Support queue" };
const examples = ["Show system status", "Show onboarding status", "Show support queue"];
type QuestionBody = { requestId: string; text: string; previousKind: PlatformRead | null };
type Channel = { current(): boolean; conversational: boolean;
  get(kind: PlatformRead | "readiness"): Promise<unknown>; question(body: QuestionBody): Promise<unknown> };
type Turn = { question: string; notice?: string; result?: ReturnType<typeof platformAnswer> };

export default function PlatformConversation() {
  const [channel, setChannel] = useState<Channel | null>(null);
  const [prompt, setPrompt] = useState("");
  const [turn, setTurn] = useState<Turn | null>(null);
  const [pending, setPending] = useState(false);
  const [status, setStatus] = useState("Checking Platform Owner access…");
  const busy = useRef(false);

  useEffect(() => {
    const bearer = portalAccessToken(workspace), epoch = portalSessionEpoch(workspace);
    const abort = new AbortController();
    const current = () => !abort.signal.aborted && !!bearer && !!epoch &&
      portalAccessToken(workspace) === bearer && portalSessionEpoch(workspace) === epoch;
    function clear() {
      if (abort.signal.aborted) return;
      abort.abort();
      setChannel(null); setTurn(null); setPrompt(""); setPending(false);
      setStatus("Platform conversation is unavailable in this session. Sign in or use Manual Platform Control.");
    }
    async function send(kind: PlatformRead | "readiness" | "question", body?: QuestionBody) {
      if (!current()) throw Error("Platform session changed.");
      const response = await fetch(apiUrl + "/api/platform/penta/" + kind, { cache: "no-store", credentials: "omit",
        method: body ? "POST" : "GET", body: body ? JSON.stringify(body) : undefined,
        redirect: "error", referrerPolicy: "no-referrer", signal: abort.signal,
        headers: { Authorization: "Bearer " + bearer, Accept: "application/json",
          ...(body && { "Content-Type": "application/json" }) } });
      if (!current()) throw Error("Platform session changed.");
      if (response.status !== 200 || !response.headers.get("cache-control")?.includes("no-store")) {
        await response.body?.cancel().catch(() => {});
        if (response.status === 401 || response.status === 403) clear();
        throw Error("Platform response could not be verified.");
      }
      const value = await readPentaJson(response, abort.signal);
      if (!current()) throw Error("Platform session changed.");
      return value;
    }
    function changed(event: Event) { if ((event as CustomEvent).detail === workspace) clear(); }
    function check() { if (!current()) clear(); }
    function storage(event: StorageEvent) { if (isPortalSignOutEvent(event, workspace)) clear(); else check(); }
    window.addEventListener(portalSessionChangedEvent, changed);
    window.addEventListener(portalSignOutEvent, changed);
    window.addEventListener("storage", storage);
    window.addEventListener("focus", check);
    void send("readiness").then(value => {
      if (!platformReady(value)) throw Error("Platform contract unavailable.");
      if (current()) {
        setChannel({ current, conversational: platformConversationReady(value), get: send, question: body => send("question", body) });
        setStatus("");
      }
    }).catch(clear);
    return () => {
      abort.abort();
      window.removeEventListener(portalSessionChangedEvent, changed);
      window.removeEventListener(portalSignOutEvent, changed);
      window.removeEventListener("storage", storage);
      window.removeEventListener("focus", check);
    };
  }, []);

  async function ask(question: string) {
    const source = channel, text = question.trim();
    if (busy.current || !source?.current() || !text) return;
    const previousKind = turn?.result?.kind ?? null;
    const guidedKind = source.conversational ? null : platformPrompt(text);
    setPrompt("");
    if (!source.conversational && !guidedKind) {
      setTurn({ question: text, notice: "Try system status, academy onboarding, or the support queue." });
      return;
    }
    busy.current = true;
    setPending(true); setTurn({ question: text });
    try {
      if (guidedKind) {
        const result = platformAnswer(await source.get(guidedKind), guidedKind);
        if (source.current()) setTurn({ question: text, result });
        return;
      }
      const requestId = crypto.randomUUID();
      const answer = platformQuestionAnswer(await source.question({ requestId, text, previousKind }), requestId, previousKind);
      if (source.current()) setTurn({ question: text, result: answer.result, notice: answer.notice === "clarify"
        ? "Which summary would you like to check: platform health, academy onboarding, or the support queue?"
        : answer.notice === "unavailable" ? "I can check platform health, onboarding totals, or support counts. Open Manual Platform Control for other work." : undefined });
    } catch {
      if (source.current()) setTurn({ question: text, notice: "PENTA could not verify the response. Open Manual Platform Control." });
    } finally {
      busy.current = false;
      if (source.current()) setPending(false);
    }
  }

  return <PentaWorkspaceShell workspace="Platform" verified={channel !== null} miniEvaluation={channel?.conversational === true}>
      <section className={styles.panel} aria-labelledby="platform-penta-title" aria-busy={pending}>
        <h2 id="platform-penta-title">Platform conversation</h2>
        {status && <p role="status">{status}</p>}
        {!channel && <p><Link href="/login">Sign in</Link></p>}
        {channel && <>
          <p>{channel.conversational ? "Ask about platform health, academy onboarding, or support workload." : "Ask for a verified platform summary."}</p>
          {turn && <div className={styles.financeTurn}>
            <p><strong>You</strong> {turn.question}</p>
            {pending && <p role="status">Checking platform records…</p>}
            {turn.notice && <p role="status">{turn.notice}</p>}
            {turn.result && <section aria-label={headings[turn.result.kind]}>
              <h2>{headings[turn.result.kind]}</h2>
              <dl>{turn.result.items.map(([name, value]) => <div key={name}><dt>{name}</dt><dd>{value}</dd></div>)}</dl>
              <small>Checked <time dateTime={turn.result.asOfUtc}>{new Date(turn.result.asOfUtc).toLocaleString()}</time>.</small>
            </section>}
          </div>}
          <form className={styles.financeComposer} onSubmit={e => { e.preventDefault(); void ask(prompt); }}>
            <label htmlFor="platform-penta-prompt">Message PENTA</label>
            <div className={styles.financeActions}>
              <input id="platform-penta-prompt" autoComplete="off" maxLength={channel.conversational ? 1000 : 120} value={prompt} disabled={pending}
                onChange={e => setPrompt(e.currentTarget.value)} placeholder="Show system status" />
              <button type="submit" disabled={pending || !prompt.trim()}>Send</button>
            </div>
          </form>
          <div className={styles.financeActions} aria-label="Example platform requests">{examples.map(example =>
            <button type="button" key={example} disabled={pending} onClick={() => void ask(example)}>{example}</button>)}</div>
        </>}
        <p><Link href="/platform/control">Open Manual Platform Control</Link></p>
      </section>
  </PentaWorkspaceShell>;
}
