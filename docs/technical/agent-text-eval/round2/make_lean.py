#!/usr/bin/env python3
"""Build condition L from condition F: production/KNOWN_ISSUES.md becomes an index
(each entry keeps its heading and a one-line status) and every entry moves verbatim
to production/KNOWN_ISSUES_LOG.md. Same information, different layout.
usage: make_lean.py REPO_ROOT"""
import re
import sys
from pathlib import Path

root = Path(sys.argv[1])
src = root / "production/KNOWN_ISSUES.md"
text = src.read_text(encoding="utf-8")
parts = re.split(r"(?m)^(?=## )", text)
head, entries = (parts[0], parts[1:]) if not parts[0].startswith("## ") else ("", parts)

LINK = re.compile(r"\[([^\]]*)\]\([^)]*\)")


def status_line(body: str) -> str:
    for line in body.splitlines()[1:]:
        if line.startswith("- "):
            s = LINK.sub(r"\1", line[2:]).replace("`", "")
            s = re.sub(r"^(类型与状态|类型/状态|现状)[。：:]\s*", "", s)
            return s if len(s) <= 160 else s[:157].rstrip() + "…"
    return ""


index = [head.rstrip() + "\n\n" if head.strip() else "",
         "每条只写现状一句；证据、历史和后续细节在 [KNOWN_ISSUES_LOG.md](KNOWN_ISSUES_LOG.md) 同名小节。\n\n"]
for e in entries:
    heading = e.splitlines()[0]
    index.append(f"{heading}\n\n- {status_line(e)}\n\n")
src.write_text("".join(index).rstrip() + "\n", encoding="utf-8")
log = "# KNOWN_ISSUES 详情\n\n[KNOWN_ISSUES.md](KNOWN_ISSUES.md) 各条的证据与历史，按原文保存。\n\n" + "".join(entries)
(root / "production/KNOWN_ISSUES_LOG.md").write_text(log.rstrip() + "\n", encoding="utf-8")
print(len(text.encode()), "->", len("".join(index).encode()), "bytes in KNOWN_ISSUES.md")
