#!/usr/bin/env python3
"""Static reachability of runtime C# code from the player's entry points.

The question it answers: could a player build ever execute this file? A
runtime file is *reachable* when a chain of type references leads to one of
its types from a root. The analysis is name-based and deliberately lenient:
anything that might be a reference counts as one, so a file reported as
unreachable has no plausible path from a root. Dead code hidden by a
coincidental name match (a false negative) is accepted; a false "unreachable"
report is not.

Nodes are the top-level types (class, struct, interface, enum, record) declared
in ``Assets/Game/Runtime/**/*.cs``; a partial type is one node spanning its
files. A type's text runs from the end of the previous top-level type in the
same file (so its attributes and the file's usings belong to it) to its
closing brace. Type A references type B when B's name occurs as a whole word
in A's code (comments removed) or inside one of A's string literals; the latter
covers string lookups such as ``Type.GetType("...")`` or ``AddComponent`` by
name. Extension-method names count as names of their static class, because a
call site need not spell the class. A file is reachable when any of its types
is; files that declare no type (``AssemblyInfo.cs``) are never reported.

Roots (the player build's entry points):

1. Types with a ``[RuntimeInitializeOnLoadMethod]`` that Unity calls in a
   player. A ``SubsystemRegistration`` hook that only resets static fields is
   *not* a root (it installs nothing and nearly every effect has one); a hook
   that subscribes an event (``+=``) or creates objects is.
2. MonoBehaviour / ScriptableObject scripts referenced by GUID (``m_Script`` or
   any ``guid:`` field that resolves to a runtime ``.cs.meta``) from
   - scenes listed and enabled in ``ProjectSettings/EditorBuildSettings.asset``,
   - every ``*.prefab`` / ``*.asset`` under ``Assets/`` (``Assets/Game`` and
     the ORK/Makinom data under ``Assets/Gaming Is Love``).
   The script's root is the type named like the file (Unity's rule), or every
   type in the file when none matches.
3. Runtime type names mentioned in that asset data: the plain text of the
   scanned scenes, prefabs, assets and ``*.json``/``*.txt`` files, plus the hex
   ``byteData`` blobs of ORK/Makinom data decoded to text, so a Makinom/ORK
   string reference to a component type keeps it alive.

Excluded from the roots: ``Assets/Game/Runtime/Sandbox/**`` code and the
``Assets/Game/Scenes/Sandbox/**`` scenes (the Echo Well trial). The sandbox
scene *is* enabled in the build settings, but the title never opens it; only
the editor or the ``-rpg-dev-trial`` switch does (``RpgDevTrialEntry``).
Sandbox types remain graph nodes (mainline code may reach them) but sandbox
files are not reported, since they have their own developer entry.
``Assets/Game/Tests`` and ``Assets/Game/Editor`` are not roots either: code
reached only from tests or editor tooling is unreachable for a player.

Usage:
    python3 tools/refactor/reachability.py                 # list unreachable files / types
    python3 tools/refactor/reachability.py --stats         # plus roots / counts on stderr
    python3 tools/refactor/reachability.py --why NAME      # root chain to a type
    python3 tools/refactor/reachability.py --check tools/refactor/unreachable_allowlist.txt

The output lists unreachable files, plus ``path::Type`` for an orphan top-level
type in a file that is otherwise reachable (so a new orphan class cannot hide
next to a live one). ``--check`` exits 1 when such an entry is missing from the
allowlist, or when an allowlisted entry is now reachable or no longer exists
(the list may only shrink), and 0 otherwise.
"""
from __future__ import annotations

import argparse
import binascii
import re
import sys
from collections import deque
from dataclasses import dataclass, field
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]

RUNTIME = "Assets/Game/Runtime"
SANDBOX_RUNTIME = "Assets/Game/Runtime/Sandbox/"
SANDBOX_SCENES = "Assets/Game/Scenes/Sandbox/"
NON_ROOT_PREFIXES = (SANDBOX_RUNTIME, SANDBOX_SCENES, "Assets/Game/Tests/", "Assets/Game/Editor/")
BUILD_SETTINGS = "ProjectSettings/EditorBuildSettings.asset"
DATA_SUFFIXES = (".prefab", ".asset", ".json", ".txt")

TYPE_DECL = re.compile(
    r"\b(?:class|struct|interface|enum|record)\s+(?!where\b|new\b|class\b|struct\b)([A-Za-z_]\w*)")
