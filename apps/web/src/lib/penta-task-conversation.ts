import { validQueryReceipt, type QueryReceipt } from "./penta-query-conversation";
import { readPentaJson } from "./penta-onboarding-channel";

export const taskTools = { students: "AcademyDesk.StudentOnboarding.Create", teachers: "AcademyDesk.Teacher.Create", batches: "AcademyDesk.Batch.Create", enrollments: "AcademyDesk.Enrollment.Create", "enrollment-updates": "AcademyDesk.Enrollment.Update", "enrollment-transfers": "AcademyDesk.Enrollment.Transfer", "class-sessions": "AcademyDesk.ClassSession.Create", "class-reschedules": "AcademyDesk.ClassSession.Reschedule", payments: "AcademyDesk.Payment.Record" } as const;
export type TaskKind = keyof typeof taskTools;
type Bag = Record<string, unknown>;
export type TaskStep = { id: string; tool_key: string; revision: number; fields: Record<string, { kind: string; value: string | number | boolean }>;
  depends_on: string[]; issues: { field: string | null; code: string; message: string }[]; status: string; execution_enabled: false };
export type TaskTurn = { conversationId: string; requestId: string; version: number; kind: string; message: string; inputText: string; tasks: TaskStep[]; query?: QueryReceipt };
type OperationPointer = { kind: TaskKind; request: string; step: string };
type Pointer = { academy: string; epoch: string; conversation: string; expires: string; turn?: string; operations: OperationPointer[] };
export type TaskOperation = OperationPointer & { revision: number; payloadHash: string; approvalId: string | null;
  status: "Prepared" | "Authorized" | "Succeeded" | "Cancelled" | "Expired"; fields: Bag; referenceLabels?: Record<string, string>; label: string; receiptId: string | null; recordId: string | null };
export type TaskView = { unified?: boolean; available: boolean; busy: boolean; phase: "checking" | "idle" | "unknown" | "closed";
  conversation: string | null; version: number; turns: TaskTurn[]; tasks: TaskStep[]; operations: TaskOperation[]; tools: string[]; notice: string };
export const initialTaskView: TaskView = { available: false, busy: false, phase: "checking", conversation: null, version: 0, turns: [], tasks: [], operations: [], tools: [], notice: "Checking protected actions…" };
type Channel = { academyId: string; epoch: string; signal: AbortSignal; current: () => boolean;
  send: (path: string, method: string, body?: unknown) => Promise<Response> };
