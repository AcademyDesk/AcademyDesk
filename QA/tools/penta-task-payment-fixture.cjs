"use strict";
// Invented transport only; not model or SQL evidence.
const a=require("node:assert/strict"),{id}=require("./penta-task-fixture.cjs");
const copy=x=>JSON.parse(JSON.stringify(x));
function fixture(options={}){
 const kind='payments',tool='AcademyDesk.Payment.Record',conversation=id(2),calls=[],ops=new Map(),expiresAtUtc='2030-01-01T00:00:00Z';let effects=0,version=0,turn;
 const plan={invoiceId:id(12),invoiceNumber:'INV-2029-100',currency:'INR',amountExact:options.amount??'400.00',balanceBeforeExact:options.amount??'400.00',balanceAfterExact:'0.00',method:'UPI'};
 const tasks=()=>[{id:'change',tool_key:tool,revision:1,fields:{InvoiceId:{kind:'reference',value:id(12)}},depends_on:[],issues:[],status:effects?'succeeded':'ready-for-host-validation',execution_enabled:false}];
 async function respond(path,method,body){calls.push({path,method,body:copy(body??null)});const root='/tasks/conversations/'+conversation;
  if(path==='/tasks/catalog')return{protocol:'academy-task-dialogue.v1',executionEnabled:false,operationTools:[tool]};
  if(path==='/tasks/conversations')return{conversationId:conversation,version:0,expiresAtUtc};
  if(path===root+'/turns'){turn={conversationId:conversation,requestId:body.requestId,version:++version,kind:'DRAFT',message:'Review the payment receipt.',inputText:body.text,tasks:tasks(),protocol:'academy-task-dialogue.v1',executionEnabled:false};return copy(turn);}
  if(path===root)return{conversationId:conversation,version,expiresAtUtc,turns:turn?[copy(turn)]:[],currentTasks:tasks(),pendingRequestId:null,hasMore:false};
  if(path.startsWith(root+'/turns/'))return copy(turn);
  const parts=path.split('/'),request=parts[5],action=parts[6];let op=ops.get(request);
  if(action==='prepare'){op={requestId:request,stepId:'change',contextVersion:version,planRevision:1,stepRevision:1,revision:1,status:'Prepared',payloadHash:'a'.repeat(64),expiresAtUtc,tool,plan:copy(plan),labels:{student:'Riya Menon'},approvalId:null,receipt:null};ops.set(request,op);}
  if(action==='approve'){a.equal(body.intent,'ApproveRecordReceivedPayment');op.status='Authorized';op.revision++;op.approvalId=id(21);}
  if(action==='execute'){a.equal(body.approvalId,id(21));effects++;op.status='Succeeded';op.revision++;op.receipt={receiptId:id(22),auditId:id(23),completedAtUtc:'2026-12-19T12:00:00Z',paymentId:id(30),invoiceId:plan.invoiceId,amountExact:plan.amountExact,currency:plan.currency,remainingBalanceExact:plan.balanceAfterExact,method:plan.method};if(options.lose)throw Error('Discarded reply after real fixture effect');}
  if(action==='cancel'){op.status='Cancelled';op.revision++;}
  const result=copy(op);return options.change?options.change(result,action??'read'):result;
 }
 return{kind,tool,conversation,calls,respond,effects:()=>effects};
}
module.exports={createPaymentFixture:fixture};
