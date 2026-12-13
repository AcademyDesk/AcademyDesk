'use strict';
const {test}=require('node:test'),a=require('node:assert/strict');
const {mount,nodes,text,response}=require('./frontend-page-runtime.cjs');
const file='apps/web/src/app/student-onboarding/page.tsx';
async function submit(admissionDate,ok=true){
 let sent,reset=0;
 const page=mount(file,async(url,options)=>{
  if(!options)return response([{id:'synthetic-academy'}]);
  sent=JSON.parse(options.body);return response(ok?{id:'synthetic-student'}:{message:'A student with these details already exists.'},ok);
 });
 await page.flush();const form=nodes(page.render()).find(n=>n.type==='form');
 await form.props.onSubmit({preventDefault(){},currentTarget:{values:{studentFirstName:'Ravi',studentLastName:'Iyer',dateOfBirth:'1999-04-05',admissionDate},reset(){reset++}}});
 await page.flush();return{page,sent,reset};
}
test('optional admission date is absent on the wire and successful intake returns to the student',async()=>{
 const {page,sent,reset}=await submit('');a.equal(sent.admissionDate,null);a.equal(sent.dateOfBirth,'1999-04-05');a.equal(reset,1);a.deepEqual(page.redirects,['/student-management?studentId=synthetic-student&notice=student-created']);
});
test('an explicit admission date survives the real form submission',async()=>{
 const {sent}=await submit('2026-12-13');a.equal(sent.admissionDate,'2026-12-13');
});
test('domain rejection retains entered form and explanation without a success redirect',async()=>{
 const {page,reset}=await submit('',false);a.equal(reset,0);a.deepEqual(page.redirects,[]);a.match(text(page.render()),/A student with these details already exists[.]/);
});
