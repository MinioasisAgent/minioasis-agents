"""Browser-check helper: forwards localhost requests to the test Koha and adds the two
Cloudflare Access headers, so that the backend, which sends no such headers, can reach
the test Koha. Used only for the checker's browser check; never part of the application.
See README.md in this folder.
Usage: python3 -I cf_forwarder.py [port]   (default port 8099)"""
import os, sys, urllib.request, urllib.error
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

TARGET = os.environ["MINIOASIS_TEST_KOHA_BASE_URL"].rstrip("/")
CF = {"CF-Access-Client-Id": os.environ["MINIOASIS_TEST_KOHA_CF_ACCESS_CLIENT_ID"],
      "CF-Access-Client-Secret": os.environ["MINIOASIS_TEST_KOHA_CF_ACCESS_CLIENT_SECRET"]}
SKIP = {"host", "connection", "keep-alive", "transfer-encoding", "proxy-connection", "content-length"}

class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *a, **k):
        return None

OPENER = urllib.request.build_opener(NoRedirect)

class Forward(BaseHTTPRequestHandler):
    def _go(self):
        n = int(self.headers.get("Content-Length") or 0)
        body = self.rfile.read(n) if n else None
        headers = {k: v for k, v in self.headers.items() if k.lower() not in SKIP}
        headers.update(CF)
        if not any(k.lower() == "user-agent" for k in headers):
            headers["User-Agent"] = "minioasis-browser-check"  # Cloudflare bans urllib's default (error 1010)
        req = urllib.request.Request(TARGET + self.path, data=body, headers=headers, method=self.command)
        try:
            resp = OPENER.open(req, timeout=30)
        except urllib.error.HTTPError as e:
            resp = e
        data = resp.read()
        self.send_response(resp.status if hasattr(resp, "status") else resp.code)
        for k, v in resp.headers.items():
            if k.lower() not in SKIP:
                self.send_header(k, v)
        self.send_header("Content-Length", str(len(data)))
        self.send_header("Connection", "close")  # HTTP/1.0 closes after each answer; say so, or a client reuses it
        self.end_headers()
        self.wfile.write(data)

    do_GET = do_POST = do_PUT = do_PATCH = do_DELETE = _go

    def log_message(self, fmt, *args):  # method, path and status only; never headers
        sys.stderr.write("%s %s\n" % (self.command, self.path.split("?")[0]))

if __name__ == "__main__":
    port = int(sys.argv[1]) if len(sys.argv) > 1 else 8099
    ThreadingHTTPServer(("127.0.0.1", port), Forward).serve_forever()
