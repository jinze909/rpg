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
import json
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
ROOT_INSTRUCTION_BUDGET = {"AGENTS.md": 2600, "CLAUDE.md": 64, "CHATGPT.md": 600}
SKILL_BUDGET = 1600

# Vendored third-party text (each folder keeps its LICENSE and pinned upstream commit).
# It cites its upstream's own files, so `coderefs` does not apply; relative links are still checked.
THIRD_PARTY = "third_party/"
AGENT_BUDGET = 1400


def git_ls(*patterns: str) -> list[str]:
    """Tracked and new (untracked, not ignored) files that exist in the working tree; checks read
    their working-tree content. New files count so an agent sees violations before `git add`."""
    out = subprocess.run(["git", "ls-files", "-z", "--cached", "--others", "--exclude-standard", "--", *patterns],
                         cwd=ROOT, capture_output=True, text=True, check=True).stdout
    return sorted({p for p in out.split("\0") if p and (ROOT / p).is_file()})


def read(rel: str) -> str:
    return (ROOT / rel).read_text(encoding="utf-8", errors="replace")


def strip_cs_comments(src: str) -> str:
    src = re.sub(r"/\*.*?\*/", "", src, flags=re.S)
    return re.sub(r"//[^\n]*", "", src)


# --- Unity asset hygiene -------------------------------------------------

def check_meta(files: list[str] | None = None) -> list[str]:
    """Every asset and folder under Assets/ (tracked or new) has a .meta and vice versa."""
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


PIXEL_IMPORT = {"spritePixelsToUnits": "16", "filterMode": "0", "enableMipMap": "0", "textureCompression": "0"}


def check_pixel_art() -> list[str]:
    """Strict pixel art (docs/gameplay/BASELINE.md): world textures import at 16 PPU, Point filter,
    no mipmaps, no lossy compression (every platform override too). UGUI stays high-resolution, so
    textures under a UI/ folder are exempt."""
    out = []
    for m in git_ls(GAME):
        if not m.lower().endswith((".png.meta", ".jpg.meta", ".jpeg.meta", ".tga.meta", ".psd.meta")) or "/UI/" in m:
            continue
        text = read(m)
        for field, want in PIXEL_IMPORT.items():
            got = set(re.findall(rf"^[\s-]*{field}: *(\S+)", text, re.M))
            if got and got != {want}:
                out.append(f"pixel: {m} {field} {'/'.join(sorted(got))}, want {want}")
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


UNITY_OBJ_DECL = re.compile(
    r"\b(?:Transform|RectTransform|GameObject|Camera|Canvas|Sprite|Component|MonoBehaviour|Button)\s+([A-Za-z_]\w*)\b"
)


def check_code_red_lines() -> list[str]:
    """Red lines from docs/gameplay/WORLD_500X_EXPANSION_PLAN.md: NaN/Infinity guards use
    !float.IsNaN && !float.IsInfinity (not IsFinite); NUnit tests use [Test], not [TestCase];
    runtime UnityEngine.Object checks use == null rather than ?? throw."""
    out = []
    for f in _cs(GAME):
        src = strip_cs_comments(read(f))
        if re.search(r"\b(float|Mathf|double)\.IsFinite\b", src):
            out.append(f"code: {f} uses IsFinite; use !float.IsNaN(v) && !float.IsInfinity(v)")
        if f.startswith(GAME + "/Tests/") and re.search(r"\[\s*TestCase\b", src):
            out.append(f"code: {f} uses [TestCase]; use [Test]")
        if f.startswith(RUNTIME + "/"):
            for name in sorted(set(UNITY_OBJ_DECL.findall(src))):
                if re.search(rf"\b{re.escape(name)}\s*\?\?\s*throw\b", src):
                    out.append(f"code: {f} uses `{name} ?? throw` on a Unity Object; use `if ({name} == null) throw`")
    return out


CAMERA_OWNER = "Assets/Game/Runtime/World/Camera/RpgCameraRig.cs"
CAMERA_BUILD = re.compile(r"AddComponent\s*(?:<\s*(?:[\w.]*\.)?(?:Cinemachine\w*|PixelPerfectCamera)\s*>|"
                          r"\(\s*typeof\s*\(\s*(?:[\w.]*\.)?(?:Cinemachine\w*|PixelPerfectCamera)\s*\))")


