import json, subprocess, sys
req = [{"id": 1, "method": "initialize"}, {"method": "notifications/initialized"},
       {"id": 2, "method": "tools/list"},
       {"id": 3, "method": "tools/call", "params": {"name": "read_telemetry"}},
       {"id": 4, "method": "tools/call", "params": {"name": "write_ec"}}]
raw = subprocess.check_output([sys.executable, ".research/test/mcp_server.py"], timeout=8,
    input=b"".join((json.dumps(dict(jsonrpc="2.0", **r))+"\n").encode() for r in req))
init, tools, data, error = map(json.loads, raw.splitlines())
assert init["result"]["serverInfo"]["name"] == "slate"
assert [t["name"] for t in tools["result"]["tools"]] == ["read_telemetry"]
assert not data["result"]["isError"], data
assert json.loads(data["result"]["content"][0]["text"])["fixture"]
assert error["error"]["code"] == -32602
