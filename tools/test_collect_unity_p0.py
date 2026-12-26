#!/usr/bin/env python3
"""Regression checks for Unity P0 log acceptance and compiler failures."""
import hashlib
import io
import json
import re
import struct
import sys
import tempfile
import unittest
from contextlib import chdir
from pathlib import Path
from tempfile import SpooledTemporaryFile
from unittest.mock import patch
from zipfile import ZipFile

_TOOLS_DIR = str(Path(__file__).resolve().parent)
if _TOOLS_DIR not in sys.path:
    sys.path.insert(0, _TOOLS_DIR)

import install_ork
import verify_ork

from collect_unity_p0 import (
    EXPECTED_TESTS,
    INPUT_SYSTEM_TESTS,
    ORK_UI_TESTS,
    ORK_UI_MARKER,
    URP2D_MARKER,
    RELEASE_PLAYER_MARKER,
    BUILD_SCENES,
    UNITY_COMPILER_ERROR,
    TRIAL_MARKERS,
    TRIAL_TESTS,
    M06_STORY_FRAMES,
    M07_PORTRAIT_FRAMES,
    TITLE_CONTINUE_FRAMES,
    M08_NIGHT_TOWN_FRAMES,
    CAMPAIGN_MAP_FRAMES,
    M10_JINGWAN_FRAMES,
    M16_JINGWAN_FRAMES,
    RC03_BAIJI_FRAMES,
    RC04_REEF_FRAMES,
    RC04_BEAST_FRAMES,
    ST02_LUTING_FRAMES,
    ST03_ZHONGLING_FRAMES,
    ST04_ZHONGLING_FRAMES,
    M02_SIDE_TRIP_FRAMES,
    M07_PIER_BATTLE_FRAMES,
    M14_TOWER_FIGHT_FRAMES,
    M00_PAUSE_FRAMES,
    validate_sized_story_frames,
    validate_m06_story_frames,
    validate_m07_portrait_frames,
    validate_title_continue_frames,
    validate_m08_night_town_frames,
    expected_tests_for,
    unregistered_unitytest_methods,
    format_performance_summary,
    validate_memory_phases,
    validate_trial_route_starts,
    validate_build_profile_player,
    validate_release_player,
    validate_role_battle_player_frames,
    MEMORY_PHASES,
    TRIAL_ONLY_EVIDENCE,
    TRIAL_SCENE,
    evidence_scope,
    editmode_markers_for,
    unity_result_errors,
)
from restore_unity_p0 import restore, validate_candidate_contents, validate_manifest


class VendorManifestBoundaryTests(unittest.TestCase):
    def test_only_canonical_vendor_assets_and_folder_metas_are_allowed(self):
        valid = verify_ork.valid_vendor_manifest_path
        for path in (
            "Assets/Gaming Is Love.meta",
            "Assets/Gizmos.meta",
            "Assets/Gaming Is Love/Makinom 2/DLL/ORK3.dll",
            "Assets/Gizmos/ORK/Icons/icon.png",
        ):
            with self.subTest(path=path):
                self.assertTrue(valid(path))

        for path in (
            "",
            " Assets/Gaming Is Love.meta",
            "Assets/Gaming Is Love/surplus.dll ",
            "Assets/Other/file.dll",
            "ProjectSettings/ProjectSettings.asset",
            "/Assets/Gaming Is Love/file.dll",
            "../Assets/Gaming Is Love/file.dll",
            "Assets/Gaming Is Love/../Other/file.dll",
            "Assets/Gaming Is Love/./file.dll",
            "Assets/Gaming Is Love//file.dll",
            r"Assets/Gaming Is Love\bad.dll",
            r"Assets/Gaming Is Love/sub\bad.dll",
            r"Assets/Gizmos\ORK/icon.png",
        ):
            with self.subTest(path=path):
                self.assertFalse(valid(path))


class CandidateRestorePreflightTests(unittest.TestCase):
    def build_complete_evidence(self, outputs):
        for path in (
                "Assets/Game/Scenes/Bootstrap.unity",
                "Assets/Gaming Is Love/_Data/Project.asset",
                "Packages/packages-lock.json"):
            required = Path(path)
            required.parent.mkdir(parents=True, exist_ok=True)
            required.write_bytes(b"already present")
        mode = Path("production/ci/p0-mode.txt")
        mode.parent.mkdir(parents=True)
        mode.write_text("prepare\n")
        evidence = Path("evidence")
        evidence.mkdir()
        sha = "a" * 40
        (evidence / "validation.json").write_text(json.dumps({
            "source_sha": sha, "mode": "prepare", "status": "prepared-candidate",
            "changed_files_sha256": {
                name: hashlib.sha256(data).hexdigest() for name, data in outputs.items()
            },
        }))
        with ZipFile(evidence / "candidate-files.zip", "w") as archive:
            for name, data in outputs.items():
                archive.writestr(name, data)
        return evidence, sha, mode

    def test_restore_new_sdk_with_matching_archive_or_checkout_lock(self):
        name = "com.unity.sdk.linux-x86_64"
        version = "1.2.0"
        manifest = Path("Packages/manifest.json")
        lock = Path("Packages/packages-lock.json")
        generated = json.dumps({"dependencies": {name: version}}).encode()
        locked = json.dumps({"dependencies": {name: {
            "version": version, "source": "registry", "depth": 0, "url": "https://packages.unity.com",
        }}}).encode()
        for archive_lock in (True, False):
            with self.subTest(archive_lock=archive_lock), tempfile.TemporaryDirectory() as directory, chdir(directory):
                outputs = {manifest.as_posix(): generated, "ProjectSettings/EditorSettings.asset": b"settings"}
                if archive_lock:
                    outputs[lock.as_posix()] = locked
                evidence, sha, mode = self.build_complete_evidence(outputs)
                manifest.write_text('{"dependencies": {}}')
                if not archive_lock:
                    lock.write_bytes(locked)
                with patch("restore_unity_p0.subprocess.check_output", return_value=sha):
                    restore(evidence)
                self.assertEqual(manifest.read_bytes(), generated)
                self.assertEqual(lock.read_bytes(), locked)
                self.assertEqual(mode.read_text(), "verify\n")

    def test_sdk_pin_requires_approved_new_package_and_exact_direct_official_lock(self):
        sdk = "com.unity.sdk.linux-arm64"
        version = "1.2.3-pre.1+ci.42"
        entry = {"version": version, "source": "registry", "depth": 0, "url": "https://packages.unity.com"}

        def validate(name=sdk, requested=version, previous=None, **lock_overrides):
            validate_manifest(
                json.dumps({"dependencies": previous or {}}),
                json.dumps({"dependencies": {name: requested}}),
                json.dumps({"dependencies": {name: {**entry, **lock_overrides}}}),
            )

        validate()
        for overrides in (
            {"name": "com.unity.unlisted"}, {"previous": {sdk: "1.1.1"}},
            {"source": "builtin"}, {"source": "git"}, {"url": "https://example.invalid"},
            {"depth": 1}, {"depth": False}, {"version": "1.2.2"},
        ):
            with self.subTest(overrides=overrides), self.assertRaises(ValueError):
                validate(**overrides)
        for spec in (None, "", "latest", "^1.2.0", "1.2.*", "file:../sdk", "01.2.0", "1.2.0-pre.01"):
            with self.subTest(spec=spec), self.assertRaises(ValueError):
                validate(requested=spec, version=spec)

    def test_directory_destination_is_rejected_before_overwriting_settings(self):
        with tempfile.TemporaryDirectory() as directory, chdir(directory):
            first = Path("ProjectSettings/EditorSettings.asset")
            blocked = Path("ProjectSettings/GraphicsSettings.asset")
            blocked.mkdir(parents=True)
            first.write_bytes(b"old settings")
            evidence, sha, mode = self.build_complete_evidence({
                first.as_posix(): b"new settings", blocked.as_posix(): b"graphics",
            })

            with patch("restore_unity_p0.subprocess.check_output", return_value=sha):
                with self.assertRaises((OSError, ValueError)):
                    restore(evidence)

            self.assertEqual(first.read_bytes(), b"old settings")
            self.assertTrue(blocked.is_dir())
            self.assertEqual(mode.read_text(), "prepare\n")

    def test_rename_failure_restores_original_bytes_mode_and_new_paths(self):
        with tempfile.TemporaryDirectory() as directory, chdir(directory):
            first = Path("ProjectSettings/EditorSettings.asset")
            first.parent.mkdir()
            first.write_bytes(b"old settings")
            first.chmod(0o640)
            created = Path("Assets/Gaming Is Love/_Data/New/Build.asset")
            meta = created.with_suffix(".asset.meta")
            evidence, sha, mode = self.build_complete_evidence({
                first.as_posix(): b"new settings",
                created.as_posix(): b"generated", meta.as_posix(): b"metadata",
            })
            replace = Path.replace

            def fail_at_meta(source, destination):
                if destination == meta:
                    raise PermissionError("injected apply failure")
                return replace(source, destination)

            with patch("restore_unity_p0.subprocess.check_output", return_value=sha), \
                    patch.object(Path, "replace", fail_at_meta):
                with self.assertRaisesRegex(PermissionError, "injected apply failure"):
                    restore(evidence)

            self.assertEqual(first.read_bytes(), b"old settings")
            self.assertEqual(first.stat().st_mode & 0o777, 0o640)
            self.assertFalse(created.parent.exists())
            self.assertEqual(mode.read_text(), "prepare\n")

    def test_interrupt_after_atomic_replace_restores_original_file(self):
        with tempfile.TemporaryDirectory() as directory, chdir(directory):
            output = Path("ProjectSettings/EditorSettings.asset")
            output.parent.mkdir()
            output.write_bytes(b"original")
            evidence, sha, mode = self.build_complete_evidence({output.as_posix(): b"replacement"})
            replace = Path.replace

            def interrupt_after_replace(source, destination):
                result = replace(source, destination)
                if source.suffix == ".incoming" and destination == output:
                    raise KeyboardInterrupt()
                return result

            with patch("restore_unity_p0.subprocess.check_output", return_value=sha), \
                    patch.object(Path, "replace", interrupt_after_replace):
                with self.assertRaises(KeyboardInterrupt):
                    restore(evidence)

            self.assertEqual(output.read_bytes(), b"original")
            self.assertEqual(mode.read_text(), "prepare\n")

    def test_missing_required_output_keeps_existing_files_and_mode(self):
        with tempfile.TemporaryDirectory() as directory, chdir(directory):
            output = Path("ProjectSettings/EditorSettings.asset")
            output.parent.mkdir()
            output.write_bytes(b"old settings")
            mode = Path("production/ci/p0-mode.txt")
            mode.parent.mkdir(parents=True)
            mode.write_text("prepare\n")
            evidence = Path("evidence")
            evidence.mkdir()
            generated = b"new settings"
            source_sha = "a" * 40
            (evidence / "validation.json").write_text(json.dumps({
                "source_sha": source_sha,
                "mode": "prepare",
                "status": "prepared-candidate",
                "changed_files_sha256": {
                    output.as_posix(): hashlib.sha256(generated).hexdigest(),
                },
            }))
            with ZipFile(evidence / "candidate-files.zip", "w") as archive:
                archive.writestr(output.as_posix(), generated)

            with patch("restore_unity_p0.subprocess.check_output", return_value=source_sha):
                with self.assertRaisesRegex(ValueError, "lacks required Unity output"):
                    restore(evidence)

            self.assertEqual(output.read_bytes(), b"old settings")
            self.assertEqual(mode.read_text(), "prepare\n")

    def test_corrupt_later_member_is_rejected_before_any_file_is_written(self):
        package = io.BytesIO()
        with ZipFile(package, "w") as z:
            z.writestr("ProjectSettings/AudioManager.asset", b"valid")
            z.writestr("ProjectSettings/GraphicsSettings.asset", b"corrupt")
        package.seek(0)
        expected = {
            "ProjectSettings/AudioManager.asset": hashlib.sha256(b"valid").hexdigest(),
            "ProjectSettings/GraphicsSettings.asset": hashlib.sha256(b"different").hexdigest(),
        }
        with ZipFile(package) as archive:
            with self.assertRaisesRegex(ValueError, "Candidate file digest differs"):
                validate_candidate_contents(archive, expected)

    def test_missing_new_asset_meta_is_rejected_before_restore(self):
        package = io.BytesIO()
        name = "Assets/Game/Resources/World/EchoWell/Tiles/NewUntrackedTile.asset"
        with ZipFile(package, "w") as z:
            z.writestr(name, b"test")
        package.seek(0)
        with ZipFile(package) as archive:
            with self.assertRaisesRegex(ValueError, "Candidate asset lacks metadata"):
                validate_candidate_contents(
                    archive, {name: hashlib.sha256(b"test").hexdigest()})


