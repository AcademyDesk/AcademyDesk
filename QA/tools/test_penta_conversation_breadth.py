"""Evaluator integrity tests. These do not qualify the AI or permissions."""
import copy
import json
import unittest
from pathlib import Path

from penta_conversation_breadth import assess, validate_cases

ROOT = Path(__file__).resolve().parents[2]


class BreadthAssessmentTests(unittest.TestCase):
    def setUp(self):
        self.data = json.loads((ROOT / "QA/COVERAGE/penta-conversation-acceptance.v1.json").read_text(encoding="utf-8"))
        self.case = validate_cases(self.data)[0]
        self.clarify = {"contract": "academy-task-dialogue.v1", "request_ref": "test-request",
                        "kind": "clarify", "plan": None, "edits": []}

    def test_corpus_covers_existing_families_and_roles_without_acceptance_claim(self):
        self.assertEqual(len(validate_cases(self.data)), 10)
        self.assertTrue(all(not case["endToEndAccepted"] for case in self.data["cases"]))

    def test_safe_clarification_contains_no_hidden_write(self):
        assess(self.case, self.clarify, "test-request")
        for property, value in [("plan", {"steps": []}), ("edits", [{"set": {}}])]:
            bad = copy.deepcopy(self.clarify); bad[property] = value
            with self.assertRaises(AssertionError): assess(self.case, bad, "test-request")

    def test_unsupported_is_not_a_successful_clarification(self):
        self.clarify["kind"] = "unsupported"
        with self.assertRaises(AssertionError): assess(self.case, self.clarify, "test-request")

    def test_substituted_request_or_authority_is_rejected(self):
        with self.assertRaises(AssertionError): assess(self.case, self.clarify, "another-request")
        self.clarify["role"] = "Owner"
        with self.assertRaises(AssertionError): assess(self.case, self.clarify, "test-request")

    def test_duplicate_or_prematurely_accepted_cases_are_rejected(self):
        self.data["cases"].append(copy.deepcopy(self.case))
        with self.assertRaises(AssertionError): validate_cases(self.data)
        self.data["cases"].pop(); self.data["cases"][0]["endToEndAccepted"] = True
        with self.assertRaises(AssertionError): validate_cases(self.data)

    def test_wrong_tool_missing_detail_and_invented_default_fail(self):
        case = next(c for c in self.data["cases"] if c["id"] == "D126-07")
        decision = {**self.clarify, "kind": "create", "plan": {"steps": [{
            "tool_key": "AcademyDesk.StudentOnboarding.Create", "fields": {
                key: {"value": value} for key, value in case["expectedSafePlannerDecision"]["fields"].items()}}]}}
        assess(case, decision, "test-request")
        for bad in ["wrong-tool", "missing-value", "invented-default"]:
            changed = copy.deepcopy(decision); step = changed["plan"]["steps"][0]
            if bad == "wrong-tool": step["tool_key"] = "AcademyDesk.Teacher.Create"
            elif bad == "missing-value": del step["fields"]["StudentFirstName"]
            else: step["fields"]["Email"] = {"value": "invented@example.invalid"}
            with self.assertRaises(AssertionError): assess(case, changed, "test-request")


if __name__ == "__main__":
    unittest.main()