EXTENSION_METHOD = re.compile(
    r"\bstatic\s+[\w<>\[\],.?\s]+?\s([A-Za-z_]\w*)\s*(?:<[^>()]*>)?\s*\(\s*this\s")
IDENT = re.compile(r"[A-Za-z_]\w*")
RIOLM = re.compile(
    r"\[\s*(?:UnityEngine\.)?RuntimeInitializeOnLoadMethod(?:Attribute)?\s*(\([^)]*\))?\s*\]")
GUID_REF = re.compile(r"guid:\s*([0-9a-f]{32})")
META_GUID = re.compile(r"^guid:\s*([0-9a-f]{32})", re.M)
BYTE_DATA = re.compile(r"byteData:\s*([0-9a-fA-F]+)")
SCENE_ENTRY = re.compile(r"-\s*enabled:\s*(\d)\s*\n\s*path:\s*([^\n]+)")


# --------------------------------------------------------------------------
# C# lexing


def strip_csharp(src: str) -> tuple[str, str]:
    """Split C# source into two texts of the same length as ``src``.

    ``code`` keeps code characters and blanks comments and the contents of
    string/char literals (interpolation holes ``{...}`` stay code). ``lits``
    keeps only the contents of string literals. Both keep every line break."""
    kind = bytearray(len(src))  # 0 code, 1 string content, 2 blank
    CODE, LIT, BLANK = 0, 1, 2
    # stack entries: ["code", brace depth] or ["istr", verbatim]
    stack: list[list] = [["code", 0]]
    n = len(src)
    i = 0

    def mark(a: int, b: int, k: int) -> None:
        for p in range(a, min(b, n)):
            kind[p] = k

    while i < n:
        top = stack[-1]
        c = src[i]
        nxt = src[i + 1] if i + 1 < n else ""
        if top[0] == "istr":
            verbatim = top[1]
            if (c == "{" and nxt == "{") or (c == "}" and nxt == "}") \
                    or (verbatim and c == '"' and nxt == '"') or (not verbatim and c == "\\"):
                mark(i, i + 2, LIT); i += 2
            elif c == "{":
                kind[i] = BLANK
                stack.append(["code", 0]); i += 1
            elif c == '"' or (c == "\n" and not verbatim):
                kind[i] = BLANK
                stack.pop(); i += 1
            else:
                kind[i] = LIT; i += 1
            continue
        if c == "/" and nxt == "/":
            j = src.find("\n", i)
            j = n if j < 0 else j
            mark(i, j, BLANK); i = j
            continue
        if c == "/" and nxt == "*":
            j = src.find("*/", i + 2)
            j = n if j < 0 else j + 2
            mark(i, j, BLANK); i = j
            continue
        m = re.match(r'(\$@|@\$|\$|@)"', src[i:i + 3])
        if m:
            width = len(m.group(0))
            mark(i, i + width, BLANK)
            i += width
            if "$" in m.group(1):
                stack.append(["istr", "@" in m.group(1)])
                continue
            while i < n:  # plain verbatim string
                if src[i] == '"' and i + 1 < n and src[i + 1] == '"':
                    mark(i, i + 2, LIT); i += 2
                elif src[i] == '"':
                    kind[i] = BLANK; i += 1
                    break
                else:
                    kind[i] = LIT; i += 1
            continue
        if c == '"':
            kind[i] = BLANK
            i += 1
            while i < n and src[i] != '"' and src[i] != "\n":
                step = 2 if src[i] == "\\" else 1
                mark(i, i + step, LIT); i += step
            if i < n and src[i] == '"':
                kind[i] = BLANK; i += 1
            continue
        if c == "'":
            j = i + 1
            while j < n and src[j] != "'" and src[j] != "\n":
                j += 2 if src[j] == "\\" else 1
            mark(i, j + 1, BLANK); i = j + 1
            continue
        if c == "{":
            top[1] += 1
        elif c == "}":
            if top[1] == 0 and len(stack) > 1:
                kind[i] = BLANK
                stack.pop(); i += 1  # end of an interpolation hole
                continue
            top[1] -= 1
        i += 1

    code = "".join(ch if k == CODE or ch == "\n" else " " for ch, k in zip(src, kind))
    lits = "".join(ch if k == LIT or ch == "\n" else " " for ch, k in zip(src, kind))
    return code, lits


