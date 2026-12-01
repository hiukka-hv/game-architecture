#!/usr/bin/env python3
"""Unity Live Bridge: dependency-free MCP stdio / stateless Streamable HTTP server.

This process forwards bounded tools to the Unity Editor main-thread bridge.
It does not read or write project assets itself and does not call a model API.
"""
from __future__ import annotations
import argparse
import hmac
import json
import os
from pathlib import Path
import secrets
import sys
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib import error, request
from urllib.parse import urlsplit

VERSION = "1.1.0"
PROTOCOLS = ("2025-06-18", "2025-03-26", "2024-11-05")
MAX_BODY = 1048576


def schema(properties=None, required=None):
    return {"type": "object", "properties": properties or {}, "required": required or [], "additionalProperties": False}


def text(description, max_length=262144):
    return {"type": "string", "description": description, "maxLength": max_length}


LIMIT = {"type": "integer", "minimum": 1, "maximum": 500}
CHANGE = schema({
    "kind": {"type": "string", "enum": ["write_file", "set_property"]},
    "path": text("Assets-relative source path; no .meta, .unity, .prefab or .asset raw writes.", 1024),
    "expectedHash": text("Exact SHA-256 returned by read_file, or MISSING for a new file.", 64),
    "content": text("Complete new UTF-8 text file content."),
    "objectId": text("Object ID from inspector/hierarchy, or an allowed Assets path.", 1024),
    "propertyPath": text("Exact SerializedProperty path from inspect_object.", 1024),
    "expectedValue": text("Exact current string value returned by inspect_object."),
    "value": text("New value as a string: numbers invariant, booleans true/false, vectors/colors comma-separated, object reference ID or empty for null.")
}, ["kind"])


def tool(name, action, description, properties=None, required=None, readonly=True):
    return {"name": name, "description": description, "inputSchema": schema(properties, required),
            "annotations": {"readOnlyHint": readonly, "destructiveHint": action in ("apply_proposal", "rollback_proposal", "run_menu"),
                            "idempotentHint": readonly or action in ("apply_proposal", "rollback_proposal"),
                            "openWorldHint": False}, "_action": action}


TOOLS = [
    tool("unity_project_info", "project_info", "Read project version, active scene paths, compile/play state and allowed folders. Call first; never assume a connection or compile success."),
    tool("unity_list_assets", "list_assets", "List assets in an allowed folder. Does not scan the whole computer.", {"path": text("Allowed Assets folder.", 1024), "limit": LIMIT}, ["path"]),
    tool("unity_read_file", "read_file", "Read UTF-8 source with SHA-256 for later conflict detection; up to 256 KiB.", {"path": text("Assets-relative path.", 1024)}, ["path"]),
    tool("unity_get_hierarchy", "get_hierarchy", "Read loaded, saved scene hierarchy inside allowed read folders; object and component IDs.", {"limit": LIMIT}),
    tool("unity_get_selection", "get_selection", "Read currently selected, permitted Unity objects."),
    tool("unity_inspect_object", "inspect_object", "Read inspector properties, exact current string values and editable flags. Vector/color values use comma-separated numbers; Enum uses enum index.", {"objectId": text("ID from hierarchy/asset list, or asset path.", 1024), "limit": LIMIT}, ["objectId"]),
    tool("unity_get_console", "get_console", "Read recent captured Unity logs/compiler messages. Capture starts when bridge is running; this is not the complete historical Console.", {"limit": LIMIT}),
    tool("unity_stage_changes", "stage_changes", "Validate and persist a change set without applying it. Read current source/properties first. write_file needs path/expectedHash/content; set_property needs objectId/propertyPath/expectedValue/value. Keep changes focused.", {"title": text("Concrete change title.", 240), "changes": {"type": "array", "items": CHANGE, "minItems": 1, "maxItems": 25}}, ["title", "changes"], readonly=False),
    tool("unity_get_proposal", "get_proposal", "Read proposal status. After timeout/reload, inspect this ID before retrying any write.", {"id": text("Proposal ID.", 32)}, ["id"]),
    tool("unity_apply_proposal", "apply_proposal", "Apply a staged change with backups and conflict recheck. Direct mode applies immediately; Review mode requires local Apply. Import/compile is requested, not verified; follow with project_info and Console.", {"id": text("Proposal ID.", 32)}, ["id"], readonly=False),
    tool("unity_rollback_proposal", "rollback_proposal", "Restore an applied proposal only if its files/properties have not been edited afterwards. Scene edits become dirty; does not silently save scenes.", {"id": text("Proposal ID.", 32)}, ["id"], readonly=False),
    tool("unity_editor_control", "editor_control", "Queue play, stop or refresh when permitted locally. Read project state afterwards; edits require idle Edit Mode.", {"mode": {"type": "string", "enum": ["play", "stop", "refresh"]}}, ["mode"], readonly=False),
    tool("unity_run_menu", "run_menu", "Queue an exact menu already permitted in the local allowlist. No arbitrary reflection, code evaluation or shell execution. Native Unity dialogs may need attention.", {"menu": text("Exact allowed menu string.", 256)}, ["menu"], readonly=False),
]
BY_NAME = {item["name"]: item for item in TOOLS}


