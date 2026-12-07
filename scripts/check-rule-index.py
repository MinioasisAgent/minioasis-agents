#!/usr/bin/env python3
# Access: Level 2
# Last Updated: 2026-12-07
"""Checks that the coding rules in docs/best-practices/ are complete and consistently indexed.

Rule files (<PREFIX>-<NNN>.md):
- the title is the file's own ID: "# AR-001";
- the file has a non-empty "Rule summary" field and a non-empty "When to use it" field;
- no ID appears twice anywhere.
Topic indexes (INDEX.md in every folder that holds rule files):
- every rule file has exactly one row in its folder's index;
- the row's summary and "when to use it" are exactly those in the rule file;
- every row links to <ID>.md, and that file exists in the same folder.
Master index (MASTER-INDEX.md):
- it links to every topic index, and every link in it exists.
Prints each problem and exits 1 if there is any. Usage: python3 scripts/check-rule-index.py
"""
import pathlib
import re
import sys

root = pathlib.Path(__file__).resolve().parent.parent / "docs" / "best-practices"
repo = root.parent.parent
rule_name = re.compile(r"^([A-Z]{2}-\d{3})\.md$")
title = re.compile(r"^# (\S+)\s*$", re.M)
summary_field = re.compile(r"^- \*\*Rule summary:\*\* (.+?)\s*$", re.M)
when_field = re.compile(r"^- \*\*When to use it:\*\* (.+?)\s*$", re.M)
row = re.compile(r"^\| \[`([A-Z]{2}-\d{3})`\]\(([^)]+)\) \| (.+?) \| (.+?) \|\s*$", re.M)
problems = []
seen = {}

folders = sorted({p.parent for p in root.rglob("*.md") if rule_name.match(p.name)})
if not folders:
    problems.append(f"{root.relative_to(repo)}: no rule files found")

for folder in folders:
    rel = folder.relative_to(repo)
    index_file = folder / "INDEX.md"
    if not index_file.exists():
        problems.append(f"{rel}: the folder has no INDEX.md")
        continue
    rows = {}
    for rid, link, summary, when in row.findall(index_file.read_text(encoding="utf-8")):
        if rid in rows:
            problems.append(f"{rel}/INDEX.md: {rid} is listed twice")
        rows[rid] = (summary, when)
        if link != f"{rid}.md":
            problems.append(f"{rel}/INDEX.md: {rid} links to {link}, not {rid}.md")
        if not (folder / f"{rid}.md").exists():
            problems.append(f"{rel}/INDEX.md: {rid} is listed, but {rid}.md does not exist in this folder")

    for path in sorted(folder.glob("*.md")):
        match = rule_name.match(path.name)
        if not match:
            continue
        rid = match.group(1)
        if rid in seen:
            problems.append(f"{rel}/{path.name}: {rid} also exists in {seen[rid]}")
        seen[rid] = rel
        text = path.read_text(encoding="utf-8")
        heading = title.search(text)
        if not heading or heading.group(1) != rid:
            problems.append(f"{rel}/{path.name}: the title must be '# {rid}'")
        fields = {}
        for name, pattern in (("Rule summary", summary_field), ("When to use it", when_field)):
            found = pattern.findall(text)
            if len(found) != 1:
                problems.append(f"{rel}/{path.name}: needs exactly one '{name}' field, found {len(found)}")
            else:
                fields[name] = found[0]
        if rid not in rows:
            problems.append(f"{rel}/INDEX.md: {rid} is missing from the index")
            continue
        for name, indexed in zip(("Rule summary", "When to use it"), rows[rid]):
            if name in fields and fields[name] != indexed:
                problems.append(
                    f"{rel}/INDEX.md: the '{name}' of {rid} differs from its file\n"
                    f"    index: {indexed}\n    file:  {fields[name]}")

master = root / "MASTER-INDEX.md"
if not master.exists():
    problems.append("docs/best-practices/MASTER-INDEX.md does not exist")
else:
    links = re.findall(r"\]\(([^)]+\.md)\)", master.read_text(encoding="utf-8"))
    for link in links:
        if not (root / link).exists():
            problems.append(f"docs/best-practices/MASTER-INDEX.md: {link} does not exist")
    linked = {(root / link).resolve() for link in links}
    for folder in folders:
        if (folder / "INDEX.md").resolve() not in linked:
            problems.append(
                f"docs/best-practices/MASTER-INDEX.md: does not link to {folder.relative_to(root)}/INDEX.md")

for problem in problems:
    print(problem)
print(f"{len(seen)} rules in {len(folders)} topics checked; {len(problems)} problem(s).")
sys.exit(1 if problems else 0)
