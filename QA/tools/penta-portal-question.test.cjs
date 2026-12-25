const assert=require('node:assert/strict'),fs=require('node:fs'),{test}=require('node:test');
const ts=require(process.env.QA_WEB_TYPESCRIPT||'../../apps/web/node_modules/typescript');
const moduleValue={exports:{}};
new Function('require','module','exports',ts.transpileModule(fs.readFileSync('apps/web/src/lib/penta-portal-question.ts','utf8'),{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText)(()=>{throw Error('Unexpected runtime dependency')},moduleValue,moduleValue.exports);
const q=moduleValue.exports,id='00000000-1111-4111-8111-111111111111';
const value=()=>({protocol:q.portalQuestionProtocol,requestId:id,kind:'read',readKind:'next-class',learnerName:'Mira',usePrevious:false});
test('readiness requires exact read-only model protocol',()=>{
 const v={protocol:q.portalQuestionProtocol,modelConversation:true,readOnly:true};assert(q.portalQuestionReadiness(v));
 for(const patch of[{readOnly:false},{modelConversation:false},{protocol:'other'},{role:'Owner'}])assert(!q.portalQuestionReadiness({...v,...patch}));
});
test('three bounded read intents keep literal names and valid followups',()=>{
 for(const readKind of['next-class','due-work','outstanding-fees'])assert.equal(q.portalQuestion({...value(),readKind},id,'Ask Mira',null).prompt.kind,readKind);
 assert(q.portalQuestion({...value(),learnerName:null,usePrevious:true},id,'And fees?','next-class').usePrevious);
});
test('wrong correlation, authority fields, unsupported or malformed replies fail closed',()=>{
 for(const patch of[{requestId:'other'},{role:'Owner'},{kind:'execute'},{readKind:'teachers'},{learnerName:'Invented'},
 {learnerName:'Mir'},{learnerName:''},{learnerName:id},{usePrevious:true},{learnerName:null,usePrevious:true}])
 assert.throws(()=>q.portalQuestion({...value(),...patch},id,'Ask Mira '+id,null));
 assert.throws(()=>q.portalQuestion({...value(),usePrevious:true},id,'Mira','next-class'));
});
test('clarification and unsupported requests cannot carry read arguments',()=>{
 for(const kind of['clarify','unavailable']){
  const v={...value(),kind,readKind:null,learnerName:null};assert.equal(q.portalQuestion(v,id,'Hello',null).prompt,null);
  for(const patch of[{readKind:'next-class'},{learnerName:'Hello'},{usePrevious:true}])assert.throws(()=>q.portalQuestion({...v,...patch},id,'Hello','next-class'));
 }
});
