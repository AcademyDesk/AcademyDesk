const test=require('node:test'),a=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const{bindings,validateApproval,validateAttempt,validationResult,selectProposal}=require('./penta-core-repair-window.cjs');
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
  a.throws(()=>validateAttempt({deadline:20,attempts:[{},{},{}]},'new',10),/Three-attempt/);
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
