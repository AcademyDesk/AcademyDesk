import type { AttendanceStatus } from "./penta-teacher-attendance";

export const attendanceQuestionProtocol = "academy-attendance-question.v1";
const workspaceQuestionProtocol = "academy-teacher-workspace-question.v1";
export type AttendanceExpected = "batch_name" | "learner_name" | "attendance" | null;
export type AttendanceIntake = { batch: string | null; learner: string | null; status: AttendanceStatus | null; notes: string | null; hint: string | null };
export const emptyAttendanceIntake: AttendanceIntake = { batch: null, learner: null, status: null, notes: null, hint: null };
export type AttendanceQuestion = { kind: "details" | "clarify" | "unavailable" | "cancel"; batchName: string | null; learnerName: string | null;
  statusQuote: string | null; notesQuote: string | null; sessionHint: string | null; clearNotesQuote: string | null };
const obj = (v: unknown): v is Record<string, unknown> => v !== null && typeof v === "object" && !Array.isArray(v);
const keys = (v: Record<string, unknown>, names: string[]) => Object.keys(v).sort().join() === names.sort().join();
function spans(text: string, value: string) {
  const rows: [number, number][] = [], word = (s: string | undefined) => !!s && /[\p{L}\p{N}]/u.test(s);
  for (let i = text.indexOf(value); i >= 0; i = text.indexOf(value, i + 1))
    if ((!word(text[i - 1]) || !word(value[0])) && (!word(text[i + value.length]) || !word(value[value.length - 1]))) rows.push([i, i + value.length]);
  return rows;
}
export function attendanceStatus(quote: string | null): AttendanceStatus | null {
  const value = quote?.toLowerCase();
  return value && ["present", "here", "attended", "was here", "is here", "attended the lesson"].includes(value) ? "Present" :
    value && ["absent", "not here", "was not here", "wasn't here", "did not attend", "didn't attend", "missed", "missed the lesson"].includes(value) ? "Absent" : null;
}
function explicitNote(text: string) {
  let value = /(?:^|\s)(?:note|notes)\s*:\s*([^\r\n]+)$/i.exec(text)?.[1].trim();
  if (!value) return null;
  if (value.length >= 2 && value[0] === value.at(-1) && ["'", '"'].includes(value[0])) value = value.slice(1, -1);
  return value || null;
}
export function attendanceQuestionReady(value: unknown) {
  return obj(value) && keys(value, ["protocol", "requiresConfirmation"]) && value.protocol === attendanceQuestionProtocol && value.requiresConfirmation === true;
}
export function teacherWorkspaceReady(value: unknown) {
  return obj(value) && keys(value, ["protocol", "requiresConfirmation", "workspaceProtocol"]) &&
    value.protocol === attendanceQuestionProtocol && value.requiresConfirmation === true && value.workspaceProtocol === workspaceQuestionProtocol;
}
const workspaceKinds = ["next-class", "upcoming-classes", "roster", "attendance", "clarify", "unavailable"] as const;
export type TeacherWorkspaceIntent = { kind: typeof workspaceKinds[number]; batchName: string | null };

