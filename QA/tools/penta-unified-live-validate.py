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
 assert w['passed'] and len(w['checks'])==17 and w['parent']==result['run'] and w['source']==result['taskSource']
 assert browser['passed'] and len(browser['cases'])==20 and result['checks']['nativeChecks']==17
 out['nativeChecks']=17;out['nativeWitnessSha256']=hashlib.sha256(native).hexdigest()
Path('/output/validation.json').write_text(json.dumps(out,indent=2));print(json.dumps(out))
