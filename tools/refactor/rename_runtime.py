#!/usr/bin/env python3
"""Manifest-driven, idempotent project rename for the Unity game tree.

The manifest (default tools/refactor/rename_manifest.json) keeps the
technical-director keys verbatim (semantics, moves, strings, identifiers,
post_script_manual, allowlist_residue) plus a "supplements" block with
additions found while implementing it. This script owns the mechanism:

* every file gets exactly one destination; moves use ``git mv`` and always
  carry the ``.meta`` sidecar (GUID unchanged). Folders created by the rename
  get a deterministic folder ``.meta`` (same GUID on every branch that runs the
  same manifest); folders emptied by it have their ``.meta`` retired;
* text is rewritten byte-exactly (UTF-8, BOM, line endings preserved), in two
  phases: strings/paths first, then identifiers; in C# the exact/prefix string
  rules only touch string literals and comments; GUID/fileID references are
  never edited;
* checks run after every mode and a failure exits non-zero.

Modes
  --apply     rename the current work tree (idempotent: a second run changes nothing).
  --check     read-only; fails while anything is still pending or a check fails.
              With --baseline REV it also compares GUIDs, sprite tables, YAML
              references, preserved strings and the CI test list with REV.
  --migrate   for a branch cut from an older dev: also places files the branch
              added under the old folders (by the same rules), tolerates rules
              whose source the branch does not have, and drops identical
              duplicates. Recipe in tools/refactor/README.md (take this tool
              from the rename commit first).
  --reverse   undo an uncommitted rename against --baseline REV (default HEAD):
              only if every renamed file is still exactly the forward result;
              otherwise the edited files are listed and nothing is changed.

Requires Python 3.12 or newer (checked at start); only the standard library is used.
"""

import argparse
import hashlib
import importlib.util
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
from collections import Counter, defaultdict
from pathlib import Path, PurePosixPath

DEFAULT_MANIFEST = "tools/refactor/rename_manifest.json"
# Python 3.12+ tokenizes f-strings into pieces (PEP 701); python_literal_mask relies on it
# to treat the {expressions} of an f-string as code. Older versions would silently
# leave identifiers inside f-string expressions unrenamed, so the script refuses to run.
MIN_PYTHON = (3, 12)
ALWAYS_EXCLUDE = (".git/**", "tools/refactor/**")
OLD_ROOT = "Assets/Game/Soundwell"
YAML_REF_RE = re.compile(r"\{fileID:\s*(-?\d+),\s*guid:\s*([0-9a-fA-F]{32})")
GUID_RE = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.MULTILINE)
SOUNDWELL_TOKEN = re.compile(r"(?<![A-Za-z0-9_])[A-Za-z0-9_]*[Ss][Oo][Uu][Nn][Dd][Ww][Ee][Ll][Ll][A-Za-z0-9_]*(?![A-Za-z0-9_])")
RESIDUE_RE = re.compile(r"soundwell", re.IGNORECASE)
DEFAULT_UNITY_BASES = (
    "MonoBehaviour", "ScriptableObject", "StateMachineBehaviour", "UIBehaviour",
    "Graphic", "MaskableGraphic", "Selectable", "BaseMeshEffect", "LayoutGroup",
    "HorizontalOrVerticalLayoutGroup", "EditorWindow", "ScriptableWizard",
)
FOLDER_META = ("fileFormatVersion: 2\nguid: {guid}\nfolderAsset: yes\nDefaultImporter:\n"
               "  externalObjects: {{}}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n")
SCRIPT_META = ("fileFormatVersion: 2\nguid: {guid}\nMonoImporter:\n  externalObjects: {{}}\n"
               "  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n"
               "  icon: {{instanceID: 0}}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n")
UNITY_YAML_SUFFIXES = (".unity", ".prefab", ".asset", ".mat", ".controller", ".anim", ".mixer",
                       ".spriteatlasv2", ".overrideController", ".playable", ".preset")


class RenameError(Exception):
    pass


# ------------------------------------------------------------------ helpers

def glob_to_regex(pattern):
    out, i = [], 0
    while i < len(pattern):
        if pattern.startswith("**/", i):
            out.append("(?:.*/)?")
            i += 3
        elif pattern.startswith("**", i):
            out.append(".*")
            i += 2
        elif pattern[i] == "*":
            out.append("[^/]*")
            i += 1
        elif pattern[i] == "?":
            out.append("[^/]")
            i += 1
        else:
            out.append(re.escape(pattern[i]))
            i += 1
    return re.compile("^" + "".join(out) + "$")


class PathFilter:
    def __init__(self, include=None, exclude=None):
        self.include = [glob_to_regex(p) for p in (include or [])]
        self.exclude = [glob_to_regex(p) for p in (exclude or [])]

    def __call__(self, path):
        if self.include and not any(r.match(path) for r in self.include):
            return False
        return not any(r.match(path) for r in self.exclude)


