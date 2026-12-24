"""Transparent schema/request/completion witness for synthetic local task packets.

No reply repair, authority changes or domain dispatch. Raw synthetic completions
remain in the private run directory, never application logs or committed evidence.
"""
import json
import hashlib
import os
from pathlib import Path

import uvicorn
from penta_mini import academy_workspace_api as api
from penta_mini.task_inference import TaskInferenceProvider

original = TaskInferenceProvider.generate_task


async def witnessed(self, messages, schema, output_tokens):
    row = {"budget": output_tokens, "messages": messages, "schema": schema,
           "schema_sha256": hashlib.sha256(json.dumps(schema, sort_keys=True, separators=(",", ":")).encode()).hexdigest()}
    try:
        result = await original(self, messages, schema, output_tokens)
        row["completion"] = result
        return result
    except Exception as error:
        row["failure"] = getattr(error, "reason", type(error).__name__)
        if getattr(error, "response", None) is not None:
            row["http_status"] = error.response.status_code
        raise
    finally:
        with Path("/qa/completions.jsonl").open("a", encoding="utf-8") as stream:
            stream.write(json.dumps(row) + "\n")
            stream.flush()
            os.fsync(stream.fileno())


TaskInferenceProvider.generate_task = witnessed
uvicorn.run(api.app, host="0.0.0.0", port=8000)
