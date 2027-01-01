const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const ts = require(process.env.QA_WEB_TYPESCRIPT || '../../apps/web/node_modules/typescript');

function load(name, imports = {}) {
  const module = { exports: {} };
  const source = fs.readFileSync('apps/web/src/lib/' + name + '.ts', 'utf8');
  const { outputText } = ts.transpileModule(source, {
    compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 }
  });
  new Function('require', 'module', 'exports', outputText)(name => {
    if (!(name in imports)) throw Error('Unexpected dependency ' + name);
    return imports[name];
  }, module, module.exports);
  return module.exports;
}
const channel = load('penta-onboarding-channel', { './api': {} });
const enrollment = load('penta-enrollment-assistant');
const lib = load('penta-teacher-attendance', { './penta-onboarding-channel': channel, './penta-enrollment-assistant': enrollment, './penta-attendance-question': load('penta-attendance-question') });
const id = n => String(n).padStart(8, '0') + '-1111-4111-8111-111111111111';
const [academy, classId, batchId, learnerId, requestId] = [1, 2, 3, 4, 5].map(id);
const startUtc = '2026-11-15T09:00:00Z', expiresAtUtc = '2026-11-15T13:00:00Z';
const lesson = { id: classId, batchId, batchName: 'Piano rehearsal', startUtc };
const learner = { id: learnerId, name: 'Synthetic learner' };
const classes = { academyId: academy, sessionId: null, rows: [lesson], hasMore: false };
const roster = { academyId: academy, sessionId: classId, rows: [learner], hasMore: false };
const receipt = { id: id(6), auditId: id(7), attendanceId: id(8), markedAtUtc: startUtc, inAppQueued: 1 };
const pointer = { epoch: 'current', academyId: academy, sessionId: classId, requestId };
const draft = { requestId, classSessionId: classId, batchId, sessionStartUtc: startUtc, expiresAtUtc,
  payloadHash: 'b'.repeat(64), status: 'Prepared', receipt: null, change: { studentId: learnerId, status: 'Absent',
    notes: null, inAppMessage: 'Your attendance for the class has been marked Absent.' } };

function fixture({ lost = false, cached = false, conversation = false, workspace = false, interpretationFault = null } = {}) {
  const memory = new Map(), calls = [];
  const storage = { getItem: k => memory.get(k), setItem: (k, v) => memory.set(k, v), removeItem: k => memory.delete(k) };
  let view, outcome;
  const transport = {
    academyId: academy, epoch: pointer.epoch, signal: new AbortController().signal, current: () => true, invalidate() {},
    async send(path, method, body, workspaceRequest) {
      calls.push({ path, method, body });
      const response = (value, status = 200) => Response.json(value, { status, headers: { 'cache-control': cached ? 'public' : 'no-store' } });
      if (path === '/conversation-readiness') return conversation || workspace ? response({protocol:'academy-attendance-question.v1',requiresConfirmation:true,
        ...(workspace ? { workspaceProtocol: 'academy-teacher-workspace-question.v1' } : {})}) : response({},404);
      if (path === '/interpret') {
        if (interpretationFault === 'down') return response({},503);
        const plan={kind:'details',batchName:'Piano rehearsal',learnerName:null,statusQuote:null,notesQuote:null,sessionHint:null,clearNotesQuote:null};
        if (interpretationFault === 'invented') plan.learnerName='Invented learner';
        return response({protocol:'academy-attendance-question.v1',requestId:body.requestId,plan});
      }
      if (path === '/readiness') return response({ protocol: 'teacher-attendance.v1', academyId: academy, requiresConfirmation: true });
      if (path.startsWith('/sessions?q=')) return response(classes);
      if (workspaceRequest && path.startsWith('/classes/') && path.includes('/roster')) return response({ ...roster,
        protocol: 'teacher-workspace-read.v1', asOfUtc: startUtc, throughUtc: null, rows: [{ ...learner, studentNumber: 'S-001' }] });
      if (path.includes('/roster?')) return response(roster);
      if (path.endsWith('/confirm')) {
        outcome = { ...draft, status: 'Succeeded', receipt };
        if (lost) throw Error('lost confirmation');
        return response(outcome, 201);
      }
      if (method === 'PUT') { outcome = draft; return response(draft, 201); }
      return response(outcome);
    }
  };
  const driver = () => lib.createTeacherAttendance(transport, () => storage, value => { view = value; }, () => requestId,
    () => Date.parse(startUtc));
  const operation = driver();
  async function prepare() {
    await operation.initialise();
    await operation.searchClasses('Piano');
    operation.selectClass(view.classes.rows[0]);
    await operation.searchLearners('Synthetic');
    await operation.prepare(view.roster.rows[0], 'Absent', '');
  }
  return { memory, calls, driver, operation, prepare, view: () => view };
}

