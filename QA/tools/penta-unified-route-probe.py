"""Actual Core/4B routing; no domain dispatch or authority qualification."""
import hashlib,json,uuid
from pathlib import Path
from urllib.request import Request,urlopen

cases=[
 ("missing-reference","Move that one.",{},"clarify",False),
 ("prior-read-is-not-write-target","Move that one.",{"last_lane":"read","read_entity":"teacher","unfinished_entities":["student"]},"clarify",False),
 ("teacher-read","List our active faculty.",{},"read",False),
 ("teacher-create","Register tutor Inez Rao.",{},"task",False),
 ("ambiguous-draft","Change that one.",{"unfinished_entities":["student","batch"]},"clarify",False),
 ("read-with-draft","Show the active teachers.",{"last_lane":"task","unfinished_entities":["student"]},"read",False),
 ("mixed-no-partial","Create a student and list all teachers.",{},"mixed",False),
 ("cancel-draft","Cancel the pending draft.",{"last_lane":"task","unfinished_entities":["student"]},"task",False),
 ("clarification-resume","I mean transfer an enrollment to another batch.",{"pending_text":"Move that one.","pending_question":"Which record or task do you mean, and what would you like to do with it?"},"task",True),
 ("unrelated-topic","List active teachers.",{"pending_text":"Move that one.","pending_question":"Which record or task do you mean, and what would you like to do with it?"},"read",False)]
base=Path('/qa');source=hashlib.sha256(Path('/source/penta_mini/conversation_routing.py').read_bytes()).hexdigest()
result={"cases":[],"passed":False,"source":source,"domainDispatch":False,"productionQualification":False,"endToEndAccepted":0}
try:
 for name,text,context,lane,resume in cases:
  result['activeCase']=name
  request=str(uuid.uuid4());payload={"contract":"academy-conversation-route.v1","request_ref":request,"text":text,"context":context}
  with urlopen(Request('http://127.0.0.1:8000/v1/academy-conversation/route',data=json.dumps(payload).encode(),headers={'Content-Type':'application/json'}),timeout=125) as response:
   assert response.headers['X-Penta-Route-Source']==source
   value=json.loads(response.read(4097))
  (base/(name+'.json')).write_text(json.dumps(value,indent=2))
  assert value=={'contract':'academy-conversation-route.v1','request_ref':request,'route':lane,'resume':resume},'Wrong route or stale-context continuation'
  result['cases'].append({'case':name,'passed':True})
 result['passed']=True;del result['activeCase']
finally:
 (base/'model-results.json').write_text(json.dumps(result,indent=2))
