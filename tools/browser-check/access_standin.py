"""Browser-check helper: stands in for Cloudflare Access on a developer or cloud machine.
1. Publishes a signing key of its own at https://localhost:8443/cdn-cgi/access/certs.
2. Listens on http://127.0.0.1:8080, forwards every request to the frontend (default
   http://127.0.0.1:4173, which passes /api/ to the backend), and adds a token that it
   signed as Cf-Access-Jwt-Assertion.
Its files (standin-cert.pem, standin-key.pem) go to STANDIN_WORK_DIR, or to a new
temporary folder whose path it prints; never into the repository. While the file
`no-token` exists in that folder, it adds no token, so the backend answers 401 (to try
the sign-in rule of FE-004).
Environment: STANDIN_AUDIENCE must equal the backend's MINIOASIS_CLOUDFLARE_ACCESS_AUDIENCE,
and STANDIN_EMAIL must be one of the addresses in MINIOASIS_CLOUDFLARE_ACCESS_EMAILS.
The backend must trust standin-cert.pem (SSL_CERT_FILE). See README.md in this folder.
Usage: python3 -I access_standin.py"""
import base64, datetime, json, os, ssl, sys, tempfile, threading, time, http.client
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from cryptography import x509
from cryptography.x509.oid import NameOID
from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import rsa, padding
import ipaddress

HERE = os.environ.get("STANDIN_WORK_DIR") or tempfile.mkdtemp(prefix="standin-")
os.makedirs(HERE, exist_ok=True)
sys.stderr.write("access_standin: files in %s\n" % HERE)
ISSUER = "https://localhost:8443"
AUD = os.environ.get("STANDIN_AUDIENCE", "check-audience")
EMAIL = os.environ.get("STANDIN_EMAIL", "staff@example.org")
FRONT = os.environ.get("STANDIN_FRONTEND", "127.0.0.1:4173")
KID = "check-key"

def b64(b): return base64.urlsafe_b64encode(b).rstrip(b"=").decode()

key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
tls_key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
name = x509.Name([x509.NameAttribute(NameOID.COMMON_NAME, "localhost")])
now = datetime.datetime.now(datetime.timezone.utc)
cert = (x509.CertificateBuilder().subject_name(name).issuer_name(name).public_key(tls_key.public_key())
        .serial_number(x509.random_serial_number()).not_valid_before(now - datetime.timedelta(minutes=5))
        .not_valid_after(now + datetime.timedelta(days=2))
        .add_extension(x509.SubjectAlternativeName([x509.DNSName("localhost"), x509.IPAddress(ipaddress.ip_address("127.0.0.1"))]), False)
        .add_extension(x509.BasicConstraints(ca=True, path_length=None), True)
        .sign(tls_key, hashes.SHA256()))
open(os.path.join(HERE, "standin-cert.pem"), "wb").write(cert.public_bytes(serialization.Encoding.PEM))
open(os.path.join(HERE, "standin-key.pem"), "wb").write(tls_key.private_bytes(
    serialization.Encoding.PEM, serialization.PrivateFormat.TraditionalOpenSSL, serialization.NoEncryption()))

pub = key.public_key().public_numbers()
def num(n): return b64(n.to_bytes((n.bit_length() + 7) // 8, "big"))
JWKS = json.dumps({"keys": [{"kty": "RSA", "use": "sig", "alg": "RS256", "kid": KID, "n": num(pub.n), "e": num(pub.e)}]}).encode()

def token():
    t = int(time.time())
    head = b64(json.dumps({"alg": "RS256", "kid": KID, "typ": "JWT"}).encode())
    body = b64(json.dumps({"iss": ISSUER, "aud": [AUD], "email": EMAIL, "sub": "browser-check",
                           "iat": t - 30, "nbf": t - 30, "exp": t + 600, "type": "app"}).encode())
    sig = key.sign((head + "." + body).encode(), padding.PKCS1v15(), hashes.SHA256())
    return head + "." + body + "." + b64(sig)

class Certs(BaseHTTPRequestHandler):
    def do_GET(self):
        ok = self.path.split("?")[0] == "/cdn-cgi/access/certs"
        data = JWKS if ok else b"{}"
        self.send_response(200 if ok else 404)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers(); self.wfile.write(data)
    def log_message(self, *a): pass

SKIP = {"connection", "keep-alive", "transfer-encoding", "proxy-connection", "content-length", "cf-access-jwt-assertion"}
class Front(BaseHTTPRequestHandler):
    def _go(self):
        n = int(self.headers.get("Content-Length") or 0)
        body = self.rfile.read(n) if n else None
        headers = {k: v for k, v in self.headers.items() if k.lower() not in SKIP}
        if not os.path.exists(os.path.join(HERE, "no-token")):
            headers["Cf-Access-Jwt-Assertion"] = token()
        try:
            c = http.client.HTTPConnection(FRONT, timeout=60)
            c.request(self.command, self.path, body=body, headers=headers)
            r = c.getresponse(); data = r.read()
        except Exception:
            self.send_response(502); self.send_header("Content-Length", "0"); self.end_headers(); return
        self.send_response(r.status)
        for k, v in r.getheaders():
            if k.lower() not in SKIP: self.send_header(k, v)
        self.send_header("Content-Length", str(len(data)))
        self.end_headers(); self.wfile.write(data)
    do_GET = do_POST = do_PUT = do_PATCH = do_DELETE = do_HEAD = do_OPTIONS = _go
    def log_message(self, fmt, *args): sys.stderr.write("%s %s\n" % (self.command, self.path.split("?")[0]))

if __name__ == "__main__":
    s = ThreadingHTTPServer(("127.0.0.1", 8443), Certs)
    ctx = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    ctx.load_cert_chain(os.path.join(HERE, "standin-cert.pem"), os.path.join(HERE, "standin-key.pem"))
    s.socket = ctx.wrap_socket(s.socket, server_side=True)
    threading.Thread(target=s.serve_forever, daemon=True).start()
    ThreadingHTTPServer(("127.0.0.1", 8080), Front).serve_forever()
