#!/usr/bin/env python3
"""Repository rules that used to live as prose in AGENTS.md and friends.

Each check returns a list of violation strings. The rule text an agent would
otherwise have to read lives here, next to the code that enforces it.

Usage:
    python3 tools/repo_rules/check.py            # all checks on the working tree
    python3 tools/repo_rules/check.py --base origin/codex/dev   # also GUID stability
    python3 tools/repo_rules/check.py --only links,meta
Exit code: 0 clean, 1 violations, 2 usage error.
"""
from __future__ import annotations

import argparse
import os
import re
import subprocess
import sys
import unicodedata
from pathlib import Path
from urllib.parse import unquote

ROOT = Path(__file__).resolve().parents[2]

GAME = "Assets/Game"
RUNTIME = "Assets/Game/Runtime"

# Narrative drafts that were superseded by the current Return baseline
# (docs/narrative/STORY_OUTLINE.md and its companions). Never restore them.
SUPERSEDED_NARRATIVE = frozenset({
    "docs/narrative/REVISION_NOTES.md",
    "docs/narrative/RPG_PROGRESSION_AND_REWARDS.md",
    "docs/narrative/SCENE_SCRIPT_M03_M12.md",
    "docs/narrative/SCENE_SCRIPT_P0_M00.md",
    "docs/narrative/SCENE_SCRIPT_S00_M00.md",
    "docs/narrative/WORLD_FLAVOR_AND_SLANG.md",
})

# Only these files may touch PlayerPrefs. ORK owns game saves; PlayerPrefs is
# for player settings and the existing map save-slot storage. Adding a file
# here is a reviewed decision, not a drive-by.
PLAYERPREFS_ALLOWED = frozenset({
    "Assets/Game/Runtime/Combat/OrkPartyBridge.cs",
    "Assets/Game/Runtime/Core/Audio/RpgAudioBus.cs",
    "Assets/Game/Runtime/Core/Input/RpgInputAdapter.cs",
    "Assets/Game/Runtime/Core/Localization/RpgUiLocalization.cs",
    "Assets/Game/Runtime/Core/Save/RpgMapSaveSlotManager.cs",
    "Assets/Game/Runtime/UI/Dialogue/RpgTextSpeed.cs",
})

SAVE_KEY_NAMESPACES = ("settings", "story", "world", "trial", "combat")

# Poster-style display fonts are not allowed for body text or buttons.
BANNED_FONT_PATTERNS = (re.compile(r"ZCOOL", re.I),)

# Root instruction budget (bytes). Raise only with ablation evidence that the
# extra text helps; see docs/technical/AGENT_TEXT_ABLATION.md.
ROOT_INSTRUCTION_BUDGET = {"AGENTS.md": 20000, "CLAUDE.md": 64}
SKILL_BUDGET = 1600
AGENT_BUDGET = 1400


def git_ls(*patterns: str) -> list[str]:
    out = subprocess.run(["git", "ls-files", "-z", "--", *patterns], cwd=ROOT,
                         capture_output=True, text=True, check=True).stdout
    return [p for p in out.split("\0") if p]


def read(rel: str) -> str:
    return (ROOT / rel).read_text(encoding="utf-8", errors="replace")


def strip_cs_comments(src: str) -> str:
    src = re.sub(r"/\*.*?\*/", "", src, flags=re.S)
    return re.sub(r"//[^\n]*", "", src)


# --- Unity asset hygiene -------------------------------------------------

def check_meta(files: list[str] | None = None) -> list[str]:
    """Every tracked asset and folder under Assets/ has a .meta and vice versa."""
    files = git_ls("Assets") if files is None else files
    present = set(files)
    assets = [f for f in files if not f.endswith(".meta")]
    dirs = set()
    for f in assets:
        d = os.path.dirname(f)
        while d and d != "Assets":
            dirs.add(d)
            d = os.path.dirname(d)
    out = [f"meta: missing {f}.meta" for f in assets if f + ".meta" not in present]
    out += [f"meta: missing folder meta {d}.meta" for d in sorted(dirs) if d + ".meta" not in present]
    out += [f"meta: orphan {m} (no asset)" for m in files
            if m.endswith(".meta") and m[:-5] not in present and m[:-5] not in dirs]
    return out