test('attendance prompt requires a batch name and never treats consent as a command', () => {
  for (const verb of ['Mark', 'Take', 'Record']) assert.equal(lib.attendancePrompt(verb + ' attendance for Piano'), 'Piano');
  assert.throws(() => lib.attendancePrompt('Yes, confirm the mark'));
  assert.throws(() => lib.attendancePrompt('Mark attendance'));
});

test('drop foreign, wrong-session, duplicate and private option fields', () => {
  assert.equal(lib.attendanceClasses(classes, academy).rows[0].id, classId);
  assert.equal(lib.attendanceRoster(roster, academy, classId).rows[0].id, learnerId);
  assert.throws(() => lib.attendanceRoster(roster, id(55), classId));
  assert.throws(() => lib.attendanceRoster(roster, academy, id(55)));
  assert.throws(() => lib.attendanceRoster({ ...roster, rows: [learner, learner] }, academy, classId));
  assert.throws(() => lib.attendanceRoster({ ...roster, rows: [{ ...learner, email: 'synthetic@example.invalid' }] }, academy, classId));
});

test('attendance replies require exact request, class, digest and queued notice outcome', () => {
  assert.equal(lib.attendanceDraft(draft, pointer).status, 'Prepared');
  for (const patch of [{ requestId: id(99) }, { classSessionId: id(99) }, { payloadHash: 'invalid' },
    { change: { ...draft.change, inAppMessage: 'Already delivered' } },
    { status: 'Succeeded', receipt: { ...receipt, inAppQueued: 2 } }])
    assert.throws(() => lib.attendanceDraft({ ...draft, ...patch }, pointer));
});

test('cached readiness never opens attendance', async () => {
  const f = fixture({ cached: true });
  await f.operation.initialise();
  assert.equal(f.view().ready, false);
  assert.deepEqual(f.calls.map(r => r.method), ['GET']);
});

test('a lost confirmation has one explicit write and GET-only recovery after reload', async () => {
  const f = fixture({ lost: true });
  await f.prepare();
  assert.deepEqual(f.calls.filter(r => r.method !== 'GET').map(r => r.method), ['PUT']);
  assert.deepEqual(JSON.parse(f.memory.get(lib.attendancePointer)), pointer);
  await f.operation.confirm(f.view().draft);
  assert.equal(f.view().phase, 'unknown');
  const before = f.calls.length;
  const post = f.calls.at(-1);
  assert.deepEqual(post.body, { payloadHash: draft.payloadHash, intent: 'ConfirmTeacherAttendanceAndQueueInApp' });
  f.operation.dispose();
  await f.driver().initialise();
  assert.equal(f.view().draft.receipt.id, receipt.id);
  assert.deepEqual(f.calls.slice(before).map(r => [r.method,r.path]), [
    ['GET','/readiness'], ['GET','/conversation-readiness'], ['GET','/sessions/'+classId+'/drafts/'+requestId]
  ]);
});

