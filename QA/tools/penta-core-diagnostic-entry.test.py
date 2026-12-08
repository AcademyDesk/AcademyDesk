import asyncio
import importlib.util
import json
from pathlib import Path
import tempfile
import unittest
import hashlib
import httpx

spec = importlib.util.spec_from_file_location("entry", Path(__file__).with_name("penta-core-diagnostic-entry.py"))
entry = importlib.util.module_from_spec(spec); spec.loader.exec_module(entry)


def payload(budget=96):
    return {"max_tokens": budget, "temperature": 0, "stream": False,
            "response_format": {"json_schema": {"strict": True, "schema": {
                "properties": {key: {} for key in ("kind", "entity", "mode")}, "additionalProperties": False}}}}


class EntryTests(unittest.TestCase):
    def test_actual_bytes_are_forwarded_and_private_metadata_records_complete_reply(self):
        async def run():
            with tempfile.TemporaryDirectory() as directory:
                calls = []
                def respond(request):
                    calls.append(request)
                    return httpx.Response(200, content=b'{"synthetic":"UNCHANGED"}', headers={"content-type": "application/json"})
                transport = entry.DiagnosticTransport(directory, lambda: httpx.MockTransport(respond))
                async with httpx.AsyncClient(transport=transport) as client:
                    response = await client.post("http://model:8080/v1/chat/completions", json=payload())
                self.assertEqual(response.content, b'{"synthetic":"UNCHANGED"}')
                self.assertEqual(len(calls), 1)
                request_bytes = Path(directory, 'request-001.bin').read_bytes()
                self.assertEqual(request_bytes, calls[0].content)
                request_meta = json.loads(Path(directory, 'request-001.json').read_text())
                self.assertFalse(request_meta['truncated'])
                self.assertEqual(request_meta['sha256'], hashlib.sha256(request_bytes).hexdigest())
                self.assertEqual(Path(directory, 'completion-001.bin').read_bytes(), response.content)
                meta = json.loads(Path(directory, 'completion-001.json').read_text())
                self.assertTrue(meta['complete']); self.assertFalse(meta['truncated']); self.assertEqual(meta['budget'], 96)
                self.assertEqual(meta['request_sha256'], request_meta['sha256'])
        asyncio.run(run())

    def test_profile_and_target_rejections_do_not_dispatch(self):
        async def run():
            with tempfile.TemporaryDirectory() as directory:
                def factory():
                    raise AssertionError('Must not dispatch')
                async with httpx.AsyncClient(transport=entry.DiagnosticTransport(directory, factory)) as client:
                    for url, body in [('http://outside:8080/v1/chat/completions', payload()),
                                      ('http://model:8080/v1/chat/completions', payload(999))]:
                        with self.assertRaises(ValueError):
                            await client.post(url, json=body)
                    for field, value in [('temperature', 1), ('stream', True), ('chat_template_kwargs', {'enable_thinking': True})]:
                        body = payload(); body[field] = value
                        with self.assertRaises(ValueError):
                            await client.post('http://model:8080/v1/chat/completions', json=body)
                    body = payload(); body['response_format']['json_schema']['strict'] = False
                    with self.assertRaises(ValueError):
                        await client.post('http://model:8080/v1/chat/completions', json=body)
                self.assertEqual(list(Path(directory).iterdir()), [])
        asyncio.run(run())

    def test_preflight_is_forwarded_without_recording_template_or_token_data(self):
        async def run():
            with tempfile.TemporaryDirectory() as directory:
                async with httpx.AsyncClient(transport=entry.DiagnosticTransport(directory,
                        lambda: httpx.MockTransport(lambda _: httpx.Response(200, content=b'PRIVATE TEMPLATE DATA')))) as client:
                    response = await client.post('http://model:8080/apply-template', json={'messages': []})
                self.assertEqual(response.content, b'PRIVATE TEMPLATE DATA')
                self.assertEqual(list(Path(directory).iterdir()), [])
        asyncio.run(run())

    def test_generation_count_cannot_exceed_two_calls_per_fourteen_cases(self):
        async def run():
            with tempfile.TemporaryDirectory() as directory:
                calls = []
                def respond(request):
                    calls.append(request); return httpx.Response(200, content=b'{}')
                async with httpx.AsyncClient(transport=entry.DiagnosticTransport(directory, lambda: httpx.MockTransport(respond))) as client:
                    for _ in range(28):
                        await client.post('http://model:8080/v1/chat/completions', json=payload())
                    with self.assertRaises(ValueError):
                        await client.post('http://model:8080/v1/chat/completions', json=payload())
                self.assertEqual(len(calls), 28)
        asyncio.run(run())

    def test_large_stream_is_forwarded_but_capture_stays_bounded(self):
        async def run():
            with tempfile.TemporaryDirectory() as directory:
                content = b'x' * (entry.MAX_CAPTURE + 1024)
                async with httpx.AsyncClient(transport=entry.DiagnosticTransport(directory,
                        lambda: httpx.MockTransport(lambda _: httpx.Response(200, content=content)))) as client:
                    response = await client.post('http://model:8080/v1/chat/completions', json=payload())
                self.assertEqual(response.content, content)
                self.assertEqual(Path(directory, 'completion-001.bin').stat().st_size, entry.MAX_CAPTURE)
                self.assertTrue(json.loads(Path(directory, 'completion-001.json').read_text())['truncated'])
        asyncio.run(run())

    def test_large_request_is_forwarded_unchanged_with_bounded_private_capture(self):
        async def run():
            with tempfile.TemporaryDirectory() as directory:
                body = payload(); body['messages'] = [{'role': 'user', 'content': 'x' * (entry.MAX_CAPTURE + 1024)}]
                calls = []
                def respond(request):
                    calls.append(request.content); return httpx.Response(200, content=b'{}')
                async with httpx.AsyncClient(transport=entry.DiagnosticTransport(directory, lambda: httpx.MockTransport(respond))) as client:
                    await client.post('http://model:8080/v1/chat/completions', json=body)
                self.assertEqual(json.loads(calls[0]), body)
                self.assertEqual(Path(directory, 'request-001.bin').read_bytes(), calls[0][:entry.MAX_CAPTURE])
                meta = json.loads(Path(directory, 'request-001.json').read_text())
                self.assertTrue(meta['truncated']); self.assertEqual(meta['seen'], len(calls[0]))
                self.assertEqual(meta['sha256'], hashlib.sha256(calls[0]).hexdigest())
        asyncio.run(run())

    def test_new_closed_action_scope_is_forwarded_unchanged_with_existing_budget(self):
        async def run():
            with tempfile.TemporaryDirectory() as directory:
                calls = []
                def respond(request):
                    calls.append(json.loads(request.content))
                    return httpx.Response(200, content=b'{"action":"list:teacher"}')
                body = payload()
                body['response_format']['json_schema']['schema'] = {'type': 'object',
                    'properties': {'action': {'type': 'string', 'enum': ['list:teacher', 'clarify', 'unsupported']}},
                    'required': ['action'], 'additionalProperties': False}
                async with httpx.AsyncClient(transport=entry.DiagnosticTransport(directory, lambda: httpx.MockTransport(respond))) as client:
                    response = await client.post('http://model:8080/v1/chat/completions', json=body)
                self.assertEqual(calls, [body])
                self.assertEqual(response.content, b'{"action":"list:teacher"}')
                self.assertEqual(Path(directory, 'completion-001.bin').read_bytes(), response.content)
        asyncio.run(run())

    def test_action_schema_unknown_choices_extra_shape_or_argument_budget_never_dispatch(self):
        async def run():
            with tempfile.TemporaryDirectory() as directory:
                def factory(): raise AssertionError('Must not dispatch')
                async with httpx.AsyncClient(transport=entry.DiagnosticTransport(directory, factory)) as client:
                    for choices, required, budget in [(['execute:sql', 'clarify'], ['action'], 96),
                            (['list:teacher', 'list:teacher'], ['action'], 96),
                            (['list:teacher', 'clarify'], [], 96),
                            (['list:teacher', 'clarify'], ['action'], 768)]:
                        body = payload(budget)
                        body['response_format']['json_schema']['schema'] = {'type': 'object',
                            'properties': {'action': {'type': 'string', 'enum': choices}},
                            'required': required, 'additionalProperties': False}
                        with self.assertRaises(ValueError):
                            await client.post('http://model:8080/v1/chat/completions', json=body)
                self.assertEqual(list(Path(directory).iterdir()), [])
        asyncio.run(run())