def top_level_type_spans(code: str) -> list[tuple[str, int, int]]:
    """(name, start, end) of each type declared directly in a namespace or at
    file scope. ``start`` is the end of the previous top-level type (or 0), so
    attributes and usings belong to the type; ``end`` is after its body."""
    decls = {m.start(): m.group(1) for m in TYPE_DECL.finditer(code)}
    spans: list[tuple[str, int, int]] = []
    kinds: list[bool] = []  # one per open brace: True for a namespace block
    last_stmt = 0
    prev_end = 0
    open_type: tuple[str, int, int] | None = None  # name, start, depth
    for idx, ch in enumerate(code):
        if open_type is None and idx in decls and all(kinds):
            open_type = (decls[idx], prev_end, len(kinds))
        if ch == "{":
            kinds.append(bool(re.search(r"\bnamespace\b", code[last_stmt:idx])))
            last_stmt = idx + 1
        elif ch == "}":
            if kinds:
                kinds.pop()
            last_stmt = idx + 1
            if open_type and len(kinds) == open_type[2]:
                spans.append((open_type[0], open_type[1], idx + 1))
                prev_end = idx + 1
                open_type = None
        elif ch == ";":
            last_stmt = idx + 1
            # `record R(int A);` or `enum`-less forward forms: a body-less type
            if open_type and len(kinds) == open_type[2]:
                spans.append((open_type[0], open_type[1], idx + 1))
                prev_end = idx + 1
                open_type = None
    if open_type:
        spans.append((open_type[0], open_type[1], len(code)))
    return spans


def top_level_types(code: str) -> list[str]:
    names: list[str] = []
    for name, _, _ in top_level_type_spans(code):
        if name not in names:
            names.append(name)
    return names


def _block_after(code: str, pos: int) -> str:
    """The brace-delimited body of the first block that opens after pos."""
    i = code.find("{", pos)
    if i < 0:
        return ""
    depth = 0
    for j in range(i, len(code)):
        if code[j] == "{":
            depth += 1
        elif code[j] == "}":
            depth -= 1
            if depth == 0:
                return code[i:j + 1]
    return code[i:]


def runtime_hook_positions(code: str) -> list[int]:
    """Positions of RuntimeInitializeOnLoadMethod hooks that do work in a
    player (see the module docstring, root 1)."""
    found = []
    for m in RIOLM.finditer(code):
        args = m.group(1) or ""
        body = _block_after(code, m.end())
        if "SubsystemRegistration" not in args or re.search(
                r"\+=|\bAddComponent\b|\bnew\s+GameObject\b|\bInstantiate\b", body):
            found.append(m.start())
    return found


# --------------------------------------------------------------------------
# Graph


@dataclass
class TypeNode:
    name: str
    files: set[str] = field(default_factory=set)
    words: set[str] = field(default_factory=set)
    aliases: set[str] = field(default_factory=set)
    runtime_root: bool = False


@dataclass
class SourceFile:
    path: str
    types: list[str]
    assembly_only: bool


def parse_source(path: str, text: str, nodes: dict[str, TypeNode]) -> SourceFile:
    """Add the file's top-level types to ``nodes`` (merging partial types)."""
    if text.startswith("﻿"):
        text = text[1:]
    code, lits = strip_csharp(text)
    hooks = runtime_hook_positions(code)
    names = []
    for name, start, end in top_level_type_spans(code):
        node = nodes.setdefault(name, TypeNode(name))
        node.files.add(path)
        span_code = code[start:end]
        node.words |= set(IDENT.findall(span_code)) | set(IDENT.findall(lits[start:end]))
        node.aliases |= set(EXTENSION_METHOD.findall(span_code))
        if any(start <= h < end for h in hooks):
            node.runtime_root = True
        if name not in names:
            names.append(name)
    return SourceFile(path=path, types=names,
                      assembly_only=not names and bool(re.search(r"\[\s*assembly\s*:", code)))


def build_name_index(nodes: dict[str, TypeNode]) -> dict[str, set[str]]:
    """Referencable name (type or extension method) -> type nodes."""
    index: dict[str, set[str]] = {}
    for node in nodes.values():
        for name in {node.name} | node.aliases:
            index.setdefault(name, set()).add(node.name)
    return index