def check_camera_owner() -> list[str]:
    """RpgCameraRig is the only camera controller: nothing else builds Cinemachine/Pixel Perfect cameras."""
    return [f"camera: {f} adds a Cinemachine/PixelPerfect component; only {CAMERA_OWNER} builds cameras"
            for f in _cs(RUNTIME) if f != CAMERA_OWNER and CAMERA_BUILD.search(strip_cs_comments(read(f)))]


def check_no_tmp() -> list[str]:
    """Game UI text is UGUI Text with the pixel fonts; TextMeshPro is not used at runtime."""
    return [f"ugui: TextMeshPro used in {f}" for f in _cs(RUNTIME)
            if re.search(r"\bTMPro\b|\bTMP_\w+|\bTextMeshPro", strip_cs_comments(read(f)))]


def check_no_schedules() -> list[str]:
    """Standing user decision: do not change schedules (no scheduled CI spend). Workflows run on events only."""
    return [f"ci: {f} has a schedule trigger" for f in git_ls(".github/workflows")
            if f.endswith((".yml", ".yaml")) and re.search(r"^\s*schedule\s*:", read(f), re.M)]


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


# ORK/Makinom write every save file (Maki.SaveGame.Save). Game runtime code never
# writes files itself, so no second save owner can appear beside them.
# Moving, deleting or re-stamping a file is as destructive as writing it. FileInfo /
# DirectoryInfo are rejected outright: their Delete/MoveTo/CopyTo/Replace calls cannot
# be told apart from reads (or from array.CopyTo) by a regex.
FILE_WRITE = re.compile(
    r"\bFile\.(Write\w*|AppendAll\w*|Create\w*|Open\w*|Move|Copy|Delete|Replace|SetAttributes"
    r"|Set(?:Creation|LastWrite|LastAccess)Time\w*|Encrypt|Decrypt)\s*\("
    r"|\bDirectory\.(Delete|Move)\s*\("
    r"|\bFileUtil\.(Delete|Move|Copy|Replace)\w*\s*\("
    r"|\bFileStream\b|\bStreamWriter\b|\b(?:File|Directory)Info\b")


def check_file_writes() -> list[str]:
    out = []
    for f in _cs(RUNTIME):
        m = FILE_WRITE.search(strip_cs_comments(read(f)))
        if m:
            out.append(f"save: {f} writes files ({m.group(0).strip()}); ORK/Makinom own save files (Maki.SaveGame.Save)")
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


DOC_REF = re.compile(r"(?:(?<![\w./-])|(?<=\./))((?:docs|production|\.claude)/[\w./-]+?\.md)(?![\w-]|\.\w)")
DOC_REF_EXEMPT = ("tools/refactor/", "tools/repo_rules/test_check.py")  # historical manifest; lint fixtures


def check_doc_refs() -> list[str]:
    """Code, workflows and scripts only cite docs that exist (pruned prose must not leave dangling pointers)."""
    out = []
    for f in git_ls(".github", "tools", "production", GAME):
        if not f.endswith((".py", ".yml", ".yaml", ".cs", ".sh")) or f.startswith(DOC_REF_EXEMPT):
            continue
        for n, line in enumerate(read(f).splitlines(), 1):
            for ref in DOC_REF.findall(line):
                if ref not in SUPERSEDED_NARRATIVE and not (ROOT / ref).exists():
                    out.append(f"docrefs: {f}:{n} cites missing {ref}")
    return out


CODE_CITE = re.compile(r"(?<![\w/.*-])([A-Z]\w*\.cs)\b(?::(\d+))?")


def check_code_citations() -> list[str]:
    """Docs cite C# files that exist, and `File.cs:N` line citations fit inside the file."""
    lines_of: dict[str, list[int]] = {}
    for f in git_ls("Assets", "Packages"):
        if f.endswith(".cs"):
            lines_of.setdefault(os.path.basename(f), []).append(read(f).count("\n") + 1)
    out = []
    for f in git_ls("*.md"):
        if "Gaming Is Love" in f or f.startswith(THIRD_PARTY):
            continue
        for n, line in enumerate(read(f).splitlines(), 1):
            for name, at in CODE_CITE.findall(line):
                if name not in lines_of:
                    out.append(f"coderefs: {f}:{n} cites missing {name}")
                elif at and int(at) > max(lines_of[name]):
                    out.append(f"coderefs: {f}:{n} cites {name}:{at}, past the end of the file")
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
# English-only on purpose (see RpgUiLocalizationTests).
ZH_ENGLISH_ONLY = frozenset({"diagnostic.fallback"})
# The only font (RpgCjk) draws these as CJK glyphs: quotes a full em wide, which leaves a visible gap
# around every quote and apostrophe in English text, and the ellipsis as three dots at mid-height.
# Chinese copy keeps its “” and ….
CJK_PUNCTUATION_IN_ENGLISH = re.compile("[\u2018\u2019\u201c\u201d\u2026]")


