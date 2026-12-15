#!/usr/bin/env python3
"""Restore the verified prepare artifact into its exact source checkout."""

import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import shutil
import subprocess
import sys
import tempfile
from zipfile import ZipFile


# The pinned Linux Editor adds its target SDK and toolchain packages on import.
LINUX_EDITOR_PACKAGES = {
    "com.unity.sdk.linux-arm64",
    "com.unity.sdk.linux-x86_64",
    "com.unity.sysroot.base",
    "com.unity.toolchain.linux-x86_64-linux",
}

# UPM registry dependencies use exact SemVer pins. The Editor determines the
# release number; the lockfile must independently name that same release.
_NUMBER = r"(?:0|[1-9][0-9]*)"
_PRERELEASE_ID = rf"(?:{_NUMBER}|[0-9]*[A-Za-z-][0-9A-Za-z-]*)"
PINNED_REGISTRY_VERSION = re.compile(
    rf"{_NUMBER}\.{_NUMBER}\.{_NUMBER}"
    rf"(?:-{_PRERELEASE_ID}(?:\.{_PRERELEASE_ID})*)?"
    r"(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?"
)

REQUIRED_OUTPUTS = (
    "Assets/Game/Scenes/Bootstrap.unity",
    "Assets/Gaming Is Love/_Data/Project.asset",
    "ProjectSettings/EditorSettings.asset",
    "Packages/packages-lock.json",
)


def allowed_path(name):
    path = PurePosixPath(name)
    if "\\" in name or path.is_absolute() or ".." in path.parts or path.as_posix() != name:
        return False
    if name in {
        # M11: native Unity-authored Linux Debug/Test/Release Build Profiles.
        # Do not allow any arbitrary profile path, platform or signing settings.
        "Assets/Settings.meta",
        "Assets/Settings/Build Profiles.meta",
        "Assets/Settings/Build Profiles/Rpg Debug Linux.asset",
        "Assets/Settings/Build Profiles/Rpg Debug Linux.asset.meta",
        "Assets/Settings/Build Profiles/Rpg Test Linux.asset",
        "Assets/Settings/Build Profiles/Rpg Test Linux.asset.meta",
        "Assets/Settings/Build Profiles/Rpg Release Linux.asset",
        "Assets/Settings/Build Profiles/Rpg Release Linux.asset.meta",
        # M4: only these Unity-authored game-owned clips/controller and their
        # folder/asset metadata may be published from an animation prepare run.
        # M5: Unity-authored saved EchoWell Tilemap scene, Rule Tile and sprite imports.
        # M9: pinned, verified OFL Chinese font imported by Unity; never load
        # fragile CI OS fonts or silently replace a missing binary.
        "Assets/Game/Resources/Fonts.meta",
        "Assets/Game/Resources/Fonts/RpgCjk.ttf",
        "Assets/Game/Resources/Fonts/RpgCjk.ttf.meta",
        # M9: game-owned native Unity StringTables and shared key asset.
        "Assets/Game/Resources/Localization.meta",
        "Assets/Game/Resources/Localization/RpgUI-Shared.asset",
        "Assets/Game/Resources/Localization/RpgUI-Shared.asset.meta",
        "Assets/Game/Resources/Localization/RpgUI-en.asset",
        "Assets/Game/Resources/Localization/RpgUI-en.asset.meta",
        "Assets/Game/Resources/Localization/RpgUI-zh-Hans.asset",
        "Assets/Game/Resources/Localization/RpgUI-zh-Hans.asset.meta",
        # M6: only native Unity-generated mixer and its folder metadata.
        "Assets/Game/Resources/Audio.meta",
        "Assets/Game/Resources/Audio/RpgMixer.mixer",
        "Assets/Game/Resources/Audio/RpgMixer.mixer.meta",
        "Assets/Game/Scenes/Sandbox/EchoWellTrial.unity",
        "Assets/Game/Resources/World/EchoWell/Tiles.meta",
        "Assets/Game/Resources/World/EchoWell/Tiles/GratingWall.asset",
        "Assets/Game/Resources/World/EchoWell/Tiles/GratingWall.asset.meta",
        "Assets/Game/Resources/World/EchoWell/Tiles/GratingBase.png",
        "Assets/Game/Resources/World/EchoWell/Tiles/GratingBase.png.meta",
        "Assets/Game/Resources/World/EchoWell/Tiles/GratingJoined.png",
        "Assets/Game/Resources/World/EchoWell/Tiles/GratingJoined.png.meta",
        "Assets/Game/Resources/World/EchoWell/Tiles/EchoWellWalls.spriteatlasv2",
        "Assets/Game/Resources/World/EchoWell/Tiles/EchoWellWalls.spriteatlasv2.meta",
        "Assets/Game/Resources/World/EchoWell.meta",
        "Assets/Game/Resources/World/Characters/Placeholder.meta",
        "Assets/Game/Resources/Trial.meta",
        "Assets/Game/Scenes/Sandbox.meta",
        "Assets/Game/Resources/World/Characters/Placeholder/Clips.meta",
        "Assets/Game/Resources/World/Characters/Placeholder/PlaceholderPlayer.controller",
        "Assets/Game/Resources/World/Characters/Placeholder/PlaceholderPlayer.controller.meta",
        "Assets/Game/Resources/World/Characters/Placeholder/Clips/Idle.anim",
        "Assets/Game/Resources/World/Characters/Placeholder/Clips/Idle.anim.meta",
        "Assets/Game/Resources/World/Characters/Placeholder/Clips/Move.anim",
        "Assets/Game/Resources/World/Characters/Placeholder/Clips/Move.anim.meta",
        "Assets/Game/Resources/World/Characters/Placeholder/Clips/Action.anim",
        "Assets/Game/Resources/World/Characters/Placeholder/Clips/Action.anim.meta",
        "Assets/Game/Resources/World/Characters/Placeholder/Clips/Hit.anim",
        "Assets/Game/Resources/World/Characters/Placeholder/Clips/Hit.anim.meta",
        "Assets/Game/Scenes/Bootstrap.unity",
        "Assets/Game/Rendering.meta",
        "Assets/Game/Rendering/URP2D.meta",
        "Assets/UniversalRenderPipelineGlobalSettings.asset",
        "Assets/UniversalRenderPipelineGlobalSettings.asset.meta",
        "Assets/DefaultVolumeProfile.asset",
        "Assets/DefaultVolumeProfile.asset.meta",
        "Assets/Gaming Is Love/_Data.meta",
        "Packages/manifest.json",
        "Packages/packages-lock.json",
        "ProjectSettings/SceneTemplateSettings.json",
    }:
        return True
    if len(path.parts) == 5 and path.parts[:4] == ("Assets", "Game", "Rendering", "URP2D"):
        return path.suffix in {".asset", ".meta"}
    if len(path.parts) > 3 and path.parts[:3] == ("Assets", "Gaming Is Love", "_Data"):
        return path.suffix in {".asset", ".meta"}
    return len(path.parts) == 2 and path.parts[0] == "ProjectSettings" and path.suffix == ".asset"