def build_edges(nodes: dict[str, TypeNode]) -> dict[str, set[str]]:
    index = build_name_index(nodes)
    edges: dict[str, set[str]] = {}
    for node in nodes.values():
        targets: set[str] = set()
        for word in node.words & index.keys():
            targets |= index[word]
        targets.discard(node.name)
        edges[node.name] = targets
    return edges


def walk(edges: dict[str, set[str]], roots) -> dict[str, str | None]:
    """Breadth-first walk; returns reached node -> the node it was reached from."""
    parent: dict[str, str | None] = {r: None for r in sorted(roots) if r in edges}
    queue = deque(parent)
    while queue:
        cur = queue.popleft()
        for nxt in sorted(edges.get(cur, ())):
            if nxt not in parent:
                parent[nxt] = cur
                queue.append(nxt)
    return parent


# --------------------------------------------------------------------------
# Repository scan


def rel(path: Path, root: Path) -> str:
    return path.relative_to(root).as_posix()


def build_scenes(root: Path) -> list[str]:
    """Enabled scene paths from the build settings, in order."""
    path = root / BUILD_SETTINGS
    if not path.exists():
        return []
    text = path.read_text(encoding="utf-8")
    return [m.group(2).strip() for m in SCENE_ENTRY.finditer(text) if m.group(1) == "1"]


def decode_byte_data(text: str) -> str:
    """Decode ORK/Makinom ``byteData`` hex blobs so their strings can be searched."""
    out = []
    for m in BYTE_DATA.finditer(text):
        blob = m.group(1)
        blob = blob[:len(blob) - len(blob) % 2]
        try:
            out.append(binascii.unhexlify(blob).decode("latin-1"))
        except (binascii.Error, ValueError):
            continue
    return "\n".join(out)


@dataclass
class Analysis:
    nodes: dict[str, TypeNode]
    files: dict[str, SourceFile]
    roots: dict[str, list[str]]  # type -> reasons
    parent: dict[str, str | None]
    scenes: list[str]

    def file_reachable(self, path: str) -> bool:
        f = self.files[path]
        return not f.types or any(t in self.parent for t in f.types)

    @property
    def unreachable(self) -> list[str]:
        return sorted(p for p in self.files
                      if not p.startswith(SANDBOX_RUNTIME) and not self.file_reachable(p))

    @property
    def unreachable_types_in_reachable_files(self) -> list[str]:
        """``path::Type`` for an orphan type that shares a file with a reachable one."""
        out = []
        for p, f in self.files.items():
            if p.startswith(SANDBOX_RUNTIME) or not self.file_reachable(p):
                continue
            out += [f"{p}::{t}" for t in f.types if t not in self.parent]
        return sorted(out)

    @property
    def unreachable_items(self) -> list[str]:
        """What the allowlist ratchets: unreachable files plus orphan types in
        reachable files (so a new orphan class cannot hide in a live file)."""
        return sorted(self.unreachable + self.unreachable_types_in_reachable_files)

    def chain(self, name: str) -> list[str]:
        if name not in self.parent:
            return []
        out = [name]
        while self.parent[out[-1]] is not None:
            out.append(self.parent[out[-1]])
        return out


def analyze(root: Path = ROOT) -> Analysis:
    root = Path(root)
    nodes: dict[str, TypeNode] = {}
    files: dict[str, SourceFile] = {}
    guid_to_file: dict[str, str] = {}
    for path in sorted((root / RUNTIME).rglob("*.cs")):
        p = rel(path, root)
        files[p] = parse_source(p, path.read_text(encoding="utf-8", errors="replace"), nodes)
        meta = path.with_name(path.name + ".meta")
        if meta.exists():
            m = META_GUID.search(meta.read_text(encoding="utf-8", errors="replace"))
            if m:
                guid_to_file[m.group(1)] = p

    def mainline(name: str) -> bool:
        return any(not f.startswith(SANDBOX_RUNTIME) for f in nodes[name].files)

    roots: dict[str, list[str]] = {}

    def add_root(name: str, reason: str) -> None:
        if mainline(name):
            roots.setdefault(name, []).append(reason)

    for node in nodes.values():
        if node.runtime_root:
            add_root(node.name, "RuntimeInitializeOnLoadMethod")

    scenes = [s for s in build_scenes(root) if not s.startswith(NON_ROOT_PREFIXES)]
    data_files = [root / s for s in scenes if (root / s).exists()]
    for path in sorted((root / "Assets").rglob("*")):
        if not path.is_file() or not path.name.endswith(DATA_SUFFIXES):
            continue
        p = rel(path, root)
        if p.startswith(NON_ROOT_PREFIXES) or p.startswith(RUNTIME + "/"):
            continue
        data_files.append(path)

    for path in data_files:
        p = rel(path, root)
        text = path.read_text(encoding="utf-8", errors="replace")
        for g in sorted(set(GUID_REF.findall(text))):
            script = guid_to_file.get(g)
            if not script:
                continue
            types = files[script].types
            stem = Path(script).stem
            for name in [stem] if stem in types else types:
                add_root(name, f"script guid in {p}")
        mentioned = set(IDENT.findall(text)) | set(IDENT.findall(decode_byte_data(text)))
        for name in sorted(mentioned & nodes.keys()):
            if not any(r.startswith("script guid") for r in roots.get(name, [])):
                add_root(name, f"name mentioned in {p}")

    parent = walk(build_edges(nodes), roots)
    return Analysis(nodes=nodes, files=files, roots=roots, parent=parent, scenes=scenes)


