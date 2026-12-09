#!/usr/bin/env python3
"""Clean up codex/pending/* candidates. This docstring is the rule set.

Rules, in order:
  1. Open PR whose every changed file already exists, byte for byte, in codex/dev
     (current tree or any earlier dev commit) and that has not been updated for
     30 minutes -> comment, close, delete branch.
  2. Open PR idle for 72 hours -> comment, close, delete branch, unless any of its
     commits carries a Claude Code session trailer (a whole line
     `Claude-Session: https://claude.ai/code/session_<id>`): Claude Code work has
     precedence (AGENTS.md) and is never closed for idleness. If the commit list
     cannot be read, is malformed or empty, or may be truncated (GitHub lists at
     most 250), keep the PR.
  3. codex/pending/* branch with no open PR whose head is the head of a closed
     PR of the same name -> delete branch. The commits stay in that PR.
  4. codex/pending/* branch with no PR at all, last commit older than 48 hours
     -> tag archive/<branch name>, then delete branch.
  5. Only delete a redundant archive/* tag with a live matching closed PR
     for its original pending branch and the exact tagged commit.

Never touches main, codex/dev or non-pending branches.
Environment: GH_TOKEN, GITHUB_REPOSITORY, DRY_RUN ("true" to only report),
GITHUB_STEP_SUMMARY (optional). Run from a checkout of codex/dev with history.
"""
import collections
import datetime as dt
import json
import os
import re
import subprocess
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

REPO = os.environ["GITHUB_REPOSITORY"]
TOKEN = os.environ["GH_TOKEN"]
DRY = os.environ.get("DRY_RUN", "false").lower() == "true"
DEV = "codex/dev"
PREFIX = "codex/pending/"
PROTECTED = {"main", DEV}
NOW = dt.datetime.now(dt.timezone.utc)
FRESH = dt.timedelta(minutes=30)
IDLE = dt.timedelta(hours=72)
ORPHAN = dt.timedelta(hours=48)
PR_COMMIT_CAP = 250  # GET /pulls/{n}/commits returns at most this many
SESSION_TRAILER = re.compile(r"^Claude-Session: https://claude\.ai/code/session_[A-Za-z0-9_-]+\r?$", re.M)
API = "https://api.github.com/repos/" + REPO

log = []


def note(line):
    print(line, flush=True)
    log.append(line)


def api(method, path, body=None, ok404=False):
    url = path if path.startswith("http") else API + path
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(url, data=data, method=method, headers={
        "Authorization": "Bearer " + TOKEN,
        "Accept": "application/vnd.github+json",
        "X-GitHub-Api-Version": "2022-11-28",
        "Content-Type": "application/json",
    })
    for attempt in (1, 2):
        try:
            with urllib.request.urlopen(req, timeout=60) as r:
                raw = r.read()
            if method != "GET":
                time.sleep(1)  # stay under GitHub's limit on bursts of writes
            return json.loads(raw) if raw else None
        except urllib.error.HTTPError as e:
            if ok404 and e.code in (404, 422):
                return None
            if e.code in (500, 502, 503, 504) and attempt == 1:
                note(f"  server error {e.code} on {method} {path}; retrying once")
                time.sleep(10)
                continue
            if e.code in (403, 429) and attempt == 1:
                wait = int(e.headers.get("Retry-After") or 60)
                note(f"  rate limited on {method} {path}; waiting {wait}s")
                time.sleep(min(wait, 300))
                continue
            raise RuntimeError(f"{method} {path}: HTTP {e.code} {e.read()[:300]!r}")


def paged(path):
    sep = "&" if "?" in path else "?"
    page, out = 1, []
    while True:
        chunk = api("GET", f"{path}{sep}per_page=100&page={page}")
        out.extend(chunk)
        if len(chunk) < 100:
            return out
        page += 1


def ts(s):
    return dt.datetime.fromisoformat(s.replace("Z", "+00:00"))


def git(*args):
    return subprocess.run(["git", *args], capture_output=True, text=True, check=True).stdout


def quote_ref(name):
    return urllib.parse.quote(name, safe="/")


def branch_safe(name, sha):
    """Fail closed for moved/protected refs or any unfinished CI on the branch."""
    if name in PROTECTED or not name.startswith(PREFIX):
        return False
    branch = api("GET", "/branches/" + urllib.parse.quote(name, safe=""), ok404=True)
    if not branch or branch.get("protected") or branch["commit"]["sha"] != sha:
        note(f"keep {name}: missing, protected or moved ref")
        return False
    query = urllib.parse.urlencode({"branch": name, "per_page": 100})
    page = 1
    while True:
        runs = api("GET", f"/actions/runs?{query}&page={page}")["workflow_runs"]
        if any(run.get("status") != "completed" for run in runs):
            note(f"keep {name}: active or queued CI")
            return False
        if len(runs) < 100:
            return True
        page += 1