def validate_manifest(previous_bytes, generated_bytes, lock_bytes):
    previous = json.loads(previous_bytes)
    generated = json.loads(generated_bytes)
    lock = json.loads(lock_bytes)["dependencies"]
    previous_dependencies = previous.pop("dependencies")
    generated_dependencies = generated.pop("dependencies")
    if previous != generated or previous_dependencies.keys() - generated_dependencies.keys():
        raise ValueError("Unity changed manifest configuration or removed a direct dependency.")

    for name, version in sorted(generated_dependencies.items()):
        if name in previous_dependencies and previous_dependencies[name] == version:
            continue
        resolved = lock.get(name, {})
        if (not isinstance(version, str) or not isinstance(resolved, dict)
                or type(resolved.get("depth")) is not int or resolved["depth"] != 0
                or resolved.get("version") != version):
            raise ValueError(f"Manifest change lacks a matching direct lock entry: {name}")
        if name in LINUX_EDITOR_PACKAGES:
            approved = (name not in previous_dependencies
                        and resolved.get("source") == "registry"
                        and resolved.get("url") == "https://packages.unity.com"
                        and PINNED_REGISTRY_VERSION.fullmatch(version) is not None)
        else:
            approved = name.startswith("com.unity.") and resolved.get("source") == "builtin"
        if not approved:
            raise ValueError(f"Manifest change is not an approved editor dependency: {name}")
        print(f"Unity normalized {name}: {previous_dependencies.get(name, '(new)')} -> {version}")


