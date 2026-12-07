#!/usr/bin/env python3
# Access: Level 2
# Last Updated: 2026-12-07
"""Checks that the rule indexes in docs/best-practices/ match the rule files.

For every folder that holds rule files (<PREFIX>-<NNN>.md):
- the folder has a README.md index;
- every rule file starts its title with its own ID: "# AR-001 <summary>";
- every rule file has exactly one row in its folder's index, and the row's summary is
  exactly the summary in the rule file's title;
- every index row names a rule file that exists;
- no ID appears twice anywhere.
Also checks that every folder that docs/best-practices/README.md links to exists.
Prints each problem and exits 1 if there is any. Usage: python3 scripts/check-rule-index.py
"""
import pathlib
import re
import sys

root = pathlib.Path(__file__).resolve().parent.parent / "docs" / "best-practices"
rule_name = re.compile(r"^([A-Z]{2}-\d{3})\.md$")
title = re.compile(r"^# ([A-Z]{2}-\d{3}) (.+?)\s*$", re.M)
row = re.compile(r"^\| \[`([A-Z]{2}-\d{3})`\]\(([^)]+)\) \| (.+?) \|\s*$", re.M)
problems = []
seen = {}

folders = sorted({p.parent for p in root.rglob("*.md") if rule_name.match(p.name)})
if not folders:
    problems.append(f"{root}: no rule files found")

for folder in folders:
    rel = folder.relative_to(root.parent.parent)
    index_file = folder / "README.md"
    if not index_file.exists():
        problems.append(f"{rel}: the folder has no README.md index")
        continue
    rows = {}
    for rid, link, summary in row.findall(index_file.read_text(encoding="utf-8")):
        if rid in rows:
            problems.append(f"{rel}/README.md: {rid} is listed twice")
        rows[rid] = (link, summary)
        if link != f"{rid}.md":
            problems.append(f"{rel}/README.md: {rid} links to {link}, not {rid}.md")
        if not (folder / link).exists():
            problems.append(f"{rel}/README.md: {rid} is listed, but {link} does not exist")

    for path in sorted(folder.glob("*.md")):
        match = rule_name.match(path.name)
        if not match:
            continue
        rid = match.group(1)
        if rid in seen:
            problems.append(f"{rel}/{path.name}: {rid} also exists in {seen[rid]}")
        seen[rid] = rel
        heading = title.search(path.read_text(encoding="utf-8"))
        if not heading or heading.group(1) != rid:
            problems.append(f"{rel}/{path.name}: the title must start with '# {rid} '")
            continue
        summary = heading.group(2)
        if rid not in rows:
            problems.append(f"{rel}/README.md: {rid} is missing from the index")
        elif rows[rid][1] != summary:
            problems.append(
                f"{rel}/README.md: the summary of {rid} differs from its file\n"
                f"    index: {rows[rid][1]}\n    file:  {summary}")

for link in re.findall(r"\]\(([^)]+/README\.md)\)", (root / "README.md").read_text(encoding="utf-8")):
    if not (root / link).exists():
        problems.append(f"docs/best-practices/README.md: {link} does not exist")

for problem in problems:
    print(problem)
print(f"{len(seen)} rules in {len(folders)} folders checked; {len(problems)} problem(s).")
sys.exit(1 if problems else 0)
