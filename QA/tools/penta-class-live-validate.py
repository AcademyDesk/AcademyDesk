import hashlib,json
from pathlib import Path
from jsonschema.validators import validator_for
base=Path('/packet');result=json.loads((base/'result.json').read_text())
assert not result['cleanupErrors']
assert all(result[k] for k in ['inventoryPreserved','sourceUnchanged','hostSourceUnchanged','webSourceUnchanged','webExportUnchanged'])
raw=(base/'completions.jsonl').read_bytes();rows=[json.loads(line) for line in raw.splitlines() if line.strip()]
checks=[]
for row in rows:
 assert not row.get('failure')
 schema=row['schema'];assert hashlib.sha256(json.dumps(schema,sort_keys=True,separators=(',',':')).encode()).hexdigest()==row['schema_sha256']
 cls=validator_for(schema);cls.check_schema(schema);cls(schema).validate(row['completion'])
 checks.append({'budget':row['budget'],'schema_sha256':row['schema_sha256'],'valid':True})
source={}
for name,expected in result['sourceHashes'].items():
 assert hashlib.sha256((base/name).read_bytes()).hexdigest()==expected
 source[name]=expected
browser=json.loads((base/'browser-result.json').read_text())
out={'packet':result['run'],'packetPassed':result['passed'],'browserCasesPassed':len(browser['cases']),'completionCount':len(rows),'schemaHashAndRepliesPassed':True,'completionsSha256':hashlib.sha256(raw).hexdigest(),'sourceSnapshotsValidated':len(source),'productionQualification':False}
if result['passed']:
 native=(base/'native-witness.json').read_bytes();w=json.loads(native)
 assert w['passed'] and len(w['checks'])==14 and w['parent']==result['run'] and w['source']==result['taskSource']
 assert browser['passed'] and len(browser['cases'])==21 and result['checks']['nativeChecks']==14
 out['nativeChecks']=14;out['nativeWitnessSha256']=hashlib.sha256(native).hexdigest()
# Check literal extraction evidence independently of the Core implementation.
import re
extracts=[]
for row in rows:
 if row['completion'].get('contract')!='academy-task-extraction.v1':continue
 data=row['completion'];context=json.loads(row['messages'][-1]['content']);text=context['request']
 slots=data.get('steps',data.get('changes',[]))
 for item in slots:
  for field in item.get('fields',item.get('set',[])):
   quote=field['quote'];matches=list(re.finditer(re.escape(quote),text));assert matches
   assert any(not (m.start() and text[m.start()-1].isalnum() and quote[0].isalnum()) and not (m.end()<len(text) and text[m.end()].isalnum() and quote[-1].isalnum()) for m in matches)
 extracts.append(data)
if result['passed']:
 assert len(extracts)==4
 fields=lambda item:{f['key']:f['quote'] for f in item.get('fields',item.get('set',[]))}
 expected=[{'StartUtc','EndUtc','DeliveryMode','MeetingLink'},{'BatchId'},{'StartUtc','EndUtc','DeliveryMode','MeetingLink'},{'SessionId'}]
 actual=[fields(x.get('steps',x.get('changes'))[0]) for x in extracts]
 assert [set(x) for x in actual]==expected
 assert actual[0]['DeliveryMode']=='Online' and actual[2]['DeliveryMode']=='Hybrid'
 assert actual[0]['StartUtc']==browser['createdStartUtc'] and actual[2]['StartUtc']==browser['movedStartUtc']
 assert actual[3]['SessionId']==browser['classId']
 out['literalFieldOwnershipValidated']=True
Path('/output/validation.json').write_text(json.dumps(out,indent=2));print(json.dumps(out))