def git(root, *args, input_bytes=None, check=True):
    proc = subprocess.run(["git", *args], cwd=root, input=input_bytes,
                          stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    if check and proc.returncode != 0:
        raise RenameError("git %s failed: %s" % (" ".join(args[:4]),
                                                  proc.stderr.decode("utf-8", "replace").strip()))
    return proc.stdout


def decode_text(data):
    if data is None or b"\0" in data[:8192]:
        return None
    try:
        return data.decode("utf-8")
    except UnicodeDecodeError:
        return None


def meta_guid(text):
    m = GUID_RE.search(text or "")
    return m.group(1).lower() if m else None


def stable_guid(kind, path):
    return hashlib.md5(("rpg-rename-%s:%s" % (kind, path)).encode("utf-8")).hexdigest()


def needs_meta(path):
    return path.startswith("Assets/") and not path.endswith(".meta")


def parent_dirs(path):
    parts = path.split("/")[:-1]
    return ["/".join(parts[:i]) for i in range(1, len(parts) + 1)]


def is_unity_yaml(path, text):
    return text is not None and path.endswith(UNITY_YAML_SUFFIXES) and text.startswith("%YAML")


# ------------------------------------------------------------------ trees

class Tree:
    """Read-only view of a work tree or a git revision."""

    def __init__(self, files, reader, tracked):
        self.files = set(files)
        self.tracked = set(tracked)
        self._reader = reader
        self._cache = {}

    def read(self, path):
        if path not in self._cache:
            self._cache[path] = self._reader(path)
        return self._cache[path]

    def text(self, path):
        return decode_text(self.read(path)) if path in self.files else None

    @classmethod
    def worktree(cls, root):
        tracked = [p for p in git(root, "ls-files", "-z").decode("utf-8").split("\0") if p]
        untracked = [p for p in git(root, "ls-files", "-o", "--exclude-standard", "-z")
                     .decode("utf-8").split("\0") if p]
        files = {p for p in tracked + untracked if os.path.isfile(os.path.join(root, p))}

        def reader(path):
            with open(os.path.join(root, path), "rb") as handle:
                return handle.read()
        return cls(files, reader, [p for p in tracked if p in files])

    @classmethod
    def revision(cls, root, rev):
        blobs = {}
        for entry in git(root, "ls-tree", "-r", "-z", rev).decode("utf-8").split("\0"):
            if entry:
                meta, path = entry.split("\t", 1)
                mode, kind, sha = meta.split()
                if kind == "blob" and mode != "120000":
                    blobs[path] = sha
        data, order = {}, sorted(blobs)
        if order:
            out = git(root, "cat-file", "--batch",
                      input_bytes="".join(blobs[p] + "\n" for p in order).encode())
            pos = 0
            for path in order:
                end = out.index(b"\n", pos)
                size = int(out[pos:end].split()[2])
                data[path] = out[end + 1:end + 1 + size]
                pos = end + 1 + size + 1
        return cls(data.keys(), data.__getitem__, data.keys())

    def snapshot(self):
        """Read every file now, so the tree stays valid after the work tree changes."""
        for path in self.files:
            self.read(path)
        return self

    def materialize(self, paths, target):
        for path in paths:
            if path in self.files:
                dest = os.path.join(target, path)
                os.makedirs(os.path.dirname(dest), exist_ok=True)
                with open(dest, "wb") as handle:
                    handle.write(self.read(path))


# ------------------------------------------------------------------ manifest

class Manifest:
    def __init__(self, data, path):
        self.raw = data
        self.path = path
        sem = data["semantics"]
        sup = data.get("supplements", {})
        self.sup = sup
        allow = [a for a in data.get("allowlist_residue", []) if "/" in a and " " not in a]
        include = list(sem["scope"]) + list(sup.get("extra_scope", []))
        exclude = list(sem.get("exclude", [])) + list(sup.get("exclude_scope", [])) + list(ALWAYS_EXCLUDE)
        self.scope = PathFilter(include, exclude)
        self.residue_scope = PathFilter(include, exclude + allow)
        self.residue_allow = [re.compile(r) for r in sup.get("residue_allow_regex", [])]
        moves = data["moves"]
        self.cs_rules = [(re.compile(r["regex"]), r["to_dir"]) for r in moves["cs_rules"]]
        self.folder_meta = {k: v for k, v in moves.get("folder_meta", {}).items() if k.endswith(".meta")}
        self.explicit = moves.get("explicit", [])
        self.remove_empty_dirs = moves.get("remove_empty_dirs", [])
        self.m_name_only = set(sup.get("m_name_only", []))
        self.split_types = sup.get("split_types", [])
        checks = sup.get("checks", {})
        self.external_assemblies = set(checks.get("external_assemblies", []))
        self.class_file_paths = PathFilter(checks.get("class_file_paths", ["Assets/Game/**/*.cs"]))
        self.class_file_exceptions = set(checks.get("class_file_exceptions", []))
        self.unity_bases = set(checks.get("unity_bases", DEFAULT_UNITY_BASES))
        self.preserve = [(p, re.compile(p)) for p in checks.get("preserve_regex", [])]
        self.collect_script = checks.get("collect_script", "tools/collect_unity_p0.py")
        self.collect_test_root = checks.get("collect_test_root", "Assets/Game/Tests")
        self.lowercase_context = sup.get("lowercase_fallback", "context") == "context"

        ids = data["identifiers"]
        self.dotted, self.exact = {}, {}
        for item in ids.get("exact", []):
            (self.dotted if "." in item["from"] else self.exact)[item["from"]] = item["to"]
        sup_ids = sup.get("identifiers", {})
        # Supplement exact names override the TD's types_expanded expectation for that name.
        self.overrides = {item["from"]: item["to"] for item in sup_ids.get("exact", [])}
        for item in sup_ids.get("exact", []):
            (self.dotted if "." in item["from"] else self.exact)[item["from"]] = item["to"]
        # Path-scoped token mappings: (from, to, PathFilter); matched on the file's old or new path.
        self.scoped_ids = [(item["from"], item["to"], PathFilter(item["paths"]), item.get("code_only", False))
                           for item in sup_ids.get("scoped", [])]
        self.generic = sorted(ids.get("generic_prefix", {}).get("G", []), key=len, reverse=True)
        self.types_expanded = ids.get("types_expanded", {})

        self.string_rules = []   # (kind, from, to, PathFilter|None, note)
        disabled = {d["from"] for d in sup.get("disable_strings", [])}
        for item in data.get("strings", []):
            kind = item.get("kind", "exact")
            if item["from"] in disabled:
                continue
            if kind == "player_copy":
                if not sup.get("player_copy"):
                    raise RenameError("strings has a player_copy entry but supplements.player_copy is empty")
                continue
            if item.get("only") == "Resources.Load argument":
                pattern = r'(Resources\.Load(?:All)?\s*(?:<[^>]*>)?\s*\(\s*)"%s"' % re.escape(item["from"])
                self.string_rules.append(("regex", pattern, r'\g<1>"%s"' % item["to"], None, "Resources.Load"))
                continue
            self.string_rules.append((kind, item["from"], item["to"], None, item.get("note", "")))
        for group in ("strings", "player_copy"):
            for item in sup.get(group, []):
                scope = PathFilter(item["paths"]) if item.get("paths") else None
                self.string_rules.append((item.get("kind", "exact"), item["from"], item["to"], scope,
                                          item.get("note", group)))
        self.folder_paths = [(f["from"], f["to"]) for f in sup.get("folder_paths", [])]
        # Spans that name things the rename does not touch (paths into excluded folders,
        # historical branch names): left byte-identical by every phase and by the residue check.
        # "always": protect the span even when it does not mention the old name
        # (for example a checksummed fixture that holds old save keys).
        self.protect = [(re.compile(item["regex"]), PathFilter(item["paths"]) if item.get("paths") else None,
                         bool(item.get("always")))
                        for item in sup.get("protect", [])]

    def protected(self, path, origin=None):
        return [(rx, always) for rx, scope, always in self.protect
                if scope is None or scope(path) or (origin is not None and scope(origin))]

    def hide_protected(self, path, text, origin=None):
        """Replace protected spans that mention the old name by NUL-delimited placeholders."""
        saved = []
        if "\0" in text:
            return text, saved
        for rx, always in self.protected(path, origin):
            def hide(mt, always=always):
                if not always and not RESIDUE_RE.search(mt.group(0)):
                    return mt.group(0)
                saved.append(mt.group(0))
                return "\0%d\0" % (len(saved) - 1)
            text = rx.sub(hide, text)
        return text, saved

    @staticmethod
    def restore_protected(text, saved):
        if not saved:
            return text
        return re.sub(r"\0(\d+)\0", lambda mt: saved[int(mt.group(1))], text)

    @classmethod
    def load(cls, path):
        with open(path, "r", encoding="utf-8") as handle:
            return cls(json.load(handle), path)


# ------------------------------------------------------------------ identifiers

class IdentifierMap:
    def __init__(self, manifest):
        self.m = manifest
        self.module_aliases = {}   # moved Python modules: old import name -> new import name
        self.dotted_re = re.compile(r"(?<![\w.])(%s)(?![\w])" % "|".join(
            re.escape(k) for k in sorted(manifest.dotted, key=len, reverse=True))) if manifest.dotted else None

    def map_token(self, token, prev_char="", next_char="", paths=(), in_code=lambda: True):
        m = self.m
        for old, new, scope, code_only in m.scoped_ids:
            if token == old and any(p and scope(p) for p in paths) and (not code_only or in_code()):
                return new
        if token in m.exact:
            return m.exact[token]
        if token in self.module_aliases:
            return self.module_aliases[token]
        if token.startswith("Soundwell"):
            rest = token[len("Soundwell"):]
            for g in m.generic:
                if rest.startswith(g):
                    return "Rpg" + rest
        out = token.replace("SOUNDWELL", "ECHO_WELL").replace("Soundwell", "EchoWell")
        if "soundwell" in out:
            lower = "echoWell"
            if m.lowercase_context:
                if "_" in token and token == token.lower():
                    lower = "echo_well"
                elif token == "soundwell" and "-" in (prev_char, next_char):
                    lower = "echo-well"
            out = out.replace("soundwell", lower)
        return out

    def file_name(self, name):
        """Identifier phase applied to a file name (dotted names first)."""
        if self.dotted_re:
            name = self.dotted_re.sub(lambda mt: self.m.dotted[mt.group(1)], name)
        return SOUNDWELL_TOKEN.sub(lambda mt: self.map_token(mt.group(0)), name)


# ------------------------------------------------------------------ move planning

class Plan:
    def __init__(self):
        self.moves = []          # (src, dst)
        self.drops = []          # identical duplicates removed in migrate mode
        self.created = {}        # new path -> content (folder / split-script metas)
        self.retired = {}        # retired folder meta -> guid
        self.mapping = {}        # final path -> original path (None for created)
        self.notes = []
        self.errors = []


def _format_dir(template, match):
    return re.sub(r"\{(\d+)\}", lambda g: match.group(int(g.group(1))), template)


def plan_moves(manifest, ids, tree, mode):
    plan = Plan()
    dest = {}     # src -> (dst, reason)

    def assign(src, dst, reason):
        if src in dest and dest[src][0] != dst:
            plan.errors.append("two destinations for %s: %s (%s) and %s (%s)"
                               % (src, dest[src][0], dest[src][1], dst, reason))
            return
        dest[src] = (dst, reason)

    files = tree.files
    # 1. cs_rules: files directly under the old runtime folder (first match wins).
    for path in sorted(files):
        if not path.startswith(OLD_ROOT + "/") or path.endswith(".meta"):
            continue
        name = path[len(OLD_ROOT) + 1:]
        if "/" in name:
            continue  # sub-folders must be covered by explicit rules (checked below)
        for regex, to_dir in manifest.cs_rules:
            match = regex.match(name)
            if match:
                assign(path, _format_dir(to_dir, match) + "/" + ids.file_name(name), "cs_rules " + regex.pattern)
                break
        else:
            plan.errors.append("no cs_rules match for %s" % path)
    # 2. folder meta reuse.
    for src, dst in manifest.folder_meta.items():
        if src in files:
            assign(src, dst, "folder_meta")
    # 3. explicit rules.
    for rule in manifest.explicit:
        if "from" in rule:
            sources = [rule["from"]] if rule["from"] in files else []
            if not sources:
                if rule["to"] in files or mode in ("migrate", "check"):
                    continue
                plan.errors.append("explicit move source missing and target absent: %s" % rule["from"])
                continue
            for src in sources:
                assign(src, rule["to"], "explicit")
            continue
        regex = glob_to_regex(rule["from_glob"])
        for src in sorted(p for p in files if regex.match(p) and not p.endswith(".meta")):
            directory, name = src.rsplit("/", 1)
            rename = rule.get("rename")
            if rename == "identifiers":
                new_name = ids.file_name(name)
            elif rename:
                old, new = [s.strip() for s in rename.split("->")]
                new_name = name.replace(old, new, 1)
            else:
                new_name = name
            to_dir = directory if rule["to_dir"].startswith("(same") else rule["to_dir"]
            if to_dir + "/" + new_name != src:
                assign(src, to_dir + "/" + new_name, "explicit glob " + rule["from_glob"])
    # 4. .meta sidecars travel with their asset.
    for src, (dst, reason) in list(dest.items()):
        if needs_meta(src):
            if src + ".meta" not in files:
                plan.errors.append("asset without .meta: %s" % src)
            else:
                assign(src + ".meta", dst + ".meta", reason)
    # 5. every file under a folder that must end up empty needs a destination.
    for folder in manifest.remove_empty_dirs:
        for path in sorted(files):
            if path.startswith(folder + "/") and path not in dest:
                sub = path[:-len(".meta")] if path.endswith(".meta") else None
                if sub and any(p.startswith(sub + "/") for p in files):
                    continue  # sub-folder meta, retired below
                plan.errors.append("no destination for %s (folder %s must be emptied)" % (path, folder))
    # 6. collisions and one-to-one targets.
    targets = defaultdict(list)
    for src, (dst, _) in dest.items():
        targets[dst].append(src)
    for dst, sources in targets.items():
        if len(sources) > 1:
            plan.errors.append("several files would move to %s: %s" % (dst, sources))
        elif dst in files and dst not in dest:
            if mode == "migrate" and tree.read(dst) == tree.read(sources[0]):
                plan.drops.append(sources[0])
            else:
                plan.errors.append("target already exists: %s (from %s)" % (dst, sources[0]))
    state = {p: p for p in files}
    for src, (dst, _) in sorted(dest.items()):
        if src in plan.drops:
            del state[src]
            continue
        plan.moves.append((src, dst))
    for src, dst in plan.moves:
        state.pop(src)
    for src, dst in plan.moves:
        state[dst] = src
    # 7. folder metas: retire emptied folders, create metas for new folders.
    before_dirs = {d for p in files for d in parent_dirs(p)}
    after_dirs = {d for p in state for d in parent_dirs(p)}
    for d in sorted(before_dirs - after_dirs | {d for d in before_dirs if d + ".meta" in state},
                    key=lambda x: -x.count("/")):
        meta = d + ".meta"
        if meta in state and state[meta] == meta and d.startswith("Assets/") \
                and not any(p.startswith(d + "/") for p in state):
            plan.retired[meta] = meta_guid(tree.text(meta))
            del state[meta]
    after_dirs = {d for p in state for d in parent_dirs(p)}
    for d in sorted(after_dirs - before_dirs):
        if d.startswith("Assets/") and d + ".meta" not in state:
            plan.created[d + ".meta"] = FOLDER_META.format(guid=stable_guid("folder", d))
            state[d + ".meta"] = None
    plan.mapping = state
    return plan


def execute_moves(root, plan, tracked):
    tracked = set(tracked)
    groups = defaultdict(list)
    singles = []
    for src, dst in plan.moves:
        if src in tracked and os.path.basename(src) == os.path.basename(dst):
            groups[os.path.dirname(dst)].append(src)
        else:
            singles.append((src, dst))
    for dst_dir, sources in sorted(groups.items()):
        os.makedirs(os.path.join(root, dst_dir), exist_ok=True)
        for i in range(0, len(sources), 200):
            git(root, "mv", "--", *sources[i:i + 200], dst_dir + "/")
    for src, dst in singles:
        os.makedirs(os.path.dirname(os.path.join(root, dst)), exist_ok=True)
        if src in tracked:
            git(root, "mv", "--", src, dst)
        else:
            os.replace(os.path.join(root, src), os.path.join(root, dst))
    for src in plan.drops:
        if src in tracked:
            git(root, "rm", "-q", "--", src)
        else:
            os.remove(os.path.join(root, src))
    for meta in plan.retired:
        if meta in tracked:
            git(root, "rm", "-q", "--", meta)
        elif os.path.exists(os.path.join(root, meta)):
            os.remove(os.path.join(root, meta))
    for src, _ in plan.moves:
        d = os.path.dirname(os.path.join(root, src))
        while os.path.abspath(d) != os.path.abspath(root):
            try:
                os.rmdir(d)
            except OSError:
                break
            d = os.path.dirname(d)


# ------------------------------------------------------------------ text transform

class Transformer:
    def __init__(self, manifest, plan):
        self.m = manifest
        self.ids = IdentifierMap(manifest)
        self.plan = plan
        self.path_rules = {}
        if plan is not None:
            for src, dst in plan.moves:
                self.path_rules[src] = dst
                if src.endswith(".py"):
                    old_mod, new_mod = PurePosixPath(src).stem, PurePosixPath(dst).stem
                    if old_mod != new_mod:
                        self.ids.module_aliases[old_mod] = new_mod
        for src, dst in manifest.folder_paths:
            self.path_rules.setdefault(src, dst)
        self._phase1 = {}
        self.pairs = Counter()   # (phase, old, new) -> count
        self.code_edits = defaultdict(set)   # .cs path -> {(kind, from, to)} explicit rules that edited code
        anchors = {"soundwell"} | {r[1].lower() for r in manifest.string_rules if r[0] != "regex"}
        anchors = {a for a in anchors if not any(b != a and b in a for b in anchors)}
        # Regex string rules must contain "soundwell" (checked) so this prefilter is exact.
        for rule in manifest.string_rules:
            if rule[0] == "regex" and "soundwell" not in rule[1].lower():
                raise RenameError("regex string rules must mention soundwell: %r" % rule[1])
        self.trigger = re.compile("|".join(re.escape(a) for a in sorted(anchors)), re.IGNORECASE)

    def _paths(self):
        if not hasattr(self, "_path_lengths"):
            self._path_lengths = sorted({len(k) for k in self.path_rules}, reverse=True)
            self._path_starts = re.compile(r"(?<![\w])(?:%s)" % "|".join(sorted(
                {re.escape(k.split("/", 1)[0] + "/") for k in self.path_rules}))) if self.path_rules else None
        return self._path_lengths, self._path_starts

    def path_pass(self, text, record=True):
        """Rewrite moved file / folder paths (longest source first at each position)."""
        lengths, starts = self._paths()
        if starts is None:
            return text
        out, last, pos = [], 0, 0
        while True:
            mt = starts.search(text, pos)
            if not mt:
                break
            s = mt.start()
            hit = None
            for length in lengths:
                cand = text[s:s + length]
                if cand in self.path_rules and not re.match(r"\w", text[s + length:s + length + 1]):
                    hit = cand
                    break
            if hit is None:
                pos = s + 1
                continue
            new = self.path_rules[hit]
            out.append(text[last:s])
            out.append(new)
            if record:
                self.pairs[("paths", hit, new)] += 1
            last = pos = s + len(hit)
        if not out:
            return text
        out.append(text[last:])
        return "".join(out)

    def _phase1_for(self, path, origin=None):
        key = tuple(i for i, r in enumerate(self.m.string_rules)
                    if r[3] is None or r[3](path) or (origin is not None and r[3](origin)))
        if key not in self._phase1:
            entries = []
            for i in key:
                kind, old, new, _, _ = self.m.string_rules[i]
                if kind == "exact":
                    entries.append((len(old), r"(?<![\w])%s(?![\w])" % re.escape(old), ("exact", old, new)))
                elif kind == "prefix":
                    entries.append((len(old), r"(?<![\w.\-])%s" % re.escape(old), ("prefix", old, new)))
                elif kind == "literal":
                    entries.append((len(old), re.escape(old), ("literal", old, new)))
                elif kind == "regex":
                    entries.append((10 ** 6, old, ("regex", old, new)))
                else:
                    raise RenameError("unknown string rule kind %r" % kind)
            entries.sort(key=lambda e: -e[0])
            alts = ["(?P<g%d>%s)" % (n, e[1]) for n, e in enumerate(entries)]
            self._phase1[key] = (re.compile("|".join(alts)) if alts else None, [e[2] for e in entries])
        return self._phase1[key]

    def phase1(self, path, text, record=True, origin=None):
        """Strings phase: moved paths first, then the string rules (longest first).
        A rule's "paths" may name the file before or after the move."""
        text = self.path_pass(text, record)
        combined, table = self._phase1_for(path, origin)
        if combined is None:
            return text
        csharp = path.endswith(".cs")
        mask = []

        def in_literal(s, e):
            # exact / prefix rules are string rules: in C# they may only touch string
            # literals and comments, never code (a local `soundwell.X` is an identifier).
            if not mask:
                mask.append(literal_mask(text))
            return mask[0].find(0, s, e) < 0

        def repl(mt):
            kind, old, new = table[int(mt.lastgroup[1:])]
            if csharp and kind in ("exact", "prefix") and not in_literal(*mt.span()):
                return mt.group(0)
            if csharp and kind in ("literal", "regex") and record and not in_literal(*mt.span()):
                self.code_edits[path].add((kind, old, new))
            if kind == "regex":
                out = re.compile(old).match(mt.string, mt.start()).expand(new)
            elif kind == "prefix":
                out = new + mt.group(0)[len(old):]
            else:
                out = new
            if record and out != mt.group(0):
                self.pairs[("strings", mt.group(0), out)] += 1
            return out
        return combined.sub(repl, text)

    def phase2(self, path, text, record=True, origin=None):
        ids = self.ids
        if ids.dotted_re:
            def dotted(mt):
                out = self.m.dotted[mt.group(1)]
                if record:
                    self.pairs[("identifiers", mt.group(1), out)] += 1
                return out
            text = ids.dotted_re.sub(dotted, text)

        mask = []

        def in_code(s):
            if not mask:
                mask.append(literal_mask(text) if path.endswith(".cs") else
                            python_literal_mask(text) if path.endswith(".py") else bytearray(len(text)))
            return not mask[0][s]

        def token(mt):
            s, e = mt.span()
            prev_char = mt.string[s - 1] if s else ""
            next_char = mt.string[e] if e < len(mt.string) else ""
            out = ids.map_token(mt.group(0), prev_char, next_char, (path, origin), lambda: in_code(s))
            if record and out != mt.group(0):
                self.pairs[("identifiers", mt.group(0), out)] += 1
            return out
        return SOUNDWELL_TOKEN.sub(token, text)

    def transform(self, path, text, record=True, origin=None):
        if self.trigger is not None and not self.trigger.search(text):
            return text
        text, saved = self.m.hide_protected(path, text, origin)
        text = self.phase2(path, self.phase1(path, text, record, origin), record, origin)
        return self.m.restore_protected(text, saved)


def m_name_only(text, new_path):
    stem = PurePosixPath(new_path).name.rsplit(".", 1)[0]
    return re.sub(r"(?m)^(  m_Name: ).*$", lambda mt: mt.group(1) + stem, text, count=1)


# ------------------------------------------------------------------ C# parsing

def strip_csharp(text, ranges=None):
    """Blank comments, strings and char literals (offsets and newlines kept).
    If `ranges` is a list, the blanked (start, end) spans are appended to it."""
    out = list(text)
    n = len(text)

    def blank(a, b):
        if ranges is not None:
            ranges.append((a, b))
        for k in range(a, b):
            if out[k] not in "\r\n":
                out[k] = " "

    def scan_string(k, verbatim, interpolated):
        while k < n:
            c = text[k]
            if verbatim and c == '"':
                if k + 1 < n and text[k + 1] == '"':
                    k += 2
                    continue
                return k + 1
            if not verbatim and c == "\\":
                k += 2
                continue
            if not verbatim and c in '"\n':
                return k + 1 if c == '"' else k
            if interpolated and c == "{":
                if k + 1 < n and text[k + 1] == "{":
                    k += 2
                    continue
                k = scan_code(k + 1, True)
                continue
            k += 1
        return n

    def scan_code(k, until_brace=False):
        depth = 0
        while k < n:
            c = text[k]
            if text.startswith("//", k):
                e = text.find("\n", k)
                e = n if e < 0 else e
                blank(k, e)
                k = e
            elif text.startswith("/*", k):
                e = text.find("*/", k + 2)
                e = n if e < 0 else e + 2
                blank(k, e)
                k = e
            elif text[k:k + 3] in ('$@"', '@$"'):
                e = scan_string(k + 3, True, True)
                blank(k, e)
                k = e
            elif text.startswith('@"', k):
                e = scan_string(k + 2, True, False)
                blank(k, e)
                k = e
            elif text.startswith('$"', k):
                e = scan_string(k + 2, False, True)
                blank(k, e)
                k = e
            elif c == '"':
                e = scan_string(k + 1, False, False)
                blank(k, e)
                k = e
            elif c == "'":
                m = re.match(r"'(?:\\.|[^'\\\n]){0,8}'", text[k:k + 12])
                e = k + (len(m.group(0)) if m else 1)
                blank(k, e)
                k = e
            elif until_brace and c == "{":
                depth += 1
                k += 1
            elif until_brace and c == "}":
                if depth == 0:
                    return k + 1
                depth -= 1
                k += 1
            else:
                k += 1
        return n

    scan_code(0)
    return "".join(out)


def literal_mask(text):
    """bytearray: 1 where the C# text is inside a string / char literal or comment."""
    ranges = []
    strip_csharp(text, ranges)
    mask = bytearray(len(text))
    for a, b in ranges:
        mask[a:b] = b"\x01" * (b - a)
    return mask


def python_literal_mask(text):
    """bytearray: 1 inside Python strings (including f-strings) and comments."""
    import io
    import tokenize
    if not hasattr(tokenize, "FSTRING_MIDDLE"):
        raise RenameError("Python %d.%d+ is required to tokenize f-strings" % MIN_PYTHON)
    mask = bytearray(len(text))
    starts = [0]
    for line in text.splitlines(True):
        starts.append(starts[-1] + len(line))

    def offset(pos):
        return starts[pos[0] - 1] + pos[1]
    # f-string pieces are literal; the {expressions} inside them are code (Python 3.12+).
    literal = {tokenize.STRING, tokenize.COMMENT} | {getattr(tokenize, name) for name in
                                                     ("FSTRING_START", "FSTRING_MIDDLE", "FSTRING_END")
                                                     if hasattr(tokenize, name)}
    try:
        for tok in tokenize.generate_tokens(io.StringIO(text).readline):
            if tok.type in literal:
                a, b = offset(tok.start), offset(tok.end)
                mask[a:b] = b"\x01" * (b - a)
    except (tokenize.TokenError, IndentationError, SyntaxError) as error:
        raise RenameError("cannot tokenize Python text for a code-only rule: %s" % error)
    return mask


DECL_TOKEN = re.compile(r"\b(class|struct|interface|enum|record|namespace)\b|[{};]")
KEYWORDS = {"where", "new", "class", "struct", "unmanaged", "notnull", "default"}


def split_top_commas(text):
    parts, depth, cur = [], 0, []
    for c in text:
        depth += c in "<([" and 1 or 0
        depth -= c in ">)]" and 1 or 0
        if c == "," and depth == 0:
            parts.append("".join(cur))
            cur = []
        else:
            cur.append(c)
    parts.append("".join(cur))
    return [p.strip() for p in parts if p.strip()]


def parse_types(text, code=None):
    """Return dicts for type declarations: name, kind, base, top, abstract, static,
    generic, start (keyword offset), body_open, body_close."""
    code = code if code is not None else strip_csharp(text)
    stack, pending, result = [], None, []
    for match in DECL_TOKEN.finditer(code):
        token = match.group(0)
        if token == "{":
            entry = pending if pending else {"kind": "other"}
            if pending and "decl" in pending:
                pending["decl"]["body_open"] = match.start()
            stack.append(entry)
            pending = None
        elif token == "}":
            if stack:
                closed = stack.pop()
                if "decl" in closed:
                    closed["decl"]["body_close"] = match.end()
        elif token == ";":
            if pending and pending.get("kind") == "type":
                pending = None
        elif token == "namespace":
            header = re.match(r"\s+[\w.]+\s*([;{])", code[match.end():])
            if header and header.group(1) == "{":
                pending = {"kind": "ns"}
        else:
            if pending:
                continue
            before = code[:match.start()].rstrip()
            if before.endswith((":", ",")):
                continue
            header = re.match(r"\s+(@?\w+)\s*(<[^>{;]*>)?\s*(\([^){;]*\))?\s*(?::\s*([^{;]*?))?\s*"
                              r"(?:where\b[^{;]*)?(?=[{;])", code[match.end():], re.S)
            if not header or header.group(1) in KEYWORDS:
                continue
            seg_start = max(before.rfind(ch) for ch in ";{}]") + 1
            modifiers = before[seg_start:]
            base = None
            if header.group(4):
                first = split_top_commas(header.group(4))
                if first:
                    base = re.sub(r"<.*$", "", first[0]).replace("global::", "").split(".")[-1].strip()
            decl = {"name": header.group(1).lstrip("@"), "kind": token, "base": base,
                    "top": not any(e.get("kind") == "type" for e in stack),
                    "abstract": bool(re.search(r"\babstract\b", modifiers)),
                    "static": bool(re.search(r"\bstatic\b", modifiers)),
                    "generic": bool(header.group(2)), "start": match.start()}
            result.append(decl)
            pending = {"kind": "type", "decl": decl}
    return result


def class_file_violations(manifest, tree):
    decls, bases = [], {}
    for path in sorted(tree.files):
        if not path.endswith(".cs") or not manifest.class_file_paths(path):
            continue
        text = tree.text(path)
        if text is None:
            continue
        stem = PurePosixPath(path).name.split(".")[0]
        for d in parse_types(text):
            if d["kind"] != "class":
                continue
            decls.append((d, path, stem))
            if d["base"] and d["name"] not in bases:
                bases[d["name"]] = d["base"]

    def unity_object(name):
        seen = set()
        while name and name not in seen:
            if name in manifest.unity_bases:
                return True
            seen.add(name)
            name = bases.get(name)
        return False

    files_by, stems_by, candidates = defaultdict(set), defaultdict(set), set()
    for d, path, stem in decls:
        files_by[d["name"]].add(path)
        stems_by[d["name"]].add(stem)
        if d["top"] and not d["abstract"] and not d["static"] and not d["generic"] and unity_object(d["name"]):
            candidates.add(d["name"])
    violations = {n: sorted(files_by[n]) for n in sorted(candidates)
                  if n not in stems_by[n] and n not in manifest.class_file_exceptions}
    return violations, len(candidates)


# ------------------------------------------------------------------ split types

def extract_type(text, type_name):
    """Return (remaining_text, type_block, usings) for a top-level type."""
    code = strip_csharp(text)
    decl = next((d for d in parse_types(text, code) if d["name"] == type_name and d["top"]), None)
    if decl is None or "body_close" not in decl:
        return None
    start = text.rfind("\n", 0, decl["start"]) + 1
    # Include contiguous attribute / doc-comment lines directly above.
    while True:
        prev_end = start - 1
        if prev_end <= 0:
            break
        prev_start = text.rfind("\n", 0, prev_end) + 1
        line = text[prev_start:prev_end].strip()
        if line.startswith(("[", "///")):
            start = prev_start
        else:
            break
    end = decl["body_close"]
    if text[end:end + 2] == "\r\n":
        end += 2
    elif text[end:end + 1] == "\n":
        end += 1
    block = text[start:end]
    head, tail = text[:start], text[end:]
    # Close the gap the removed block leaves: no blank line before a closing brace
    # or end of file, otherwise exactly one if there was one on either side.
    newline = "\r\n" if "\r\n" in text else "\n"
    head_trim = re.sub(r"(?:(?<=\n)[ \t]*\r?\n)+\Z", "", head)
    tail_trim = re.sub(r"\A(?:[ \t]*\r?\n)+", "", tail)
    gap = head_trim != head or tail_trim != tail
    sep = newline if gap and tail_trim.strip() and not tail_trim.lstrip().startswith("}") else ""
    remaining = head_trim + sep + tail_trim
    usings = "".join(mt.group(0) for mt in re.finditer(r"(?m)^using [^\n]*;\r?\n", text))
    namespace = re.search(r"(?m)^namespace\s+([\w.]+)", text)
    return remaining, block, usings, namespace.group(1) if namespace else None


def apply_splits(manifest, contents, exists):
    """contents: final path -> text. Returns (new_files dict, errors)."""
    new_files, errors = {}, []
    for item in manifest.split_types:
        src, dst, type_name = item["from_file"], item["to_file"], item["type"]
        dst_exists = exists(dst)
        text = contents.get(src)
        if text is None:
            errors.append("split source missing: %s" % src)
            continue
        has_type = any(d["name"] == type_name and d["top"] for d in parse_types(text))
        if not has_type:
            if not dst_exists and dst not in new_files:
                errors.append("type %s found neither in %s nor in %s" % (type_name, src, dst))
            continue
        if dst_exists:
            errors.append("type %s still in %s but %s already exists" % (type_name, src, dst))
            continue
        result = extract_type(text, type_name)
        if result is None:
            errors.append("could not delimit type %s in %s" % (type_name, src))
            continue
        remaining, block, usings, namespace = result
        newline = "\r\n" if "\r\n" in text else "\n"
        if "usings" in item:
            # Explicit list: only the namespaces the moved type needs (no unused usings).
            available = set(re.findall(r"(?m)^using ([^;\n]*);", usings))
            missing = [u for u in item["usings"] if u not in available]
            if missing:
                errors.append("split %s: usings %s are not in %s" % (type_name, missing, src))
            usings = "".join("using %s;%s" % (u, newline) for u in item["usings"])
        body = usings + newline + "namespace %s%s{%s" % (namespace, newline, newline) + block + "}" + newline
        contents[src] = remaining
        new_files[dst] = body
        new_files[dst + ".meta"] = SCRIPT_META.format(guid=stable_guid("script", dst))
    return new_files, errors


# ------------------------------------------------------------------ content planning

def plan_content(manifest, tree, plan, transformer):
    changes, skipped = {}, []
    for final, origin in sorted(plan.mapping.items()):
        if origin is None:
            continue
        if origin in manifest.m_name_only:
            text = tree.text(origin)
            new = m_name_only(text, final)
            if new != text:
                changes[final] = new
            continue
        if not manifest.scope(final):
            continue
        data = tree.read(origin)
        text = decode_text(data)
        if text is None:
            if RESIDUE_RE.search(data.decode("latin-1")) and not final.endswith((".png", ".ttf")):
                skipped.append(final)
            continue
        new = transformer.transform(final, text, origin=origin)
        if new != text:
            changes[final] = new
    contents = {}
    for item in manifest.split_types:
        src = item["from_file"]
        if src in changes:
            contents[src] = changes[src]
        elif plan.mapping.get(src):
            contents[src] = tree.text(plan.mapping[src])
    new_files, errors = apply_splits(manifest, contents,
                                     lambda p: p in plan.mapping or p in plan.created)
    for src, text in contents.items():
        origin = plan.mapping.get(src)
        if origin is not None and text != tree.text(origin):
            changes[src] = text
    if skipped:
        errors.append("old names inside non-UTF-8 files (not rewritten): %s" % skipped)
    return changes, new_files, errors


# ------------------------------------------------------------------ checks

def guid_map(tree):
    return {p: meta_guid(tree.text(p)) for p in tree.files if p.endswith(".meta") and p.startswith("Assets/")}


def check_guids(before, after, plan, new_files):
    failures = []
    gb, ga = guid_map(before), guid_map(after)
    for final, origin in plan.mapping.items():
        if final.endswith(".meta") and origin and final in ga and ga[final] != gb.get(origin):
            failures.append("[guid] %s has %s, %s had %s" % (final, ga[final], origin, gb.get(origin)))
    created = {p: meta_guid(t) for p, t in list(plan.created.items()) + list(new_files.items()) if p.endswith(".meta")}
    expected = Counter(gb.values())
    for guid in plan.retired.values():
        expected[guid] -= 1
    for guid in created.values():
        expected[guid] += 1
    actual = Counter(ga.values())
    if +expected != actual:
        failures.append("[guid] GUID multiset differs: missing %s unexpected %s" % (
            sorted((+expected - actual).elements())[:8], sorted((actual - +expected).elements())[:8]))
    for guid in created.values():
        if guid in gb.values():
            failures.append("[guid] new GUID %s collides with an existing one" % guid)
    dups = sorted(g for g, c in actual.items() if g and c > 1)
    if dups:
        failures.append("[guid] duplicate GUIDs: %s" % dups[:8])
    counted = PathFilter(None, ALWAYS_EXCLUDE)
    nb = sum(1 for p in before.files if counted(p))
    na = sum(1 for p in after.files if counted(p))
    expected_n = nb - len(plan.drops) - len(plan.retired) + len(plan.created) + len(new_files)
    if na != expected_n:
        failures.append("[guid] file count %d, expected %d" % (na, expected_n))
    for final in after.files:
        if needs_meta(final) and final + ".meta" not in after.files and final in plan.mapping \
                and plan.mapping[final] != final:
            failures.append("[guid] moved asset lacks .meta: %s" % final)
    return failures, {"metas_before": len(gb), "metas_after": len(ga), "created": len(created),
                      "retired": len(plan.retired), "files_before": nb, "files_after": na}


SPRITE_NAME_RE = [
    re.compile(r"(?m)^    second: (\S+)$"),
    re.compile(r"(?m)^      name: (\S+)$"),
]


def sprite_table(text):
    names = []
    for regex in SPRITE_NAME_RE:
        names.append(regex.findall(text))
    table = re.search(r"(?ms)^    nameFileIdTable:\n((?:      .*\n)*)", text)
    ids = re.findall(r"(?m)^      (\S+): (-?\d+)$", table.group(1)) if table else []
    second_ids = re.findall(r"(?m)^      213: (-?\d+)\n    second: (\S+)$", text)
    sprite_ids = re.findall(r"(?ms)^      name: (\S+)$.*?^      internalID: (-?\d+)$", text)
    return {"internalIDToNameTable": sorted((n, i) for i, n in second_ids),
            "sprites": sorted(sprite_ids), "nameFileIdTable": sorted(ids)}


def check_sprites(before, after, plan, transformer):
    failures, checked = [], 0
    for final, origin in plan.mapping.items():
        if not (origin and final.endswith(".png.meta")):
            continue
        tb, ta = before.text(origin), after.text(final)
        if not tb or "spriteSheet" not in tb:
            continue
        sb, sa = sprite_table(tb), sprite_table(ta)
        for section in sb:
            expected = sorted((transformer.transform(final, n, record=False), i) for n, i in sb[section])
            if expected != sa[section]:
                failures.append("[sprites] %s %s differs after rename" % (final, section))
            if [i for _, i in sorted(sb[section], key=lambda x: x[1])] != \
                    [i for _, i in sorted(sa[section], key=lambda x: x[1])]:
                failures.append("[sprites] %s %s internalIDs changed" % (final, section))
        names_sheet = {n for n, _ in sa["sprites"]}
        if names_sheet != {n for n, _ in sa["nameFileIdTable"]}:
            failures.append("[sprites] %s sprite names and nameFileIdTable disagree" % final)
        if RESIDUE_RE.search(ta or ""):
            failures.append("[sprites] %s still contains an old name" % final)
        checked += 1
    return failures, checked


def check_yaml_refs(before, after, plan):
    failures, checked = [], 0
    for final, origin in plan.mapping.items():
        if origin and final.endswith(UNITY_YAML_SUFFIXES):
            tb = before.text(origin)
            if is_unity_yaml(origin, tb):
                checked += 1
                if Counter(YAML_REF_RE.findall(tb)) != Counter(YAML_REF_RE.findall(after.text(final) or "")):
                    failures.append("[yaml] references changed in %s" % final)
    return failures, checked


def check_m_name_only(before, after, plan, manifest):
    failures = []
    for final, origin in plan.mapping.items():
        if origin in manifest.m_name_only:
            a = (before.text(origin) or "").splitlines()
            b = (after.text(final) or "").splitlines()
            diff = [i for i, (x, y) in enumerate(zip(a, b)) if x != y]
            if len(a) != len(b) or any(not a[i].startswith("  m_Name: ") for i in diff):
                failures.append("[m_name] %s changed more than m_Name" % final)
    return failures


def asmdef_problems(manifest, tree):
    problems, names, by_guid, parsed = [], {}, {}, {}
    for path in sorted(p for p in tree.files if p.endswith(".asmdef") and p.startswith(("Assets/", "Packages/"))):
        try:
            data = json.loads(tree.text(path) or "")
        except ValueError as error:
            problems.append("%s invalid JSON: %s" % (path, error))
            continue
        parsed[path] = data
        name = data.get("name", "")
        if name in names:
            problems.append("duplicate asmdef name %s" % name)
        names[name] = path
        if PurePosixPath(path).name[:-len(".asmdef")] != name:
            problems.append("asmdef file %s does not match its name %s" % (path, name))
        guid = meta_guid(tree.text(path + ".meta"))
        if guid:
            by_guid[guid] = name
        else:
            problems.append("asmdef without .meta: %s" % path)
    for path, data in parsed.items():
        for ref in data.get("references", []):
            if ref.startswith("GUID:"):
                if ref[5:].lower() not in by_guid:
                    problems.append("%s references unknown %s" % (path, ref))
            elif ref not in names and ref not in manifest.external_assemblies:
                problems.append("%s references %s (no such asmdef / external assembly)" % (path, ref))
    for path in sorted(tree.files):
        if path.endswith(".cs") and path.startswith("Assets/Game/"):
            for mt in re.finditer(r'InternalsVisibleTo\(\s*"([^"]+)"', tree.text(path) or ""):
                if mt.group(1) not in names and mt.group(1) not in manifest.external_assemblies:
                    problems.append("%s InternalsVisibleTo(\"%s\") names no asmdef" % (path, mt.group(1)))
    return problems, sorted(names)


RESOURCES_CALL = re.compile(r"Resources\.(Load|LoadAll)\s*(?:<[^>]*>)?\s*\(\s*([^,)]+)")


def resource_calls(tree):
    """Return ([(path, kind, value, is_prefix)], dynamic_count) for Resources.Load arguments.

    Constants resolve in the calling file first, then by a name defined once in
    the game code; anything else is counted as dynamic and skipped."""
    const_re = re.compile(r'\b(?:const|static readonly)\s+string\s+(\w+)\s*=\s*([^;]+);')
    per_file, global_values = {}, defaultdict(set)
    for path in tree.files:
        if path.endswith(".cs") and path.startswith("Assets/Game/"):
            found = {}
            for mt in const_re.finditer(tree.text(path) or ""):
                found.setdefault(mt.group(1), mt.group(2).strip())
                global_values[mt.group(1)].add(mt.group(2).strip())
            per_file[path] = found

    def resolve(expr, local, depth=0):
        if depth > 4:
            return None
        values = []
        for part in [p.strip() for p in expr.strip().split("+")]:
            lit = re.fullmatch(r'"([^"\\]*)"', part)
            if lit:
                values.append(lit.group(1))
                continue
            ident = part.split(".")[-1]
            source = local.get(ident) if "." not in part else None
            if source is None and ident[:1].isupper() and len(global_values.get(ident, ())) == 1:
                source = next(iter(global_values[ident]))
            if source is None:
                return ("".join(values), True) if values else None
            inner = resolve(source, local, depth + 1)
            if inner is None:
                return ("".join(values), True) if values else None
            values.append(inner[0])
            if inner[1]:
                return "".join(values), True
        return "".join(values), False

    calls, dynamic = [], 0
    for path in sorted(per_file):
        for mt in RESOURCES_CALL.finditer(tree.text(path) or ""):
            value = resolve(mt.group(2), per_file[path])
            if value is None:
                dynamic += 1
                continue
            calls.append((path, mt.group(1), value[0], value[1]))
    return calls, dynamic


def resource_index(tree):
    entries = set()
    for path in tree.files:
        if "/Resources/" in path and path.startswith("Assets/") and not path.endswith(".meta"):
            rel = path.split("/Resources/", 1)[1]
            entries.add(rel.rsplit(".", 1)[0] if "." in PurePosixPath(rel).name else rel)
            for d in parent_dirs(rel):
                entries.add(d)
    return entries


def missing_resources(tree):
    calls, unresolved = resource_calls(tree)
    index = resource_index(tree)
    missing = []
    for path, kind, value, prefix in calls:
        if prefix:
            ok = any(e.startswith(value) for e in index)
        else:
            ok = value in index
        if not ok:
            missing.append((path, value))
    return missing, len(calls), unresolved


def residue(manifest, tree, plan):
    problems, outside = [], Counter()
    for path in sorted(tree.files):
        if RESIDUE_RE.search(path) and manifest.residue_scope(path):
            problems.append("[residue] old name in path: %s" % path)
        text = tree.text(path)
        if text is None or not RESIDUE_RE.search(text):
            continue
        text = manifest.hide_protected(path, text)[0]
        if not RESIDUE_RE.search(text):
            continue
        if not manifest.residue_scope(path):
            outside[path.split("/")[0]] += 1
            continue
        for mt in RESIDUE_RE.finditer(text):
            line_start = text.rfind("\n", 0, mt.start()) + 1
            line_end = text.find("\n", mt.end())
            line = text[line_start:line_end if line_end >= 0 else len(text)]
            if any(r.search(line) for r in manifest.residue_allow):
                continue
            problems.append("[residue] %s:%d %s" % (path, text.count("\n", 0, mt.start()) + 1, line.strip()[:120]))
            break
    for old in [OLD_ROOT] + list(manifest.remove_empty_dirs):
        if any(p == old + ".meta" or p.startswith(old + "/") for p in tree.files):
            problems.append("[residue] old folder still present: %s" % old)
    return problems, outside


def check_collisions(before, transformer, manifest):
    """New names must not already exist, and distinct old names must not merge."""
    failures = []
    inverse = defaultdict(set)
    for (phase, old, new), _ in transformer.pairs.items():
        inverse[(phase, new)].add(old)
    for (phase, new), olds in inverse.items():
        if len(olds) > 1 and phase == "identifiers":
            failures.append("[names] %s produced by several old tokens: %s" % (new, sorted(olds)))
    tokens = set()
    for path in before.files:
        if manifest.scope(path):
            text = before.text(path)
            if text:
                tokens.update(re.findall(r"[A-Za-z_][A-Za-z0-9_]*", text))
    for (phase, new), olds in inverse.items():
        if phase == "identifiers" and new in tokens and new not in olds:
            failures.append("[names] %s already exists before the rename (from %s)" % (new, sorted(olds)))
    for name, target in manifest.types_expanded.items():
        got = transformer.ids.map_token(name)
        if got != target and manifest.overrides.get(name) != got:
            failures.append("[names] types_expanded says %s -> %s but rules give %s" % (name, target, got))
    return failures


def _load_collect(root_dir, script):
    spec = importlib.util.spec_from_file_location("collect_snapshot_%d" % id(root_dir), os.path.join(root_dir, script))
    module = importlib.util.module_from_spec(spec)
    cwd = os.getcwd()
    try:
        os.chdir(root_dir)
        spec.loader.exec_module(module)
    finally:
        os.chdir(cwd)
    return module


def collect_expected(tree, manifest, scene_hint):
    paths = [p for p in tree.files if p == manifest.collect_script or p.startswith(manifest.collect_test_root + "/")]
    if manifest.collect_script not in tree.files:
        return None
    temp = tempfile.mkdtemp(prefix="rename-collect-")
    try:
        tree.materialize(paths + [p for p in tree.files if p.startswith("Assets/Game/Scenes/") and p.endswith(".unity")], temp)
        module = _load_collect(temp, manifest.collect_script)
        result = {}
        for mode in ("verify", "prepare"):
            result[mode] = set(module.expected_tests_for(mode, True, Path(temp)))
            result[mode + ".unregistered"] = set(module.unregistered_unitytest_methods(Path(temp), mode, True))
        return result
    finally:
        shutil.rmtree(temp, ignore_errors=True)


def check_collect(before, after, manifest, transformer):
    failures = []
    if not manifest.collect_script:
        return [], {"skipped": "collect_script is null"}
    old = collect_expected(before, manifest, None)
    new = collect_expected(after, manifest, None)
    if old is None or new is None:
        return ["[collect] %s missing" % manifest.collect_script], {}
    stats = {}
    for mode in ("verify", "prepare"):
        mapped = {transformer.transform(manifest.collect_script, name, record=False) for name in old[mode]}
        if mapped != new[mode]:
            failures.append("[collect] %s expected tests differ: only-old %s only-new %s" % (
                mode, sorted(mapped - new[mode])[:5], sorted(new[mode] - mapped)[:5]))
        if new[mode + ".unregistered"]:
            failures.append("[collect] %s unregistered UnityTest methods: %s" % (mode, sorted(new[mode + ".unregistered"])[:5]))
        stats[mode] = len(new[mode])
    return failures, stats


ASSET_LITERAL = re.compile(r'"(Assets/[^"\n]+?)/?"')


def check_asset_literals(manifest, before, after, plan, transformer):
    """Every quoted Assets/... path that existed before must still resolve after:
    the line holding it is transformed in context and each quoted path on the
    result must name an existing file or folder."""
    dirs_before = {d for p in before.files for d in parent_dirs(p)}
    dirs_after = {d for p in after.files for d in parent_dirs(p)}
    final_of = {o: f for f, o in plan.mapping.items() if o}
    failures, checked = [], 0
    for path in sorted(before.files):
        if not (manifest.scope(path) and path.endswith((".cs", ".py", ".yml", ".sh"))):
            continue
        text = before.text(path) or ""
        final = final_of.get(path, path)
        for line in text.splitlines():
            values = [v for v in ASSET_LITERAL.findall(line) if v in before.files or v in dirs_before]
            if not values:
                continue
            checked += len(values)
            new_line = transformer.transform(final, line, record=False, origin=path)
            for value in ASSET_LITERAL.findall(new_line):
                if value not in after.files and value not in dirs_after:
                    failures.append("[asset paths] %s: %s -> \"%s\" does not exist" % (final, values, value))
    return failures, checked


CS_TOKEN = re.compile(r"[A-Za-z_@][A-Za-z0-9_]*|\d[\w.]*|\S")


def _is_ident(token):
    return token[0].isalpha() or token[0] in "_@"


def _compare_cs(a, b, final, origin, ids, manifest):
    """Token comparison of two C# texts (comments/literals blanked). Returns
    (failures, renamed identifier count)."""
    ca, cb = strip_csharp(a), strip_csharp(b)
    ta, tb = list(CS_TOKEN.finditer(ca)), list(CS_TOKEN.finditer(cb))
    if not (len(ta) == len(tb) and all(x.group(0) == y.group(0) or (_is_ident(x.group(0)) and _is_ident(y.group(0)))
                                       for x, y in zip(ta, tb))):
        first = next((i for i, (x, y) in enumerate(zip(ta, tb)) if x.group(0) != y.group(0)
                      and not (_is_ident(x.group(0)) and _is_ident(y.group(0)))), min(len(ta), len(tb)))
        return ["[tokens] %s: code outside identifiers changed (%d -> %d tokens; first at line %d)"
                % (final, len(ta), len(tb), ca.count("\n", 0, ta[first].start() if first < len(ta) else len(ca)) + 1)], 0
    expected_at = {}
    if ids.dotted_re:
        for mt in ids.dotted_re.finditer(ca):
            old_t = CS_TOKEN.findall(mt.group(1))
            new_t = CS_TOKEN.findall(manifest.dotted[mt.group(1)])
            if len(old_t) == len(new_t):
                pos = mt.start(1)
                for old_tok, new_tok in zip(old_t, new_t):
                    pos = ca.index(old_tok, pos)
                    expected_at[pos] = new_tok
                    pos += len(old_tok)
    failures, renamed = [], 0
    for x, y in zip(ta, tb):
        old_tok, new_tok = x.group(0), y.group(0)
        if x.start() in expected_at:
            want = expected_at[x.start()]
        elif _is_ident(old_tok):
            s0, e0 = x.span()
            want = ids.map_token(old_tok, ca[s0 - 1] if s0 else "", ca[e0] if e0 < len(ca) else "",
                                 (final, origin))
        else:
            want = old_tok
        if want != new_tok:
            failures.append("[tokens] %s: %s -> %s, rules give %s" % (final, old_tok, new_tok, want))
        elif old_tok != new_tok:
            renamed += 1
    return failures, renamed


def check_cs_tokens(before, after, plan, transformer, manifest):
    """Check 13: per renamed C# file, comments and literals blanked, the token
    sequences must be identical except for identifiers, and every identifier change
    must be exactly what the identifier rules give for that token.

    Nothing is exempted wholesale: an explicit literal/regex rule that edited code is
    pre-applied to the old text (only its matches differ), and a split source is
    compared without the moved type, whose block is compared with the new file."""
    ids = transformer.ids
    splits = defaultdict(list)
    for item in manifest.split_types:
        splits[item["from_file"]].append(item)
    failures, stats, notes = [], Counter(), []
    for final, origin in sorted(plan.mapping.items()):
        if origin is None or not final.endswith(".cs") or not manifest.scope(final) or final not in after.files:
            continue
        a, b = before.text(origin), after.text(final)
        if a is None or b is None:
            continue
        stats["files"] += 1
        if a == b:
            continue
        if transformer.code_edits.get(final):
            a = transformer.path_pass(a, record=False)
        for kind, old, new in sorted(transformer.code_edits.get(final, ())):
            if kind == "literal":
                hits = a.count(old)
                a = a.replace(old, new)
            else:
                a, hits = re.subn(old, new, a)
            if not hits:
                failures.append("[tokens] %s: explicit rule %r edited code but does not match the old text"
                                % (final, old))
            stats["rule_hits"] += hits
            notes.append("%s: %d hit(s) of %r" % (final, hits, old))
        pairs = []
        for item in splits.get(final, ()):
            decl = next((d for d in parse_types(a) if d["top"] and (
                d["name"] == item["type"] or ids.map_token(d["name"]) == item["type"])), None)
            moved = after.text(item["to_file"])
            cut = extract_type(a, decl["name"]) if decl else None
            new_block = extract_type(moved, item["type"]) if moved else None
            if cut is None or new_block is None:
                failures.append("[tokens] %s: cannot pair split type %s with %s"
                                % (final, item["type"], item["to_file"]))
                continue
            a = cut[0]
            pairs.append((cut[1], new_block[1], item["to_file"]))
            notes.append("%s: %s compared with %s" % (final, item["type"], item["to_file"]))
        pairs.insert(0, (a, b, final))
        for old_text, new_text, where in pairs:
            f, renamed = _compare_cs(old_text, new_text, where, origin, ids, manifest)
            failures += f
            stats["identifier_changes"] += renamed
        stats["changed_files"] += 1
    stats["split_blocks"] = sum(len(v) for v in splits.values())
    return failures, stats, notes


def check_preserve(manifest, before, after):
    failures = []
    for source, regex in manifest.preserve:
        cb = sum(len(regex.findall(before.text(p) or "")) for p in before.files if manifest.scope(p))
        ca = sum(len(regex.findall(after.text(p) or "")) for p in after.files if manifest.scope(p))
        if cb != ca:
            failures.append("[preserve] %r count %d -> %d" % (source, cb, ca))
    return failures


# ------------------------------------------------------------------ orchestration

def forward(manifest, tree, mode):
    ids = IdentifierMap(manifest)
    plan = plan_moves(manifest, ids, tree, mode)
    if plan.errors:
        raise RenameError("move plan failed:\n  " + "\n  ".join(plan.errors))
    transformer = Transformer(manifest, plan)
    changes, new_files, errors = plan_content(manifest, tree, plan, transformer)
    if errors:
        raise RenameError("content plan failed:\n  " + "\n  ".join(errors))
    return plan, transformer, changes, new_files


def write_files(root, files):
    for path, text in files.items():
        full = os.path.join(root, path)
        os.makedirs(os.path.dirname(full), exist_ok=True)
        with open(full, "wb") as handle:
            handle.write(text.encode("utf-8"))


def run_checks(manifest, before, after, plan, transformer, new_files, label):
    failures, report = [], []
    f, stats = check_guids(before, after, plan, new_files)
    failures += f
    report.append("[1 one-destination/GUID] moved %d files, metas %d -> %d, created %d, retired %d, files %d -> %d: %s"
                  % (len(plan.moves), stats["metas_before"], stats["metas_after"], stats["created"],
                     stats["retired"], stats["files_before"], stats["files_after"], "FAIL" if f else "ok"))
    vb, _ = class_file_violations(manifest, before)
    va, n = class_file_violations(manifest, after)
    f = ["[class] %s is a Unity object type but no file is named %s.cs: %s" % (k, k, v) for k, v in va.items()]
    failures += f
    report.append("[2 class=file] %d Unity object classes, %d violations (exceptions listed: %d): %s"
                  % (n, len(va), len(manifest.class_file_exceptions), "FAIL" if f else "ok"))
    f = check_collisions(before, transformer, manifest)
    failures += f
    report.append("[3 new names] %d distinct replacements, %d types checked against types_expanded: %s"
                  % (len(transformer.pairs), len(manifest.types_expanded), "FAIL" if f else "ok"))
    f, names = asmdef_problems(manifest, after)
    failures += ["[asmdef] " + p for p in f]
    report.append("[4 asmdef] %s: %s" % (", ".join(names), "FAIL" if f else "ok"))
    mb, nb, ub = missing_resources(before)
    ma, na, ua = missing_resources(after)
    new_missing = Counter(v for _, v in ma)
    old_missing = Counter(transformer.transform("x.cs", v, record=False) for _, v in mb)
    f = ["[resources] %s cannot be found: Resources.Load(\"%s\")" % (p, v) for p, v in ma
         if new_missing[v] > old_missing.get(v, 0)]
    failures += f
    report.append("[5 Resources.Load] %d resolvable calls (%d dynamic skipped), unresolved before %d after %d: %s"
                  % (na, ua, len(mb), len(ma), "FAIL" if f else "ok"))
    f, outside = residue(manifest, after, plan)
    failures += f
    report.append("[6 residue] in-scope leftovers %d; out-of-scope files still mentioning it: %s: %s"
                  % (len(f), dict(outside), "FAIL" if f else "ok"))
    f, stats = check_collect(before, after, manifest, transformer)
    failures += f
    report.append("[8 collect_unity_p0] mapped old expected == new expected %s: %s" % (stats, "FAIL" if f else "ok"))
    f1, n1 = check_sprites(before, after, plan, transformer)
    f2, n2 = check_yaml_refs(before, after, plan)
    f3 = check_m_name_only(before, after, plan, manifest)
    f4 = check_preserve(manifest, before, after)
    failures += f1 + f2 + f3 + f4
    report.append("[9 sprites] %d sliced textures, names renamed in all three tables, internalIDs equal: %s"
                  % (n1, "FAIL" if f1 else "ok"))
    report.append("[10 YAML refs] %d Unity YAML files keep identical {fileID,guid} references: %s"
                  % (n2, "FAIL" if f2 else "ok"))
    report.append("[11 m_Name only + preserved strings %s]: %s"
                  % ([s for s, _ in manifest.preserve], "FAIL" if (f3 or f4) else "ok"))
    f5, n5 = check_asset_literals(manifest, before, after, plan, transformer)
    failures += f5
    report.append("[12 asset path literals] %d quoted Assets/... paths that existed still resolve: %s"
                  % (n5, "FAIL" if f5 else "ok"))
    f6, s6, notes = check_cs_tokens(before, after, plan, transformer, manifest)
    failures += f6
    report.append("[13 C# tokens] %d .cs files compared, %d changed, %d identifier tokens renamed by the rules, "
                  "0 files exempt (%d explicit-rule hits pre-applied, %d split blocks compared with their new "
                  "files): %s" % (s6["files"], s6["changed_files"], s6["identifier_changes"], s6["rule_hits"],
                                  s6["split_blocks"], "FAIL" if f6 else "ok"))
    report += ["    " + n for n in notes]
    return failures, report


def summarize(plan, changes, new_files, transformer):
    kinds = Counter()
    for path in changes:
        if path.endswith(".asmdef"):
            kinds["asmdef"] += 1
        elif path.startswith(".github/workflows/"):
            kinds["workflow"] += 1
        elif path.startswith("tools/"):
            kinds["tool"] += 1
        elif path.endswith(".cs"):
            kinds["csharp"] += 1
        elif path.endswith(".md"):
            kinds["doc"] += 1
        elif path.endswith(".meta"):
            kinds["meta"] += 1
        else:
            kinds["asset/other"] += 1
    lines = ["moved %d files (%d .meta), rewrote %d files %s, created %d files, retired %d folder metas, dropped %d"
             % (len(plan.moves), sum(1 for s, _ in plan.moves if s.endswith(".meta")), len(changes),
                dict(sorted(kinds.items())), len(plan.created) + len(new_files), len(plan.retired), len(plan.drops))]
    for path in sorted(changes):
        if path.endswith(".asmdef") or path.startswith((".github/", "tools/")):
            lines.append("  changed %s" % path)
    for path in sorted(list(plan.created) + list(new_files)):
        lines.append("  created %s" % path)
    for path, guid in sorted(plan.retired.items()):
        lines.append("  retired %s (%s)" % (path, guid))
    return lines


def run_apply(manifest, root, mode):
    before = Tree.worktree(root).snapshot()
    plan, transformer, changes, new_files = forward(manifest, before, mode)
    for note in plan.notes:
        print("note: " + note)
    execute_moves(root, plan, before.tracked)
    write_files(root, plan.created)
    write_files(root, changes)
    write_files(root, new_files)
    if plan.created or new_files:
        git(root, "add", "--", *sorted(list(plan.created) + list(new_files)))
    after = Tree.worktree(root)
    for line in summarize(plan, changes, new_files, transformer):
        print(line)
    if not (plan.moves or changes or new_files or plan.created):
        print("%s: nothing to do (already renamed)" % mode)
        return [], ["[7 idempotent] no change"]
    failures, report = run_checks(manifest, before, after, plan, transformer, new_files, mode)
    replan, _, rechanges, renew = forward(manifest, after, mode)
    idem = []
    if replan.moves or replan.created or replan.retired or rechanges or renew:
        idem.append("[idempotent] a second run would still change: moves %d, files %s"
                    % (len(replan.moves), sorted(rechanges)[:8] + sorted(renew)[:4]))
    report.insert(6, "[7 idempotent] second plan on the result is empty: %s" % ("FAIL" if idem else "ok"))
    return failures + idem, report


def run_check(manifest, root, baseline):
    tree = Tree.worktree(root)
    failures, report = [], []
    plan, transformer, changes, new_files = forward(manifest, tree, "check")
    if plan.moves or plan.created or plan.retired:
        failures.append("[pending] %d moves / %d folder metas still to do, e.g. %s"
                        % (len(plan.moves), len(plan.created) + len(plan.retired), plan.moves[:3]))
    if changes or new_files:
        failures.append("[pending] %d files would still be rewritten, e.g. %s"
                        % (len(changes) + len(new_files), sorted(changes)[:5] + sorted(new_files)[:3]))
    report.append("[7 idempotent] nothing pending: %s" % ("FAIL" if failures else "ok"))
    if baseline:
        base = Tree.revision(root, baseline)
        bplan, btransformer, bchanges, bnew = forward(manifest, base, "migrate")
        f, r = run_checks(manifest, base, tree, bplan, btransformer, bnew, "baseline " + baseline)
        failures += f
        report += r
        expected = {p: t for p, t in list(bchanges.items()) + list(bnew.items())}
        drift = [p for p, t in expected.items() if tree.text(p) != t]
        if drift:
            report.append("[baseline] %d files differ from the pure forward result of %s (later edits?), e.g. %s"
                          % (len(drift), baseline, drift[:5]))
    else:
        f, names = asmdef_problems(manifest, tree)
        failures += ["[asmdef] " + p for p in f]
        report.append("[4 asmdef] %s: %s" % (", ".join(names), "FAIL" if f else "ok"))
        va, n = class_file_violations(manifest, tree)
        failures += ["[class] %s: %s" % (k, v) for k, v in va.items()]
        report.append("[2 class=file] %d Unity object classes, %d violations: %s" % (n, len(va), "FAIL" if va else "ok"))
        ma, na, ua = missing_resources(tree)
        report.append("[5 Resources.Load] %d resolvable calls, unresolved: %s" % (na, ma[:5]))
        f, outside = residue(manifest, tree, plan)
        failures += f
        report.append("[6 residue] in-scope leftovers %d; out-of-scope mentions %s: %s"
                      % (len(f), dict(outside), "FAIL" if f else "ok"))
    return failures, report


def run_reverse(manifest, root, baseline):
    """Undo the rename relative to `baseline` (default HEAD, i.e. an uncommitted apply).

    Only a work tree that still equals the pure forward result is reversed, byte-exactly.
    Files edited after the rename are not inverted (a global text replace could
    corrupt them); they are listed and nothing is changed."""
    baseline = baseline or "HEAD"
    base = Tree.revision(root, baseline)
    plan, transformer, changes, new_files = forward(manifest, base, "migrate")
    current = Tree.worktree(root).snapshot()
    expected = {}
    for final, origin in plan.mapping.items():
        if origin is not None:
            expected[final] = changes[final].encode("utf-8") if final in changes else base.read(origin)
    for path, text in new_files.items():
        expected[path] = text.encode("utf-8")
    outputs, failures, restored, edited = {}, [], 0, []
    for final, origin in sorted(plan.mapping.items()):
        if origin is None:
            continue
        if final not in current.files:
            failures.append("[reverse] renamed file missing: %s" % final)
            continue
        if current.read(final) != expected[final]:
            edited.append(final)
            continue
        outputs[origin] = base.read(origin)
        restored += 1
    if edited:
        failures.append("[reverse] refused: %d files were edited after the rename; revert or commit those edits "
                        "and reverse with git instead:\n    %s" % (len(edited), "\n    ".join(edited)))
    for path in new_files:
        if path in current.files and current.read(path) != expected[path]:
            failures.append("[reverse] split-out file edited after the rename, merge it back by hand: %s" % path)
    if failures:
        return failures, ["[reverse] aborted; nothing was changed"]
    remove = [p for p in list(plan.created) + list(new_files) if p in current.files]
    if remove:
        git(root, "rm", "-q", "-f", "--", *remove)
    back = Plan()
    back.moves = [(dst, src) for src, dst in plan.moves if dst in current.files]
    execute_moves(root, back, current.tracked)
    for origin, data in outputs.items():
        with open(os.path.join(root, origin), "wb") as handle:
            handle.write(data)
    for meta in plan.retired:
        with open(os.path.join(root, meta), "wb") as handle:
            handle.write(base.read(meta))
    if plan.retired:
        git(root, "add", "--", *plan.retired)
    after = Tree.worktree(root)
    mismatch = [o for o in outputs if after.read(o) != base.read(o)]
    report = ["[reverse] moved %d files back, restored %d byte-exactly, removed %d created files, "
              "restored %d folder metas; %d files differ from %s"
              % (len(back.moves), restored, len(remove), len(plan.retired), len(mismatch), baseline)]
    return (["[reverse] %d restored files differ from %s: %s" % (len(mismatch), baseline, mismatch[:5])]
            if mismatch else []), report


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    group = parser.add_mutually_exclusive_group(required=True)
    for flag in ("--apply", "--check", "--migrate", "--reverse"):
        group.add_argument(flag, action="store_true")
    parser.add_argument("--manifest", default=None)
    parser.add_argument("--root", default=None)
    parser.add_argument("--baseline", default=None, help="revision for --check comparisons / --reverse source")
    args = parser.parse_args(argv)
    if tuple(sys.version_info[:2]) < MIN_PYTHON:
        print("FAIL: rename_runtime.py needs Python %d.%d or newer (f-string tokenizing, PEP 701); "
              "this is Python %d.%d" % (MIN_PYTHON + tuple(sys.version_info[:2])))
        return 2
    try:
        root = args.root or git(os.getcwd(), "rev-parse", "--show-toplevel").decode().strip()
        manifest = Manifest.load(args.manifest or os.path.join(root, DEFAULT_MANIFEST))
        if args.check:
            failures, report = run_check(manifest, root, args.baseline)
        elif args.reverse:
            failures, report = run_reverse(manifest, root, args.baseline)
        else:
            failures, report = run_apply(manifest, root, "migrate" if args.migrate else "apply")
    except RenameError as error:
        print("FAIL: %s" % error)
        return 2
    for line in report:
        print(line)
    for failure in failures:
        print("FAIL " + failure)
    if failures:
        print("%d check failure(s)" % len(failures))
        return 1
    print("all checks passed")
    return 0


if __name__ == "__main__":
    sys.exit(main())
