const test=require('node:test'),a=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const{bindings,validateApproval,validateAttempt,validationResult,selectProposal}=require('./penta-core-repair-window.cjs');
test('complete predicate replay retains exact prior acceptance and uses fresh state',()=>{
 const previous=selectProposal('QA/HANDOFF/D84_EVIDENCE_PREDICATES_4B_REGRESSION_2026-12-05.json');
 const next=selectProposal('QA/HANDOFF/D85_COMPLETE_CRITERIA_4B_REGRESSION_2026-12-05.json');
 const old=JSON.parse(fs.readFileSync(previous.file)),current=JSON.parse(fs.readFileSync(next.file));
 a.notEqual(previous.directory,next.directory);a.deepEqual(current.cases,old.cases);
 a.deepEqual(current.model,old.model);a.deepEqual(current.limits,old.limits);a.equal(current.may_execute,false);
 a.equal(current.mini_base,'d9c20f86a9b0a1d4605ef6152a1c6a09de40ee6e');
});
test('evidence-bound predicates retain frozen cases and limits with independent state',()=>{
 const previous=selectProposal('QA/HANDOFF/D83_EXPLICIT_CRITERIA_4B_REGRESSION_2026-12-05.json');
 const next=selectProposal('QA/HANDOFF/D84_EVIDENCE_PREDICATES_4B_REGRESSION_2026-12-05.json');
 const old=JSON.parse(fs.readFileSync(previous.file)),current=JSON.parse(fs.readFileSync(next.file));
 a.notEqual(previous.directory,next.directory);a.deepEqual(current.cases,old.cases);
 a.deepEqual(current.model,old.model);a.deepEqual(current.limits,old.limits);a.equal(current.may_execute,false);
 a.equal(current.mini_base,'3a3ae6aecd52f9b0493500d68bdae7cd737287f2');
});
test('repair window rejects missing approval and any altered binding',()=>{
  a.throws(()=>validateApproval({approved:false,...bindings()}),/approval missing/);
  for(const key of Object.keys(bindings()))a.throws(()=>validateApproval({approved:true,...bindings(),[key]:'synthetic-invalid'}),/binding changed/);
});
test('reviewed continuation has distinct state and cannot reuse an arbitrary window path',()=>{
  const first=selectProposal('QA/HANDOFF/D76_CORE_4B_REPAIR_WINDOW_2026-11-28.json'),next=selectProposal('QA/HANDOFF/D77_REFERENCE_4B_REPAIR_WINDOW_2026-11-28.json');
  a.notEqual(first.directory,next.directory);
  a.throws(()=>selectProposal('QA/HANDOFF/arbitrary.json'),/Unreviewed proposal file/);
  a.throws(()=>selectProposal('.build-check/D77_REFERENCE_4B_REPAIR_WINDOW_2026-11-28.json'),/Unreviewed proposal path/);
});
test('attempt limit, deadline and source/code retries are independently enforced',()=>{
  a.doesNotThrow(()=>validateAttempt({deadline:20,attempts:[]},'new',10,'code-new'));
  a.throws(()=>validateAttempt({deadline:10,attempts:[]},'new',10),/expired/);
  a.throws(()=>validateAttempt({deadline:20,attempts:[{},{},{}]},'new',10),/Attempt limit/);
  a.throws(()=>validateAttempt({deadline:20,attempts:[{accepted:true}]},'new',10),/Successful window/);
  a.throws(()=>validateAttempt({deadline:20,attempts:[{mini:'new'}]},'new',10),/Same-source/);
  a.throws(()=>validateAttempt({deadline:20,attempts:[{mini:'old',sourceHash:'same-code'}]},'new',10,'same-code'),/Unchanged model-code/);
});
test('validation evidence must match exact source, hash, coverage and all passing counters',()=>{
  const dir=path.resolve(__dirname,'../../.build-check/d76-validation-tests');fs.mkdirSync(dir,{recursive:true});const file=path.join(dir,'synthetic.xml');
  const make=(xml,mini='synthetic-source')=>{fs.writeFileSync(file,xml);return{mini,xml:file,xmlSha256:require('crypto').createHash('sha256').update(xml).digest('hex')};};
  a.equal(validationResult(make('<testsuite tests="361" failures="0" errors="0" skipped="0"></testsuite>'),'synthetic-source'),361);
  a.throws(()=>validationResult(make('<testsuite tests="361" failures="1" errors="0" skipped="0"></testsuite>'),'synthetic-source'),/fully pass/);
  a.throws(()=>validationResult(make('<testsuite tests="360" failures="0" errors="0" skipped="0"></testsuite>'),'synthetic-source'),/coverage missing/);
  a.throws(()=>validationResult(make('<testsuite tests="361" failures="0" errors="0" skipped="0"></testsuite>'),'another-source'),/another Mini/);
});