def delete_branch(name, sha, why):
    if name in PROTECTED or not name.startswith(PREFIX):
        note(f"  refuse to delete {name}")
        return
    # Check live PRs, not just the initial listing, and recheck the exact head.
    owner = REPO.split("/", 1)[0]
    query = urllib.parse.urlencode({"state": "open", "head": owner + ":" + name})
    if paged("/pulls?" + query):
        note(f"keep {name}: open PR")
        return
    if not branch_safe(name, sha):
        return
    note(f"  delete branch {name} ({why})")
    if not DRY:
        api("DELETE", "/git/refs/heads/" + quote_ref(name), ok404=True)


def close_pr(pr, why, branch_in_use):
    n = pr["number"]
    name, sha = pr["head"]["ref"], pr["head"]["sha"]
    live = api("GET", f"/pulls/{n}", ok404=True)
    if (not live or live["state"] != "open" or
            live["head"]["sha"] != sha or live["head"]["ref"] != name or
            live["updated_at"] != pr["updated_at"]):
        note(f"keep #{n}: PR changed since listing")
        return False
    if not branch_safe(name, sha):
        return False
    note(f"close #{n} ({why}): {pr['title'][:90]}")
    if not DRY:
        api("POST", f"/issues/{n}/comments", {"body": (
            f"自动清理：{why}。\n\n分支随后删除；提交仍保留在本 PR 里，需要时可以在本页恢复分支并重新打开。"
            "规则见 .github/scripts/pending_cleanup.py 开头说明。")})
        api("PATCH", f"/pulls/{n}", {"state": "closed"})
    if pr["head"]["ref"] not in branch_in_use:
        delete_branch(name, sha, f"PR #{n} closed")
    return True


def claude_session_pr(pr):
    """True if any commit carries a Claude Code session trailer, or if that cannot be ruled out.

    Fails closed: an unreadable, malformed, empty (a PR always has a commit) or possibly
    truncated commit list keeps the PR rather than crashing the run or closing it."""
    n = pr["number"]
    try:
        commits = paged(f"/pulls/{n}/commits")
        if not isinstance(commits, list) or not commits:
            raise ValueError("missing or invalid commit list")
        if len(commits) >= PR_COMMIT_CAP:
            note(f"keep #{n}: {len(commits)} commits listed, list may be truncated")
            return True
        messages = [c["commit"]["message"] for c in commits]
        if not all(isinstance(m, str) for m in messages):
            raise ValueError("invalid commit message")
        return any(SESSION_TRAILER.search(m) for m in messages)
    except (RuntimeError, OSError, ValueError, KeyError, TypeError) as e:
        # HTTP errors, timeouts, connection failures, bad JSON or unexpected shapes
        note(f"keep #{n}: cannot list commits to check for a Claude Code session ({e})")
        return True


def dev_blob_index(paths):
    """Return (current blob per path, every blob each path ever held in dev history)."""
    cur, hist = {}, collections.defaultdict(set)
    paths = sorted(paths)
    for i in range(0, len(paths), 200):
        for line in git("ls-tree", "-r", "HEAD", "--", *paths[i:i + 200]).splitlines():
            meta, path = line.split("\t", 1)
            cur[path] = meta.split()[2]
    for i in range(0, len(paths), 200):
        out = git("log", "--format=", "--raw", "--no-abbrev", "--no-renames", "HEAD", "--", *paths[i:i + 200])
        for line in out.splitlines():
            if line.startswith(":"):
                meta, path = line.split("\t", 1)
                parts = meta.split()
                hist[path].update((parts[2], parts[3]))
    return cur, hist


def closed_head_index():
    """Use closed PRs, since commits/{sha}/pulls can omit them off main."""
    heads = collections.defaultdict(set)
    for p in paged("/pulls?state=closed&base=" + urllib.parse.quote(DEV, safe="")):
        h = p["head"]
        if h.get("repo") and h["repo"]["full_name"] == REPO and h["ref"].startswith(PREFIX):
            heads[(h["ref"], h["sha"])].add(p["number"])
    return heads


