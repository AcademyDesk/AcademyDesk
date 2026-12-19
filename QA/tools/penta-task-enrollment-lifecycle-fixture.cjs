"use strict";
// Invented transport only; not model or SQL evidence.
const a=require("node:assert/strict"),{id}=require("./penta-task-fixture.cjs");
const copy=x=>JSON.parse(JSON.stringify(x));
function fixture(transfer=false,options={}){
 const kind=transfer?'enrollment-transfers':'enrollment-updates',tool=({"enrollment-updates":"AcademyDesk.Enrollment.Update","enrollment-transfers":"AcademyDesk.Enrollment.Transfer"})[kind],conversation=id(2),calls=[],ops=new Map(),expiresAtUtc='2030-01-01T00:00:00Z';let effects=0,version=0,turn;
 const change={tool,enrollmentId:id(10),studentId:id(11),sourceBatchId:id(12),currentStatus:'Active',status:transfer?'Active':'Paused',endDate:null,lifecycleReason:transfer?null:'Summer break',targetBatchId:transfer?id(13):null,transferDate:transfer?'2026-12-20':null};
 const tasks=()=>[{id:'change',tool_key:tool,revision:1,fields:{EnrollmentId:{kind:'reference',value:id(10)}},depends_on:[],issues:[],status:effects?'succeeded':'ready-for-host-validation',execution_enabled:false}];
 async function respond(path,method,body){calls.push({path,method,body:copy(body??null)});const root='/tasks/conversations/'+conversation;
  if(path==='/tasks/catalog')return{protocol:'academy-task-dialogue.v1',executionEnabled:false,operationTools:[tool]};
  if(path==='/tasks/conversations')return{conversationId:conversation,version:0,expiresAtUtc};
  if(path===root+'/turns'){turn={conversationId:conversation,requestId:body.requestId,version:++version,kind:'DRAFT',message:'Review the requested enrollment change.',inputText:body.text,tasks:tasks(),protocol:'academy-task-dialogue.v1',executionEnabled:false};return copy(turn);}
  if(path===root)return{conversationId:conversation,version,expiresAtUtc,turns:turn?[copy(turn)]:[],currentTasks:tasks(),pendingRequestId:null,hasMore:false};
  if(path.startsWith(root+'/turns/'))return copy(turn);
  const parts=path.split('/'),request=parts[5],action=parts[6];let op=ops.get(request);
  if(action==='prepare'){op={requestId:request,stepId:'change',contextVersion:version,planRevision:1,stepRevision:1,revision:1,status:'Prepared',payloadHash:'a'.repeat(64),expiresAtUtc,change:copy(change),labels:{student:'Leela Rao',sourceBatch:'Algebra Morning',targetBatch:transfer?'Algebra Evening':null},approvalId:null,receipt:null};ops.set(request,op);}
  if(action==='approve'){a.equal(body.intent,transfer?'ApproveEnrollmentTransfer':'ApproveEnrollmentUpdate');op.status='Authorized';op.revision++;op.approvalId=id(21);}
  if(action==='execute'){a.equal(body.approvalId,id(21));effects++;op.status='Succeeded';op.revision++;op.receipt={receiptId:id(22),auditId:id(23),completedAtUtc:'2026-12-19T12:00:00Z',enrollment:{id:transfer?id(30):id(10),studentId:id(11),batchId:transfer?id(13):id(12),status:change.status,startDate:transfer?'2026-12-20':'2026-01-01',endDate:null}};if(options.lose)throw Error('Discarded reply after real fixture effect');}
  if(action==='cancel'){op.status='Cancelled';op.revision++;}
  const result=copy(op);return options.change?options.change(result,action??'read'):result;
 }
 return{kind,tool,conversation,calls,respond,effects:()=>effects};
}
module.exports={createLifecycleFixture:fixture};