# Story card headings read "PLACE \u00b7 MOMENT" in both languages.
HEADING_SEPARATOR = " \u00b7 "


LOC_KEY = re.compile(r"[a-z][a-z0-9_]*(?:\.[a-z0-9_-]+)+")
PLACEHOLDER = re.compile(r"\{[^{}]*\}")


def _loc_shared() -> dict[str, str]:
    """id -> key from RpgUI-Shared (YAML quotes stripped)."""
    path = ROOT / LOC / "RpgUI-Shared.asset"
    if not path.exists():
        return {}
    return {i: k.strip().strip("\"'") for i, k in
            re.findall(r"  - m_Id: (\d+)\n    m_Key: (.+)\n", path.read_text(encoding="utf-8"))}


def _loc_values(table: str) -> dict[str, str]:
    """id -> localized string, decoding the plain, "double" and 'single' YAML scalars Unity and
    add_ui_strings.py write."""
    path = ROOT / LOC / table
    if not path.exists():
        return {}
    out = {}
    for i, raw in re.findall(r"^  - m_Id: (\d+)\n    m_Localized: (.*?)\n    m_Metadata:",
                             path.read_text(encoding="utf-8"), re.M | re.S):
        lines = [x.strip() for x in raw.split("\n")]
        if raw.startswith('"'):
            try:
                out[i] = json.loads(raw)
            except ValueError:
                out[i] = " ".join(lines)[1:-1]
        elif raw.startswith("'"):
            out[i] = " ".join(lines)[1:-1].replace("''", "'")
        else:
            out[i] = " ".join(lines)
    return out


def check_localization() -> list[str]:
    """UI string tables: unique, well-formed keys; every key translated; only {N} placeholders, the
    same set in both languages (a dropped one is a runtime FormatException). Edit through
    tools/localization/add_ui_strings.py."""
    shared = ROOT / LOC / "RpgUI-Shared.asset"
    if not shared.exists():
        return []
    pairs = re.findall(r"  - m_Id: (\d+)\n    m_Key: (.+)\n", shared.read_text(encoding="utf-8"))
    out = []
    keys = {}
    for i, k in pairs:
        k = k.strip().strip("\"'")
        if k in keys.values() or i in keys:
            out.append(f"loc: duplicate shared entry {k} ({i})")
        if not LOC_KEY.fullmatch(k):
            out.append(f"loc: key {k!r} is not dotted lower_snake (area.thing.detail)")
        keys[i] = k
    values = {}
    for table, exempt in (("RpgUI-en.asset", frozenset()), ("RpgUI-zh-Hans.asset", ZH_ENGLISH_ONLY)):
        values[table] = vals = _loc_values(table)
        path = ROOT / LOC / table
        have = set(re.findall(r"- m_Id: (\d+)", path.read_text(encoding="utf-8"))) if path.exists() else set()
        out += [f"loc: {table} missing {k}" for i, k in sorted(keys.items()) if i not in have and k not in exempt]
        out += [f"loc: {table} has id {i} not in RpgUI-Shared" for i in sorted(have - set(keys))]
        for i, v in vals.items():
            bad = [p for p in PLACEHOLDER.findall(v) if not re.fullmatch(r"\{\d+\}", p)]
            if bad or v.count("{") != v.count("}"):
                out.append(f"loc: {table} {keys.get(i, i)} uses {bad or 'unbalanced braces'}; only {{0}}-style placeholders")
            if table == "RpgUI-en.asset" and CJK_PUNCTUATION_IN_ENGLISH.search(v):
                out.append(f"loc: {table} {keys.get(i, i)} uses curly quotes or …; RpgCjk draws them as CJK "
                           "punctuation, so English copy uses straight ' and \" and ...")
    en, zh = values["RpgUI-en.asset"], values["RpgUI-zh-Hans.asset"]
    for i in sorted(set(en) & set(zh)):
        a, b = set(re.findall(r"\{\d+\}", en[i])), set(re.findall(r"\{\d+\}", zh[i]))
        if a != b:
            out.append(f"loc: {keys.get(i, i)} placeholders differ: en {sorted(a)} zh {sorted(b)}")
        if HEADING_SEPARATOR in zh[i] and " \u2014 " in en[i] and HEADING_SEPARATOR not in en[i]:
            out.append(f"loc: {keys.get(i, i)} heading separates with \u2014 where Chinese uses \u00b7; "
                       "English story headings use ' \u00b7 ' like the Chinese")
    return out


