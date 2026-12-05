import copy
import hashlib
import importlib.util
import json
from pathlib import Path
import tempfile
import unittest

spec = importlib.util.spec_from_file_location('probe', Path(__file__).with_name('penta-schema-isolation-probe.py'))
probe = importlib.util.module_from_spec(spec); spec.loader.exec_module(probe)


class IsolationTests(unittest.TestCase):
    def test_full_profile_preserves_every_message_and_compact_changes_only_system(self):
        original = [{'role': 'system', 'content': 'original system'}, {'role': 'user', 'content': 'exact scoped context'}]
        snapshot = copy.deepcopy(original)
        self.assertEqual(probe.variant_messages(original, 'full'), snapshot)
        compact = probe.variant_messages(original, 'compact')
        self.assertEqual(compact[1], snapshot[1]); self.assertEqual(original, snapshot)
        self.assertEqual(compact[0]['content'], probe.COMPACT_SYSTEM)
        with self.assertRaises(ValueError): probe.variant_messages(original, 'arbitrary')

    def test_template_must_contain_exact_messages_and_pinned_thinking_off_suffix(self):
        messages = [{'role': 'system', 'content': 'scope instructions'}, {'role': 'user', 'content': 'current request'}]
        valid = 'scope instructions\ncurrent request\n<think>\n\n</think>\n\n'
        probe.verify_template(messages, valid)
        probe.verify_template([{'role': 'system', 'content': '  scope instructions\n'},
                               {'role': 'user', 'content': '\ncurrent request  '}], valid)
        for invalid in [valid.replace('scope instructions', ''), valid.replace('current request', 'stale context'),
                        valid.rstrip(), valid + 'x', 'x' * 32001, None]:
            with self.subTest(value=type(invalid).__name__):
                with self.assertRaises(ValueError): probe.verify_template(messages, invalid)
        with self.assertRaises(ValueError): probe.verify_template([{'role': 'system', 'content': ' \n'}], valid)

    def fixture(self, folder):
        messages = [{'role': 'system', 'content': 'scope'}, {'role': 'user', 'content': 'current'}]
        schema = {'type': 'object', 'additionalProperties': False}
        payload = {'messages': messages, 'temperature': 0, 'max_tokens': 768, 'stream': False,
            'response_format': {'type': 'json_schema', 'json_schema': {'name': 'penta_task_plan', 'strict': True, 'schema': schema}}}
        raw = json.dumps(payload).encode(); sha = hashlib.sha256(raw).hexdigest()
        reply = b'{"choices":[]}'
        (folder / 'request-001.bin').write_bytes(raw)
        (folder / 'request-001.json').write_text(json.dumps({'truncated': False, 'sha256': sha}))
        (folder / 'completion-001.bin').write_bytes(reply)
        (folder / 'completion-001.json').write_text(json.dumps({'truncated': False, 'complete': True,
            'request_sha256': sha, 'sha256': hashlib.sha256(reply).hexdigest()}))
        return messages, schema, sha

    def test_request_and_response_bytes_must_have_linked_hashes(self):
        with tempfile.TemporaryDirectory() as directory:
            folder = Path(directory); messages, schema, sha = self.fixture(folder)
            self.assertEqual(probe.verify_capture(folder, 1, messages, schema), sha)
            (folder / 'request-001.bin').write_bytes(b'changed')
            with self.assertRaises(ValueError): probe.verify_capture(folder, 1, messages, schema)

    def test_profile_or_response_evidence_cannot_be_substituted_or_truncated(self):
        for target, field, value in [('request', 'truncated', True), ('completion', 'truncated', True),
                ('completion', 'complete', False), ('completion', 'request_sha256', 'foreign'), ('completion', 'sha256', 'foreign')]:
            with tempfile.TemporaryDirectory() as directory:
                folder = Path(directory); messages, schema, _ = self.fixture(folder)
                path = folder / f'{target}-001.json'; meta = json.loads(path.read_text()); meta[field] = value; path.write_text(json.dumps(meta))
                with self.assertRaises(ValueError): probe.verify_capture(folder, 1, messages, schema)
        with tempfile.TemporaryDirectory() as directory:
            folder = Path(directory); messages, schema, _ = self.fixture(folder)
            with self.assertRaises(ValueError): probe.verify_capture(folder, 1, messages + [{'role': 'user', 'content': 'foreign'}], schema)

    def test_reviewed_packet_is_diagnostic_and_only_changes_the_instruction_condition(self):
        root = Path(__file__).resolve().parents[2]
        packet = json.loads((root / 'QA/HANDOFF/D86_SCHEMA_ISOLATION_4B_DIAGNOSTIC_2026-12-05.json').read_text())
        self.assertTrue(packet['diagnostic_only']); self.assertFalse(packet['may_execute'])
        self.assertEqual(packet['max_model_calls'], 3)
        self.assertEqual([x['variant'] for x in packet['cases']], ['full', 'compact', 'full'])
        self.assertEqual(packet['fixed_scope'], 'filter:session')
        self.assertTrue(packet['limits']['stop_on_first_case_failure'])
        self.assertEqual(packet['expected']['filters']['teacher'], 'Arjun')


if __name__ == '__main__': unittest.main()
