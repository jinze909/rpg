using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// M16's afternoon is walked through Linchao (M16AfternoonWalk): places
    /// open by going there, home is the desk, and the evening ends where the
    /// player stops. The save is the one the panel's buttons make.
    /// </summary>
    public sealed class M16AfternoonWalkTests
    {
        [Test]
        public void TheAfternoonIsWalkedAndTheEveningEndsWhereYouStop()
        {
            Afternoon((story, facts) =>
            {
                M16AfternoonWalk town = story.ActiveAfternoonWalk;
                M16EpilogueView view = View(story);
                M16EpilogueSession session = view.Session;
                var before = new Dictionary<string, int>(facts);
                RpgFrameCapture.CaptureStoryCanvas(town.Walk.GetComponentInChildren<Canvas>(), "m16-walk-town");

                Arrive(town, M16AfternoonWalk.WorkshopSpot);
                AssertReading(town, view, "工坊");
                Assert.That(session.StopsVisited, Is.EqualTo(M16WalkStops.WorkshopStop));
                RpgFrameCapture.CaptureStoryCanvas(CanvasOf(view), "m16-walk-workshop");
                WalkOn(town, view);
                Assert.That(town.Walk.HasSpot(M16AfternoonWalk.WorkshopSpot), Is.False, "Each place is seen once.");

                Arrive(town, M16AfternoonWalk.WestLaneSpot);
                AssertReading(town, view, "小豆");
                Assert.That(Flat(view.Body.text), Does.Not.Contain("港务署"), "The office is somewhere else.");
                WalkOn(town, view);

                Arrive(town, M16AfternoonWalk.OfficeSpot);
                AssertReading(town, view, "港务署");
                Assert.That(Flat(view.Body.text), Does.Not.Contain("小豆"));
                WalkOn(town, view);

                Arrive(town, M16AfternoonWalk.OulinSpot);
                AssertReading(town, view, "欧林");
                WalkOn(town, view);

                Arrive(town, M16AfternoonWalk.WarehouseSpot);
                AssertReading(town, view, "祁雀");
                if (session.QiQueCupPending)
                {
                    view.KeepCupButton.onClick.Invoke();
                    Assert.That(session.QiQueCupPending, Is.False);
                }
                WalkOn(town, view);
                Assert.That(session.StopsVisited, Is.EqualTo(M16WalkStops.All));

                EveningFromHome(story, town, view);
                Assert.That(facts, Is.EquivalentTo(before), "Nothing is saved before the evening.");
                RpgFrameCapture.CaptureStoryCanvas(town.Walk.GetComponentInChildren<Canvas>(), "m16-walk-evening");
                Arrive(town, M16AfternoonWalk.PierSpot);
                AssertEnded(story, facts, view, M16StandingSpot.PierSeaBreeze);
            });
        }

        [Test]
        public void EachEveningPlaceIsTheOneYouWalkedTo()
        {
            foreach (var (spot, standing) in new[]
            {
                (M16AfternoonWalk.SteleSpot, M16StandingSpot.MemorialSteleSunset),
                (M16AfternoonWalk.WorkshopDoorSpot, M16StandingSpot.WorkshopDoorway),
            })
                Afternoon((story, facts) =>
                {
                    // Straight home: every visit is the player's to skip.
                    M16AfternoonWalk town = story.ActiveAfternoonWalk;
                    M16EpilogueView view = View(story);
                    EveningFromHome(story, town, view);
                    Arrive(town, spot);
                    AssertEnded(story, facts, view, standing);
                });
        }

        [Test]
        public void PausingInTheTownKeepsTheWalk()
        {
            Afternoon((story, facts) =>
            {
                Assert.That(story.OpenPause(), Is.True);
                story.Tick(0.016f);
                Assert.That(story.ActiveAfternoonWalk?.IsWalking, Is.True);
                Assert.That(CanvasOf(View(story)).enabled, Is.False);
            });
        }

        [Test]
        public void LosingTheTownGivesThePanelItsButtonsBack()
        {
            Afternoon((story, facts) =>
            {
                M16EpilogueView view = View(story);
                story.ActiveAfternoonWalk.Dispose();
                Assert.That(CanvasOf(view).enabled, Is.True);
                view.Pager.FinishAll();
                Assert.That(view.VisitOulinAndWestLaneButton.gameObject.activeSelf, Is.True);
                view.VisitWorkshopButton.onClick.Invoke();
                Assert.That(view.Session.StopsVisited, Is.EqualTo(M16WalkStops.WorkshopStop));
            });
        }

        // Step out of the lodging with the town behind the card, and walk on from the first page.
        private static void Afternoon(Action<M06MineCampSceneHost, Dictionary<string, int>> play)
        {
            var root = new GameObject("M16 afternoon walk");
            Dictionary<string, int> facts =
                ReturnFinaleFlowHostTests.SeedThroughBanquet(M15ShenFuturePlan.OpenWorkshopTogether);
            string previous = RpgUiLocalization.Language;
            M06MineCampSceneHost story = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform, ReturnStoryResumePoint.CampaignEntry,
                    ReturnFinaleFlowHostTests.Reader(facts), (key, value) => facts[key] = value, () => { },
                    out story), Is.True);
                story.Tick(0.016f);
                story.ActiveAfternoonCard.Choice(0).onClick.Invoke();
                M16AfternoonWalk town = story.ActiveAfternoonWalk;
                Assert.That(town, Is.Not.Null, "The town behind the card is walked.");
                Assert.That(town.IsWalking, Is.False, "The first page is read before setting off.");
                WalkOn(town, View(story));
                story.Tick(0.016f);
                Assert.That(town.IsWalking, Is.True, "The story waits for the walk.");
                play(story, facts);
            }
            finally
            {
                story?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void EveningFromHome(M06MineCampSceneHost story, M16AfternoonWalk town, M16EpilogueView view)
        {
            Arrive(town, M16AfternoonWalk.HomeSpot);
            Assert.That(view.Session.Phase, Is.EqualTo(M16Phase.DeskLettersAndRegister));
            Assert.That(CanvasOf(view).enabled, Is.True);
            view.Pager.FinishAll();
            view.StepOutsideButton.onClick.Invoke();
            Assert.That(view.Session.Phase, Is.EqualTo(M16Phase.FinalStandingAndFadeOut));
            story.Tick(0.016f);
            Assert.That(town.IsEvening, Is.True);
            Assert.That(town.Walk.HasSpot(M16AfternoonWalk.HomeSpot), Is.False);
            WalkOn(town, view);
        }

        private static void AssertEnded(M06MineCampSceneHost story, Dictionary<string, int> facts,
            M16EpilogueView view, M16StandingSpot standing)
        {
            Assert.That(view.Session.IsCompleted, Is.True);
            Assert.That(CanvasOf(view).enabled, Is.True);
            Assert.That(M16EpilogueFacts.TryRead(ReturnFinaleFlowHostTests.Reader(facts),
                out M16EpilogueRecord? saved), Is.True);
            Assert.That(saved.Value.StandingSpot, Is.EqualTo(standing));
            story.Tick(0.016f);
            Assert.That(story.ActiveAfternoonWalk, Is.Null);
            Assert.That(View(story), Is.SameAs(view), "The closing page stays up after the save.");
            view.Pager.FinishAll();
            view.CloseEndingButton.onClick.Invoke();
            Assert.That(story.ActiveCampaignEntry.CommandHub.FinaleHub.EvaluateNextStage(),
                Is.EqualTo(ReturnFinaleStage.Completed));
        }

        private static void AssertReading(M16AfternoonWalk town, M16EpilogueView view, string text)
        {
            Assert.That(CanvasOf(view).enabled, Is.True);
            Assert.That(town.IsWalking, Is.False, "The town holds still while you read.");
            Assert.That(Flat(view.Body.text), Does.Contain(text));
            view.Pager.FinishAll();
        }

        private static void WalkOn(M16AfternoonWalk town, M16EpilogueView view)
        {
            view.Pager.FinishAll();
            Assert.That(view.VisitQiQueButton.gameObject.activeSelf, Is.False, "Places are walked to, not picked.");
            view.VisitWorkshopButton.onClick.Invoke();
            Assert.That(town.IsWalking, Is.True);
            Assert.That(CanvasOf(view).enabled, Is.False, "The panel is put away.");
        }

        private static void Arrive(M16AfternoonWalk town, string spot)
        {
            Assert.That(town.Walk.PlaceAtSpot(spot), Is.True, spot + " can be stood at.");
            Assert.That(town.Walk.SpotInReach, Is.EqualTo(spot));
            Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
        }

        private static M16EpilogueView View(M06MineCampSceneHost story) =>
            story.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM16Host?.ActiveView;

        private static Canvas CanvasOf(M16EpilogueView view) =>
            view.Panel.GetComponentInParent<Canvas>(true);

        private static string Flat(string text) => text.Replace("\n", "");
    }
}