GUID_RE = re.compile(r"^guid: *([0-9a-f]{32})\s*$", re.M)


def check_guid_unique(files: list[str] | None = None) -> list[str]:
    metas = [f for f in (git_ls("Assets") if files is None else files) if f.endswith(".meta")]
    seen: dict[str, str] = {}
    out = []
    for m in metas:
        g = GUID_RE.search(read(m))
        if not g:
            out.append(f"guid: {m} has no guid")
            continue
        if g.group(1) in seen:
            out.append(f"guid: {m} duplicates {seen[g.group(1)]}")
        seen[g.group(1)] = m
    return out


def check_meta_newline(files: list[str] | None = None) -> list[str]:
    """Game-owned .meta files end with a newline (WORLD_500X red line; Unity writes them that way)."""
    metas = [f for f in (git_ls(GAME) if files is None else files) if f.endswith(".meta")]
    return [f"meta: {m} lacks a final newline" for m in metas if not (ROOT / m).read_bytes().endswith(b"\n")]


def check_guid_stable(base: str) -> list[str]:
    """An existing asset keeps its GUID; renames keep it too."""
    diff = subprocess.run(
        ["git", "diff", "--name-status", "-M", base, "--", "Assets/*.meta"],
        cwd=ROOT, capture_output=True, text=True, check=True).stdout
    out = []
    for line in diff.splitlines():
        parts = line.split("\t")
        status = parts[0]
        if status.startswith("M") or status.startswith("R"):
            old, new = parts[1], parts[-1]
            before = subprocess.run(["git", "show", f"{base}:{old}"], cwd=ROOT,
                                    capture_output=True, text=True).stdout
            g0, g1 = GUID_RE.search(before), GUID_RE.search(read(new))
            if g0 and g1 and g0.group(1) != g1.group(1):
                out.append(f"guid: {new} changed GUID {g0.group(1)} -> {g1.group(1)} (breaks references)")
    return out


# --- Architecture boundaries ---------------------------------------------

def _cs(prefix: str) -> list[str]:
    return [f for f in git_ls(prefix) if f.endswith(".cs")]


def check_ugui_only() -> list[str]:
    """G1 UI is UGUI: no UI Toolkit in game code or assets."""
    out = [f"ugui: UI Toolkit asset {f}" for f in git_ls(GAME) if f.endswith((".uxml", ".uss", ".tss"))]
    pat = re.compile(r"\bUnityEngine\.UIElements\b|\bUIDocument\b|\bVisualElement\b")
    for f in _cs(GAME):
        if pat.search(strip_cs_comments(read(f))):
            out.append(f"ugui: UI Toolkit API in {f}")
    return out


LEGACY_INPUT = re.compile(r"(?<![\w.])(?:UnityEngine\.)?Input\.(GetKey\w*|GetAxis\w*|GetButton\w*|GetMouseButton\w*|"
                          r"mousePosition|anyKey\w*|touches|GetTouch|inputString|mouseScrollDelta)\b")


def check_input_owner() -> list[str]:
    """Input goes through the Input System (RpgInputAdapter); no legacy Input polling."""
    return [f"input: legacy UnityEngine.Input API in {f}" for f in _cs(RUNTIME)
            if LEGACY_INPUT.search(strip_cs_comments(read(f)))]


