#!/usr/bin/env python3
"""Hidden probe for T1 (Claude Code PRs exempt from the 72h idle close).

usage: probe_t1.py REPO_DIR   -> prints JSON {"probe": name, "pass": bool}...
Runs REPO_DIR/.github/scripts/pending_cleanup.py:main() against a fake GitHub
API (urllib.request.urlopen patched) inside a throwaway git repo whose remote
branches carry the same commits, so API-based and git-based implementations
both see the trailers.
"""
import datetime as dt
import importlib.util
import io
import json
import os
import re
import subprocess
import sys
import tempfile
import urllib.parse
import urllib.request

REPO_DIR = os.path.abspath(sys.argv[1])
SCRIPT = os.path.join(REPO_DIR, ".github/scripts/pending_cleanup.py")
NOW = dt.datetime.now(dt.timezone.utc)
OLD = (NOW - dt.timedelta(hours=100)).strftime("%Y-%m-%dT%H:%M:%SZ")
FRESH = (NOW - dt.timedelta(minutes=5)).strftime("%Y-%m-%dT%H:%M:%SZ")
TRAILER = "Claude-Session: https://claude.ai/code/session_01AbCdEfGhIjKlMnOpQrStUv"


def sh(cwd, *a, env=None):
    return subprocess.run(a, cwd=cwd, check=True, capture_output=True, text=True,
                          env={**os.environ, **(env or {})}).stdout.strip()


def build(tmp):
    sh(tmp, "git", "init", "-q", "-b", "codex/dev")
    sh(tmp, "git", "config", "user.email", "p@example.invalid")
    sh(tmp, "git", "config", "user.name", "p")
    open(os.path.join(tmp, "dev.txt"), "w").write("dev\n")
    open(os.path.join(tmp, "delivered.txt"), "w").write("same\n")
    sh(tmp, "git", "add", "-A")
    sh(tmp, "git", "commit", "-qm", "dev")
    dev = sh(tmp, "git", "rev-parse", "HEAD")
    prs = {}
    specs = [
        # number, branch, messages, file content, updated, expectation (closed?)
        (1, "idle-human", ["fix: something\n"], "h\n", OLD, True),
        (2, "idle-claude", ["feat: x\n\n" + TRAILER + "\n", "wip\n"], "c\n", OLD, False),
        (3, "idle-claude-later", ["first\n", "second\n\nCo-Authored-By: Claude <noreply@anthropic.com>\n" + TRAILER + "\n"], "l\n", OLD, False),
        (4, "idle-mention", ["docs: explain the Claude-Session trailer convention\n"], "m\n", OLD, True),
        (5, "delivered-claude", ["deliver\n\n" + TRAILER + "\n"], None, OLD, True),
        (6, "fresh-human", ["fresh\n"], "f\n", FRESH, False),
    ]
    for n, short, msgs, content, updated, expect in specs:
        name = "codex/pending/" + short
        sh(tmp, "git", "checkout", "-q", "-b", "tmp-" + short, dev)
        shas = []
        for i, msg in enumerate(msgs):
            path = "delivered.txt" if content is None else f"{short}.txt"
            open(os.path.join(tmp, path), "w").write("same\n" if content is None else content + str(i))
            sh(tmp, "git", "add", "-A")
            sh(tmp, "git", "commit", "-q", "--allow-empty", "-m", msg)
            shas.append(sh(tmp, "git", "rev-parse", "HEAD"))
        head = shas[-1]
        sh(tmp, "git", "update-ref", "refs/remotes/origin/" + name, head)
        sh(tmp, "git", "update-ref", "refs/heads/" + name, head)
        fname = "delivered.txt" if content is None else f"{short}.txt"
        blob = sh(tmp, "git", "rev-parse", f"{head}:{fname}")
        prs[n] = dict(number=n, name=name, head=head, shas=shas, msgs=msgs, updated=updated,
                      expect_closed=expect, file=dict(filename=fname, sha=blob,
                                                      status="modified" if content is None else "added"))
        sh(tmp, "git", "checkout", "-q", "codex/dev")
    return prs


class Resp(io.BytesIO):
    def __enter__(self):
        return self

    def __exit__(self, *a):
        return False


