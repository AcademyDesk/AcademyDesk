const test=require('node:test'),a=require('node:assert/strict'),fs=require('node:fs');
const {validateSqlIdentity,checks}=require('./penta-query-host-probe.cjs');
const parent='a'.repeat(32),run='b'.repeat(32),image='sha256:'+'c'.repeat(64);
function owned(){return{Id:'d'.repeat(64),Image:image,Name:'/academydesk-qa-'+run,Mounts:[],Config:{Image:'mcr.microsoft.com/mssql/server:2022-latest',Hostname:'academydesk-qa-'+run,Labels:{'academydesk.qa.run':run,'academydesk.qa.parent':parent}},HostConfig:{PortBindings:{'1433/tcp':[{HostIp:'127.0.0.1',HostPort:'49123'}]}}};}
test('only the exact parent-bound, cached-image, mount-free loopback SQL can be inspected/removed',()=>{
 a.deepEqual(validateSqlIdentity(owned(),parent,image),{id:'d'.repeat(64),run});
 for(const mutate of [x=>x.Config.Labels['academydesk.qa.parent']='e'.repeat(32),x=>x.Image='sha256:'+'f'.repeat(64),x=>x.Mounts.push({Source:'customer-data'}),x=>x.Name='/unrelated',x=>x.Config.Hostname='unrelated',x=>x.Config.Labels['academydesk.qa.run']='not-a-run',x=>x.HostConfig.PortBindings['1433/tcp'][0].HostIp='0.0.0.0']){
  const x=owned();mutate(x);a.throws(()=>validateSqlIdentity(x,parent,image));
 }
});
test('protected native packet preserves Core guards and closes fixture/artifact/SQL scope',()=>{
 const {validateHostPacket}=require('./penta-core-repair-window.cjs');
 const p=JSON.parse(fs.readFileSync('QA/HANDOFF/D96_PROTECTED_HOST_4B_NATIVE_2026-12-09.json'));
 validateHostPacket(p);a.equal(checks.length,26);a.equal(new Set(checks).size,26);
 for(const mutate of [x=>x.limits.minimum_free_bytes_before_loading=1,x=>x.host.fixture_api='http://0.0.0.0:54999',x=>x.host.harness='../production.dll',x=>x.host.harness_files['../other.dll']='f'.repeat(64),x=>x.cases.pop(),x=>x.host.no_browser_claim=false]){
  const x=structuredClone(p);mutate(x);a.throws(()=>validateHostPacket(x));
 }
});

test('host Core publishes through bridge while model remains internal and scoped',()=>{
 const {networkFlags}=require('./penta-core-repair-window.cjs');
 a.deepEqual(networkFlags('core',true,'owned-internal'),['--network','bridge']);
 a.deepEqual(networkFlags('model',true,'owned-internal'),['--network','owned-internal','--network-alias','model']);
 a.deepEqual(networkFlags('core',false,'owned-internal'),['--network','owned-internal','--network-alias','core']);
});

test('host credentials and data-protection roots are outside every Core-mounted run folder',()=>{
 const path=require('node:path'),{privateHostTemp}=require('./penta-query-host-probe.cjs');
 const folder=path.resolve('.build-check/owned-window',parent),temp=privateHostTemp(folder,parent);
 a.ok(path.relative(folder,temp).startsWith('..'));a.equal(path.dirname(path.dirname(temp)),path.dirname(folder));
 a.throws(()=>privateHostTemp(folder,'../escape'));
});

test('native GPU acceptance changes only pinned runtime/offload and retains frozen product and host gates',()=>{
 const {validateGpuPacket}=require('./penta-core-repair-window.cjs');
 for(const [file,host]of [['D99_NATIVE_GPU_4B_REGRESSION_2026-12-09.json',false],['D100_NATIVE_GPU_PROTECTED_HOST_2026-12-09.json',true]]){
  const p=JSON.parse(fs.readFileSync('QA/HANDOFF/'+file));validateGpuPacket(p,host);
  for(const mutate of [x=>x.native_gpu.directory='../unreviewed',x=>x.native_gpu.minimum_free_vram_mib=1,x=>x.model.image='sha256:'+'f'.repeat(64),x=>x.model.context_tokens=2048,x=>x.cases.pop(),x=>x.limits.minimum_free_safety_bytes=1]){const q=structuredClone(p);mutate(q);a.throws(()=>validateGpuPacket(q,host));}
 }
 const native=require('./penta-native-sm75-profile.cjs');a.throws(()=>native.flags('../unreviewed'));
});