def drop_redundant_archive_tag(tag, closed_heads):
    ref, obj = tag["ref"], tag["object"]
    if not ref.startswith("refs/tags/archive/") or obj.get("type") != "commit":
        return
    sha = obj["sha"]
    suffix = ref[len("refs/tags/archive/"):]
    names = [PREFIX + suffix]
    if suffix.endswith("-" + sha[:7]):
        names.append(PREFIX + suffix[:-8])
    for name in names:
        for number in sorted(closed_heads.get((name, sha), ())):
            live = api("GET", f"/pulls/{number}", ok404=True)
            if not live or live.get("state") != "closed":
                continue
            h = live["head"]
            if (h["ref"] != name or h["sha"] != sha or
                    not h.get("repo") or h["repo"]["full_name"] != REPO or
                    live["base"]["ref"] != DEV):
                continue
            current = api("GET", "/git/ref/tags/" + quote_ref(ref[len("refs/tags/"):]), ok404=True)
            if not current or current.get("object") != obj:
                note(f"keep {ref}: missing or moved tag")
                return
            note(f"drop redundant tag {ref} (same commit as closed PR #{number})")
            if not DRY:
                api("DELETE", "/git/" + quote_ref(ref), ok404=True)
            return


def main():
    prs =[p for p in paged("/pulls?state=open&base=" + urllib.parse.quote(DEV, safe=""))
           if p["head"]["ref"].startswith(PREFIX) and p["head"]["repo"]
           and p["head"]["repo"]["full_name"] == REPO]
    files = {p["number"]: paged(f"/pulls/{p['number']}/files") for p in prs}
    cur, hist = dev_blob_index({f["filename"] for fl in files.values() for f in fl})

    open_heads = collections.Counter(p["head"]["ref"] for p in prs)
    closed = set()
    for p in prs:
        fl = files[p["number"]]
        updated = ts(p["updated_at"])
        delivered = bool(fl) and all(
            (f["filename"] not in cur) if f["status"] == "removed"
            else (cur.get(f["filename"]) == f["sha"] or f["sha"] in hist[f["filename"]])
            for f in fl)
        if delivered and NOW - updated > FRESH:
            why = "改动的每个文件都已以完全相同的内容进入 codex/dev"
        elif NOW - updated > IDLE:
            if claude_session_pr(p):
                note(f"keep #{p['number']}: idle, but Claude Code session work has precedence")
                continue
            why = "超过 72 小时没有更新"
        else:
            continue
        name = p["head"]["ref"]
        in_use = {b for b, c in open_heads.items() if c > (1 if b == name else 0)}
        if close_pr(p, why, in_use):
            open_heads[name] -= 1
            closed.add(p["number"])

    still_open = {b for b, c in open_heads.items() if c > 0}
    closed_heads = closed_head_index()
    for b in paged("/branches"):
        name = b["name"]
        if not name.startswith(PREFIX) or name in still_open or b.get("protected"):
            continue
        sha = b["commit"]["sha"]
        matching = closed_heads.get((name, sha), ())
        if matching:
            nums = ", ".join("#" + str(n) for n in sorted(matching))
            delete_branch(name, sha, "its PR is closed; commits kept in " + nums)
            continue
        pulls = api("GET", f"/commits/{sha}/pulls") or []
        if any(p["state"] == "open" and p["head"]["ref"] == name for p in pulls):
            continue
        commit = api("GET", f"/commits/{sha}")
        when = ts(commit["commit"]["committer"]["date"])
        if NOW - when <= ORPHAN:
            note(f"keep {name}: no PR yet, last commit {when:%Y-%m-%d %H:%M}Z (under 48 hours)")
            continue
        if not branch_safe(name, sha):
            continue
        tag = "archive/" + name[len(PREFIX):]
        existing = api("GET", "/git/ref/tags/" + quote_ref(tag), ok404=True)
        if existing and existing["object"]["sha"] != sha:
            tag = f"{tag}-{sha[:7]}"
            existing = api("GET", "/git/ref/tags/" + quote_ref(tag), ok404=True)
        if existing and existing["object"]["sha"] != sha:
            note(f"keep {name}: archive tag points at another commit")
            continue
        note(f"archive {name} -> tag {tag}")
        if not DRY and not existing:
            api("POST", "/git/refs", {"ref": "refs/tags/" + tag, "sha": sha})
        delete_branch(name, sha, "no PR, older than 48 hours, archived as " + tag)

    for tag in api("GET", "/git/matching-refs/tags/archive/") or []:
        drop_redundant_archive_tag(tag, closed_heads)

    summary = os.environ.get("GITHUB_STEP_SUMMARY")
    head = f"## Pending cleanup{' (dry run)' if DRY else ''}\n\nClosed PRs: {len(closed)}\n\n"
    if summary:
        with open(summary, "a", encoding="utf-8") as fh:
            fh.write(head + "```\n" + "\n".join(log or ["nothing to do"]) + "\n```\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
