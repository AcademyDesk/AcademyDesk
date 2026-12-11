"""Actual loopback Core/model task smoke; invented inputs, no domain dispatch.

The owner/runner supplies the bounded catalog captured from the current host.
These three cases qualify interpretation only, never SQL writes or production.
"""
import json
import uuid
from pathlib import Path
from urllib.request import Request, urlopen


def run():
    base = json.loads(Path("/qa/host-request.json").read_text())
    catalog = base["catalog"]
    course = "11111111-1111-4111-8111-111111111111"
    text = ("Create a new student Anika Shah, born 2000-01-01, student number QA-4B-ANIKA. "
        f"Create a NEW batch Mathematics Blue for course {course}, capacity 8. "
        "Enroll this new student in this new batch. Do not create a course or a teacher.")
    result = {"cases": [], "model_inference": True, "domain_dispatch": False, "production_qualification": False}

    def save():
        Path("/qa/model-results.json").write_text(json.dumps(result, indent=2))

    def post(request):
        raw = json.dumps(request).encode()
        assert len(raw) <= 16 * 1024
        with urlopen(Request("http://127.0.0.1:8000/v1/academy-tasks/plan", data=raw,
                headers={"Content-Type": "application/json"}, method="POST"), timeout=125) as response:
            body = response.read(32769)
            assert len(body) <= 32768
            assert response.headers["X-Penta-Task-Contract"] == "academy-task-dialogue.v1"
            assert len(response.headers["X-Penta-Task-Source"]) == 64
            assert len(response.headers["X-Penta-Task-Prompt"]) == 64
            if "outcome_context" in request:
                assert response.headers["X-Penta-Task-Context"] == "academy-task-outcomes.v1"
            return json.loads(body)

    try:
        request = {"contract": "academy-task-dialogue.v1", "request_ref": str(uuid.uuid4()), "text": text, "catalog": catalog, "tasks": []}
        decision = post(request)
        Path("/qa/compound-response.json").write_text(json.dumps(decision, indent=2))
        assert decision["kind"] == "create" and decision["request_ref"] == request["request_ref"]
        steps = decision["plan"]["steps"]
        assert len(steps) == 3
        by_tool = {s["tool_key"]: s for s in steps}
        assert set(by_tool) == {"AcademyDesk.StudentOnboarding.Create", "AcademyDesk.Batch.Create", "AcademyDesk.Enrollment.Create"}
        student, batch, enrollment = (by_tool[k] for k in ["AcademyDesk.StudentOnboarding.Create", "AcademyDesk.Batch.Create", "AcademyDesk.Enrollment.Create"])
        assert student["fields"]["StudentFirstName"]["value"] == "Anika"
        assert student["fields"]["StudentLastName"]["value"] == "Shah"
        assert student["fields"]["DateOfBirth"]["value"] == "2000-01-01"
        assert set(student["fields"]) == {"StudentFirstName", "StudentLastName", "DateOfBirth", "StudentNumber"}
        assert student["fields"]["StudentNumber"]["value"] == "QA-4B-ANIKA"
        assert batch["fields"]["Name"]["value"] == "Mathematics Blue"
        assert batch["fields"]["CourseId"]["value"] == course and batch["fields"]["Capacity"]["value"] == 8
        assert set(batch["fields"]) == {"Name", "CourseId", "Capacity"}
        assert enrollment["fields"] == {}
        assert enrollment["bindings"]["StudentId"] == {"step_id": student["id"], "output": "StudentId"}
        assert enrollment["bindings"]["BatchId"] == {"step_id": batch["id"], "output": "BatchId"}
        result["cases"].append({"case": "compound-three-effects-with-dependent-identities", "passed": True})
        save()
        request["tasks"] = [{**{k: v for k, v in s.items() if k != "tool_revision"}, "revision": 1} for s in steps]
        request["request_ref"] = str(uuid.uuid4())
        request["outcome_context"] = {"contract": "academy-task-outcomes.v1", "completed": [{"step_id": student["id"],
            "tool_key": student["tool_key"], "step_revision": 1, "receipt_ref": str(uuid.uuid4())}]}
        request["text"] = "Change only the unfinished batch name to Mathematics Green. Keep the completed student unchanged."
        decision = post(request)
        Path("/qa/followup-response.json").write_text(json.dumps(decision, indent=2))
        assert decision["kind"] == "edit" and len(decision["edits"]) == 1
        assert decision["edits"][0]["step_id"] == batch["id"]
        assert decision["edits"][0]["set"] == {"Name": {"kind": "text", "value": "Mathematics Green"}}
        assert not decision["edits"][0]["remove"]
        result["cases"].append({"case": "unfinished-correction-preserves-completed-student", "passed": True})
        save()
        request["request_ref"] = str(uuid.uuid4()); request["text"] = "What has been saved so far and what remains?"
        decision = post(request)
        assert decision["kind"] == "status" and decision["plan"] is None and decision["edits"] == []
        result["cases"].append({"case": "status-does-not-request-another-write", "passed": True})
        result["passed"] = True
    except Exception as error:
        result["passed"] = False
        result["failure_type"] = type(error).__name__
        save()
        raise
    finally:
        save()


if __name__ == "__main__":
    run()
