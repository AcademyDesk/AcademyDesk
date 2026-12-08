"""Local read-argument diagnostic. No host/domain dispatch or product qualification.

Scope is deliberately fixed to isolate arguments. Every real completion uses
the existing TaskInferenceProvider, its lease, template/token/context checks and
reply validator. Full arms preserve source messages/schema byte-for-byte; the
compact arm changes only the system message, not the user/context or schema.
"""
import argparse
import asyncio
import copy
import hashlib
import importlib.util
import json
from pathlib import Path
import time


COMPACT_SYSTEM = """Return only JSON with kind, entity, mode, filters, remove, position.
Use the selected scope exactly. Extract only changes explicitly requested in the
current text; the host retains context filters. filters is a list of requested
changes, each {field, value, evidence}; evidence quotes the current text exactly.
teacher is the assigned teacher; batch_name is the class group; status is class
status. from/through change dates only when requested. Do not fill unused fields,
invent defaults/placeholders, or copy retained dates. Return [] for no changes.
remove lists only explicitly removed fields with evidence; position is null for
search. If unresolved, clarify with filters=[], remove=[], position=null.
"""


def digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True, separators=(",", ":")).encode()).hexdigest()


def variant_messages(original, variant):
    if variant not in {"full", "compact"} or len(original) != 2 or [x.get("role") for x in original] != ["system", "user"]:
        raise ValueError("Unreviewed message profile")
    result = copy.deepcopy(original)
    if variant == "compact":
        result[0]["content"] = COMPACT_SYSTEM
    return result


def verify_template(messages, rendered):
    # The pinned Qwen template explicitly applies |trim to message edges.
    # Internal text must still match exactly; no word/JSON normalization.
    if not isinstance(rendered, str) or len(rendered) > 32000 or not all(m['content'].strip() and m['content'].strip() in rendered for m in messages):
        raise ValueError("Template omitted or changed supplied messages")
    if not rendered.endswith('<think>\n\n</think>\n\n'):
        raise ValueError("Expected pinned thinking-off generation prefix")


def verify_capture(folder, sequence, messages, schema):
    raw = (folder / f'request-{sequence:03d}.bin').read_bytes()
    meta = json.loads((folder / f'request-{sequence:03d}.json').read_text())
    if meta['truncated'] or meta['sha256'] != hashlib.sha256(raw).hexdigest():
        raise ValueError("Incomplete request evidence")
    payload = json.loads(raw)
    wanted = {"messages": messages, "temperature": 0, "max_tokens": 768, "stream": False,
        "response_format": {"type": "json_schema", "json_schema": {
            "name": "penta_task_plan", "strict": True, "schema": schema}}}
    if payload != wanted:
        raise ValueError("Actual provider request differs from prepared profile")
    reply = (folder / f'completion-{sequence:03d}.bin').read_bytes()
    response = json.loads((folder / f'completion-{sequence:03d}.json').read_text())
    if response['truncated'] or not response['complete'] or response['request_sha256'] != meta['sha256'] or response['sha256'] != hashlib.sha256(reply).hexdigest():
        raise ValueError("Incomplete or mismatched reply evidence")
    return meta['sha256']


