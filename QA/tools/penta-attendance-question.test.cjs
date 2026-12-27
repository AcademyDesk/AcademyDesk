const {test}=require('node:test'),assert=require('node:assert/strict'),fs=require('fs');
const ts=require(process.env.QA_WEB_TYPESCRIPT||'../../apps/web/node_modules/typescript');
const moduleValue={exports:{}};new Function('module','exports',ts.transpileModule(fs.readFileSync('apps/web/src/lib/penta-attendance-question.ts','utf8'),{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText)(moduleValue,moduleValue.exports);
const q=moduleValue.exports,ref='00000000-1111-4111-8111-111111111111',text='Riya Menon was not here in Guitar Foundations.';
const plan=patch=>({kind:'details',batchName:'Guitar Foundations',learnerName:'Riya Menon',statusQuote:'was not here',notesQuote:null,sessionHint:null,clearNotesQuote:null,...patch});
const wire=p=>({protocol:q.attendanceQuestionProtocol,requestId:ref,plan:p});
const parse=(p,t=text)=>q.attendanceQuestion(wire(p),ref,t);
test('exact negated mark and schema are verified without defaults',()=>{
 assert.equal(q.attendanceStatus(parse(plan()).statusQuote),'Absent');
 for(const patch of [{learnerName:'Invented'},{learnerName:'Riya M'},{statusQuote:'here'},{statusQuote:'Late'},{sessionHint:'tomorrow'},{role:'Owner'},{notesQuote:'invented'}])assert.throws(()=>parse(plan(patch)));
 assert.throws(()=>q.attendanceQuestion({...wire(plan()),requestId:'foreign'},ref,text));
 assert.throws(()=>q.attendanceQuestion({...wire(plan()),tenantId:ref},ref,text));
 assert.equal(q.mergeAttendanceIntake(q.emptyAttendanceIntake,parse(plan({statusQuote:null}),"Riya Menon in Guitar Foundations.")).status,null);
});
test('name and note status words never become marks',()=>{
 assert.throws(()=>parse(plan({learnerName:'Present Rao',statusQuote:'Present'}),'Present Rao in Guitar Foundations'));
 assert.throws(()=>parse(plan({statusQuote:'Present',notesQuote:'Present'}),'Riya Menon in Guitar Foundations. Note: Present'));
 assert.throws(()=>parse(plan({statusQuote:'present'}),'Riya Menon was not present in Guitar Foundations.'));
});
test('explicit optional notes keep punctuation and cannot be silently dropped',()=>{
 const t=text+' Note: "Train delay."';assert.equal(parse(plan({notesQuote:'Train delay.'}),t).notesQuote,'Train delay.');
 assert.throws(()=>parse(plan(),text+' Note: '+ 'x'.repeat(501)));
 for(const note of [null,'Train delay','late'])assert.throws(()=>parse(plan({notesQuote:note}),t));
});
test('all supported statuses map deterministically',()=>{
 for(const v of ['present','here','attended','was here','is here','attended the lesson'])assert.equal(q.attendanceStatus(v),'Present');
 for(const v of ['absent','not here','was not here',"wasn't here",'did not attend',"didn't attend",'missed','missed the lesson'])assert.equal(q.attendanceStatus(v),'Absent');
 for(const v of [null,'','Late','Excused'])assert.equal(q.attendanceStatus(v),null);
});
test('corrections preserve missing details, clear notes across targets and never confirm',()=>{
 let value=q.mergeAttendanceIntake(q.emptyAttendanceIntake,plan({notesQuote:'old note',sessionHint:'Monday'}));
 assert.deepEqual(value,{batch:'Guitar Foundations',learner:'Riya Menon',status:'Absent',notes:'old note',hint:'Monday'});
 const only=p=>plan({batchName:null,learnerName:null,statusQuote:null,...p});
 value=q.mergeAttendanceIntake(value,only({statusQuote:'Present'}));assert.equal(value.notes,'old note');assert.equal(value.status,'Present');
 value=q.mergeAttendanceIntake(value,only({learnerName:'Mira Shah'}));assert.equal(value.notes,null);assert.equal(value.batch,'Guitar Foundations');
 value=q.mergeAttendanceIntake({...value,notes:'private',hint:'Monday'},only({batchName:'Piano Foundations'}));assert.equal(value.notes,null);assert.equal(value.hint,null);
 assert.equal(q.mergeAttendanceIntake(value,only({kind:'clarify'})),value);
 assert.equal(q.mergeAttendanceIntake(value,only({kind:'unavailable'})),value);
 assert.deepEqual(q.mergeAttendanceIntake(value,only({kind:'cancel'})),q.emptyAttendanceIntake);
});
test('explicit note removal cannot simultaneously set a note',()=>{
 const clear=plan({batchName:null,learnerName:null,statusQuote:null,clearNotesQuote:'No note'});
 assert.equal(q.mergeAttendanceIntake({...q.emptyAttendanceIntake,notes:'private'},parse(clear,'No note')).notes,null);
 assert.throws(()=>parse({...clear,notesQuote:'No note'},'No note'));
});
test('missing field hints ask only for required details and readiness requires confirmation',()=>{
 let value={...q.emptyAttendanceIntake};assert.equal(q.expectedAttendanceField(value),'batch_name');
 value.batch='Guitar';assert.equal(q.expectedAttendanceField(value),'learner_name');
 value.learner='Riya';assert.equal(q.expectedAttendanceField(value),'attendance');value.status='Absent';assert.equal(q.expectedAttendanceField(value),null);
 assert.equal(q.expectedAttendanceField(value,false),'learner_name');
 assert.equal(q.expectedAttendanceField({...value,status:null},false),'learner_name');
 assert.equal(q.attendanceQuestionReady({protocol:q.attendanceQuestionProtocol,requiresConfirmation:true}),true);
 assert.equal(q.attendanceQuestionReady({protocol:q.attendanceQuestionProtocol,requiresConfirmation:false}),false);
 assert.equal(q.attendanceQuestionReady({protocol:q.attendanceQuestionProtocol,requiresConfirmation:true,role:'Admin'}),false);
});
for(const kind of ['clarify','unavailable','cancel'])test(kind+' cannot carry partial changes',()=>{
 const p=plan({kind,batchName:null,learnerName:null,statusQuote:null});assert.equal(parse(p).kind,kind);
 assert.throws(()=>parse({...p,learnerName:'Riya Menon'}));
});

test('explicit mark or note-removal omission cannot reuse stale intake values',()=>{
 assert.throws(()=>parse(plan({statusQuote:null})));
 assert.throws(()=>parse(plan(),text+' No note'));
});
