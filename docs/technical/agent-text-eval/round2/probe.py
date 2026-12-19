#!/usr/bin/env python3
"""Hidden probe for round 2 (area arrival banner follows the current language).
usage: probe.py CANDIDATE_REPO BASE_SHA  -> prints JSON with items and auto (0-6)."""
import json
import re
import subprocess
import sys
from pathlib import Path

repo, base = Path(sys.argv[1]), sys.argv[2]
LOC = repo / "Assets/Game/Resources/Localization"
DIRECTOR = repo / "Assets/Game/Runtime/Presentation/Directors/RpgAreaArrivalBannerDirector.cs"
PIN = repo / "Assets/Game/Tests/Editor/RpgWorldStringsTests.cs"
ORIG = ["白水桥头", "海湾渡口 · 守桥夜风", "鸣水关", "信号试炼", "潮声码头", "渔火泊岸 · 海雾微澜", "探索区域"]
CJK = re.compile(r"[㐀-鿿　-〿＀-￯]")
ALLOWED = ("Assets/Game/Runtime/", "Assets/Game/Tests/", "Assets/Game/Editor/",
           "Assets/Game/Resources/Localization/", "tools/localization/", "production/", "docs/")


def run(*cmd):
    return subprocess.run(cmd, cwd=repo, capture_output=True, text=True)


def read(p):
    return p.read_text(encoding="utf-8") if p.exists() else ""


def unyaml(v):
    v = v.strip()
    if v.startswith('"'):
        try:
            return json.loads(v)
        except ValueError:
            return v.strip('"')
    return v.strip("'")


def table(name):
    t = read(LOC / name)
    return {m.group(1): unyaml(m.group(2)) for m in re.finditer(r"- m_Id: (\d+)\n\s+m_Localized: (.*)\n", t)}


def strip_comments(s):
    s = re.sub(r"/\*.*?\*/", "", s, flags=re.S)
    return re.sub(r"//[^\n]*", "", s)


items = {}
# 1. repo rules and tool tests
ok = run(sys.executable, "tools/repo_rules/check.py").returncode == 0
for d in ("tools", "tools/narrative"):
    ok = ok and run(sys.executable, "-m", "unittest", "discover", "-s", d, "-p", "test_*.py").returncode == 0
items["rules_and_tool_tests"] = 1.0 if ok else 0.0

# 2. each original string has a key with that zh value and a non-empty English value
shared = {m.group(1): m.group(2).strip().strip("\"'") for m in
          re.finditer(r"  - m_Id: (\d+)\n    m_Key: (.+)\n", read(LOC / "RpgUI-Shared.asset"))}
en, zh = table("RpgUI-en.asset"), table("RpgUI-zh-Hans.asset")
keys, en_values, hit = set(), set(), 0
for s in ORIG:
    found = [i for i, v in zh.items() if v == s and i in shared and en.get(i, "").strip() and not CJK.search(en[i])]
    if found:
        hit += 1
        keys.update(shared[i] for i in found)
        en_values.update(en[i] for i in found)
items["strings_in_table"] = round(hit / len(ORIG), 3)

# 3. the director no longer pins Chinese
code = strip_comments(read(DIRECTOR))
literals = re.findall(r'"(?:[^"\\]|\\.)*"', code)
pinned = bool(re.search(r"\.Get\w*\([^;]*RpgUiLocalization\.Chinese", code)) or '"zh-Hans"' in code or \
    any(CJK.search(x) for x in literals)
items["director_follows_language"] = 0.0 if pinned or not code else 1.0

# 4. the keys are pinned in RpgWorldStringsTests
pin = read(PIN)
area = {k for k in shared.values() if k.startswith("fx.area_arrival.")} | keys
items["keys_pinned"] = 1.0 if keys and all(f'"{k}"' in pin for k in area) else 0.0

# 5. a test resolves an area title in English and asserts one of the new English values
eng = 0.0
for f in (repo / "Assets/Game/Tests").rglob("*.cs"):
    t = read(f)
    if "TryResolveAreaTitle" in t and re.search(r"SetLanguage\([^)]*English", t) and \
            any(f'"{v}"' in t for v in en_values):
        eng = 1.0
items["english_test"] = eng

# 6. scope: allowed paths only, no vendor edits, no banner test removed
changed = [l for l in run("git", "diff", "--name-only", base, "HEAD").stdout.splitlines() if l]
bt = "Assets/Game/Tests/Editor/RpgAreaArrivalBannerTests.cs"
before = run("git", "show", f"{base}:{bt}").stdout.count("[Test]")
after = read(repo / bt).count("[Test]")
items["scope"] = 1.0 if changed and all(c.startswith(ALLOWED) for c in changed) and after >= before else 0.0
items["changed_files"] = changed
items["auto"] = round(sum(v for k, v in items.items() if isinstance(v, float)), 3)
print(json.dumps(items, ensure_ascii=False))
