'use strict';
// Cached, hash-verified native75 overlay. No downloads, image imports or builds.
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto'),cp=require('node:child_process'),a=require('node:assert/strict');
const directory='D:/PENTA-Models/operations/e5r49-build/e5r49-e250268a9cbc';
const image='sha256:4b9ed5fa8361736996499f64ecebf25d4ec37ff56e4d11323ccde10aa36e0c43';
const revision='11fe02151f79c41d0d4af7da708755d73b9c0da6';
const hash=x=>crypto.createHash('sha256').update(x).digest('hex');
const command=(name,args)=>cp.execFileSync(name,args,{encoding:'utf8',windowsHide:true,timeout:45000,maxBuffer:1024*1024}).trim();
const docker=args=>command('docker',args);
function profile(){return{directory,image,revision,artifacts_sha256:'dd6c271bbef4ae44bc897d269b6f7b5ab63b150606eacc4688735f874a8fe1eb',gpu_layers:99,batch_tokens:128,minimum_free_vram_mib:3750,safety_free_vram_mib:128};}
function validateProfile(value){a.deepEqual(value,profile(),'Unreviewed native GPU profile');}
function verifyArtifacts(){
 a.equal(hash(fs.readFileSync(path.join(directory,'artifacts.json'))),profile().artifacts_sha256,'Cached artifact receipt changed');
 const receipt=JSON.parse(fs.readFileSync(path.join(directory,'artifacts.json'))),verified=JSON.parse(fs.readFileSync(path.join(directory,'verification/verification.json')));
 a.equal(receipt.source_revision,revision);a.equal(receipt.source_sha256,'b6dfbe4469265b84dbb9257c8e68fa47c41d479908892720ccab470ff5958535');a.equal(receipt.cuda_architectures,'75-real');a.equal(receipt.parallel_jobs,1);
 a.equal(verified.verified_native_candidate,true);a.deepEqual(verified.native_architectures,['75']);a.equal(verified.originals_unchanged,true);
 const app=path.join(directory,'app');a.equal(fs.lstatSync(app).isSymbolicLink(),false);
 a.deepEqual(fs.readdirSync(app).sort(),Object.keys(receipt.files).sort());
 for(const [file,row]of Object.entries(receipt.files)){a.equal(path.basename(file),file);const target=path.join(app,file);a.equal(fs.lstatSync(target).isSymbolicLink(),false);a.equal(fs.statSync(target).size,row.bytes);a.equal(hash(fs.readFileSync(target)),row.sha256,'Cached native artifact changed: '+file);}
 a.equal(JSON.parse(docker(['image','inspect',image]))[0].Id,image);return app;
}
function gpuFree(){const text=command('nvidia-smi',['--id=0','--query-gpu=memory.free','--format=csv,noheader,nounits']);a.match(text,/^\d+$/);return Number(text);}
function flags(app){a.equal(app,path.join(directory,'app'));return['--gpus','device=0','--mount','type=bind,source='+app+',target=/candidate,readonly','--env','LD_LIBRARY_PATH=/candidate:/usr/local/cuda/lib64:/usr/local/nvidia/lib:/usr/local/nvidia/lib64','--entrypoint','/candidate/llama-server'];}
function memoryFlags(){return['--load-mode','none','--cache-ram','0'];}
async function probe(){
 const app=verifyArtifacts(),run=crypto.randomUUID().replaceAll('-',''),folder=path.resolve('.build-check/d99-native-profile',run);fs.mkdirSync(folder,{recursive:true});
 const before=docker(['ps','-aq','--no-trunc']);const result={run,profile:profile(),modelsLoaded:0,downloads:0,azure:false,checks:[],cleanupErrors:[]};
 try{for(const [check,args]of [['version',['--version']],['devices',['--list-devices']],['options',['--help']]]){
  const name='penta-native-profile-'+run+'-'+check;let id;
  try{id=docker(['create','--pull=never','--name',name,'--label','penta.native.profile='+run,'--network','none','--read-only','--tmpfs','/tmp:rw,size=64m','--memory','768m','--memory-swap','768m','--cpus','1','--cap-drop','ALL','--security-opt','no-new-privileges',...flags(app),image,...args]);
   const ran=cp.spawnSync('docker',['start','--attach',id],{encoding:'utf8',windowsHide:true,timeout:45000,maxBuffer:1024*1024});const output=(ran.stdout||'')+'\n'+(ran.stderr||'');fs.writeFileSync(path.join(folder,check+'.log'),output);a.equal(ran.status,0);const c=JSON.parse(docker(['inspect',id]))[0];a.equal(c.State.ExitCode,0);
   if(check==='version'){a.match(output,/11382/);a.ok(output.includes(revision.slice(0,8)));}else if(check==='devices')a.match(output,/CUDA0: Quadro T1000/);else {a.match(output,/--load-mode MODE/);a.match(output,/none: no special loading mode/);a.match(output,/--cache-ram N/);}
   result.checks.push({check,passed:true,sha256:hash(output)});
  }finally{if(id){const c=JSON.parse(docker(['inspect',id]))[0];a.equal(c.Config.Labels['penta.native.profile'],run);a.equal(c.Image,image);docker(['rm','-f',id]);}}
 }}catch(error){result.failure=error.message;}finally{result.inventoryPreserved=docker(['ps','-aq','--no-trunc'])===before;result.passed=result.checks.length===3&&result.inventoryPreserved;fs.writeFileSync(path.join(folder,'result.json'),JSON.stringify(result,null,2));console.log(JSON.stringify({...result,folder}));if(!result.passed)process.exitCode=1;}
}
if(require.main===module){if(process.argv.includes('--probe'))probe().catch(e=>{console.error(e.message);process.exitCode=1;});else console.log(JSON.stringify({profile:profile(),app:verifyArtifacts(),freeVramMiB:gpuFree(),modelLoaded:false}));}
module.exports={profile,validateProfile,verifyArtifacts,gpuFree,flags,memoryFlags};
