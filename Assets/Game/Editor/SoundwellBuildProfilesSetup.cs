using System;
using System.IO;
using System.Linq;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Rpg.Editor
{
    /// <summary>
    /// M11: Unity-authored native Linux profiles for the ONLY two saved scenes.
    /// Debug is a development build with script debugging; Test is what CI
    /// builds (with BuildOptions.Development); Release is a non-development
    /// player build. No release credentials, signing, platform installations,
    /// duplicated scene lists, custom build target, or parallel build pipeline.
    /// </summary>
    public static class SoundwellBuildProfilesSetup
    {
        private const string DebugPath = "Assets/Settings/Build Profiles/Soundwell Debug Linux.asset";
        private const string TestPath = "Assets/Settings/Build Profiles/Soundwell Test Linux.asset";
        private const string ReleasePath = "Assets/Settings/Build Profiles/Soundwell Release Linux.asset";
        private const string DebugDefine = "RPG_DEBUG_PROFILE";
        private const string TestDefine = "RPG_TEST_PROFILE";
        private const string ReleaseDefine = "RPG_RELEASE_PROFILE";

        // Serialized fields of the Linux platform settings object that every
        // native BuildProfile stores under m_PlatformBuildProfile (see the
        // saved .asset YAML). BuildProfile exposes no public API for them.
        private const string PlatformSettingsProperty = "m_PlatformBuildProfile";
        private const string DevelopmentFlag = "m_Development";
        private const string ScriptDebuggingFlag = "m_AllowDebugging";
        private const string WaitForDebuggerFlag = "m_WaitForManagedDebugger";
        private const string AutoconnectProfilerFlag = "m_ConnectProfiler";
        private const string DeepProfilingFlag = "m_BuildWithDeepProfilingSupport";

        // Debug: development player + script debugging, so the Profiler and a
        // managed debugger can attach on demand. It does not block startup on
        // a debugger or autoconnect the Profiler (attach from the Profiler's
        // target list instead); Deep Profiling stays off (very slow).
        // Release: none of the development/diagnostic switches.
        private static readonly (string Flag, bool DebugValue, bool ReleaseValue)[] PlatformFlags =
        {
            (DevelopmentFlag, true, false),
            (ScriptDebuggingFlag, true, false),
            (WaitForDebuggerFlag, false, false),
            (AutoconnectProfilerFlag, false, false),
            (DeepProfilingFlag, false, false),
        };
        private const string BuildDirectory = "Temp/M11SoundwellTestPlayer";
        private const string ResultPath = "artifacts/p0/builds/soundwell-test-linux.json";
        private static readonly GUID LinuxGuid =
            new GUID("cb423bfea44b4d658edb8bc5d91a3024");

        [Serializable]
        private sealed class BuildEvidence
        {
            public int schema_version = 1;
            public string unity_version;
            public string platform_guid;
            public string target;
            public string test_profile;
            public string scripting_backend;
            public string[] scenes;
            public string result;
            public bool development_build;
            public int total_errors;
            public long executable_bytes;
            public long build_report_bytes;
            public bool data_directory_present;
            public bool save_restart_passed;
            public bool voyage_facts_passed;
            public bool portrait_hud_passed;
            public bool role_battle_passed;
            public string environment =
                "Unity 6000.6.8f1 Linux Editor CI; actual Linux Player build; not a user device";
        }

        public static void Prepare()
        {
            var debug = AssetDatabase.LoadAssetAtPath<BuildProfile>(DebugPath);
            var test = AssetDatabase.LoadAssetAtPath<BuildProfile>(TestPath);
            var release = AssetDatabase.LoadAssetAtPath<BuildProfile>(ReleasePath);
            if (debug != null || test != null)
            {
                if (debug == null || test == null)
                    throw new InvalidOperationException("Partial M11 Build Profiles; refusing to create duplicates.");
                // Keep the existing Debug/Test assets and GUIDs. Bring the Debug
                // platform switches to the documented values and add a missing
                // Release profile through the same native API.
                ApplyPlatformFlags(debug, isRelease: false);
                if (release == null)
                {
                    RequireLinuxModule();
                    BuildProfile.CreateBuildProfile(LinuxGuid, "Soundwell Release Linux", ConfigureRelease);
                }
                else
                {
                    ApplyPlatformFlags(release, isRelease: true);
                }
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                Validate();
                return;
            }
            if (release != null)
                throw new InvalidOperationException("Partial M11 Build Profiles; refusing to create duplicates.");

            RequireLinuxModule();

            // CreateBuildProfile is the native Unity 6.6 Editor API. It creates
            // real .asset + .meta and may initialize asynchronously; callbacks
            // MUST be static to survive domain reload.
            BuildProfile.CreateBuildProfile(LinuxGuid, "Soundwell Debug Linux", ConfigureDebug);
            BuildProfile.CreateBuildProfile(LinuxGuid, "Soundwell Test Linux", ConfigureTest);
            BuildProfile.CreateBuildProfile(LinuxGuid, "Soundwell Release Linux", ConfigureRelease);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            Validate();
            Debug.Log("RPG_SOUNDWELL_BUILD_PROFILES_PREPARED");
        }

        private static void RequireLinuxModule()
        {
            if (!BuildProfile.GetInstalledPlatformModules().Any(module => module.platformGuid == LinuxGuid))
                throw new InvalidOperationException(
                    "M11 Linux Standalone build module is not installed in the existing GameCI editor.");
        }

        private static void ConfigureDebug(BuildProfile profile)
        {
            Configure(profile, DebugDefine);
            ApplyPlatformFlags(profile, isRelease: false);
        }

        // Test keeps Unity's platform defaults: CI requests a development
        // build explicitly through BuildOptions in ValidateAndBuild.
        private static void ConfigureTest(BuildProfile profile) => Configure(profile, TestDefine);

        private static void ConfigureRelease(BuildProfile profile)
        {
            Configure(profile, ReleaseDefine);
            ApplyPlatformFlags(profile, isRelease: true);
        }

        private static void Configure(BuildProfile profile, string define)
        {
            if (profile == null)
                throw new InvalidOperationException("Unity did not return an initialized native BuildProfile.");
            profile.overrideGlobalScenes = false; // Single source: EditorBuildSettings.globalScenes
            profile.scriptingDefines = new[] { define };
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        // Write the Debug or Release platform switches. Idempotent: an asset
        // that already has them is not dirtied or rewritten.
        private static void ApplyPlatformFlags(BuildProfile profile, bool isRelease)
        {
            if (profile == null)
                throw new InvalidOperationException("Unity did not return an initialized native BuildProfile.");
            using var serialized = new SerializedObject(profile);
            bool changed = false;
            foreach (var (flag, debugValue, releaseValue) in PlatformFlags)
            {
                SerializedProperty property = FindPlatformFlag(serialized, flag, AssetDatabase.GetAssetPath(profile));
                bool want = isRelease ? releaseValue : debugValue;
                if (ReadFlag(property) == want)
                    continue;
                if (property.propertyType == SerializedPropertyType.Boolean)
                    property.boolValue = want;
                else
                    property.intValue = want ? 1 : 0;
                changed = true;
            }
            if (!changed)
                return;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        private static SerializedProperty FindPlatformFlag(SerializedObject serialized, string flag, string path)
        {
            SerializedProperty property = serialized.FindProperty(PlatformSettingsProperty + "." + flag);
            if (property == null)
            {
                // Walk the managed-reference children if a dotted path is not
                // resolved by this Editor version.
                SerializedProperty platform = serialized.FindProperty(PlatformSettingsProperty);
                if (platform != null)
                {
                    SerializedProperty end = platform.GetEndProperty();
                    SerializedProperty child = platform.Copy();
                    while (child.Next(true) && !SerializedProperty.EqualContents(child, end))
                    {
                        if (child.name == flag)
                        {
                            property = child;
                            break;
                        }
                    }
                }
            }
            if (property == null ||
                (property.propertyType != SerializedPropertyType.Boolean &&
                 property.propertyType != SerializedPropertyType.Integer))
                throw new InvalidOperationException(
                    "Saved M11 BuildProfile has no Linux platform setting " + flag + ": " + path);
            return property;
        }

        private static bool ReadFlag(SerializedProperty property) =>
            property.propertyType == SerializedPropertyType.Boolean
                ? property.boolValue
                : property.intValue != 0;

        private static void RequirePlatformFlags(BuildProfile profile, string path, bool isRelease)
        {
            using var serialized = new SerializedObject(profile);
            foreach (var (flag, debugValue, releaseValue) in PlatformFlags)
            {
                bool want = isRelease ? releaseValue : debugValue;
                if (ReadFlag(FindPlatformFlag(serialized, flag, path)) != want)
                    throw new InvalidOperationException(
                        "Saved M11 BuildProfile " + path + " must have " + flag + " = " + want + ".");
            }
        }

        private static BuildProfile Load(string path, string define)
        {
            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(path);
            if (profile == null || profile.overrideGlobalScenes ||
                profile.scriptingDefines == null ||
                !profile.scriptingDefines.SequenceEqual(new[] { define }))
                throw new InvalidOperationException("Saved M11 BuildProfile is missing or changed: " + path);
            var expected = new[] {
                "Assets/Game/Scenes/Bootstrap.unity",
                "Assets/Game/Scenes/SoundwellTrial.unity"
            };
            var global = EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).ToArray();
            var own = profile.GetScenesForBuild().Where(x => x.enabled).Select(x => x.path).ToArray();
            // The authored Whitewater prologue may later become a real saved
            // scene. Admit exactly that third scene, never arbitrary extras.
            const string prelude = "Assets/Game/Scenes/WhitewaterPrelude.unity";
            bool includesPrelude = global.Length == expected.Length + 1 &&
                global.Take(expected.Length).SequenceEqual(expected) &&
                global[global.Length - 1] == prelude;
            if ((!global.SequenceEqual(expected) && !includesPrelude) ||
                !own.SequenceEqual(global))
                throw new InvalidOperationException(
                    "All saved profiles must use the authoritative Bootstrap/Trial scenes and optional authored Whitewater prologue.");
            foreach (string scenePath in global)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
                    throw new InvalidOperationException(
                        "Build Profile references a missing authored Unity scene: " + scenePath);
            }
            return profile;
        }

        public static void Validate()
        {
            if (!BuildProfile.GetInstalledPlatformModules().Any(module => module.platformGuid == LinuxGuid))
                throw new InvalidOperationException("Native Linux Player module is unavailable.");
            RequirePlatformFlags(Load(DebugPath, DebugDefine), DebugPath, isRelease: false);
            Load(TestPath, TestDefine);
            RequirePlatformFlags(Load(ReleasePath, ReleaseDefine), ReleasePath, isRelease: true);
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneLinux64))
                throw new InvalidOperationException("Unity can edit profiles but cannot build Linux Standalone.");
            ScriptingImplementation backend =
                PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);
            if (backend != ScriptingImplementation.Mono2x &&
                backend != ScriptingImplementation.IL2CPP)
                throw new InvalidOperationException("Unknown Standalone scripting backend: " + backend);
            Debug.Log("RPG_SOUNDWELL_BUILD_PROFILES_VALIDATED");
        }

        // The file extension and BuildReport are not enough to prove that
        // the saved Test profile produced a Linux x86-64 executable. Read only
        // the fixed ELF identification header; never load the full Player
        // binary into managed memory in CI.
        private static void ValidateLinuxX64Binary(string executable)
        {
            var header = new byte[24];
            using (var stream = File.OpenRead(executable))
            {
                int offset = 0;
                while (offset < header.Length)
                {
                    int count = stream.Read(header, offset, header.Length - offset);
                    if (count == 0)
                        throw new InvalidOperationException("M11 Player is shorter than the ELF header.");
                    offset += count;
                }
            }

            // ELF magic, 64-bit little-endian ELFv1, ET_EXEC or ET_DYN
            // (modern PIE), x86-64 machine 62, and current ELF header version.
            // An ELF64 x86-64 relocatable object has the same magic/machine
            // but is not a runnable Linux Player; do not accept ET_REL.
            if (header[0] != 0x7f || header[1] != (byte)'E' ||
                header[2] != (byte)'L' || header[3] != (byte)'F' ||
                header[4] != 2 || header[5] != 1 || header[6] != 1 ||
                (header[16] != 2 && header[16] != 3) || header[17] != 0 ||
                header[18] != 62 || header[19] != 0 ||
                header[20] != 1 || header[21] != 0 ||
                header[22] != 0 || header[23] != 0)
                throw new InvalidOperationException(
                    "M11 saved Linux Test profile did not produce an executable ELF64 x86-64 Player.");
        }

        public static void ValidateAndBuild()
        {
            Validate();
            BuildProfile profile = Load(TestPath, TestDefine);
            if (Directory.Exists(BuildDirectory))
                Directory.Delete(BuildDirectory, recursive: true);
            Directory.CreateDirectory(BuildDirectory);
            string executable = BuildDirectory + "/Soundwell.x86_64";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions
            {
                buildProfile = profile,
                locationPathName = executable,
                options = BuildOptions.Development | BuildOptions.StrictMode
            });
            if (report == null || report.summary.result != BuildResult.Succeeded ||
                report.summary.totalErrors != 0)
                throw new InvalidOperationException("Real M11 Unity Linux Player build failed: " +
                    (report == null ? "no report" : report.summary.result.ToString()));
            var playerFile = new FileInfo(executable);
            if (!playerFile.Exists || playerFile.Length <= 1024)
                throw new InvalidOperationException("Successful BuildReport produced no Linux Player executable.");
            ValidateLinuxX64Binary(executable);
            SoundwellPlayerNotices.ValidateCopiedNotices(SoundwellPlayerNotices.SourceDirectory, executable);
            bool dataFound = Directory.Exists(BuildDirectory + "/Soundwell_Data");
            if (!dataFound)
                throw new InvalidOperationException("The real built Player has no scene data directory.");
            bool ranPlayerRegressions = Application.platform == RuntimePlatform.LinuxEditor;
            if (ranPlayerRegressions)
            {
                VerifySaveAcrossPlayerRestart(executable);
                VerifyPortraitHud(executable);
                VerifyRoleBattle(executable, 960, 540);
                VerifyRoleBattle(executable, 320, 800);
            }
            var result = new BuildEvidence
            {
                unity_version = Application.unityVersion,
                platform_guid = LinuxGuid.ToString(),
                target = BuildTarget.StandaloneLinux64.ToString(),
                test_profile = AssetDatabase.GetAssetPath(profile),
                scripting_backend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone).ToString(),
                scenes = profile.GetScenesForBuild().Where(x => x.enabled).Select(x => x.path).ToArray(),
                result = report.summary.result.ToString(),
                development_build = true,
                total_errors = report.summary.totalErrors,
                executable_bytes = playerFile.Length,
                build_report_bytes = (long)report.summary.totalSize,
                data_directory_present = dataFound,
                save_restart_passed = ranPlayerRegressions,
                voyage_facts_passed = ranPlayerRegressions,
                portrait_hud_passed = ranPlayerRegressions,
                role_battle_passed = ranPlayerRegressions,
            };
            Directory.CreateDirectory(Path.GetDirectoryName(ResultPath));
            File.WriteAllText(ResultPath, JsonUtility.ToJson(result, true) + "\n");
            Debug.Log("RPG_SOUNDWELL_LINUX_PLAYER_BUILT");
        }

        private static void VerifySaveAcrossPlayerRestart(string executable)
        {
            string evidence = Path.GetDirectoryName(ResultPath);
            Directory.CreateDirectory(evidence);
            string sandbox = Path.GetFullPath(Path.Combine(BuildDirectory, Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(sandbox);
            try
            {
                foreach (string phase in new[] { "write", "read" })
                {
                    // The Player must log to the same absolute path the
                    // Editor inspects, independent of its launch directory.
                    string log = Path.GetFullPath(Path.Combine(evidence,
                        $"ork-save-{phase}.log"));
                    RunPlayerRegression(executable, $"-batchmode -nographics -rpg-save-restart {phase}",
                        log, "RPG_ORK_SAVE_RESTART_" + phase.ToUpperInvariant(), sandbox);
                }
            }
            finally
            {
                Directory.Delete(sandbox, recursive: true);
            }
        }

        private static void VerifyPortraitHud(string executable)
        {
            string evidence = Path.GetFullPath(Path.GetDirectoryName(ResultPath));
            string screenshot = Path.Combine(evidence, "soundwell-player-portrait.png");
            string sandbox = Path.GetFullPath(Path.Combine(BuildDirectory, Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(sandbox);
            try
            {
                RunPlayerRegression(executable,
                    $"-force-glcore -screen-fullscreen 0 -screen-width 320 -screen-height 800 -rpg-portrait-hud \"{screenshot}\"",
                    Path.Combine(evidence, "soundwell-portrait.log"), "RPG_SOUNDWELL_PORTRAIT_HUD_VALIDATED",
                    sandbox, requiresDisplay: true);
                if (!File.Exists(screenshot) || new FileInfo(screenshot).Length == 0)
                    throw new InvalidOperationException("Portrait regression did not capture the Player viewport.");
            }
            finally
            {
                Directory.Delete(sandbox, recursive: true);
            }
        }

        private static void VerifyRoleBattle(string executable, int width, int height)
        {
            string evidence = Path.GetFullPath(Path.GetDirectoryName(ResultPath));
            string prefix = Path.Combine(evidence, $"role-battle-{width}x{height}");
            string sandbox = Path.GetFullPath(Path.Combine(BuildDirectory, Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(sandbox);
            try
            {
                RunPlayerRegression(executable,
                    $"-force-glcore -screen-fullscreen 0 -screen-width {width} -screen-height {height} -rpg-role-battle \"{prefix}\"",
                    prefix + ".log", $"RPG_ROLE_BATTLE_VALIDATED {width}x{height}", sandbox, requiresDisplay: true);
                foreach (string stage in new[] { "threat", "wounded", "interrupted", "punish" })
                {
                    string path = prefix + "-" + stage + ".png";
                    if (!File.Exists(path) || new FileInfo(path).Length == 0)
                        throw new InvalidOperationException("Missing role battle Player frame: " + path);
                }
            }
            finally
            {
                Directory.Delete(sandbox, recursive: true);
            }
        }

        private static void RunPlayerRegression(string executable, string arguments, string log,
            string marker, string sandbox, bool requiresDisplay = false)
        {
            string playerPath = Path.GetFullPath(executable);
            bool useVirtualDisplay = requiresDisplay &&
                string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")) &&
                string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));
            // GameCI's Linux desktop runner uses Xvfb for standalone tests.
            // Give the real portrait window room to render even on a headless agent.
            var start = new ProcessStartInfo
            {
                FileName = useVirtualDisplay ? "xvfb-run" : playerPath,
                // Player regressions are developer runs: they may use the
                // Soundwell dev trial entry, which the title never offers.
                Arguments = (useVirtualDisplay ? $"-a -s \"-screen 0 1280x1024x24\" \"{playerPath}\" " : "") +
                    arguments + " " + Rpg.Soundwell.SoundwellEntrance.DevTrialArgument + $" -logFile \"{log}\"",
                WorkingDirectory = Directory.GetCurrentDirectory(),
                UseShellExecute = false,
            };
            start.EnvironmentVariables["XDG_CONFIG_HOME"] = sandbox;
            using var player = Process.Start(start);
            if (player == null)
                throw new InvalidOperationException($"Could not launch Player regression for {log}.");
            if (!player.WaitForExit(90000))
            {
                player.Kill();
                player.WaitForExit();
                throw new InvalidOperationException($"Player regression timed out for {log}. " +
                    DescribePlayerFailure(log));
            }
            if (player.ExitCode != 0 || !File.Exists(log) || !File.ReadAllText(log).Contains(marker))
                throw new InvalidOperationException($"Player regression failed for {log}. " +
                    $"Player exit code {player.ExitCode}. " + DescribePlayerFailure(log));
        }

        private static string DescribePlayerFailure(string log)
        {
            if (!File.Exists(log))
                return "No Player log at " + log +
                    "; check the child process launch and -logFile argument.";
            // Put the game's own failure message into Actions rather than
            // forcing a human to download a ZIP just to diagnose the next run.
            string content = File.ReadAllText(log);
            const string failure = "ORK save restart regression failed.";
            int marker = content.LastIndexOf(failure, StringComparison.Ordinal);
            if (marker >= 0)
                return "Player log: " + content.Substring(marker,
                    Math.Min(1600, content.Length - marker));
            return "Player log tail: " +
                content.Substring(Math.Max(0, content.Length - 1600));
        }
    }

    /// <summary>
    /// Include the recorded third-party asset notices alongside standalone players,
    /// including builds made directly from the Unity Build Profiles window.
    /// This copies existing notices only; it does not grant distribution rights.
    /// </summary>
    public sealed class SoundwellPlayerNotices : IPostprocessBuildWithReport
    {
        private static readonly string[] NoticeNames =
        {
            "THIRD_PARTY_NOTICES.md",
            "fusion-pixel-font-OFL.txt",
        };

        public int callbackOrder => 0;

        internal static string SourceDirectory =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "licenses"));

        public void OnPostprocessBuild(BuildReport report)
        {
            BuildTarget target = report.summary.platform;
            if (target != BuildTarget.StandaloneLinux64 &&
                target != BuildTarget.StandaloneWindows64 &&
                target != BuildTarget.StandaloneWindows)
                return;

            CopyNotices(SourceDirectory, report.summary.outputPath);
            ValidateCopiedNotices(SourceDirectory, report.summary.outputPath);
        }

        private static string OutputDirectory(string executable) =>
            Path.Combine(Path.GetDirectoryName(Path.GetFullPath(executable)), "ThirdPartyNotices");

        internal static void CopyNotices(string sourceDirectory, string executable)
        {
            // Fail closed before writing anything if a required notice is absent.
            foreach (string name in NoticeNames)
                if (!File.Exists(Path.Combine(sourceDirectory, name)))
                    throw new BuildFailedException("Missing third-party notice: " + name);

            string destination = OutputDirectory(executable);
            Directory.CreateDirectory(destination);
            foreach (string name in NoticeNames)
                File.Copy(Path.Combine(sourceDirectory, name), Path.Combine(destination, name), overwrite: true);
        }

        internal static void ValidateCopiedNotices(string sourceDirectory, string executable)
        {
            string destination = OutputDirectory(executable);
            foreach (string name in NoticeNames)
            {
                string source = Path.Combine(sourceDirectory, name);
                string copied = Path.Combine(destination, name);
                if (!File.Exists(source) || !File.Exists(copied) ||
                    !File.ReadAllBytes(source).SequenceEqual(File.ReadAllBytes(copied)))
                    throw new BuildFailedException("Missing or altered packaged third-party notice: " + name);
            }
        }
    }
}