const pointerKey = "academydesk.penta.task-recovery.v1";
const object = (v: unknown): v is Bag => v !== null && typeof v === "object" && !Array.isArray(v);
const guid = (v: unknown): v is string => typeof v === "string" && /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/.test(v) && !/^0{8}-0{4}-0{4}-0{4}-0{12}$/.test(v);
const number = (v: unknown, maximum = 1000000): v is number => Number.isSafeInteger(v) && Number(v) >= 0 && Number(v) <= maximum;
const text = (v: unknown, max: number): v is string => typeof v === "string" && v.length <= max;
const date = (v: unknown): v is string => text(v, 48) && /Z$/.test(v) && Number.isFinite(Date.parse(v));
const ref = (v: unknown): v is string => text(v, 64) && /^[A-Za-z0-9][A-Za-z0-9_.:-]*$/.test(v);
export function taskCatalogTools(value: unknown): string[] | null {
  if (!object(value) || value.protocol !== "academy-task-dialogue.v1" || value.executionEnabled !== false || !Array.isArray(value.operationTools) ||
    value.operationTools.length > Object.keys(taskTools).length || new Set(value.operationTools).size !== value.operationTools.length ||
    !value.operationTools.every(v => Object.values(taskTools).some(key => key === v))) return null;
  return value.operationTools;
}
const kind = (v: unknown): v is TaskKind => v === "students" || v === "teachers" || v === "batches" || v === "enrollments" || v === "enrollment-updates" || v === "enrollment-transfers" || v === "class-sessions" || v === "class-reschedules" || v === "payments";
const safeField = (key: string) => /^[A-Za-z][A-Za-z0-9]{0,63}$/.test(key) && !/password|secret|token|username|role/i.test(key);
const fail = () => new Error("The saved outcome could not be verified. Check this same request before trying another action.");
class Rejected extends Error { constructor(public code: number, message: string) { super(message); } }
export function taskKind(tool: string): TaskKind | null { return (Object.keys(taskTools) as TaskKind[]).find(key => taskTools[key] === tool) ?? null; }
function steps(value: unknown): TaskStep[] {
  if (!Array.isArray(value) || value.length > 12) throw fail();
  const ids = new Set<string>();
  for (const s of value) {
    if (!object(s) || !ref(s.id) || ids.has(s.id) || !text(s.tool_key, 128) || !number(s.revision) || s.revision < 1 ||
      !object(s.fields) || Object.keys(s.fields).length > 40 || !Array.isArray(s.depends_on) || !s.depends_on.every(ref) ||
      !Array.isArray(s.issues) || s.issues.length > 40 || !s.issues.every(i => object(i) && (i.field === null || ref(i.field)) && text(i.code, 80) && text(i.message, 1000)) ||
      !["collecting", "waiting-for-dependencies", "ready-for-host-validation", "succeeded"].includes(String(s.status)) || s.execution_enabled !== false) throw fail();
    for (const [key, f] of Object.entries(s.fields)) if (!safeField(key) || !object(f) || !["text", "integer", "decimal", "boolean", "date", "reference"].includes(String(f.kind)) ||
      !(typeof f.value === "boolean" || typeof f.value === "number" && Number.isFinite(f.value) || text(f.value, 4000))) throw fail();
    ids.add(s.id);
  }
  return value as TaskStep[];
}
function turn(value: unknown, conversation: string): TaskTurn {
  if (!object(value) || value.conversationId !== conversation || !guid(value.requestId) || !number(value.version, 50) ||
    !text(value.kind, 64) || !text(value.message, 8000) || !text(value.inputText, 2000) || value.protocol !== "academy-task-dialogue.v1" || value.executionEnabled !== false) throw fail();
  if (value.query !== undefined && (!validQueryReceipt(value.query, conversation) || value.query.requestId !== value.requestId ||
      value.query.version !== value.version || value.query.inputText !== value.inputText || value.query.kind !== value.kind || value.query.message !== value.message)) throw fail();
  return { ...value, tasks: steps(value.tasks) } as TaskTurn;
}
const dateOnly = (value: unknown): value is string => typeof value === "string" && /^\d{4}-\d{2}-\d{2}$/.test(value) &&
  Number.isFinite(Date.parse(value)) && new Date(value).toISOString().slice(0, 10) === value;