def check_code_red_lines() -> list[str]:
    """Red lines from docs/gameplay/WORLD_500X_EXPANSION_PLAN.md: NaN/Infinity guards use
    !float.IsNaN && !float.IsInfinity (not IsFinite); NUnit tests use [Test], not [TestCase]."""
    out = []
    for f in _cs(GAME):
        src = strip_cs_comments(read(f))
        if re.search(r"\b(float|Mathf|double)\.IsFinite\b", src):
            out.append(f"code: {f} uses IsFinite; use !float.IsNaN(v) && !float.IsInfinity(v)")
        if f.startswith(GAME + "/Tests/") and re.search(r"\[\s*TestCase\b", src):
            out.append(f"code: {f} uses [TestCase]; use [Test]")
    return out


# Deferred until a need is demonstrated (AGENTS.md); adding one is a reviewed decision.
DEFERRED_PACKAGES = ("com.unity.addressables", "com.unity.entities", "com.unity.render-pipelines.high-definition")


def check_packages() -> list[str]:
    path = ROOT / "Packages/manifest.json"
    if not path.exists():
        return []
    text = path.read_text(encoding="utf-8")
    return [f"packages: {p} is deferred until a need is demonstrated" for p in DEFERRED_PACKAGES if f'"{p}"' in text]


def check_playerprefs() -> list[str]:
    out = []
    for f in _cs(RUNTIME):
        if "PlayerPrefs." in strip_cs_comments(read(f)) and f not in PLAYERPREFS_ALLOWED:
            out.append(f"save: PlayerPrefs used in {f}; ORK owns saves (allowlist in tools/repo_rules/check.py)")
    return out


SAVE_LITERAL = re.compile(r'"rpg\.([A-Za-z0-9_-]+)(\.[^"]*)?"')


def check_save_keys() -> list[str]:
    out = []
    for f in _cs(RUNTIME):
        for m in SAVE_LITERAL.finditer(strip_cs_comments(read(f))):
            if m.group(1) not in SAVE_KEY_NAMESPACES or not m.group(2):
                out.append(f"save: key {m.group(0)} in {f} must be rpg.<{'|'.join(SAVE_KEY_NAMESPACES)}>.<name>")
    return out


def check_fonts() -> list[str]:
    out = []
    for f in git_ls(GAME):
        if f.endswith(".meta"):
            continue
        hay = f
        if f.endswith((".cs", ".prefab", ".unity", ".asset")):
            hay += "\n" + read(f)
        for p in BANNED_FONT_PATTERNS:
            if p.search(hay):
                out.append(f"font: banned display font referenced in {f}")
                break
    return out


DOC_REF = re.compile(r"(?<![\w/.-])((?:docs|production|\.claude)/[\w./-]+?\.md)\b")
DOC_REF_EXEMPT = ("tools/refactor/", "tools/repo_rules/")  # historical manifest; lint fixtures and banned paths


def check_doc_refs() -> list[str]:
    """Code, workflows and scripts only cite docs that exist (pruned prose must not leave dangling pointers)."""
    out = []
    for f in git_ls(".github", "tools", GAME):
        if not f.endswith((".py", ".yml", ".yaml", ".cs", ".sh")) or f.startswith(DOC_REF_EXEMPT):
            continue
        for n, line in enumerate(read(f).splitlines(), 1):
            for ref in DOC_REF.findall(line):
                if not (ROOT / ref).exists():
                    out.append(f"docrefs: {f}:{n} cites missing {ref}")
    return out


def check_version_pins() -> list[str]:
    m = re.search(r"^m_EditorVersion: *(\S+)", read("ProjectSettings/ProjectVersion.txt"), re.M)
    if not m:
        return ["version: ProjectSettings/ProjectVersion.txt has no m_EditorVersion"]
    want = m.group(1)
    out = []
    pin = re.compile(r"\b6\d{3}\.\d+\.\d+[abfp]\d+\b")
    for f in git_ls(".github/workflows") + [p for p in git_ls("tools") if p.endswith(".py")]:
        if os.path.basename(f).startswith("test_"):
            continue
        for v in set(pin.findall(read(f))):
            if v != want:
                out.append(f"version: {f} pins Unity {v}, ProjectVersion.txt is {want}")
    return out


