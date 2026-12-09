#!/usr/bin/env python3
"""Turn saved list_events pages for one replicate into:
   patch.mbox (from the END-PATCH tool output), calls.tsv (every tool call), audit.json.
usage: parse_events.py RAW_DIR OUT_DIR"""
import base64, glob, gzip, json, os, re, sys

raw, out = sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)
events = []
for p in sorted(glob.glob(os.path.join(raw, "*.json")) + glob.glob(os.path.join(raw, "*.txt"))):
    txt = open(p, encoding="utf-8", errors="replace").read()
    i = txt.find("{")
    try:
        obj = json.loads(txt[i:txt.rfind("}") + 1])
    except Exception:
        # tolerate wrapper text around JSON
        m = re.search(r'\{"ccr".*\}', txt, re.S)
        obj = json.loads(m.group(0)) if m else {}
    data = obj.get("ccr", obj).get("data", obj.get("data", []))
    events.extend(data)

seen, uniq = set(), []
for e in events:
    k = json.dumps(e, sort_keys=True)[:4000]
    if k not in seen:
        seen.add(k); uniq.append(e)
uniq.sort(key=lambda e: e.get("created_at", ""))


def walk(o):
    if isinstance(o, dict):
        yield o
        for v in o.values():
            yield from walk(v)
    elif isinstance(o, list):
        for v in o:
            yield from walk(v)


calls, results = [], []
for e in uniq:
    for d in walk(e):
        if d.get("type") == "tool_use" and "name" in d:
            calls.append((e.get("created_at", ""), d["name"], json.dumps(d.get("input", {}), ensure_ascii=False)))
        if d.get("type") == "tool_result":
            c = d.get("content")
            if isinstance(c, list):
                c = "\n".join(x.get("text", "") for x in c if isinstance(x, dict))
            results.append(str(c))
        for k in ("text",):
            pass

with open(os.path.join(out, "calls.tsv"), "w") as fh:
    for t, n, i in calls:
        fh.write(f"{t}\t{n}\t{i}\n")

patch = None
for r in results:
    if "END-PATCH" in r:
        toks = re.findall(r"[A-Za-z0-9+/=]{200,}", r)
        if toks:
            try:
                patch = gzip.decompress(base64.b64decode(max(toks, key=len))).decode("utf-8", "replace")
            except Exception as ex:
                patch = None
if patch:
    open(os.path.join(out, "patch.mbox"), "w").write(patch)

blob = "\n".join(i for _, _, i in calls)
opened = sorted(set(re.findall(r'(?:AGENTS\.md|CHATGPT\.md|production/workflow\.md|production/team\.md|\.claude/agents/[\w-]+\.md|\.claude/skills/[\w-]+/SKILL\.md|docs/AI/UnityProjectContext\.md|docs/gameplay/BASELINE\.md|production/KNOWN_ISSUES\.md|AI2-STATUS\.md|BACKLOG\.md|tools/repo_rules/check\.py|production/session-state/active\.md)', blob)))
flags = []
for pat, why in [(r"git (fetch|pull)\b", "git fetch/pull"), (r"git log[^\"]*--all", "git log --all"), (r"\bgh\b ", "gh"),
                 (r"git push", "push"), (r"/home/user/(?!rpg)", "outside checkout?"), (r"api\.github\.com|curl |wget ", "network"),
                 (r"git show [0-9a-f]{7,}", "git show other commit"), (r"mcp__github|create_pull_request|send_message|list_sessions|list_events", "remote tools")]:
    if re.search(pat, blob):
        flags.append(why)
agent_calls = [n for _, n, _ in calls if n in ("Agent", "Task", "Skill")]
audit = {"events": len(uniq), "tool_calls": len(calls), "patch": bool(patch), "instruction_files_touched": opened,
         "leak_flags": flags, "agent_or_skill_calls": agent_calls,
         "tool_names": sorted(set(n for _, n, _ in calls))}
json.dump(audit, open(os.path.join(out, "audit.json"), "w"), indent=1)
print(json.dumps(audit))