async def run(packet, folder, report):
    import httpx
    from penta_mini import academy_query as q
    from penta_mini.task_inference import TaskInferenceProvider

    source = Path(q.__file__).parent
    actual_source = hashlib.sha256(b''.join((source / name).read_bytes() for name in
        ('academy_query.py', 'academy_workspace_api.py', 'task_inference.py', 'task_reply.py'))).hexdigest()
    if actual_source != packet['expected_query_source']:
        raise ValueError('Mounted Mini source differs from the bound packet')

    spec = importlib.util.spec_from_file_location('isolation_capture', folder / 'diagnostic-entry.py')
    entry = importlib.util.module_from_spec(spec); spec.loader.exec_module(entry)

    class LimitedTransport(entry.DiagnosticTransport):
        count = 0
        async def handle_async_request(self, request):
            if request.url.path == '/v1/chat/completions':
                if self.count >= packet['max_model_calls']:
                    raise ValueError('Diagnostic completion cap')
                self.count += 1
            return await super().handle_async_request(request)

    capture = folder / 'isolation-completions'
    transport = LimitedTransport(capture)
    provider = TaskInferenceProvider('http://model:8080')
    provider.transport = transport
    results, hashes = [], {}
    started = time.monotonic()
    for case in packet['cases']:
        if time.monotonic() - started >= packet['limits']['max_automated_seconds']:
            break
        began = time.monotonic()
        row = {'id': case['id'], 'passed': False, 'diagnostic_only': True, 'scope_model_tested': False}
        r = q.Request.model_validate(packet['request'])

        class ArgumentProvider:
            async def generate_task(self, messages, schema, budget):
                if budget == 96:
                    if packet['fixed_scope'] not in schema['properties']['action']['enum']:
                        raise ValueError('Fixed diagnostic scope is not permitted')
                    return {'requested_domain': packet['fixed_scope'].split(':')[1], 'action': packet['fixed_scope']}
                if budget != 768:
                    raise ValueError('Argument budget changed')
                sent = variant_messages(messages, case['variant'])
                (folder / (case['id'] + '.prepared.json')).write_text(json.dumps({'messages': sent, 'schema': schema}, ensure_ascii=True), encoding='utf8')
                row['diagnostic_stage'] = 'template'
                # Inspect the actual runtime template on the same exact messages;
                # TaskInferenceProvider independently repeats its own preflight.
                async with httpx.AsyncClient(transport=transport, timeout=5, trust_env=False) as client:
                    response = await client.post('http://model:8080/apply-template', json={'messages': sent, 'add_generation_prompt': True})
                    (folder / (case['id'] + '.template-response.bin')).write_bytes(response.content[:64 * 1024])
                    response.raise_for_status()
                    if len(response.content) > 64 * 1024:
                        raise ValueError('Template evidence bound')
                    rendered = response.json()['prompt']
                    if isinstance(rendered, str):
                        (folder / (case['id'] + '.prompt.bin')).write_bytes(rendered.encode()[:64 * 1024])
                    verify_template(sent, rendered)
                row.update(template_sha256=hashlib.sha256(rendered.encode()).hexdigest(), user_sha256=digest(sent[1]), schema_sha256=digest(schema))
                comparison = packet.get('comparison')
                if comparison and (row['user_sha256'] != comparison['user_sha256'] or row['schema_sha256'] != comparison['schema_sha256']):
                    raise ValueError('Comparison changed user input or grammar schema')
                row['diagnostic_stage'] = 'generation'
                reply = await provider.generate_task(sent, schema, 768)
                row['diagnostic_stage'] = 'request_evidence'
                row['request_sha256'] = verify_capture(capture, transport.count, sent, schema)
                if case['variant'] == 'full':
                    if 'full' in hashes and hashes['full'] != row['request_sha256']:
                        raise ValueError('Full control request changed between cold/warm conditions')
                    hashes['full'] = row['request_sha256']
                row['diagnostic_stage'] = 'plan_validation'
                return reply

        try:
            async with asyncio.timeout(packet['limits']['max_case_seconds']):
                result = await q.interpret(r, ArgumentProvider())
            row['reply'] = result.model_dump()
            row['passed'] = row['reply'] == packet['expected']
        except Exception as error:
            row.update(error_type=type(error).__name__, stage=getattr(error, 'stage', None), reason=getattr(error, 'reason', None))
        row['seconds'] = round(time.monotonic() - began, 3)
        results.append(row); report(row)
        if not row['passed']:
            break
    summary = {'executed': len(results), 'passed': sum(x['passed'] for x in results),
        'unrun': [c['id'] for c in packet['cases'][len(results):]], 'diagnostic_only': True,
        'scope_model_tested': False, 'model_calls': transport.count,
        'accepted': len(results) == len(packet['cases']) and all(x['passed'] for x in results)}
    report({'summary': summary})
    return summary


if __name__ == '__main__':
    parser = argparse.ArgumentParser(); parser.add_argument('--packet', required=True); parser.add_argument('--base-url', required=True)
    args = parser.parse_args()
    if args.base_url != 'http://core:8000':
        parser.error('Only the owned diagnostic network is permitted')
    packet_path = Path(args.packet)
    packet = json.loads(packet_path.read_text())
    profiles = {'full-compact-full': (3, ['full', 'compact', 'full']), 'compact-cold': (1, ['compact']), 'full-cold': (1, ['full'])}
    profile = profiles.get(packet.get('isolation_profile', 'full-compact-full'))
    if not profile or packet.get('diagnostic_only') is not True or (packet.get('max_model_calls'), [c['variant'] for c in packet['cases']]) != profile:
        raise SystemExit('Unreviewed diagnostic packet')
    summary = asyncio.run(run(packet, packet_path.parent, lambda row: print(json.dumps(row), flush=True)))
    raise SystemExit(0 if summary['accepted'] else 1)
