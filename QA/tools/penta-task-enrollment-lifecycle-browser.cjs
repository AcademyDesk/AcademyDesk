"use strict";
// Actual exported React/Chromium with invented intercepted transport; not native SQL/LLM evidence.
const fs=require('node:fs'),path=require('node:path'),a=require('node:assert/strict');
const {start}=require('./penta-browser-harness.cjs'),{id}=require('./penta-task-fixture.cjs'),{createLifecycleFixture}=require('./penta-task-enrollment-lifecycle-fixture.cjs');
async function main(){
 const browser=await start({academyId:id(1),evidence:path.resolve('.build-check/d125-lifecycle-browser'),prefix:'penta-lifecycle-'});const cases=[];let failure;
 async function pageFor(server,width,theme){const page=await browser.page({role:'AcademyAdmin',workspace:'AcademyAdmin',route:'/penta'},width,async req=>{
  const prefix='/api/academies/'+id(1)+'/penta/chat';if(!req.path.startsWith(prefix+'/tasks'))return{status:404};
  let body;try{body=await server.respond(req.path.slice(prefix.length),req.method,req.body);}catch(error){
   if(error.message==='Discarded reply after real fixture effect'&&req.method==='POST'&&req.path.endsWith('/execute')&&server.effects()===1)return{fail:'Failed'};
   throw error;
  }return{status:req.method==='POST'&&(req.path.endsWith('/prepare')||req.path.endsWith('/execute')||req.path.endsWith('/conversations')||req.path.endsWith('/turns'))?201:200,body};
 },`localStorage.setItem('academydesk.theme',${JSON.stringify(theme)});`);
 await page.wait(`Boolean(document.querySelector('#penta-task-prompt')&&!document.querySelector('#penta-task-prompt').disabled)`);
 await page.evaluate(`document.querySelector('[aria-label="Use ${theme} theme"]').click()`);
 await page.wait(`Boolean(document.querySelector('[data-penta-theme="${theme==='dark'?'orbit':'prism'}"]'))`);return page;
 }
 async function prepare(page){await page.fill('#penta-task-prompt','Apply the reviewed enrollment change.');await page.evaluate(`document.querySelector('#penta-task-prompt').form.requestSubmit()`);await page.click('Review exact changes');await page.wait(`Boolean(document.querySelector('[aria-label="Task details and approval"] input[type="checkbox"]'))`);}
 async function approve(page){a.equal(await page.evaluate(`(${page.button('Approve these details')}).disabled`),true);await page.evaluate(`document.querySelector('[aria-label="Task details and approval"] input[type="checkbox"]').click()`);await page.click('Approve these details');}
 try{
  for(const transfer of [false,true])for(const width of [320,768,1440])for(const theme of ['dark','light']){
   const server=createLifecycleFixture(transfer);let page;
   try{page=await pageFor(server,width,theme);await prepare(page);const text=await page.evaluate(`document.querySelector('[aria-label="Task details and approval"] dl').innerText`);a.ok(text.includes('Leela Rao')&&text.includes('Algebra Morning'));a.doesNotMatch(text,/[0-9a-f]{8}-[0-9a-f-]{27}/);
    if(transfer)a.ok(text.includes('Algebra Evening'));else a.ok(text.includes('None after this change'));
    await approve(page);await page.click('Save enrollment '+(transfer?'transfer':'update'));await page.wait(`document.body.innerText.includes('1 of 1 saved')`);a.equal(server.effects(),1);
    a.equal(await page.evaluate('document.documentElement.scrollWidth<=innerWidth'),true);await page.assertClean();await page.screenshot((transfer?'transfer':'update')+'-'+width+'-'+theme);cases.push({transfer,width,theme,receipt:true});
   }finally{if(page)await page.close();}
  }
  for(const transfer of [false,true]){const server=createLifecycleFixture(transfer,{lose:true});let page;try{page=await pageFor(server,1440,'dark');await prepare(page);await approve(page);await page.click('Save enrollment '+(transfer?'transfer':'update'));await page.wait(`document.body.innerText.includes('Check this same request')`);const posts=server.calls.filter(x=>x.method==='POST').length;await page.click('Recover saved action status');await page.wait(`document.body.innerText.includes('1 of 1 saved')`);a.equal(server.effects(),1);a.equal(server.calls.filter(x=>x.method==='POST').length,posts);await page.assertClean();cases.push({transfer,discardedReply:true,getOnly:true});}finally{if(page)await page.close();}}
  a.equal(cases.length,14);
 }catch(e){failure=e.message;}finally{const cleanup=await browser.close();fs.writeFileSync(path.join(browser.run,'result.json'),JSON.stringify({passed:!failure,cases,failure,cleanup,modelInference:false,realSql:false},null,2));console.log(JSON.stringify({run:browser.run,passed:!failure,cases:cases.length,failure}));if(failure)process.exitCode=1;}
}
main().catch(e=>{console.error(e.message);process.exitCode=1});
