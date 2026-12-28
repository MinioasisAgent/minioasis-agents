"""Temporary Telegram proxy for the UAT week (see README.md).

The proxy is the only client of Telegram for the library's real bot token. It stores every update in SQLite and hands
the same updates, except /sendall messages, to two bots: the old bot, whose calls it forwards to Telegram, and the
new bot, which is muted: its calls are recorded and answered with made-up results, and nothing it sends reaches
Telegram. While either bot does not ask for updates, the proxy hands out updates to neither bot. It uses only the
standard library.
"""

import copy
import csv
import email.parser
import email.policy
import hmac
import json
import logging
import math
import os
import signal
import sqlite3
import ssl
import sys
import threading
import time
import urllib.error
import urllib.parse
import urllib.request
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

OLD, NEW = "old", "new"
MAX_POLL_SECONDS = 10  # the longest that a getUpdates call of a bot is held open; short, so that a stopped bot shows soon
UPSTREAM_POLL_SECONDS = 50  # the long poll that the proxy asks of Telegram
RETRY_SECONDS = 5  # the wait after Telegram failed or could not be reached
SILENCE_LIMIT_SECONDS = 10  # a bot whose last getUpdates call ended this long ago is silent, and both bots are held
FORWARD_TIMEOUT_SECONDS = 60  # the limit on one forwarded call, an upload included
LINK_SECONDS = 60  # an answer is linked to an update delivered at most this long before it
ANNOUNCEMENT = "/sendall"  # the old bot sends a message that starts with this to every patron who allowed announcements
ANNOUNCEMENT_KIND = "announcement"  # the stored kind of such a message, which the proxy gives to neither bot

log = logging.getLogger("proxy")

# Calls go straight to the upstream address, never through a proxy from the environment.
OPENER = urllib.request.build_opener(urllib.request.ProxyHandler({}))

SCHEMA = """
CREATE TABLE IF NOT EXISTS updates (
    update_id INTEGER PRIMARY KEY, received_at REAL NOT NULL, kind TEXT, chat_id INTEGER, raw TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS state (key TEXT PRIMARY KEY, value INTEGER NOT NULL);
CREATE TABLE IF NOT EXISTS deliveries (
    bot TEXT NOT NULL, update_id INTEGER NOT NULL, chat_id INTEGER, delivered_at REAL NOT NULL, data TEXT, note TEXT,
    PRIMARY KEY (bot, update_id));
CREATE TABLE IF NOT EXISTS calls (
    id INTEGER PRIMARY KEY, bot TEXT NOT NULL, method TEXT NOT NULL, chat_id INTEGER, update_id INTEGER,
    request TEXT, status INTEGER, response TEXT, at REAL NOT NULL);
"""


class Store:
    """The SQLite file. One connection, used by one thread at a time."""

    def __init__(self, path):
        self.db = sqlite3.connect(path, check_same_thread=False, isolation_level=None)
        self.lock = threading.Lock()
        self.run("PRAGMA journal_mode=WAL")
        with self.lock:
            self.db.executescript(SCHEMA)

    def run(self, sql, args=()):
        with self.lock:
            return self.db.execute(sql, args).fetchall()

    def get(self, key):
        rows = self.run("SELECT value FROM state WHERE key = ?", (key,))
        return rows[0][0] if rows else 0

    def set(self, key, value, keep_highest=False):
        update = "max(value, excluded.value)" if keep_highest else "excluded.value"
        self.run(f"INSERT INTO state VALUES (?, ?) ON CONFLICT(key) DO UPDATE SET value = {update}", (key, value))

    def next_message_id(self):
        sql = "INSERT INTO state VALUES ('message_id', 1) ON CONFLICT(key) DO UPDATE SET value = value + 1 RETURNING value"
        return self.run(sql)[0][0]

    def add_updates(self, updates):
        """Stores the updates, then the next offset to ask Telegram for. Storing an update twice changes nothing.
        An announcement is stored with the kind ANNOUNCEMENT_KIND, which no bot receives."""
        now = time.time()
        rows = [(u["update_id"], now, ANNOUNCEMENT_KIND if is_announcement(u) else kind_of(u), chat_of(u),
                 json.dumps(u, ensure_ascii=False)) for u in updates]
        with self.lock:
            self.db.executemany("INSERT OR IGNORE INTO updates VALUES (?, ?, ?, ?, ?)", rows)
        self.set("offset:upstream", max(row[0] for row in rows) + 1, keep_highest=True)

    def pending(self, bot, limit, allowed):
        sql = "SELECT update_id, raw FROM updates WHERE update_id >= ? AND kind IS NOT ?"
        args = [self.get(f"offset:{bot}"), ANNOUNCEMENT_KIND]
        if allowed:
            sql += f" AND kind IN ({','.join('?' * len(allowed))})"
            args += allowed
        return self.run(sql + " ORDER BY update_id LIMIT ?", args + [limit])