class RoleCatalogTests(unittest.TestCase):
    def test_evidence_predicate_list_is_forwarded_without_repair_or_budget_change(self):
        async def run():
            with tempfile.TemporaryDirectory() as directory:
                body = payload(768)
                predicate = {'type': 'object', 'properties': {'field': {'const': 'status', 'type': 'string'},
                    'value': {'enum': ['Active', 'Inactive'], 'type': 'string'}, 'evidence': {'type': 'string'}},
                    'required': ['field', 'value', 'evidence'], 'additionalProperties': False}
                body['response_format']['json_schema']['schema'] = {'type': 'object', 'properties': {
                    'kind': {'enum': ['search']}, 'entity': {'enum': ['teacher']}, 'mode': {'enum': ['replace']},
                    'filters': {'type': 'array', 'items': {'oneOf': [predicate]}, 'maxItems': 6},
                    'remove': {'type': 'array', 'maxItems': 0}, 'position': {'type': 'null'}},
                    'required': ['kind', 'entity', 'mode', 'filters', 'remove', 'position'], 'additionalProperties': False}
                reply = b'{"kind":"search","entity":"teacher","mode":"replace","filters":[{"field":"status","value":"Active","evidence":"active"}],"remove":[],"position":null}'
                calls = []
                def respond(request):
                    calls.append(json.loads(request.content)); return httpx.Response(200, content=reply)
                async with httpx.AsyncClient(transport=entry.DiagnosticTransport(directory, lambda: httpx.MockTransport(respond))) as client:
                    response = await client.post('http://model:8080/v1/chat/completions', json=body)
                self.assertEqual(calls, [body]); self.assertEqual(response.content, reply)
                self.assertEqual(Path(directory, 'completion-001.bin').read_bytes(), reply)
        asyncio.run(run())

    def test_nested_evidence_arguments_are_forwarded_without_changing_the_reply(self):
        async def run():
            with tempfile.TemporaryDirectory() as directory:
                body = payload(768)
                evidence = {'type': 'object', 'properties': {'value': {'type': 'string'},
                    'evidence': {'type': 'string'}}, 'required': ['value', 'evidence'], 'additionalProperties': False}
                body['response_format']['json_schema']['schema'] = {'type': 'object', 'properties': {
                    'kind': {'enum': ['search']}, 'entity': {'enum': ['session']}, 'mode': {'enum': ['refine']},
                    'filters': {'type': 'object', 'properties': {'teacher': evidence}, 'additionalProperties': False},
                    'remove': {'type': 'array', 'items': {'type': 'object', 'properties': {
                        'field': {'enum': ['batch_name']}, 'evidence': {'type': 'string'}},
                        'required': ['field', 'evidence'], 'additionalProperties': False}},
                    'position': {'type': 'null'}},
                    'required': ['kind', 'entity', 'mode', 'filters', 'remove', 'position'], 'additionalProperties': False}
                reply = b'{"kind":"search","entity":"session","mode":"refine","filters":{"teacher":{"value":"Morgan","evidence":"teacher Morgan"}},"remove":[],"position":null}'
                calls = []
                def respond(request):
                    calls.append(json.loads(request.content)); return httpx.Response(200, content=reply)
                async with httpx.AsyncClient(transport=entry.DiagnosticTransport(directory, lambda: httpx.MockTransport(respond))) as client:
                    response = await client.post('http://model:8080/v1/chat/completions', json=body)
                self.assertEqual(calls, [body]); self.assertEqual(response.content, reply)
                self.assertEqual(Path(directory, 'completion-001.bin').read_bytes(), reply)
        asyncio.run(run())

    def test_reviewed_role_actions_forward_without_rewriting(self):
        async def run():
            with tempfile.TemporaryDirectory() as directory:
                choices = ['list:session:criteria', 'list:session:batch_teacher_only', 'filter:session:teacher_only',
                           'filter:attendance:student_batch_teacher', 'clarify', 'unsupported']
                body = payload()
                body['response_format']['json_schema']['schema'] = {'type': 'object',
                    'properties': {'action': {'type': 'string', 'enum': choices}},
                    'required': ['action'], 'additionalProperties': False}
                calls = []
                def respond(request):
                    calls.append(json.loads(request.content))
                    return httpx.Response(200, content=b'{"action":"filter:session:teacher"}')
                async with httpx.AsyncClient(transport=entry.DiagnosticTransport(directory, lambda: httpx.MockTransport(respond))) as client:
                    response = await client.post('http://model:8080/v1/chat/completions', json=body)
                self.assertEqual(calls, [body])
                self.assertEqual(response.content, b'{"action":"filter:session:teacher"}')
        asyncio.run(run())

    def test_arbitrary_role_or_open_role_is_not_a_generation_profile(self):
        async def run():
            with tempfile.TemporaryDirectory() as directory:
                def factory(): raise AssertionError('No dispatch')
                async with httpx.AsyncClient(transport=entry.DiagnosticTransport(directory, factory)) as client:
                    for action in ['list:session:student', 'filter:teacher:salary', 'position:session:teacher',
                                   'list:attendance:teacher_student', 'filter:attendance:tenant']:
                        body = payload()
                        body['response_format']['json_schema']['schema'] = {'type': 'object',
                            'properties': {'action': {'type': 'string', 'enum': [action, 'clarify']}},
                            'required': ['action'], 'additionalProperties': False}
                        with self.assertRaises(ValueError):
                            await client.post('http://model:8080/v1/chat/completions', json=body)
                self.assertEqual(list(Path(directory).iterdir()), [])
        asyncio.run(run())