class BridgeError(Exception):
    def __init__(self, code, message):
        super().__init__(message)
        self.code = code


def validate(value, spec, name="arguments"):
    kind = spec.get("type")
    if kind == "object":
        if not isinstance(value, dict): raise BridgeError("invalid_arguments", f"{name} must be an object")
        fields = spec.get("properties", {})
        for key in spec.get("required", []):
            if key not in value: raise BridgeError("invalid_arguments", f"Missing {name}.{key}")
        for key, item in value.items():
            if key not in fields: raise BridgeError("invalid_arguments", f"Unexpected {name}.{key}")
            validate(item, fields[key], f"{name}.{key}")
    elif kind == "string":
        if not isinstance(value, str): raise BridgeError("invalid_arguments", f"{name} must be a string")
        if len(value) > spec.get("maxLength", MAX_BODY): raise BridgeError("invalid_arguments", f"{name} is too long")
    elif kind == "integer":
        if not isinstance(value, int) or isinstance(value, bool): raise BridgeError("invalid_arguments", f"{name} must be an integer")
        if not spec.get("minimum", value) <= value <= spec.get("maximum", value): raise BridgeError("invalid_arguments", f"{name} is out of range")
    elif kind == "array":
        if not isinstance(value, list): raise BridgeError("invalid_arguments", f"{name} must be an array")
        if not spec.get("minItems", 0) <= len(value) <= spec.get("maxItems", len(value)): raise BridgeError("invalid_arguments", f"{name} has invalid item count")
        for index, item in enumerate(value): validate(item, spec["items"], f"{name}[{index}]")
    if "enum" in spec and value not in spec["enum"]: raise BridgeError("invalid_arguments", f"Unsupported value for {name}")


class UnityClient:
    def __init__(self, project):
        self.project = Path(project).resolve()
        self.state = self.project / "Library" / "UnityLiveBridge"

    def rpc(self, action, arguments, retry_auth=True):
        try:
            descriptor_path = self.state / "Editor.json"
            try: os.chmod(descriptor_path, 0o600)
            except OSError: pass
            if descriptor_path.stat().st_size > 8192: raise ValueError("descriptor too large")
            descriptor = json.loads(descriptor_path.read_text(encoding="utf-8"))
            port = descriptor["port"]
            if not isinstance(port, int) or not 1 <= port <= 65535 or not isinstance(descriptor.get("token"), str): raise ValueError("invalid descriptor")
        except (OSError, ValueError, KeyError, TypeError):
            raise BridgeError("editor_offline", "Open the Unity project and click Start Editor Bridge. During reload, wait and call project_info again.") from None
        payload = json.dumps({"action": action, **arguments}, ensure_ascii=False).encode("utf-8")
        if len(payload) > MAX_BODY: raise BridgeError("too_large", "Tool request exceeds 1 MiB")
        req = request.Request(f"http://127.0.0.1:{port}/rpc", data=payload,
                              headers={"Content-Type": "application/json", "Authorization": "Bearer " + descriptor["token"]}, method="POST")
        try:
            with request.urlopen(req, timeout=36) as response:
                raw = response.read(MAX_BODY * 3 + 1)
                if len(raw) > MAX_BODY * 3: raise BridgeError("too_large", "Editor response exceeds limit")
        except error.HTTPError as exc:
            if exc.code == 401 and retry_auth: return self.rpc(action, arguments, False)
            raise BridgeError("editor_http_error", "Unity returned an HTTP error. If a write was in flight, inspect its proposal ID before retrying.") from None
        except (OSError, error.URLError):
            raise BridgeError("editor_unreachable", "Unity stopped/reloaded or did not respond. Reconnect and inspect proposal status before retrying writes.") from None
        try:
            envelope = json.loads(raw)
            if not isinstance(envelope, dict): raise ValueError("object required")
            if not envelope.get("ok"): raise BridgeError(envelope.get("code", "editor_error"), envelope.get("message", "Unity request failed"))
            data = json.loads(envelope.get("resultJson") or "{}")
            if not isinstance(data, dict): raise ValueError("result object required")
            return data
        except (ValueError, TypeError): raise BridgeError("invalid_editor_reply", "Editor returned malformed JSON") from None