class Proxy:
    def __init__(self, db_path, token, new_token, upstream, titles):
        self.store = Store(db_path)
        self.token, self.new_token, self.upstream, self.titles = token, new_token, upstream.rstrip("/"), titles
        self.arrived = threading.Condition()  # also guards the three fields below
        self.open_polls = {OLD: 0, NEW: 0}  # the getUpdates calls of each bot that are open now
        self.last_poll_end = {OLD: -math.inf, NEW: -math.inf}  # monotonic; a bot is silent until its first call
        self.silent = []  # the silent bots, as last logged
        self.stopped = threading.Event()
        self.servers = []

    def start(self, old_address, new_address, tls=None):
        for bot, address in ((OLD, old_address), (NEW, new_address)):
            server = ThreadingHTTPServer(address, type(f"{bot}Handler", (Handler,), {"bot": bot}))
            server.proxy = self
            server.handle_error = lambda request, client, bot=bot: log.warning("%s connection failed", bot)
            if bot == OLD and tls:
                server.socket = tls.wrap_socket(server.socket, server_side=True, do_handshake_on_connect=False)
            self.servers.append(server)
            threading.Thread(target=server.serve_forever, daemon=True).start()
        threading.Thread(target=self.poll_upstream, daemon=True).start()

    def stop(self):
        self.stopped.set()
        for server in self.servers:
            server.shutdown()
            server.server_close()
        with self.arrived:
            self.arrived.notify_all()
        with self.store.lock:
            self.store.db.close()

    def poll_upstream(self):
        """Fetches updates from Telegram and stores them, until the proxy stops. A failure only delays the next try."""
        while not self.stopped.is_set():
            with self.arrived:
                self.is_holding()  # so that the log also shows a hold while no bot asks
            try:
                self.poll_once()
            except Exception as error:
                if self.stopped.is_set():
                    return
                log.warning("Telegram getUpdates failed (%s); next try in %s seconds", describe(error), RETRY_SECONDS)
                self.stopped.wait(RETRY_SECONDS)

    def poll_once(self):
        """One getUpdates call to Telegram. Its offset confirms the earlier updates, which are stored by then."""
        query = {"timeout": UPSTREAM_POLL_SECONDS}
        if offset := self.store.get("offset:upstream"):
            query["offset"] = offset
        url = f"{self.upstream}/bot{self.token}/getUpdates?{urllib.parse.urlencode(query)}"
        with OPENER.open(url, timeout=UPSTREAM_POLL_SECONDS + 15) as response:
            updates = json.load(response)["result"]
        if updates:
            self.store.add_updates(updates)
            log.info("received %d updates from Telegram", len(updates))
            with self.arrived:
                self.arrived.notify_all()

    def is_holding(self):
        """True while either bot is silent, so that no bot may receive an update. Logs each change of the silent bots.
        The caller holds `arrived`."""
        now = time.monotonic()
        silent = [bot for bot in (OLD, NEW)
                  if not self.open_polls[bot] and now - self.last_poll_end[bot] >= SILENCE_LIMIT_SECONDS]
        if silent != self.silent:
            self.silent = silent
            if silent:
                log.warning("holding the updates of both bots: no request for updates from the %s bot",
                            " bot and the ".join(silent))
            else:
                log.info("no longer holding the updates: both bots ask for updates")
        return bool(silent)

    def get_updates(self, bot, params):
        """Telegram's getUpdates for one bot. While the call is open, the bot is not silent."""
        with self.arrived:
            self.open_polls[bot] += 1
            self.arrived.notify_all()  # the other bot may be waiting for this call
        try:
            return self.answer_updates(bot, params)
        finally:
            with self.arrived:
                self.open_polls[bot] -= 1
                self.last_poll_end[bot] = time.monotonic()

    def answer_updates(self, bot, params):
        """The answer to getUpdates, with that bot's own confirmed offset. While the proxy holds the updates, there are
        none to give, so the call waits for its timeout as it does without updates."""
        offset = int(params.get("offset") or 0)
        limit = min(max(int(params.get("limit") or 100), 1), 100)
        timeout = min(max(int(params.get("timeout") or 0), 0), MAX_POLL_SECONDS)
        allowed = params.get("allowed_updates") if isinstance(params.get("allowed_updates"), list) else None
        if offset > 0:
            self.store.set(f"offset:{bot}", offset, keep_highest=True)
        deadline = time.monotonic() + timeout
        with self.arrived:
            while not (rows := [] if self.is_holding() else self.store.pending(bot, limit, allowed)
                       ) and not self.stopped.is_set():
                if (left := deadline - time.monotonic()) <= 0:
                    break
                self.arrived.wait(left)
        if bot == NEW:
            rows = one_per_chat(rows)
        now = time.time()
        delivered = []
        for update_id, raw in rows:
            update, note = json.loads(raw), None
            if bot == NEW:
                update, note = self.translate(update)
                raw = json.dumps(update, ensure_ascii=False)
            data = (update.get("callback_query") or {}).get("data")
            self.store.run("INSERT OR IGNORE INTO deliveries VALUES (?, ?, ?, ?, ?, ?)",
                           (bot, update_id, chat_of(update), now, data, note))
            delivered.append(raw)
        return ('{"ok":true,"result":[' + ",".join(delivered) + "]}").encode()

    def translate(self, update):
        """The update as the new bot reads it, and "mapped" or "not mapped" for a button press, else None."""
        if "callback_query" not in update:
            return update, None
        update = copy.deepcopy(update)
        query = update["callback_query"]
        message = query.get("message")
        if message and (search := self.store.get(f"search:{message['chat']['id']}")):
            message["message_id"] = search  # the new bot turns a page only on its own last search message
        data = translate_data(query.get("data", ""), self.titles)
        if data is None:
            return update, "not mapped"
        query["data"] = data
        return update, "mapped"

    def forward(self, method, path, content_type, body):
        """Sends the old bot's call to Telegram unchanged and returns Telegram's status, body, and Content-Type."""
        request = urllib.request.Request(self.upstream + path, data=body if body else None, method=method)
        if content_type:
            request.add_header("Content-Type", content_type)
        try:
            with OPENER.open(request, timeout=FORWARD_TIMEOUT_SECONDS) as response:
                return response.status, response.read(), response.headers.get("Content-Type")
        except urllib.error.HTTPError as error:
            return error.code, error.read(), error.headers.get("Content-Type")
        except OSError as error:
            log.warning("Telegram could not be reached (%s)", describe(error))
            return 502, telegram_error(502, "Bad Gateway"), "application/json"

    def fake(self, method, params):
        """The made-up result of one of the new bot's calls."""
        name = method.lower()
        if name == "getme":
            return {"id": 1, "is_bot": True, "first_name": "Muted UAT bot", "username": "muted_uat_bot"}
        if name not in ("sendmessage", "sendphoto", "editmessagetext"):
            return True
        chat_id = to_int(params.get("chat_id"))
        if name == "editmessagetext":
            message_id = int(params["message_id"])
        else:
            message_id = self.store.next_message_id()
        message = {"message_id": message_id, "date": int(time.time()), "chat": {"id": chat_id, "type": "private"}}
        if name == "sendphoto":
            message["caption"] = params.get("caption", "")
            message["photo"] = [{"file_id": "muted", "file_unique_id": "muted", "width": 1, "height": 1}]
        else:
            message["text"] = params.get("text", "")
        markup = params.get("reply_markup")
        if isinstance(markup, dict) and "inline_keyboard" in markup:
            message["reply_markup"] = markup
            if any(str(b.get("callback_data", "")).startswith("title:") for row in markup["inline_keyboard"] for b in row):
                self.store.set(f"search:{chat_id}", message_id)
        return message

    def record(self, bot, method, params, status, response):
        """Records one outgoing call, linked to the update it answers, if any.

        The linked update is the earliest one of the chat's last getUpdates response to that bot, within LINK_SECONDS,
        that has no answer yet from that bot. When each of them has one, it is the latest of them. A call with no update
        within LINK_SECONDS, such as a reminder, is unprompted.
        """
        now, chat_id = time.time(), to_int(params.get("chat_id"))
        with self.store.lock:  # one step, so that two answers at once never both take the same unanswered update
            batch = self.store.db.execute(
                "SELECT update_id, EXISTS (SELECT 1 FROM calls WHERE bot = :bot AND update_id = d.update_id)"
                " FROM deliveries d WHERE bot = :bot AND chat_id = :chat AND delivered_at = (SELECT max(delivered_at)"
                "  FROM deliveries WHERE bot = :bot AND chat_id = :chat AND delivered_at >= :since)"
                " ORDER BY update_id", {"bot": bot, "chat": chat_id, "since": now - LINK_SECONDS}).fetchall()
            unanswered = [update_id for update_id, answered in batch if not answered]
            linked = unanswered[0] if unanswered else batch[-1][0] if batch else None
            self.store.db.execute("INSERT INTO calls (bot, method, chat_id, update_id, request, status, response, at)"
                                  " VALUES (?, ?, ?, ?, ?, ?, ?, ?)",
                                  (bot, method, chat_id, linked, json.dumps(params, ensure_ascii=False), status,
                                   response, now))


