'use strict';
const {test}=require('node:test'),a=require('node:assert/strict'),fs=require('node:fs');
const ts=require(process.env.QA_WEB_TYPESCRIPT||'../../apps/web/node_modules/typescript');
const {id,createFixture}=require('./penta-task-fixture.cjs');
function load(name,imports={}){const m={exports:{}};const js=ts.transpileModule(fs.readFileSync('apps/web/src/lib/'+name+'.ts','utf8'),{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText;new Function('require','module','exports',js)(key=>{if(!(key in imports))throw Error(key);return imports[key]},m,m.exports);return m.exports;}
const channel=load('penta-onboarding-channel',{'./api':{}}), contract=load('penta-chat-contract');
const mini=load('penta-mini-conversation',{'./penta-onboarding-channel':channel,'./penta-chat-contract':contract});
const query=load('penta-query-conversation',{'./penta-onboarding-channel':channel,'./penta-chat-contract':contract,'./penta-mini-conversation':mini});
const lib=load('penta-task-conversation',{'./penta-onboarding-channel':channel,'./penta-query-conversation':query});
function setup(server=createFixture(),storageMap=new Map(),settings={}){
 let view,seq=60,current=true;
 const storage={getItem:k=>storageMap.get(k)??null,setItem:(k,v)=>{if(settings.storageFailure)throw Error('Storage unavailable');storageMap.set(k,v)},removeItem:k=>storageMap.delete(k)};
 const driver=lib.createTaskConversation({academyId:server.academy,epoch:'synthetic-epoch',current:()=>current,signal:new AbortController().signal,
  send:async(path,method,body)=>{const reply=await server.respond(path,method,body);return Response.json(reply.body,{status:reply.status??200})}},()=>storage,v=>view=v,()=>id(seq++));
 return{server,driver,storageMap,view:()=>view,close:()=>{current=false}};
}
async function save(f,key){const step=f.view().tasks.find(t=>t.id===key);await f.driver.act(step,'prepare');await f.driver.act(step,'approve');await f.driver.act(step,'execute');}

test('teacher-only and empty catalogs negotiate independently of student operations',()=>{
 const valid={protocol:'academy-task-dialogue.v1',executionEnabled:false,operationTools:['AcademyDesk.Teacher.Create']};
 a.deepEqual(lib.taskCatalogTools(valid),valid.operationTools);a.deepEqual(lib.taskCatalogTools({...valid,operationTools:[]}),[]);
});
for(const bad of ['protocol','execution','unknown','duplicate'])test('catalog rejects '+bad+' before presenting actions',()=>{
 const v={protocol:'academy-task-dialogue.v1',executionEnabled:false,operationTools:['AcademyDesk.Teacher.Create']};
 if(bad==='protocol')v.protocol='unverified';if(bad==='execution')v.executionEnabled=true;if(bad==='unknown')v.operationTools=['unknown'];if(bad==='duplicate')v.operationTools.push(v.operationTools[0]);
 a.equal(lib.taskCatalogTools(v),null);
});

test('teacher creation has its own approval intent, receipt and verified batch reference',async()=>{
 const f=setup(createFixture({teacher:true}));await f.driver.initialise();await f.driver.send('Create Meera Sen and her teaching group.');
 a.equal(f.view().tasks[1].status,'waiting-for-dependencies');const step=f.view().tasks[0];await f.driver.act(step,'prepare');
 a.equal(f.view().operations[0].label,'Meera Sen');a.deepEqual(f.view().operations[0].referenceLabels,{BranchId:'Central campus'});
 await f.driver.act(step,'approve');a.equal(f.server.calls.findLast(c=>c.path.endsWith('/approve')).body.intent,'CreateTeacherWithoutAccount');await f.driver.act(step,'execute');
 a.equal(f.view().operations[0].recordId,id(103));a.equal(f.view().tasks[1].status,'ready-for-host-validation');await save(f,'batches');
 a.deepEqual(f.server.effects,{teachers:1,batches:1});a.equal(f.view().operations.find(o=>o.kind==='batches').fields.teacherId,id(103));
 a.doesNotMatch([...f.storageMap.values()].join(),/Meera|Sen|Central campus|payloadHash|approvalId/);
});
test('lost teacher success recovers by GET without another creation',async()=>{
 const f=setup(createFixture({teacher:true,loseExecute:'teachers'}));await f.driver.initialise();await f.driver.send('Create Meera Sen.');await save(f,'teachers');
 a.equal(f.view().phase,'unknown');const posts=f.server.calls.filter(c=>c.method==='POST').length;f.driver.dispose();const resumed=setup(f.server,f.storageMap);await resumed.driver.initialise();
 a.equal(resumed.view().phase,'idle');a.equal(resumed.view().operations[0].recordId,id(103));a.equal(f.server.effects.teachers,1);a.equal(f.server.calls.filter(c=>c.method==='POST').length,posts);
});
test('teacher recovery cannot accept a substituted student receipt',async()=>{
 const f=setup(createFixture({teacher:true,changeReply:(v,action)=>{if(action==='execute'){v.receipt.studentId=v.receipt.teacherId;delete v.receipt.teacherId;}return v;}}));
 await f.driver.initialise();await f.driver.send('Create Meera Sen.');await save(f,'teachers');a.equal(f.view().phase,'unknown');a.ok(!f.view().operations.some(o=>o.status==='Succeeded'));
});
test('teacher branch review cannot silently change while approving',async()=>{
 const server=createFixture({teacher:true}),f=setup(server);await f.driver.initialise();await f.driver.send('Create Meera Sen.');const step=f.view().tasks[0];await f.driver.act(step,'prepare');
 [...server.operations.values()][0].branchLabel='Different campus';await f.driver.act(step,'approve');a.equal(f.view().phase,'unknown');a.equal(f.server.effects.teachers,0);
});

test('batch review and GET-only recovery keep host names with exact reference IDs',async()=>{
 const f=setup();await f.driver.initialise();await f.driver.send('Create a batch.');await save(f,'students');
 const step=f.view().tasks.find(t=>t.id==='batches');await f.driver.act(step,'prepare');
 const reviewed=f.view().operations.find(o=>o.kind==='batches');
 a.deepEqual(reviewed.referenceLabels,{courseId:'Mathematics',branchId:'Central campus',teacherId:'Meera Sen'});
 a.equal(reviewed.fields.courseId,id(8));a.equal(reviewed.fields.branchId,id(9));a.equal(reviewed.fields.teacherId,id(11));
 a.doesNotMatch([...f.storageMap.values()].join(),/Mathematics|Central campus|Meera Sen/);
 const posts=f.server.calls.filter(c=>c.method==='POST').length;f.driver.dispose();const resumed=setup(f.server,f.storageMap);await resumed.driver.initialise();
 a.equal(f.server.calls.filter(c=>c.method==='POST').length,posts);a.deepEqual(resumed.view().operations.find(o=>o.kind==='batches').referenceLabels,reviewed.referenceLabels);
});
for(const bad of ['blank','oversized','foreign-label','missing-course','changed','removed'])test('batch '+bad+' labels cannot be presented as verified approval',async()=>{
 const server=createFixture(),f=setup(server);await f.driver.initialise();await f.driver.send('Create a batch.');
 const step=f.view().tasks.find(t=>t.id==='batches');await f.driver.act(step,'prepare');
 const value=[...server.operations.values()][0];
 if(bad==='blank')value.labels.teacher=' ';
 if(bad==='oversized')value.labels.course='a'.repeat(301);
 if(bad==='foreign-label'){value.details.teacherId=null;value.labels.teacher='Unrelated teacher';}
 if(bad==='missing-course')delete value.labels.course;
 if(bad==='changed')value.labels.course='Different course';
 if(bad==='removed')delete value.labels;
 await f.driver.act(step,'approve');a.equal(f.view().phase,'unknown');a.equal(f.view().operations[0].status,'Prepared');a.equal(server.effects.batches,0);
});
test('legacy batch host without labels retains exact IDs and explicit review',async()=>{
 const server=createFixture(),original=server.respond;server.respond=async(...args)=>{const reply=await original(...args);if(reply.body?.details)delete reply.body.labels;return reply;};
 const f=setup(server);await f.driver.initialise();await f.driver.send('Create a batch.');await f.driver.act(f.view().tasks.find(t=>t.id==='batches'),'prepare');
 a.equal(f.view().phase,'idle');a.equal(f.view().operations[0].referenceLabels,undefined);a.equal(f.view().operations[0].fields.courseId,id(8));
});

for(const code of [400,409,422])test('declined fresh prepare '+code+' does not poison reload of completed work',async()=>{
 const server=createFixture(),original=server.respond;server.respond=async(path,method,body)=>path.includes('/batches/')&&path.endsWith('/prepare')?{status:code,body:{message:'That batch name is already in use.'}}:original(path,method,body);
 const f=setup(server);await f.driver.initialise();await f.driver.send('Create student, batch and enrollment.');await save(f,'students');
 await f.driver.act(f.view().tasks.find(t=>t.id==='batches'),'prepare');a.equal(f.view().phase,'idle');a.equal(f.view().notice,'That batch name is already in use.');
 f.driver.dispose();const resumed=setup(server,f.storageMap);const posts=server.calls.filter(c=>c.method==='POST').length;await resumed.driver.initialise();
 a.equal(resumed.view().phase,'idle');a.equal(server.calls.filter(c=>c.method==='POST').length,posts);a.equal(resumed.view().operations.length,1);a.equal(resumed.view().operations[0].status,'Succeeded');a.equal(server.effects.students,1);a.equal(server.effects.batches,0);
});
test('server failure during fresh preparation retains the unknown operation pointer',async()=>{
 const server=createFixture(),original=server.respond;server.respond=async(path,method,body)=>path.includes('/batches/')&&path.endsWith('/prepare')?{status:500,body:{message:'Unavailable'}}:original(path,method,body);
 const f=setup(server);await f.driver.initialise();await f.driver.send('Create a batch.');await f.driver.act(f.view().tasks.find(t=>t.id==='batches'),'prepare');
 a.equal(f.view().phase,'unknown');a.ok([...f.storageMap.values()].some(raw=>JSON.parse(raw).operations.some(o=>o.kind==='batches')));
});
test('rejected execution keeps its existing approved operation recoverable',async()=>{
 const server=createFixture(),original=server.respond;server.respond=async(path,method,body)=>path.includes('/batches/')&&path.endsWith('/execute')?{status:400,body:{message:'That batch name is already in use.'}}:original(path,method,body);
 const f=setup(server);await f.driver.initialise();await f.driver.send('Create a batch.');const step=f.view().tasks.find(t=>t.id==='batches');await f.driver.act(step,'prepare');await f.driver.act(step,'approve');await f.driver.act(step,'execute');
 a.equal(f.view().operations[0].status,'Authorized');f.driver.dispose();const resumed=setup(server,f.storageMap);await resumed.driver.initialise();a.equal(resumed.view().phase,'idle');a.equal(resumed.view().operations[0].status,'Authorized');a.equal(server.effects.batches,0);
});
test('one conversation completes three individually approved actions with derived dependency status',async()=>{
 const f=setup();await f.driver.initialise();await f.driver.send('Create a student, batch and enrollment.');
 await save(f,'students');await save(f,'batches');await save(f,'enrollments');
 a.deepEqual(f.server.effects,{students:1,batches:1,enrollments:1});a.ok(f.view().tasks.every(t=>t.status==='succeeded'));
 a.equal(f.server.calls.filter(c=>c.path.endsWith('/turns')).length,1);a.equal(f.view().operations.length,3);
 const persisted=[...f.storageMap.values()].join();a.doesNotMatch(persisted,/Anika|Shah|DateOfBirth|payloadHash|approvalId|password/);
});
for(const key of ['students','batches','enrollments'])test('lost '+key+' success is GET-recovered without repeating mutation or prompt',async()=>{
 const server=createFixture({loseExecute:key}),f=setup(server);await f.driver.initialise();await f.driver.send('Create student, batch, enrollment.');
 for(const k of ['students','batches','enrollments']){await save(f,k);if(k===key)break;}
 a.equal(f.view().phase,'unknown');const posts=server.calls.filter(c=>c.method==='POST').length;
 f.driver.dispose();const resumed=setup(server,f.storageMap);await resumed.driver.initialise();
 a.equal(resumed.view().phase,'idle');a.equal(server.effects[key],1);a.equal(server.calls.filter(c=>c.method==='POST').length,posts);
 a.ok(resumed.view().operations.some(o=>o.kind===key&&o.status==='Succeeded'));
});
test('simultaneous prompt submissions create one session and one planner turn',async()=>{
 const f=setup();await f.driver.initialise();await Promise.all([f.driver.send('First prompt'),f.driver.send('Second prompt')]);
 a.equal(f.server.calls.filter(c=>c.path==='/tasks/conversations').length,1);a.equal(f.server.calls.filter(c=>c.path.endsWith('/turns')).length,1);
});
test('prepared action blocks editing until explicit cancellation',async()=>{
 const f=setup();await f.driver.initialise();await f.driver.send('Create a student.');const step=f.view().tasks[0];await f.driver.act(step,'prepare');
 const before=f.server.calls.length;a.equal(await f.driver.send('Change it now'),false);a.equal(f.server.calls.length,before);
 await f.driver.act(step,'cancel');a.equal(f.view().operations[0].status,'Cancelled');a.equal(await f.driver.send('Change the pending details'),true);
});
for(const bad of ['hash','request','receipt','credential'])test('malformed '+bad+' cannot become a verified action result',async()=>{
 const server=createFixture({changeReply:(v,action)=>{if(action!=='execute')return v;if(bad==='hash')v.payloadHash='b'.repeat(64);if(bad==='request')v.requestId=id(999);if(bad==='receipt')v.receipt=null;if(bad==='credential')v.fields.StudentTemporaryPassword={kind:'text',value:'synthetic-forbidden'};return v;}});
 const f=setup(server);await f.driver.initialise();await f.driver.send('Create student.');await save(f,'students');
 a.equal(f.view().phase,'unknown');a.ok(!f.view().operations.some(o=>o.status==='Succeeded'));
});
test('current-session loss suppresses late records and future dispatch',async()=>{
 const f=setup();await f.driver.initialise();const before=f.server.calls.length;f.close();a.equal(await f.driver.send('Create student.'),false);a.equal(f.server.calls.length,before);
});
test('foreign or malformed stored cursor is purged without a scoped recovery read',async()=>{
 const map=new Map([['academydesk.penta.task-recovery.v1',JSON.stringify({academy:id(999),epoch:'synthetic-epoch',conversation:id(2),expires:'2030-01-01T00:00:00Z',operations:[]})]]);
 const f=setup(createFixture(),map);await f.driver.initialise();a.equal(map.size,0);a.equal(f.server.calls.length,1);
});
test('unavailable recovery storage prevents prepare from dispatching',async()=>{
 const flags={},f=setup(createFixture(),new Map(),flags);await f.driver.initialise();await f.driver.send('Create student.');flags.storageFailure=true;
 const before=f.server.calls.length;await f.driver.act(f.view().tasks[0],'prepare');a.equal(f.server.calls.length,before);a.equal(f.view().phase,'unknown');
});
test('pending approval expiry retains completed parents and permits fresh review',async()=>{
 const options={},f=setup(createFixture(options));await f.driver.initialise();await f.driver.send('Create student and batch.');await save(f,'students');
 const batch=f.view().tasks.find(t=>t.id==='batches');await f.driver.act(batch,'prepare');options.expire='batches';await f.driver.act(batch,'approve');
 a.equal(f.view().phase,'idle');a.ok(f.view().operations.some(o=>o.kind==='students'&&o.status==='Succeeded'));
 a.ok(f.view().operations.some(o=>o.kind==='batches'&&o.status==='Expired'));a.ok(f.storageMap.size>0);a.equal(f.server.effects.students,1);
 options.expire=null;await f.driver.act(f.view().tasks.find(t=>t.id==='batches'),'prepare');a.equal(f.view().operations.find(o=>o.kind==='batches').status,'Prepared');
});

const {createUnifiedFixture:unifiedFixture}=require('./penta-unified-fixture.cjs');
test('unified read retains current tasks and never creates an operation automatically',async()=>{
 const f=setup(unifiedFixture());await f.driver.initialise();a.equal(f.view().unified,true);
 await f.driver.send('Create the synthetic task');const tasks=f.view().tasks;
 await f.driver.send('Read synthetic teachers');a.deepEqual(f.view().tasks,tasks);
 a.equal(f.view().turns.at(-1).query.result.entity,'teacher');a.equal(f.view().operations.length,0);
 a.deepEqual(f.server.effects,{students:0,batches:0,enrollments:0});
});
test('unified discarded read restores shared transcript using GET only',async()=>{
 const f=setup(unifiedFixture(undefined,true));await f.driver.initialise();await f.driver.send('Read synthetic teachers');a.equal(f.view().phase,'unknown');
 const posts=f.server.calls.filter(c=>c.method==='POST').length;await f.driver.recover();
 a.equal(f.view().phase,'idle');a.equal(f.view().turns.at(-1).query.result.entity,'teacher');a.equal(f.server.calls.filter(c=>c.method==='POST').length,posts);
});
for(const bad of ['request','version','source','message','foreign-data'])test('unified rejects unverified nested read '+bad,async()=>{
 const f=setup(unifiedFixture(q=>{if(bad==='request')q.requestId=id(999);if(bad==='version')q.version++;if(bad==='source')q.result.records[0].sourcePath='https://example.invalid';if(bad==='message')q.message='Different';if(bad==='foreign-data')q.result.records[0].privateNotes='forbidden';return q;}));
 await f.driver.initialise();await f.driver.send('Read synthetic teachers');a.equal(f.view().phase,'unknown');a.equal(f.view().turns.length,0);a.equal(f.view().operations.length,0);
});
