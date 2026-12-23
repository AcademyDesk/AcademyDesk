"use strict";
// Current React export with synthetic transport. Not a real model/SQL acceptance packet.
const a=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const {start}=require('./penta-browser-harness.cjs'),{id}=require('./penta-task-fixture.cjs');
const {createUnifiedFixture}=require('./penta-unified-fixture.cjs');
async function main(){
 const browser=await start({academyId:id(1),evidence:path.resolve('.build-check/d127-unified-browser'),prefix:'penta-unified-'});
 const cases=[];let failure=null;
 async function pageFor(server,width,theme){return browser.page({role:'AcademyAdmin',workspace:'AcademyAdmin',route:'/penta'},width,async req=>{
  const prefix=`/api/academies/${server.academy}/penta/chat`;
  if(req.path.startsWith(prefix+'/tasks')){
   try{return await server.respond(req.path.slice(prefix.length),req.method,req.body);}
   catch(error){if(error.message==='Discarded read reply')return {fail:'Failed'};throw error;}
  }
  return {status:404};
 },`localStorage.setItem('academydesk.theme',${JSON.stringify(theme)});`);}
 async function send(p,text){await p.fill('#penta-task-prompt',text);await p.evaluate("document.querySelector('#penta-task-prompt').form.requestSubmit()");}
 try{
  for(const width of [320,768,1440])for(const theme of ['light','dark']){
   const server=createUnifiedFixture();let p;
   try{
    p=await pageFor(server,width,theme);await p.wait("Boolean(document.querySelector('#penta-task-prompt')&&!document.querySelector('#penta-task-prompt').disabled)");
    await p.evaluate(`document.querySelector('[aria-label="Use ${theme} theme"]').click()`);
    await p.wait(`document.documentElement.dataset.theme===${JSON.stringify(theme)}`);
    a.equal(await p.evaluate("Boolean(document.querySelector('[aria-label=\"Conversation mode\"]'))"),false,'Unified view must not require read/write mode choice');
    await send(p,'Create the synthetic task');await p.wait("document.querySelectorAll('[aria-label=\"Task details and approval\"] li').length===3");
    await send(p,'Read synthetic teachers');await p.wait("Boolean(document.querySelector('[aria-label=\"Verified academy result\"]'))");
    a.equal(await p.evaluate("document.body.innerText.includes('Synthetic Teacher')"),true);
    a.equal(await p.evaluate("document.querySelectorAll('[aria-label=\"Task details and approval\"] li').length"),3,'Read retained draft');
    const posts=server.calls.filter(c=>c.method==='POST').length;await p.reload();
    await p.wait("Boolean(document.querySelector('[aria-label=\"Verified academy result\"]'))");
    a.equal(server.calls.filter(c=>c.method==='POST').length,posts,'Reload is GET only');
    a.equal(server.operations.size,0,'No operation prepared automatically');await p.assertClean();
    await p.screenshot(`unified-${width}-${theme}`);cases.push({width,theme,sharedTranscript:true,draftPreserved:true,getOnlyReload:true});
   }finally{if(p)await p.close();}
  }
  const server=createUnifiedFixture(undefined,true);let p;
  try{
   p=await pageFor(server,1280,'light');await p.wait("Boolean(document.querySelector('#penta-task-prompt')&&!document.querySelector('#penta-task-prompt').disabled)");
   await send(p,'Read synthetic teachers');await p.wait("document.body.innerText.includes('Check this same request')");
   const posts=server.calls.filter(c=>c.method==='POST').length;await p.click('Recover saved action status');
   await p.wait("Boolean(document.querySelector('[aria-label=\"Verified academy result\"]'))");
   a.equal(server.calls.filter(c=>c.method==='POST').length,posts);await p.assertClean();cases.push({lostReadReply:true,getOnlyRecovery:true});
  }finally{if(p)await p.close();}
 }catch(error){failure=error.message;}finally{
  const cleanup=await browser.close();fs.writeFileSync(path.join(browser.run,'result.json'),JSON.stringify({passed:failure===null,cases,failure,cleanup,modelInference:false,realSql:false},null,2));
  console.log(JSON.stringify({run:browser.run,passed:failure===null,cases:cases.length,failure}));if(failure)process.exitCode=1;
 }
}
main().catch(error=>{console.error(error.message);process.exitCode=1;});