test('bounded native host memory uses current pinned CLI and cannot loosen retained resources',()=>{
 const {validateGpuPacket}=require('./penta-core-repair-window.cjs'),native=require('./penta-native-sm75-profile.cjs');
 a.deepEqual(native.memoryFlags(),['--load-mode','none','--cache-ram','0']);
 for(const [file,host]of [['D103_NATIVE_GPU_LITERAL_EVIDENCE_2026-12-09.json',false],['D104_NATIVE_GPU_PROTECTED_HOST_2026-12-09.json',true]]){
  const p=JSON.parse(fs.readFileSync('QA/HANDOFF/'+file));validateGpuPacket(p,host,true);
  for(const change of [x=>x.native_memory.mmap=true,x=>x.native_memory.prompt_cache_mib=8192,x=>delete x.native_memory,x=>x.limits.model_memory_bytes=8*1024**3]){const q=structuredClone(p);change(q);a.throws(()=>validateGpuPacket(q,host,true));}
  a.throws(()=>validateGpuPacket(p,host,false));
 }
});

test('security witness requires every ordered real-host case, source and actual model count',()=>{
 const {checks,validateWitness}=require('./penta-query-security-checks.cjs'),source='a'.repeat(64);
 const witness={source,passed:true,synthetic:true,sourceOnlyApi:true,plannerCalls:6,checks:checks.map(id=>({id,passed:true,milliseconds:1}))};
 a.equal(validateWitness(witness,source,12).accepted,true);a.equal(checks.length,13);
 for(const change of [x=>x.checks.pop(),x=>x.checks[1].id=x.checks[0].id,x=>x.synthetic=false,x=>x.sourceOnlyApi=false,x=>x.plannerCalls=0,x=>x.source='b'.repeat(64),x=>x.checks[0].passed=false]){const w=structuredClone(witness);change(w);a.throws(()=>validateWitness(w,source,12));}
 a.throws(()=>validateWitness(witness,source,11));
 const failed={...witness,passed:false,checks:witness.checks.slice(0,2),failedCheck:checks[2]};const r=validateWitness(failed,source,2);a.equal(r.accepted,false);a.equal(r.passed,2);a.equal(r.unrun.length,10);
});

test('security packet keeps original GPU limits while binding tracked-source compilation and exact checks',()=>{
 const {validateGpuPacket}=require('./penta-core-repair-window.cjs');const p=JSON.parse(fs.readFileSync('QA/HANDOFF/D108_NATIVE_GPU_SECURITY_2026-12-09.json'));validateGpuPacket(p,true,true);
 for(const change of [x=>x.host.source_only_build.excluded_path='apps/api/Intelligence/Penta/PentaQueryPlanner.cs',x=>x.host.source_only_build.targets_path='../unreviewed.targets',x=>x.host.check_profile='unknown',x=>x.host.harness='.build-check/d96-host/harness/SqlHarness.dll',x=>x.cases.pop()]){const q=structuredClone(p);change(q);a.throws(()=>validateGpuPacket(q,true,true));}
});

test('security evidence is retained byte-for-byte before exact digest acknowledgement',()=>{
 const path=require('node:path'),crypto=require('node:crypto'),{privateHostTemp,retainSecurityWitness}=require('./penta-query-host-probe.cjs');
 const {checks}=require('./penta-query-security-checks.cjs'),parent=crypto.randomUUID().replaceAll('-',''),sqlRun='b'.repeat(32),source='c'.repeat(64);
 const folder=path.resolve('.build-check/security-witness-unit',parent),dir=path.join(privateHostTemp(folder,parent),'AcademyDesk-QA',sqlRun);fs.mkdirSync(dir,{recursive:true});fs.mkdirSync(folder,{recursive:true});
 const file=path.join(dir,'native-query-security.json'),bytes=Buffer.from(JSON.stringify({passed:true,source,parent,runId:sqlRun,plannerCalls:6,synthetic:true,sourceOnlyApi:true,checks:checks.map(id=>({id,passed:true,milliseconds:1}))}));fs.writeFileSync(file,bytes);
 a.equal(retainSecurityWitness({folder,parent,sqlRun,source,calls:12}).accepted,true);a.deepEqual(fs.readFileSync(path.join(folder,'host-security-checks.json')),bytes);
 a.equal(fs.readFileSync(file+'.ack','utf8'),crypto.createHash('sha256').update(bytes).digest('hex'));
});

test('invalid security evidence is never acknowledged or presented as accepted',()=>{
 const path=require('node:path'),crypto=require('node:crypto'),{privateHostTemp,retainSecurityWitness}=require('./penta-query-host-probe.cjs');
 const parent=crypto.randomUUID().replaceAll('-',''),sqlRun='b'.repeat(32),folder=path.resolve('.build-check/security-witness-unit',parent),dir=path.join(privateHostTemp(folder,parent),'AcademyDesk-QA',sqlRun);fs.mkdirSync(dir,{recursive:true});fs.mkdirSync(folder,{recursive:true});
 const file=path.join(dir,'native-query-security.json');fs.writeFileSync(file,JSON.stringify({parent:'wrong',runId:sqlRun}));a.throws(()=>retainSecurityWitness({folder,parent,sqlRun,source:'c'.repeat(64),calls:12}));a.equal(fs.existsSync(file+'.ack'),false);a.equal(fs.existsSync(path.join(folder,'host-security-checks.json')),false);
});
