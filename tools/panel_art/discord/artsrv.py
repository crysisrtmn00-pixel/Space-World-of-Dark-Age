"""Local helper for the Discord card pictures (2026-12-13): serves this folder on 127.0.0.1:8765 and saves POST /save/<name> bodies into out/."""
import http.server, os, re, sys
D = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(D, 'out')


class H(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *a, **k):
        super().__init__(*a, directory=D, **k)

    def do_POST(self):
        m = re.fullmatch(r'/save/([A-Za-z0-9_.-]{1,80})', self.path)
        n = int(self.headers.get('Content-Length') or 0)
        body = self.rfile.read(n) if 0 < n <= 30 << 20 else b''
        if not m or not body:
            self.send_response(400); self.end_headers(); return
        with open(os.path.join(OUT, m.group(1)), 'wb') as fh:
            fh.write(body)
        self.send_response(200); self.send_header('Content-Type', 'text/plain'); self.end_headers()
        self.wfile.write(b'ok %d' % len(body))

    def log_message(self, *a):
        pass


http.server.ThreadingHTTPServer(('127.0.0.1', 8765), H).serve_forever()
