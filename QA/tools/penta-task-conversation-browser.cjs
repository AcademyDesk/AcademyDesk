'use strict';
// Actual exported React UI + native Chromium, intercepted invented transport.
// SQL/model acceptance is deliberately separate and must not be inferred here.
const a=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const {start}=require('./penta-browser-harness.cjs'),{id,createFixture}=require('./penta-task-fixture.cjs');
const root=path.resolve(__dirname,'../..');
async function main(){
 const browser=await start({academyId:id(1),evidence:path.join(root,'.build-check/d120-task-browser'),prefix:'penta-task-'});
 const cases=[];let failure=null;
 try{
  for(const width of [320,768,1440])for(const theme of ['light','dark']){
   const server=createFixture();let page;
   try{
    page=await browser.page({role:'AcademyAdmin',workspace:'AcademyAdmin',route:'/penta'},width,async req=>{
      const prefix=`/api/academies/${server.academy}/penta/chat`;
      if(req.path.startsWith(prefix+'/tasks'))return server.respond(req.path.slice(prefix.length)+(Object.keys(req.query).length?'?'+new URLSearchParams(req.query):''),req.method,req.body);
      return{status:404};
    },`localStorage.setItem('academydesk.theme',${JSON.stringify(theme)});`);
    await page.wait(`Boolean(document.querySelector('#penta-task-prompt')&&!document.querySelector('#penta-task-prompt').disabled)`);
    await page.evaluate(`document.querySelector('[aria-label="Use ${theme} theme"]').click()`);
    await page.wait(`document.documentElement.dataset.theme===${JSON.stringify(theme)}&&Boolean(document.querySelector('[data-penta-theme="${theme==='dark'?'orbit':'prism'}"]'))`);
    if(width===1440)a.equal(await page.evaluate(`(()=>{const r=document.querySelector('#penta-task-prompt').getBoundingClientRect();return r.top>=0&&r.bottom<=innerHeight})()`),true,'Desktop composer must stay visible');
    await page.fill('#penta-task-prompt','Create Anika Shah, a Mathematics group, and enroll her.');
    await page.evaluate(`document.querySelector('#penta-task-prompt').form.requestSubmit()`);
    await page.wait(`document.querySelectorAll('[aria-label="Task details and approval"] li').length===3`);
    for(const label of ['student intake','new batch','enrollment']){
      await page.click('Review exact changes');
      await page.wait(`Boolean(${page.button('Approve these details')}&&document.querySelector('[aria-label="Task details and approval"] input[type="checkbox"]')&&!document.querySelector('[aria-label="Task details and approval"] input[type="checkbox"]').disabled)`);
      a.equal(await page.evaluate(`(${page.button('Approve these details')}).disabled`),true,'Review must bind an explicit unchecked confirmation');
      if(label==='new batch'){
       const fields=await page.evaluate(`document.querySelector('[aria-label="Task details and approval"] dl').innerText`);
       for(const name of ['Mathematics','Central campus','Meera Sen'])a.ok(fields.includes(name),'Readable host reference '+name);
       a.doesNotMatch(fields,/[0-9a-f]{8}-[0-9a-f-]{27}/,'Raw IDs belong in the separate disclosure');
       await page.evaluate(`document.querySelector('[aria-label="Task details and approval"] input[type="checkbox"]').click()`);
       const posts=server.calls.filter(c=>c.method==='POST').length;await page.reload();
       await page.wait(`Boolean(${page.button('Approve these details')}&&document.querySelector('[aria-label="Task details and approval"] input[type="checkbox"]')&&!document.querySelector('[aria-label="Task details and approval"] input[type="checkbox"]').disabled)`);
       a.equal(await page.evaluate(`document.querySelector('[aria-label="Task details and approval"] input[type="checkbox"]').checked`),false,'Reload must require fresh explicit consent');
       a.equal(server.calls.filter(c=>c.method==='POST').length,posts,'Review recovery must GET only');
       await page.evaluate(`document.querySelector('[aria-label="Task details and approval"] details').open=true`);
       const refs=await page.evaluate(`document.querySelector('[aria-label="Task details and approval"] details').innerText`);
       for(const key of [8,9,11])a.ok(refs.includes(id(key)),'Exact reference is retained');
       await page.wait(`document.documentElement.dataset.theme===${JSON.stringify(theme)}&&Boolean(document.querySelector('[data-penta-theme="${theme==='dark'?'orbit':'prism'}"]'))`);
       await page.assertClean();await page.screenshot(`batch-review-${width}-${theme==='dark'?'orbit-dark':'prism-light'}`);
      }
      await page.evaluate(`document.querySelector('[aria-label="Task details and approval"] input[type="checkbox"]').click()`);
      await page.click('Approve these details');
      await page.click('Save '+label);
      await page.wait(`document.body?.innerText?.includes(${JSON.stringify(label==='student intake'?'1 of 3 saved':label==='new batch'?'2 of 3 saved':'3 of 3 saved')})`);
    }
    a.deepEqual(server.effects,{students:1,batches:1,enrollments:1});
    a.equal(server.calls.filter(c=>c.path.endsWith('/execute')).length,3);
    const before=server.calls.filter(c=>c.method==='POST').length;await page.reload();
    await page.wait(`document.body?.innerText?.includes('3 of 3 saved')`);
    a.equal(server.calls.filter(c=>c.method==='POST').length,before,'Reload must GET-recover without planner/write replay');
    await page.assertClean();await page.screenshot(`completed-${width}-${theme}`);
    cases.push({width,theme,assertedTheme:theme==='dark'?'orbit':'prism',readableHostLabels:true,exactIdsRetained:true,consentResetOnReload:true,threeReviewedSaves:true,getOnlyReload:true,noHorizontalOverflow:true});
   }finally{if(page)await page.close();}
  }
  const server=createFixture({loseExecute:'students'});let p;
  try{
   p=await browser.page({role:'Owner',workspace:'AcademyAdmin',route:'/penta'},1440,async req=>{
     const prefix=`/api/academies/${server.academy}/penta/chat`;
     if(!req.path.startsWith(prefix+'/tasks'))return{status:404};
     try{return await server.respond(req.path.slice(prefix.length),req.method,req.body)}catch(error){if(/lost execute/.test(error.message))return{fail:'ConnectionClosed'};throw error;}
   });
   await p.wait(`Boolean(document.querySelector('#penta-task-prompt')&&!document.querySelector('#penta-task-prompt').disabled)`);
   await p.fill('#penta-task-prompt','Create a student and enroll her in a new batch.');await p.evaluate(`document.querySelector('#penta-task-prompt').form.requestSubmit()`);
   await p.click('Review exact changes');
   await p.wait(`Boolean(document.querySelector('[aria-label="Task details and approval"] input[type="checkbox"]')&&!document.querySelector('[aria-label="Task details and approval"] input[type="checkbox"]').disabled)`);
   await p.evaluate(`document.querySelector('[aria-label="Task details and approval"] input[type="checkbox"]').click()`);
   await p.click('Approve these details');await p.click('Save student intake');
   await p.wait(`document.body?.innerText?.includes('Check this same request')`);
   const posts=server.calls.filter(c=>c.method==='POST').length;await p.click('Recover saved action status');
   await p.wait(`document.body?.innerText?.includes('1 of 3 saved')`);
   a.equal(server.effects.students,1);a.equal(server.calls.filter(c=>c.method==='POST').length,posts);
   await p.assertClean();await p.screenshot('unknown-result-recovered');cases.push({lostReply:true,getOnlyRecovery:true,oneStudent:true});
  }finally{if(p)await p.close();}
 }catch(e){failure=e.message;}finally{
  const cleanup=await browser.close();fs.writeFileSync(path.join(browser.run,'result.json'),JSON.stringify({passed:failure===null,cases,failure,cleanup,modelInference:false,realSql:false},null,2));
  console.log(JSON.stringify({run:browser.run,cases:cases.length,passed:failure===null,failure}));if(failure)process.exitCode=1;
 }
}
main().catch(e=>{console.error(e.message);process.exitCode=1});