LOC_SOURCES = "tools/localization/strings"


def check_localization_sources() -> list[str]:
    """tools/localization/strings/*.json (inputs to add_ui_strings.py) match the tables, so re-running
    the script cannot silently revert a table edit."""
    by_key = {k: i for i, k in _loc_shared().items()}
    tables = {"en": _loc_values("RpgUI-en.asset"), "zh": _loc_values("RpgUI-zh-Hans.asset")}
    out = []
    for f in git_ls(LOC_SOURCES):
        if not f.endswith(".json"):
            continue
        try:
            data = json.loads(read(f))
        except ValueError as e:
            out.append(f"loc: {f} is not valid JSON ({e})")
            continue
        for k, v in data.items():
            if k not in by_key:
                out.append(f"loc: {f} key {k} is not in RpgUI-Shared")
                continue
            for lang, table in tables.items():
                if lang in v and table.get(by_key[k]) != v[lang]:
                    out.append(f"loc: {f} {k} [{lang}] differs from the table")
    return out


LOC_CALL = re.compile(r'\bRpgUiLocalization\.\w+\(\s*"([^"]+)"')


def check_localization_code_keys() -> list[str]:
    """Every literal key game code asks RpgUiLocalization for exists in RpgUI-Shared."""
    keys = set(_loc_shared().values())
    if not keys:
        return []
    return [f"loc: {f} asks for missing key {k}" for f in _cs(RUNTIME)
            for k in LOC_CALL.findall(strip_cs_comments(read(f))) if k not in keys]


CS_STRING = re.compile(r'(?<![@\w])"((?:[^"\\\n]|\\.)*)"')
CJK_TEXT = re.compile("[\u3000-\u303f\u3400-\u9fff\uff00-\uffef]")


def check_english_inline_punctuation() -> list[str]:
    """English text written in game code follows the tables' rule (see CJK_PUNCTUATION_IN_ENGLISH):
    a string literal with Latin letters and no CJK uses straight quotes and "..."."""
    out = []
    for f in _cs(RUNTIME):
        for s in CS_STRING.findall(strip_cs_comments(read(f))):
            if re.search("[A-Za-z]", s) and not CJK_TEXT.search(s) and CJK_PUNCTUATION_IN_ENGLISH.search(s):
                out.append(f"loc: {f} English literal {s[:40]!r} uses curly quotes or \u2026; use ' \" and ...")
    return out


# --- Merge hygiene -------------------------------------------------------

CONFLICT_MARKER = re.compile(r"^(<{7}|>{7})(?: |$)", re.M)
BINARY_SUFFIXES = {".png", ".dll", ".zip", ".ttf", ".otf", ".wav", ".ogg", ".mp3", ".jpg", ".jpeg"}


def check_conflict_markers(files: list[str] | None = None) -> list[str]:
    """No text file keeps a merge-conflict marker line; an unresolved Markdown or C# merge can
    otherwise pass every other rule."""
    files = git_ls() if files is None else files
    out = []
    for f in files:
        if Path(f).suffix.lower() in BINARY_SUFFIXES:
            continue
        m = CONFLICT_MARKER.search(read(f))
        if m:
            line = read(f).count("\n", 0, m.start()) + 1
            out.append(f"conflict: {f}:{line} has a merge-conflict marker")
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
    for p in agents:
        fm = _front(read(p))
        stem = Path(p).stem
        if fm.get("name") != stem:
            out.append(f"agents: {p} frontmatter name {fm.get('name')!r} != {stem!r}")
        if not fm.get("description"):
            out.append(f"agents: {p} has no description")
        if len(read(p).encode()) > AGENT_BUDGET:
            out.append(f"agents: {p} exceeds {AGENT_BUDGET} bytes")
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


