"""Tests of the proxy and the report, against a fake Telegram. Run with: python3 -m unittest"""

import datetime
import http.client
import json
import os
import socket
import sqlite3
import stat
import sys
import tempfile
import threading
import time
import unittest
import unittest.mock
import urllib.error
import urllib.parse
import urllib.request
import zoneinfo
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

import proxy
import report

proxy.RETRY_SECONDS = 0.1
proxy.UPSTREAM_POLL_SECONDS = 1
REAL, MADE_UP = "111:real-token", "222:madeUpToken"
OPENER = urllib.request.build_opener(urllib.request.ProxyHandler({}))
SENT = (200, b'{"ok":true,"result":{"message_id":5,"date":1,"chat":{"id":10,"type":"private"},"text":"x"}}',
        "application/json")


class FakeTelegram:
    """Telegram for the tests: serves the injected updates and records every other call."""

    def __init__(self):
        self.updates, self.calls, self.offsets = [], [], []
        self.response, self.fail = SENT, False
        self.wake = threading.Event()
        fake = self

        class Handler(BaseHTTPRequestHandler):
            protocol_version = "HTTP/1.1"

            def log_message(self, *args):
                pass

            def do_POST(self):
                body = self.rfile.read(int(self.headers.get("Content-Length") or 0))
                path, _, query = self.path.partition("?")
                if fake.fail:
                    return self.answer(500, b'{"ok":false,"error_code":500,"description":"Internal"}', "application/json")
                if path == f"/bot{REAL}/getUpdates":
                    offset = int(dict(urllib.parse.parse_qsl(query)).get("offset", 0))
                    fake.offsets.append(offset)
                    fake.wake.wait(0.2)
                    fake.wake.clear()
                    result = [u for u in fake.updates if u["update_id"] >= offset]
                    return self.answer(200, json.dumps({"ok": True, "result": result}).encode(), "application/json")
                fake.calls.append((self.command, self.path, self.headers.get("Content-Type"), body))
                self.answer(*fake.response)

            do_GET = do_POST

            def answer(self, status, body, content_type):
                self.send_response(status)
                self.send_header("Content-Type", content_type)
                self.send_header("Content-Length", str(len(body)))
                self.end_headers()
                self.wfile.write(body)

        self.server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
        self.url = f"http://127.0.0.1:{self.server.server_address[1]}"
        threading.Thread(target=self.server.serve_forever, daemon=True).start()

    def stop(self):
        self.server.shutdown()
        self.server.server_close()


def message(update_id, chat, text):
    return {"update_id": update_id, "message": {
        "message_id": update_id, "date": 1, "chat": {"id": chat, "type": "private"}, "text": text,
        "from": {"id": chat, "is_bot": False, "first_name": "Patron"}}}


def press(update_id, chat, data, message_id=900):
    return {"update_id": update_id, "callback_query": {
        "id": f"q{update_id}", "chat_instance": "c", "data": data, "from": {"id": chat, "is_bot": False, "first_name": "P"},
        "message": {"message_id": message_id, "date": 1, "chat": {"id": chat, "type": "private"}, "text": "old list"}}}


def multipart(fields, file_name, file_bytes, file_field="photo", boundary="b0undary"):
    parts = [f'--{boundary}\r\nContent-Disposition: form-data; name="{k}"\r\n'
             f"Content-Type: text/plain; charset=UTF-8\r\n\r\n{v}\r\n".encode() for k, v in fields.items()]
    parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="{file_field}"; filename="{file_name}"\r\n'
                 f"Content-Type: application/octet-stream\r\n\r\n".encode() + file_bytes + b"\r\n")
    return b"".join(parts) + f"--{boundary}--\r\n".encode(), f"multipart/form-data; boundary={boundary}"


