"""Slate read-only stdio MCP adapter. No packages or administrator token needed."""
import datetime
import json
from pathlib import Path
import subprocess
import sys

EXE = Path(__file__).resolve().with_name("Slate.Read.exe")
if not EXE.exists():
    EXE = EXE.parent.parent / "Slate-v0.4" / "Slate.Read.exe"

TOOL = {
    "name": "read_telemetry",
    "description": ("Read the current Slate laptop sensor snapshot. ct/gt = EC CPU/GPU Celsius, "
                    "cr/gr = CPU/GPU RPM, cw/gw = watts, load/gpuLoad/battery are percentages. "
                    "limit is the enforced NVIDIA power budget in watts. Missing fields are unknown."),
    "inputSchema": {"type": "object", "properties": {}, "additionalProperties": False},
    "annotations": {"readOnlyHint": True, "destructiveHint": False, "openWorldHint": False},
}

def snapshot():
    result = subprocess.run([str(EXE), "--json"], stdout=subprocess.PIPE, check=True,
                            timeout=4, creationflags=subprocess.CREATE_NO_WINDOW)
    data = json.loads(result.stdout)
    now = datetime.datetime.now(datetime.timezone.utc)
    then = datetime.datetime.fromisoformat(data["utc"].replace("Z", "+00:00"))
    if abs((now - then).total_seconds()) > 10 or not data["sharing"]:
        raise ValueError("stale")
    return json.dumps(data, ensure_ascii=False)

def handle(req):
    method, p = req.get("method"), req.get("params") or {}
    if "id" not in req:
        return
    reply = {"jsonrpc": "2.0", "id": req["id"]}
    if method == "initialize":
        v = p.get("protocolVersion")
        if v not in ("2024-11-05", "2025-03-26", "2025-06-18", "2025-11-25"):
            v = "2025-06-18"
        reply["result"] = {"protocolVersion": v, "capabilities": {"tools": {}},
                           "serverInfo": {"name": "slate", "version": "0.4.0"}}
    elif method == "ping":
        reply["result"] = {}
    elif method == "tools/list":
        reply["result"] = {"tools": [TOOL]}
    elif method == "tools/call":
        if p.get("name") != TOOL["name"] or p.get("arguments"):
            reply["error"] = {"code": -32602, "message": "Unknown tool or unexpected arguments"}
        else:
            try:
                message, failed = snapshot(), False
            except (OSError, subprocess.SubprocessError, KeyError, ValueError, TypeError):
                message, failed = "No current data. Open Slate and enable data sharing.", True
            reply["result"] = {"content": [{"type": "text", "text": message}], "isError": failed}
    else:
        reply["error"] = {"code": -32601, "message": "Method not found"}
    return reply

if __name__ == "__main__":
    for line in sys.stdin.buffer:
        try:
            answer = handle(json.loads(line))
        except (ValueError, AttributeError, TypeError):
            answer = {"jsonrpc": "2.0", "id": None, "error": {"code": -32700, "message": "Invalid request"}}
        if answer is not None:
            print(json.dumps(answer, ensure_ascii=True), flush=True)