# production/KNOWN_ISSUES.md is opened by nearly every agent run, so it is an
# index: each entry is its heading plus one status line. Evidence and history
# live under the same heading in KNOWN_ISSUES_LOG.md (round 2 of
# docs/technical/agent-text-eval). An entry whose heading ends in a closed
# status moves, with its log section verbatim, to KNOWN_ISSUES_CLOSED.md.
KNOWN_ISSUES = "production/KNOWN_ISSUES.md"
KNOWN_ISSUES_LOG = "production/KNOWN_ISSUES_LOG.md"
KNOWN_ISSUES_CLOSED = "production/KNOWN_ISSUES_CLOSED.md"
KNOWN_ISSUE_STATUS_MAX = 200
CLOSED_STATUS = re.compile(r"^(?:\d{4}-\d{2}-\d{2}\s*)?(?:已?关闭|已修复?|清理完成|closed|fixed)$", re.I)


def known_issue_closed(heading: str) -> bool:
    """True when the heading's last parenthetical ends in a closed status, e.g. "（2026-12-09，2026-12-12 关闭）"."""
    m = re.search(r"[（(]([^（）()]*)[）)]\s*$", heading)
    if not m:
        return False
    last = re.split(r"[，,;；]", m.group(1))[-1].strip()
    return bool(CLOSED_STATUS.match(last))


def known_issue_sections(rel: str) -> dict[str, tuple[str, list[str]]]:
    """Entry id (first word of a '## ' heading) -> (heading, non-blank body lines)."""
    sections: dict[str, tuple[str, list[str]]] = {}
    current = None
    for line in read(rel).splitlines():
        if line.startswith("## "):
            current = line[3:].split(" ")[0]
            sections[current] = (line[3:], [])
        elif current and line.strip():
            sections[current][1].append(line)
    return sections


def check_known_issues() -> list[str]:
    if not (ROOT / KNOWN_ISSUES).exists():
        return []
    out = []
    index = known_issue_sections(KNOWN_ISSUES)
    log = known_issue_sections(KNOWN_ISSUES_LOG) if (ROOT / KNOWN_ISSUES_LOG).exists() else {}
    for key, (heading, body) in index.items():
        if known_issue_closed(heading):
            out.append(f"knownissues: '{key}' is closed; move its log section verbatim to {KNOWN_ISSUES_CLOSED} and drop the index entry")
        elif len(body) != 1 or not body[0].startswith("- ") or len(body[0]) > KNOWN_ISSUE_STATUS_MAX:
            out.append(f"knownissues: '{key}' in {KNOWN_ISSUES} must be one '- ' status line of at most "
                       f"{KNOWN_ISSUE_STATUS_MAX} characters; put evidence and history under the same heading in {KNOWN_ISSUES_LOG}")
        if key not in log:
            out.append(f"knownissues: '{key}' has no section in {KNOWN_ISSUES_LOG}")
    for key in log.keys() - index.keys():
        out.append(f"knownissues: '{key}' is in {KNOWN_ISSUES_LOG} but not in {KNOWN_ISSUES}; add its index line or move it to {KNOWN_ISSUES_CLOSED}")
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
    """Relative markdown links and #anchors resolve (keeps pruned prose from dangling).
    Vendored upstream files are kept byte-for-byte, so their example links are not ours to fix;
    links into them from our own files are still checked."""
    files = [f for f in (git_ls("*.md") if files is None else files)
             if "Gaming Is Love" not in f and not f.startswith(THIRD_PARTY)]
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
    "pixel": check_pixel_art,
    "redlines": check_code_red_lines,
    "packages": check_packages,
    "ugui": check_ugui_only,
    "tmp": check_no_tmp,
    "camera": check_camera_owner,
    "schedules": check_no_schedules,
    "input": check_input_owner,
    "playerprefs": check_playerprefs,
    "filewrites": check_file_writes,
    "savekeys": check_save_keys,
    "fonts": check_fonts,
    "docrefs": check_doc_refs,
    "coderefs": check_code_citations,
    "versions": check_version_pins,
    "localization": check_localization,
    "locsources": check_localization_sources,
    "lockeys": check_localization_code_keys,
    "locinline": check_english_inline_punctuation,
    "narrative": check_superseded,
    "agents": check_agents_and_skills,
    "budget": check_budget,
    "knownissues": check_known_issues,
    "links": check_links,
    "conflicts": check_conflict_markers,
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
