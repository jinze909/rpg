#!/usr/bin/env python3
"""Let a queued codex/dev push yield to a newer queued dev push.

Dev pushes queue one behind another (queue: max) and each full Unity run
takes about half an hour, so on busy days the queue grew without bound and
runs started many hours after their commit. Every dev commit contains the
ones before it, so when a run finally leaves the queue and a newer dev push
run already exists whose commit contains this one, the newer run covers this
commit's changes. This run then records "superseded" and skips Unity.

Nothing is cancelled: every run still queues and finishes. Only a first
attempt of a push to codex/dev can be superseded; manual dispatches, reruns
and pending candidates always run Unity. A superseded run is not evidence
that its own SHA passed. Any doubt (API error, unexpected data, a newer run
that ended without testing, a commit that is not an ancestor) runs Unity.
If a covering run is cancelled after this run yielded to it, dispatch verify
on the dev HEAD by hand.
"""
import json
import os
import re
import urllib.request

REPO = "jinze909/rpg"
WORKFLOW = ".github/workflows/unity-p0.yml"
DEV_REF = "refs/heads/codex/dev"
SHA = re.compile(r"^[0-9a-f]{40}$")
MAX_RESPONSE = 256 * 1024 * 1024
NETWORK_TIMEOUT = 300
URL = re.compile(r"https?://\S+")
# Newest first; dev history is linear, so the first newer run nearly always
# covers. The bound keeps a slow API inside the step timeout.
MAX_COMPARES = 20
# Only an unfinished run or one that really tested (and passed or failed)
# can cover; startup_failure, timed_out, stale, neutral and the like cannot.
COVERING_CONCLUSIONS = ("success", "failure")


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


class GitHub:
    def __init__(self, token):
        self.token = token
        self.opener = urllib.request.build_opener(NoRedirect())

    def json(self, path):
        if not path.startswith("/repos/" + REPO + "/"):
            raise ValueError("Unexpected API route")
        request = urllib.request.Request("https://api.github.com" + path, headers={
            "Authorization": "Bearer " + self.token,
            "Accept": "application/vnd.github+json", "X-GitHub-Api-Version": "2022-11-28",
        })
        with self.opener.open(request, timeout=NETWORK_TIMEOUT) as response:
            data = response.read(MAX_RESPONSE + 1)
            if len(data) > MAX_RESPONSE:
                raise ValueError(f"API response larger than {MAX_RESPONSE} bytes")
            return json.loads(data)


def describe(error):
    """Type and message of a failure, single-line and bounded for the log."""
    message = URL.sub("<url>", " ".join(str(error).split()))[:300]
    return type(error).__name__ + (": " + message if message else "")


def covering_candidates(runs, sha, run_number):
    """Newer dev push runs on another commit that are queued or running, or ended in success/failure, newest first."""
    found = []
    for run in runs:
        if (run.get("path") != WORKFLOW or run.get("event") != "push"
                or run.get("head_branch") != "codex/dev"
                or int(run.get("run_number") or 0) <= run_number
                or not SHA.fullmatch(run.get("head_sha") or "")
                or run["head_sha"] == sha):
            continue
        if run.get("status") == "completed" and run.get("conclusion") not in COVERING_CONCLUSIONS:
            continue
        found.append(run)
    found.sort(key=lambda run: int(run["run_number"]), reverse=True)
    return found


def superseded_by(api, sha, run_number):
    data = api.json(f"/repos/{REPO}/actions/workflows/unity-p0.yml/runs?"
                    "branch=codex/dev&event=push&per_page=100")
    for run in covering_candidates(data.get("workflow_runs", []), sha, run_number)[:MAX_COMPARES]:
        try:
            # per_page=1 keeps the commit list short; a huge or slow diff
            # only costs this candidate, not the whole check.
            compare = api.json(f"/repos/{REPO}/compare/{sha}...{run['head_sha']}?per_page=1")
        except Exception as error:
            print(f"Compare with {run['head_sha'][:8]} unavailable ({describe(error)}).")
            continue
        # "ahead" with behind_by 0: the newer commit contains this one.
        if compare.get("status") == "ahead" and compare.get("behind_by") == 0:
            return run
    return None


def decide(env, api):
    if (env.get("GITHUB_EVENT_NAME") != "push" or env.get("GITHUB_REF") != DEV_REF
            or env.get("GITHUB_RUN_ATTEMPT") != "1"):
        return None
    sha = env["GITHUB_SHA"]
    run_number = int(env["GITHUB_RUN_NUMBER"])
    if not SHA.fullmatch(sha) or run_number <= 0:
        raise ValueError("Invalid run identity")
    return superseded_by(api, sha, run_number)


def main(env=None, api=None):
    env = os.environ if env is None else env
    run = None
    try:
        api = GitHub(env["GH_TOKEN"]) if api is None else api
        run = decide(env, api)
    except Exception as error:
        print(f"Superseded-run check unavailable ({describe(error)}); running Unity.")
        run = None
    with open(env["GITHUB_OUTPUT"], "a", encoding="utf-8") as out:
        out.write(f"superseded={'true' if run else 'false'}\n")
    if run:
        url = f"https://github.com/{REPO}/actions/runs/{int(run['id'])}"
        message = (f"Superseded by newer dev push {run['head_sha'][:8]} ({url}); "
                   "Unity skipped. This run is not evidence for its own SHA.")
        print("::notice title=Superseded dev run::" + message)
        summary = env.get("GITHUB_STEP_SUMMARY")
        if summary:
            with open(summary, "a", encoding="utf-8") as out:
                out.write(message + "\n")
    else:
        print("Not superseded; running normal Unity validation.")
    return run


if __name__ == "__main__":
    main()
