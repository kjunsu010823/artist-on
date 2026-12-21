# Fake chat webhook for INF-02 (qa-test-plan 6.1): records every POST as one JSON line on stdout and in /tmp/hook.log.
import json, sys, time
from http.server import BaseHTTPRequestHandler, HTTPServer

class Hook(BaseHTTPRequestHandler):
    def do_POST(self):
        body = self.rfile.read(int(self.headers.get("Content-Length") or 0)).decode("utf-8", "replace")
        line = json.dumps({"at": time.strftime("%Y-%m-%dT%H:%M:%S"), "path": self.path, "body": body}, ensure_ascii=False)
        print(line, flush=True)
        with open("/tmp/hook.log", "a", encoding="utf-8") as f:
            f.write(line + "\n")
        self.send_response(200); self.end_headers()

    def do_GET(self):  # GET /log returns what arrived so far
        try:
            data = open("/tmp/hook.log", "rb").read()
        except FileNotFoundError:
            data = b""
        self.send_response(200); self.send_header("Content-Type", "text/plain; charset=utf-8"); self.end_headers()
        self.wfile.write(data)

    def log_message(self, *args):
        pass

HTTPServer(("0.0.0.0", 8080), Hook).serve_forever()