class ProxyTest(unittest.TestCase):
    def setUp(self):
        self.fake = FakeTelegram()
        self.folder = tempfile.TemporaryDirectory()
        self.db = os.path.join(self.folder.name, "proxy.sqlite")
        self.start_proxy()

    def tearDown(self):
        self.proxy.stop()
        self.fake.stop()
        self.folder.cleanup()

    def start_proxy(self, upstream=None, both_ask=True):
        """Starts the proxy. By default both bots ask it for messages once, so that it does not hold the updates."""
        self.proxy = proxy.Proxy(self.db, REAL, MADE_UP, upstream or self.fake.url, {"7": "1007"})
        self.proxy.start(("127.0.0.1", 0), ("127.0.0.1", 0))
        self.urls = {bot: f"http://127.0.0.1:{server.server_address[1]}"
                     for bot, server in zip((proxy.OLD, proxy.NEW), self.proxy.servers)}
        if both_ask:
            self.updates(proxy.OLD)
            self.updates(proxy.NEW)

    def restart_proxy(self, both_ask=True):
        self.proxy.stop()
        self.start_proxy(both_ask=both_ask)

    def call(self, bot, method, payload=None, token=None, body=None, content_type="application/json", verb="POST"):
        token = token or (REAL if bot == proxy.OLD else MADE_UP)
        data = body if body is not None else (json.dumps(payload).encode() if payload is not None else None)
        request = urllib.request.Request(f"{self.urls[bot]}/bot{token}/{method}", data=data, method=verb)
        if data is not None:
            request.add_header("Content-Type", content_type)
        try:
            with OPENER.open(request, timeout=20) as response:
                return response.status, response.read()
        except urllib.error.HTTPError as error:
            return error.code, error.read()

    def updates(self, bot, **payload):
        status, body = self.call(bot, "getUpdates", {"timeout": 0, **payload})
        self.assertEqual(200, status)
        return json.loads(body)["result"]

    def ids(self, bot, **payload):
        return [u["update_id"] for u in self.updates(bot, **payload)]

    def long_poll(self, bot, timeout):
        """Starts a getUpdates call in the background. The returned function waits for it and returns its update IDs."""
        result = []
        worker = threading.Thread(target=lambda: result.append(self.ids(bot, timeout=timeout)), daemon=True)
        worker.start()

        def finish(within):
            worker.join(within)
            self.assertFalse(worker.is_alive(), f"the {bot} bot's long poll did not return within {within} seconds")
            return result[0]
        return finish

    def inject(self, *updates):
        self.fake.updates.extend(updates)
        self.fake.wake.set()
        deadline = time.monotonic() + 5
        while self.proxy.store.get("offset:upstream") <= max(u["update_id"] for u in updates):
            self.assertLess(time.monotonic(), deadline, "the proxy did not store the injected updates")
            time.sleep(0.02)

    def calls(self, bot, count):
        """The bot's recorded calls, once there are `count`. The proxy records a call just after it answers it."""
        deadline = time.monotonic() + 5
        while len(rows := self.proxy.store.run(
                "SELECT method, chat_id, update_id, request FROM calls WHERE bot = ? ORDER BY id", (bot,))) < count:
            self.assertLess(time.monotonic(), deadline, f"the proxy did not record {count} calls of the {bot} bot")
            time.sleep(0.02)
        return rows

    def answer(self, bot, chat, text, **fields):
        """Sends one answer and waits until the proxy has recorded it, so that the next answer is linked after it."""
        before = len(self.proxy.store.run("SELECT id FROM calls WHERE bot = ?", (bot,)))
        status, body = self.call(bot, "sendMessage", {"chat_id": chat, "text": text, **fields})
        self.assertEqual(200, status)
        self.calls(bot, before + 1)
        return json.loads(body)["result"]

    # getUpdates

    def test_each_bot_has_its_own_confirmed_offset(self):
        self.inject(message(1, 10, "/due"), message(2, 20, "/renew"))
        self.assertEqual([1, 2], [u["update_id"] for u in self.updates(proxy.OLD)])
        self.assertEqual([], self.updates(proxy.OLD, offset=3))
        self.assertEqual([1, 2], [u["update_id"] for u in self.updates(proxy.NEW)])
        self.assertEqual([2], [u["update_id"] for u in self.updates(proxy.NEW, offset=2)])

    def test_offsets_and_message_ids_survive_a_restart(self):
        self.inject(message(1, 10, "/due"), message(2, 10, "/renew"))
        self.updates(proxy.OLD, offset=3)
        self.updates(proxy.NEW, offset=2)
        first = json.loads(self.call(proxy.NEW, "sendMessage", {"chat_id": 10, "text": "a"})[1])["result"]["message_id"]
        polls_before = len(self.fake.offsets)
        self.restart_proxy()
        self.assertEqual([], self.updates(proxy.OLD))
        self.assertEqual([2], [u["update_id"] for u in self.updates(proxy.NEW)])
        second = json.loads(self.call(proxy.NEW, "sendMessage", {"chat_id": 10, "text": "b"})[1])["result"]["message_id"]
        self.assertEqual(first + 1, second)
        deadline = time.monotonic() + 5
        while len(self.fake.offsets) == polls_before:
            self.assertLess(time.monotonic(), deadline)
            time.sleep(0.02)
        self.assertEqual(3, self.fake.offsets[polls_before], "after a restart the proxy confirms what it stored")

    def test_a_long_poll_returns_as_soon_as_an_update_arrives(self):
        result = {}
        worker = threading.Thread(target=lambda: result.update(updates=self.updates(proxy.OLD, timeout=10)))
        started = time.monotonic()
        worker.start()
        time.sleep(0.3)
        self.inject(message(1, 10, "/due"))
        worker.join(timeout=8)
        self.assertFalse(worker.is_alive(), "the long poll did not return")
        self.assertLess(time.monotonic() - started, 5)
        self.assertEqual([1], [u["update_id"] for u in result["updates"]])

    def test_a_long_poll_without_updates_lasts_its_timeout(self):
        started = time.monotonic()
        self.assertEqual([], self.updates(proxy.OLD, timeout=1))
        self.assertGreater(time.monotonic() - started, 0.9)

    def test_an_announcement_is_stored_but_reaches_neither_bot(self):
        self.inject(message(1, 10, "/sendall Closed tomorrow"), message(2, 10, "/sendall"), message(3, 10, "/due"),
                    message(4, 20, "/sendall@MinioasisBot hello"), message(5, 20, "please /sendall"),
                    message(6, 20, "/sendall Open on Sunday"))
        self.assertEqual(7, self.proxy.store.get("offset:upstream"), "the proxy confirms the last announcement too")
        self.assertEqual([3, 5], [u["update_id"] for u in self.updates(proxy.OLD)])
        self.assertEqual([3, 5], [u["update_id"] for u in self.updates(proxy.NEW)])
        self.assertEqual([3, 5], [u["update_id"] for u in self.updates(proxy.OLD, allowed_updates=["message"])])
        stored = self.proxy.store.run("SELECT update_id, kind FROM updates ORDER BY update_id")
        self.assertEqual([(1, "announcement"), (2, "announcement"), (3, "message"), (4, "announcement"),
                          (5, "message"), (6, "announcement")], stored)

    def test_a_long_poll_does_not_return_for_an_announcement(self):
        self.inject(message(1, 10, "/sendall Closed tomorrow"))
        started = time.monotonic()
        self.assertEqual([], self.updates(proxy.OLD, timeout=1))
        self.assertGreater(time.monotonic() - started, 0.9)

    def test_limit_and_allowed_updates(self):
        edited = {"update_id": 2, "edited_message": message(2, 10, "x")["message"]}
        self.inject(message(1, 10, "/due"), edited, message(3, 30, "/renew"))
        self.assertEqual([1, 3], [u["update_id"] for u in self.updates(
            proxy.NEW, allowed_updates=["message", "callback_query"])])
        self.assertEqual([1], [u["update_id"] for u in self.updates(proxy.OLD, limit=1)])
        self.assertEqual([1, 2, 3], [u["update_id"] for u in self.updates(proxy.OLD)])

    def test_parameters_are_read_from_the_query_string_and_a_form(self):
        self.inject(message(1, 10, "/due"), message(2, 10, "/renew"))
        status, body = self.call(proxy.OLD, "getUpdates?offset=2&timeout=0", verb="GET")
        self.assertEqual([2], [u["update_id"] for u in json.loads(body)["result"]])
        status, body = self.call(proxy.NEW, "getUpdates", body=b"offset=2&timeout=0",
                                 content_type="application/x-www-form-urlencoded")
        self.assertEqual([2], [u["update_id"] for u in json.loads(body)["result"]])

    def test_the_poller_tries_again_after_telegram_fails(self):
        self.fake.fail = True
        time.sleep(0.3)
        self.fake.fail = False
        self.inject(message(1, 10, "/due"))
        self.assertEqual([1], [u["update_id"] for u in self.updates(proxy.OLD)])

    def test_the_poller_tries_again_after_storing_fails(self):
        store, failures = self.proxy.store.add_updates, []

        def fail_once(updates):
            if not failures:
                failures.append(updates[0]["update_id"])
                raise sqlite3.OperationalError("database or disk is full")
            store(updates)

        self.proxy.store.add_updates = fail_once
        with self.assertLogs("proxy", "WARNING") as logs:
            self.inject(message(1, 10, "/due"))
        self.inject(message(2, 10, "/renew"))
        self.assertEqual([1], failures)
        self.assertEqual([1, 2], [u["update_id"] for u in self.updates(proxy.OLD)])
        self.assertNotIn("disk is full", "".join(logs.output))
        self.assertNotIn(REAL, "".join(logs.output))

    def test_a_bots_confirmed_offset_never_goes_down(self):
        self.inject(message(1, 10, "/due"), message(2, 10, "/renew"))
        self.assertEqual([], self.updates(proxy.OLD, offset=3))
        self.inject(message(3, 10, "/reservation"))
        self.assertEqual([3], [u["update_id"] for u in self.updates(proxy.OLD, offset=1)],
                         "telegrambots 4.3.1 asks with offset 1 after each restart")

    # Holding both bots while one of them does not ask for messages

    def test_no_update_is_handed_out_after_a_start_before_both_bots_have_asked(self):
        self.inject(message(1, 10, "/due"), message(2, 20, "/renew"))
        for first, second in ((proxy.OLD, proxy.NEW), (proxy.NEW, proxy.OLD)):
            with self.subTest(first=first):
                self.restart_proxy(both_ask=False)
                self.assertEqual([], self.ids(first))
                self.assertEqual([], self.ids(first), "the bot's own second call does not end the hold")
                self.assertEqual([1, 2], self.ids(second))
                self.assertEqual([1, 2], self.ids(first))

    def test_while_one_bot_is_silent_the_other_receives_nothing_and_later_both_receive_everything_once(self):
        with unittest.mock.patch.object(proxy, "SILENCE_LIMIT_SECONDS", 1):
            for update_id, silent, other in ((1, proxy.NEW, proxy.OLD), (4, proxy.OLD, proxy.NEW)):
                with self.subTest(silent=silent):
                    self.ids(silent, offset=update_id)
                    self.inject(message(update_id, 10, "/due"))
                    self.assertEqual([update_id], self.ids(other), "the silence is still shorter than the limit")
                    time.sleep(1.3)
                    self.inject(message(update_id + 1, 20, "/renew"), message(update_id + 2, 30, "/due"))
                    self.assertEqual([], self.ids(other, offset=update_id + 1))
                    self.assertEqual([], self.ids(other, timeout=1))
                    self.assertEqual(200, self.call(other, "sendMessage", {"chat_id": 10, "text": "x"})[0])
                    self.assertEqual([update_id, update_id + 1, update_id + 2], self.ids(silent))
                    self.assertEqual([update_id + 1, update_id + 2], self.ids(other), "the confirmed update is not repeated")
                    for bot in (silent, other):
                        self.assertEqual([], self.ids(bot, offset=update_id + 3))
        self.assertEqual(1, len(self.fake.calls), "the old bot's answer is forwarded also while the updates are held")

    def test_a_waiting_bot_receives_nothing_once_the_other_bot_has_become_silent(self):
        with unittest.mock.patch.object(proxy, "SILENCE_LIMIT_SECONDS", 1):
            self.ids(proxy.NEW)
            finish = self.long_poll(proxy.OLD, timeout=3)
            time.sleep(1.3)
            self.inject(message(1, 10, "/due"))
            self.assertEqual([], finish(within=8))

    def test_a_bot_with_an_open_long_poll_is_not_silent(self):
        with unittest.mock.patch.object(proxy, "SILENCE_LIMIT_SECONDS", 1):
            finish_old, finish_new = self.long_poll(proxy.OLD, timeout=10), self.long_poll(proxy.NEW, timeout=10)
            time.sleep(1.3)
            self.inject(message(1, 10, "/due"))
            self.assertEqual(([1], [1]), (finish_old(within=5), finish_new(within=5)))

    def test_a_held_long_poll_returns_as_soon_as_the_other_bot_asks(self):
        self.restart_proxy(both_ask=False)
        self.inject(message(1, 10, "/due"))
        finish = self.long_poll(proxy.OLD, timeout=15)
        time.sleep(0.3)
        self.assertEqual([1], self.ids(proxy.NEW))
        self.assertEqual([1], finish(within=5))

    def test_the_log_names_the_silent_bot_once_for_each_hold(self):
        with unittest.mock.patch.object(proxy, "SILENCE_LIMIT_SECONDS", 1), self.assertLogs("proxy", "INFO") as logs:
            self.ids(proxy.OLD)
            self.ids(proxy.NEW)
            finish = self.long_poll(proxy.OLD, timeout=5)
            time.sleep(1.3)
            self.inject(message(1, 10, "/due private words"))
            self.assertEqual([1], self.ids(proxy.NEW))
            finish(within=8)
        warnings = [record.getMessage() for record in logs.records if record.levelname == "WARNING"]
        self.assertEqual(1, len(warnings), warnings)
        self.assertIn("new bot", warnings[0])
        self.assertNotIn("old bot", warnings[0])
        for secret in (REAL, MADE_UP, "private words"):
            self.assertNotIn(secret, "".join(logs.output))

    # The old bot's calls

    def test_old_calls_are_forwarded_unchanged(self):
        payload = {"chat_id": 10, "text": "*Due*", "parse_mode": "Markdown"}
        status, body = self.call(proxy.OLD, "sendMessage", payload)
        self.assertEqual((200, SENT[1]), (status, body))
        self.assertEqual([("POST", f"/bot{REAL}/sendMessage", "application/json", json.dumps(payload).encode())],
                         self.fake.calls)
        self.assertEqual([("sendMessage", 10)], [row[:2] for row in self.calls(proxy.OLD, 1)])

    def test_a_multipart_upload_is_forwarded_byte_for_byte_also_when_chunked(self):
        photo = bytes(range(256)) * 40 + b"\r\n--b0und"
        body, content_type = multipart({"chat_id": "10", "caption": "*Title*", "parse_mode": "Markdown"}, "c.jpg", photo)
        connection = http.client.HTTPConnection(self.urls[proxy.OLD].removeprefix("http://"), timeout=10)
        connection.request("POST", f"/bot{REAL}/sendPhoto", body=iter([body[:100], body[100:]]),
                           headers={"Content-Type": content_type}, encode_chunked=True)
        response = connection.getresponse()
        self.assertEqual((200, SENT[1]), (response.status, response.read()))
        connection.close()
        self.assertEqual([("POST", f"/bot{REAL}/sendPhoto", content_type, body)], self.fake.calls)
        recorded = json.loads(self.calls(proxy.OLD, 1)[0][3])
        self.assertEqual({"file": "c.jpg", "bytes": len(photo)}, recorded["photo"])
        self.assertEqual("*Title*", recorded["caption"])

    def test_a_telegram_refusal_reaches_the_old_bot_unchanged(self):
        self.fake.response = (400, b'{"ok":false,"error_code":400,"description":"Bad Request: chat not found"}',
                              "application/json")
        self.assertEqual((400, self.fake.response[1]), self.call(proxy.OLD, "sendMessage", {"chat_id": 1, "text": "x"}))

    def test_a_file_download_is_forwarded(self):
        self.fake.response = (200, b"\x89PNG bytes", "image/png")
        request = urllib.request.Request(f"{self.urls[proxy.OLD]}/file/bot{REAL}/photos/file_1.png")
        with OPENER.open(request, timeout=10) as response:
            self.assertEqual(b"\x89PNG bytes", response.read())
        self.assertEqual(("GET", f"/file/bot{REAL}/photos/file_1.png"), self.fake.calls[0][:2])

    def test_when_telegram_cannot_be_reached_the_old_bot_gets_telegrams_error_shape(self):
        self.proxy.stop()
        closed = socket.socket()
        closed.bind(("127.0.0.1", 0))
        self.start_proxy(upstream=f"http://127.0.0.1:{closed.getsockname()[1]}")
        closed.close()
        status, body = self.call(proxy.OLD, "sendMessage", {"chat_id": 1, "text": "x"})
        self.assertEqual(502, status)
        self.assertEqual({"ok": False, "error_code": 502, "description": "Bad Gateway"}, json.loads(body))

    # The new bot's calls

    def test_new_calls_get_made_up_results_and_never_reach_telegram(self):
        keyboard = {"inline_keyboard": [[{"text": "1", "callback_data": "title:1007"}]]}
        sent = json.loads(self.call(proxy.NEW, "sendMessage", {
            "chat_id": 10, "text": "<b>A</b>", "parse_mode": "Html", "reply_markup": keyboard})[1])["result"]
        self.assertEqual({"id": 10, "type": "private"}, sent["chat"])
        self.assertEqual(("<b>A</b>", keyboard), (sent["text"], sent["reply_markup"]))
        edited = json.loads(self.call(proxy.NEW, "editMessageText", {
            "chat_id": 10, "message_id": sent["message_id"], "text": "page 2"})[1])["result"]
        self.assertEqual((sent["message_id"], "page 2"), (edited["message_id"], edited["text"]))
        body, content_type = multipart({"chat_id": "10", "photo": "attach://0", "caption": "<b>T</b>"}, "cover.webp",
                                       b"webp" * 100, file_field="0")
        photo = json.loads(self.call(proxy.NEW, "sendPhoto", body=body, content_type=content_type)[1])["result"]
        self.assertEqual("<b>T</b>", photo["caption"])
        self.assertNotEqual(sent["message_id"], photo["message_id"])
        self.assertEqual((200, b'{"ok": true, "result": true}'),
                         self.call(proxy.NEW, "answerCallbackQuery", {"callback_query_id": "q1"}))
        self.assertTrue(json.loads(self.call(proxy.NEW, "getMe")[1])["result"]["is_bot"])
        self.assertEqual([], self.fake.calls)
        recorded = json.loads(self.calls(proxy.NEW, 5)[2][3])
        self.assertEqual({"file": "cover.webp", "bytes": 400}, recorded["0"])

    def test_each_endpoint_accepts_only_its_own_token(self):
        for bot, token in ((proxy.OLD, MADE_UP), (proxy.NEW, REAL), (proxy.NEW, "333:other")):
            status, body = self.call(bot, "sendMessage", {"chat_id": 1, "text": "x"}, token=token)
            self.assertEqual((401, {"ok": False, "error_code": 401, "description": "Unauthorized"}),
                             (status, json.loads(body)))
        self.assertEqual([], self.fake.calls)

    def test_a_wrong_token_is_refused_before_the_body_is_read(self):
        for bot, token in ((proxy.OLD, MADE_UP), (proxy.NEW, REAL)):
            port = self.proxy.servers[0 if bot == proxy.OLD else 1].server_address[1]
            with socket.create_connection(("127.0.0.1", port), timeout=3) as connection:
                connection.sendall(f"POST /bot{token}/sendMessage HTTP/1.1\r\nContent-Length: 1000\r\n\r\n".encode())
                self.assertTrue(connection.recv(100).startswith(b"HTTP/1.1 401"), bot)

    # Translation for the new bot

    def test_button_data_translation(self):
        titles = {"7": "1007"}
        for old, new in (("/p^g^^g?>--1--little prince", "page:2"), ("/p^g^^g?<--0--a--b", "page:1"),
                         ("/paging?>--3--Penguin", "page:4"), ("/biblioinfo.7", "title:1007"),
                         ("/r^s^rv^?7", "reserve:1007"), ("/biblioinfo.8", None), ("/r^s^rv^?8", None),
                         ("/p^g^^g?broken", None), ("something", None)):
            self.assertEqual(new, proxy.translate_data(old, titles), old)

    def test_the_new_bot_receives_translated_presses_and_the_old_bot_the_originals(self):
        search = {"inline_keyboard": [[{"text": "1", "callback_data": "title:1007"}], [{"text": ">", "callback_data": "page:2"}]]}
        search_id = json.loads(self.call(proxy.NEW, "sendMessage", {
            "chat_id": 10, "text": "results", "reply_markup": search})[1])["result"]["message_id"]
        self.call(proxy.NEW, "sendMessage", {"chat_id": 10, "text": "title", "reply_markup": {
            "inline_keyboard": [[{"text": "Reserve this book", "callback_data": "reserve:1007"}]]}})
        self.inject(press(1, 10, "/p^g^^g?>--1--prince"), press(2, 10, "/biblioinfo.99"), press(3, 20, "/biblioinfo.7"))
        old = self.updates(proxy.OLD)
        self.assertEqual(["/p^g^^g?>--1--prince", "/biblioinfo.99", "/biblioinfo.7"],
                         [u["callback_query"]["data"] for u in old])
        self.assertEqual([900, 900, 900], [u["callback_query"]["message"]["message_id"] for u in old])
        new = self.updates(proxy.NEW) + self.updates(proxy.NEW, offset=2)
        self.assertEqual(["page:2", "/biblioinfo.99", "title:1007"], [u["callback_query"]["data"] for u in new])
        self.assertEqual([search_id, search_id, 900], [u["callback_query"]["message"]["message_id"] for u in new],
                         "a press is moved to the new bot's last search message in that chat")
        self.assertEqual([("page:2", "mapped"), ("/biblioinfo.99", "not mapped"), ("title:1007", "mapped")],
                         self.proxy.store.run("SELECT data, note FROM deliveries WHERE bot = 'new' ORDER BY update_id"))

    def test_the_new_bot_reads_a_press_only_after_it_answered_the_chats_earlier_update(self):
        self.inject(message(1, 10, "/search prince"), press(2, 10, "/p^g^^g?>--0--prince"), message(3, 20, "/due"))
        self.assertEqual([1, 2, 3], [u["update_id"] for u in self.updates(proxy.OLD)])
        self.assertEqual([1], [u["update_id"] for u in self.updates(proxy.NEW)])
        search = {"inline_keyboard": [[{"text": "1", "callback_data": "title:1007"}]]}
        search_id = self.answer(proxy.NEW, 10, "results", reply_markup=search)["message_id"]
        new = self.updates(proxy.NEW, offset=2)
        self.assertEqual([2, 3], [u["update_id"] for u in new])
        self.assertEqual(("page:1", search_id), (new[0]["callback_query"]["data"],
                                                 new[0]["callback_query"]["message"]["message_id"]))

    def test_the_title_file_is_read_with_its_header(self):
        path = os.path.join(self.folder.name, "titles.csv")
        with open(path, "w", encoding="utf-8") as file:
            file.write("old_id,koha_id\n7,1007\n 8 , 1008 \n")
        self.assertEqual({"7": "1007", "8": "1008"}, proxy.load_titles(path))
        self.assertEqual({}, proxy.load_titles(os.path.join(self.folder.name, "missing.csv")))

    # Reliability

    def test_the_old_path_works_while_the_new_side_stalls_and_fails(self):
        stalled = socket.create_connection(("127.0.0.1", self.proxy.servers[1].server_address[1]), timeout=5)
        stalled.sendall(f"POST /bot{MADE_UP}/sendMessage HTTP/1.1\r\nContent-Length: 1000\r\n\r\n{{".encode())
        waiting = threading.Thread(target=lambda: self.updates(proxy.NEW, timeout=10), daemon=True)
        waiting.start()
        self.assertEqual(500, self.call(proxy.NEW, "sendMessage", body=b"{not json")[0])
        started = time.monotonic()
        self.inject(message(1, 10, "/due"))
        self.assertEqual([1], [u["update_id"] for u in self.updates(proxy.OLD)])
        self.assertEqual(200, self.call(proxy.OLD, "sendMessage", {"chat_id": 10, "text": "x"})[0])
        self.assertLess(time.monotonic() - started, 3)
        stalled.close()

    # Linking and the report

    def test_answers_are_linked_to_their_update_and_the_report_puts_them_side_by_side(self):
        self.inject(message(1, 10, "/search <b>prince</b>"), press(2, 10, "/biblioinfo.99"))
        self.updates(proxy.OLD)
        self.updates(proxy.NEW)
        self.updates(proxy.NEW, offset=2)
        self.answer(proxy.OLD, 10, "old search answer")
        self.answer(proxy.OLD, 10, "old answer")
        self.answer(proxy.NEW, 10, "new answer")
        self.answer(proxy.NEW, 30, "new reminder")
        self.proxy.store.run("UPDATE deliveries SET delivered_at = delivered_at - 61 WHERE bot = 'old'")
        self.answer(proxy.OLD, 10, "old reminder")
        self.assertEqual([("sendMessage", 10, 1), ("sendMessage", 10, 2), ("sendMessage", 10, None)],
                         [row[:3] for row in self.calls(proxy.OLD, 3)])
        self.assertEqual([("sendMessage", 10, 2), ("sendMessage", 30, None)],
                         [row[:3] for row in self.calls(proxy.NEW, 2)])

        zone = zoneinfo.ZoneInfo("UTC")
        page = report.build_report(self.db, datetime.datetime.now(zone).date(), zone)
        self.assertIn("/search &lt;b&gt;prince&lt;/b&gt;", page)
        self.assertNotIn("<b>prince", page)
        press_row = page[page.index("/biblioinfo.99"):]
        self.assertIn("not mapped", press_row[:press_row.index("</tr>")])
        self.assertLess(press_row.index("old answer"), press_row.index("new answer"))
        self.assertLess(press_row.index("new answer"), press_row.index("Unprompted"))
        self.assertLess(press_row.index("Unprompted"), press_row.index("old reminder"))
        self.assertIn("<h2>Chat 30</h2>", page)
        self.assertIn("new reminder", page[page.index("<h2>Chat 30</h2>"):])
        yesterday = report.build_report(self.db, datetime.datetime.now(zone).date() - datetime.timedelta(days=1), zone)
        self.assertNotIn("old answer", yesterday)

    def test_the_report_shows_an_announcement_that_neither_bot_received(self):
        self.inject(message(1, 10, "/sendall Closed <i>tomorrow</i>"), message(2, 10, "/due"))
        self.updates(proxy.OLD)
        self.answer(proxy.OLD, 10, "old due answer")
        zone = zoneinfo.ZoneInfo("UTC")
        page = report.build_report(self.db, datetime.datetime.now(zone).date(), zone)
        self.assertIn("/sendall messages given to neither bot: 1.", page)
        row = page[page.index("/sendall Closed &lt;i&gt;tomorrow&lt;/i&gt;"):]
        row = row[:row.index("</tr>")]
        self.assertEqual(2, row.count("/sendall: not given to this bot"))
        self.assertNotIn("old due answer", row)
        self.assertIn("old due answer", page[page.index("/due"):])

    def test_each_answer_is_linked_to_the_earliest_unanswered_update_of_the_chats_last_batch(self):
        self.inject(message(1, 10, "hello"))
        self.updates(proxy.OLD)
        self.inject(message(2, 10, "/due"), message(3, 10, "/renew"))
        self.updates(proxy.OLD, offset=2)
        for text in ("due list", "renew list", "renew result"):
            self.answer(proxy.OLD, 10, text)
        self.assertEqual([2, 3, 3], [row[2] for row in self.calls(proxy.OLD, 3)],
                         "the old bot ignores 'hello', so no answer is linked to it")

    def test_the_report_file_is_readable_only_by_its_owner(self):
        path = os.path.join(self.folder.name, "report.html")
        with open(path, "w") as file:
            file.write("an older report")
        os.chmod(path, 0o644)
        arguments = ["report.py", datetime.date.today().isoformat(), "--db", self.db, "--output", path]
        with unittest.mock.patch.object(sys, "argv", arguments):
            report.main()
        self.assertEqual(0o600, stat.S_IMODE(os.stat(path).st_mode))
        with open(path, encoding="utf-8") as file:
            self.assertIn("Bot comparison", file.read())