function validateLifecycleChange(value: Bag, k: TaskKind) {
  const statuses = ["Active", "Waitlisted", "Completed", "Withdrawn", "Cancelled", "Paused"];
  if (Object.keys(value).sort().join() !== "currentStatus,endDate,enrollmentId,lifecycleReason,sourceBatchId,status,studentId,targetBatchId,tool,transferDate" ||
    value.tool !== taskTools[k] || !guid(value.enrollmentId) || !guid(value.studentId) || !guid(value.sourceBatchId) ||
    ![...statuses, "Transferred"].includes(String(value.currentStatus)) || !statuses.includes(String(value.status)) ||
    !(value.endDate === null || dateOnly(value.endDate)) || !(value.lifecycleReason === null || text(value.lifecycleReason, 1000) && value.lifecycleReason.trim())) throw fail();
  if (k === "enrollment-updates" ? value.targetBatchId !== null || value.transferDate !== null || value.status !== "Active" && !value.lifecycleReason
    : value.currentStatus !== "Active" || value.status !== "Active" || !guid(value.targetBatchId) || value.targetBatchId === value.sourceBatchId ||
      !dateOnly(value.transferDate) || value.endDate !== null || value.lifecycleReason !== null) throw fail();
}
function validateClassPlan(plan: Bag, creation: boolean) {
  if (Object.keys(plan).sort().join() !== "batchId,branchId,deliveryMode,endUtc,id,roomName,startUtc,status,teacherId" ||
    (creation ? plan.id !== "00000000-0000-0000-0000-000000000000" : !guid(plan.id)) || !guid(plan.batchId) ||
    !(plan.teacherId === null || guid(plan.teacherId)) || !(plan.branchId === null || guid(plan.branchId)) ||
    !date(plan.startUtc) || !date(plan.endUtc) || Date.parse(plan.endUtc) <= Date.parse(plan.startUtc) || plan.status !== "Scheduled" ||
    !["InPerson", "Online", "Hybrid"].includes(String(plan.deliveryMode)) || !(plan.roomName === null || text(plan.roomName, 120) && plan.roomName.trim())) throw fail();
  if (plan.deliveryMode !== "InPerson") {
    if (typeof plan.roomName !== "string") throw fail();
    try { const u = new URL(plan.roomName); if (u.protocol !== "https:" || !u.hostname || u.username || u.password) throw fail(); } catch { throw fail(); }
  }
}
const exactMoney = (v: unknown): v is string => typeof v === "string" && /^(?:0|[1-9][0-9]{0,15})[.][0-9]{2}$/.test(v);
function validatePaymentPlan(plan: Bag) {
  if (Object.keys(plan).sort().join() !== "amountExact,balanceAfterExact,balanceBeforeExact,currency,invoiceId,invoiceNumber,method" ||
    !guid(plan.invoiceId) || !text(plan.invoiceNumber, 200) || !plan.invoiceNumber.trim() ||
    typeof plan.currency !== "string" || !/^[A-Z]{3}$/.test(plan.currency) ||
    !exactMoney(plan.amountExact) || plan.amountExact === "0.00" || !exactMoney(plan.balanceBeforeExact) || !exactMoney(plan.balanceAfterExact) ||
    !["Cash", "Offline", "UPI", "BankTransfer", "Card", "Cheque"].includes(String(plan.method))) throw fail();
}
function operation(value: unknown, pointer: OperationPointer, old?: TaskOperation): TaskOperation {
  if (!object(value) || value.requestId !== pointer.request || value.stepId !== pointer.step || !number(value.revision) || value.revision < 1 ||
    !number(value.contextVersion, 50) || !number(value.planRevision) || !number(value.stepRevision) || !date(value.expiresAtUtc) ||
    !text(value.payloadHash, 64) || !/^[a-f0-9]{64}$/.test(value.payloadHash) || !["Prepared", "Authorized", "Succeeded", "Cancelled"].includes(String(value.status)) ||
    value.approvalId !== null && !guid(value.approvalId) || old && (old.payloadHash !== value.payloadHash || Number(value.revision) < old.revision ||
      old.approvalId !== null && old.approvalId !== value.approvalId || old.status === "Succeeded" && value.status !== "Succeeded")) throw fail();
  if (["Authorized", "Succeeded"].includes(String(value.status)) && !guid(value.approvalId)) throw fail();
  const lifecycle = pointer.kind === "enrollment-updates" || pointer.kind === "enrollment-transfers";
  const payment = pointer.kind === "payments";
  const classSession = pointer.kind === "class-sessions" || pointer.kind === "class-reschedules";
  const source = payment || classSession ? value.plan : pointer.kind === "students" || pointer.kind === "teachers" ? value.fields : pointer.kind === "batches" ? value.details : lifecycle ? value.change : value.admission;
  if (!object(source) || Object.keys(source).length > 40 || Object.keys(source).some(key => !safeField(key))) throw fail();
  const fields = Object.fromEntries(Object.entries(source).filter(([key]) => !lifecycle || key !== "tool").map(([key, v]) => [key, object(v) && "kind" in v ? v.value : v]));
  if (Object.values(fields).some(v => !(v === null || typeof v === "boolean" || typeof v === "number" && Number.isFinite(v) || text(v, 4000)))) throw fail();
  if (payment) {
    if (value.tool !== taskTools.payments) throw fail();
    validatePaymentPlan(source);
    if (old && JSON.stringify(Object.keys(fields).sort().map(k => [k, fields[k]])) !== JSON.stringify(Object.keys(old.fields).sort().map(k => [k, old.fields[k]]))) throw fail();
  }
  if (lifecycle) validateLifecycleChange(source, pointer.kind);
  if (classSession) {
    if (value.tool !== taskTools[pointer.kind]) throw fail();
    validateClassPlan(source, pointer.kind === "class-sessions");
    fields.roomName = source.deliveryMode === "InPerson" ? source.roomName : null;
    fields.meetingLink = source.deliveryMode === "InPerson" ? null : source.roomName;
    if (pointer.kind === "class-sessions") delete fields.id;
    else { fields.sessionId = fields.id; delete fields.id; }
    if (old && JSON.stringify(Object.keys(fields).sort().map(k => [k, fields[k]])) !== JSON.stringify(Object.keys(old.fields).sort().map(k => [k, old.fields[k]]))) throw fail();
  }
  if (lifecycle && old && JSON.stringify(Object.keys(fields).sort().map(k => [k, fields[k]])) !== JSON.stringify(Object.keys(old.fields).sort().map(k => [k, old.fields[k]]))) throw fail();
  const label = payment && object(value.labels) ? `${source.invoiceNumber} · ${value.labels.student}` : pointer.kind === "students" ? value.studentName : pointer.kind === "teachers" ? value.teacherName : pointer.kind === "batches" ? source.name : classSession && object(value.labels) ? value.labels.batch : lifecycle && object(value.labels) ? `${value.labels.student} → ${value.labels.targetBatch ?? value.labels.sourceBatch}` : object(value.labels) ? `${value.labels.student} → ${value.labels.batch}` : null;
  if (!text(label, 1000)) throw fail();
  let referenceLabels: Record<string, string> | undefined;
  if (payment) {
    if (!object(value.labels) || Object.keys(value.labels).join() !== "student" || !text(value.labels.student, 300) || !value.labels.student.trim()) throw fail();
    referenceLabels = { invoiceId: `${source.invoiceNumber} · ${value.labels.student}` };
    if (old && JSON.stringify(old.referenceLabels) !== JSON.stringify(referenceLabels)) throw fail();
  }
  if (classSession) {
    if (!object(value.labels) || Object.keys(value.labels).sort().join() !== "batch,branch,teacher" || !text(value.labels.batch, 300) || !value.labels.batch.trim()) throw fail();
    referenceLabels = { batchId: value.labels.batch };
    for (const key of ["teacher", "branch"]) {
      const name = value.labels[key], id = source[`${key}Id`];
      if (id === null ? name !== null : !text(name, 300) || !name.trim()) throw fail();
      if (typeof name === "string") referenceLabels[`${key}Id`] = name;
    }
    if (pointer.kind === "class-reschedules") referenceLabels.sessionId = `${value.labels.batch} · existing class`;
    if (old && JSON.stringify(old.referenceLabels) !== JSON.stringify(referenceLabels)) throw fail();
  }
  if (pointer.kind === "teachers") {
    if (fields.BranchId !== undefined) {
      if (!guid(fields.BranchId) || !text(value.branchLabel, 300) || !value.branchLabel.trim()) throw fail();
      referenceLabels = { BranchId: value.branchLabel };
    } else if (value.branchLabel !== null) throw fail();
    if (old && JSON.stringify(old.referenceLabels) !== JSON.stringify(referenceLabels)) throw fail();
  }
  if (lifecycle) {
    if (!object(value.labels) || Object.keys(value.labels).sort().join() !== "sourceBatch,student,targetBatch" ||
      !text(value.labels.student, 300) || !value.labels.student.trim() || !text(value.labels.sourceBatch, 300) || !value.labels.sourceBatch.trim() ||
      (pointer.kind === "enrollment-transfers" ? !text(value.labels.targetBatch, 300) || !value.labels.targetBatch.trim() : value.labels.targetBatch !== null)) throw fail();
    referenceLabels = { enrollmentId: `${value.labels.student} · ${value.labels.sourceBatch} · ${source.currentStatus}`, studentId: value.labels.student, sourceBatchId: value.labels.sourceBatch };
    if (pointer.kind === "enrollment-transfers") referenceLabels.targetBatchId = value.labels.targetBatch as string;
    if (old && JSON.stringify(old.referenceLabels) !== JSON.stringify(referenceLabels)) throw fail();
  }
  if (pointer.kind === "enrollments") {
    if (!object(value.labels) || !text(value.labels.student, 300) || !text(value.labels.batch, 300)) throw fail();
    referenceLabels = { studentId: value.labels.student, batchId: value.labels.batch };
  }
  if (pointer.kind === "batches" && value.labels !== undefined && value.labels !== null) {
    if (!object(value.labels) || Object.keys(value.labels).some(k => !["course", "branch", "teacher"].includes(k))) throw fail();
    referenceLabels = {};
    for (const key of ["course", "branch", "teacher"]) {
      const id = fields[`${key}Id`], name = value.labels[key];
      if (key === "course" || id !== null && id !== undefined) {
        if (!guid(id) || !text(name, 300) || !name.trim()) throw fail();
        referenceLabels[`${key}Id`] = name;
      } else if (name !== null && name !== undefined) throw fail();
    }
    if (old?.referenceLabels && JSON.stringify(old.referenceLabels) !== JSON.stringify(referenceLabels)) throw fail();
  }
  if (pointer.kind === "batches" && old?.referenceLabels && !referenceLabels) throw fail();
  let recordId: string | null = null, receiptId: string | null = null;
  if (value.status === "Succeeded") {
    if (!object(value.receipt) || !guid(value.receipt.receiptId) || !guid(value.receipt.auditId) || !date(value.receipt.completedAtUtc)) throw fail();
    const record = payment ? value.receipt.paymentId : pointer.kind === "students" ? value.receipt.studentId : pointer.kind === "teachers" ? value.receipt.teacherId : pointer.kind === "batches" ? value.receipt.batchId : classSession && object(value.receipt.session) ? value.receipt.session.id : object(value.receipt.enrollment) ? value.receipt.enrollment.id : null;
    if (!guid(record) || old?.recordId && old.recordId !== record || old?.receiptId && old.receiptId !== value.receipt.receiptId) throw fail();
    if (pointer.kind === "enrollments" && (!object(value.receipt.enrollment) || value.receipt.enrollment.studentId !== source.studentId ||
      value.receipt.enrollment.batchId !== source.batchId || value.receipt.enrollment.startDate !== source.startDate || value.receipt.enrollment.status !== source.status)) throw fail();
    if (payment && (Object.keys(value.receipt).sort().join() !== "amountExact,auditId,completedAtUtc,currency,invoiceId,method,paymentId,receiptId,remainingBalanceExact" ||
      value.receipt.invoiceId !== source.invoiceId || value.receipt.amountExact !== source.amountExact || value.receipt.currency !== source.currency ||
      value.receipt.remainingBalanceExact !== source.balanceAfterExact || value.receipt.method !== source.method)) throw fail();
    if (classSession) {
      const row = value.receipt.session;
      if (!object(row)) throw fail();
      validateClassPlan(row, false);
      if (Object.keys(source).some(k => k === "id" ? pointer.kind === "class-reschedules" && row.id !== source.id : row[k] !== source[k])) throw fail();
    }
    if (lifecycle) {
      const row = value.receipt.enrollment;
      if (!object(row) || row.studentId !== source.studentId || row.batchId !== (source.targetBatchId ?? source.sourceBatchId) || row.status !== source.status ||
        !dateOnly(row.startDate) || !(row.endDate === null || dateOnly(row.endDate)) ||
        (pointer.kind === "enrollment-updates" ? row.id !== source.enrollmentId || row.endDate !== source.endDate
          : row.id === source.enrollmentId || row.startDate !== source.transferDate || row.endDate !== null)) throw fail();
    }
    recordId = record; receiptId = value.receipt.receiptId;
  } else if (value.receipt !== null) throw fail();
  return { ...pointer, revision: value.revision, payloadHash: value.payloadHash, approvalId: value.approvalId as string | null,
    status: value.status as TaskOperation["status"], fields, referenceLabels, label, recordId, receiptId };
}

