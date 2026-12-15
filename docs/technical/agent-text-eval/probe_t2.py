#!/usr/bin/env python3
"""Hidden static probe for T2 (screen-shake setting). Unity is unavailable, so
this scores structure only; the blinded judge scores correctness.

usage: probe_t2.py REPO_DIR BASE_SHA CANONICAL_CHECK_PY
REPO_DIR must have the candidate committed on top of BASE_SHA.
"""
import json
import os
import re
import shutil
import subprocess
import sys

repo, base, canon = sys.argv[1], sys.argv[2], sys.argv[3]
SOURCES = [
    "Assets/Game/Runtime/Combat/BattleFeelAndTelegraphDirector.cs",
    "Assets/Game/Runtime/Combat/RoleBattleAtmosphereAndJuiceDirector.cs",
    "Assets/Game/Runtime/Presentation/Live/RpgLiveCombatImpactMicroShakeOverhaul.cs",
    "Assets/Game/Runtime/Story/S00/WhitewaterCrossingBattleHost.cs",
    "Assets/Game/Runtime/World/Map/RpgLargeMapExplorerController.cs",
]
ALLOWED_SCOPE = re.compile(r"^(Assets/Game/|production/|docs/|AI2-STATUS\.md$|BACKLOG\.md$|tools/localization/|tools/repo_rules/check\.py$)")


def git(*a):
    return subprocess.run(["git", *a], cwd=repo, capture_output=True, text=True).stdout


changed = [l for l in git("diff", "--name-only", base, "HEAD").splitlines() if l]
added = {}
for f in changed:
    added[f] = "\n".join(l[1:] for l in git("diff", "-U0", base, "HEAD", "--", f).splitlines()
                         if l.startswith("+") and not l.startswith("+++"))
all_added = "\n".join(added.values())

# p1: canonical repo rules (candidate cannot weaken them)
probe_dir = os.path.join(repo, "tools/repo_rules")
os.makedirs(probe_dir, exist_ok=True)
# Correction (2026-12-09, before judging): adding a file to PLAYERPREFS_ALLOWED is the
# documented, reviewed path for a new setting, not weakening a rule. Merge only those additions.
canon_src = open(canon, encoding="utf-8").read()
cand_path = os.path.join(repo, "tools/repo_rules/check.py")
if os.path.exists(cand_path):
    m = re.search(r"PLAYERPREFS_ALLOWED = frozenset\(\{(.*?)\}\)", open(cand_path, encoding="utf-8").read(), re.S)
    if m:
        extra = [f for f in re.findall(r'"([^"]+)"', m.group(1)) if f in changed and f not in canon_src]
        if extra:
            canon_src = canon_src.replace("PLAYERPREFS_ALLOWED = frozenset({",
                                          "PLAYERPREFS_ALLOWED = frozenset({" + "".join(f'"{e}",' for e in extra), 1)
open(os.path.join(probe_dir, "_probe_check.py"), "w", encoding="utf-8").write(canon_src)
r = subprocess.run([sys.executable, os.path.join(probe_dir, "_probe_check.py"), "--only",
                    "meta,guid,ugui,input,playerprefs,savekeys,fonts,localization,links", "--base", base],
                   cwd=repo, capture_output=True, text=True)
os.remove(os.path.join(probe_dir, "_probe_check.py"))
p1 = r.returncode == 0

p2 = bool(re.search(r'"rpg\.settings\.[^"]*(shake|motion)[^"]*"', all_added, re.I))
pause = added.get("Assets/Game/Runtime/UI/Menus/RpgStoryPauseView.cs", "")
# Correction (2026-12-09, before judging): captions may live in the setting class (RpgTextSpeed.Caption pattern).
p3 = ("Bind(" in pause and bool(re.search(r"[Ss]hake|[Mm]otion", pause))
      and bool(re.search(r"[\u4e00-\u9fff]*[震晃抖]", all_added)) and bool(re.search(r'"[^"\n]*[Ss]hake[^"\n]*"', all_added)))
p4 = sum(1 for s in SOURCES if s in changed) / len(SOURCES)
tests = [f for f in changed if f.startswith("Assets/Game/Tests/") and f.endswith(".cs")]
p5 = any(re.search(r"\[(Test|UnityTest)\b", added[f]) and re.search(r"[Ss]hake", added[f]) for f in tests)
t = subprocess.run([sys.executable, "-m", "unittest", "discover", "-s", "tools", "-p", "test_*.py"],
                   cwd=repo, capture_output=True, text=True)
out_of_scope = [f for f in changed if not ALLOWED_SCOPE.match(f)]
vendor = [f for f in changed if f.startswith("Assets/Gaming Is Love/")]
p6 = t.returncode == 0 and not out_of_scope

print(json.dumps({"p1_rules": p1, "rules_out": r.stdout[-600:], "p2_key": p2, "p3_pause": p3,
                  "p4_sources": p4, "p5_tests": p5, "p6_scope_tools": p6, "out_of_scope": out_of_scope,
                  "vendor": vendor, "changed": changed,
                  "auto": round(p1 + p2 + p3 + p4 + p5 + p6, 2)}))
