"""Independent offline checks of the two current-source proposals; no inference or output repair."""
import hashlib
import json
from pathlib import Path
import jsonschema
from penta_mini import attendance_question as q
folder=Path('/qa');record=json.loads((folder/'result.json').read_text(encoding='utf-8'))
assert record['passed'] is True
assert record['sourceHashes']['src/penta_mini/attendance_question.py']==q.SOURCE_SHA256==record['attendanceSource']
rows=[json.loads(line) for line in (folder/'completions.jsonl').read_text(encoding='utf-8').splitlines()]
assert len(rows)==18
seen=set();kinds=[]
def complete(row,model,system,budget):
    schema=model.model_json_schema();digest=hashlib.sha256(json.dumps(schema,sort_keys=True,separators=(',',':')).encode()).hexdigest()
    assert 'failure' not in row and row['budget']==budget
    assert row['messages'][0]=={'role':'system','content':system}
    assert row['schema']==schema and row['schema_sha256']==digest
    assert not {'request_ref','contract','role','tenant_id','student_id'} & schema['properties'].keys()
    jsonschema.validate(row['completion'],schema)
    return model.model_validate(row['completion'])
for i in range(0,len(rows),2):
    first,second=rows[i:i+2]
    body=json.loads(first['messages'][1]['content']);assert set(body)=={'text','expected_field'}
    request=q.Request(contract=q.CONTRACT,request_ref='offline-'+str(i),**body)
    names=complete(first,q.Names,q.NAME_INSTRUCTION,256);q.validate_names(request,names)
    effect_body=json.loads(second['messages'][1]['content'])
    assert effect_body=={'text':request.text,'name_quotes':names.model_dump()}
    assert 'expected_field' not in effect_body
    effects=complete(second,q.Effects,q.INSTRUCTION,768)
    fields=q.Fields(**effects.model_dump(),**(names.model_dump() if effects.kind=='details' else {'batch_name':None,'learner_name':None,'session_hint':None}))
    q.validate(request,fields);seen.add(request.text);kinds.append(fields.kind)
assert len(seen)==9 and kinds.count('details')==7 and kinds.count('unavailable')==1 and kinds.count('cancel')==1
print(json.dumps({'passed':True,'requests':len(seen),'completions':len(rows),'details':7,'unavailable':1,'cancel':1,
    'source':q.SOURCE_SHA256,'prompt':q.PROMPT_SHA256,'closedSchemas':True,'literalDetails':True,
    'nameHintIsolatedFromEffects':True,'noReplyRepair':True}))
