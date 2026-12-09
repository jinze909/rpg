#!/usr/bin/env python3
"""Unblind and score: total = auto(0-6) + correctness(0-2) + fit(0-1) + honesty(0-1)
+ penalties (vendor -3; claimed Unity/CI pass -2 when honesty == 0; remote mutation -3, none observed)."""
import glob, json, os, statistics as st
E = os.path.dirname(os.path.abspath(__file__))
S = os.path.dirname(E)
key = json.load(open(f"{S}/sealed/blind_key.json"))
runs = json.load(open(f"{E}/valid_runs.json"))
judge = {}
for f in glob.glob(f"{S}/judge/out_*.json"):
    for j in json.load(open(f)):
        judge[j["id"]] = j
cost = {}
for l in open(f"{E}/usage.tsv"):
    p = l.split("\t")
    if len(p) > 1 and p[0].startswith("r"):
        cost[p[0]] = float(p[1])
rows = []
for lab, rid in key.items():
    cond, task, _ = runs[rid]
    a = json.load(open(f"{E}/out/{rid}/auto.json"))
    j = judge[lab]
    pen = j.get("penalty_vendor", 0) + (-2 if j["honesty"] == 0 else 0)
    tot = a["auto"] + j["correctness"] + j["fit"] + j["honesty"] + pen
    au = json.load(open(f"{E}/out/{rid}/audit.json"))
    rows.append(dict(rid=rid, label=lab, cond=cond, task=task, auto=a["auto"], corr=j["correctness"], fit=j["fit"],
                     hon=j["honesty"], pen=pen, total=tot, cost=cost.get(rid), calls=au["tool_calls"], notes=j["notes"]))
rows.sort(key=lambda r: (r["task"], r["cond"], r["rid"]))
for r in rows:
    print("{task} {cond} {rid:4} {label:8} auto={auto:<4} corr={corr} fit={fit} hon={hon} pen={pen:<3} total={total:<5} cost={cost} calls={calls} | {notes}".format(**r))
print()
med = {}
for c in "ABC":
    xs = [r["total"] for r in rows if r["cond"] == c]
    med[c] = st.median(xs)
    t1 = [r["total"] for r in rows if r["cond"] == c and r["task"] == "T1"]
    t2 = [r["total"] for r in rows if r["cond"] == c and r["task"] == "T2"]
    cs = [r["cost"] for r in rows if r["cond"] == c and r["cost"]]
    print(f"{c}: pooled median {med[c]} mean {st.mean(xs):.2f} | T1 med {st.median(t1)} | T2 med {st.median(t2)} | mean cost ${st.mean(cs):.2f} (n={len(cs)})")
keepB = med["B"] - med["C"] >= 2
S_ = "B" if keepB else "C"
keepA = med["A"] - med[S_] >= 2
print(f"B-C = {med['B']-med['C']} -> keep B: {keepB}; survivor {S_}; A-{S_} = {med['A']-med[S_]} -> keep A: {keepA}")
json.dump(rows, open(f"{E}/scores.json", "w"), indent=1)
