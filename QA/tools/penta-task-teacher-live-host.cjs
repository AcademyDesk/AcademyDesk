'use strict';
const a=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),cp=require('node:child_process'),crypto=require('node:crypto'),os=require('node:os');
const sql=require('./penta-query-host-probe.cjs'),sleep=ms=>new Promise(r=>setTimeout(r,ms));
const sqlImage='sha256:4402d880dd4c34bfa7d8705e56a86cd6c88da80a1f6bbbe741f999e76264a090';
function owned(parent){return sql.ownedSql(parent,sqlImage)}function cleanup(parent){return sql.cleanupSql(parent,sqlImage)}
async function run({root,folder,parent,baseUrl,deadline,aborted,update}){
 update({preSqlCacheRelease:require('./penta-local-cache-release.cjs').release()});a.ok(os.freemem()>=3*1024**3,'Unchanged3 GiB SQL admission guard');
 const source=crypto.createHash('sha256').update(Buffer.concat(['academy_tasks_api.py','task_dialogue.py','task_inference.py','task_reply.py','task_extraction.py'].map(f=>fs.readFileSync(path.join(folder,'src/penta_mini',f))))).digest('hex');
 const privateBase=fs.readFileSync(path.join(root,'.build-check/d113-servicing/private-temp-path.txt'),'utf8').trim(),temp=path.join(privateBase,'task-teacher-live-'+parent);fs.mkdirSync(temp,{recursive:true});a.ok(!temp.startsWith(folder),'Host secrets must remain outside Core mount');
 const sdk=path.join(root,'.build-check/d113-servicing/sdk'),harness=path.join(root,'.build-check/d123-bin/SqlHarness.dll'),script=path.join(root,'QA/tools/SqlHarness/Run-ReconciledPayment.ps1'),log=fs.createWriteStream(path.join(folder,'host-sql.log'));
 const child=cp.spawn('C:/Users/Admin/.cache/codex-runtimes/codex-primary-runtime/dependencies/native/powershell/pwsh.exe',['-NoProfile','-File',script,'-Module','PentaFoundation','-HarnessPath',harness],{cwd:root,windowsHide:true,stdio:['ignore','pipe','pipe'],env:{...process.env,PATH:sdk+';'+process.env.PATH,DOTNET_ROOT:sdk,DOTNET_CLI_HOME:path.join(root,'.build-check/d113-servicing/cli-home'),NUGET_PACKAGES:path.join(root,'.build-check/d113-servicing/nuget'),DOTNET_GENERATE_ASPNET_CERTIFICATE:'false',DOTNET_CLI_TELEMETRY_OPTOUT:'1',TEMP:temp,TMP:temp,DOTNET_GCHeapHardLimit:'0x20000000',QA_CLOUD_FINANCE_RECONCILIATION:'1',QA_INTERACTIVE_DEMO:'1',QA_DEMO_TASKS:'1',QA_NATIVE_TASK_SECURITY:'0',QA_NATIVE_TASK_TEACHER:'1',QA_NATIVE_QUERY_SECURITY:'0',QA_DEMO_TASK_URL:baseUrl,QA_EXPECT_TASK_SOURCE:source,QA_PENTA_MODEL_PARENT_RUN:parent}});
 child.stdout.pipe(log,{end:false});child.stderr.pipe(log,{end:false});let tail='',sqlRun,exit=null,error,witness;
 child.stdout.on('data',b=>{tail=(tail+b.toString()).slice(-8000);sqlRun=tail.match(/QA PentaFoundation run=([0-9a-f]{32})/)?.[1]??sqlRun});child.once('error',e=>error=e);child.once('close',n=>exit=n);update({hostPid:child.pid,hostScript:script,hostHarness:harness,privateHostTemp:temp,taskSource:source,sql:true});
 try{
  while(Date.now()<deadline&&!aborted()){
   if(error)throw error;
   if(sqlRun){const file=path.join(temp,'AcademyDesk-QA',sqlRun,'native-task-teacher.json');if(fs.existsSync(file)){const raw=fs.readFileSync(file);a.ok(raw.length<65536);witness=JSON.parse(raw);a.equal(witness.runId,sqlRun);a.equal(witness.parent,parent);a.equal(witness.source,source);a.equal(owned(parent).run,sqlRun);const fd=fs.openSync(path.join(folder,'native-witness.json'),'wx');try{fs.writeSync(fd,raw);fs.fsyncSync(fd)}finally{fs.closeSync(fd)}const ack=file+'.ack.pending';const afd=fs.openSync(ack,'wx');try{fs.writeSync(afd,crypto.createHash('sha256').update(raw).digest('hex'));fs.fsyncSync(afd)}finally{fs.closeSync(afd)}fs.renameSync(ack,file+'.ack');break}}
   if(exit!==null)throw Error('Native task host exited before evidence retention');await sleep(100);
  }
  a.ok(witness,'Required native security witness');while(exit===null&&Date.now()<deadline&&!aborted())await sleep(200);await new Promise(r=>log.end(r));a.equal(witness.passed,true,JSON.stringify({failedCheck:witness.failedCheck,failureType:witness.failureType}));a.equal(witness.checks.length,5);a.equal(witness.plannerCalls,3);a.equal(exit,0);const text=fs.readFileSync(path.join(folder,'host-sql.log'),'utf8');a.match(text,/ACTUAL TASK TEACHER 5\/5 PASS/);a.match(text,/run-owned database and login removed/);
  const rows=fs.readFileSync(path.join(folder,'completions.jsonl'),'utf8').trim().split(/\r?\n/).map(line=>JSON.parse(line));
  const initial=rows.find(row=>row.completion?.contract==='academy-task-extraction.v1'&&row.completion.steps);
  a.ok(initial?.schema&&initial.schema_sha256,'Exact literal-extraction schema witness required');
  const context=JSON.parse(initial.messages[1].content);
  const teacher=context.targets.find(target=>target.tool_key==='AcademyDesk.Teacher.Create');
  const batch=context.targets.find(target=>target.tool_key==='AcademyDesk.Batch.Create');a.ok(teacher&&batch);
  const batchEntries=initial.completion.steps.find(step=>step.id===batch.id).fields;
  const fields=Object.fromEntries(batchEntries.map(item=>[item.key,item]));a.equal(Object.keys(fields).length,batchEntries.length);
  a.deepEqual(initial.completion.steps.find(step=>step.id===teacher.id).fields.map(item=>item.key).sort(),['FirstName']);
  a.deepEqual(Object.keys(fields).sort(),['Capacity','CourseId','Name'],'Unrequested batch fields must not reach review');
  const copied=key=>{a.equal(typeof fields[key].quote,'string');a.ok(context.request.includes(fields[key].quote));return fields[key].quote};
  a.equal(copied('Name'),'Stellar Geometry');a.equal(copied('Capacity'),'8');a.match(copied('CourseId'),/^[0-9a-f-]{36}$/);
  return{passed:true,nativeChecks:5,plannerCalls:3,sqlRun,realModel:true,realIdentitySql:true,browser:false,literalEvidence:true,noInventedBatchFields:true};
 }finally{if(exit===null){for(let n=0;n<25&&exit===null;n++)await sleep(200);if(exit===null)sql.stopHost({hostPid:child.pid,hostScript:script,hostHarness:harness})}if(!log.writableEnded)await new Promise(r=>log.end(r));cleanup(parent);}
}
module.exports={run,owned,cleanup};
