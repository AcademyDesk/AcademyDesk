'use strict';
// Invented frontend transport fixture only; never domain/model acceptance.
const id = n => String(n).padStart(8, '0') + '-1111-4111-8111-111111111111';
const clone = v => JSON.parse(JSON.stringify(v));
function createFixture(options = {}) {
  const academy=id(1), conversation=id(2), expires='2030-01-01T00:00:00Z', calls=[], operations=new Map(), turns=[];
  const effects=options.teacher?{teachers:0,batches:0}:{students:0,batches:0,enrollments:0};let version=0;
  const tools=options.teacher?{teachers:'AcademyDesk.Teacher.Create',batches:'AcademyDesk.Batch.Create'}:{students:'AcademyDesk.StudentOnboarding.Create',batches:'AcademyDesk.Batch.Create',enrollments:'AcademyDesk.Enrollment.Create'};
  const field=(kind,value)=>({kind,value});
  function tasks(){return Object.entries(tools).map(([kind,tool],i)=>({id:kind,tool_key:tool,revision:1,fields:kind==='teachers'?{FirstName:field('text','Meera'),LastName:field('text','Sen'),BranchId:field('reference',id(9))}:kind==='students'?{StudentFirstName:field('text','Anika'),StudentLastName:field('text','Shah'),DateOfBirth:field('date','2000-01-01')}:kind==='batches'?{Name:field('text','Mathematics group'),CourseId:field('reference',id(8)),Capacity:field('integer',8)}:{},bindings:kind==='enrollments'?{StudentId:{step_id:'students',output:'StudentId'},BatchId:{step_id:'batches',output:'BatchId'}}:options.teacher&&kind==='batches'?{TeacherId:{step_id:'teachers',output:'TeacherId'}}:{},depends_on:kind==='enrollments'?['students','batches']:options.teacher&&kind==='batches'?['teachers']:[],issues:[],status:effects[kind]?'succeeded':options.teacher&&kind==='batches'&&!effects.teachers||i===2&&(!effects.students||!effects.batches)?'waiting-for-dependencies':'ready-for-host-validation',execution_enabled:false}));}
  async function respond(path, method='GET', body){
    calls.push({path,method,body:clone(body??null)});
    if(path==='/tasks/catalog')return{body:{protocol:'academy-task-dialogue.v1',planningOnly:true,executionEnabled:false,operationTools:Object.values(tools)}};
    if(path.startsWith('/tasks/references'))return{body:{entity:'course',options:[{id:id(8),label:'Mathematics'}],hasMore:false}};
    if(path==='/tasks/conversations')return{status:201,body:{conversationId:conversation,version:0,expiresAtUtc:expires}};
    const root=`/tasks/conversations/${conversation}`;
    if(path===root)return{body:{conversationId:conversation,version,expiresAtUtc:expires,turns:clone(turns),currentTasks:tasks(),pendingRequestId:null,hasMore:false}};
    if(path===root+'/turns'){
      if(body.expectedVersion!==version)return{status:409,body:{message:'Stale version'}};
      const result={conversationId:conversation,requestId:body.requestId,version:++version,kind:'DRAFT',message:options.teacher?'Your teacher and batch plan is ready for review.':'Your student, batch and enrollment plan is ready for review.',inputText:body.text,tasks:tasks(),protocol:'academy-task-dialogue.v1',executionEnabled:false};turns.push(result);return{status:201,body:clone(result)};
    }
    if(path.startsWith(root+'/turns/'))return{body:clone(turns.find(t=>t.requestId===path.split('/').at(-1)))};
    const match=path.slice(root.length).match(/^\/(students|teachers|batches|enrollments)\/([a-f0-9-]+)(?:\/(prepare|approve|execute|cancel))?$/);
    if(!match)return{status:404,body:{message:'Not found'}};
    const[,kind,request,action]=match;let value=operations.get(request);
    if(options.expire===kind&&value&&value.status!=='Succeeded')return{status:410,body:{message:'Approval expired'}};
    if(action==='prepare'){
      value={requestId:request,stepId:body.stepId,contextVersion:version,planRevision:1,stepRevision:1,revision:1,status:'Prepared',payloadHash:'a'.repeat(64),expiresAtUtc:expires,approvalId:null,receipt:null};
      if(kind==='students')Object.assign(value,{fields:{StudentFirstName:field('text','Anika'),StudentLastName:field('text','Shah'),DateOfBirth:field('date','2000-01-01'),AdmissionDate:field('date','2026-12-11')},studentName:'Anika Shah'});
      if(kind==='teachers')Object.assign(value,{fields:{FirstName:field('text','Meera'),LastName:field('text','Sen'),BranchId:field('reference',id(9))},teacherName:'Meera Sen',branchLabel:'Central campus'});
      if(kind==='batches')Object.assign(value,{details:{name:'Mathematics group',courseId:id(8),branchId:id(9),teacherId:id(options.teacher?103:11),capacity:8,meetingLink:null},labels:{course:'Mathematics',branch:'Central campus',teacher:'Meera Sen'}});
      if(kind==='enrollments')Object.assign(value,{admission:{studentId:id(100),batchId:id(101),startDate:'2026-12-11',status:'Active'},labels:{student:'Anika Shah',batch:'Mathematics group'}});
      operations.set(request,value);return{status:201,body:clone(value)};
    }
    if(!value)return{status:404,body:{message:'Not found'}};
    if(action==='approve'){value.status='Authorized';value.revision=2;value.approvalId=id(10);}
    if(action==='cancel'){value.status='Cancelled';value.revision++;}
    if(action==='execute'){
      if(value.status!=='Authorized')return{status:409,body:{message:'Approval required'}};
      value.status='Succeeded';value.revision=3;effects[kind]++;
      value.receipt={receiptId:id(30+Object.keys(tools).indexOf(kind)),auditId:id(40),completedAtUtc:'2026-12-11T01:00:00Z',...(kind==='students'?{studentId:id(100),guardianId:null}:kind==='teachers'?{teacherId:id(103)}:kind==='batches'?{batchId:id(101)}:{enrollment:{id:id(102),...value.admission,endDate:null}})};
      if(options.loseExecute===kind&&!options.lost){options.lost=true;throw Error('Synthetic lost execute reply');}
    }
    let output=clone(value);if(options.changeReply)output=options.changeReply(output,action);
    return{status:action==='execute'?201:200,body:output};
  }
  return{academy,conversation,effects,calls,respond,tasks,operations};
}
module.exports={id,createFixture};
