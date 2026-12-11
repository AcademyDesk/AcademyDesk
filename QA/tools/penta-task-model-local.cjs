'use strict';
// Owner-authorized local-only cached4B interpretation packet. No host/domain writes.
const fs=require('node:fs'),path=require('node:path'),cp=require('node:child_process'),crypto=require('node:crypto'),os=require('node:os'),a=require('node:assert/strict');
const root=path.resolve(__dirname,'../..'),mini='D:/PENTA-Models/operations/mini-academy-conversation-20261123';
const gpu=require('./penta-native-sm75-profile.cjs'),run=crypto.randomUUID().replaceAll('-','');
const dir=path.join(root,'.build-check/d116-model',run),network='penta-task-'+run,label='penta.task.smoke='+run;
const image='sha256:c7eb72ae4cc71208006b57e32122165f4f45b4e9c88d709b8ce05d28ceed6bdf';
const weight='D:/PENTA-Models/Qwen/Qwen3.5-4B/e87f176479d0855a907a41277aca2f8ee7a09523/Q4_K_M/Qwen3.5-4B-Q4_K_M.gguf';
const command=(name,args)=>cp.execFileSync(name,args,{encoding:'utf8',windowsHide:true,timeout:30000,maxBuffer:1024*1024,stdio:['ignore','pipe','pipe']}).trim(),docker=args=>command('docker',args);
const hash=bytes=>crypto.createHash('sha256').update(bytes).digest('hex'),sleep=ms=>new Promise(r=>setTimeout(r,ms));
const inventory=()=>{const ids=docker(['ps','-aq','--no-trunc']).split(/\r?\n/).filter(Boolean);return ids.length?JSON.parse(docker(['inspect',...ids])).map(c=>({id:c.Id,image:c.Image,running:c.State.Running})).sort((x,y)=>x.id.localeCompare(y.id)):[]};
fs.mkdirSync(dir,{recursive:true});
const result={run,startedAt:new Date().toISOString(),limits:{admissionGiB:5,safetyMiB:768,minimumVramMiB:3750,safetyVramMiB:128,seconds:900,modelGiB:4,coreMiB:256,evidenceMiB:32},downloads:0,azure:false,externalInference:false,domainDispatch:false,productionQualification:false,ids:{},cleanupErrors:[]};
const save=()=>fs.writeFileSync(path.join(dir,'result.json'),JSON.stringify(result,null,2));
async function main(){
 await require('D:/AcademyDesk-codex-p0/QA/tools/local-validation-lease.cjs').withLease('D:/AcademyDesk-codex-p0/.build-check','task-model-local',async()=>{
 let timer,active,aborted=false;const deadline=Date.now()+900000;
 const owned=id=>{const c=JSON.parse(docker(['inspect',id]))[0];a.equal(c.Config.Labels['penta.task.smoke'],run);a.ok(c.Name.startsWith('/'+network+'-'));return c};
 const stop=()=>{for(const id of Object.values(result.ids))try{if(owned(id).State.Running)docker(['stop','--time','3',id])}catch(e){result.cleanupErrors.push(e.message.slice(0,100))}};
 const abort=why=>{if(aborted)return;aborted=true;result.abort=why;if(active)active.kill();stop();save()};
 try{
  result.before=inventory();result.freeStart=os.freemem();a.ok(result.freeStart>=5*1024**3,'Unchanged5 GiB admission guard');
  const app=gpu.verifyArtifacts();a.ok(gpu.gpuFree()>=3750,'3750 MiB GPU admission guard');a.equal(JSON.parse(docker(['image','inspect',image]))[0].Id,image);
  a.equal(fs.statSync(weight).size,2740937888);const h=crypto.createHash('sha256');for await(const chunk of fs.createReadStream(weight))h.update(chunk);a.equal(h.digest('hex'),'00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4');
  result.academy=command('git',['-C',root,'rev-parse','HEAD']);result.mini=command('git',['-C',mini,'rev-parse','HEAD']);result.profile=gpu.profile();result.weightSha256='00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4';
  const files=command('git',['-C',mini,'ls-files','src']).split(/\r?\n/).filter(Boolean);result.sourceHashes={};
  for(const file of files){const bytes=fs.readFileSync(path.join(mini,file));result.sourceHashes[file]=hash(bytes);const out=path.join(dir,file);fs.mkdirSync(path.dirname(out),{recursive:true});fs.writeFileSync(out,bytes)}
  for(const [from,to]of [[__filename,'executed-runner.cjs'],[path.join(__dirname,'penta-task-model-smoke.py'),'probe.py'],[path.join(__dirname,'penta-task-model-entry.py'),'entry.py'],[path.join(root,'.build-check/d116-host-request.json'),'host-request.json']])fs.copyFileSync(from,path.join(dir,to));
  result.entrySha256=hash(fs.readFileSync(path.join(dir,'entry.py')));result.probeSha256=hash(fs.readFileSync(path.join(dir,'probe.py')));result.requestSha256=hash(fs.readFileSync(path.join(dir,'host-request.json')));save();
  result.networkId=docker(['network','create','--internal','--label',label,network]);
  const flags=(name,memory)=>['create','--pull=never','--name',network+'-'+name,'--network',network,'--network-alias',name,'--label',label,'--read-only','--tmpfs','/tmp:rw,size=64m','--memory',memory,'--memory-swap',memory,'--cpus',name==='model'?'4':'1','--pids-limit','128','--cap-drop','ALL','--security-opt','no-new-privileges','--log-driver','json-file','--log-opt','compress=false','--log-opt','max-size=1m','--log-opt','max-file=1'];
  result.ids.model=docker([...flags('model','4g'),...gpu.flags(app),'--mount','type=bind,source='+weight+',target=/model/model.gguf,readonly',gpu.profile().image,'-m','/model/model.gguf','-c','8192','-t','4','-ngl','99','--parallel','1','--reasoning','off','--host','0.0.0.0','--port','8080','--no-webui','--no-warmup','-b','128','-lv','4',...gpu.memoryFlags()]);save();
  a.ok(os.freemem()>=5*1024**3,'Admission guard immediately before loading');docker(['start',result.ids.model]);result.modelStarted=true;
  result.ids.core=docker([...flags('core','256m'),'--mount','type=bind,source='+path.join(dir,'src')+',target=/source,readonly','--mount','type=bind,source='+dir+',target=/qa','-e','PYTHONPATH=/source','-e','PYTHONDONTWRITEBYTECODE=1','-e','PENTA_LLAMA_URL=http://model:8080','-e','PENTA_ACADEMY_QUERIES_ENABLED=0','-e','PENTA_ACADEMY_TASKS_ENABLED=1','--entrypoint','python',image,'-B','/qa/entry.py']);docker(['start',result.ids.core]);save();
  timer=setInterval(()=>{try{if(Date.now()>deadline)return abort('900second deadline');if(os.freemem()<768*1024**2)return abort('768MiB safety RAM');if(gpu.gpuFree()<128)return abort('128MiB safety VRAM');const size=fs.readdirSync(dir,{withFileTypes:true}).filter(x=>x.isFile()).reduce((n,x)=>n+fs.statSync(path.join(dir,x.name)).size,0);if(size>32*1024**2)return abort('32MiB evidence guard');const ids=Object.values(result.ids);a.deepEqual(inventory().filter(x=>!ids.includes(x.id)),result.before,'Original containers changed')}catch{abort('Resource or inventory check failed')}},3000);
  let ready=false;const until=Date.now()+120000;
  while(Date.now()<until&&!aborted){a.equal(owned(result.ids.model).State.Running,true);a.equal(owned(result.ids.core).State.Running,true);try{docker(['exec',result.ids.core,'python','-c',"import urllib.request;urllib.request.urlopen('http://127.0.0.1:8000/health',timeout=2);urllib.request.urlopen('http://model:8080/health',timeout=2)"]);ready=true;break}catch{await sleep(1000)}}
  a.equal(ready,true,'Actual Core/model readiness');const maps=docker(['exec',result.ids.model,'cat','/proc/1/maps']);a.ok(maps.includes('/candidate/libggml-cuda.so'));a.equal(maps.includes('/model/model.gguf'),false);result.liveNativeLibrary='/candidate/libggml-cuda.so';save();
  console.log(JSON.stringify({phase:'actual4B task interpretation',run,dir}));
  const log=fs.openSync(path.join(dir,'probe.log'),'wx');try{active=cp.spawn('docker',['exec',result.ids.core,'python','-B','/qa/probe.py'],{windowsHide:true,stdio:['ignore',log,log]});result.probeExit=await new Promise((resolve,reject)=>{active.once('error',reject);active.once('close',resolve)});active=null}finally{fs.closeSync(log)}
  a.equal(result.probeExit,0);a.equal(aborted,false);result.checks=JSON.parse(fs.readFileSync(path.join(dir,'model-results.json'),'utf8'));a.equal(result.checks.passed,true);a.equal(result.checks.cases.length,3);result.validationPassed=true;
 }catch(e){result.failure=e.message.slice(0,400)}finally{
  clearInterval(timer);for(const [key,id]of Object.entries(result.ids)){try{owned(id);const logs=cp.spawnSync('docker',['logs',id],{encoding:'utf8',windowsHide:true,timeout:10000,maxBuffer:2*1024*1024});fs.writeFileSync(path.join(dir,key+'.log'),(logs.stdout||'')+'\n'+(logs.stderr||''));if(owned(id).State.Running)docker(['stop','--time','5',id]);docker(['rm',id])}catch(e){result.cleanupErrors.push(key+':'+e.message.slice(0,100))}}
  if(result.networkId)try{const n=JSON.parse(docker(['network','inspect',result.networkId]))[0];a.equal(n.Labels['penta.task.smoke'],run);docker(['network','rm',result.networkId])}catch(e){result.cleanupErrors.push(e.message.slice(0,100))}
  result.after=inventory();result.inventoryPreserved=JSON.stringify(result.before)===JSON.stringify(result.after);result.sourceUnchanged=Object.entries(result.sourceHashes??{}).every(([p,h])=>hash(fs.readFileSync(path.join(mini,p)))===h);result.finishedAt=new Date().toISOString();result.passed=!!result.validationPassed&&result.inventoryPreserved&&result.sourceUnchanged&&result.cleanupErrors.length===0;save();console.log(JSON.stringify({run,dir,passed:result.passed,failure:result.failure,checks:result.checks?.cases}));if(!result.passed)process.exitCode=1;
 }
 });
}
main().catch(e=>{result.failure=e.message;save();console.error(e.message);process.exitCode=1});
