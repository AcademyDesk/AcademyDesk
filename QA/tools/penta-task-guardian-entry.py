"""Transparent witness for the invented D118 guardian packet only.

No reply repair, authority changes or domain dispatch. Raw synthetic completions
remain in the private run directory, never application logs or committed evidence.
"""
import json
import os
from pathlib import Path

import uvicorn
from penta_mini import academy_tasks_api as api

original = api.task_provider.generate_task


async def witnessed(messages, schema, output_tokens):
    row = {"budget": output_tokens, "messages": messages}
    try:
        result = await original(messages, schema, output_tokens)
        row["completion"] = result
        return result
    except Exception as error:
        row["failure"] = getattr(error, "reason", type(error).__name__)
        raise
    finally:
        with Path("/qa/completions.jsonl").open("a", encoding="utf-8") as stream:
            stream.write(json.dumps(row) + "\n")
            stream.flush()
            os.fsync(stream.fileno())


api.task_provider.generate_task = witnessed
uvicorn.run(api.app, host="0.0.0.0", port=8000)
