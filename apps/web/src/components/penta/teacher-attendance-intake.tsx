"use client";

import { useRef, useState } from "react";
import { emptyAttendanceIntake, expectedAttendanceField, mergeAttendanceIntake, type AttendanceIntake } from "@/lib/penta-attendance-question";
import { createTeacherAttendance, resolveAttendanceLearner, type AttendanceLearnerPick, type AttendanceLearner, type AttendanceView } from "@/lib/penta-teacher-attendance";
import styles from "./role-penta-entry.module.css";

export default function TeacherAttendanceIntake({ operation, view }: {
  operation: ReturnType<typeof createTeacherAttendance>; view: AttendanceView;
}) {
  const [text, setText] = useState(""), [pending, setPending] = useState<AttendanceIntake>({ ...emptyAttendanceIntake });
  const [pick, setPick] = useState<AttendanceLearnerPick | null>(null);
  const [turns, setTurns] = useState<{ text: string; message: string }[]>([]);
  const [mode, setMode] = useState<"mark" | "next-class" | "upcoming-classes" | "roster">("mark");
  const [submitting, setSubmitting] = useState(false);
  const inFlight = useRef(false);
  const allowed = !submitting && !view.pending && !view.pointer;
  const resolved = resolveAttendanceLearner(view.roster, pending.learner, pick);
  function select(learner: AttendanceLearner) {
    if (!view.roster) return;
    const query = mode === "roster" || view.workspace && !pending.learner ? learner.name : pending.learner;
    if (mode === "roster") setPending({ ...emptyAttendanceIntake, batch: view.selected?.batchName ?? null, learner: query });
    else if (query !== pending.learner) setPending({ ...pending, learner: query });
    setPick({ roster: view.roster, query, learner });
  }
  function turn(question: string, message: string) {
    setTurns(rows => [...rows.slice(-11), { text: question, message }]);
  }
  async function read(kind: "next-class" | "upcoming-classes" | "roster", batch: string | null) {
    setMode(kind);
    setPending({ ...emptyAttendanceIntake, batch: kind === "roster" && !batch ? view.selected?.batchName ?? null : null });
    setPick(null);
    if (kind !== "roster") {
      await operation.upcomingClasses(kind === "next-class");
      return "Your scheduled classes are shown below when available.";
    }
    if (batch) await operation.searchClasses(batch);
    else if (view.selected) await operation.searchLearners(null);
    else await operation.upcomingClasses(false);
    return batch || !view.selected ? "Choose a class and time to open its roster." : "The current enrolled learners are shown below when available.";
  }
  async function ask() {
    if (!allowed || inFlight.current || !text.trim()) return;
    inFlight.current = true;
    setSubmitting(true);
    const question = text.trim();
    setText("");
    try {
      if (view.workspace) {
        const intent = await operation.routeWorkspace(question);
        if (!intent) { turn(question, "I couldn’t verify this request. You can retry or use Manual Attendance."); return; }
        switch (intent.kind) {
          case "next-class": case "upcoming-classes": case "roster":
            turn(question, await read(intent.kind, intent.batchName)); return;
          case "clarify":
            turn(question, "Would you like to see your upcoming classes, open a class roster, or prepare a learner’s attendance?"); return;
          case "unavailable":
            turn(question, "I can check assigned classes and rosters or prepare one attendance mark. Try one of those requests or open the Teacher portal."); return;
        }
      }
      await intake(question);
    } finally {
      inFlight.current = false;
      setSubmitting(false);
    }
  }
  async function intake(question: string) {
    const contextual = view.workspace && view.selected && !pending.batch ? { ...pending, batch: view.selected.batchName } : pending;
    const answer = await operation.interpret(question, expectedAttendanceField(contextual, resolved !== null));
    if (!answer) return;
    let message = "";
    if (answer.kind === "unavailable") message = "This conversation prepares one Present or Absent mark. Bulk changes, other records and external messages are not available here. Your pending details are retained.";
    else if (answer.kind === "clarify") message = "Please describe one attendance mark, or give the class, learner or Present/Absent detail I asked for.";
    else {
      const next = mergeAttendanceIntake(contextual, answer);
      setMode("mark");
      setPending(next);
      if (answer.kind === "cancel") {
        setPick(null); operation.resetOptions(); message = "Unsaved attendance details cleared. No attendance was saved.";
      } else {
        const changedBatch = next.batch !== contextual.batch || view.workspace && !!answer.sessionHint && answer.sessionHint !== contextual.hint;
        const changedLearner = next.learner !== contextual.learner;
        if (changedBatch || changedLearner) { setPick(null); }
        if (next.batch && (changedBatch || !view.classes)) await operation.searchClasses(next.batch);
        else if (view.selected && next.learner && (changedLearner || !view.roster)) await operation.searchLearners(next.learner);
        message = "Details collected. Nothing is saved until you review and confirm the mark.";
      }
    }
    turn(question, message);
  }
  const missing = !pending.batch ? "Which class or batch is this for?" : !view.selected ? "Choose the matching assigned class and time below." :
    !pending.learner ? "Which enrolled learner should I mark?" : !resolved ? "Choose the matching enrolled learner below, or correct their name." :
    !pending.status ? "Should I mark this learner Present or Absent?" : "Review the exact details when you are ready. A note is optional.";
  return <div>
    <div role="log" aria-live="polite" aria-relevant="additions">
      {turns.map((turn, i) => <div className={styles.financeTurn} key={i}><p><strong>You</strong> {turn.text}</p><p>{turn.message}</p></div>)}
    </div>
    {!view.workspace && <p><small>Private Mini intake · Review required</small></p>}
    {mode === "mark" && (!view.workspace || pending.batch || pending.learner || pending.status) && <p role="status">{missing}</p>}
    <form className={styles.financeComposer} onSubmit={e => { e.preventDefault(); void ask(); }}>
      <label htmlFor="penta-attendance-ai-message">{view.workspace ? "Message PENTA" : "Message PENTA about attendance"}</label>
      <div className={styles.financeActions}><input id="penta-attendance-ai-message" autoComplete="off" maxLength={1000}
        value={text} disabled={!allowed} onChange={e => setText(e.currentTarget.value)}
        placeholder={view.workspace ? "When is my next class?" : "Riya Menon missed Guitar Foundations."}
      /><button type="submit" disabled={!allowed || !text.trim()}>Send</button></div>
    </form>
    {pending.hint && <p>Match the class to your requested time: <strong>{pending.hint}</strong>. Choose its actual date and time before review.</p>}
    {view.classes && <section className={styles.financeTurn} aria-label="Assigned class matches">
      <h3>{mode === "next-class" ? "Next scheduled class" : mode === "upcoming-classes" ? "Upcoming assigned classes" : "Which class?"}</h3>
      {view.classWindow && <p>Checked {new Date(view.classWindow.asOf).toLocaleString()} · Schedule through {new Date(view.classWindow.through).toLocaleDateString()}</p>}
      <div className={styles.financeActions}>{view.classes.rows.map(row => <button key={row.id} type="button" disabled={!allowed}
        aria-pressed={view.selected?.id === row.id} onClick={() => {
          setPick(null); operation.selectClass(row);
          if (mode === "mark" && pending.learner) void operation.searchLearners(pending.learner);
          else {
            setPending({ ...emptyAttendanceIntake, batch: row.batchName });
            if (mode === "roster") void operation.searchLearners(null);
          }
        }}>Choose {row.batchName} at {new Date(row.startUtc).toLocaleString()}{row.deliveryMode && ` · ${row.deliveryMode}`}{row.roomName && ` · ${row.roomName}`}</button>)}</div>
      {!view.classes.rows.length && <p>{view.classWindow ? "No assigned classes start in this schedule window." : "No assigned class matched. Correct the batch name or open Manual Attendance."}</p>}
      {view.classes.hasMore && <p>{view.classWindow ? "More classes are available in the Teacher portal." : "More matches exist. Give a more specific batch name."}</p>}
    </section>}
    {view.roster && <section className={styles.financeTurn} aria-label="Enrolled learner matches"><h3>Enrolled learners{view.workspace && view.selected ? ` · ${view.selected.batchName}` : ""}</h3>
      <div className={styles.financeActions}>{view.roster.rows.map(row => {
        const duplicate = view.workspace && view.roster!.rows.some(other => other !== row && other.name.toLowerCase() === row.name.toLowerCase());
        const uniqueCode = row.studentNumber?.trim() && !view.roster!.rows.some(other => other !== row && other.studentNumber?.trim().toLowerCase() === row.studentNumber?.trim().toLowerCase());
        const reference = uniqueCode ? row.studentNumber : duplicate ? row.id : null;
        return <button key={row.id} type="button" disabled={!allowed} aria-pressed={resolved?.id === row.id} onClick={() => select(row)}
          style={duplicate && !uniqueCode ? { overflowWrap: "anywhere" } : undefined}>Choose {row.name}{reference && ` · ${reference}`}</button>;
      })}</div>
      {!view.roster.rows.length && <p>No enrolled learner matched. Correct the name; another learner will not be selected automatically.</p>}
      {view.roster.hasMore && <p>Showing the first {view.roster.rows.length} matches. Give the learner’s full name to narrow the search.</p>}
    </section>}
    {resolved && view.roster?.rows.includes(resolved) && view.selected && pending.status && <section className={styles.financeTurn} aria-label="Collected attendance details">
      <h3>Attendance to review</h3><p>{view.selected.batchName} · {resolved.name} · {pending.status}</p><p>Note: {pending.notes || "None"}</p>
      <button type="button" disabled={!allowed} onClick={() => void operation.prepare(resolved, pending.status!, pending.notes ?? "")}>Review attendance</button>
    </section>}
  </div>;
}