test('standing-authorized catalog window preserves frozen cases and resource limits with distinct state',()=>{
 const previous=JSON.parse(fs.readFileSync(selectProposal('QA/HANDOFF/D77_REFERENCE_4B_REPAIR_WINDOW_2026-11-28.json').file));
 const selected=selectProposal('QA/HANDOFF/D78_ACTION_CATALOG_4B_WINDOW_2026-11-28.json'),current=JSON.parse(fs.readFileSync(selected.file));
 a.deepEqual(current.cases,previous.cases);a.deepEqual(current.limits,previous.limits);a.deepEqual(current.model,previous.model);
 a.notEqual(selected.directory,selectProposal('QA/HANDOFF/D77_REFERENCE_4B_REPAIR_WINDOW_2026-11-28.json').directory);
 a.equal(current.may_execute,false);
});

test('new diagnostic transport binding uses a fresh window without changing semantic/resource acceptance',()=>{
 const old=selectProposal('QA/HANDOFF/D78_ACTION_CATALOG_4B_WINDOW_2026-11-28.json'),next=selectProposal('QA/HANDOFF/D79_CATALOG_TRANSPORT_4B_WINDOW_2026-11-28.json');
 const a0=JSON.parse(fs.readFileSync(old.file)),a1=JSON.parse(fs.readFileSync(next.file));
 a.notEqual(old.directory,next.directory);a.deepEqual(a1.cases,a0.cases);a.deepEqual(a1.model,a0.model);a.deepEqual(a1.limits,a0.limits);
});

test('semantic-scope continuation has fresh state and preserves the frozen cases and resource profile',()=>{
 const previous=selectProposal('QA/HANDOFF/D79_CATALOG_TRANSPORT_4B_WINDOW_2026-11-28.json'),next=selectProposal('QA/HANDOFF/D80_SEMANTIC_SCOPE_4B_WINDOW_2026-12-01.json');
 const old=JSON.parse(fs.readFileSync(previous.file)),current=JSON.parse(fs.readFileSync(next.file));a.notEqual(previous.directory,next.directory);
 a.deepEqual(current.cases,old.cases);a.deepEqual(current.limits,old.limits);a.deepEqual(current.model,old.model);a.equal(current.may_execute,false);
});

test('fresh-query diagnostic keeps model/safety profile and reduces execution to one unchanged-source attempt',()=>{
 const a0=selectProposal('QA/HANDOFF/D80_SEMANTIC_SCOPE_4B_WINDOW_2026-12-01.json'),a1=selectProposal('QA/HANDOFF/D81_FRESH_QUERY_4B_DIAGNOSTIC_2026-12-01.json');
 const old=JSON.parse(fs.readFileSync(a0.file)),next=JSON.parse(fs.readFileSync(a1.file));a.notEqual(a0.directory,a1.directory);a.deepEqual(next.model,old.model);
 a.equal(next.limits.max_attempts,1);a.equal(next.limits.max_total_seconds,900);a.equal(next.cases.length,14);a.equal(new Set(next.cases.map(x=>x.id)).size,14);
 for(const key of Object.keys(old.limits).filter(x=>!['max_attempts','max_total_seconds'].includes(x)))a.equal(next.limits[key],old.limits[key]);
 a.equal(next.mini_base,'bd80090cb96c0a46d840b0881738f7321da44cc4');a.equal(next.may_execute,false);
});

test('role-bound replay has independent state with unchanged D81 cases and safety limits',()=>{
 const old=selectProposal('QA/HANDOFF/D81_FRESH_QUERY_4B_DIAGNOSTIC_2026-12-01.json'),next=selectProposal('QA/HANDOFF/D82_ROLE_BOUND_4B_REGRESSION_2026-12-05.json');
 const a0=JSON.parse(fs.readFileSync(old.file)),a1=JSON.parse(fs.readFileSync(next.file));
 a.notEqual(old.directory,next.directory);a.deepEqual(a1.cases,a0.cases);a.deepEqual(a1.model,a0.model);a.deepEqual(a1.limits,a0.limits);
 a.equal(a1.mini_base,'42d26ae5a10c1930ae8f366b2337c86d97ae9f5d');a.equal(a1.may_execute,false);
});

test('explicit criteria replay preserves all frozen D82 cases and bounds with fresh state',()=>{
 const old=selectProposal('QA/HANDOFF/D82_ROLE_BOUND_4B_REGRESSION_2026-12-05.json'),next=selectProposal('QA/HANDOFF/D83_EXPLICIT_CRITERIA_4B_REGRESSION_2026-12-05.json');
 const a0=JSON.parse(fs.readFileSync(old.file)),a1=JSON.parse(fs.readFileSync(next.file));
 a.notEqual(old.directory,next.directory);a.deepEqual(a1.cases,a0.cases);a.deepEqual(a1.model,a0.model);a.deepEqual(a1.limits,a0.limits);
 a.equal(a1.may_execute,false);a.equal(a1.mini_base,'480255f7dd42c4f0f580922098d21fce6d6e9535');
});
