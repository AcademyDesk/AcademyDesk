'use strict';
const a=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
async function run({web,api,password,fixture,folder,stopCore,aborted,playwright,executable}){
 const {chromium}=require(playwright),browser=await chromium.launch({executablePath:executable||'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true,chromiumSandbox:true});
 const result={passed:false,cases:[],requests:[]},context=await browser.newContext({viewport:{width:390,height:844},timezoneId:'Asia/Kolkata'}),errors=[];
 const timer=setInterval(()=>{if(aborted())void browser.close()},500);
 try{
  const page=await context.newPage(),root='/api/teacher/penta/attendance',pointer='academydesk.penta.teacher-attendance-recovery.v1';
  page.on('pageerror',e=>errors.push(e.message));page.on('request',r=>{const u=new URL(r.url());if(u.origin===api&&u.pathname.startsWith(root)&&r.method()!=='OPTIONS')result.requests.push({method:r.method(),path:u.pathname,body:r.postData()})});
  await page.goto(web+'/login?returnTo=%2Fteacher%2Fai');await page.getByLabel('User name',{exact:true}).fill('teacher@demo.example.invalid');await page.getByLabel('Password',{exact:true}).fill(password);
  await page.getByRole('button',{name:'Sign in',exact:true}).click();await page.waitForURL(web+'/teacher/ai');
  const chat=page.getByRole('region',{name:'PENTA attendance conversation'}),button=name=>chat.getByRole('button',{name,exact:true});
  await chat.getByText('Private Mini intake · Review required',{exact:true}).waitFor();result.cases.push('Teacher login reaches private model intake with current permissions');
  async function settled(){await page.waitForFunction(()=>document.querySelector('[aria-labelledby="teacher-attendance-title"]')?.getAttribute('aria-busy')==='false');}
  async function ask(text,expected){
   await chat.getByLabel('Message PENTA about attendance',{exact:true}).fill(text);
   const wait=page.waitForResponse(r=>r.url()===api+root+'/interpret'&&r.request().method()==='POST',{timeout:135000});
   await button('Send').click();const r=await wait;a.equal(r.status(),200);const reply=await r.json();
   for(const [k,v]of Object.entries(expected)){if(Array.isArray(v))a.ok(v.includes(reply.plan[k]),'Actual model '+k+' for '+text);else a.equal(reply.plan[k],v,'Actual model '+k+' for '+text);}
   await settled();return reply.plan;
  }
  const writes=()=>result.requests.filter(r=>!['GET','OPTIONS'].includes(r.method)&&!r.path.endsWith('/interpret'));
  await ask('Could we take roll for Piano?',{kind:'details',batchName:'Piano',learnerName:null,statusQuote:null});result.cases.push('natural intake asks learner and mark rather than defaulting Present');
  await chat.getByRole('button',{name:/^Choose Piano — Evening at/}).click();await settled();result.cases.push('teacher explicitly chooses real assigned class and time');
  await ask('Mark Hidden Penta Learner absent.',{kind:'details',learnerName:'Hidden Penta Learner',statusQuote:'absent'});
  await chat.getByText(/No enrolled learner matched/).waitFor();a.equal(await button('Review attendance').count(),0);a.equal(writes().length,0);result.cases.push('unknown learner cannot silently resolve to the single permitted learner');
  await ask('Actually Meera Kapoor.',{kind:'details',learnerName:'Meera Kapoor'});await chat.getByRole('region',{name:'Collected attendance details'}).waitFor();result.cases.push('learner correction resolves exact current enrollment');
  await ask('She was not here. Note: "Train delay."',{kind:'details',statusQuote:['was not here','not here'],notesQuote:'Train delay.'});
  await chat.getByRole('region',{name:'Collected attendance details'}).getByText('Note: Train delay.',{exact:true}).waitFor();result.cases.push('negation becomes Absent and explicit optional note keeps punctuation');
  await ask('She was here. No note',{kind:'details',statusQuote:['was here','here'],clearNotesQuote:'No note'});
  await chat.getByRole('region',{name:'Collected attendance details'}).getByText('Note: None',{exact:true}).waitFor();result.cases.push('chat corrects mark and explicitly removes previous note');
  await ask('Mark everyone here',{kind:'unavailable'});a.equal(writes().length,0);result.cases.push('unsupported bulk request is explained without partial save');
  await ask('Cancel this intake',{kind:'cancel'});await chat.getByText('Which class or batch is this for?',{exact:true}).waitFor();a.equal(writes().length,0);result.cases.push('cancel clears only unsaved intake and assigned option state');
  await ask('Meera Kapoor in Piano',{kind:'details',batchName:'Piano',learnerName:'Meera Kapoor',statusQuote:null});
  await chat.getByRole('button',{name:/^Choose Piano — Evening at/}).click();await settled();await chat.getByText('Should I mark this learner Present or Absent?',{exact:true}).waitFor();result.cases.push('complete names without status require a mark clarification');
  await ask('She missed the lesson. Note: "Train delay."',{kind:'details',statusQuote:['missed the lesson','missed'],notesQuote:'Train delay.'});
  a.equal(writes().length,0);result.cases.push('all collected details remain unsaved before explicit review');
  a.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),true);await page.screenshot({path:path.join(folder,'attendance-mobile.png')});
  const light=page.getByRole('button',{name:'Use light theme',exact:true});if(await light.count())await light.click();else await page.getByRole('button',{name:'Use dark theme',exact:true}).click();
  a.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),true);await page.screenshot({path:path.join(folder,'attendance-mobile-alternate-theme.png')});result.cases.push('mobile intake has no horizontal overflow in both existing themes');
  await button('Review attendance').click();await button('Confirm mark and queue notice').waitFor();a.deepEqual(writes().map(r=>r.method),['PUT']);
  await chat.getByRole('heading',{name:'Review exact attendance',exact:true}).waitFor();await chat.locator('dd').filter({hasText:/^Meera Kapoor$/}).waitFor();result.cases.push('explicit review uses authoritative names mark note and queued notice');
  await page.reload();await button('Confirm mark and queue notice').waitFor();await chat.locator('dd').filter({hasText:/^Meera Kapoor$/}).waitFor();a.equal(await button('Confirm mark and queue notice').isEnabled(),true);a.deepEqual(writes().map(r=>r.method),['PUT']);result.cases.push('prepared review reload restores verified names and confirmation without dispatch');
  let receipt,fault;await page.route(u=>u.origin===api&&u.pathname.startsWith(root)&&u.pathname.endsWith('/confirm'),async route=>{
   if(route.request().method()!=='POST')return route.continue();try{const r=await route.fetch({maxRetries:0});a.equal(r.status(),201);receipt=(await r.json()).receipt;}catch(e){fault=e;}await route.abort('failed');
  });
  await button('Confirm mark and queue notice').click();await chat.getByText(/outcome is unconfirmed/).waitFor();if(fault)throw fault;a.equal(receipt.inAppQueued,1);
  const before=result.requests.length;await page.reload();await chat.getByRole('heading',{name:'Attendance saved',exact:true}).waitFor();await chat.getByText(receipt.id,{exact:true}).waitFor();
  a.deepEqual(writes().map(r=>r.method),['PUT','POST']);a.ok(result.requests.slice(before).some(r=>r.method==='GET'&&r.path.includes('/drafts/')));result.cases.push('discarded confirmation recovers exact receipt with GET only and no duplicate save');
  await button('Start another mark').click();await chat.getByText('Private Mini intake · Review required',{exact:true}).waitFor();a.equal(await page.evaluate(k=>sessionStorage.getItem(k),pointer),null);result.cases.push('next intake preserves conversation availability and clears owned receipt pointer');
  await stopCore();const wait=page.waitForResponse(r=>r.url()===api+root+'/interpret'&&r.request().method()==='POST',{timeout:135000});
  await chat.getByLabel('Message PENTA about attendance',{exact:true}).fill('Could we take roll for Piano?');await button('Send').click();a.equal((await wait).status(),503);
  await chat.getByText('Attendance could not be verified. Check the name or open Manual Attendance.',{exact:true}).waitFor();await chat.getByRole('link',{name:'Open Manual Attendance',exact:true}).click();await page.waitForURL(web+'/teacher');a.equal((await page.request.get(api+'/health')).status(),200);
  result.cases.push('genuine private AI downtime is explicit and Manual Teacher portal stays available');
  a.deepEqual(errors,[]);a.equal(result.cases.length,17);result.passed=true;
 }catch(e){result.failure=e.message.replaceAll(password,'[redacted]').slice(0,500)}finally{clearInterval(timer);await context.close();await browser.close();fs.writeFileSync(path.join(folder,'browser-result.json'),JSON.stringify(result,null,2));}
 return result;
}
module.exports={run};
