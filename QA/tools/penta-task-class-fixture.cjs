"use strict";
// Invented transport only; not model or SQL evidence.
const a=require("node:assert/strict"),{id}=require("./penta-task-fixture.cjs");
const copy=x=>JSON.parse(JSON.stringify(x));
function fixture(move=false,options={}){
 const kind=move?'class-reschedules':'class-sessions',tool=({"class-sessions":"AcademyDesk.ClassSession.Create","class-reschedules":"AcademyDesk.ClassSession.Reschedule"})[kind],conversation=id(2),calls=[],ops=new Map(),expiresAtUtc='2030-01-01T00:00:00Z';let effects=0,version=0,turn;
 const plan={id:move?id(10):'00000000-0000-0000-0000-000000000000',batchId:id(12),teacherId:id(11),branchId:null,startUtc:'2029-12-20T10:00:00Z',endUtc:'2029-12-20T11:00:00Z',deliveryMode:move?'Online':'InPerson',roomName:move?'https://meet.example.invalid/class':'Studio A',status:'Scheduled'};
 const tasks=()=>[{id:'change',tool_key:tool,revision:1,fields:{BatchId:{kind:'reference',value:id(12)}},depends_on:[],issues:[],status:effects?'succeeded':'ready-for-host-validation',execution_enabled:false}];
 async function respond(path,method,body){calls.push({path,method,body:copy(body??null)});const root='/tasks/conversations/'+conversation;
  if(path==='/tasks/catalog')return{protocol:'academy-task-dialogue.v1',executionEnabled:false,operationTools:[tool]};
  if(path==='/tasks/conversations')return{conversationId:conversation,version:0,expiresAtUtc};
  if(path===root+'/turns'){turn={conversationId:conversation,requestId:body.requestId,version:++version,kind:'DRAFT',message:'Review the class schedule.',inputText:body.text,tasks:tasks(),protocol:'academy-task-dialogue.v1',executionEnabled:false};return copy(turn);}
  if(path===root)return{conversationId:conversation,version,expiresAtUtc,turns:turn?[copy(turn)]:[],currentTasks:tasks(),pendingRequestId:null,hasMore:false};
  if(path.startsWith(root+'/turns/'))return copy(turn);
  const parts=path.split('/'),request=parts[5],action=parts[6];let op=ops.get(request);
  if(action==='prepare'){op={requestId:request,stepId:'change',contextVersion:version,planRevision:1,stepRevision:1,revision:1,status:'Prepared',payloadHash:'a'.repeat(64),expiresAtUtc,tool,plan:copy(plan),labels:{batch:'Algebra Morning',teacher:'Leela Rao',branch:null},approvalId:null,receipt:null};ops.set(request,op);}
  if(action==='approve'){a.equal(body.intent,move?'ApproveClassSessionReschedule':'ApproveClassSessionSchedule');op.status='Authorized';op.revision++;op.approvalId=id(21);}
  if(action==='execute'){a.equal(body.approvalId,id(21));effects++;op.status='Succeeded';op.revision++;op.receipt={receiptId:id(22),auditId:id(23),completedAtUtc:'2026-12-19T12:00:00Z',session:{...copy(plan),id:move?id(10):id(30)}};if(options.lose)throw Error('Discarded reply after real fixture effect');}
  if(action==='cancel'){op.status='Cancelled';op.revision++;}
  const result=copy(op);return options.change?options.change(result,action??'read'):result;
 }
 return{kind,tool,conversation,calls,respond,effects:()=>effects};
}
module.exports={createClassFixture:fixture};
