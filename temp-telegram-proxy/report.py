"""Writes the side-by-side HTML report of one day of the UAT week (see README.md).

Usage: python report.py 2027-01-06 [--time-zone Region/City] [--db /data/proxy.sqlite] [--output report.html]
"""

import argparse
import contextlib
import datetime
import html
import json
import os
import sqlite3
import sys
import zoneinfo

ANNOUNCEMENT_KIND = "announcement"  # as in proxy.py: a /sendall message, which the proxy gives to neither bot

STYLE = """
body { font-family: sans-serif; margin: 2em; }
table { border-collapse: collapse; width: 100%; margin-bottom: 2em; }
th, td { border: 1px solid #bbb; padding: 0.4em; vertical-align: top; text-align: left; }
th { background: #eee; }
td.time { white-space: nowrap; width: 5em; }
td.patron { width: 20%; }
td.bot { width: 37%; }
pre { white-space: pre-wrap; margin: 0.2em 0; font-family: inherit; }
.meta { color: #666; font-size: 0.85em; }
.button { display: inline-block; border: 1px solid #999; border-radius: 3px; padding: 0 0.3em; margin: 0.1em;
          font-size: 0.85em; }
.warning { color: #b00; font-weight: bold; }
"""


def build_report(db_path, day, zone):
    start = datetime.datetime.combine(day, datetime.time(), zone).timestamp()
    end = datetime.datetime.combine(day + datetime.timedelta(days=1), datetime.time(), zone).timestamp()
    with contextlib.closing(sqlite3.connect(f"file:{db_path}?mode=ro", uri=True)) as db:
        return render(db, day, zone, start, end)


def render(db, day, zone, start, end):
    updates = db.execute("SELECT update_id, received_at, chat_id, raw, kind FROM updates"
                         " WHERE received_at >= ? AND received_at < ? ORDER BY update_id", (start, end)).fetchall()
    ids = [row[0] for row in updates]
    translated = {row[0]: row[1:] for row in db.execute(
        f"SELECT update_id, data, note FROM deliveries WHERE bot = 'new' AND update_id IN ({','.join('?' * len(ids))})",
        ids)}
    answers = {}
    for row in db.execute(f"SELECT bot, update_id, method, request, status, response, at FROM calls"
                          f" WHERE update_id IN ({','.join('?' * len(ids))}) ORDER BY id", ids):
        answers.setdefault((row[0], row[1]), []).append(row[2:])
    unprompted = {}
    for row in db.execute("SELECT bot, chat_id, method, request, status, response, at FROM calls WHERE update_id IS NULL"
                          " AND chat_id IS NOT NULL AND at >= ? AND at < ? ORDER BY id", (start, end)):
        unprompted.setdefault((row[0], row[1]), []).append(row[2:])

    def clock(timestamp):
        return datetime.datetime.fromtimestamp(timestamp, zone).strftime("%H:%M:%S")

    def calls(rows):
        return "".join(render_call(clock(row[4]), *row[:4]) for row in rows or []) or '<span class="meta">nothing</span>'

    chats = sorted({row[2] for row in updates if row[2] is not None} | {chat for _, chat in unprompted})
    not_mapped = sum(1 for data, note in translated.values() if note == "not mapped")
    announcements = sum(1 for row in updates if row[4] == ANNOUNCEMENT_KIND)
    parts = [f"<!DOCTYPE html><html><head><meta charset='utf-8'><title>Bot comparison {day}</title>"
             f"<style>{STYLE}</style></head><body><h1>Bot comparison, {day} ({html.escape(str(zone))})</h1>",
             f"<p>{len(updates)} messages and button presses from {len(chats)} chats. "
             f"Button presses that could not be mapped for the new bot: {not_mapped}. "
             f"/sendall messages given to neither bot: {announcements}.</p>"]
    for chat in chats:
        parts.append(f"<h2>Chat {chat}</h2><table><tr><th>Time</th><th>Patron</th><th>Old bot</th><th>New bot</th></tr>")
        for update_id, received_at, chat_id, raw, kind in updates:
            if chat_id == chat:
                patron = render_update(json.loads(raw), *translated.get(update_id, (None, None)))
                if kind == ANNOUNCEMENT_KIND:
                    old = new = "<span class='warning'>/sendall: not given to this bot</span>"
                else:
                    old, new = calls(answers.get(("old", update_id))), calls(answers.get(("new", update_id)))
                parts.append(f"<tr><td class='time'>{clock(received_at)}</td><td class='patron'>{patron}</td>"
                             f"<td class='bot'>{old}</td><td class='bot'>{new}</td></tr>")
        old, new = unprompted.get(("old", chat)), unprompted.get(("new", chat))
        if old or new:
            parts.append(f"<tr><td class='time'></td><td class='patron'><b>Unprompted messages</b> (reminders)</td>"
                         f"<td class='bot'>{calls(old)}</td><td class='bot'>{calls(new)}</td></tr>")
        parts.append("</table>")
    parts.append("</body></html>")
    return "\n".join(parts)