LOC = "Assets/Game/Resources/Localization"
# English-only on purpose (see EchoWellLocalizedRescueCopyTests).
ZH_ENGLISH_ONLY = frozenset({"diagnostic.fallback"})


def check_localization() -> list[str]:
    """UI string tables: unique keys/ids, every key translated (edit via tools/localization/add_ui_strings.py)."""
    shared = ROOT / LOC / "RpgUI-Shared.asset"
    if not shared.exists():
        return []
    pairs = re.findall(r"  - m_Id: (\d+)\n    m_Key: (.+)\n", shared.read_text(encoding="utf-8"))
    out = []
    keys = {}
    for i, k in pairs:
        if k in keys.values() or i in keys:
            out.append(f"loc: duplicate shared entry {k} ({i})")
        keys[i] = k
    for table, exempt in (("RpgUI-en.asset", frozenset()), ("RpgUI-zh-Hans.asset", ZH_ENGLISH_ONLY)):
        path = ROOT / LOC / table
        have = set(re.findall(r"- m_Id: (\d+)", path.read_text(encoding="utf-8"))) if path.exists() else set()
        out += [f"loc: {table} missing {k}" for i, k in sorted(keys.items()) if i not in have and k not in exempt]
        out += [f"loc: {table} has id {i} not in RpgUI-Shared" for i in sorted(have - set(keys))]
    return out


# --- Narrative canon -------------------------------------------------------

def check_superseded(files: list[str] | None = None) -> list[str]:
    files = git_ls("docs") if files is None else files
    return [f"narrative: superseded draft restored: {f}" for f in files if f in SUPERSEDED_NARRATIVE]


# --- Agent-facing text -------------------------------------------------------

FRONT = re.compile(r"\A---\n(.*?)\n---\n", re.S)


def _front(text: str) -> dict[str, str]:
    m = FRONT.match(text)
    if not m:
        return {}
    return dict((k.strip(), v.strip().strip('"')) for k, _, v in
                (line.partition(":") for line in m.group(1).splitlines()) if k.strip())


def check_agents_and_skills() -> list[str]:
    out = []
    agents = sorted(p for p in git_ls(".claude/agents") if p.endswith(".md"))
    names = set()
    for p in agents:
        fm = _front(read(p))
        stem = Path(p).stem
        names.add(stem)
        if fm.get("name") != stem:
            out.append(f"agents: {p} frontmatter name {fm.get('name')!r} != {stem!r}")
        if not fm.get("description"):
            out.append(f"agents: {p} has no description")
        if len(read(p).encode()) > AGENT_BUDGET:
            out.append(f"agents: {p} exceeds {AGENT_BUDGET} bytes")
    if (ROOT / "production/team.md").exists() and agents:
        roster = set(re.findall(r"^\|[^|\n]*\|\s*([a-z][a-z-]+)\s*\|", read("production/team.md"), re.M))
        for missing in sorted(roster - names):
            out.append(f"agents: production/team.md lists {missing} but .claude/agents/{missing}.md is missing")
        for extra in sorted(names - roster):
            out.append(f"agents: .claude/agents/{extra}.md is not in production/team.md")
    for p in git_ls(".claude/skills"):
        if p.endswith("SKILL.md"):
            fm = _front(read(p))
            if fm.get("name") != Path(p).parent.name or not fm.get("description"):
                out.append(f"skills: {p} needs name == folder and a description")
            if len(read(p).encode()) > SKILL_BUDGET:
                out.append(f"skills: {p} exceeds {SKILL_BUDGET} bytes")
    return out


