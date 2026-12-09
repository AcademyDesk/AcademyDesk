'use strict';
const fs=require('node:fs'),path=require('node:path'),cp=require('node:child_process'),crypto=require('node:crypto'),a=require('node:assert/strict');
const {verify,checks}=require('./penta-query-host-checks.cjs');
const securityChecks=require('./penta-query-security-checks.cjs');
function checksFor(host){a.ok(host.check_profile===undefined||host.check_profile==='security-v1','Unknown protected check profile');return host.check_profile?securityChecks.checks:checks;}
function retainSecurityWitness({folder,parent,sqlRun,source,calls}){
 a.match(parent,/^[0-9a-f]{32}$/);a.match(sqlRun,/^[0-9a-f]{32}$/);
 const file=path.join(privateHostTemp(folder,parent),'AcademyDesk-QA',sqlRun,'native-query-security.json');
 a.ok(fs.statSync(file).size<=65536,'Native witness bound');const raw=fs.readFileSync(file),witness=JSON.parse(raw);
 a.equal(witness.runId,sqlRun);a.equal(witness.parent,parent);const verdict=securityChecks.validateWitness(witness,source,calls);
 const target=path.join(folder,'host-security-checks.json'),fd=fs.openSync(target,'w');try{fs.writeFileSync(fd,raw);fs.fsyncSync(fd);}finally{fs.closeSync(fd);}
 fs.writeFileSync(file+'.ack',crypto.createHash('sha256').update(raw).digest('hex'));return verdict;
}
const command=(file,args)=>cp.execFileSync(file,args,{encoding:'utf8',windowsHide:true,timeout:30000,stdio:['ignore','pipe','pipe']}).trim();
const docker=args=>command('docker',args),sleep=ms=>new Promise(r=>setTimeout(r,ms));
function validateSqlIdentity(x,parent,image){
 a.match(parent,/^[0-9a-f]{32}$/);a.match(image,/^sha256:[0-9a-f]{64}$/);
 const run=x.Config.Labels['academydesk.qa.run'];a.match(run,/^[0-9a-f]{32}$/);
 a.equal(x.Config.Labels['academydesk.qa.parent'],parent);
 a.equal(x.Image,image);a.equal(x.Config.Image,'mcr.microsoft.com/mssql/server:2022-latest');a.equal(x.Name,'/academydesk-qa-'+run);a.equal(x.Config.Hostname,'academydesk-qa-'+run);a.equal(x.Mounts.length,0);
 const bindings=x.HostConfig.PortBindings['1433/tcp'];a.equal(bindings.length,1);a.equal(bindings[0].HostIp,'127.0.0.1');return{id:x.Id,run};
}
function ownedSql(parent,image){
 a.match(parent,/^[0-9a-f]{32}$/);a.match(image,/^sha256:[0-9a-f]{64}$/);
 const ids=docker(['ps','-aq','--no-trunc','--filter','label=academydesk.qa.parent='+parent]).split(/\r?\n/).filter(Boolean);a.ok(ids.length<=1,'More than one owned SQL container');
 if(!ids.length)return null;
 const x=JSON.parse(docker(['inspect',ids[0]]))[0];return validateSqlIdentity(x,parent,image);
}
function cleanupSql(parent,image){const s=ownedSql(parent,image);if(!s)return;if(JSON.parse(docker(['inspect',s.id]))[0].State.Running)docker(['stop','--timeout','3',s.id]);docker(['rm',s.id]);}
function stopHost(s){
 if(!Number.isInteger(s.hostPid)||s.hostPid<1)return;
 // Validate the exact owned process command before killing its tree. No shell
 // file deletion, process-name sweep, Docker restart or pruning.
 const q=x=>"'"+x.replaceAll("'","''")+"'";
 command('powershell',['-NoProfile','-Command',`$p=Get-CimInstance Win32_Process -Filter 'ProcessId = ${s.hostPid}'; if($p -and $p.CommandLine.Contains(${q(s.hostScript)}) -and $p.CommandLine.Contains(${q(s.hostHarness)})){taskkill /PID ${s.hostPid} /T /F | Out-Null}`]);
}
async function run({root,folder,parent,baseUrl,source,proposal,deadline,stopCore,update,aborted}){
 const security=proposal.host.check_profile==='security-v1';
 const script=path.join(root,'QA/tools/SqlHarness/Run-ReconciledPayment.ps1'),harness=path.join(root,proposal.host.harness);
 // Host keys/SQL manifest must never be inside the Core-mounted /qa directory.
 const temp=privateHostTemp(folder,parent);fs.mkdirSync(temp,{recursive:true});
 const password='Local!9'+crypto.randomBytes(16).toString('hex');
 const log=fs.createWriteStream(path.join(folder,'host-sql.log'));
 const child=cp.spawn('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',script,'-Module','PentaFoundation','-HarnessPath',harness],{
  cwd:root,windowsHide:true,stdio:['ignore','pipe','pipe'],env:{...process.env,TEMP:temp,TMP:temp,
   QA_CLOUD_FINANCE_RECONCILIATION:'1',QA_INTERACTIVE_DEMO:'1',QA_DEMO_QUERIES:'1',QA_DEMO_PASSWORD:password,
   QA_DEMO_QUERY_URL:baseUrl,QA_DEMO_QUERY_SECONDS:'900',QA_PENTA_MODEL_PARENT_RUN:parent,
   QA_NATIVE_QUERY_SECURITY:security?'1':'',QA_EXPECT_QUERY_SOURCE:source,
   DOTNET_GCHeapHardLimit:'20000000'}});
 update({hostPid:child.pid,hostScript:script,hostHarness:harness,hostSqlImage:proposal.host.sql_image,sql:true});
 let sqlRun,fixture,exit=null,err;child.once('error',e=>{err=e;});child.once('close',n=>{exit=n;});
 let tail='';child.stdout.on('data',b=>{log.write(b);tail=(tail+b.toString()).slice(-8000);const match=tail.match(/QA PentaFoundation run=([0-9a-f]{32})/);if(match)sqlRun=match[1];});child.stderr.on('data',b=>log.write(b));
 try{
  if(security){
   let witness,witnessFile;
   while(Date.now()<deadline&&!aborted()){
    if(sqlRun){const file=path.join(temp,'AcademyDesk-QA',sqlRun,'native-query-security.json');if(fs.existsSync(file)){a.ok(fs.statSync(file).size<=65536,'Native witness bound');witness=JSON.parse(fs.readFileSync(file));witnessFile=file;break;}}
    if(err||exit!==null)throw Error('Native security host exited without its result');await sleep(500);
   }
   a.ok(witness,'Native security did not finish');a.equal(witness.runId,sqlRun);a.equal(witness.parent,parent);
   const capture=path.join(folder,'private-completions'),calls=fs.existsSync(capture)?fs.readdirSync(capture).filter(x=>/^completion-\d+[.]json$/.test(x)).length:0;
   return retainSecurityWitness({folder,parent,sqlRun,source,calls});
  }
  const readyDeadline=Math.min(deadline,Date.now()+180000);
  while(Date.now()<readyDeadline&&!aborted()){
   if(err)throw Error('Owned SQL host failed to start');if(exit!==null)throw Error('Owned SQL host exited before fixture readiness');
   if(sqlRun){const file=path.join(temp,'AcademyDesk-QA',sqlRun,'demo-ready.json');if(fs.existsSync(file)){fixture=JSON.parse(fs.readFileSync(file));break;}}
   await sleep(500);
  }
  a.ok(fixture,'Owned SQL fixture did not become ready');a.equal(fixture.run.replaceAll('-',''),sqlRun);
  const s=ownedSql(parent,proposal.host.sql_image);a.equal(s.run,sqlRun);
  const stop=path.resolve(fixture.stop),expected=path.resolve(temp,'AcademyDesk-QA',sqlRun,'stop-interactive-demo');a.equal(stop,expected);
  fs.writeFileSync(path.join(folder,'fixture.json'),JSON.stringify(fixture,null,2));
  const select=statement=>{
   a.ok(statement.startsWith('SET NOCOUNT ON; SELECT '));a.equal(ownedSql(parent,proposal.host.sql_image).id,s.id);
   // Credential resolves inside the owned container; never copy it to arguments
   // or logs. Database identifier is generated and strictly hex-bound above.
   const text=docker(['exec',s.id,'bash','-lc','/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -h -1 -w 65535 -d AcademyDesk_QA_'+sqlRun+' -Q "$1"','owned-read-only',statement]);
   return JSON.parse(text.split(/\r?\n/).map(x=>x.trim()).join(''));
  };
  return await verify({fixture,password,folder,capture:path.join(folder,'private-completions'),select,stopCore,expectedSource:source});
 }finally{
  if(fixture){const stop=path.resolve(fixture.stop);a.equal(stop,path.resolve(temp,'AcademyDesk-QA',sqlRun,'stop-interactive-demo'));fs.writeFileSync(stop,'stop');}
  const until=Date.now()+30000;while(exit===null&&!err&&Date.now()<until)await sleep(250);
  if(exit===null)stopHost({hostPid:child.pid,hostScript:script,hostHarness:harness});
  await new Promise(r=>log.end(r));cleanupSql(parent,proposal.host.sql_image);
 }
}
function privateHostTemp(folder,parent){a.match(parent,/^[0-9a-f]{32}$/);return path.join(path.dirname(folder),'host-private-'+parent,'temp');}
module.exports={privateHostTemp,validateSqlIdentity,ownedSql,cleanupSql,stopHost,run,checks,checksFor,retainSecurityWitness};