class TypedScopeTests(unittest.TestCase):
    @staticmethod
    def body():
        body = payload(96)
        body['response_format']['json_schema']['schema'] = {'type': 'object', 'properties': {
            'requested_domain': {'type': ['string', 'null'], 'enum': ['attendance', 'batch', 'session', 'student', 'student-fees', 'teacher', None]},
            'action': {'type': 'string', 'enum': ['list:teacher', 'clarify', 'unsupported']}},
            'required': ['requested_domain', 'action'], 'additionalProperties': False}
        return body

    def test_typed_scope_forwarded_byte_equivalent_with_existing_budget(self):
        async def run():
            with tempfile.TemporaryDirectory() as directory:
                calls = []
                raw = b'{"requested_domain":"student-fees","action":"clarify"}'
                def respond(request):
                    calls.append(json.loads(request.content)); return httpx.Response(200, content=raw)
                async with httpx.AsyncClient(transport=entry.DiagnosticTransport(directory, lambda: httpx.MockTransport(respond))) as client:
                    response = await client.post('http://model:8080/v1/chat/completions', json=self.body())
                self.assertEqual(calls, [self.body()]); self.assertEqual(response.content, raw)
                self.assertEqual(Path(directory, 'completion-001.bin').read_bytes(), raw)
        asyncio.run(run())

    def test_malformed_typed_scope_or_new_capability_never_dispatches(self):
        async def run():
            with tempfile.TemporaryDirectory() as directory:
                def factory(): raise AssertionError('Must not dispatch')
                async with httpx.AsyncClient(transport=entry.DiagnosticTransport(directory, factory)) as client:
                    for mutation in ('domain', 'enum', 'required', 'extra', 'budget', 'action'):
                        body = self.body(); shape = body['response_format']['json_schema']['schema']
                        if mutation == 'domain': shape['properties']['requested_domain']['type'] = 'object'
                        elif mutation == 'enum': shape['properties']['requested_domain']['enum'].append('payroll')
                        elif mutation == 'required': shape['required'] = ['action']
                        elif mutation == 'extra': shape['properties']['tenant'] = {'type': 'string'}
                        elif mutation == 'budget': body['max_tokens'] = 768
                        else: shape['properties']['action']['enum'].append('execute:sql')
                        with self.assertRaises(ValueError):
                            await client.post('http://model:8080/v1/chat/completions', json=body)
                self.assertEqual(list(Path(directory).iterdir()), [])
        asyncio.run(run())


if __name__ == '__main__': unittest.main()