class InstallerFolderTests(unittest.TestCase):
    def test_directory_meta_without_asset_is_created_and_install_is_idempotent(self):
        with tempfile.TemporaryDirectory() as root:
            destination = Path(root)
            folder = Path("Assets/Gaming Is Love/EmptyVendorFolder")
            files = {Path(str(folder) + ".meta"): b"folder meta", folder: None}
            with patch.object(install_ork, "PROJECT", destination):
                self.assertEqual(install_ork.install(files), 2)
                self.assertTrue((destination / folder).is_dir())
                self.assertEqual((destination / (str(folder) + ".meta")).read_bytes(),
                                 b"folder meta")
                self.assertEqual(install_ork.install(files), 0)



class VendorAssetStreamingTests(unittest.TestCase):
    def test_spooled_large_vendor_asset_installs_without_whole_payload_read(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            name = Path("Assets/Gaming Is Love/Test Packages/large.bin")
            with SpooledTemporaryFile(max_size=1024) as spool:
                original = b"ORK3-stream-test" * 120000
                spool.write(original)
                spool.seek(0)
                self.assertTrue(spool._rolled)
                with patch.object(install_ork, "PROJECT", root):
                    self.assertEqual(install_ork.install({name: spool}), 1)
                    self.assertEqual((root / name).stat().st_size, len(original))
                    self.assertEqual(install_ork.install({name: spool}), 0,
                                     "An identical vendor payload is idempotent.")
                    with (root / name).open("ab") as output:
                        output.write(b"corrupted")
                    with self.assertRaisesRegex(ValueError, "Existing asset differs"):
                        install_ork.install({name: spool})



class EchoWellRouteComparisonTests(unittest.TestCase):
    def test_both_routes_must_have_exactly_one_equal_fresh_start(self):
        bell = "RPG_ROUTE_START:BELL:shared"
        combat = "RPG_ROUTE_START:COMBAT:shared"
        self.assertEqual(validate_trial_route_starts(bell + "\n" + combat), [])
        for invalid in (bell, bell + "\n" + combat + "\n" + combat,
                        bell + "\n" + combat.replace("shared", "different")):
            self.assertTrue(validate_trial_route_starts(invalid))


class PerformanceSummaryTests(unittest.TestCase):
    def setUp(self):
        self.performance = {
            "environment": "Unity Editor Play Mode (GameCI Linux; not player hardware)",
            "frame_samples": 240,
            "frame_time_ms_p50": 16.7,
            "frame_time_ms_p95": 23.4,
            "frame_time_ms_max": 41.2,
            "gc_gen0_collections_delta": 3,
            "gc_gen1_collections_delta": 1,
            "gc_gen2_collections_delta": 0,
            "managed_heap_start_bytes": 1048576,
            "managed_heap_end_bytes": 2097152,
            "managed_heap_peak_bytes": 3145728,
        }

    def test_summary_exposes_frame_time_gc_and_heap_trends(self):
        summary = format_performance_summary(self.performance)
        self.assertIn("Frames sampled: 240", summary)
        self.assertIn("P50 16.70 ms; P95 23.40 ms; max 41.20 ms", summary)
        self.assertIn("Gen0 +3; Gen1 +1; Gen2 +0", summary)
        self.assertIn("start 1.00 MiB; peak 3.00 MiB; end 2.00 MiB", summary)
        self.assertIn("not a player-hardware benchmark", summary)

    def test_missing_performance_sample_has_no_claim(self):
        self.assertEqual(format_performance_summary(None), "")
        self.assertEqual(format_performance_summary({}), "")
        self.assertEqual(format_performance_summary([]), "")

    def test_invalid_or_incomplete_samples_cannot_crash_summary(self):
        invalid = (
            {"frame_samples": 0},
            {"frame_time_ms_p95": float("nan")},
            {"frame_time_ms_p95": float("inf")},
            {"frame_time_ms_p95": 0},
            {"frame_time_ms_p95": 100},
            {"managed_heap_peak_bytes": 0},
            {"gc_gen1_collections_delta": -1},
            {"frame_samples": True},
            {"gc_gen0_collections_delta": 0.1},
            {"environment": ["not", "text"]},
        )
        for patch in invalid:
            with self.subTest(patch=patch):
                performance = dict(self.performance)
                performance.update(patch)
                self.assertEqual(format_performance_summary(performance), "")

    def test_environment_is_rendered_on_one_line(self):
        performance = dict(self.performance)
        performance["environment"] = "Unity Editor\nmalicious next line"
        self.assertIn("- Environment: Unity Editor malicious next line\n",
                      format_performance_summary(performance))

class BuildProfilePlayerEvidenceTests(unittest.TestCase):
    def sample(self):
        return {
            "schema_version": 1, "unity_version": "6000.6.8f1",
            "platform_guid": "cb423bfea44b4d658edb8bc5d91a3024",
            "target": "StandaloneLinux64",
            "test_profile": "Assets/Settings/Build Profiles/Rpg Test Linux.asset",
            "scripting_backend": "Mono2x",
            "scenes": ["Assets/Game/Scenes/Bootstrap.unity",
                       "Assets/Game/Scenes/Sandbox/EchoWellTrial.unity"],
            "result": "Succeeded", "development_build": True,
            "total_errors": 0, "executable_bytes": 40000,
            "build_report_bytes": 90000, "data_directory_present": True, "save_restart_passed": True,
            "portrait_hud_passed": True, "role_battle_passed": True,
            "environment": "Unity Linux Editor CI; real Player; not a user device",
        }

    def test_requires_real_build_and_global_scene_list(self):
        self.assertEqual(validate_build_profile_player(self.sample()), [])
        for name, changed in [
            ("no_executable", 0), ("non_linux", 1), ("test_as_release", False),
            ("wrong_scenes", []), ("bad_backend", "Other"),
            ("missing_restart", False), ("portrait_hud", False), ("role_battle", False),
        ]:
            with self.subTest(name=name):
                report = self.sample()
                key = {"no_executable": "executable_bytes", "non_linux": "target",
                       "test_as_release": "development_build", "wrong_scenes": "scenes",
                       "bad_backend": "scripting_backend",
                       "missing_restart": "save_restart_passed", "portrait_hud": "portrait_hud_passed",
                       "role_battle": "role_battle_passed"}[name]
                report[key] = changed
                self.assertTrue(validate_build_profile_player(report))

    def release_sample(self):
        return {
            "schema_version": 1, "unity_version": "6000.6.8f1",
            "platform_guid": "cb423bfea44b4d658edb8bc5d91a3024",
            "target": "StandaloneLinux64",
            "release_profile": "Assets/Settings/Build Profiles/Rpg Release Linux.asset",
            "scripting_backend": "Mono2x",
            "scenes": ["Assets/Game/Scenes/Bootstrap.unity",
                       "Assets/Game/Scenes/Sandbox/EchoWellTrial.unity"],
            "result": "Succeeded", "development_build": False,
            "total_errors": 0, "executable_bytes": 40000,
            "build_report_bytes": 90000, "data_directory_present": True,
            "test_hooks_absent": True, "booted_to_title": True, "boot_exceptions": 0,
            "environment": "Unity Linux Editor CI; real Release Player; not a user device",
        }

    def test_release_player_must_be_non_development_hookless_and_boot_to_title(self):
        self.assertEqual(validate_release_player(self.release_sample()), [])
        for key, changed in [
            ("development_build", True), ("test_hooks_absent", False),
            ("booted_to_title", False), ("boot_exceptions", 2),
            ("release_profile", "Assets/Settings/Build Profiles/Rpg Test Linux.asset"),
            ("executable_bytes", 0), ("scenes", []), ("scripting_backend", "Other"),
            ("environment", "my laptop"), ("development_build", 0),
        ]:
            with self.subTest(key=key, changed=changed):
                report = self.release_sample()
                report[key] = changed
                self.assertTrue(validate_release_player(report))
        self.assertTrue(validate_release_player([]))

    def test_requires_each_native_role_battle_frame_at_its_window_size(self):
        with tempfile.TemporaryDirectory() as directory:
            builds = Path(directory)
            for width, height in ((960, 540), (320, 800)):
                for stage in ("threat", "wounded", "interrupted", "punish"):
                    frame = builds / f"role-battle-{width}x{height}-{stage}.png"
                    frame.write_bytes(
                        b"\x89PNG\r\n\x1a\n\x00\x00\x00\x0dIHDR"
                        + struct.pack(">II", width, height) + b"\x00" * 1024
                    )
            self.assertEqual(validate_role_battle_player_frames(builds), [])
            portrait = builds / "role-battle-320x800-interrupted.png"
            portrait.write_bytes((builds / "role-battle-960x540-interrupted.png").read_bytes())
            self.assertEqual(len(validate_role_battle_player_frames(builds)), 1)
            portrait.unlink()
            self.assertEqual(len(validate_role_battle_player_frames(builds)), 1)


class MemoryPhasesEvidenceTests(unittest.TestCase):
    def sample(self, phase, scene):
        return {
            "phase": phase, "scene": scene, "unity_frame": 100,
            "managed_gc_heap_bytes": 20000000,
            "unity_managed_used_bytes": 10000000,
            "unity_managed_reserved_bytes": 40000000,
            "unity_total_allocated_bytes": 50000000,
            "unity_total_reserved_bytes": 60000000,
            "unity_unused_reserved_bytes": 10000000,
            "loaded_game_objects": 120, "loaded_textures": 10,
            "loaded_audio_clips": 2,
        }

    def evidence(self):
        scenes = ("Bootstrap", "EchoWellTrial", "EchoWellTrial",
                  "EchoWellTrial", "Bootstrap")
        return {
            "schema_version": 1,
            "unity_version": "6000.6.8f1",
            "scenario": "echo-well-enter-rescue-reload-return",
            "environment": "Unity Editor Play Mode (GameCI Linux container; not player hardware)",
            "sample_source": "UnityEngine.Profiling.Profiler + System.GC",
            "snapshots": [dict(self.sample(phase, scene), unity_frame=100 + 100 * index)
                          for index, (phase, scene) in enumerate(zip(MEMORY_PHASES, scenes))],
            "bootstrap_managed_gc_heap_delta_bytes": 0,
            "bootstrap_unity_total_allocated_delta_bytes": 0,
        }

    def test_real_metrics_can_be_compared_without_declaring_growth_a_leak(self):
        data = self.evidence()
        data["snapshots"][-1]["managed_gc_heap_bytes"] += 2048
        data["bootstrap_managed_gc_heap_delta_bytes"] = 2048
        self.assertEqual(validate_memory_phases(data), [])

    def test_missing_unreal_or_misordered_samples_are_rejected(self):
        for mutation in ("empty", "wrong_scene", "negative", "bool", "delta",
                         "duplicate_frame", "rewound_frame"):
            with self.subTest(mutation=mutation):
                data = self.evidence()
                if mutation == "empty":
                    data["snapshots"] = []
                elif mutation == "wrong_scene":
                    data["snapshots"][2]["scene"] = "Bootstrap"
                elif mutation == "negative":
                    data["snapshots"][1]["loaded_textures"] = -1
                elif mutation == "bool":
                    data["snapshots"][3]["managed_gc_heap_bytes"] = True
                elif mutation == "delta":
                    data["bootstrap_unity_total_allocated_delta_bytes"] = 999
                elif mutation == "duplicate_frame":
                    data["snapshots"][2]["unity_frame"] = data["snapshots"][1]["unity_frame"]
                elif mutation == "rewound_frame":
                    data["snapshots"][3]["unity_frame"] = 1
                self.assertTrue(validate_memory_phases(data), mutation)


class EchoWellAcceptanceContractTests(unittest.TestCase):
    def test_new_nunit_case_is_discovered_from_real_fixture_without_weakening_manifest(self):
        with tempfile.TemporaryDirectory() as root:
            source_root = Path(root)
            case = source_root / "Assets/Game/Tests/Editor/NovelGameplayTests.cs"
            case.parent.mkdir(parents=True)
            fixture = (
                "namespace Rpg.Tests.Editor {\n"
                "  public sealed class NovelGameplayTests {\n"
                "    [Test, Order(9)] public void ChecksFreshMovement() {}\n"
                "  }\n"
                "}\n"
            )
            case.write_text(fixture, encoding="utf-8")
            name = "Rpg.Tests.Editor.NovelGameplayTests.ChecksFreshMovement"
            self.assertIn(name, expected_tests_for("verify", True, source_root))
            self.assertNotIn(name, expected_tests_for("prepare", True, source_root))
            # Deleting the EchoWell trial scene must not narrow verify.
            self.assertIn(name, expected_tests_for("verify", False, source_root))
            self.assertNotIn(name, expected_tests_for("prepare", False, source_root))
            # A real source fixture is required; comments, method names
            # without NUnit attributes, and foreign namespaces are not tests.
            case.write_text(fixture.replace("[Test, Order(9)]", "// [Test, Order(9)]"),
                            encoding="utf-8")
            self.assertNotIn(name, expected_tests_for("verify", True, source_root))
            case.write_text(fixture.replace("Rpg.Tests.Editor", "Other.Tests"),
                            encoding="utf-8")
            self.assertNotIn(name, expected_tests_for("verify", True, source_root))
            case.write_text(fixture.replace("class NovelGameplayTests", "class OtherTests"),
                            encoding="utf-8")
            self.assertNotIn(name, expected_tests_for("verify", True, source_root))

    def test_duplicate_nunit_declarations_are_rejected_in_preflight(self):
        with tempfile.TemporaryDirectory() as root:
            source_root = Path(root)
            case = source_root / "Assets/Game/Tests/Editor/DuplicateTests.cs"
            case.parent.mkdir(parents=True)
            case.write_text(
                "namespace Rpg.Tests.Editor { public sealed class DuplicateTests {\n"
                "  [Test] public void Repeated() {}\n"
                "  [Test] public void Repeated() {}\n"
                "} }\n", encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "Duplicate NUnit test declaration"):
                expected_tests_for("verify", True, source_root)
            # Prepare deliberately only preflights P0BootstrapTests.
            self.assertNotIn(
                "Rpg.Tests.Editor.DuplicateTests.Repeated",
                expected_tests_for("prepare", True, source_root))

    def test_formation_stepping_translation_requires_real_nunit_case(self):
        with tempfile.TemporaryDirectory() as root:
            source_root = Path(root)
            case_file = source_root / "Assets/Game/Tests/Editor/EchoWellLocalizedRescueCopyTests.cs"
            case_file.parent.mkdir(parents=True)
            method = "FormationToggleExplainsSteppingInBothLanguages"
            full_name = "Rpg.Tests.Editor.EchoWellLocalizedRescueCopyTests." + method
            case_file.write_text("[Test] public void " + method + "() { }",
                                 encoding="utf-8")
            self.assertIn(full_name, expected_tests_for("verify", True, source_root))
            self.assertNotIn(full_name, expected_tests_for("prepare", True, source_root))
            case_file.write_text("public void " + method + "() { }",
                                 encoding="utf-8")
            self.assertNotIn(full_name, expected_tests_for("verify", True, source_root))

    def test_destroyed_ork_actor_lookup_is_required_only_with_real_nunit_case(self):
        with tempfile.TemporaryDirectory() as root:
            source_root = Path(root)
            case_file = source_root / "Assets/Game/Tests/Editor/EchoWellTrialTests.cs"
            case_file.parent.mkdir(parents=True)
            method = "BattleChooserActorLookupIgnoresDestroyedOrMissingActors"
            full_name = "Rpg.Tests.Editor.EchoWellTrialTests." + method
            case_file.write_text("[Test] public void " + method + "() { }",
                                 encoding="utf-8")
            self.assertIn(full_name, expected_tests_for("verify", True, source_root))
            self.assertNotIn(full_name, expected_tests_for("prepare", True, source_root))
            # No source method, no expected test: neither missing tests nor
            # arbitrary unexpected test names may pass the P0 acceptance set.
            case_file.write_text("public void " + method + "() { }",
                                 encoding="utf-8")
            self.assertNotIn(full_name, expected_tests_for("verify", True, source_root))

    def test_nunit_step_boundary_test_must_be_exactly_declared(self):
        with tempfile.TemporaryDirectory() as root:
            source_root = Path(root)
            test_file = source_root / "Assets/Game/Tests/Editor/EchoWellCompanionActionTests.cs"
            test_file.parent.mkdir(parents=True)
            method = "OrkStepMustKeepWholeCombatantInsideSavedBattleBounds"
            full_name = "Rpg.Tests.Editor.EchoWellCompanionActionTests." + method
            test_file.write_text(
                "[Test] public void " + method + "() { }", encoding="utf-8"
            )
            self.assertIn(full_name, expected_tests_for("verify", True, source_root))
            self.assertNotIn(full_name, expected_tests_for("prepare", True, source_root))
            # A source-level name alone must not be accepted without NUnit's
            # Test attribute; the collector still rejects unexpected results.
            test_file.write_text(
                "public void " + method + "() { }", encoding="utf-8"
            )
            self.assertNotIn(full_name, expected_tests_for("verify", True, source_root))

    def test_paused_leader_animation_test_is_required_in_verify(self):
        with tempfile.TemporaryDirectory() as root:
            source_root = Path(root)
            animation_file = source_root / "Assets/Game/Tests/Editor/RpgPlayerVisualAnimationTests.cs"
            animation_file.parent.mkdir(parents=True)
            method_name = "LeaderActionAndHitFeedbackExpireDuringPausedOrkClock"
            animation_file.write_text(
                f"[UnityTest] public IEnumerator {method_name}() {{ yield break; }}",
                encoding="utf-8",
            )
            full_name = f"Rpg.Tests.Editor.RpgPlayerVisualAnimationTests.{method_name}"
            self.assertIn(full_name, expected_tests_for("verify", True, source_root))
            # A general (non-trial) test stays required without the trial scene.
            self.assertIn(full_name, expected_tests_for("verify", False, source_root))
            self.assertNotIn(full_name, expected_tests_for("prepare", True, source_root))

    def test_real_carried_bell_knockback_is_an_exact_candidate_unitytest(self):
        with tempfile.TemporaryDirectory() as root:
            source_root = Path(root)
            case_file = source_root / "Assets/Game/Tests/Editor/EchoWellTrialTests.cs"
            case_file.parent.mkdir(parents=True)
            method = "BeastKnockbackKeepsCarriedBellWithRescuerOnContactFrame"
            case_file.write_text(
                "[UnityTest] public IEnumerator " + method +
                "() { yield break; }", encoding="utf-8",
            )
            full_name = "Rpg.Tests.Editor.EchoWellTrialTests." + method
            self.assertIn(full_name, expected_tests_for("verify", True, source_root))
            self.assertNotIn(full_name, expected_tests_for("prepare", True, source_root))
            # Removing the real UnityTest attribute cannot satisfy the
            # manifest merely by leaving the method name in source text.
            case_file.write_text(
                "public IEnumerator " + method + "() { yield break; }",
                encoding="utf-8",
            )
            self.assertNotIn(full_name, expected_tests_for("verify", True, source_root))

    def test_paused_escort_retry_is_required_without_loosening_p0_manifest(self):
        with tempfile.TemporaryDirectory() as root:
            source_root = Path(root)
            case_file = source_root / "Assets/Game/Tests/Editor/EchoWellTrialTests.cs"
            case_file.parent.mkdir(parents=True)
            method = "PausedEscortRetryClearsWaitingVisualBeforeNextFrame"
            name = "Rpg.Tests.Editor.EchoWellTrialTests." + method
            case_file.write_text(
                "[UnityTest] public IEnumerator " + method +
                "() { yield break; }", encoding="utf-8",
            )
            self.assertIn(name, expected_tests_for("verify", True, source_root))
            self.assertNotIn(name, expected_tests_for("prepare", True, source_root))
            case_file.write_text(
                "public IEnumerator " + method + "() { yield break; }",
                encoding="utf-8",
            )
            self.assertNotIn(name, expected_tests_for("verify", True, source_root))

    def test_ork_battle_test_and_runtime_marker_are_required(self):
        self.assertIn(
            "Rpg.Tests.Editor.EchoWellOrkBattleTests.ThreePlayerCombatantsEnterOneOrkTurnBasedBattle",
            TRIAL_TESTS,
        )
        self.assertIn("RPG_ORK_BATTLE_VALIDATED", TRIAL_MARKERS)
        self.assertIn("RPG_DIRECT_RESCUE_VALIDATED", TRIAL_MARKERS)
        self.assertIn(
            "Rpg.Tests.Editor.EchoWellTrialTests.PlayerCanRingWrapRetreatAndRetry",
            TRIAL_TESTS,
        )
        self.assertIn("RPG_SIGNAL_VALIDATED", TRIAL_MARKERS)


    def test_title_gamepad_regression_uses_accurate_collector_name(self):
        with tempfile.TemporaryDirectory() as root:
            source_root = Path(root)
            case_file = source_root / "Assets/Game/Tests/Editor/RpgTitleGamepadEntryTests.cs"
            case_file.parent.mkdir(parents=True)
            method = "GamepadSubmitOnTitleDoesNotEnterTrialOrChangeFormation"
            case_file.write_text(
                "[UnityTest] public IEnumerator " + method +
                "() { yield break; }", encoding="utf-8",
            )
            name = "Rpg.Tests.Editor.RpgTitleGamepadEntryTests." + method
            expected = expected_tests_for("verify", True, source_root)
            self.assertIn(name, expected)


class OrkUiAcceptanceContractTests(unittest.TestCase):
    def test_unity_ui_surface_test_and_runtime_marker_are_required(self):
        self.assertEqual(
            ORK_UI_TESTS,
            {"Rpg.Tests.Editor.MakinomUiIntegrationSurfaceTests.UnityUiModuleExposesItsSystemSettingsAndCreationCommands"},
        )
        self.assertEqual(ORK_UI_MARKER, "RPG_ORK_UI_SURFACE_VALIDATED")


class Urp2DAcceptanceContractTests(unittest.TestCase):
    def test_real_urp_2d_runtime_test_and_marker_are_required(self):
        self.assertIn(
            "Rpg.Tests.Editor.P0BootstrapTests.Urp2DRendererIsTheOnlyActivePipeline",
            EXPECTED_TESTS,
        )
        self.assertEqual(URP2D_MARKER, "RPG_URP2D_VALIDATED")
        self.assertIn(
            "Rpg.Tests.Editor.RpgInputSystemTests.InputActionsHaveSeparateContextsAndKeepBothBackendsEnabled",
            INPUT_SYSTEM_TESTS,
        )
        self.assertIn(
            "Rpg.Tests.Editor.RpgInputSystemTests.EntryAndGameplayContextsRouteLiveKeyboardAndGamepadEvents",
            INPUT_SYSTEM_TESTS,
        )

    def test_prepare_and_verify_expect_only_the_tests_the_workflow_runs(self):
        self.assertEqual(len(EXPECTED_TESTS), 4)
        with tempfile.TemporaryDirectory() as root:
            source_root = Path(root)
            # Test manifest discovery must be isolated from the actual
            # checked-out candidate. The live M2 NUnit test is intentional.
            self.assertEqual(
                expected_tests_for("prepare", True, source_root=source_root),
                EXPECTED_TESTS,
            )
            baseline = EXPECTED_TESTS | TRIAL_TESTS | INPUT_SYSTEM_TESTS | ORK_UI_TESTS
            verify_tests = expected_tests_for("verify", True, source_root=source_root)
            self.assertEqual(verify_tests, baseline)
            self.assertEqual(len(verify_tests), 9)

            battle_file = source_root / "Assets/Game/Tests/Editor/EchoWellOrkBattleTests.cs"
            battle_file.parent.mkdir(parents=True)
            battle_file.write_text(
                "[UnityTest] public IEnumerator "
                "BattleBackCancelEventRetreatsAndReleasesOrkParticipants() { yield break; }",
                encoding="utf-8",
            )
            added = expected_tests_for("verify", True, source_root=source_root)
            self.assertEqual(
                added,
                baseline | {
                    "Rpg.Tests.Editor.EchoWellOrkBattleTests.BattleBackCancelEventRetreatsAndReleasesOrkParticipants",
                },
            )
            self.assertEqual(len(added), 10)

            title_file = source_root / "Assets/Game/Tests/Editor/RpgTitleGamepadEntryTests.cs"
            title_file.write_text(
                "[UnityTest] public IEnumerator "
                "GamepadSubmitOnTitleDoesNotEnterTrialOrChangeFormation() { yield break; }",
                encoding="utf-8",
            )
            self.assertEqual(len(expected_tests_for("verify", True, source_root=source_root)), 11)
            self.assertEqual(
                expected_tests_for("prepare", True, source_root=source_root), EXPECTED_TESTS
            )
            # A method without UnityTest cannot satisfy the acceptance contract.
            title_file.write_text(
                "public IEnumerator GamepadSubmitOnTitleDoesNotEnterTrialOrChangeFormation()"
                " { yield break; }", encoding="utf-8"
            )
            self.assertEqual(len(expected_tests_for("verify", True, source_root=source_root)), 10)

            localized_file = source_root / "Assets/Game/Tests/Editor/EchoWellTrialTests.cs"
            localized_file.write_text(
                "[UnityTest] public IEnumerator "
                "ReturnScreenKeepsRescueOutcomeLocalizedAcrossLanguageChanges()"
                " { yield break; }", encoding="utf-8"
            )
            self.assertEqual(len(expected_tests_for("verify", True, source_root=source_root)), 11)

            audio_file = source_root / "Assets/Game/Tests/Editor/P0BootstrapTests.cs"
            audio_file.write_text(
                "[UnityTest, Order(30)] public IEnumerator "
                "EchoWellAudioMuteSurvivesSceneRerouting() { yield break; }",
                encoding="utf-8"
            )
            self.assertEqual(len(expected_tests_for("verify", True, source_root=source_root)), 12)
            prepare_tests = EXPECTED_TESTS | {
                "Rpg.Tests.Editor.P0BootstrapTests.EchoWellAudioMuteSurvivesSceneRerouting",
            }
            self.assertEqual(expected_tests_for("prepare", True, source_root=source_root), prepare_tests)

            input_file = source_root / "Assets/Game/Tests/Editor/RpgInputSystemTests.cs"
            input_file.write_text(
                "[UnityTest] public IEnumerator "
                "GamepadSubmitOnFocusedEntrySfxButtonDoesNotStartTheTrial()"
                " { yield break; }", encoding="utf-8"
            )
            expected = expected_tests_for("verify", True, source_root=source_root)
            self.assertEqual(len(expected), 13)
            self.assertIn(
                "Rpg.Tests.Editor.RpgInputSystemTests.GamepadSubmitOnFocusedEntrySfxButtonDoesNotStartTheTrial",
                expected,
            )
            # An independent Story 003 test also becomes a required real
            # UnityTest when its source file exists in the final candidate.
            threat_file = source_root / "Assets/Game/Tests/Editor/EchoWellThreatPreviewTests.cs"
            threat_file.write_text(
                "[UnityTest] public IEnumerator "
                "SideBellLureDisplaysRealPursuitAndExpiresAfterWrapping()"
                " { yield break; }", encoding="utf-8"
            )
            expected = expected_tests_for("verify", True, source_root=source_root)
            self.assertEqual(len(expected), 14)
            self.assertIn(
                "Rpg.Tests.Editor.EchoWellThreatPreviewTests.SideBellLureDisplaysRealPursuitAndExpiresAfterWrapping",
                expected,
            )
            # Newly declared M9 Play Mode tests must be required by the
            # same-SHA collector; 15/15 Unity success cannot be rejected by
            # an outdated expected-test registry.
            language_file = source_root / "Assets/Game/Tests/Editor/RpgUiLocalizationTests.cs"
            language_file.write_text(
                "[UnityTest] public IEnumerator "
                "PlayerLanguageChoiceSurvivesFreshPlayAndUpdatesEntryUi()"
                " { yield break; }", encoding="utf-8"
            )
            expected = expected_tests_for("verify", True, source_root=source_root)
            self.assertEqual(len(expected), 15)
            self.assertIn(
                "Rpg.Tests.Editor.RpgUiLocalizationTests.PlayerLanguageChoiceSurvivesFreshPlayAndUpdatesEntryUi",
                expected,
            )
            self.assertEqual(expected_tests_for("prepare", True, source_root=source_root), prepare_tests)
            # A newly declared bell-only rescue must be included in the exact
            # same-SHA acceptance set, not treated as an unexpected extra test.
            localized_file.write_text(
                localized_file.read_text(encoding="utf-8") +
                "\n[UnityTest] public IEnumerator "
                "BellOnlyRescueWorksWithoutOptionalCluesOrEscortRope()"
                " { yield break; }", encoding="utf-8"
            )
            with_bell = expected_tests_for("verify", True, source_root=source_root)
            self.assertEqual(len(with_bell), 16)
            self.assertIn(
                "Rpg.Tests.Editor.EchoWellTrialTests.BellOnlyRescueWorksWithoutOptionalCluesOrEscortRope",
                with_bell,
            )
            self.assertEqual(expected_tests_for("prepare", True, source_root=source_root), prepare_tests)
            # An ORK attack-animation UnityTest must also be part of the
            # strict same-SHA manifest; actual Unity success alone is insufficient.
            localized_file.write_text(
                localized_file.read_text(encoding="utf-8") +
                "\n[UnityTest] public IEnumerator "
                "AcceptedOrkLeaderAttackShowsActualPlayerActionClip()"
                " { yield break; }", encoding="utf-8",
            )
            expected_attack = expected_tests_for("verify", True, source_root=source_root)
            self.assertEqual(len(expected_attack), 17)
            self.assertIn(
                "Rpg.Tests.Editor.EchoWellTrialTests.AcceptedOrkLeaderAttackShowsActualPlayerActionClip",
                expected_attack,
            )

            # Both actor animation regressions must be independently present
            # in the exact manifest for the combined attack-visual build.
            companion_file = source_root / "Assets/Game/Tests/Editor/EchoWellCompanionActionTests.cs"
            companion_file.write_text(
                "[UnityTest] public IEnumerator "
                "OrkAcceptedCompanionAttackChangesOnlyItsPixelPose()"
                " { yield break; }", encoding="utf-8",
            )
            combined = expected_tests_for("verify", True, source_root=source_root)
            self.assertEqual(len(combined), 18)
            self.assertIn(
                "Rpg.Tests.Editor.EchoWellCompanionActionTests.OrkAcceptedCompanionAttackChangesOnlyItsPixelPose",
                combined,
            )
            self.assertIn(
                "Rpg.Tests.Editor.EchoWellTrialTests.AcceptedOrkLeaderAttackShowsActualPlayerActionClip",
                combined,
            )

            # New S00 gamepad coverage must be recognized only when its
            # actual UnityTest method exists in the checked-out candidate.
            input_file.write_text(
                input_file.read_text(encoding="utf-8") +
                "\n[UnityTest] public IEnumerator "
                "WhitewaterCableRepairRequiresRealGamepadStickAndFreshSouthPress()"
                " { yield break; }", encoding="utf-8",
            )
            s00_pad = (
                "Rpg.Tests.Editor.RpgInputSystemTests."
                "WhitewaterCableRepairRequiresRealGamepadStickAndFreshSouthPress"
            )
            self.assertIn(s00_pad, expected_tests_for("verify", True, source_root))
            self.assertNotIn(s00_pad, expected_tests_for("prepare", True, source_root))
            self.assertEqual(len(expected_tests_for("verify", True, source_root)), 19)
            input_file.write_text(
                input_file.read_text(encoding="utf-8").replace(
                    "[UnityTest] public IEnumerator "
                    "WhitewaterCableRepairRequiresRealGamepadStickAndFreshSouthPress",
                    "public IEnumerator "
                    "WhitewaterCableRepairRequiresRealGamepadStickAndFreshSouthPress"
                ),
                encoding="utf-8",
            )
            self.assertNotIn(s00_pad, expected_tests_for("verify", True, source_root))

            # A new regular NUnit [Test] must count toward the exact
            # Unity acceptance set, including its prepare-mode subset.
            bootstrap = source_root / "Assets/Game/Tests/Editor/P0BootstrapTests.cs"
            bootstrap.write_text(
                bootstrap.read_text(encoding="utf-8") +
                "\n[Test, Order(8)] public void "
                "InvalidSavedBindingOverridesRecoverDefaultInputWithoutLosingValidRemaps() {}",
                encoding="utf-8",
            )
            added_test = (
                "Rpg.Tests.Editor.P0BootstrapTests."
                "InvalidSavedBindingOverridesRecoverDefaultInputWithoutLosingValidRemaps"
            )
            self.assertIn(added_test, expected_tests_for("verify", True, source_root))
            self.assertIn(added_test, expected_tests_for("prepare", True, source_root))
            bootstrap.write_text(
                bootstrap.read_text(encoding="utf-8").replace(
                    "[Test, Order(8)]", "// deleted Test attribute"
                ),
                encoding="utf-8",
            )
            self.assertNotIn(added_test, expected_tests_for("verify", True, source_root))


class PendingBranchCleanupWorkflowTests(unittest.TestCase):
    """Exercise the extracted cleanup script without real GitHub operations."""

    def load_cleanup(self):
        import os
        root = Path(__file__).resolve().parents[1]
        path = root / ".github/scripts/pending_cleanup.py"
        workflow = (root / ".github/workflows/close-merged-pending.yml").read_text(
            encoding="utf-8")
        self.assertIn("run: python3 .github/scripts/pending_cleanup.py", workflow)
        self.assertIn("actions: read", workflow)
        scope = {"__name__": "cleanup_under_test"}
        with patch.dict(os.environ, {"GITHUB_REPOSITORY": "jinze909/rpg",
                                    "GH_TOKEN": "test-only", "DRY_RUN": "false"}):
            exec(compile(path.read_text(encoding="utf-8"), str(path), "exec"), scope)
        scope["note"] = lambda message: None
        return scope

    def test_cleanup_refuses_queued_or_running_branch_ci(self):
        name, sha = "codex/pending/r5-ci-safety", "a" * 40
        for status in ("queued", "in_progress", "waiting", "requested", "pending", None):
            with self.subTest(status=status):
                scope = self.load_cleanup()
                calls = []
                def api(method, path, *args, **kwargs):
                    calls.append((method, path))
                    if path.startswith("/branches/"):
                        return {"protected": False, "commit": {"sha": sha}}
                    if path.startswith("/actions/runs?"):
                        return {"workflow_runs": [{"status": "completed"}, {"status": status}]}
                    self.fail("Unexpected API mutation: " + method + " " + path)
                scope["api"] = api
                scope["paged"] = lambda path: []
                self.assertFalse(scope["branch_safe"](name, sha))
                scope["delete_branch"](name, sha, "test")
                self.assertTrue(any("branch=codex%2Fpending%2Fr5-ci-safety" in path
                                    for method, path in calls))
                self.assertTrue(all(method == "GET" for method, path in calls))

    def test_cleanup_requires_current_unprotected_pending_ref_and_completed_ci(self):
        name, sha = "codex/pending/r5-ci-safety", "a" * 40
        for branch, allowed in (
            (None, False),
            ({"protected": True, "commit": {"sha": sha}}, False),
            ({"protected": False, "commit": {"sha": "b" * 40}}, False),
            ({"protected": False, "commit": {"sha": sha}}, True),
        ):
            with self.subTest(branch=branch):
                scope = self.load_cleanup()
                def api(method, path, *args, **kwargs):
                    self.assertEqual(method, "GET")
                    if path.startswith("/branches/"):
                        return branch
                    return {"workflow_runs": [{"status": "completed"}]}
                scope["api"] = api
                self.assertEqual(scope["branch_safe"](name, sha), allowed)
                for protected in ("main", "codex/dev", "feature/other"):
                    self.assertFalse(scope["branch_safe"](protected, sha))
        scope = self.load_cleanup()
        scope["api"] = lambda *a, **kw: (_ for _ in ()).throw(RuntimeError("API unavailable"))
        with self.assertRaisesRegex(RuntimeError, "API unavailable"):
            scope["branch_safe"](name, sha)

    def test_cleanup_close_and_delete_recheck_live_pr_and_active_ci(self):
        name, sha = "codex/pending/r5-ci-safety", "a" * 40
        pr = {"number": 7, "title": "test", "state": "open",
              "updated_at": "2026-11-01T00:00:00Z",
              "head": {"ref": name, "sha": sha}}
        for live, active, expected in (
            (dict(pr, updated_at="2026-11-02T00:00:00Z"), False, False),
            (pr, True, False),
            (pr, False, True),
        ):
            with self.subTest(active=active, expected=expected, live=live):
                scope = self.load_cleanup()
                writes = []
                def api(method, path, *args, **kwargs):
                    if method != "GET":
                        writes.append(method)
                        return None
                    if path == "/pulls/7":
                        return live
                    if path.startswith("/branches/"):
                        return {"protected": False, "commit": {"sha": sha}}
                    if path.startswith("/actions/runs?"):
                        return {"workflow_runs": [{"status": "queued" if active else "completed"}]}
                    self.fail("Unexpected path " + path)
                scope["api"] = api
                scope["paged"] = lambda path: [pr]  # new/live open PR blocks deletion
                self.assertEqual(scope["close_pr"](pr, "test", set()), expected)
                self.assertEqual(writes, ["POST", "PATCH"] if expected else [])
                scope["delete_branch"](name, sha, "test")
                self.assertNotIn("DELETE", writes)

    def run_idle_pass(self, commits_by_pr, fail=(), raw=None):
        """Run main() over fixed open PRs; return (closed {number: why}, commit listings requested)."""
        import collections
        import datetime as dt
        scope = self.load_cleanup()
        scope["NOW"] = dt.datetime(2026, 12, 9, tzinfo=dt.timezone.utc)
        idle, fresh = "2026-12-01T00:00:00Z", "2026-12-08T23:50:00Z"
        prs = [{"number": n, "title": "t", "updated_at": fresh if n == 9 else idle,
                "head": {"ref": f"codex/pending/p{n}", "sha": f"{n}" * 40,
                         "repo": {"full_name": "jinze909/rpg"}}}
               for n in sorted(commits_by_pr)]
        files = {n: [{"filename": f"f{n}.txt", "status": "modified", "sha": f"blob{n}"}]
                 for n in commits_by_pr}
        requested, closed = [], {}
        def paged(path):
            if path.startswith("/pulls?state=open"):
                return prs
            n = int(path.split("/")[2]) if path.startswith("/pulls/") else None
            if path.endswith("/files"):
                return files[n]
            if path.endswith("/commits"):
                requested.append(n)
                if n in fail:
                    raise RuntimeError("HTTP 502")
                if raw and n in raw:
                    if isinstance(raw[n], Exception):
                        raise raw[n]
                    return raw[n]
                return [{"commit": {"message": m}} for m in commits_by_pr[n]]
            return []
        scope["paged"] = paged
        scope["api"] = lambda method, path, *a, **kw: [] if method == "GET" else self.fail(method + " " + path)
        delivered = {"f5.txt": "blob5"}  # PR 5's only file is already in dev
        scope["dev_blob_index"] = lambda paths: (delivered, collections.defaultdict(set))
        scope["close_pr"] = lambda pr, why, in_use: closed.setdefault(pr["number"], why) or True
        self.assertEqual(scope["main"](), 0)
        return closed, requested

    def test_idle_rule_keeps_claude_code_session_prs(self):
        trailer = "Claude-Session: https://claude.ai/code/session_01AbC-x_9"
        closed, requested = self.run_idle_pass({
            1: ["Human change\n\nSigned-off-by: someone"],
            2: ["Fix\n\n" + trailer],
            3: ["first", "second\n\nCo-Authored-By: x\n" + trailer],
            4: ["mentions " + trailer + " inline", "  " + trailer, "claude-session: https://claude.ai/code/session_1",
                "Claude-Session: https://example.com/code/session_1", trailer + "/extra"],
            5: ["Delivered\n\n" + trailer],
            9: ["Fresh\n\n" + trailer],
        })
        self.assertEqual(set(closed), {1, 4, 5})
        self.assertEqual(closed[5], "改动的每个文件都已以完全相同的内容进入 codex/dev")
        self.assertEqual(closed[1], "超过 72 小时没有更新")
        # Commits are listed only for idle PRs that the delivered rule did not take.
        self.assertEqual(sorted(requested), [1, 2, 3, 4])

    def test_idle_rule_keeps_pr_when_commits_cannot_be_ruled_out(self):
        closed, _ = self.run_idle_pass({1: ["plain"] * 250, 2: ["plain"], 3: ["plain"]}, fail={3})
        self.assertEqual(set(closed), {2})  # 1: list may be truncated; 3: listing failed

    def test_idle_rule_keeps_pr_when_commit_list_is_malformed(self):
        import json
        trailer = "Claude-Session: https://claude.ai/code/session_01AbC"
        raw = {
            1: [],                                 # a PR always has a commit
            2: [{"commit": {}}],                   # KeyError
            3: [{"commit": {"message": None}}],    # not a string
            4: {"message": "not a list"},
            6: ["not a record"],                   # TypeError
            7: None,
            8: json.JSONDecodeError("bad", "", 0),  # ValueError from the API layer
            10: [{"commit": {"message": "Fix\r\n\r\n" + trailer + "\r\n"}}],  # CRLF trailer
        }
        closed, requested = self.run_idle_pass({n: [] for n in raw} | {11: ["plain human change"]}, raw=raw)
        self.assertEqual(set(closed), {11})
        self.assertEqual(sorted(requested), [1, 2, 3, 4, 6, 7, 8, 10, 11])

    def test_cleanup_dry_run_and_archive_keep_commits(self):
        name, sha = "codex/pending/r5-ci-safety", "a" * 40
        scope = self.load_cleanup()
        calls = []
        def api(method, path, *args, **kwargs):
            calls.append((method, path))
            if path.startswith("/branches/"):
                return {"protected": False, "commit": {"sha": sha}}
            if path.startswith("/actions/runs?"):
                return {"workflow_runs": []}
            return None
        scope["api"] = api
        scope["paged"] = lambda path: []
        scope["DRY"] = True
        scope["delete_branch"](name, sha, "test")
        self.assertTrue(all(method == "GET" for method, path in calls))
        scope["DRY"] = False
        scope["delete_branch"](name, sha, "test")
        self.assertEqual(calls[-1], ("DELETE", "/git/refs/heads/" + name))


    def test_closed_head_index_requires_same_repo_name_and_exact_sha(self):
        scope = self.load_cleanup()
        repo = {"full_name": "jinze909/rpg"}
        sha, name = "a" * 40, "codex/pending/closed-example"
        scope["paged"] = lambda path: [
            {"number": 1, "head": {"repo": repo, "ref": name, "sha": sha}},
            {"number": 2, "head": {"repo": {"full_name": "other/rpg"}, "ref": name, "sha": sha}},
            {"number": 3, "head": {"repo": repo, "ref": "other", "sha": sha}},
            {"number": 4, "head": {"repo": None, "ref": name, "sha": sha}},
        ]
        index = scope["closed_head_index"]()
        self.assertEqual(dict(index), {(name, sha): {1}})
        self.assertFalse(index.get((name, "b" * 40)))
        self.assertFalse(index.get((name + "-other", sha)))

    def test_archive_tag_deletion_is_exact_live_and_dry_run_safe(self):
        name, sha = "codex/pending/closed-example", "a" * 40
        obj = {"type": "commit", "sha": sha}
        live = {"state": "closed", "head": {"ref": name, "sha": sha,
                "repo": {"full_name": "jinze909/rpg"}}, "base": {"ref": "codex/dev"}}
        for ref, pr, current, dry, expected in (
            ("refs/tags/archive/closed-example", live, obj, False, True),
            ("refs/tags/archive/closed-example-" + sha[:7], live, obj, False, True),
            ("refs/tags/archive/closed-example", live, obj, True, False),
            ("refs/tags/archive/closed-example", dict(live, state="open"), obj, False, False),
            ("refs/tags/archive/closed-example", live, {"type": "commit", "sha": "b" * 40}, False, False),
            ("refs/tags/archive/other", live, obj, False, False),
            ("refs/tags/archive-other", live, obj, False, False),
        ):
            with self.subTest(ref=ref, dry=dry, expected=expected):
                scope = self.load_cleanup()
                scope["DRY"] = dry
                writes = []
                def api(method, path, *args, **kwargs):
                    if method == "DELETE":
                        writes.append(path)
                        return None
                    if path == "/pulls/1":
                        return pr
                    if path.startswith("/git/ref/tags/"):
                        return {"object": current}
                    self.fail("Unexpected API " + method + " " + path)
                scope["api"] = api
                scope["drop_redundant_archive_tag"](
                    {"ref": ref, "object": obj}, {(name, sha): {1}})
                self.assertEqual(writes, ["/git/" + ref] if expected else [])


class UnityTestManifestPreflightTests(unittest.TestCase):
    def test_live_editor_unitytests_are_registered_before_unity_starts(self):
        root = Path(__file__).resolve().parents[1]
        unregistered = unregistered_unitytest_methods(
            root, "verify", (root / TRIAL_SCENE).is_file())
        self.assertEqual(unregistered, set(),
                         "Register every new UnityTest in the exact P0 manifest.")

    def test_missing_playmode_registration_is_detected_but_never_auto_accepted(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            editor = root / "Assets/Game/Tests/Editor"
            editor.mkdir(parents=True)
            fixture = editor / "EchoWellTrialTests.cs"
            fixture.write_text(
                "namespace Rpg.Tests.Editor { class EchoWellTrialTests {\n"
                "[UnityTest] public IEnumerator PlayerCanRingWrapRetreatAndRetry() { yield break; }\n"
                "[UnityTest, Order(77)] public IEnumerator ForgottenBridgeDefence() { yield break; }\n"
                "public IEnumerator NotAUnityTest() { yield break; }\n"
                "}}", encoding="utf-8",
            )
            missing = "Rpg.Tests.Editor.EchoWellTrialTests.ForgottenBridgeDefence"
            self.assertEqual(unregistered_unitytest_methods(root, "verify", True),
                             {missing})
            self.assertNotIn(missing, expected_tests_for("verify", True, root))
            self.assertEqual(unregistered_unitytest_methods(root, "prepare", True), set())
            # Without the trial scene the whole suite still runs: a trial
            # UnityTest left behind is flagged, not silently exempted.
            self.assertEqual(
                unregistered_unitytest_methods(root, "verify", False),
                {missing, "Rpg.Tests.Editor.EchoWellTrialTests.PlayerCanRingWrapRetreatAndRetry"})
            self.assertEqual(unregistered_unitytest_methods(root, "prepare", False), set())

            # Bootstrap tests also run in prepare mode, and must never be
            # exempted from a missing UnityTest manifest registration.
            fixture.unlink()
            (editor / "P0BootstrapTests.cs").write_text(
                "namespace Rpg.Tests.Editor { class P0BootstrapTests {\n"
                "[UnityTest] public IEnumerator FirstPlayInitializesFramework() { yield break; }\n"
                "[UnityTest] public IEnumerator UnregisteredBootstrapCase() { yield break; }\n"
                "}}", encoding="utf-8",
            )
            bootstrap_missing = (
                "Rpg.Tests.Editor.P0BootstrapTests.UnregisteredBootstrapCase"
            )
            self.assertEqual(unregistered_unitytest_methods(root, "prepare", True),
                             {bootstrap_missing})


class CompilerLogTests(unittest.TestCase):
    def test_successful_editor_updater_notice_is_not_compilation_failure(self):
        # Seen in a completed post-merge run with 4/4 tests passing and both
        # editor exit codes 0. It is not a compiler diagnostic by itself.
        log = (
            "Unable to update following assemblies: Makinom2.UnityUI.dll\n"
            "RPG_SIGNAL_VALIDATED\n"
            "<test-run testcasecount=\"4\" result=\"Passed\"/>\n"
        )
        self.assertIsNone(UNITY_COMPILER_ERROR.search(log))

    def test_true_csharp_and_assembly_failures_remain_blocked(self):
        for diagnostic in (
            "Assets/Game/Runtime/Sandbox/EchoWellTrial/EchoWellView.cs(129,100): error CS0103: carry not found",
            "Scripts have compiler errors.",
            "Failed to resolve assembly 'Game.Tests'",
            "Assembly Game.Tests will not be loaded",
        ):
            with self.subTest(diagnostic=diagnostic):
                result = UNITY_COMPILER_ERROR.search(diagnostic)
                self.assertIsNotNone(result)

    def test_real_error_overrides_benign_updater_notice(self):
        log = (
            "Unable to update following assemblies\n"
            "Assets/Game/Runtime/EchoWellSmokeHost.cs(429,26): error CS1739\n"
        )
        result = UNITY_COMPILER_ERROR.search(log)
        self.assertIsNotNone(result)
        self.assertEqual(result.group(0).lower(), "error cs1739")



class NarrativeV12WritingBaselineTests(unittest.TestCase):
    """Checks the authoritative v1.2 writing, never substitutes for Unity gameplay tests."""

    @staticmethod
    def docs():
        return Path(__file__).resolve().parents[1] / "docs/narrative"

    def test_all_29_v12_chapter_routes_retain_sources_and_outline(self):
        root = self.docs()
        outline = (root / "STORY_OUTLINE.md").read_text(encoding="utf-8")
        handoff = (root / "HANDOFF_FOR_CODEX.md").read_text(encoding="utf-8")
        routes = (["P0"] + [f"M{i:02d}" for i in range(17)] +
                  [f"RC{i:02d}" for i in range(1, 6)] +
                  [f"ST{i:02d}" for i in range(1, 7)])
        self.assertEqual(len(routes), 29)
        self.assertIn("29 份", handoff)
        self.assertIn("不是已实现内容", handoff)
        self.assertIn("不是已验收证据", handoff)
        for chapter in routes:
            filename = f"SCENE_SCRIPT_{chapter}.md"
            with self.subTest(chapter=chapter):
                self.assertTrue((root / filename).is_file(), filename)
                self.assertIn(f"({filename})", outline)

    def test_survivor_identity_and_st06_family_match_v12_sources(self):
        root = self.docs()
        characters = (root / "CHARACTERS.md").read_text(encoding="utf-8")
        facts = (root / "NARRATIVE_FACTS.md").read_text(encoding="utf-8")
        regional = (root / "REGIONAL_STORIES.md").read_text(encoding="utf-8")
        st06 = (root / "SCENE_SCRIPT_ST06.md").read_text(encoding="utf-8")
        self.assertIn("蕊亚（欧林之妹", characters)
        self.assertIn("survivor_ruiya", facts)
        self.assertIn("st_states", facts)
        self.assertIn("survivor_taoji", facts)
        for document in (characters, regional, st06):
            self.assertIn("陶霁", document)
        for document in (regional, st06):
            self.assertIn("陶小满", document)
        self.assertIn("ST-06", regional)

    def test_m00_choice_and_m02_independent_evidence_are_preserved(self):
        root = self.docs()
        m00 = (root / "SCENE_SCRIPT_M00.md").read_text(encoding="utf-8")
        m02 = (root / "SCENE_SCRIPT_M02.md").read_text(encoding="utf-8")
        facts = (root / "NARRATIVE_FACTS.md").read_text(encoding="utf-8")
        for choice in ("[应声：“在。”]", "[离开人群]"):
            self.assertIn(choice, m00)
        # Two-layer scripts (EDITING_RULES.md): the readable body offers the
        # answer at each of the three calls; leaving is offered in the body
        # and recorded at all three calls in the implementation notes.
        self.assertEqual(m00.count("[应声：“在。”]"), 3)
        self.assertGreaterEqual(m00.count("[离开人群]"), 1)
        self.assertEqual(m00.count("identity_reveal = 离开人群"), 3)
        self.assertIn("一旦你应声，立即停止", m00)
        for outcome in ("应声第1遍", "应声第2遍", "应声第3遍",
                        "沉默", "离开人群"):
            with self.subTest(outcome=outcome):
                self.assertIn("identity_reveal = " + outcome, m00)
                self.assertIn(outcome, facts)
        m01 = (root / "SCENE_SCRIPT_M01.md").read_text(encoding="utf-8")
        m10 = (root / "SCENE_SCRIPT_M10.md").read_text(encoding="utf-8")
        self.assertIn("identity_reveal in {应声第1遍, 应声第2遍, 应声第3遍}", m01)
        self.assertIn("identity_reveal == 应声第3遍", m10)
        self.assertIn("四十一个", m00)
        for clue in ("缆口整齐", "桥夫旧记录", "战报底稿"):
            with self.subTest(clue=clue):
                self.assertIn(clue, m02)
                self.assertIn(clue, facts)
        self.assertIn("守桥老人", m02)
        self.assertIn("战报底稿", m02)

    def test_m03_m04_seeding_and_rc04_fog_stay_distinct(self):
        root = self.docs()
        m02 = (root / "SCENE_SCRIPT_M02.md").read_text(encoding="utf-8")
        m03 = (root / "SCENE_SCRIPT_M03.md").read_text(encoding="utf-8")
        m04 = (root / "SCENE_SCRIPT_M04.md").read_text(encoding="utf-8")
        regional = (root / "REGIONAL_STORIES.md").read_text(encoding="utf-8")
        cases = (root / "ROSTER_CASES.md").read_text(encoding="utf-8")
        facts = (root / "NARRATIVE_FACTS.md").read_text(encoding="utf-8")
        self.assertIn("伊蕾", m02)
        self.assertIn("陆钧", m03)
        self.assertIn("lu_confession", m03)
        self.assertIn("归属", m04)
        self.assertIn("ST-04", regional)
        self.assertIn("RC-04", cases)
        self.assertIn("听雾", cases)
        self.assertIn("rc04_ding_yue", facts)
        self.assertIn("听雾", facts)


    def test_v12_m00_prompt_and_rollcall_are_independent(self):
        root = self.docs()
        m00 = (root / "SCENE_SCRIPT_M00.md").read_text(encoding="utf-8")
        m01 = (root / "SCENE_SCRIPT_M01.md").read_text(encoding="utf-8")
        facts = (root / "NARRATIVE_FACTS.md").read_text(encoding="utf-8")
        for doc in (m00, m01, facts):
            self.assertIn("identity_reveal", doc)
            self.assertIn("xiaodou_prompted", doc)
        self.assertIn("若 M00 没有应声，但曾帮小豆提词", m01)
        self.assertIn("不能因提过词就改写", m01)

    def test_v12_optional_rescues_and_finale_do_not_override_player_choices(self):
        root = self.docs()
        m09 = (root / "SCENE_SCRIPT_M09.md").read_text(encoding="utf-8")
        m15 = (root / "SCENE_SCRIPT_M15.md").read_text(encoding="utf-8")
        m16 = (root / "SCENE_SCRIPT_M16.md").read_text(encoding="utf-8")
        rc03 = (root / "SCENE_SCRIPT_RC03.md").read_text(encoding="utf-8")
        for outcome in ("survivor_ruiya = 接出", "survivor_ruiya = 延后",
                        "survivor_ruiya = 未接"):
            self.assertIn(outcome, m09)
        self.assertIn("默认十八个铺位、二十三个待安排的名字", m09)
        self.assertIn("实际到场", m15)
        self.assertIn("不触发强制会面", m16)
        self.assertIn("不能算“改会章”已成功", rc03)

    def test_v12_writing_boundary_remains_distinct_from_playable_s00(self):
        root = self.docs()
        baseline = (root.parent / "gameplay/BASELINE.md").read_text(encoding="utf-8")
        handoff = (root / "HANDOFF_FOR_CODEX.md").read_text(encoding="utf-8")
        self.assertIn("v1.2", baseline)
        self.assertIn("唯一剧情写作权威", baseline)
        self.assertIn("P0 的基础应声选项", baseline)
        self.assertIn("独立原型部分实现", baseline)
        self.assertIn("整章剧情", baseline)
        self.assertIn("未验收", baseline)
        self.assertIn("M00 三遍点名", baseline)
        self.assertIn("不是已实现内容", handoff)

    def test_v12_document_links_resolve_in_place_without_old_combined_scripts(self):
        root = self.docs()
        project = root.parents[1]
        # v1.2 also retires the withdrawn v1.0-only extras. Excluding
        # them from the count used to hide accidental reintroductions.
        historical = ("RPG_PROGRESSION_AND_REWARDS.md",
                      "WORLD_FLAVOR_AND_SLANG.md")
        for obsolete_name in historical:
            with self.subTest(obsolete=obsolete_name):
                self.assertFalse((root / obsolete_name).exists(),
                                 f"Retired v1.0 draft has returned: {obsolete_name}")
        sources = sorted(root.glob("*.md"))
        # 39 v1.2 documents plus EDITING_RULES.md and OPEN_QUESTIONS.md.
        self.assertEqual(len(sources), 41)
        for added in ("EDITING_RULES.md", "OPEN_QUESTIONS.md"):
            self.assertTrue((root / added).is_file(), added)
        self.assertIn("v1.2", (root / "STORY_OUTLINE.md").read_text(encoding="utf-8"))
        obsolete = ("SCENE_SCRIPT_P0_M00.md", "SCENE_SCRIPT_M03_M12.md")
        for doc in sources:
            content = doc.read_text(encoding="utf-8")
            for old_name in obsolete:
                with self.subTest(document=doc.name, old_name=old_name):
                    self.assertNotIn(old_name, content)
            for target in re.findall(r'(?<!!)\[[^\]]*\]\(([^)]+)\)', content):
                path = target.split("#", 1)[0].strip()
                if not path or path.startswith(("http://", "https://", "mailto:")):
                    continue
                destination = (doc.parent / path).resolve()
                with self.subTest(document=doc.name, link=target):
                    self.assertTrue(destination.is_relative_to(project),
                                    f"Link escapes repository: {doc.name}: {target}")
                    self.assertTrue(destination.is_file(),
                                    f"Missing relative link: {doc.name}: {target}")



class M06StoryFrameEvidenceTests(unittest.TestCase):
    def test_requires_real_m06_gameview_pngs_with_expected_dimensions(self):
        with tempfile.TemporaryDirectory() as directory:
            evidence = Path(directory)
            self.assertEqual(len(validate_m06_story_frames(evidence)), len(M06_STORY_FRAMES))

            story = evidence / "story"
            story.mkdir()
            valid_png = (
                b"\x89PNG\r\n\x1a\n" + b"\x00" * 8 +
                (960).to_bytes(4, "big") + (540).to_bytes(4, "big") +
                b"\x00" * 1024
            )
            for filename in M06_STORY_FRAMES:
                (story / filename).write_bytes(valid_png)
            self.assertEqual(validate_m06_story_frames(evidence), [])

            invalid_dimensions = (
                b"\x89PNG\r\n\x1a\n" + b"\x00" * 8 +
                (800).to_bytes(4, "big") + (600).to_bytes(4, "big") +
                b"\x00" * 1024
            )
            (story / M06_STORY_FRAMES[0]).write_bytes(invalid_dimensions)
            self.assertEqual(len(validate_m06_story_frames(evidence)), 1)

    def test_requires_the_m07_voyage_home_frame_from_the_live_walk(self):
        # The M04 -> M07 PlayMode walk sails past the roll call and captures
        # the voyage home (Tao Ji at the rudder) over the hidden camp.
        self.assertIn("m07-return-voyage-rudder.png", M06_STORY_FRAMES)
        with tempfile.TemporaryDirectory() as directory:
            evidence = Path(directory)
            story = evidence / "story"
            story.mkdir()
            valid_png = (
                b"\x89PNG\r\n\x1a\n" + b"\x00" * 8 +
                (960).to_bytes(4, "big") + (540).to_bytes(4, "big") +
                b"\x00" * 1024
            )
            for filename in M06_STORY_FRAMES:
                if filename != "m07-return-voyage-rudder.png":
                    (story / filename).write_bytes(valid_png)
            self.assertEqual(validate_m06_story_frames(evidence),
                             ["Missing M06/M07 GameView frame: m07-return-voyage-rudder.png"])


class M07PortraitFrameEvidenceTests(unittest.TestCase):
    @staticmethod
    def png(width, height):
        return (
            b"\x89PNG\r\n\x1a\n" + b"\x00" * 8 +
            width.to_bytes(4, "big") + height.to_bytes(4, "big") +
            b"\x00" * 1024
        )

    def test_requires_extraction_reading_and_choice_frames_at_320x800(self):
        names = [name for name, _, _ in M07_PORTRAIT_FRAMES]
        self.assertEqual(len(names), 4)
        self.assertEqual(len(set(names)), 4)
        self.assertIn("m07-rus-portrait-reading-zh.png", names)
        self.assertIn("m07-rus-portrait-choices-en.png", names)
        with tempfile.TemporaryDirectory() as directory:
            evidence = Path(directory)
            self.assertEqual(len(validate_m07_portrait_frames(evidence)), 4)
            story = evidence / "story"
            story.mkdir()
            for name, width, height in M07_PORTRAIT_FRAMES:
                (story / name).write_bytes(self.png(width, height))
            self.assertEqual(validate_m07_portrait_frames(evidence), [])

            (story / "m07-rus-portrait-reading-zh.png").write_bytes(self.png(960, 540))
            self.assertEqual(
                validate_m07_portrait_frames(evidence),
                ["M07 portrait frame m07-rus-portrait-reading-zh.png "
                 "must be 320x800, got 960x540."]
            )
            (story / "m07-rus-portrait-choices-en.png").unlink()
            self.assertIn(
                "Missing M07 portrait frame: m07-rus-portrait-choices-en.png",
                validate_m07_portrait_frames(evidence)
            )


class TitleContinueFrameEvidenceTests(unittest.TestCase):
    @staticmethod
    def png(width, height):
        return (
            b"\x89PNG\r\n\x1a\n" + b"\x00" * 8 +
            width.to_bytes(4, "big") + height.to_bytes(4, "big") +
            b"\x00" * 1024
        )

    def test_campaign_map_requires_both_languages_at_four_sizes(self):
        with tempfile.TemporaryDirectory() as directory:
            evidence = Path(directory)
            story = evidence / "story"
            story.mkdir()
            for language in ("zh", "en"):
                for w, h in ((960, 540), (1260, 540), (720, 540), (320, 800)):
                    (story / f"campaign-map-{w}x{h}-{language}.png").write_bytes(self.png(w, h))
            for scene in ("ferry", "flatbread", "chen-yan-consent", "farewell"):
                (story / f"campaign-rc01-{scene}-zh.png").write_bytes(self.png(960, 540))
            for scene in ("hill-path-zh", "pass-zh", "salt-boat-zh", "count-zh", "mill-zh",
                          "mill-en", "standoff-zh", "ending-zh"):
                (story / f"campaign-rc05-{scene}.png").write_bytes(self.png(960, 540))
            for scene in ("stage-zh", "well-zh", "well-en", "chair-zh", "plane-zh", "pavilion-zh",
                          "ending-zh"):
                (story / f"campaign-st06-{scene}.png").write_bytes(self.png(960, 540))
            for scene in ("well", "plane"):
                (story / f"campaign-st06-{scene}-320x800-zh.png").write_bytes(self.png(320, 800))
            for scene in ("backstage-door-zh", "backstage-door-en", "drafts-zh", "departure-zh",
                          "departure-en", "curtain-zh", "farewell-zh", "farewell-en"):
                (story / f"campaign-st01-{scene}.png").write_bytes(self.png(960, 540))
            for language in ("zh", "en"):
                (story / f"st01-playbill-card-{language}-16x9.png").write_bytes(self.png(960, 540))
                (story / f"st01-playbill-card-{language}-portrait.png").write_bytes(self.png(960, 2400))
            for name, width, height in (*M10_JINGWAN_FRAMES, *M16_JINGWAN_FRAMES, *RC03_BAIJI_FRAMES,
                                        *RC04_REEF_FRAMES, *RC04_BEAST_FRAMES, *ST02_LUTING_FRAMES,
                                        *ST03_ZHONGLING_FRAMES, *ST04_ZHONGLING_FRAMES, *M07_PIER_BATTLE_FRAMES,
                                        *M14_TOWER_FIGHT_FRAMES, *M02_SIDE_TRIP_FRAMES):
                (story / name).write_bytes(self.png(width, height))
            def errors():
                return validate_sized_story_frames(evidence, CAMPAIGN_MAP_FRAMES, "Campaign map")
            self.assertEqual(errors(), [])
            # The pier battle: five stages, both languages, 16:9 and portrait.
            self.assertEqual(len(M07_PIER_BATTLE_FRAMES), 20)
            self.assertIn(("m07-pier-battle-defeat-en-320x800.png", 320, 800), M07_PIER_BATTLE_FRAMES)
            (story / "m07-pier-battle-victory-zh-320x800.png").write_bytes(self.png(960, 540))
            self.assertEqual(errors(), ["Campaign map GameView frame m07-pier-battle-victory-zh-320x800.png "
                                        "must be 320x800, got 960x540."])
            (story / "m07-pier-battle-victory-zh-320x800.png").write_bytes(self.png(320, 800))
            self.assertEqual(errors(), [])
            (story / "campaign-map-320x800-en.png").write_bytes(self.png(960, 540))
            (story / "campaign-map-1260x540-zh.png").unlink()
            self.assertEqual(len(errors()), 2)

    def test_requires_each_title_continue_frame_at_its_own_size(self):
        names = [name for name, _, _ in TITLE_CONTINUE_FRAMES]
        self.assertIn("entry-title-continue-zh.png", names)
        self.assertIn("entry-title-continue-portrait-zh.png", names)
        self.assertIn("entry-title-start-over-zh.png", names)
        self.assertIn("m07-resumed-voyage-castoff-zh.png", names)
        self.assertIn("m08-resumed-campaign-entry-zh.png", names)
        with tempfile.TemporaryDirectory() as directory:
            evidence = Path(directory)
            self.assertEqual(len(validate_title_continue_frames(evidence)),
                             len(TITLE_CONTINUE_FRAMES))
            story = evidence / "story"
            story.mkdir()
            for name, width, height in TITLE_CONTINUE_FRAMES:
                (story / name).write_bytes(self.png(width, height))
            self.assertEqual(validate_title_continue_frames(evidence), [])

            # A portrait frame captured at the landscape size is rejected.
            (story / "entry-title-continue-portrait-zh.png").write_bytes(self.png(960, 540))
            self.assertEqual(
                validate_title_continue_frames(evidence),
                ["Title Continue GameView frame entry-title-continue-portrait-zh.png "
                 "must be 320x800, got 960x540."])
            (story / "entry-title-start-over-en.png").unlink()
            self.assertIn("Missing title Continue GameView frame: entry-title-start-over-en.png",
                          validate_title_continue_frames(evidence))


class M00PauseFrameEvidenceTests(unittest.TestCase):
    png = staticmethod(TitleContinueFrameEvidenceTests.png)

    def test_requires_phone_pause_frames_at_the_portrait_canvas_size(self):
        self.assertEqual(
            {(name, width, height) for name, width, height in M00_PAUSE_FRAMES},
            {("m00-pause-phone-zh.png", 960, 2400), ("m00-pause-phone-en.png", 960, 2400),
             ("m00-memorial-square-pause.png", 960, 540)})
        with tempfile.TemporaryDirectory() as directory:
            evidence = Path(directory)
            story = evidence / "story"
            story.mkdir()
            for name, width, height in M00_PAUSE_FRAMES:
                (story / name).write_bytes(self.png(width, height))
            self.assertEqual(validate_sized_story_frames(evidence, M00_PAUSE_FRAMES, "M00 pause"), [])
            (story / "m00-pause-phone-zh.png").write_bytes(self.png(960, 540))
            (story / "m00-pause-phone-en.png").unlink()
            self.assertEqual(
                validate_sized_story_frames(evidence, M00_PAUSE_FRAMES, "M00 pause"),
                ["M00 pause GameView frame m00-pause-phone-zh.png must be 960x2400, got 960x540.",
                 "Missing m00 pause GameView frame: m00-pause-phone-en.png"])


class M08NightTownFrameEvidenceTests(unittest.TestCase):
    png = staticmethod(TitleContinueFrameEvidenceTests.png)

    def test_requires_every_stage_in_both_languages_and_both_shapes(self):
        self.assertEqual(len(M08_NIGHT_TOWN_FRAMES), 48)
        names = [name for name, _, _ in M08_NIGHT_TOWN_FRAMES]
        self.assertEqual(len(set(names)), 48)
        for stage in ("m08-town-night-quay-spawn", "m08-town-dock-truth-on-steps",
                      "m08-town-rest-refused", "m08-town-rest-card",
                      "m08-town-day-notice-crowd", "m08-town-notice-panel",
                      "m08-town-pause", "m08-workshop-backdrop",
                      "m08-town-walk-to-qi-que", "m09-table-at-quay",
                      "m09-shipwright-fee-card", "m09-table-shipwright-paid"):
            for language in ("zh", "en"):
                self.assertIn(f"{stage}-{language}-16x9.png", names)
                self.assertIn(f"{stage}-{language}-portrait.png", names)
        with tempfile.TemporaryDirectory() as directory:
            evidence = Path(directory)
            self.assertEqual(len(validate_m08_night_town_frames(evidence)), 48)
            story = evidence / "story"
            story.mkdir()
            for name, width, height in M08_NIGHT_TOWN_FRAMES:
                (story / name).write_bytes(self.png(width, height))
            self.assertEqual(validate_m08_night_town_frames(evidence), [])

            # A portrait frame captured at the landscape size is rejected.
            (story / "m08-town-rest-refused-zh-portrait.png").write_bytes(self.png(960, 540))
            self.assertEqual(
                validate_m08_night_town_frames(evidence),
                ["M08 night town GameView frame m08-town-rest-refused-zh-portrait.png "
                 "must be 960x2400, got 960x540."])
            (story / "m08-town-pause-en-16x9.png").unlink()
            self.assertIn("Missing M08 night town GameView frame: m08-town-pause-en-16x9.png",
                          validate_m08_night_town_frames(evidence))


class TrialSceneIndependentFullSuiteTests(unittest.TestCase):
    """Deleting the EchoWell trial scene must never narrow verify CI."""

    REPO = Path(__file__).resolve().parents[1]
    GENERAL_TEST = "Rpg.Tests.Editor.GeneralGameplayTests.WalksTheMap"
    GENERAL_MARKERS = (
        "RPG_BOOTSTRAP_PLAY_VALIDATED:first", "RPG_BOOTSTRAP_PLAY_VALIDATED:second",
        URP2D_MARKER, "RPG_TILEMAP_VALIDATED", "RPG_AUDIO_MIXER_VALIDATED",
        "RPG_LOCALIZATION_VALIDATED", ORK_UI_MARKER, RELEASE_PLAYER_MARKER,
    )

    def test_scope_keeps_full_suite_and_reports_trial_items_skipped(self):
        self.assertEqual(evidence_scope("verify", True), (True, True, ()))
        self.assertEqual(evidence_scope("verify", False),
                         (True, False, TRIAL_ONLY_EVIDENCE))
        self.assertEqual(evidence_scope("prepare", True), (False, False, ()))
        self.assertEqual(evidence_scope("prepare", False), (False, False, ()))
        joined = "\n".join(TRIAL_ONLY_EVIDENCE)
        for item in (*TRIAL_TESTS, *TRIAL_MARKERS, "RPG_ROUTE_START", "RPG_ROUTE_COST",
                     "echo-well-playmode.json", "echo-well-memory-phases.json",
                     "echo-well-test-linux.json", "role-battle-"):
            self.assertIn(item, joined)

    def test_markers_keep_general_requirements_without_trial_scene(self):
        without = editmode_markers_for("verify", False, set())
        with_scene = editmode_markers_for("verify", True, set())
        self.assertIn(ORK_UI_MARKER, without)
        for marker in TRIAL_MARKERS:
            self.assertNotIn(marker, without)
            self.assertIn(marker, with_scene)
        self.assertEqual(set(with_scene) - set(without), set(TRIAL_MARKERS))
        self.assertNotIn(ORK_UI_MARKER, editmode_markers_for("prepare", False, set()))
        self.assertEqual(editmode_markers_for("prepare", False, set()),
                         editmode_markers_for("prepare", True, set()))

    def test_expected_suite_only_drops_hardcoded_trial_tests(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            self.write_general_test(root)
            with_scene = expected_tests_for("verify", True, root)
            without = expected_tests_for("verify", False, root)
            self.assertEqual(with_scene - without, TRIAL_TESTS)
            self.assertTrue(without >= EXPECTED_TESTS | INPUT_SYSTEM_TESTS | ORK_UI_TESTS
                            | {self.GENERAL_TEST})
            self.assertEqual(expected_tests_for("prepare", False, root), EXPECTED_TESTS)
            self.assertEqual(expected_tests_for("prepare", True, root), EXPECTED_TESTS)
            xml = root / "results.xml"
            self.write_results(xml, EXPECTED_TESTS)
            errors = unity_result_errors(xml, without)
            self.assertTrue(any(e.startswith("Missing Unity tests") and self.GENERAL_TEST in e
                                for e in errors), errors)
            self.write_results(xml, without)
            self.assertEqual(unity_result_errors(xml, without), [])

    def write_general_test(self, root):
        case = root / "Assets/Game/Tests/Editor/GeneralGameplayTests.cs"
        case.parent.mkdir(parents=True, exist_ok=True)
        case.write_text(
            "namespace Rpg.Tests.Editor {\n"
            "  public sealed class GeneralGameplayTests {\n"
            "    [Test] public void WalksTheMap() {}\n"
            "  }\n}\n", encoding="utf-8")

    @staticmethod
    def write_results(path, names):
        cases = "".join(f'<test-case fullname="{n}" result="Passed"/>' for n in sorted(names))
        path.write_text(f'<test-run result="Passed">{cases}</test-run>', encoding="utf-8")

    def make_candidate(self, root, with_scene):
        """A minimal clean git checkout the real collector can run against."""
        import shutil
        tools = root / "tools"
        tools.mkdir()
        shutil.copy(self.REPO / "tools/collect_unity_p0.py", tools / "collect_unity_p0.py")
        (tools / "verify_ork.py").write_text("import sys\nsys.exit(0)\n")
        (root / "Packages").mkdir()
        (root / "Packages/packages-lock.json").write_text(
            json.dumps({"dependencies": {"com.unity.ugui": {"version": "2.0.0"}}}))
        self.write_general_test(root)
        if with_scene:
            scene = root / TRIAL_SCENE
            scene.parent.mkdir(parents=True)
            scene.write_text("%YAML 1.1\n")
        import subprocess
        git = ["git", "-c", "user.name=ci", "-c", "user.email=ci@example.invalid",
               "-c", "commit.gpgsign=false"]
        subprocess.run(["git", "init", "-q", str(root)], check=True)
        subprocess.run([*git, "-C", str(root), "add", "-A"], check=True)
        subprocess.run([*git, "-C", str(root), "commit", "-qm", "fixture"], check=True)

        evidence = root / "artifacts/p0"
        (evidence / "story").mkdir(parents=True)
        png = b"\x89PNG\r\n\x1a\n" + b"\x00" * 8 + struct.pack(">II", 960, 540)
        for filename in M06_STORY_FRAMES:
            (evidence / "story" / filename).write_bytes(png + b"\x00" * 1024)
        for filename, width, height in M07_PORTRAIT_FRAMES:
            (evidence / "story" / filename).write_bytes(
                b"\x89PNG\r\n\x1a\n" + b"\x00" * 8 + struct.pack(">II", width, height) +
                b"\x00" * 1024)
        for filename, width, height in (*TITLE_CONTINUE_FRAMES, *CAMPAIGN_MAP_FRAMES, *M08_NIGHT_TOWN_FRAMES,
                                        *M00_PAUSE_FRAMES):
            (evidence / "story" / filename).write_bytes(
                b"\x89PNG\r\n\x1a\n" + b"\x00" * 8 + struct.pack(">II", width, height) +
                b"\x00" * 1024)
        (evidence / "builds").mkdir()
        release = BuildProfilePlayerEvidenceTests().release_sample()
        release["scenes"] = list(BUILD_SCENES if with_scene else BUILD_SCENES[:1])
        (evidence / "builds" / "rpg-release-linux.json").write_text(json.dumps(release))
        for name in ("test-editor-exit-code.txt", "batch-editor-exit-code.txt"):
            (evidence / name).write_text("0\n")
        (evidence / "editmode.log").write_text("\n".join(self.GENERAL_MARKERS) + "\n")
        (evidence / "batch.log").write_text("RPG_BOOTSTRAP_VALIDATED\n")
        return evidence

    def run_collector(self, root, mode):
        import os
        import subprocess
        env = {k: v for k, v in os.environ.items()
               if not k.startswith(("GITHUB_", "P0_"))}
        done = subprocess.run(
            [sys.executable, str(root / "tools/collect_unity_p0.py"), mode],
            cwd=root, env=env, capture_output=True, text=True, timeout=60)
        report = json.loads((root / "artifacts/p0/validation.json").read_text())
        return done.returncode, done.stdout + done.stderr, report

    def full_suite_without_trial(self):
        return EXPECTED_TESTS | INPUT_SYSTEM_TESTS | ORK_UI_TESTS | {self.GENERAL_TEST}

    def test_without_scene_bootstrap_only_results_fail_verify(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            evidence = self.make_candidate(root, with_scene=False)
            self.write_results(evidence / "editmode-results.xml", EXPECTED_TESTS)
            code, output, report = self.run_collector(root, "verify")
            self.assertEqual(code, 1, output)
            self.assertEqual(report["status"], "failed")
            missing = [e for e in report["errors"] if e.startswith("Missing Unity tests")]
            self.assertEqual(len(missing), 1, report["errors"])
            for name in (self.GENERAL_TEST, *INPUT_SYSTEM_TESTS, *ORK_UI_TESTS):
                self.assertIn(name, missing[0])
            for name in TRIAL_TESTS:
                self.assertNotIn(name, missing[0])

    def test_without_scene_full_suite_passes_and_trial_items_are_reported_skipped(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            evidence = self.make_candidate(root, with_scene=False)
            self.write_results(evidence / "editmode-results.xml",
                               self.full_suite_without_trial())
            code, output, report = self.run_collector(root, "verify")
            self.assertEqual(code, 0, output)
            self.assertEqual(report["status"], "passed-clean-candidate")
            self.assertFalse(report["trial_scene_present"])
            self.assertEqual(report["skipped_trial_evidence"], list(TRIAL_ONLY_EVIDENCE))
            self.assertIn("::warning title=EchoWell trial evidence SKIPPED::", output)
            self.assertIn("SKIPPED trial evidence", output)
            for item in TRIAL_ONLY_EVIDENCE:
                self.assertIn("- SKIPPED: " + item, output)
            for name in ("performance", "memory_phases", "test_player"):
                self.assertIsNone(report[name])

            # General evidence stays mandatory without the trial scene.
            (evidence / "editmode.log").write_text(
                "\n".join(m for m in self.GENERAL_MARKERS if m != ORK_UI_MARKER) + "\n")
            (evidence / "story" / M06_STORY_FRAMES[0]).unlink()
            code, output, report = self.run_collector(root, "verify")
            self.assertEqual(code, 1, output)
            self.assertIn(f"Missing {ORK_UI_MARKER} in editmode.log.", report["errors"])
            self.assertIn(f"Missing M06/M07 GameView frame: {M06_STORY_FRAMES[0]}",
                          report["errors"])

    def test_with_scene_trial_evidence_is_still_required(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            evidence = self.make_candidate(root, with_scene=True)
            self.write_results(evidence / "editmode-results.xml",
                               self.full_suite_without_trial())
            code, output, report = self.run_collector(root, "verify")
            self.assertEqual(code, 1, output)
            self.assertTrue(report["trial_scene_present"])
            self.assertEqual(report["skipped_trial_evidence"], [])
            self.assertNotIn("SKIPPED", output)
            errors = "\n".join(report["errors"])
            for name in TRIAL_TESTS:
                self.assertIn(name, errors)
            for marker in TRIAL_MARKERS:
                self.assertIn(f"Missing {marker} in editmode.log.", report["errors"])
            for fragment in ("Missing or invalid M11 Linux Player build evidence",
                             "role battle Player frame", "Missing EchoWell frame: 01-ringing.png",
                             "Missing or invalid EchoWell performance artifact",
                             "Missing or invalid M10 memory evidence",
                             "Expected one fresh EchoWell route snapshot"):
                self.assertIn(fragment, errors)

    def test_prepare_is_unchanged_by_the_trial_scene(self):
        for with_scene in (False, True):
            with self.subTest(with_scene=with_scene), tempfile.TemporaryDirectory() as tmp:
                root = Path(tmp)
                evidence = self.make_candidate(root, with_scene=with_scene)
                self.write_results(evidence / "editmode-results.xml", EXPECTED_TESTS)
                code, output, report = self.run_collector(root, "prepare")
                self.assertEqual(code, 0, output)
                self.assertEqual(report["status"], "prepared-candidate")
                self.assertEqual(report["skipped_trial_evidence"], [])
                self.assertNotIn("SKIPPED", output)


class UnityTestFilterWorkflowTests(unittest.TestCase):
    """Execute the workflow's real test-filter shell with and without the scene."""

    def filter_for(self, mode, with_scene):
        import os
        import subprocess
        import textwrap
        workflow = (Path(__file__).resolve().parents[1] /
                    ".github/workflows/unity-p0-editor.yml").read_text(encoding="utf-8")
        start = workflow.index("          test_parameters='-testFilter ")
        end = workflow.index("          # The Action emits", start)
        script = textwrap.dedent(workflow[start:end]) + 'printf %s "$test_parameters"\n'
        with tempfile.TemporaryDirectory() as tmp:
            if with_scene:
                scene = Path(tmp) / TRIAL_SCENE
                scene.parent.mkdir(parents=True)
                scene.write_text("%YAML 1.1\n")
            return subprocess.run(
                ["bash", "-euc", script], cwd=tmp, check=True, capture_output=True, text=True,
                env={"PATH": os.environ.get("PATH", "/usr/bin:/bin"), "P0_MODE": mode},
            ).stdout

    def test_verify_runs_whole_assembly_with_or_without_trial_scene(self):
        for with_scene in (True, False):
            with self.subTest(with_scene=with_scene):
                self.assertEqual(
                    self.filter_for("verify", with_scene),
                    "-testFilter Rpg.Tests.Editor -disable-assembly-updater Makinom2.UnityUI.dll")

    def test_prepare_still_runs_only_bootstrap_tests(self):
        for with_scene in (True, False):
            with self.subTest(with_scene=with_scene):
                self.assertEqual(
                    self.filter_for("prepare", with_scene),
                    "-testFilter Rpg.Tests.Editor.P0BootstrapTests "
                    "-disable-assembly-updater Makinom2.UnityUI.dll -rpgPrepareDefaults")


if __name__ == "__main__":
    unittest.main()
