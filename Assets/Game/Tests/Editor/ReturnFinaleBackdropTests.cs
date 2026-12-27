using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// M11 to M16 are read over the place they happen in, not over a black
    /// screen (ReturnFinaleBackdrop), and that place saves nothing.
    /// </summary>
    public sealed class ReturnFinaleBackdropTests
    {
        private GameObject root;
        private string language;

        [SetUp]
        public void SetUp()
        {
            language = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            root = new GameObject("Finale backdrop test root");
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
            RpgUiLocalization.SetLanguage(language);
        }

        [Test]
        public void EachPlaceIsBuiltStillAndGivenBack()
        {
            var backdrop = new ReturnFinaleBackdrop(root.transform);
            try
            {
                backdrop.Show(ReturnFinalePlace.Sea);
                Assert.That(backdrop.Sea?.Root, Is.Not.Null);
                Assert.That(backdrop.Town, Is.Null);

                backdrop.Show(ReturnFinalePlace.LuJunAlone);
                Assert.That(backdrop.Sea, Is.Null, "One place at a time.");
                OldGuardCampWorld camp = backdrop.Camp;
                Assert.That(camp, Is.Not.Null);
                Assert.That(camp.HostsScene, Is.True, "Held still, never walked.");
                Assert.That(camp.VisibleCastCount, Is.EqualTo(1), "No guards below the steps: only Lu Jun.");
                Assert.That(camp.Light, Is.EqualTo(OldGuardCampLight.Dusk));

                backdrop.Show(ReturnFinalePlace.SquareDay);
                Assert.That(backdrop.Camp, Is.SameAs(camp));
                Assert.That(camp.VisibleCastCount, Is.EqualTo(camp.CastCount));
                Assert.That(camp.Light, Is.EqualTo(OldGuardCampLight.Day));

                backdrop.Show(ReturnFinalePlace.QuayDusk);
                Assert.That(backdrop.Camp, Is.Null);
                LinchaoSquareWorld town = backdrop.Town;
                Assert.That(town, Is.Not.Null);
                Assert.That(town.HostsScene, Is.True);
                Assert.That(town.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Dusk));
                Assert.That(town.FestivalOver, Is.True);
                Vector3 quay = town.PlayerWorldPosition;

                backdrop.Show(ReturnFinalePlace.SteleFestival);
                Assert.That(backdrop.Town, Is.SameAs(town), "Moving within Linchao keeps the town.");
                Assert.That(town.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Day));
                Assert.That(town.FestivalOver, Is.False, "The next memorial day brings the crowd back.");
                Assert.That((town.PlayerWorldPosition - quay).magnitude, Is.GreaterThan(4f),
                    "You stand at the stele, not on the quay.");

                backdrop.Show(ReturnFinalePlace.None);
                Assert.That(backdrop.Town, Is.Null);
                Assert.That(root.transform.childCount, Is.Zero, "Nothing is left behind.");
            }
            finally
            {
                backdrop.Dispose();
            }
        }

        [Test]
        public void ComingHomeTheRollCallAndTheAfternoonAreInLinchao()
        {
            Dictionary<string, int> facts = ReturnFinaleFlowHostTests.SeedThroughM14();
            Run(facts, "m15", story =>
            {
                Assert.That(story.ActiveHomecomingCard, Is.Not.Null);
                Assert.That(Place(story), Is.EqualTo(ReturnFinalePlace.QuayDay));
                Capture(story.ActiveHomecomingCard.Canvas, "homecoming");
                for (int i = 0; i < 8 && story.ActiveHomecomingCard != null; i++)
                {
                    RpgStoryChoiceCardView card = story.ActiveHomecomingCard;
                    card.Choice(card.ChoiceCount - 1).onClick.Invoke();
                }
                Assert.That(story.ActiveDocksideWalk?.IsWalking, Is.True, "You walk ashore.");
                Assert.That(Place(story), Is.EqualTo(ReturnFinalePlace.QuayDay));
                Assert.That(story.ActiveDocksideWalk.Walk.PlaceAtSpot(M15DocksideWalk.SteleSpot), Is.True);
                Assert.That(story.ActiveDocksideWalk.Walk.TryArriveAtSpot(), Is.True);
                M15FinalRollCallView view = story.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM15Host?.ActiveView;
                Assert.That(view, Is.Not.Null);
                Assert.That(Place(story), Is.EqualTo(ReturnFinalePlace.SteleFestival));
                Capture(CanvasOf("M15 final roll call canvas"), "roll-call");
            });

            facts = ReturnFinaleFlowHostTests.SeedThroughBanquet(M15ShenFuturePlan.OpenWorkshopTogether);
            Run(facts, "m16", story =>
            {
                Assert.That(story.ActiveAfternoonCard, Is.Not.Null);
                Assert.That(Place(story), Is.EqualTo(ReturnFinalePlace.QuayDay));
                story.ActiveAfternoonCard.Choice(0).onClick.Invoke();
                Assert.That(Place(story), Is.EqualTo(ReturnFinalePlace.QuayDay));
                Capture(CanvasOf("M16 epilogue canvas"), "afternoon");
            });
        }

        [Test]
        public void TheEveningBeforeDepartureIsOnTheQuay()
        {
            Run(M13PreparationTableTests.Seed(M10HanLedgerUse.KeepConfidential), "m13", story =>
            {
                Assert.That(story.ActiveDockEveCard, Is.Not.Null);
                Assert.That(Place(story), Is.EqualTo(ReturnFinalePlace.QuayDusk));
                Capture(story.ActiveDockEveCard.Canvas, "boatyard");
            });
        }

        [Test]
        public void HuilanIsSeenFromTheBoatAndUnderTheTower()
        {
            foreach (bool afterTheCove in new[] { false, true })
            {
                var facts = new Dictionary<string, int>();
                ReturnFinaleFlowHostTests.SeedThroughM09(facts);
                Func<string, int> read = ReturnFinaleFlowHostTests.Reader(facts);
                Action<string, int> write = (key, value) => facts[key] = value;
                ReturnFinaleFlowHostTests.WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
                ReturnFinaleFlowHostTests.RecordM10AndM11(read, write, true);
                if (!afterTheCove)
                    foreach (string key in new List<string>(facts.Keys))
                        if (key.StartsWith("rpg.story.m11", StringComparison.Ordinal))
                            facts.Remove(key);
                Run(facts, afterTheCove ? "m12" : "m11", story =>
                {
                    RpgStoryChoiceCardView card = afterTheCove ? story.ActiveBellTowerCard : story.ActiveHuilanFerryCard;
                    Assert.That(card, Is.Not.Null);
                    ReturnFinalePlace expected = afterTheCove ? ReturnFinalePlace.LuJunAlone : ReturnFinalePlace.Sea;
                    Assert.That(Place(story), Is.EqualTo(expected));
                    card.Choice(0).onClick.Invoke();
                    Assert.That(Place(story), Is.EqualTo(expected));
                    Capture(CanvasOf(afterTheCove ? "M12 bridge truth canvas" : "M11 reverse rescue canvas"),
                        afterTheCove ? "bell-tower" : "cove");
                    // The sea is a canvas of its own, which the panel's frame leaves out.
                    if (!afterTheCove)
                        RpgFrameCapture.CaptureOverlayCanvasAt(CanvasOf(ReturnFinaleBackdrop.SeaName),
                            "finale-place-sea", 960, 540);
                });
            }
        }

        private void Run(Dictionary<string, int> facts, string name, Action<M06MineCampSceneHost> play)
        {
            var written = new List<string>();
            Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform, ReturnStoryResumePoint.CampaignEntry,
                ReturnFinaleFlowHostTests.Reader(facts), (key, value) =>
                {
                    written.Add(key);
                    facts[key] = value;
                }, () => { }, out M06MineCampSceneHost story), Is.True, name);
            try
            {
                int before = written.Count;
                story.Tick(0.016f);
                Assert.That(written.Count, Is.EqualTo(before), "Showing a place saves nothing.");
                play(story);
            }
            finally
            {
                story.Dispose();
            }
            Assert.That(story.ActiveFinaleBackdrop, Is.Null);
        }

        private static ReturnFinalePlace Place(M06MineCampSceneHost story)
        {
            story.Tick(0.016f);
            ReturnFinaleBackdrop backdrop = story.ActiveFinaleBackdrop;
            Assert.That(backdrop, Is.Not.Null);
            Assert.That(backdrop.Town != null || backdrop.Camp != null || backdrop.Sea != null, Is.True,
                backdrop.Place + " has something to look at.");
            return backdrop.Place;
        }

        private Canvas CanvasOf(string name)
        {
            foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>())
                if (canvas.name == name)
                    return canvas;
            Assert.Fail("No canvas " + name);
            return null;
        }

        private static void Capture(Canvas canvas, string name) =>
            RpgFrameCapture.CaptureStoryCanvas(canvas, "finale-place-" + name);
    }
}