def validate_candidate_contents(archive, hashes):
    """Preflight the whole artifact before writing any Unity-owned files."""
    checked = {}
    for name, digest in hashes.items():
        data = archive.read(name)
        if hashlib.sha256(data).hexdigest() != digest:
            raise ValueError(f"Candidate file digest differs: {name}")
        path = Path(name)
        if any(part.is_symlink() for part in (path, *path.parents)):
            raise ValueError(f"Candidate file traverses a symlink: {name}")
        if name.startswith("Assets/") and not name.endswith(".meta"):
            if name + ".meta" not in hashes and not Path(name + ".meta").is_file():
                raise ValueError(f"Candidate asset lacks metadata: {name}")
        checked[name] = data
    return checked


def apply_outputs(outputs):
    """Stage every file before replacing any checkout path."""
    destinations = {Path(name) for name in outputs}
    for path in destinations:
        if path.is_symlink() or (path.exists() and not path.is_file()):
            raise ValueError(f"Unity output destination is not a regular file: {path}")
        for parent in path.parents:
            if parent in destinations or parent.is_symlink() or (
                    parent.exists() and not parent.is_dir()):
                raise ValueError(f"Unity output parent is not a directory: {parent}")

    # Keep staging on the checkout filesystem so replace is atomic per file.
    scratch = Path(tempfile.mkdtemp(prefix=".unity-restore-", dir="."))
    staged = []
    attempted = []
    directories = []
    keep_backups = False
    try:
        for index, (name, data) in enumerate(outputs.items()):
            path = Path(name)
            incoming = scratch / f"{index}.incoming"
            incoming.write_bytes(data)
            backup = None
            if path.is_file():
                backup = scratch / f"{index}.original"
                shutil.copy2(path, backup)
                shutil.copymode(backup, incoming)
            staged.append((path, incoming, backup))

        try:
            for path, incoming, backup in staged:
                for parent in reversed(path.parents):
                    if not parent.exists():
                        directories.append(parent)
                        parent.mkdir()
                attempted.append((path, incoming, backup))
                incoming.replace(path)
        except (OSError, KeyboardInterrupt):
            try:
                for path, incoming, backup in reversed(attempted):
                    # A signal can arrive just after rename succeeds.
                    if incoming.exists():
                        continue
                    if backup is None:
                        if path.exists():
                            path.unlink()
                    else:
                        backup.replace(path)
                for directory in reversed(directories):
                    if directory.exists():
                        directory.rmdir()
            except (OSError, KeyboardInterrupt) as rollback_error:
                keep_backups = True
                raise RuntimeError(f"Unity restore rollback failed. Backups remain in {scratch}.") from rollback_error
            raise
    finally:
        if not keep_backups:
            shutil.rmtree(scratch)


def restore(evidence):
    head = subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip()
    report = json.loads((evidence / "validation.json").read_text())
    if (report["source_sha"], report["mode"], report["status"]) != (head, "prepare", "prepared-candidate"):
        raise ValueError("Preparation evidence does not match this checkout.")
    hashes = report["changed_files_sha256"]
    if not hashes:
        raise ValueError("Preparation produced no generated Unity files.")
    rejected = [name for name, digest in hashes.items() if not digest or not allowed_path(name)]
    if rejected:
        raise ValueError(f"Preparation changed files outside the P0 output allowlist or deleted files: {rejected}")
    with ZipFile(evidence / "candidate-files.zip") as archive:
        if sorted(archive.namelist()) != sorted(hashes):
            raise ValueError("Candidate archive and preparation evidence differ.")
        manifest = "Packages/manifest.json"
        lockfile = "Packages/packages-lock.json"
        if manifest in hashes:
            if lockfile in hashes:
                lock_bytes = archive.read(lockfile)
            elif Path(lockfile).is_file():
                lock_bytes = Path(lockfile).read_bytes()
            else:
                raise ValueError(f"Candidate lacks required lockfile for manifest validation: {lockfile}")
            validate_manifest(Path(manifest).read_bytes(), archive.read(manifest), lock_bytes)
        # Do not partially apply a candidate if the LAST file has a bad
        # digest or missing .meta. Verification precedes every write.
        checked = validate_candidate_contents(archive, hashes)
        for name in REQUIRED_OUTPUTS:
            if name not in checked and not Path(name).is_file():
                raise ValueError(f"Candidate lacks required Unity output: {name}")

    checked["production/ci/p0-mode.txt"] = b"verify\n"
    apply_outputs(checked)


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit("Usage: restore_unity_p0.py <evidence-dir>")
    restore(Path(sys.argv[1]))
