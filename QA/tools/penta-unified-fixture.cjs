'use strict';
const {id,createFixture}=require('./penta-task-fixture.cjs');
function createUnifiedFixture(change = value => value, lose = false) {
 const server=createFixture(),original=server.respond;let lost=false;
 const decorate=value=>{
  if(value?.protocol==='academy-task-dialogue.v1' && value.inputText==='Read synthetic teachers'){
   const query={conversationId:value.conversationId,requestId:value.requestId,version:value.version,kind:'RESULT',message:'Verified teachers',inputText:value.inputText,protocol:'academy-query.v1',
    context:{entity:'teacher',filters:{status:'Active'},resultIds:[id(88)]},
    result:{entity:'teacher',records:[{id:id(88),label:'Synthetic Teacher',code:null,active:true,subjects:[],sourcePath:`/teacher-profile?teacherId=${id(88)}`}],hasMore:false,asOfUtc:'2026-12-20T08:00:00Z'}};
   return {...value,kind:'RESULT',message:'Verified teachers',query:change(query)};
  }
  if(value?.turns)return {...value,turns:value.turns.map(decorate)};
  return value;
 };
 server.respond=async(path,method,body)=>{
  const reply=await original(path,method,body);
  if(path==='/tasks/catalog')reply.body.unifiedConversationEnabled=true;
  reply.body=decorate(reply.body);
  if(lose&&!lost&&method==='POST'&&reply.body?.query){lost=true;throw Error('Discarded read reply');}
  return reply;
 };
 return server;
}

module.exports={createUnifiedFixture};
