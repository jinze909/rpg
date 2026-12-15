---
name: steam-publish
description: Publishes or updates a game on Steam with Steamworks and SteamPipe: depots, app_build .vdf scripts, steamcmd uploads, beta branches, SetLive, store review and Coming Soon. Use for steamcmd, ContentBuilder, "Failed to get application info", Steam Deck Verified or "ship it on Steam". Not for itch.io (`itch-publish`) or Steamworks SDK calls in game code.
---

Read [the full guide](../../../third_party/awesome-gamedev-agent-skills/skills/workflows/steam-publish/SKILL.md) and follow it. Paths it gives, such as `references/...`, are relative to that folder.

In this repo:
- Repo rules win over this guide: `AGENTS.md` and `python3 tools/repo_rules/check.py`. The project is Unity 6000.6 (the guide targets 6000.3). Unity compile and tests run only in the Unity ORK P0 workflow, so skip the guide's local Editor and `unity` CLI steps and report what stays unverified.
- Repo rule overrides: the Steam Direct fee, partner and build accounts, Steam Guard codes, passwords and `config.vdf` tokens are the user's; never enter one. Downloading steamcmd or the SDK and any release need the user's go-ahead. `check_steam_build.py` is read-only, standard-library Python.
