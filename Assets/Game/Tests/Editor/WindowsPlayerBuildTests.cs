using System;
using System.IO;
using Rpg.Editor;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Rpg.Tests.Windows
{
    public class WindowsPlayerBuildTests
    {
        [Test]
        public void StandaloneNoticesAreCopiedVerbatimAndMissingSourcesFailClosed()
        {
            string sandbox = Path.Combine(Path.GetTempPath(), "rpg-notices-" + Guid.NewGuid().ToString("N"));
            try
            {
                string source = Path.Combine(sandbox, "source");
                Directory.CreateDirectory(source);
                const string notice = "THIRD_PARTY_NOTICES.md";
                const string license = "noto-sans-sc-OFL.txt";
                File.WriteAllText(Path.Combine(source, notice), "Notice fixture");
                string executable = Path.Combine(sandbox, "output", "Rpg.exe");
                string output = Path.Combine(sandbox, "output", "ThirdPartyNotices");
                Assert.Throws<BuildFailedException>(() => RpgPlayerNotices.CopyNotices(source, executable));
                Assert.That(Directory.Exists(output), Is.False);

                File.Copy(Path.Combine(RpgPlayerNotices.SourceDirectory, license), Path.Combine(source, license));
                RpgPlayerNotices.CopyNotices(source, executable);
                Assert.That(File.ReadAllBytes(Path.Combine(output, notice)), Is.EqualTo(File.ReadAllBytes(Path.Combine(source, notice))));
                Assert.That(File.ReadAllBytes(Path.Combine(output, license)), Is.EqualTo(File.ReadAllBytes(Path.Combine(source, license))));
                RpgPlayerNotices.ValidateCopiedNotices(source, executable);
                File.WriteAllText(Path.Combine(output, license), "Altered");
                Assert.Throws<BuildFailedException>(() => RpgPlayerNotices.ValidateCopiedNotices(source, executable));
                RpgPlayerNotices.CopyNotices(source, executable);
                RpgPlayerNotices.ValidateCopiedNotices(source, executable);
            }
            finally
            {
                if (Directory.Exists(sandbox)) Directory.Delete(sandbox, true);
            }
        }

        // Uploaded by the Windows mode of the Unity ORK P0 workflow.
        private const string KeptPlayerDirectory = "artifacts/windows-player";

        private static void CopyDirectory(string source, string destination)
        {
            if (Directory.Exists(destination))
                Directory.Delete(destination, true);
            Directory.CreateDirectory(destination);
            foreach (string directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
                Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, directory)));
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
                File.Copy(file, Path.Combine(destination, Path.GetRelativePath(source, file)), true);
        }

        [Test, Category("WindowsBuild"), Timeout(900000)]
        public void BuildsWindows64PlayerWithBothGameScenes()
        {
            const BuildTarget target = BuildTarget.StandaloneWindows64;
            Assert.That(BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target), Is.True);
            Assert.That(EditorUserBuildSettings.activeBuildTarget, Is.EqualTo(target));
            Assert.That(PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone), Is.EqualTo(ScriptingImplementation.Mono2x));

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            Assert.That(scenes, Does.Contain("Assets/Game/Scenes/Bootstrap.unity"));
            Assert.That(scenes, Does.Contain("Assets/Game/Scenes/Sandbox/EchoWellTrial.unity"));
            const string path = "Temp/WindowsBuildSmoke/Rpg.exe";
            string buildDirectory = Path.GetDirectoryName(path);
            try
            {
                Directory.CreateDirectory(buildDirectory);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = path,
                    target = target,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = BuildOptions.StrictMode,
                });
                Assert.That(report.summary.result, Is.EqualTo(BuildResult.Succeeded));
                Assert.That(report.summary.platform, Is.EqualTo(target));
                Assert.That(report.summary.totalErrors, Is.Zero);

                using (var reader = new BinaryReader(File.OpenRead(path)))
                {
                    Assert.That(reader.ReadUInt16(), Is.EqualTo(0x5a4d), "Windows executable DOS signature");
                    reader.BaseStream.Position = 0x3c;
                    int offset = reader.ReadInt32();
                    Assert.That((long)offset, Is.InRange(0x40L, reader.BaseStream.Length - 6L));
                    reader.BaseStream.Position = offset;
                    Assert.That(reader.ReadUInt32(), Is.EqualTo(0x4550), "Windows PE signature");
                    Assert.That(reader.ReadUInt16(), Is.EqualTo(0x8664), "x86-64 machine type");
                }
                Assert.That(File.Exists(Path.Combine(buildDirectory, "UnityPlayer.dll")), Is.True);
                Assert.That(Directory.Exists(Path.Combine(buildDirectory, "Rpg_Data")), Is.True);
                RpgPlayerNotices.ValidateCopiedNotices(RpgPlayerNotices.SourceDirectory, path);
                // Keep the built Player for the workflow's Windows boot check,
                // which starts it on a real Windows machine (ENG-002).
                CopyDirectory(buildDirectory, KeptPlayerDirectory);
                Assert.That(File.Exists(Path.Combine(KeptPlayerDirectory, "Rpg.exe")), Is.True);
                Debug.Log("RPG_WINDOWS_PLAYER_BUILT");
            }
            finally
            {
                if (!string.IsNullOrEmpty(buildDirectory) && Directory.Exists(buildDirectory))
                    Directory.Delete(buildDirectory, true);
            }
        }
    }
}
