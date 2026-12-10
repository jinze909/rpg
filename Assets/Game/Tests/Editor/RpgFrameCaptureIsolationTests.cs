using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    // Echo Well trial isolation: mainline story, map and title tests capture
    // GameView evidence through RpgFrameCapture and probe the title overlay
    // through RpgTitleOverlayProbes, not the trial's smoke host, so the trial
    // (and its host) can be removed without touching them.
    public sealed class RpgFrameCaptureIsolationTests
    {
        private const string TestSources = "Assets/Game/Tests";
        private const string TrialTestPrefix = "EchoWell";

        [Test]
        public void OnlyEchoWellTrialTestsCaptureThroughTheTrialSmokeHost()
        {
            string[] files = Directory.GetFiles(TestSources, "*.cs", SearchOption.AllDirectories);
            Assert.That(files, Is.Not.Empty, "The test sources must exist.");
            Assert.That(files.Any(file => Path.GetFileName(file) == "RpgFrameCapture.cs"), Is.True,
                "The shared frame capture must live with the test sources.");

            // Built by concatenation so this file never matches its own scan.
            var hostCapture = new Regex(@"\b" + "EchoWellSmokeHost" + @"\s*\.\s*" + "Capture");
            string[] offenders = files
                .Where(file => !Path.GetFileName(file).StartsWith(TrialTestPrefix, System.StringComparison.Ordinal))
                .Where(file => hostCapture.IsMatch(StripComments(File.ReadAllText(file))))
                .Select(file => file.Replace('\\', '/'))
                .ToArray();
            Assert.That(offenders, Is.Empty,
                "Capture GameView evidence through RpgFrameCapture, not the Echo Well trial host: " +
                string.Join(", ", offenders));
        }

        [Test]
        public void TrialSmokeHostKeepsOnlyItsTrialCapture()
        {
            const BindingFlags statics = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            string[] general =
            {
                "CaptureWhitewater", "CaptureWhitewaterAt", "CaptureWorldWithCanvas",
                "CaptureWorldWithNativePixelCrop", "CaptureStoryCanvas", "CaptureStoryCanvasAt",
                "CaptureOverlayCanvasAt", "ScreenShapes",
            };
            foreach (string member in new[] { "FinishStoryCaptureLayout", "PresentingWorld" })
                Assert.That(typeof(EchoWellSmokeHost).GetMember(member, statics), Is.Empty,
                    $"EchoWellSmokeHost.{member} moved to RpgFrameCapture.");
            foreach (string member in general)
            {
                Assert.That(typeof(RpgFrameCapture).GetMember(member, statics), Is.Not.Empty,
                    $"RpgFrameCapture.{member} is the shared capture entry point.");
                Assert.That(typeof(EchoWellSmokeHost).GetMember(member, statics)
                        .All(m => m.IsDefined(typeof(System.ObsoleteAttribute), false)), Is.True,
                    $"EchoWellSmokeHost.{member} may only be an obsolete compatibility forwarder.");
            }
            Assert.That(typeof(EchoWellSmokeHost).GetMethod("Capture", BindingFlags.Public | BindingFlags.Static),
                Is.Not.Null, "The trial-specific capture stays on the Echo Well smoke host.");
        }

        [Test]
        public void OnlyEchoWellTrialTestsProbeTheTitleThroughTheTrialSmokeHost()
        {
            string[] files = Directory.GetFiles(TestSources, "*.cs", SearchOption.AllDirectories);
            Assert.That(files.Any(file => Path.GetFileName(file) == "RpgTitleOverlayProbes.cs"), Is.True,
                "The shared title overlay probes must live with the test sources.");

            // Built by concatenation so this file never matches its own scan.
            var hostProbe = new Regex(@"\b" + "EchoWellSmokeHost" + @"\s*\.\s*(" +
                "RequireTitleExplorationEffectsDormant" + "|" + "WorldRenderersOverTitleButtons" + @")\b");
            string[] offenders = files
                .Where(file => !Path.GetFileName(file).StartsWith(TrialTestPrefix, System.StringComparison.Ordinal))
                .Where(file => hostProbe.IsMatch(StripComments(File.ReadAllText(file))))
                .Select(file => file.Replace('\\', '/'))
                .ToArray();
            Assert.That(offenders, Is.Empty,
                "Probe the title overlay through RpgTitleOverlayProbes, not the Echo Well trial host: " +
                string.Join(", ", offenders));
        }

        [Test]
        public void TrialSmokeHostKeepsOnlyObsoleteTitleProbeForwarders()
        {
            const BindingFlags statics = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            foreach (string member in new[] { "WorldRenderersOverOverlayButtons", "DescribeRenderer" })
                Assert.That(typeof(EchoWellSmokeHost).GetMember(member, statics), Is.Empty,
                    $"EchoWellSmokeHost.{member} moved to RpgTitleOverlayProbes.");
            foreach (string member in new[]
                     {
                         "RequireTitleExplorationEffectsDormant", "WorldRenderersOverTitleButtons",
                         "WorldRenderersOverOverlayButtons",
                     })
                Assert.That(typeof(RpgTitleOverlayProbes).GetMember(member, statics), Is.Not.Empty,
                    $"RpgTitleOverlayProbes.{member} is the shared title probe entry point.");
            foreach (string member in new[] { "RequireTitleExplorationEffectsDormant", "WorldRenderersOverTitleButtons" })
                Assert.That(typeof(EchoWellSmokeHost).GetMember(member, statics)
                        .All(m => m.IsDefined(typeof(System.ObsoleteAttribute), false)), Is.True,
                    $"EchoWellSmokeHost.{member} may only be an obsolete compatibility forwarder.");
        }

        private static string StripComments(string source)
        {
            source = Regex.Replace(source, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
            return Regex.Replace(source, @"//[^\n]*", string.Empty);
        }
    }
}
