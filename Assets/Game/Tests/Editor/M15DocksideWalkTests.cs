using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Coming ashore in M15 is a walk along the Linchao quay to the stele
    /// (M15DocksideWalk): what was seen there is not told again at the roll
    /// call, what was not seen still is, and nothing is saved.
    /// </summary>
    public sealed class M15DocksideWalkTests
    {
        private const string Woman = "一个妇人站在跳板底下";
        private const string Carpenter = "一个木匠，一个铁匠";
        private const string Ledger = "安置账旁边，有人在念数";
        private const string Registration = "登记桌前，核验过的人";
        private const string NobodyWon = "没有人在码头上宣布谁赢了";

        [Test]
        public void WhatYouSawOnTheQuayIsNotToldAgainAtTheStele()
        {
            Ashore(story =>
            {
                M15DocksideWalk quay = story.ActiveDocksideWalk;
                foreach (var (spot, text) in new[]
                {
                    (M15DocksideWalk.FamilySpot, Woman), (M15DocksideWalk.GroundSpot, Carpenter),
                    (M15DocksideWalk.LedgerSpot, Ledger), (M15DocksideWalk.RegistrationSpot, Registration),
                })
                {
                    Arrive(quay, spot);
                    RpgStoryChoiceCardView card = quay.ActiveCard;
                    Assert.That(card, Is.Not.Null, spot);
                    Assert.That(quay.IsWalking, Is.False, "The town holds still while you look.");
                    Assert.That(Flat(card.Body.text), Does.Contain(text));
                    RpgFrameCapture.CaptureStoryCanvas(card.Canvas, "m15-dockside-" + spot);
                    for (int page = 0; page < 6 && quay.ActiveCard != null; page++)
                        quay.ActiveCard.Choice(0).onClick.Invoke();
                    Assert.That(quay.IsWalking, Is.True, "You walk on.");
                    Assert.That(quay.Walk.HasSpot(spot), Is.False, "Each is seen once.");
                }
                RpgFrameCapture.CaptureStoryCanvas(quay.Walk.GetComponentInChildren<Canvas>(), "m15-dockside-walk");

                string told = ReachStele(story);
                Assert.That(told, Does.StartWith(NobodyWon));
                foreach (string seen in new[] { Woman, Carpenter, Ledger, Registration, "白天的临潮港" })
                    Assert.That(told, Does.Not.Contain(seen));
                Assert.That(told, Does.Contain("谁来念，你想了很久。"));
            });
        }

        [Test]
        public void WalkingStraightToTheSteleMissesNothing()
        {
            Ashore(story =>
            {
                string told = ReachStele(story);
                int last = -1;
                foreach (string line in new[]
                    { "白天的临潮港", Woman, Carpenter, Ledger, Registration, NobodyWon })
                {
                    int at = told.IndexOf(line, StringComparison.Ordinal);
                    Assert.That(at, Is.GreaterThan(last), line + " in script order");
                    last = at;
                }
            });
        }

        [Test]
        public void PausingOnTheQuayKeepsTheWalk()
        {
            Ashore(story =>
            {
                Assert.That(story.OpenPause(), Is.True);
                story.Tick(0.016f);
                Assert.That(story.ActiveDocksideWalk?.IsWalking, Is.True);
            });
        }

        [Test]
        public void TheQuayAndTheRollCallShareOneText()
        {
            foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
            {
                string[] body = RpgUiLocalization.Get("m15.final_roll_call.harbor.body", language).Split('\n');
                string[] dockside = RpgUiLocalization.Get("m15.final_roll_call.harbor.dockside", language).Split('\n');
                Assert.That(RpgUiLocalization.Get("m15.dockside.family", language), Is.EqualTo(body[1]));
                Assert.That(RpgUiLocalization.Get("m15.dockside.registration", language), Is.EqualTo(body[2]));
                Assert.That(RpgUiLocalization.Get("m15.dockside.craftsmen", language), Is.EqualTo(dockside[0]));
                Assert.That(RpgUiLocalization.Get("m15.dockside.medic", language), Is.EqualTo(dockside[1]));
                Assert.That(RpgUiLocalization.Get("m15.dockside.ledger", language), Is.EqualTo(dockside[2]));
            }
        }

        // Come ashore over the town behind the card, as the player does.
        private static void Ashore(Action<M06MineCampSceneHost> play)
        {
            var root = new GameObject("M15 dockside walk");
            Dictionary<string, int> facts = ReturnFinaleFlowHostTests.SeedThroughM14();
            string previous = RpgUiLocalization.Language;
            M06MineCampSceneHost story = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform, ReturnStoryResumePoint.CampaignEntry,
                    ReturnFinaleFlowHostTests.Reader(facts), (key, value) => facts[key] = value, () => { },
                    out story), Is.True);
                var before = new Dictionary<string, int>(facts);
                story.Tick(0.016f);
                ReturnFinaleFlowHostTests.ComeAshoreWithoutAsking(story);
                Assert.That(story.ActiveDocksideWalk?.IsWalking, Is.True);
                story.Tick(0.016f);
                Assert.That(story.ActiveDocksideWalk?.IsWalking, Is.True, "The story waits for the walk.");
                play(story);
                Assert.That(facts, Is.EquivalentTo(before), "Walking and looking save nothing.");
            }
            finally
            {
                story?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static string ReachStele(M06MineCampSceneHost story)
        {
            Arrive(story.ActiveDocksideWalk, M15DocksideWalk.SteleSpot);
            Assert.That(story.ActiveDocksideWalk, Is.Null);
            M15FinalRollCallView view = story.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM15Host?.ActiveView;
            Assert.That(view, Is.Not.Null, "The stele opens the roll call.");
            story.Tick(0.016f);
            Assert.That(story.ActiveFinaleBackdrop.Place, Is.EqualTo(ReturnFinalePlace.SteleFestival));
            return Flat(view.Pager.FullText);
        }

        private static void Arrive(M15DocksideWalk quay, string spot)
        {
            Assert.That(quay.Walk.PlaceAtSpot(spot), Is.True, spot + " can be stood at.");
            Assert.That(quay.Walk.SpotInReach, Is.EqualTo(spot));
            Assert.That(quay.Walk.TryArriveAtSpot(), Is.True);
        }

        private static string Flat(string text) => text.Replace("\n", "");
    }
}
