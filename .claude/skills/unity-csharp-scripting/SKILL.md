---
name: unity-csharp-scripting
description: Writes and fixes Unity 6.3 LTS C# gameplay scripts. Use for MonoBehaviour lifecycle, per-frame allocations and GC spikes, serialized fields, missing scripts, .meta/GUID issues or command-line tests. Not for physics (`unity-physics`), input (`unity-input-system`), data assets (`unity-scriptableobjects`) or builds (`unity-build-pipeline`).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/unity/unity-csharp-scripting/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- Its two scripts are read-only, standard-library Python (no installs, no network). `check.py` is the required `.meta`/GUID check; `check_unity_project.py` is an optional extra. Tests live under `Assets/Game/Tests` and use `[Test]`, not `[TestCase]` (`redlines` check).
