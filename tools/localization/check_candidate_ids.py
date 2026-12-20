"""Read-only preflight: find UI string IDs that independent candidates reuse.

Fetch candidate commits first. Pass the exact main SHA and each candidate SHA.
Use --repository to point at another local checkout. This tool never fetches,
allocates IDs, regenerates Unity assets, or decides whether a branch can merge.
"""

import argparse
from collections import defaultdict
from dataclasses import dataclass
import json
from pathlib import Path
import re
import subprocess
import sys

FOLDER = "Assets/Game/Resources/Localization"
ASSETS = {
    "keys": f"{FOLDER}/RpgUI-Shared.asset",
    "en": f"{FOLDER}/RpgUI-en.asset",
    "zh": f"{FOLDER}/RpgUI-zh-Hans.asset",
}
COMMIT = re.compile(r"[a-f0-9]{40}\Z")
ID_LINE = re.compile(r"^  - m_Id: ([0-9]+)\n    (m_Key|m_Localized): *(.*)$", re.M)
ENTRY_LINE = re.compile(r"^  - m_Id: [0-9]+[ \t]*$", re.M)


@dataclass(frozen=True)
class Claim:
    candidate: str
    number: int
    key: str
    translations: tuple[str, str] | None


def parse_saved_table(text: str, field: str) -> dict[int, str]:
    result = {}
    rows = ID_LINE.findall(text)
    if len(rows) != len(ENTRY_LINE.findall(text)) or not rows:
        raise ValueError(f"Invalid or incomplete saved Unity StringTable ({field})")
    for digits, name, value in rows:
        number = int(digits)
        if name != field or number in result:
            raise ValueError(f"Wrong field or duplicate table ID {number} ({field})")
        result[number] = value
    if field == "m_Key" and len(set(result.values())) != len(result):
        raise ValueError("Duplicate shared localization key")
    return result


def added_claims(label, ancestor, candidate):
    keys = candidate["keys"]
    for number, key in keys.items():
        if ancestor["keys"].get(number) == key:
            continue
        if any(number not in candidate[language] for language in ("en", "zh")):
            raise ValueError(f"{label}: new or reassigned {key} ({number}) lacks a language")
        values = tuple(candidate[language][number] for language in ("en", "zh"))
        yield Claim(label, number, key, values)


def find_collisions(base, candidates):
    claims = [Claim("main", number, key, None) for number, key in base["keys"].items()]
    for label, ancestor, candidate in candidates:
        claims.extend(added_claims(label, ancestor, candidate))
    by_id = defaultdict(set)
    by_key = defaultdict(set)
    by_translation = defaultdict(set)
    for claim in claims:
        by_id[claim.number].add((claim.candidate, claim.key))
        by_key[claim.key].add((claim.candidate, claim.number))
        if claim.translations is not None:
            by_translation[(claim.number, claim.key)].add((claim.candidate, claim.translations))
            # A candidate may have independently added exactly the key/ID
            # now on main. Compare its bilingual values with the landed
            # values, without flagging inherited translations on stale heads.
            if (base["keys"].get(claim.number) == claim.key
                    and all(claim.number in base[language] for language in ("en", "zh"))):
                landed = tuple(base[language][claim.number] for language in ("en", "zh"))
                by_translation[(claim.number, claim.key)].add(("main", landed))
    findings = []
    for number, entries in sorted(by_id.items()):
        if len({key for _, key in entries}) > 1:
            findings.append({"kind": "same-id-different-key", "id": number, "claims": sorted(entries)})
    for key, entries in sorted(by_key.items()):
        if len({number for _, number in entries}) > 1:
            findings.append({"kind": "same-key-different-id", "key": key, "claims": sorted(entries)})
    for (number, key), entries in sorted(by_translation.items()):
        if len({values for _, values in entries}) > 1:
            findings.append({"kind": "different-new-translation", "id": number,
                             "key": key, "candidates": sorted(label for label, _ in entries)})
    return findings


def check_repository(repo, base, candidates):
    def git(*args):
        return subprocess.run(["git", "-C", str(repo), *args], check=True, capture_output=True,
                              text=True, encoding="utf-8").stdout

    def tables(sha):
        result = {}
        for name, path in ASSETS.items():
            result[name] = parse_saved_table(git("show", f"{sha}:{path}"),
                                            "m_Key" if name == "keys" else "m_Localized")
        return result

    all_heads = [base, *(sha for _, sha in candidates)]
    if any(not COMMIT.fullmatch(sha) for sha in all_heads):
        raise ValueError("Use full lowercase commit SHAs (40 hex characters).")
    labels = [label for label, _ in candidates]
    if "main" in labels or len(set(labels)) != len(labels) or any(not label for label in labels):
        raise ValueError("Use a unique nonempty candidate label other than 'main'.")
    def is_strict_ancestor(older, newer):
        if older == newer:
            return False
        result = subprocess.run(["git", "-C", str(repo), "merge-base", "--is-ancestor", older, newer],
                                capture_output=True, text=True, encoding="utf-8")
        if result.returncode == 1:
            return False
        result.check_returncode()
        return True

    cache = {sha: tables(sha) for sha in dict.fromkeys(all_heads)}
    covered_by = {
        label: sorted(other for other, head in candidates if is_strict_ancestor(sha, head))
        for label, sha in candidates
    }
    tip_labels = {label for label, heads in covered_by.items() if not heads}
    rows = []
    sources = []
    for label, sha in candidates:
        try:
            merges = git("merge-base", "--all", base, sha).split()
        except subprocess.CalledProcessError as exc:
            if exc.returncode != 1:
                raise
            if git("rev-parse", "--is-shallow-repository").strip() == "true":
                raise ValueError(f"{label}: history is shallow and has no visible merge base; "
                                 "deepen the checkout until the common ancestor is available.") from None
            raise ValueError(f"{label}: no common ancestor with the supplied base commit.") from None
        if len(merges) != 1 or not COMMIT.fullmatch(merges[0]):
            raise ValueError(f"{label} has no unambiguous local merge base.")
        ancestor = merges[0]
        if ancestor not in cache:
            cache[ancestor] = tables(ancestor)
        # A selected descendant represents the final table for its stack.
        if label in tip_labels:
            rows.append((label, cache[ancestor], cache[sha]))
        source = {"label": label, "sha": sha, "merge_base": ancestor}
        if label not in tip_labels:
            source["covered_by"] = sorted(other for other in covered_by[label] if other in tip_labels)
        sources.append(source)
    return {"base": base, "candidates": sources, "collisions": find_collisions(cache[base], rows)}


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repository", default=Path("."), type=Path)
    parser.add_argument("--base", required=True)
    parser.add_argument("--candidate", action="append", required=True, metavar="LABEL=FULL_SHA")
    args = parser.parse_args(argv)
    try:
        candidates = [tuple(item.split("=", 1)) for item in args.candidate]
        if any(len(item) != 2 for item in candidates):
            raise ValueError("Each candidate must be LABEL=FULL_SHA.")
        report = check_repository(args.repository, args.base, candidates)
    except subprocess.CalledProcessError as exc:
        print(f"Could not read exact local snapshot: {exc.stderr.strip()}", file=sys.stderr)
        return 2
    except (ValueError, OSError) as exc:
        print(exc, file=sys.stderr)
        return 2
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return int(bool(report["collisions"]))


if __name__ == "__main__":
    sys.exit(main())
