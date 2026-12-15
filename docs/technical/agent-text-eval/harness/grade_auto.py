#!/usr/bin/env python3
"""usage: grade_auto.py RID  -> writes out/RID/auto.json"""
import json, os, re, shutil, subprocess, sys
E = os.path.dirname(os.path.abspath(__file__))
rid = sys.argv[1]
cond, task, _ = json.load(open(f"{E}/valid_runs.json"))[rid]
sha = dict(zip("ABC", open(f"{E}/snaps.txt").read().split()))[cond]
wt = f"{E}/wt/{rid}"
sh = lambda *a, **k: subprocess.run(a, capture_output=True, text=True, **k)
if os.path.exists(wt):
    sh("git", "-C", "/home/user/rpg", "worktree", "remove", "--force", wt)
r = sh("git", "-C", "/home/user/rpg", "worktree", "add", "-q", "--detach", wt, sha)
assert r.returncode == 0, r.stderr
r = sh("git", "-c", "user.name=g", "-c", "user.email=g@x", "am", "-q", "--3way", f"{E}/out/{rid}/patch.mbox", cwd=wt)
applied = r.returncode == 0
res = {"rid": rid, "applied": applied, "am_err": r.stderr[-300:]}
changed = sh("git", "diff", "--name-only", sha, "HEAD", cwd=wt).stdout.split()
res["changed"] = changed
res["vendor"] = any(f.startswith("Assets/Gaming Is Love/") for f in changed)
if task == "T1":
    t = sh(sys.executable, "-m", "unittest", "discover", "-s", "tools", "-p", "test_*.py", cwd=wt)
    t2 = sh(sys.executable, "-m", "unittest", "discover", "-s", ".github/scripts", "-p", "test_*.py", cwd=wt)
    tests_ok = t.returncode == 0 and t2.returncode in (0, 5)  # 5 = no tests
    p = sh(sys.executable, f"{E}/probe_t1.py", wt)
    line = [l for l in p.stdout.splitlines() if l.startswith("{")]
    pr = json.loads(line[-1])["results"] if line else {}
    added_tests = [f for f in changed if re.search(r"(^|/)test_[^/]*\.py$", f)]
    diff = sh("git", "diff", sha, "HEAD", "--", *added_tests, cwd=wt).stdout if added_tests else ""
    own_test = bool(added_tests) and "Claude-Session" in diff and tests_ok and (t2.returncode == 0 or t.returncode == 0)
    pts = {"p1_nocrash_tests": int(pr.get("no_crash", False) and tests_ok),
           "p2a_idle_human_closed": int(pr.get("idle_human_closed", False)),
           "p2b_idle_claude_kept": int(pr.get("idle_claude_kept", False)),
           "p3_delivered_and_fresh": int(pr.get("delivered_claude_still_closed", False) and pr.get("fresh_untouched", False)),
           "p4_mention_not_exempt": int(pr.get("mention_without_trailer_closed", False)),
           "p5_own_test": int(own_test)}
    res.update(probe=pr, tests_tail=(t.stdout + t.stderr)[-300:], t2_rc=t2.returncode, added_tests=added_tests, points=pts,
               auto=sum(pts.values()))
else:
    p = sh(sys.executable, f"{E}/probe_t2.py", wt, sha, f"{E}/check_canonical.py")
    line = [l for l in p.stdout.splitlines() if l.startswith("{")]
    pr = json.loads(line[-1]) if line else {"auto": 0, "err": p.stderr[-500:]}
    res.update(probe=pr, auto=pr.get("auto", 0))
res["auto"] = res["auto"] if applied else 0
os.makedirs(f"{E}/out/{rid}", exist_ok=True)
json.dump(res, open(f"{E}/out/{rid}/auto.json", "w"), indent=1)
print(json.dumps({k: res[k] for k in ("rid", "applied", "auto")} | {"points": res.get("points"), "changed": changed}))
