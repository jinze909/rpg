using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    // Echo Well trial isolation: the mainline title must not depend on the
    // developer sandbox. The sandbox reaches the title only through
    // type-neutral hooks (RpgDevTrialEntry -> RpgTitleEntrance).
    public sealed class RpgTitleTrialIsolationTests
    {
        private const string TitleSources = "Assets/Game/Runtime/UI/Title";
        private const string SandboxSources = "Assets/Game/Runtime/Sandbox/EchoWellTrial";

        [Test]
        public void TitleSourcesDoNotReferenceTheEchoWellTrialSandbox()
        {
            string[] titleFiles = Directory.GetFiles(TitleSources, "*.cs", SearchOption.AllDirectories);
            Assert.That(titleFiles, Is.Not.Empty, "The title sources must exist.");

            // Every primary sandbox type, named after its file (partial
            // classes such as TrialFlowController.Input.cs share one name).
            var forbidden = Directory.Exists(SandboxSources)
                ? Directory.GetFiles(SandboxSources, "*.cs", SearchOption.AllDirectories)
                    .Select(path => Path.GetFileName(path).Split('.')[0])
                : Enumerable.Empty<string>();
            forbidden = forbidden
                .Concat(new[] { "EchoWellTrial", "RpgDevTrialEntry", "EchoWellSignalKeys", "EchoWellOrkParty" })
                .Distinct()
                .ToArray();

            foreach (string file in titleFiles)
            {
                string source = StripComments(File.ReadAllText(file));
                foreach (string name in forbidden)
                    Assert.That(Regex.IsMatch(source, @"\b" + Regex.Escape(name) + @"\b"), Is.False,
                        $"{file} references the Echo Well sandbox type {name}.");
                Assert.That(source, Does.Not.Contain("-rpg-dev-trial"),
                    $"{file} must not detect the developer trial argument.");
                // The rescue quest can only be finished inside the trial: its
                // reward and settlement belong to the trial's own summary.
                Assert.That(Regex.IsMatch(source,
                        @"\b(RescueSettled|RescueExperience|RescueQuestGuid|SettleRescue)\b"), Is.False,
                    $"{file} reads the Echo Well trial's rescue state.");
            }
        }

        [Test]
        public void TitleExposesNoDeveloperTrialEntryMembers()
        {
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic |
                BindingFlags.Instance | BindingFlags.Static;
            foreach (string member in new[]
                     {
                         "SceneName", "DevTrialArgument", "DevTrialEntryEnabled", "HasDevTrialArgument",
                         "RoleEncounterRequested", "ConsumeRoleEncounterRequest", "OpenTrial",
                         "OpenDevTrial", "TrialLoadRequested", "LastReturnOutcome",
                         "LastReturnCartKitRecovered", "LastReturnSafeRouteMarked", "LastReturnBeastContacts",
                         "ReadRescuerExperience", "shownRescueSettled", "shownRescuerExperience",
                     })
                Assert.That(typeof(RpgTitleEntrance).GetMember(member, all), Is.Empty,
                    $"RpgTitleEntrance.{member} belongs to the developer trial entry (RpgDevTrialEntry).");

            Assert.That(RpgDevTrialEntry.SceneName, Is.EqualTo("EchoWellTrial"));
            Assert.That(RpgDevTrialEntry.DevTrialArgument, Is.EqualTo("-rpg-dev-trial"));
        }

        [Test]
        public void TrialSummaryWithoutAnyRecordedExitIsEmpty()
        {
            // Every player session: no trial exit was ever recorded, so the
            // title's summary line stays exactly as empty as before.
            Assert.That(RpgDevTrialEntry.FormatReturnSummary(0, false, false, false, 0), Is.Empty);
        }

        private static string StripComments(string source)
        {
            source = Regex.Replace(source, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
            return Regex.Replace(source, @"//[^\n]*", string.Empty);
        }
    }
}
