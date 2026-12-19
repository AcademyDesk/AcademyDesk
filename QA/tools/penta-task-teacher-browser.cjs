'use strict';
// Actual exported React/Chromium with invented intercepted transport only.
// Real domain/Identity/model acceptance is a separate native packet.
const a=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const {start}=require('./penta-browser-harness.cjs'),{id,createFixture}=require('./penta-task-fixture.cjs');
const root=path.resolve(__dirname,'../..');
async function main(){
 const browser=await start({academyId:id(1),evidence:path.join(root,'.build-check/d122-teacher-browser'),prefix:'penta-teacher-'});
 const cases=[];let failure=null;
 try{
  for(const width of [320,768,1440])for(const theme of ['light','dark']){
   const server=createFixture({teacher:true});let page;
   try{
    page=await browser.page({role:'AcademyAdmin',workspace:'AcademyAdmin',route:'/penta'},width,async req=>{
     const prefix=`/api/academies/${server.academy}/penta/chat`;
     if(req.path.startsWith(prefix+'/tasks'))return server.respond(req.path.slice(prefix.length),req.method,req.body);
     return{status:404};
    });
    await page.wait(`Boolean(document.querySelector('#penta-task-prompt')&&!document.querySelector('#penta-task-prompt').disabled)`);
    await page.evaluate(`document.querySelector('[aria-label="Use ${theme} theme"]').click()`);
    await page.wait(`document.documentElement.dataset.theme===${JSON.stringify(theme)}&&Boolean(document.querySelector('[data-penta-theme="${theme==='dark'?'orbit':'prism'}"]'))`);
    await page.fill('#penta-task-prompt','Create Meera Sen as a new teacher, then create and assign her Mathematics group.');
    await page.evaluate(`document.querySelector('#penta-task-prompt').form.requestSubmit()`);
    await page.wait(`document.querySelectorAll('[aria-label="Task details and approval"] li').length===2`);
    for(const label of ['new teacher','new batch']){
     await page.click('Review exact changes');
     await page.wait(`Boolean(${page.button('Approve these details')}&&document.querySelector('[aria-label="Task details and approval"] input[type="checkbox"]')&&!document.querySelector('[aria-label="Task details and approval"] input[type="checkbox"]').disabled)`);
     a.equal(await page.evaluate(`(${page.button('Approve these details')}).disabled`),true);
     if(label==='new teacher'){
      const text=await page.text();a.ok(text.includes('This creates a teacher record without a login account.'));a.ok(text.includes('Central campus'));
      await page.evaluate(`document.querySelector('[aria-label="Task details and approval"] dl').scrollIntoView({block:'center'})`);
      a.equal(await page.evaluate(`(()=>{const r=document.querySelector('[aria-label="Task details and approval"] dl').getBoundingClientRect();return r.top>=0&&r.bottom<=innerHeight})()`),true,'Teacher review fields must be reachable in the visible viewport');
      await page.assertClean();await page.screenshot(`teacher-review-${width}-${theme==='dark'?'orbit-dark':'prism-light'}`);
     }
     await page.evaluate(`document.querySelector('[aria-label="Task details and approval"] input[type="checkbox"]').click()`);
     await page.click('Approve these details');await page.click('Save '+label);
     await page.wait(`document.body?.innerText?.includes(${JSON.stringify(label==='new teacher'?'1 of 2 saved':'2 of 2 saved')})`);
    }
    a.deepEqual(server.effects,{teachers:1,batches:1});
    a.equal([...server.operations.values()].find(v=>v.details).details.teacherId,id(103));
    a.ok(await page.evaluate(`Array.from(document.querySelectorAll('a')).some(a=>a.getAttribute('href')==='/teachers'&&a.textContent.includes('Open in Manual'))`));
    const posts=server.calls.filter(c=>c.method==='POST').length;await page.reload();await page.wait(`document.body?.innerText?.includes('2 of 2 saved')`);
    a.equal(server.calls.filter(c=>c.method==='POST').length,posts);a.equal(server.effects.teachers,1);
    await page.assertClean();cases.push({width,theme,explicitTeacherReview:true,readableBranch:true,noLoginAccountClaim:true,teacherToBatch:true,getOnlyReload:true,noOverflow:true});
   }finally{if(page)await page.close();}
  }
 }catch(error){failure=error.message;}finally{
  const cleanup=await browser.close();fs.writeFileSync(path.join(browser.run,'result.json'),JSON.stringify({passed:!failure,cases,failure,cleanup,modelInference:false,realSql:false},null,2));
  console.log(JSON.stringify({run:browser.run,cases:cases.length,passed:!failure,failure}));if(failure)process.exitCode=1;
 }
}
main().catch(error=>{console.error(error.message);process.exitCode=1});