def render_update(update, new_data, note):
    """What the patron sent, and for a button press, what the new bot received instead."""
    if query := update.get("callback_query"):
        text = f"Button: <code>{html.escape(query.get('data', ''))}</code>"
        if note == "not mapped":
            return text + "<br><span class='warning'>not mapped: the new bot received it unchanged</span>"
        if new_data is not None:
            return text + f"<br><span class='meta'>New bot received: <code>{html.escape(new_data)}</code></span>"
        return text + "<br><span class='meta'>not yet delivered to the new bot</span>"
    item = update.get("message") or {}
    if "text" in item:
        return f"<pre>{html.escape(item['text'])}</pre>"
    kind = next((key for key in update if key != "update_id"), "update")
    return f"<span class='meta'>({html.escape(kind)} without text)</span>"


def render_call(clock, method, request, status, response):
    params = json.loads(request or "{}")
    lines = [f"<div><span class='meta'>{clock} {html.escape(method)}</span>"]
    if method.lower() == "editmessagetext":
        lines.append("<span class='meta'> (edits an earlier message)</span>")
    if "photo" in params:  # the file is the photo field itself, or a part that the field names as attach://<part>
        size = sum(v.get("bytes", 0) for v in params.values() if isinstance(v, dict) and "file" in v)
        lines.append(f"<span class='meta'> (photo, {size} bytes)</span>")
    text = params.get("text", params.get("caption"))
    if text is not None:
        lines.append(f"<pre>{html.escape(str(text))}</pre>")
    markup = params.get("reply_markup")
    for row in markup.get("inline_keyboard", []) if isinstance(markup, dict) else []:
        lines.append("<div>" + "".join(f"<span class='button' title='{html.escape(str(b.get('callback_data', '')))}'>"
                                       f"{html.escape(str(b.get('text', '')))}</span>" for b in row) + "</div>")
    if status != 200:
        try:
            description = json.loads(response).get("description", "")
        except (TypeError, ValueError):
            description = ""
        lines.append(f"<div class='warning'>Telegram answered {status}: {html.escape(str(description))}</div>")
    return "".join(lines) + "</div>"


def main():
    parser = argparse.ArgumentParser(description="Write the side-by-side report of one day.")
    parser.add_argument("day", type=datetime.date.fromisoformat, help="the day, such as 2027-01-06")
    parser.add_argument("--time-zone", default=os.environ.get("PROXY_TIME_ZONE", "UTC"))
    parser.add_argument("--db", default=os.environ.get("PROXY_DB_PATH", "/data/proxy.sqlite"))
    parser.add_argument("--output", help="the HTML file to write; the default is standard output")
    args = parser.parse_args()
    page = build_report(args.db, args.day, zoneinfo.ZoneInfo(args.time_zone))
    if args.output:
        # The report holds patron messages: only its owner may read it, also when the file already exists.
        descriptor = os.open(args.output, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
        os.fchmod(descriptor, 0o600)
        with open(descriptor, "w", encoding="utf-8") as file:
            file.write(page)
    else:
        sys.stdout.write(page)


if __name__ == "__main__":
    main()