class Handler(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"
    timeout = 120
    bot = OLD

    def log_message(self, format, *args):
        pass  # the standard request log holds the token, which is in the path

    def do_GET(self):
        proxy, self.replied = self.server.proxy, False
        path, _, query = self.path.partition("?")
        is_file = path.startswith("/file/bot")
        token, _, method = path.removeprefix("/file").removeprefix("/bot").partition("/")
        expected = proxy.token if self.bot == OLD else proxy.new_token
        if not path.startswith(("/bot", "/file/bot")) or not hmac.compare_digest(
                urllib.parse.unquote(token).encode(), expected.encode()):
            log.warning("%s refused a call with a wrong token", self.bot)
            return self.refuse()
        body = self.read_body()
        content_type = self.headers.get("Content-Type", "")
        try:
            if method.lower() == "getupdates" and not is_file:
                return self.reply(200, proxy.get_updates(self.bot, read_params(query, content_type, body)))
            if self.bot == OLD:
                status, answer, answer_type = proxy.forward(self.command, self.path, content_type, body)
                self.reply(status, answer, answer_type)
                response = f"{len(answer)} bytes" if is_file else answer.decode("utf-8", "replace")
                params = {} if is_file else read_params(query, content_type, body)  # for the record only
            else:
                params, status = read_params(query, content_type, body), 200
                response = json.dumps({"ok": True, "result": proxy.fake(method, params)}, ensure_ascii=False)
                self.reply(200, response.encode())
            proxy.record(self.bot, method, files_as_sizes(params), status, response)
            log.info("%s %s chat=%s status=%s", self.bot, method, params.get("chat_id"), status)
        except Exception as error:
            log.error("%s %s failed (%s)", self.bot, method, type(error).__name__)
            if not self.replied:
                self.reply(500, telegram_error(500, "Internal Server Error"))

    do_POST = do_GET

    def read_body(self):
        if self.headers.get("Transfer-Encoding", "").lower() == "chunked":
            chunks = []
            while size := int(self.rfile.readline().split(b";")[0], 16):
                chunks.append(self.rfile.read(size))
                self.rfile.readline()
            while self.rfile.readline() not in (b"\r\n", b"\n", b""):
                pass
            return b"".join(chunks)
        return self.rfile.read(int(self.headers.get("Content-Length") or 0))

    def refuse(self):
        """Answers 401 before the body is read, then closes the connection, so the unread body is never a request."""
        self.reply(401, telegram_error(401, "Unauthorized"), close=True)
        try:  # a short, bounded read of a small body, so that closing does not reset the connection before the answer
            self.connection.settimeout(1)
            self.rfile.read(min(int(self.headers.get("Content-Length") or 0), 65536))
        except (OSError, ValueError):
            pass

    def reply(self, status, body, content_type="application/json", close=False):
        self.replied = True
        self.send_response(status)
        if close:
            self.send_header("Connection", "close")
        self.send_header("Content-Type", content_type or "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)


def read_params(query, content_type, body):
    """The call's parameters, from the query string, a form, a JSON body, or a multipart body, as Telegram reads them."""
    params = dict(urllib.parse.parse_qsl(query))
    if body and content_type.startswith("application/json"):
        params.update(json.loads(body))
    elif body and content_type.startswith("application/x-www-form-urlencoded"):
        params.update(urllib.parse.parse_qsl(body.decode()))
    elif body and content_type.startswith("multipart/form-data"):
        head = b"Content-Type: " + content_type.encode() + b"\r\n\r\n"
        for part in email.parser.BytesParser(policy=email.policy.HTTP).parsebytes(head + body).iter_parts():
            name, payload = part.get_param("name", header="content-disposition"), part.get_payload(decode=True) or b""
            if part.get_filename() is None:
                params[name] = payload.decode("utf-8", "replace")
            else:
                params[name] = {"file": part.get_filename(), "bytes": payload}
    for key in ("reply_markup", "allowed_updates"):
        if isinstance(params.get(key), str):
            try:
                params[key] = json.loads(params[key])
            except ValueError:
                pass
    return params


def one_per_chat(rows):
    """The leading rows up to the second update from one chat. The new bot reads a press only after it has answered
    the chat's earlier update, so the press's message ID is swapped for the search list that this answer sent."""
    chats = set()
    for index, (update_id, raw) in enumerate(rows):
        chat = chat_of(json.loads(raw))
        if chat is not None and chat in chats:
            return rows[:index]
        chats.add(chat)
    return rows


def files_as_sizes(params):
    """The parameters to record: a file is recorded by its name and size, never its bytes."""
    return {k: {"file": v["file"], "bytes": len(v["bytes"])} if isinstance(v, dict) and "file" in v else v
            for k, v in params.items()}


def translate_data(data, titles):
    """The old bot's button data in the new bot's form, or None when it cannot be mapped."""
    for prefix in ("/p^g^^g?", "/paging?"):  # <arrow>--<page>--<words>; the old pages count from 0, the new from 1
        if data.startswith(prefix):
            parts = data[len(prefix):].split("--", 2)
            ok = len(parts) == 3 and parts[0] in ("<", ">") and parts[1].isdigit()
            return f"page:{int(parts[1]) + 1}" if ok else None
    for prefix, button in (("/biblioinfo.", "title"), ("/r^s^rv^?", "reserve")):
        if data.startswith(prefix):
            koha_id = titles.get(data[len(prefix):])
            return f"{button}:{koha_id}" if koha_id else None
    return None


def load_titles(path):
    """The title ID pairs (old ID, Koha ID). A missing file leaves every title button not mapped."""
    try:
        with open(path, newline="", encoding="utf-8-sig") as file:
            rows = [[cell.strip() for cell in row] for row in csv.reader(file) if len(row) >= 2]
    except OSError as error:
        log.warning("the title ID file cannot be read (%s); title buttons stay not mapped", type(error).__name__)
        return {}
    titles = {row[0]: row[1] for row in rows if row[0].isdigit() and row[1].isdigit()}
    log.info("read %d title ID pairs", len(titles))
    return titles


def is_announcement(update):
    """True for a message that the old bot would send to every patron, as the old bot tests it: its text starts
    with the announcement command."""
    text = (update.get("message") or {}).get("text")
    return isinstance(text, str) and text.startswith(ANNOUNCEMENT)


def kind_of(update):
    return next((key for key in update if key != "update_id"), None)


def chat_of(update):
    item = update.get(kind_of(update)) or {}
    chat = item.get("chat") or (item.get("message") or {}).get("chat") or item.get("from") or {}
    return chat.get("id")


def to_int(value):
    try:
        return int(value)
    except (TypeError, ValueError):
        return None


def telegram_error(code, description):
    return json.dumps({"ok": False, "error_code": code, "description": description}).encode()


def describe(error):
    return f"HTTP {error.code}" if isinstance(error, urllib.error.HTTPError) else type(error).__name__


def main():
    logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(message)s")
    signal.signal(signal.SIGTERM, lambda *_: sys.exit(0))
    os.umask(0o077)  # the SQLite file holds patron messages: only the proxy's user may read it
    db_path = os.environ.get("PROXY_DB_PATH", "/data/proxy.sqlite")
    os.makedirs(os.path.dirname(db_path), exist_ok=True)
    os.chmod(os.path.dirname(db_path), 0o700)
    tls = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    tls.load_cert_chain(os.environ.get("PROXY_TLS_CERT", "/app/certs/server.crt"),
                        os.environ.get("PROXY_TLS_KEY", "/app/certs/server.key"))
    proxy = Proxy(db_path, os.environ["PROXY_BOT_TOKEN"], os.environ["PROXY_NEW_BOT_TOKEN"],
                  os.environ.get("PROXY_UPSTREAM_URL", "https://api.telegram.org"),
                  load_titles(os.environ.get("PROXY_TITLES_CSV", "/app/titles.csv")))
    proxy.start(("0.0.0.0", 443), ("0.0.0.0", 8080), tls)
    log.info("the proxy started")
    while True:
        time.sleep(3600)


if __name__ == "__main__":
    main()