class McpServer:
    def __init__(self, client): self.client = client

    @staticmethod
    def failure(request_id, code, message):
        return {"jsonrpc": "2.0", "id": request_id, "error": {"code": code, "message": message}}

    def dispatch(self, message):
        if not isinstance(message, dict): return self.failure(None, -32600, "JSON-RPC object required")
        request_id = message.get("id")
        if request_id is not None and (isinstance(request_id, bool) or not isinstance(request_id, (str, int))): return self.failure(None, -32600, "Invalid request ID")
        if message.get("jsonrpc") != "2.0" or not isinstance(message.get("method"), str): return self.failure(request_id, -32600, "Invalid JSON-RPC request")
        method = message["method"]
        if "id" not in message:
            return None  # MCP notifications do not receive replies.
        params = message.get("params", {})
        if not isinstance(params, dict): return self.failure(request_id, -32602, "params must be an object")
        if method == "initialize":
            version = params.get("protocolVersion")
            result = {"protocolVersion": version if version in PROTOCOLS else PROTOCOLS[0],
                      "capabilities": {"tools": {}}, "serverInfo": {"name": "unity-live-bridge", "version": VERSION},
                      "instructions": "Call unity_project_info first. Read/hash current files before staging. Apply authorized changes in the configured scope; verify project state and Console. Do not claim compile or Play Mode success from apply alone. Scene property edits stay dirty until saved in Unity. Never request this bridge's local tokens."}
        elif method == "ping": result = {}
        elif method == "tools/list": result = {"tools": [{key: value for key, value in item.items() if not key.startswith("_")} for item in TOOLS]}
        elif method == "tools/call":
            name = params.get("name")
            item = BY_NAME.get(name) if isinstance(name, str) else None
            if item is None: return self.failure(request_id, -32602, "Unknown tool")
            arguments = params.get("arguments", {})
            try:
                validate(arguments, item["inputSchema"])
                if item["_action"] == "stage_changes":
                    for change in arguments["changes"]:
                        required = ("path", "expectedHash", "content") if change["kind"] == "write_file" else ("objectId", "propertyPath", "expectedValue", "value")
                        for key in required:
                            if key not in change: raise BridgeError("invalid_arguments", "Change is missing " + key)
                data = self.client.rpc(item["_action"], arguments)
                result = {"content": [{"type": "text", "text": json.dumps(data, ensure_ascii=False)}], "structuredContent": data, "isError": False}
            except BridgeError as exc:
                data = {"code": exc.code, "message": str(exc)}
                result = {"content": [{"type": "text", "text": json.dumps(data, ensure_ascii=False)}], "structuredContent": data, "isError": True}
        elif method in ("resources/list", "resources/templates/list", "prompts/list"):
            key = {"resources/list": "resources", "resources/templates/list": "resourceTemplates", "prompts/list": "prompts"}[method]
            result = {key: []}
        else: return self.failure(request_id, -32601, "Method not found")
        return {"jsonrpc": "2.0", "id": request_id, "result": result}


def connection_secret(state):
    path = state / "Mcp.json"
    try:
        existing = json.loads(path.read_text(encoding="utf-8"))
        secret = existing["secret"]
        if not isinstance(secret, str) or len(secret) != 64 or any(ch not in "0123456789abcdef" for ch in secret): raise ValueError()
    except (OSError, ValueError, KeyError, TypeError): secret = secrets.token_hex(32)
    return secret


def ensure_connection(state, port, secret=None):
    state.mkdir(parents=True, exist_ok=True)
    path = state / "Mcp.json"
    secret = secret or connection_secret(state)
    data = {"secret": secret, "port": port, "pid": os.getpid()}
    temporary = path.with_suffix(".tmp")
    temporary.write_text(json.dumps(data), encoding="utf-8")
    try: os.chmod(temporary, 0o600)
    except OSError: pass
    temporary.replace(path)
    return secret