export function teacherWorkspaceIntent(value: unknown, request: string, text: string): TeacherWorkspaceIntent {
  if (!obj(value) || !keys(value, ["protocol", "requestId", "intent"]) || value.protocol !== workspaceQuestionProtocol ||
      value.requestId !== request || !obj(value.intent) || !keys(value.intent, ["kind", "batchName"])) throw Error("Unverified Teacher intent.");
  const { kind, batchName } = value.intent;
  if (!workspaceKinds.some(allowed => allowed === kind) || batchName !== null && (kind !== "roster" ||
      typeof batchName !== "string" || batchName.trim().length < 2 || batchName.length > 80 ||
      /[\u0000-\u001f\u007f-\u009f]/.test(batchName) || /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(batchName) ||
      !spans(text, batchName).length)) throw Error("Unverified Teacher intent.");
  return value.intent as TeacherWorkspaceIntent;
}
export function attendanceQuestion(value: unknown, request: string, text: string): AttendanceQuestion {
  const fail = () => Error("Unverified attendance interpretation.");
  if (!obj(value) || !keys(value, ["protocol", "requestId", "plan"]) || value.protocol !== attendanceQuestionProtocol || value.requestId !== request || !obj(value.plan)) throw fail();
  const p = value.plan;
  if (!keys(p, ["kind", "batchName", "learnerName", "statusQuote", "notesQuote", "sessionHint", "clearNotesQuote"]) ||
      !["details", "clarify", "unavailable", "cancel"].includes(String(p.kind))) throw fail();
  const values = [p.batchName, p.learnerName, p.statusQuote, p.notesQuote, p.sessionHint, p.clearNotesQuote];
  if (p.kind !== "details") { if (values.some(v => v !== null)) throw fail(); return p as AttendanceQuestion; }
  const note = explicitNote(text); if (note !== null && p.notesQuote !== note) throw fail();
  for (const [i, v] of values.entries()) if (!(v === null || typeof v === "string" && v.trim() && v.length <= (i === 3 ? 500 : 80) &&
    !/[\u0000-\u001f\u007f-\u009f]/.test(v) && spans(text, v).length)) throw fail();
  for (const name of [p.batchName, p.learnerName]) if (typeof name === "string" && /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(name)) throw fail();
  const occupied = [p.batchName,p.learnerName,p.notesQuote,note].flatMap(name=>typeof name === "string" ? spans(text,name) : []);
  const supplied = (phrases: string[]) => phrases.some(phrase=>Array.from(text.matchAll(new RegExp("(?<![\\p{L}\\p{N}_])"+phrase+"(?![\\p{L}\\p{N}_])","giu")))
    .some(m=>!occupied.some(([a,b])=>a<=m.index! && m.index!+m[0].length<=b)));
  if (p.statusQuote === null && supplied(["present","here","attended","was here","is here","attended the lesson","absent","not here","was not here","wasn't here","did not attend","didn't attend","missed","missed the lesson"])) throw fail();
  if (p.clearNotesQuote === null && supplied(["no note","no notes","remove the note","remove the notes","clear the note","clear the notes"])) throw fail();
  if (typeof p.statusQuote === "string") {
    if (!attendanceStatus(p.statusQuote)) throw fail();
    const names = [p.batchName, p.learnerName,p.notesQuote,note].flatMap(name => typeof name === "string" ? spans(text, name) : []);
    if (!spans(text, p.statusQuote).some(([s, e]) => !names.some(([a, b]) => a <= s && e <= b) &&
      !/(?:^|\W)(?:not|never|wasn't|isn't|didn't)\s+$/i.test(text.slice(Math.max(0, s - 30), s)))) throw fail();
  }
  if (p.clearNotesQuote !== null && (p.notesQuote !== null || typeof p.clearNotesQuote !== "string" ||
      !["no note", "no notes", "remove the note", "remove the notes", "clear the note", "clear the notes"].includes(p.clearNotesQuote.toLowerCase()))) throw fail();
  return p as AttendanceQuestion;
}
export function mergeAttendanceIntake(old: AttendanceIntake, p: AttendanceQuestion): AttendanceIntake {
  if (p.kind === "cancel") return { ...emptyAttendanceIntake };
  if (p.kind !== "details") return old;
  const changedBatch = p.batchName !== null && p.batchName !== old.batch;
  const changedLearner = p.learnerName !== null && p.learnerName !== old.learner;
  return { batch: p.batchName ?? old.batch, learner: p.learnerName ?? old.learner, status: attendanceStatus(p.statusQuote) ?? old.status,
    notes: p.clearNotesQuote !== null ? null : p.notesQuote ?? (changedLearner || changedBatch ? null : old.notes), hint: p.sessionHint ?? (changedBatch ? null : old.hint) };
}
export function expectedAttendanceField(value: AttendanceIntake, learnerResolved = true): AttendanceExpected {
  return !value.batch ? "batch_name" : !value.learner || !learnerResolved ? "learner_name" : !value.status ? "attendance" : null;
}