test('AI intake interprets once without preparing or saving, then clear preserves enabled mode',async()=>{
 const f=fixture({conversation:true});await f.operation.initialise();assert.equal(f.view().conversation,true);
 const answer=await f.operation.interpret('Piano rehearsal','batch_name');assert.equal(answer.batchName,'Piano rehearsal');
 assert.deepEqual(f.calls.filter(r=>r.method!=='GET').map(r=>[r.path,r.method]),[['/interpret','POST']]);
 assert.equal(f.memory.size,0);assert.equal(f.view().draft,null);
 await f.operation.searchClasses('Piano');f.operation.selectClass(f.view().classes.rows[0]);await f.operation.searchLearners('Synthetic');
 await f.operation.prepare(f.view().roster.rows[0],'Absent','');await f.operation.clear();assert.equal(f.view().conversation,true);
});
for(const interpretationFault of ['down','invented'])test('AI '+interpretationFault+' does not silently use guided parsing or create a draft',async()=>{
 const f=fixture({conversation:true,interpretationFault});await f.operation.initialise();
 assert.equal(await f.operation.interpret('Piano rehearsal','batch_name'),null);assert.equal(f.view().draft,null);assert.equal(f.memory.size,0);
 assert.deepEqual(f.calls.filter(r=>r.method!=='GET').map(r=>r.path),['/interpret']);
});
test('unavailable conversation mode never dispatches interpretation',async()=>{
 const f=fixture();await f.operation.initialise();assert.equal(f.view().conversation,false);assert.equal(await f.operation.interpret('Piano rehearsal',null),null);
 assert.equal(f.calls.some(r=>r.path==='/interpret'),false);
});

test('derived learner selection uses current exact matches without auto-selecting a partial or unknown name',()=>{
 const row=roster.rows[0];assert.equal(lib.resolveAttendanceLearner(roster,row.name,null),row);
 assert.equal(lib.resolveAttendanceLearner(roster,row.name.toUpperCase(),null),row);
 for(const q of [null,'Unknown','Synthetic'])assert.equal(lib.resolveAttendanceLearner(roster,q,null),null);
 assert.equal(lib.resolveAttendanceLearner({...roster,hasMore:true},row.name,null),null);
 assert.equal(lib.resolveAttendanceLearner({...roster,rows:[row,{...row,id:id(91)}]},row.name,null),null);
});
test('explicit learner choice must belong to the same current result and query',()=>{
 const current={...roster,rows:[learner,{id:id(92),name:'Synthetic second learner'}]};
 const pick={roster:current,query:'Synthetic',learner:current.rows[1]};
 assert.equal(lib.resolveAttendanceLearner(current,'Synthetic',pick),current.rows[1]);
 assert.equal(lib.resolveAttendanceLearner({...current},'Synthetic',pick),null);
 assert.equal(lib.resolveAttendanceLearner(current,'Changed',pick),null);
 assert.equal(lib.resolveAttendanceLearner(null,'Synthetic',pick),null);
 assert.equal(lib.resolveAttendanceLearner(current,'Synthetic',{...pick,learner:{...pick.learner}}),null);
});

test('workspace roster retains duplicate names and rejects a foreign session or private fields', () => {
  const page = { ...roster, protocol: 'teacher-workspace-read.v1', asOfUtc: startUtc, throughUtc: null,
    rows: [{ ...learner, studentNumber: 'S-001' }, { ...learner, id: id(42), studentNumber: 'S-042' }] };
  const records = lib.teacherRosterPage(page, academy, classId);
  assert.equal(lib.resolveAttendanceLearner(records, learner.name, null), null);
  const selected = records.rows[1];
  assert.equal(lib.resolveAttendanceLearner(records, learner.name, { roster: records, query: learner.name, learner: selected }).studentNumber, 'S-042');
  assert.throws(() => lib.teacherRosterPage(page, academy, id(88)));
  assert.throws(() => lib.teacherRosterPage({ ...page, rows: [{ ...page.rows[0], contact: 'private' }] }, academy, classId));
});

test('a previously prepared review blocks new workspace reads and routes until recovered or dismissed', async () => {
  const f = fixture({ lost: true, workspace: true });
  await f.prepare();
  assert.equal(f.view().workspace, true);
  await f.operation.confirm(f.view().draft);
  const calls = f.calls.length;
  await f.operation.upcomingClasses(false);
  await f.operation.searchLearners(null);
  assert.equal(await f.operation.routeWorkspace('Who is enrolled?'), null);
  assert.equal(f.calls.length, calls);
  assert.equal(f.view().phase, 'unknown');
});