/** One-shot host actions. Only UUID recovery cursors are persisted; never prompts,
 * personal details, approval hashes, credentials or model-supplied permissions. */
export function createTaskConversation(channel: Channel, storage: () => Storage, changed: (view: TaskView) => void, uuid = () => crypto.randomUUID()) {
  let view = initialTaskView, cursor: Pointer | null = null, disposed = false;
  const current = () => !disposed && !channel.signal.aborted && channel.current();
  function patch(value: Partial<TaskView>) { if (current()) { view = { ...view, ...value }; changed(view); } }
  function persist() { if (!current()) throw fail(); if (cursor) storage().setItem(pointerKey, JSON.stringify(cursor)); }
  async function call(path: string, method = "GET", body?: unknown) {
    if (!current()) throw fail();
    const response = await channel.send(path, method, body); if (!current()) { await response.body?.cancel(); throw fail(); }
    if (!response.ok) {
      let message = "This action was declined. Check its saved status or use Manual.";
      try { const value = await readPentaJson(response, channel.signal); if (object(value) && text(value.message, 1000) && value.message) message = value.message; } catch { /* Keep a safe explanation. */ }
      throw new Rejected(response.status, message);
    }
    if (method === "GET" && response.status !== 200 || ![200, 201].includes(response.status)) { await response.body?.cancel(); throw fail(); }
    const value = await readPentaJson(response, channel.signal); if (!current()) throw fail(); return value;
  }
  const route = () => { if (!cursor) throw fail(); return `/tasks/conversations/${cursor.conversation}`; };
  function denied(error: unknown) {
    if (!current()) return;
    const access = error instanceof Rejected && [401, 403, 410].includes(error.code);
    if (access) { storage().removeItem(pointerKey); cursor = null; patch({ ...initialTaskView, phase: "closed", notice: "Your current access or conversation expired. Sign in again or use Manual." }); }
    else patch({ busy: false, phase: error instanceof Rejected && [400, 409, 422].includes(error.code) ? "idle" : "unknown", notice: error instanceof Rejected ? error.message : fail().message });
  }
  async function history() {
    const value = await call(route());
    if (!cursor || !object(value) || value.conversationId !== cursor.conversation || !number(value.version, 50) || !date(value.expiresAtUtc) ||
      !Array.isArray(value.turns) || value.turns.length > 20 || typeof value.hasMore !== "boolean" || value.pendingRequestId !== null) throw fail();
    const turns = value.turns.map(v => turn(v, cursor!.conversation));
    patch({ conversation: cursor.conversation, version: value.version, turns, tasks: steps(value.currentTasks), phase: "idle" });
  }
  async function expired(p: OperationPointer) {
    // Operation expiry is not conversation expiry. Verify the still-authorized
    // conversation through GET before releasing only this unexecuted cursor.
    await history(); if (!cursor) throw fail();
    cursor.operations = cursor.operations.filter(o => o.request !== p.request); persist();
    const old = view.operations.find(o => o.request === p.request);
    const result: TaskOperation = { ...p, revision: 0, payloadHash: "", approvalId: null, fields: {}, label: "Expired pending action", receiptId: null, recordId: null,
      ...old, status: "Expired" };
    patch({ operations: [...view.operations.filter(o => o.request !== p.request), result], phase: "idle",
      notice: "This pending approval expired. Saved work is retained. Review the unfinished step again before saving it." });
  }
  async function recover() {
    if (view.busy || !cursor || !current()) return;
    patch({ busy: true });
    try {
      if (cursor.turn) {
        const recovered = turn(await call(route() + `/turns/${cursor.turn}`), cursor.conversation);
        if (recovered.requestId !== cursor.turn) throw fail(); delete cursor.turn; persist();
      }
      for (const p of cursor.operations) {
        try { const result = operation(await call(route() + `/${p.kind}/${p.request}`), p, view.operations.find(o => o.request === p.request));
          patch({ operations: [...view.operations.filter(o => o.request !== p.request), result] }); }
        catch (error) { if (error instanceof Rejected && error.code === 410) await expired(p); else throw error; }
      }
      await history(); patch({ notice: "Saved conversation and action status recovered. Nothing was sent again.", phase: "idle" });
    } catch (error) { denied(error); } finally { patch({ busy: false }); }
  }
  async function initialise() {
    try {
      const value = await call("/tasks/catalog");
      const tools = taskCatalogTools(value); if (tools === null) throw fail();
      patch({ unified: object(value) && value.unifiedConversationEnabled === true, available: tools.length > 0, tools, phase: "idle", notice: "" });
      const raw = storage().getItem(pointerKey); if (!raw) return;
      let p: unknown; try { p = JSON.parse(raw); } catch { storage().removeItem(pointerKey); return; }
      if (!object(p) || Object.keys(p).some(k => !["academy", "epoch", "conversation", "expires", "turn", "operations"].includes(k)) ||
        p.academy !== channel.academyId || p.epoch !== channel.epoch || !guid(p.conversation) || !date(p.expires) ||
        p.turn !== undefined && !guid(p.turn) || !Array.isArray(p.operations) || p.operations.length > 12 ||
        !p.operations.every(o => object(o) && Object.keys(o).every(k => ["kind", "request", "step"].includes(k)) && kind(o.kind) && guid(o.request) && ref(o.step))) { storage().removeItem(pointerKey); return; }
      cursor = p as Pointer; await recover();
    } catch (error) { denied(error); }
  }
  async function open() {
    const value = await call("/tasks/conversations", "POST");
    if (!object(value) || !guid(value.conversationId) || value.version !== 0 || !date(value.expiresAtUtc)) throw fail();
    cursor = { academy: channel.academyId, epoch: channel.epoch, conversation: value.conversationId, expires: value.expiresAtUtc, operations: [] };
    persist(); patch({ ...initialTaskView, busy: true, available: true, unified: view.unified, tools: view.tools, phase: "idle", conversation: cursor.conversation, notice: "" }); return true;
  }
  async function send(textValue: string) {
    if (!current() || view.busy || !view.available || view.phase !== "idle" || !textValue.trim() || textValue.length > 2000 || view.operations.some(o => ["Prepared", "Authorized"].includes(o.status))) return false;
    try {
      patch({ busy: true }); if (!cursor && !await open()) return false;
      const expected = view.version, request = uuid(); cursor!.turn = request; persist();
      const value = turn(await call(route() + "/turns", "POST", { requestId: request, expectedVersion: expected, text: textValue.trim() }), cursor!.conversation);
      if (value.requestId !== request || value.version !== expected + 1 || value.inputText !== textValue.trim()) throw fail();
      delete cursor!.turn; persist(); patch({ turns: [...view.turns, value], version: value.version, tasks: value.tasks, notice: "" }); return true;
    } catch (error) { denied(error); return false; } finally { patch({ busy: false }); }
  }
  async function act(step: TaskStep, action: "prepare" | "approve" | "execute" | "cancel") {
    const operationKind = taskKind(step.tool_key);
    if (!current() || view.busy || view.phase !== "idle" || !cursor || !operationKind || !view.tools.includes(step.tool_key)) return;
    const old = view.operations.find(o => o.step === step.id && !["Cancelled", "Expired"].includes(o.status));
    if (action !== "prepare" && !old || action === "prepare" && (step.status !== "ready-for-host-validation" || old) ||
      action === "approve" && old?.status !== "Prepared" || action === "execute" && old?.status !== "Authorized" ||
      action === "cancel" && !["Prepared", "Authorized"].includes(old?.status ?? "")) return;
    const p: OperationPointer = old ?? { kind: operationKind, request: uuid(), step: step.id };
    patch({ busy: true });
    try {
      cursor.operations = [...cursor.operations.filter(o => o.step !== step.id), { kind: p.kind, request: p.request, step: p.step }]; persist();
      const intent = operationKind === "payments" ? "ApproveRecordReceivedPayment" : operationKind === "students" ? "CreateStudentAndOptionalGuardianWithoutAccounts" : operationKind === "teachers" ? "CreateTeacherWithoutAccount" : operationKind === "batches" ? "ApproveBatchCreation" : operationKind === "enrollment-updates" ? "ApproveEnrollmentUpdate" : operationKind === "enrollment-transfers" ? "ApproveEnrollmentTransfer" : operationKind === "class-sessions" ? "ApproveClassSessionSchedule" : operationKind === "class-reschedules" ? "ApproveClassSessionReschedule" : "ApproveEnrollmentCreate";
      const body = action === "prepare" ? { expectedVersion: view.version, stepId: step.id } : {
        revision: old!.revision, payloadHash: old!.payloadHash, ...(action === "approve" ? { intent } : { approvalId: old!.approvalId }) };
      const result = operation(await call(route() + `/${p.kind}/${p.request}/${action}`, "POST", body), p, old);
      patch({ operations: [...view.operations.filter(o => o.step !== step.id), result], notice: result.status === "Succeeded" ? `${result.label} saved. Receipt verified.` : "" });
      await history();
    } catch (error) {
      // A definitive validation rejection created no fresh operation to recover.
      // Keep unknown replies and existing approved/saved operations recoverable.
      if (current() && cursor && action === "prepare" && !old && error instanceof Rejected && [400, 409, 422].includes(error.code)) {
        cursor.operations = cursor.operations.filter(o => o.request !== p.request);
        try { persist(); } catch (storageError) { denied(storageError); return; }
      }
      if (error instanceof Rejected && error.code === 410) { try { await expired(p); } catch (readError) { denied(readError); } }
      else denied(error);
    } finally { patch({ busy: false }); }
  }
  async function references(entity: "course" | "branch" | "teacher" | "enrollment" | "batch" | "class-batch" | "class-session" | "invoice", query: string) {
    if (!current() || !view.available || query.length > 80) return [];
    const v = await call(`/tasks/references?entity=${entity}&query=${encodeURIComponent(query)}`);
    if (!object(v) || v.entity !== entity || !Array.isArray(v.options) || v.options.length > 20 || !v.options.every(o => object(o) && guid(o.id) && text(o.label, 300))) throw fail();
    return v.options as { id: string; label: string }[];
  }
  return { initialise, start: async () => {
    if (!current() || view.busy || view.phase !== "idle" || view.operations.some(o => ["Prepared", "Authorized"].includes(o.status))) return false;
    patch({ busy: true }); try { return await open(); } catch (error) { denied(error); return false; } finally { patch({ busy: false }); }
  }, send, act, recover, references,
    dispose: () => { disposed = true; }, snapshot: () => view };
}
