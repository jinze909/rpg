---
name: unity-build-pipeline
description: Builds and ships Unity 6.3 LTS players: Build Profiles, IL2CPP vs Mono, managed stripping with link.xml, scripted BuildPlayer, Addressables and CI or headless builds. Use when automating a Unity build or MissingMethodException appears only in the player. Not for a build that is too big (`unity-build-size`) or store uploads (`steam-publish`, `itch-publish`).
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/unity/unity-build-pipeline/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- Its CI build and license-activation guidance applies: reuse the existing `UNITY_*` secrets and the license method the Unity ORK P0 workflow uses (`UNITY_LICENSE_METHOD`), never add new credentials, and keep credentials out of commands and logs. No build workflow exists yet, so adding one is its own change. Addressables are deferred (`packages` check).
