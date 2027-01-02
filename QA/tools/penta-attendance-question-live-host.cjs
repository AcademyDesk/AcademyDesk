'use strict';
const a=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),http=require('node:http'),cp=require('node:child_process'),crypto=require('node:crypto'),os=require('node:os');
const sql=require('./penta-query-host-probe.cjs'),sleep=ms=>new Promise(r=>setTimeout(r,ms));
const sqlImage='sha256:4402d880dd4c34bfa7d8705e56a86cd6c88da80a1f6bbbe741f999e76264a090';
const command=(name,args)=>cp.execFileSync(name,args,{encoding:'utf8',windowsHide:true,timeout:30000,stdio:['ignore','pipe','pipe']}).trim();
function owned(parent){return sql.ownedSql(parent,sqlImage)}
function cleanup(parent){return sql.cleanupSql(parent,sqlImage)}
async function run({root,folder,parent,webBuild="d132-web",baseUrl,deadline,aborted,stopCore,update}){
 const source=crypto.createHash('sha256').update(Buffer.concat(['academy_tasks_api.py','task_dialogue.py','task_inference.py','task_reply.py','task_extraction.py'].map(f=>fs.readFileSync(path.join(folder,'src/penta_mini',f))))).digest('hex');
 const routeSource=crypto.createHash('sha256').update(fs.readFileSync(path.join(folder,'src/penta_mini/conversation_routing.py'))).digest('hex');
 const querySource=crypto.createHash('sha256').update(Buffer.concat(['academy_query.py','academy_workspace_api.py','task_inference.py','task_reply.py'].map(f=>fs.readFileSync(path.join(folder,'src/penta_mini',f))))).digest('hex');
 const attendanceSource=crypto.createHash('sha256').update(fs.readFileSync(path.join(folder,'src/penta_mini/attendance_question.py'))).digest('hex');
 update({taskSource:source,routeSource,querySource,attendanceSource});
 update({preSqlCacheRelease:require('./penta-local-cache-release.cjs').release()});
 a.ok(os.freemem()>=3*1024**3,'Unchanged3 GiB SQL admission guard');
 a.ok(['d132-web','d133-web','d134b-web','d135-web'].includes(webBuild),'Known frontend build');
 const exported=path.join(root,'.build-check',webBuild,'out'),server=http.createServer((req,res)=>{try{a.equal(req.method,'GET');let file=path.resolve(exported,'.'+decodeURIComponent(new URL(req.url,'http://127.0.0.1').pathname));a.ok(file.startsWith(exported+path.sep));if(!path.extname(file))file+='.html';const type={'.html':'text/html','.txt':'text/plain','.js':'application/javascript','.css':'text/css','.woff2':'font/woff2','.svg':'image/svg+xml','.png':'image/png','.ico':'image/x-icon'}[path.extname(file)]||'application/octet-stream';if(!fs.existsSync(file)){res.writeHead(404);return res.end()}res.writeHead(200,{'Content-Type':type});fs.createReadStream(file).pipe(res)}catch{res.writeHead(404);res.end()}});
 await new Promise((resolve,reject)=>{server.once('error',reject);server.listen(0,'127.0.0.1',resolve)});const web='http://127.0.0.1:'+server.address().port;
 const privateBase=fs.readFileSync(path.join(root,'.build-check/d113-servicing/private-temp-path.txt'),'utf8').trim(),temp=path.join(privateBase,'task-live-'+parent);fs.mkdirSync(temp,{recursive:true});a.ok(!temp.startsWith(folder),'Host secrets must remain outside Core-mounted evidence');
 const workspace=webBuild==='d134b-web',platform=webBuild==='d135-web';
 const browserCases=workspace||platform?8:17,nativeChecks=platform?6:workspace?11:9;
 const taskCase=platform?'platform':'attendance';
 const expectedSource=platform?crypto.createHash('sha256').update(fs.readFileSync(path.join(folder,'src/penta_mini/platform_question.py'))).digest('hex'):attendanceSource;
 const sdk=path.join(root,'.build-check/d113-servicing/sdk'),harness=path.join(root,'.build-check',platform?'d135-bin':workspace?'d134b-bin':'d132-bin','SqlHarness.dll'),script=path.join(root,'QA/tools/SqlHarness/Run-ReconciledPayment.ps1');
 a.ok(fs.existsSync(harness));const password='Local!9'+crypto.randomBytes(18).toString('hex'),log=fs.createWriteStream(path.join(folder,'host-sql.log'));
 const child=cp.spawn('C:/Users/Admin/.cache/codex-runtimes/codex-primary-runtime/dependencies/native/powershell/pwsh.exe',['-NoProfile','-File',script,'-Module','PentaFoundation','-HarnessPath',harness],{cwd:root,windowsHide:true,stdio:['ignore','pipe','pipe'],env:{...process.env,PATH:sdk+';'+process.env.PATH,DOTNET_ROOT:sdk,DOTNET_CLI_HOME:path.join(root,'.build-check/d113-servicing/cli-home'),NUGET_PACKAGES:path.join(root,'.build-check/d113-servicing/nuget'),DOTNET_GENERATE_ASPNET_CERTIFICATE:'false',DOTNET_CLI_TELEMETRY_OPTOUT:'1',TEMP:temp,TMP:temp,DOTNET_GCHeapHardLimit:'0x20000000',QA_CLOUD_FINANCE_RECONCILIATION:'1',QA_INTERACTIVE_DEMO:'1',QA_DEMO_TASKS:'1',QA_DEMO_TASK_CASE:taskCase,QA_EXPECT_PLATFORM_SOURCE:platform?expectedSource:'',QA_DEMO_TEACHER_WORKSPACE:workspace?'1':'0',QA_EXPECT_ROUTE_SOURCE:routeSource,QA_EXPECT_QUERY_SOURCE:querySource,QA_DEMO_QUERIES:'0',QA_NATIVE_QUERY_SECURITY:'0',QA_DEMO_PASSWORD:password,QA_DEMO_TASK_URL:baseUrl,QA_EXPECT_TASK_SOURCE:source,QA_EXPECT_ATTENDANCE_SOURCE:attendanceSource,QA_DEMO_TASK_WEB_URL:web+'/',QA_DEMO_TASK_SECONDS:'780',QA_PENTA_MODEL_PARENT_RUN:parent}});
 child.stdout.pipe(log,{end:false});child.stderr.pipe(log,{end:false});let tail='',sqlRun,exit=null,error,fixture;
 child.stdout.on('data',b=>{tail=(tail+b.toString()).slice(-8000);sqlRun=tail.match(/QA PentaFoundation run=([0-9a-f]{32})/)?.[1]??sqlRun});child.once('error',e=>error=e);child.once('close',n=>exit=n);
 update({hostPid:child.pid,hostScript:script,hostHarness:harness,privateHostTemp:temp,sql:true,web,api:'http://127.0.0.1:54999'});
 try{
  const readyUntil=Math.min(deadline,Date.now()+180000);
  while(Date.now()<readyUntil&&!aborted()){if(error||exit!==null)throw Error('Live owned SQL/API exited before readiness');if(sqlRun){const file=path.join(temp,'AcademyDesk-QA',sqlRun,'demo-ready.json');if(fs.existsSync(file)){fixture=JSON.parse(fs.readFileSync(file));break}}await sleep(500)}
  a.ok(fixture,'Live API/SQL readiness');a.equal(fixture.run.replaceAll('-',''),sqlRun);a.equal(fixture.synthetic,true);a.equal(fixture.taskMode,true);a.equal(fixture.taskCase,taskCase);a.equal(fixture.origin,web);a.equal(fixture.api,'http://127.0.0.1:54999');a.equal(owned(parent).run,sqlRun);
  const hostRoot=path.join(temp,'AcademyDesk-QA',sqlRun);a.equal(path.resolve(fixture.stop),path.resolve(hostRoot,'stop-interactive-demo'));update({sqlRun});
  update({preBrowserCacheRelease:require('./penta-local-cache-release.cjs').release()});
  const browser=await require(platform?'./penta-platform-question-live-browser.cjs':workspace?'./penta-teacher-workspace-live-browser.cjs':'./penta-attendance-question-live-browser.cjs').run({web,api:fixture.api,password,fixture,folder,stopCore,aborted,playwright:path.join(root,'.build-check/d117-browser/node_modules/playwright-core'),executable:process.env.QA_BROWSER_EXECUTABLE});
  fs.writeFileSync(path.join(hostRoot,'task-demo-browser.json'),JSON.stringify(browser));fs.writeFileSync(fixture.stop,'stop');a.equal(browser.passed,true,browser.failure);a.equal(browser.cases.length,browserCases);
  const nativeFile=path.join(hostRoot,'task-demo-native.json');let native;
  while(Date.now()<deadline&&!aborted()){if(fs.existsSync(nativeFile)){const raw=fs.readFileSync(nativeFile);a.ok(raw.length<65536);native=JSON.parse(raw);a.equal(native.run,sqlRun);a.equal(native.parent,parent);a.equal(native.source,expectedSource);a.equal(native.passed,true);a.equal(native.checks.length,nativeChecks);const retained=path.join(folder,'native-witness.json'),fd=fs.openSync(retained,'wx');try{fs.writeSync(fd,raw);fs.fsyncSync(fd)}finally{fs.closeSync(fd)}const ack=nativeFile+'.ack.pending',afd=fs.openSync(ack,'wx');try{fs.writeSync(afd,crypto.createHash('sha256').update(raw).digest('hex'));fs.fsyncSync(afd)}finally{fs.closeSync(afd)}fs.renameSync(ack,nativeFile+'.ack');break}if(exit!==null)throw Error('Native host exited before evidence acknowledgement');await sleep(100)}
  a.ok(native,'Native live witness required');while(exit===null&&Date.now()<deadline&&!aborted())await sleep(200);a.equal(exit,0);await new Promise(r=>log.end(r));
  const text=fs.readFileSync(path.join(folder,'host-sql.log'),'utf8');a.ok(text.includes((platform?'PLATFORMLIVE':'ATTENDANCELIVE')+' NATIVE '+nativeChecks+'/'+nativeChecks));a.match(text,/run-owned database and login removed/);return{passed:true,browserCases:browser.cases.length,nativeChecks:native.checks.length,sqlRun,realModel:true,realIdentitySql:true,interceptedData:false};
 }finally{
  if(fixture)try{fs.writeFileSync(fixture.stop,'stop')}catch{}
  if(exit===null){for(let n=0;n<25&&exit===null;n++)await sleep(200);if(exit===null)sql.stopHost({hostPid:child.pid,hostScript:script,hostHarness:harness})}
  if(!log.writableEnded)await new Promise(r=>log.end(r));server.closeAllConnections();await new Promise(r=>server.close(r));cleanup(parent);
 }
}
module.exports={run,owned,cleanup};
