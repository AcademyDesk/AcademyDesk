'use strict';
// Actual authenticated HTTP and SELECT-only evidence against one owned fixture.
const a=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto');
const checks=['identity-owner','identity-academyadmin','identity-teacher','identity-student','identity-guardian','identity-platformowner',
 'denied-teacher','denied-student','denied-guardian','denied-platformowner','denied-foreign-tenant','teacher-source','teacher-turn',
 'teacher-subject','student-correction','exact-balances','batch-source','calendar-source','attendance-source','receipt-recovery',
 'encrypted-audit','ledger-unchanged','ai-outage','manual-save-during-outage','history-after-outage','actor-bound-recovery'];
async function verify({fixture,password,folder,capture,select,stopCore,expectedSource}){
 a.equal(fixture.synthetic,true);a.equal(fixture.queryMode,true);a.equal(fixture.api,'http://127.0.0.1:54999');
 const rows=[],tokens={},output=path.join(folder,'host-checks.json');let current;
 const save=(extra={})=>fs.writeFileSync(output,JSON.stringify({passed:false,checks:rows,...extra},null,2));
 const step=async(id,fn)=>{current=id;a.equal(id,checks[rows.length]);const began=Date.now();await fn();rows.push({id,passed:true,milliseconds:Date.now()-began});save();};
 const call=async(url,method='GET',body,role='owner')=>{
  const r=await fetch(fixture.api+url,{method,redirect:'error',headers:{...(tokens[role]?{Authorization:'Bearer '+tokens[role]}:{}),...(body?{'Content-Type':'application/json'}:{})},body:body?JSON.stringify(body):undefined,signal:AbortSignal.timeout(135000)});
  const text=await r.text();let data=null;try{data=text?JSON.parse(text):null;}catch{throw Error('Application returned non-JSON');}return{status:r.status,data};
 };
 const root='/api/academies/'+fixture.academyId,query=root+'/penta/queries';
 const calls=()=>fs.existsSync(capture)?fs.readdirSync(capture).filter(x=>/^request-\d+[.]bin$/.test(x)).length:0;
 const snapshot=()=>select("SET NOCOUNT ON; SELECT (SELECT COUNT(*) FROM Students) students, JSON_QUERY((SELECT Currency,CONVERT(varchar(60),SUM(Amount)) total,COUNT(*) [rows] FROM Payments GROUP BY Currency ORDER BY Currency FOR JSON PATH)) payments, JSON_QUERY((SELECT Currency,CONVERT(varchar(60),SUM(TotalAmount)) total,COUNT(*) [rows] FROM Invoices GROUP BY Currency ORDER BY Currency FOR JSON PATH)) invoices FOR JSON PATH,WITHOUT_ARRAY_WRAPPER");
 let session,last,before,teacherIds;
 const turn=async text=>{
  const r=await call(query+'/conversations/'+session.conversationId+'/turns','POST',{requestId:crypto.randomUUID(),expectedVersion:last?.version||0,text});
  a.equal(r.status,201,'Protected turn HTTP');last=r.data;return last;
 };
 const result=(receipt,entity)=>{a.equal(receipt.kind,'RESULT');a.equal(receipt.result?.entity,entity);return receipt.result.records;};
 try{
  for(const role of ['owner','academyadmin','teacher','student','guardian','platformowner'])await step('identity-'+role,async()=>{
   const r=await call('/api/auth/login?useCookies=false','POST',{email:role+'@demo.example.invalid',password},'anonymous');a.equal(r.status,200,'Real Identity login');a.ok(typeof r.data?.accessToken==='string'&&r.data.accessToken.length>20,'Missing bearer');tokens[role]=r.data.accessToken;a.equal((await call('/api/auth/session','GET',undefined,role)).status,200);
  });
  for(const role of ['teacher','student','guardian','platformowner'])await step('denied-'+role,async()=>{
   const n=calls();a.ok([403,404].includes((await call(query+'/health','GET',undefined,role)).status));a.equal(calls(),n);
  });
  await step('denied-foreign-tenant',async()=>{const n=calls();a.ok([403,404].includes((await call('/api/academies/'+fixture.foreignAcademyId+'/penta/queries/health')).status));a.equal(calls(),n);});
  await step('teacher-source',async()=>{
   const r=await call(root+'/teachers');a.equal(r.status,200);teacherIds=r.data.map(x=>x.id).sort();a.deepEqual(teacherIds,[...fixture.teacherIds].sort());before=snapshot();
   const created=await call(query+'/conversations','POST');a.equal(created.status,201);session=created.data;
  });
  await step('teacher-turn',async()=>{const r=result(await turn('Show teachers'),'teacher');a.deepEqual(r.map(x=>x.id).sort(),teacherIds);a.ok(r.every(x=>!('email'in x)&&!('phone'in x)));});
  await step('teacher-subject',async()=>{const r=result(await turn('Keep only subject Mathematics.'),'teacher');a.equal(r.length,1);a.ok(r[0].subjects.includes('Mathematics'));});
  await step('student-correction',async()=>{const r=result(await turn('Now show students called Anika.'),'student');a.equal(r.length,1);a.equal(r[0].id,fixture.learnerId);});
  await step('exact-balances',async()=>{const r=result(await turn('Does this learner have any unpaid balance?'),'student-fees');a.equal(r.length,1);a.equal(r[0].id,fixture.learnerId);a.deepEqual(Object.fromEntries(r[0].balances.map(x=>[x.currency,x.outstandingExact])),{EUR:'90071992547409.91',INR:'5750.00',USD:'0.01'});});
  await step('batch-source',async()=>{const r=result(await turn('Show batches'),'batch');a.deepEqual(r.map(x=>x.id).sort(),[...fixture.batchIds].sort());});
  await step('calendar-source',async()=>{
   const r=result(await turn('Show classes on '+new Intl.DateTimeFormat('en-GB',{timeZone:'Asia/Kolkata',day:'numeric',month:'long',year:'numeric'}).format(new Date())+'.'),'session');a.equal(r.length,1);a.equal(r[0].id,fixture.classId);a.ok(r[0].schedule);
  });
  await step('attendance-source',async()=>{const r=result(await turn('Show saved absences for today.'),'attendance');a.equal(r.length,1);a.equal(r[0].attendance.status,'Absent');});
  await step('receipt-recovery',async()=>{const n=calls(),r=await call(query+'/conversations/'+session.conversationId+'/turns/'+last.requestId);a.equal(r.status,200);a.deepEqual(r.data,last);a.equal(calls(),n);});
  await step('encrypted-audit',async()=>{
   const v=select("SET NOCOUNT ON; SELECT (SELECT COUNT(*) FROM PentaMiniTurns WHERE ProtectedReceipt IS NOT NULL) receipts,(SELECT COUNT(*) FROM AuditLogs WHERE Action LIKE 'PentaQuery%' AND JSON_VALUE(MetadataJson,'$.querySourceSha256')='"+expectedSource+"') sourced,(SELECT COUNT(*) FROM PentaMiniSessions WHERE PendingRequestId IS NOT NULL) pending FOR JSON PATH,WITHOUT_ARRAY_WRAPPER");a.equal(v.receipts,7);a.ok(v.sourced>=7);a.equal(v.pending,0);
  });
  await step('ledger-unchanged',async()=>a.deepEqual(snapshot(),before));
  await step('ai-outage',async()=>{const n=calls();await stopCore();const r=await turn('Show teachers');a.equal(r.kind,'ERROR');a.equal(r.result,null);a.equal(calls(),n);a.deepEqual(snapshot(),before);});
  await step('manual-save-during-outage',async()=>{
   const r=await call(root+'/students','POST',{firstName:'D96',lastName:'Manual Save',email:null,phone:null,branchId:null,dateOfBirth:null});a.equal(r.status,201);a.match(r.data.id,/^[0-9a-f-]{36}$/);const read=await call(root+'/students');a.equal(read.status,200);a.ok(read.data.some(x=>x.id===r.data.id));const after=snapshot();a.equal(after.students,before.students+1);a.deepEqual(after.payments,before.payments);a.deepEqual(after.invoices,before.invoices);
  });
  await step('history-after-outage',async()=>{const n=calls(),r=await call(query+'/conversations/'+session.conversationId);a.equal(r.status,200);a.equal(r.data.turns.length,8);a.equal(r.data.pendingRequestId,null);a.equal(calls(),n);});
  await step('actor-bound-recovery',async()=>{const n=calls(),r=await call(query+'/conversations/'+session.conversationId+'/turns/'+last.requestId,'GET',undefined,'academyadmin');a.ok([403,404].includes(r.status));a.equal(calls(),n);});
  a.equal(rows.length,checks.length);save({passed:true,modelCalls:calls(),synthetic:true,azure:false});return{executed:rows.length,passed:rows.length,unrun:[],accepted:true};
 }catch(error){save({failedCheck:current,error:String(error.message).slice(0,1500)});return{executed:rows.length+1,passed:rows.length,unrun:checks.slice(rows.length+1),accepted:false,failedCheck:current};}
}
module.exports={checks,verify};
