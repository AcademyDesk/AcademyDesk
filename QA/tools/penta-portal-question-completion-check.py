"""Independent offline witness check; no inference, data retrieval or reply repair."""
import hashlib
import json
from pathlib import Path
import jsonschema
from penta_mini import portal_question as q

folder=Path('/qa')
record=json.loads((folder/'result.json').read_text(encoding='utf-8'))
assert record['passed'] is True
assert record['sourceHashes']['src/penta_mini/portal_question.py']==q.SOURCE_SHA256==record['portalSource']
rows=[json.loads(line) for line in (folder/'completions.jsonl').read_text(encoding='utf-8').splitlines()]
assert len(rows)==22
seen=set();index=0;reads=0;nonreads=0

def completion(row,model,request,system,budget):
    assert 'failure' not in row and row['budget']==budget
    assert row['messages'][0]=={'role':'system','content':system}
    expected=q.argument_schema(request) if model is q.Arguments else model.model_json_schema()
    assert row['schema']==expected
    digest=hashlib.sha256(json.dumps(expected,sort_keys=True,separators=(',',':')).encode()).hexdigest()
    assert row['schema_sha256']==digest
    jsonschema.validate(row['completion'],expected)
    value=model.model_validate(row['completion'])
    assert 'request_ref' not in row['schema']['properties']
    return value

while index<len(rows):
    first=rows[index];index+=1
    body=json.loads(first['messages'][1]['content'])
    assert set(body)=={'text','previous_kind'}
    request=q.Request(contract=q.CONTRACT,request_ref='offline-'+str(index),**body)
    seen.add(request.text)
    args=completion(first,q.Arguments,request,q.ARGUMENT_INSTRUCTION,256)
    q.validate_reference(request,args)
    second=rows[index];index+=1
    assert second['messages'][1]=={'role':'user','content':q.masked_request(request,args)}
    need=completion(second,q.Need,request,q.INSTRUCTION,192)
    assert len(set(need.needs))==len(need.needs)
    if need.unsupported or len(need.needs)!=1:
        nonreads+=1
        continue
    selected=need.needs[0]
    q.validate_reply(request,q.Reply(contract=q.CONTRACT,request_ref=request.request_ref,kind='read',
        read_kind=selected,learner_name=args.learner_name,use_previous=args.use_previous))
    reads+=1

assert len(seen)==11 and reads==9 and nonreads==2
print(json.dumps({'passed':True,'requests':len(seen),'completions':len(rows),'readProposals':reads,
    'nonreadProposals':nonreads,'source':q.SOURCE_SHA256,'prompt':q.PROMPT_SHA256,
    'closedSchemas':True,'literalNames':True,'noReplyRepair':True}))