def make_http_server(mcp, port, secret):
    class Handler(BaseHTTPRequestHandler):
        protocol_version = "HTTP/1.1"
        def log_message(self, *args): pass  # Never log the secret-bearing URL.
        def send(self, code, data=None):
            body = b"" if data is None else json.dumps(data, ensure_ascii=False).encode("utf-8")
            self.send_response(code)
            if data is not None: self.send_header("Content-Type", "application/json")
            self.send_header("Content-Length", str(len(body)))
            self.send_header("Connection", "close")
            self.end_headers()
            if body: self.wfile.write(body)
            self.close_connection = True
        def authorized(self):
            if self.headers.get("Origin") is not None: self.send(403); return False
            expected = "/" + secret + "/mcp"
            if not hmac.compare_digest(self.path, expected): self.send(404); return False
            try: hostname = urlsplit("//" + self.headers.get("Host", "")).hostname
            except ValueError: self.send(403); return False
            allowed = {"127.0.0.1", "localhost"}
            try:
                configured = json.loads((mcp.client.state / "McpHost.json").read_text(encoding="utf-8")).get("publicHost", "")
                if configured: allowed.add(configured.lower())
            except (OSError, ValueError, AttributeError): pass
            if hostname not in allowed: self.send(403); return False
            return True
        def do_POST(self):
            if not self.authorized(): return
            if self.headers.get("Transfer-Encoding"): self.send(400); return
            try: length = int(self.headers.get("Content-Length", "0"))
            except ValueError: self.send(400); return
            if length < 1 or length > MAX_BODY: self.send(413); return
            if not self.headers.get("Content-Type", "").lower().startswith("application/json"): self.send(415); return
            accepts = self.headers.get("Accept", "")
            if "application/json" not in accepts and "*/*" not in accepts: self.send(406); return
            version = self.headers.get("MCP-Protocol-Version")
            if version and version not in PROTOCOLS: self.send(400); return
            self.connection.settimeout(8)
            try: message = json.loads(self.rfile.read(length))
            except (ValueError, OSError): self.send(400, McpServer.failure(None, -32700, "Invalid JSON")); return
            reply = mcp.dispatch(message)
            self.send(202 if reply is None else 200, reply)
        def do_GET(self):
            if self.authorized(): self.send(405)  # Stateless JSON transport has no SSE notification channel.
        def do_DELETE(self):
            if self.authorized(): self.send(405)
    server = ThreadingHTTPServer(("127.0.0.1", port), Handler)
    server.daemon_threads = True
    return server


def run_stdio(mcp):
    for line in sys.stdin.buffer:
        if len(line) > MAX_BODY:
            reply = McpServer.failure(None, -32600, "Request too large")
        else:
            try: reply = mcp.dispatch(json.loads(line))
            except ValueError: reply = McpServer.failure(None, -32700, "Invalid JSON")
        if reply is not None:
            sys.stdout.write(json.dumps(reply, ensure_ascii=False) + "\n"); sys.stdout.flush()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project", type=Path, default=Path(__file__).resolve().parents[3])
    parser.add_argument("--port", type=int, default=8765)
    parser.add_argument("--stdio", action="store_true")
    parser.add_argument("--diagnose", action="store_true")
    args = parser.parse_args()
    project = args.project.resolve()
    if not (project / "Assets").is_dir(): parser.error("--project must point to the Unity project, not its Assets folder")
    if not 1 <= args.port <= 65535: parser.error("Invalid MCP port")
    mcp = McpServer(UnityClient(project))
    if args.diagnose:
        try: print(json.dumps(mcp.client.rpc("project_info", {}), ensure_ascii=False, indent=2))
        except BridgeError as exc: print(json.dumps({"code": exc.code, "message": str(exc)})); return 1
    elif args.stdio: run_stdio(mcp)
    else:
        # Bind before writing metadata; a second process cannot replace the active connection.
        secret = connection_secret(mcp.client.state)
        server = make_http_server(mcp, args.port, secret)
        try: ensure_connection(mcp.client.state, args.port, secret)
        except Exception:
            server.server_close()
            raise
        print(f"Unity Live Bridge MCP listening on 127.0.0.1:{args.port}. Copy the connector URL from the Unity window. No model API calls.", flush=True)
        try: server.serve_forever(poll_interval=0.25)
        except KeyboardInterrupt: pass
        finally: server.server_close()
    return 0

if __name__ == "__main__": sys.exit(main())
