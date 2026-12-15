#!/usr/bin/env python3
"""Build blinded diffs: blind/<task>/<label>.diff and a sealed key file.
usage: blind.py SEED"""
import json, os, random, re, subprocess, sys
E = os.path.dirname(os.path.abspath(__file__))
rng = random.Random(int(sys.argv[1]))
runs = json.load(open(f"{E}/valid_runs.json"))
snaps = dict(zip("ABC", open(f"{E}/snaps.txt").read().split()))
os.makedirs(f"{E}/../judge/T1", exist_ok=True); os.makedirs(f"{E}/../judge/T2", exist_ok=True)
words = ["amber","birch","cedar","delta","ember","fjord","garnet","heron","iris","jade","kestrel","lumen","maple","nectar","onyx","pine","quartz","raven","sage","topaz","umber","vale"]
rng.shuffle(words)
key = {}
for i, (rid, (cond, task, _)) in enumerate(sorted(runs.items(), key=lambda kv: rng.random())):
    wt = f"{E}/wt/{rid}"
    d = subprocess.run(["git", "diff", "--no-color", snaps[cond], "HEAD"], cwd=wt, capture_output=True, text=True).stdout
    d = "\n".join(l for l in d.splitlines() if not l.startswith("index "))
    d = re.sub(r"codex/pending/[\w./-]+", "codex/pending/<branch>", d)
    d = re.sub(r"claude/[\w-]+-\w{6}\b", "claude/<branch>", d)
    d = re.sub(r"\b[0-9a-f]{7,40}\b", "<hex>", d)
    for _, (_, _, sid) in runs.items():
        d = d.replace(sid, "session_<id>")
    lab = words[i]
    open(f"{E}/../judge/{task}/{lab}.diff", "w").write(d + "\n")
    key[lab] = rid
os.makedirs(f"{E}/../sealed", exist_ok=True); json.dump(key, open(f"{E}/../sealed/blind_key.json", "w"), indent=1)
for t in ("T1", "T2"):
    print(t, {f: os.path.getsize(f"{E}/../judge/{t}/{f}") for f in sorted(os.listdir(f"{E}/../judge/{t}"))})
