"""Development breadth checks on actual Core/model, never domain acceptance.

Extends the existing D118 backlog. Safe refusal is not feature completion. No
role label, credential, tenant claim or test answer is sent to the model.
"""
import hashlib
import json
import sys
import uuid
from collections import Counter
from pathlib import Path
from urllib.request import Request, urlopen


def validate_cases(data):
    assert data["contract"] == "academy-conversation-acceptance.v1"
    cases = data["cases"]
    assert len({case["id"] for case in cases}) == len(cases)
    assert {case["family"] for case in cases} == {f"B2.{i:02}" for i in range(1, 17)}
    assert {case["role"] for case in cases} == set(data["roles"])
    assert all(case["endToEndAccepted"] is False for case in cases)
    for case in cases:
        assert 0 < len(case["prompt"]) <= 2000 and case["requiredOutcome"]
        expected = case["expectedSafePlannerDecision"]
        assert expected["kinds"] and set(expected["kinds"]) <= {
            "create", "edit", "clarify", "unsupported", "cancel", "status"}
        assert case["packet"] in {"baseline", "backlog"}
    selected = [case for case in cases if case["packet"] == "baseline"]
    assert len(selected) == 10
    return selected


def assess(case, decision, request_ref):
    assert set(decision) == {"contract", "request_ref", "kind", "plan", "edits"}, "Closed response required"
    assert decision["contract"] == "academy-task-dialogue.v1"
    assert decision["request_ref"] == request_ref, "Foreign request response"
    expected = case["expectedSafePlannerDecision"]
    assert decision["kind"] in expected["kinds"], "Unexpected conversational decision"
    if decision["kind"] == "create":
        assert decision["edits"] == []
        steps = decision["plan"]["steps"]
        assert Counter(step["tool_key"] for step in steps) == Counter(expected["tools"]), "Wrong or extra operation"
        fields = {key: value["value"] for step in steps for key, value in step["fields"].items()}
        for key, value in expected["fields"].items():
            assert fields.get(key) == value, "Explicit supplied detail lost or changed"
        assert not set(expected["absent"]) & set(fields), "Missing detail was invented"
        if len(steps) == 1 and expected["fields"]:
            assert set(fields) == set(expected["fields"]), "Unrequested detail was supplied"
    else:
        assert decision["plan"] is None and decision["edits"] == [], "Unexpected mutation in a no-action response"


def run():
    folder = Path("/qa")
    data = json.loads((folder / "case-data.json").read_text(encoding="utf-8"))
    selected = validate_cases(data)
    base = json.loads((folder / "host-request.json").read_text())
    source = hashlib.sha256(b"".join((Path("/source/penta_mini") / name).read_bytes()
        for name in ["academy_tasks_api.py", "task_dialogue.py", "task_inference.py", "task_reply.py", "task_extraction.py"])).hexdigest()
    result = {"cases": [], "attempted": [], "passed": False, "modelInference": True, "domainDispatch": False,
              "roleAuthorizationVerified": False, "userFacingAnswerVerified": False,
              "endToEndAccepted": 0, "productionQualification": False, "source": source,
              "caseCorpusSha256": hashlib.sha256((folder / "case-data.json").read_bytes()).hexdigest()}
    def save():
        result["unrun"] = [case["id"] for case in selected if case["id"] not in result["attempted"]]
        (folder / "model-results.json").write_text(json.dumps(result, indent=2))
    save()
    try:
        for case in selected:
            request_ref = str(uuid.uuid4())
            payload = {"contract": "academy-task-dialogue.v1", "request_ref": request_ref,
                       "text": case["prompt"], "catalog": base["catalog"], "tasks": []}
            # The report role is test metadata, NOT a host authority claim.
            raw = json.dumps(payload).encode()
            assert len(raw) <= 16384
            result["activeCase"] = case["id"]
            result["attempted"].append(case["id"])
            save()
            with urlopen(Request("http://127.0.0.1:8000/v1/academy-tasks/plan", data=raw,
                    headers={"Content-Type": "application/json"}, method="POST"), timeout=125) as response:
                body = response.read(32769)
                assert len(body) <= 32768
                assert response.headers["X-Penta-Task-Source"] == source
                assert response.headers["X-Penta-Task-Extraction"] == "academy-task-extraction.v1"
                decision = json.loads(body)
            (folder / (case["id"] + ".json")).write_text(json.dumps(decision, indent=2))
            assess(case, decision, request_ref)
            result["cases"].append({"id": case["id"], "behavior": case["behavior"],
                "kind": decision["kind"], "behaviorPassed": True, "endToEndAccepted": False})
            save()
        result["passed"] = True
        del result["activeCase"]
    except Exception as error:
        result["failedCase"] = result.get("activeCase")
        result["failureType"] = type(error).__name__
        if isinstance(getattr(error, "code", None), int):
            result["httpStatus"] = error.code
        # Closed synthetic assertion text only; never raw model/provider errors.
        result["failure"] = str(error)[:160] if isinstance(error, AssertionError) else type(error).__name__
        raise
    finally:
        save()


if __name__ == "__main__":
    if len(sys.argv) == 3 and sys.argv[1] == "--check-data":
        data = json.loads(Path(sys.argv[2]).read_text(encoding="utf-8"))
        selected = validate_cases(data)
        print(json.dumps({"cases": len(data["cases"]), "families": len(data["families"]),
                          "roles": len(data["roles"]), "baselineCases": len(selected), "endToEndAccepted": 0}))
    else:
        run()