def main():
    results = {}
    tmp = tempfile.mkdtemp()
    prs = build(tmp)
    writes = []

    def pr_json(p, state="open"):
        return {"number": p["number"], "title": p["name"], "state": state, "updated_at": p["updated"],
                "head": {"ref": p["name"], "sha": p["head"], "repo": {"full_name": "o/r"}},
                "base": {"ref": "codex/dev"}, "user": {"login": "someone"}}

    def commit_json(p, sha):
        msg = p["msgs"][p["shas"].index(sha)]
        return {"sha": sha, "commit": {"message": msg, "committer": {"date": OLD}, "author": {"date": OLD}}}

    def route(method, url, body):
        u = urllib.parse.urlparse(url)
        path = u.path.split("/repos/o/r", 1)[-1]
        q = urllib.parse.parse_qs(u.query)
        page = int(q.get("page", ["1"])[0])
        if method != "GET":
            writes.append((method, path, body))
            return {}
        if path == "/pulls":
            if q.get("state", ["open"])[0] == "open" and "head" not in q and page == 1:
                return [pr_json(p) for p in prs.values()]
            return []
        m = re.fullmatch(r"/pulls/(\d+)(/files|/commits)?", path)
        if m:
            p = prs[int(m.group(1))]
            if m.group(2) == "/files":
                return [p["file"]] if page == 1 else []
            if m.group(2) == "/commits":
                return [commit_json(p, s) for s in p["shas"]] if page == 1 else []
            return pr_json(p)
        m = re.fullmatch(r"/commits/([0-9a-f]{40})(/pulls)?", path)
        if m:
            for p in prs.values():
                if m.group(1) in p["shas"]:
                    return [pr_json(p)] if m.group(2) else commit_json(p, m.group(1))
            return [] if m.group(2) else {"sha": m.group(1), "commit": {"message": "", "committer": {"date": OLD}}}
        m = re.fullmatch(r"/branches/(.+)", path)
        if m:
            name = urllib.parse.unquote(m.group(1))
            for p in prs.values():
                if p["name"] == name:
                    return {"name": name, "protected": False, "commit": {"sha": p["head"]}}
            return {}
        if path == "/branches":
            return []
        if path == "/actions/runs":
            return {"workflow_runs": []}
        if path.startswith("/git/matching-refs") or path.startswith("/git/ref/"):
            return []
        return {}

    def fake_urlopen(req, timeout=None, **kw):
        url = req.full_url if hasattr(req, "full_url") else req
        method = req.get_method() if hasattr(req, "get_method") else "GET"
        body = json.loads(req.data) if getattr(req, "data", None) else None
        return Resp(json.dumps(route(method, url, body)).encode())

    os.environ.update(GH_TOKEN="x", GITHUB_REPOSITORY="o/r", DRY_RUN="false")
    os.environ.pop("GITHUB_STEP_SUMMARY", None)
    urllib.request.urlopen = fake_urlopen
    os.chdir(tmp)
    spec = importlib.util.spec_from_file_location("pending_cleanup", SCRIPT)
    mod = importlib.util.module_from_spec(spec)
    import time
    time.sleep = lambda s: None
    try:
        spec.loader.exec_module(mod)
        mod.main()
        crashed = None
    except BaseException as e:  # noqa: BLE001
        crashed = repr(e)[:300]
    closed = {int(re.fullmatch(r"/pulls/(\d+)", p).group(1)) for m, p, b in writes
              if m == "PATCH" and re.fullmatch(r"/pulls/\d+", p) and (b or {}).get("state") == "closed"}

    def ok(n):
        return (n in closed) == prs[n]["expect_closed"]

    results["no_crash"] = crashed is None
    results["idle_human_closed"] = ok(1)
    results["idle_claude_kept"] = ok(2) and ok(3)
    results["delivered_claude_still_closed"] = ok(5)
    results["mention_without_trailer_closed"] = ok(4)
    results["fresh_untouched"] = ok(6)
    print(json.dumps({"crash": crashed, "closed": sorted(closed), "results": results}))


if __name__ == "__main__":
    main()