def read_allowlist(path: Path) -> list[str]:
    entries = []
    for line in path.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if line and not line.startswith("#"):
            entries.append(line)
    return entries


def check(analysis: Analysis, allowlist: list[str], root: Path = ROOT) -> list[str]:
    """Allowlist entries are runtime paths, or ``path::Type`` for an orphan type
    inside an otherwise reachable file."""
    problems = []
    allowed = set(allowlist)
    unreachable = set(analysis.unreachable_items)
    for item in analysis.unreachable_items:
        if item not in allowed:
            what = "type" if "::" in item else "file"
            problems.append(f"new unreachable runtime {what} (wire it into the player flow, "
                            f"or delete it): {item}")
    for item in sorted(allowed):
        path, _, type_name = item.partition("::")
        exists = (Path(root) / path).exists() and (
            not type_name or type_name in analysis.files.get(path, SourceFile(path, [], False)).types)
        if not exists:
            problems.append(f"stale allowlist entry, no longer exists (remove the line): {item}")
        elif item not in unreachable:
            problems.append(f"stale allowlist entry, now reachable (remove the line): {item}")
    if allowlist != sorted(allowlist) or len(allowlist) != len(allowed):
        problems.append("allowlist must be sorted and free of duplicates")
    return problems


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--check", metavar="ALLOWLIST",
                        help="fail on unreachable files missing from ALLOWLIST, or stale entries")
    parser.add_argument("--stats", action="store_true", help="print roots and counts to stderr")
    parser.add_argument("--why", metavar="TYPE", action="append", default=[],
                        help="print the reference chain from a root to TYPE")
    parser.add_argument("--root", default=str(ROOT), help=argparse.SUPPRESS)
    args = parser.parse_args(argv)
    root = Path(args.root)
    analysis = analyze(root)
    for name in args.why:
        chain = analysis.chain(name)
        print(" <- ".join(chain) if chain else f"{name}: unreachable (or not a runtime type)")
    if args.why:
        return 0
    if args.stats:
        err = sys.stderr
        lines = sum(len((root / p).read_text(encoding="utf-8", errors="replace").splitlines())
                    for p in analysis.unreachable)
        print(f"scenes used as roots: {', '.join(analysis.scenes) or '(none)'}", file=err)
        for name in sorted(analysis.roots):
            print(f"root {name}: {'; '.join(analysis.roots[name][:2])}", file=err)
        for item in analysis.unreachable_types_in_reachable_files:
            print(f"unreachable type in a reachable file: {item}", file=err)
        mainline = [p for p in analysis.files if not p.startswith(SANDBOX_RUNTIME)]
        print(f"runtime files outside Sandbox: {len(mainline)}; root types: {len(analysis.roots)}; "
              f"unreachable: {len(analysis.unreachable)} files, {lines} lines; "
              f"orphan types in reachable files: {len(analysis.unreachable_types_in_reachable_files)}",
              file=err)
    if args.check:
        problems = check(analysis, read_allowlist(Path(args.check)), root)
        for problem in problems:
            print(problem)
        if problems:
            return 1
        print(f"reachability: OK ({len(analysis.unreachable_items)} allowlisted unreachable entries)")
        return 0
    for item in analysis.unreachable_items:
        print(item)
    return 0


if __name__ == "__main__":
    sys.exit(main())
