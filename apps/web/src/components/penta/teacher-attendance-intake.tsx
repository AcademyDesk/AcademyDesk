"use client";

import { useEffect, useState } from "react";
import { emptyAttendanceIntake, expectedAttendanceField, mergeAttendanceIntake, type AttendanceIntake } from "@/lib/penta-attendance-question";
import { createTeacherAttendance, type AttendanceLearner, type AttendanceView } from "@/lib/penta-teacher-attendance";
import styles from "./role-penta-entry.module.css";

export default function TeacherAttendanceIntake({ operation, view, chosen }: {
  operation: ReturnType<typeof createTeacherAttendance>; view: AttendanceView; chosen: (learner: AttendanceLearner | null) => void;
}) {
  const [text, setText] = useState(""), [pending, setPending] = useState<AttendanceIntake>({ ...emptyAttendanceIntake });
  const [resolved, setResolved] = useState<AttendanceLearner | null>(null), [notice, setNotice] = useState("");
  const [turns, setTurns] = useState<{ text: string; message: string }[]>([]);
  const allowed = !view.pending && !view.pointer;
  useEffect(() => {
    const rows = view.roster;
    const exact = rows?.rows.filter(row => row.name.toLowerCase() === pending.learner?.toLowerCase()) ?? [];
    const one = rows && !rows.hasMore && exact.length === 1 ? exact[0] : null;
    setResolved(one); chosen(one);
  }, [view.roster, pending.learner, chosen]);
  function select(learner: AttendanceLearner) { setResolved(learner); chosen(learner); }
  async function ask() {
    if (!allowed || !text.trim()) return;
    const question = text.trim(); setText(""); setNotice("");
    const answer = await operation.interpret(question, expectedAttendanceField(pending, resolved !== null));
    if (!answer) return;
    let message = "";
    if (answer.kind === "unavailable") message = "This conversation prepares one Present or Absent mark. Bulk changes, other records and external messages are not available here. Your pending details are retained.";
    else if (answer.kind === "clarify") message = "Please describe one attendance mark, or give the class, learner or Present/Absent detail I asked for.";
    else {
      const next = mergeAttendanceIntake(pending, answer); setPending(next);
      if (answer.kind === "cancel") {
        setResolved(null); chosen(null); operation.resetOptions(); message = "Unsaved attendance details cleared. No attendance was saved.";
      } else {
        const changedBatch = next.batch !== pending.batch;
        const changedLearner = next.learner !== pending.learner;
        if (changedBatch || changedLearner) { setResolved(null); chosen(null); }
        if (next.batch && (changedBatch || !view.classes)) await operation.searchClasses(next.batch);
        else if (view.selected && next.learner && (changedLearner || !view.roster)) await operation.searchLearners(next.learner);
        message = "Details collected. Nothing is saved until you review and confirm the mark.";
      }
    }
    setNotice(message); setTurns(rows => [...rows.slice(-11), { text: question, message }]);
  }
  const missing = !pending.batch ? "Which class or batch is this for?" : !view.selected ? "Choose the matching assigned class and time below." :
    !pending.learner ? "Which enrolled learner should I mark?" : !resolved ? "Choose the matching enrolled learner below, or correct their name." :
    !pending.status ? "Should I mark this learner Present or Absent?" : "Review the exact details when you are ready. A note is optional.";
  return <div>
    <p><small>Private Mini intake · Review required</small></p>
    {turns.map((turn, i) => <div className={styles.financeTurn} key={i}><p><strong>You</strong> {turn.text}</p><p>{turn.message}</p></div>)}
    {notice && <p role="status">{notice}</p>}
    <p role="status">{missing}</p>
    <form className={styles.financeComposer} onSubmit={e => { e.preventDefault(); void ask(); }}>
      <label htmlFor="penta-attendance-ai-message">Message PENTA about attendance</label>
      <div className={styles.financeActions}><input id="penta-attendance-ai-message" autoComplete="off" maxLength={1000}
        value={text} disabled={!allowed} onChange={e => setText(e.currentTarget.value)} placeholder="Riya Menon missed Guitar Foundations."
      /><button type="submit" disabled={!allowed || !text.trim()}>Send</button></div>
    </form>
    {pending.hint && <p>Match the class to your requested time: <strong>{pending.hint}</strong>. Choose its actual date and time before review.</p>}
    {view.classes && <section className={styles.financeTurn} aria-label="Assigned class matches"><h3>Which class?</h3>
      <div className={styles.financeActions}>{view.classes.rows.map(row => <button key={row.id} type="button" disabled={!allowed}
        aria-pressed={view.selected?.id === row.id} onClick={() => {
          setResolved(null); chosen(null); operation.selectClass(row);
          if (pending.learner) void operation.searchLearners(pending.learner);
        }}>Choose {row.batchName} at {new Date(row.startUtc).toLocaleString()}</button>)}</div>
      {!view.classes.rows.length && <p>No assigned class matched. Correct the batch name or open Manual Attendance.</p>}
      {view.classes.hasMore && <p>More matches exist. Give a more specific batch name.</p>}
    </section>}
    {view.roster && <section className={styles.financeTurn} aria-label="Enrolled learner matches"><h3>Enrolled learners</h3>
      <div className={styles.financeActions}>{view.roster.rows.map(row => <button key={row.id} type="button" disabled={!allowed}
        aria-pressed={resolved?.id === row.id} onClick={() => select(row)}>Choose {row.name}</button>)}</div>
      {!view.roster.rows.length && <p>No enrolled learner matched. Correct the name; another learner will not be selected automatically.</p>}
      {view.roster.hasMore && <p>More matches exist. Give the learner’s full name.</p>}
    </section>}
    {resolved && view.roster?.rows.includes(resolved) && view.selected && pending.status && <section className={styles.financeTurn} aria-label="Collected attendance details">
      <h3>Attendance to review</h3><p>{view.selected.batchName} · {resolved.name} · {pending.status}</p><p>Note: {pending.notes || "None"}</p>
      <button type="button" disabled={!allowed} onClick={() => void operation.prepare(resolved, pending.status!, pending.notes ?? "")}>Review attendance</button>
    </section>}
  </div>;
}
