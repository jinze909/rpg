using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M10 一·补, 二·协助: at Yi Lei's bench Oulin reads the miner's
    /// tag plate and Shen Li says what the ship's manifest cannot tell, after
    /// the three records and before the choices. Neither names the answer.
    /// </summary>
    public sealed class M10BenchCompanionTests
    {
        private GameObject root;

        [SetUp]
        public void SetUp() => root = new GameObject("M10 bench companion tests");

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        [Test]
        public void TheMinersBenchHasOulinThenShenLi() => AssertBench(M09RuiyaOutcome.Deferred, false,
            M10JingwanArrival.MinerBenchBodyKey, M10JingwanArrival.OulinTagKey, M10JingwanArrival.ShenManifestKey);

        [Test]
        public void RuiyasBenchHasNoTagPlateSoOnlyShenLiSpeaks() => AssertBench(M09RuiyaOutcome.Rescued, false,
            M10JingwanArrival.BenchBodyKey, M10JingwanArrival.ShenManifestKey);

        [Test]
        public void ShenLiIsSilentOnceShePartedWays()
        {
            AssertBench(M09RuiyaOutcome.NotRescued, true,
                M10JingwanArrival.MinerBenchBodyKey, M10JingwanArrival.OulinTagKey);
            AssertBench(M09RuiyaOutcome.Rescued, true, M10JingwanArrival.BenchBodyKey);
        }

        [Test]
        public void TheLinesAreTheScriptsAndGoAwayAfterAWrongMatch()
        {
            string script = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
                "docs", "narrative", "SCENE_SCRIPT_M10.md"));
            foreach (string key in new[] { M10JingwanArrival.OulinTagKey, M10JingwanArrival.ShenManifestKey })
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    Assert.That(script, Does.Contain(RpgUiLocalization.Get(key, language)), $"{key} ({language})");

            using (M10JingwanArrival trip = AtTheBench(M09RuiyaOutcome.Deferred, false, out _))
            {
                var bench = (RpgStoryChoiceCardView)trip.OpenBench();
                bench.Choice(M10JingwanArrival.BerthChoice).onClick.Invoke();
                Assert.That(bench.BodyKey, Is.EqualTo(M10JingwanArrival.MinerMismatchKey));
                Assert.That(bench.ChoiceCount, Is.EqualTo(3), "The same three records, again.");
                bench.Choice(M10JingwanArrival.CampTagChoice).onClick.Invoke();
                Assert.That(trip.ThreeRecordsMatched, Is.True, "The hints change no answer.");
            }
        }

        private void AssertBench(M09RuiyaOutcome outcome, bool shenLiGone, params string[] keys)
        {
            string previous = RpgUiLocalization.Language;
            using (M10JingwanArrival trip = AtTheBench(outcome, shenLiGone, out Dictionary<string, int> values))
            {
                var before = new Dictionary<string, int>(values);
                var bench = (RpgStoryChoiceCardView)trip.OpenBench();
                Assert.That(bench.BodyKey, Is.EqualTo(RpgStoryChoiceCardView.JoinBodyKeys(keys)));
                Assert.That(bench.ChoiceCount, Is.EqualTo(3));
                try
                {
                    foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(language);
                        foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                        {
                            trip.LayoutForViewportAspect(aspect);
                            Canvas.ForceUpdateCanvases();
                            Assert.That(bench.Body.preferredHeight,
                                Is.LessThanOrEqualTo(bench.Body.rectTransform.rect.height + 0.5f),
                                $"{outcome} {language} {aspect}: the whole bench text must fit above the choices.");
                        }
                    }
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(previous);
                }
                Assert.That(values, Is.EquivalentTo(before), "The bench only reads.");
            }
        }

        private M10JingwanArrival AtTheBench(M09RuiyaOutcome outcome, bool shenLiGone,
            out Dictionary<string, int> values)
        {
            Dictionary<string, int> seeded = M10JingwanArrivalTests.SeedThroughBerthTable();
            Func<string, int> read = M08LinchaoNightTownTests.Reader(seeded);
            Action<string, int> write = (k, v) => seeded[k] = v;
            Assert.That(M09BerthTableFacts.TryRecordRuiyaOutcome(outcome, read, write), Is.True);
            if (shenLiGone)
                write(M08FirstWorldNoticeFacts.ShenDivisionKey, (int)M08ShenDivision.SplitPaths);
            Assert.That(M10WorldNoticeThreeFacts.TryRecord(read, write), Is.True);
            M10JingwanArrival trip = M10JingwanArrival.Begin(root.transform, read, write, () => true, () => null);
            Assert.That(trip, Is.Not.Null);
            typeof(M10JingwanArrival).GetMethod("OnFerry", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(trip, null);
            trip.ActiveCard.Choice(M10JingwanArrival.BoardChoice).onClick.Invoke();
            trip.ActiveCard.Choice(0).onClick.Invoke();
            Assert.That(trip.Phase, Is.EqualTo(M10JingwanPhase.Quay));
            ((RpgStoryChoiceCardView)trip.OpenRegistry()).Choice(0).onClick.Invoke();
            values = seeded;
            return trip;
        }
    }
}