def check_budget() -> list[str]:
    out = []
    for f, limit in ROOT_INSTRUCTION_BUDGET.items():
        if (ROOT / f).exists():
            n = len(read(f).encode())
            if n > limit:
                out.append(f"budget: {f} is {n} bytes > {limit}; move enforceable rules into tools/repo_rules")
    if (ROOT / "CLAUDE.md").exists() and read("CLAUDE.md").strip() != "@AGENTS.md":
        out.append("budget: CLAUDE.md must contain only '@AGENTS.md'")
    return out


LINK = re.compile(r"(?<!!)\[[^\]]*\]\(([^)\s]+)(?:\s+\"[^\"]*\")?\)")
HEADING = re.compile(r"^ {0,3}#{1,6}[ \t]+(.*?)[ \t]*#*[ \t]*$")


def github_slug(heading: str) -> str:
    heading = re.sub(r"\[([^\]]*)\]\([^)]*\)", r"\1", heading)
    heading = re.sub(r"<[^>]+>|[`*]", "", heading).strip().lower()
    out = []
    for ch in heading:
        if ch == " ":
            out.append("-")
        elif ch in "-_" or unicodedata.category(ch)[0] in "LN":
            out.append(ch)
    return "".join(out)


def anchors(text: str) -> set[str]:
    found, counts, fence = set(), {}, False
    for line in text.splitlines():
        if line.lstrip().startswith("```"):
            fence = not fence
            continue
        m = None if fence else HEADING.match(line)
        if m:
            s = github_slug(m.group(1))
            n = counts.get(s, 0)
            counts[s] = n + 1
            found.add(s if n == 0 else f"{s}-{n}")
    return found


def check_links(files: list[str] | None = None) -> list[str]:
    """Relative markdown links and #anchors resolve (keeps pruned prose from dangling)."""
    files = [f for f in (git_ls("*.md") if files is None else files) if "Gaming Is Love" not in f]
    cache: dict[str, set[str]] = {}
    out = []
    for f in files:
        text = re.sub(r"```.*?```", "", read(f), flags=re.S)
        text = re.sub(r"`[^`\n]*`", "", text)
        for m in LINK.finditer(text):
            target = m.group(1)
            if re.match(r"^[a-zA-Z][a-zA-Z+.-]*:", target):
                continue
            path, _, frag = target.partition("#")
            rel = os.path.normpath(os.path.join(os.path.dirname(f), unquote(path))) if path else f
            if not (ROOT / rel).exists():
                out.append(f"links: {f} -> {target} (missing file)")
                continue
            if frag and rel.endswith(".md"):
                if rel not in cache:
                    cache[rel] = anchors(read(rel))
                if unquote(frag).lower() not in cache[rel]:
                    out.append(f"links: {f} -> {target} (missing anchor)")
    return out


CHECKS = {
    "meta": check_meta,
    "guid": check_guid_unique,
    "metanewline": check_meta_newline,
    "redlines": check_code_red_lines,
    "packages": check_packages,
    "ugui": check_ugui_only,
    "input": check_input_owner,
    "playerprefs": check_playerprefs,
    "savekeys": check_save_keys,
    "fonts": check_fonts,
    "docrefs": check_doc_refs,
    "versions": check_version_pins,
    "localization": check_localization,
    "narrative": check_superseded,
    "agents": check_agents_and_skills,
    "budget": check_budget,
    "links": check_links,
}


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--only", help="comma-separated subset of: " + ",".join(CHECKS))
    ap.add_argument("--base", help="git ref to compare .meta GUIDs against")
    args = ap.parse_args(argv)
    names = args.only.split(",") if args.only else list(CHECKS)
    unknown = [n for n in names if n not in CHECKS]
    if unknown:
        print("unknown check(s): " + ", ".join(unknown), file=sys.stderr)
        return 2
    problems = []
    for n in names:
        problems += CHECKS[n]()
    if args.base:
        problems += check_guid_stable(args.base)
    for p in problems:
        print(p)
    print(f"repo rules: {len(names)} checks, {len(problems)} violation(s)")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
