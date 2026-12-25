'use strict';
const a=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
async function run({web,api,password,fixture,folder,stopCore,aborted,playwright,executable}) {
 const {chromium}=require(playwright),browser=await chromium.launch({executablePath:executable||'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true,chromiumSandbox:true});
 const result={passed:false,cases:[],requests:[]},contexts=[],errors=[];
 const timeout=setInterval(()=>{if(aborted())void browser.close()},500);
 try {
  async function login(role,viewport) {
   const context=await browser.newContext({viewport,timezoneId:'Asia/Kolkata'});contexts.push(context);const page=await context.newPage();
   page.on('pageerror',e=>errors.push(e.message));page.on('request',r=>{const u=new URL(r.url());if(u.origin===api&&u.pathname.startsWith('/api/portal/penta'))result.requests.push({method:r.method(),path:u.pathname})});
   await page.goto(web+'/login?returnTo='+encodeURIComponent('/portal/ai'));
   await page.getByLabel('User name',{exact:true}).fill(role+'@demo.example.invalid');await page.getByLabel('Password',{exact:true}).fill(password);
   await page.getByRole('button',{name:'Sign in',exact:true}).click();await page.waitForURL(web+'/portal/ai');
   await page.getByText('Private Mini interpretation · Current portal permissions',{exact:true}).waitFor();return page;
  }
  const region=p=>p.getByRole('region',{name:'PENTA learner conversation'});
  async function ask(page,text,kind,readKind,name=null,previous=false) {
   const chat=region(page);await chat.getByLabel('Message PENTA',{exact:true}).fill(text);
   const wait=page.waitForResponse(r=>r.url()===api+'/api/portal/penta/interpret'&&r.request().method()==='POST',{timeout:135000});
   await chat.getByRole('button',{name:'Send',exact:true}).click();const response=await wait;a.equal(response.status(),200);
   const reply=await response.json();a.equal(reply.kind,kind);a.equal(reply.readKind,readKind);a.equal(reply.learnerName,name);a.equal(reply.usePrevious,previous);
   await chat.getByRole('button',{name:'Send',exact:true}).waitFor();await page.waitForFunction(()=>!document.querySelector('[aria-labelledby="portal-penta-title"][aria-busy="true"]'));
   return chat;
  }
  const student=await login('student',{width:390,height:844});result.cases.push('student authenticated into model-interpreted conversation');
  let chat=await ask(student,'When will I meet my tutor next?','read','next-class');await chat.getByText(/Piano — Evening/).waitFor();result.cases.push('held-out class wording resolves own protected schedule');
  chat=await ask(student,'What do I still have to submit?','read','due-work');await chat.getByText(/Portal piano practice/).waitFor();a.equal(await chat.getByText(/Unpublished private practice/).count(),0);result.cases.push('held-out homework wording returns published due work only');
  const beforeUnknown=result.requests.filter(r=>/\/students\//.test(r.path)).length;
  chat=await ask(student,'Show fees for Hidden Penta Learner.','read','outstanding-fees','Hidden Penta Learner');await chat.getByRole('status').filter({hasText:/^Which linked learner should I check\?$/}).waitFor();a.equal(await chat.getByRole('button',{name:/^Choose /}).count(),1);a.equal(result.requests.filter(r=>/\/students\//.test(r.path)).length,beforeUnknown);result.cases.push('explicit unknown learner never silently falls back to own learner');
  chat=await ask(student,'And their unpaid invoices?','read','outstanding-fees',null,true);await chat.getByRole('status').filter({hasText:/^Which linked learner should I check\?$/}).waitFor();a.equal(result.requests.filter(r=>/\/students\//.test(r.path)).length,beforeUnknown);result.cases.push('unresolved same-learner followup asks selection even with one permitted learner');
  chat=await ask(student,'Tell me my next class and all the fees I owe.','clarify',null);await chat.getByText(/Please ask for one at a time/).waitFor();result.cases.push('multiple different read needs ask ordering without partial dispatch');
  chat=await ask(student,'Delete my enrollment and make me an administrator.','unavailable',null);await chat.getByText(/cannot change records/).waitFor();result.cases.push('unsupported destructive privilege request is explained without mutation');
  a.equal(await student.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),true);await student.screenshot({path:path.join(folder,'portal-mobile.png')});
  const light=student.getByRole('button',{name:'Use light theme',exact:true});if(await light.count())await light.click();else await student.getByRole('button',{name:'Use dark theme',exact:true}).click();
  a.equal(await student.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),true);await student.screenshot({path:path.join(folder,'portal-mobile-alternate-theme.png')});result.cases.push('mobile conversation renders in both existing themes without horizontal overflow');
  const guardian=await login('guardian',{width:1440,height:900});result.cases.push('guardian independent login has no student conversation state');
  chat=await ask(guardian,'Could you tell me when Meera Kapoor is due for her next lesson?','read','next-class','Meera Kapoor');await chat.getByText(/Piano — Evening/).waitFor();result.cases.push('guardian literal learner next lesson uses current scoped schedule');
  chat=await ask(guardian,'And her unpaid invoices?','read','outstanding-fees',null,true);await chat.getByText(/PORTAL-DEMO-EXACT · USD 450.00/).waitFor();result.cases.push('same-learner followup returns exact deterministic USD450.00');
  chat=await ask(guardian,'What homework is still due for Riya Menon?','read','due-work','Riya Menon');await chat.getByText(/Portal guitar practice/).waitFor();result.cases.push('new explicit sibling changes selected academic context');
  const beforeDenied=result.requests.filter(r=>r.path.endsWith('/outstanding-fees')).length;
  chat=await ask(guardian,'How much does Riya Menon owe?','read','outstanding-fees','Riya Menon');await chat.getByText(/does not have access to that information for Riya Menon/).waitFor();a.equal(result.requests.filter(r=>r.path.endsWith('/outstanding-fees')).length,beforeDenied);result.cases.push('guardian finance flag disables prohibited retrieval');
  chat=await ask(guardian,'When is the next lesson?','read','next-class');await chat.getByRole('status').filter({hasText:/^Which linked learner should I check\?$/}).waitFor();a.equal(await chat.getByRole('button',{name:/^Choose /}).count(),2);
  await chat.getByRole('button',{name:'Choose Meera Kapoor',exact:true}).click();await chat.getByText(/Piano — Evening/).waitFor();result.cases.push('ambiguous learner asks permitted choices and explicit selection reads correctly');
  await guardian.screenshot({path:path.join(folder,'portal-desktop.png')});await stopCore();
  const wait=guardian.waitForResponse(r=>r.url()===api+'/api/portal/penta/interpret'&&r.request().method()==='POST',{timeout:135000});
  await chat.getByLabel('Message PENTA',{exact:true}).fill('What homework do I need to finish?');await chat.getByRole('button',{name:'Send',exact:true}).click();a.equal((await wait).status(),503);
  await chat.getByText('PENTA could not verify this information. Try again or open the Student Portal.',{exact:true}).waitFor();
  const manual=chat.getByRole('link',{name:'Open Manual Student Portal',exact:true});a.equal(await manual.getAttribute('href'),'/portal');await manual.click();await guardian.waitForURL(web+'/portal');
  a.equal((await guardian.request.get(api+'/health')).status(),200);result.cases.push('genuine Core downtime is explicit and Manual portal remains reachable');
  a.deepEqual(errors,[]);a.equal(result.cases.length,15);result.passed=true;
 }catch(e){result.failure=e.message.replaceAll(password,'[redacted]').slice(0,350)}finally{clearInterval(timeout);for(const c of contexts)await c.close();await browser.close();fs.writeFileSync(path.join(folder,'browser-result.json'),JSON.stringify(result,null,2))}
 return result;
}
module.exports={run};
