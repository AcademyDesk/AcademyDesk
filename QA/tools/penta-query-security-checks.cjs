'use strict';
const a=require('node:assert/strict');
const checks=['identity-source','encrypted-receipt-recovery','actor-preflight','tenant-preflight','role-preflight','module-preflight',
 'actor-inflight','tenant-inflight','role-inflight','module-inflight','audit-inflight','audited-get-failure','domain-ledger-unchanged'];
function validateWitness(w,source,modelCalls){
 a.equal(w.source,source);a.equal(w.synthetic,true);a.equal(w.sourceOnlyApi,true);a.ok(Array.isArray(w.checks));a.ok(w.checks.length<=checks.length);
 for(const [n,row]of w.checks.entries()){a.equal(row.id,checks[n]);a.equal(row.passed,true);a.ok(Number.isFinite(row.milliseconds)&&row.milliseconds>=0);}
 if(w.passed){a.equal(w.checks.length,checks.length);a.equal(w.plannerCalls,6);a.equal(modelCalls,12);return{accepted:true,executed:13,passed:13,unrun:[],plannerCalls:6,modelCalls};}
 a.equal(w.failedCheck,checks[w.checks.length]);return{accepted:false,executed:w.checks.length+1,passed:w.checks.length,failedCheck:w.failedCheck,unrun:checks.slice(w.checks.length+1),plannerCalls:w.plannerCalls,modelCalls};
}
module.exports={checks,validateWitness};
