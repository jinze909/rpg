using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M16 一·祁雀: Qi Que is at her warehouse table stamping
    /// the ledger; when the M04 black clay cup is still in your bag you can
    /// trade it in or keep it, and the walk waits on that one choice.
    /// </summary>
    public sealed class M16QiQueCupTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        [Test]
        public void SessionReadsTheCupAndWaitsForTheChoice()
        {
            foreach (int recorded in new[] { 0, 2, 3 })
            {
                var values = new Dictionary<string, int>();
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values);
                values[M04QiQueCupFacts.CupCarriedKey] = recorded;
                Assert.That(M16EpilogueSession.TryCreateFromSavedFacts(Reader(values), true,
                    M16RespectAgencyTone.NeutralMixedExperience, out M16EpilogueSession without), Is.True);
                Assert.That(without.CarriesQiQueCup, Is.False, "no cup was taken in M04 (" + recorded + ")");
                Assert.That(without.TryVisitStop(M16WalkStops.QiQueWarehouseStop), Is.True);
                Assert.That(without.QiQueCupPending, Is.False);
                Assert.That(without.TryDecideQiQueCup(M16QiQueCupChoice.TradedIn), Is.False);
                Assert.That(without.TryProceedToDesk(), Is.True);
            }

            var carried = new Dictionary<string, int>();
            M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(carried);
            carried[M04QiQueCupFacts.CupCarriedKey] = 1;
            Assert.That(M16EpilogueSession.TryCreateFromSavedFacts(Reader(carried), true,
                M16RespectAgencyTone.NeutralMixedExperience, out M16EpilogueSession session), Is.True);
            Assert.That(session.CarriesQiQueCup, Is.True);
            Assert.That(session.QiQueCupPending, Is.False, "not until you are at her table");
            Assert.That(session.TryDecideQiQueCup(M16QiQueCupChoice.KeptInBag), Is.False);
            Assert.That(session.TryVisitStop(M16WalkStops.QiQueWarehouseStop), Is.True);
            Assert.That(session.QiQueCupPending, Is.True);
            Assert.That(session.TryVisitStop(M16WalkStops.WorkshopStop), Is.False);
            Assert.That(session.TryProceedToDesk(), Is.False);
            Assert.That(session.TryDecideQiQueCup(M16QiQueCupChoice.None), Is.False);
            Assert.That(session.TryDecideQiQueCup(M16QiQueCupChoice.KeptInBag), Is.True);
            Assert.That(session.TryDecideQiQueCup(M16QiQueCupChoice.TradedIn), Is.False, "one choice");
            Assert.That(session.QiQueCupChoice, Is.EqualTo(M16QiQueCupChoice.KeptInBag));
            Assert.That(session.TryVisitStop(M16WalkStops.WorkshopStop), Is.True);
            Assert.That(session.TryProceedToDesk(), Is.True);
        }

        [Test]
        public void WithoutTheCupQiQueIsAtHerTableAndTheWalkGoesOn()
        {
            Walk(0, view =>
            {
                string zh = view.Pager.FullText.Replace("\n", "");
                StringAssert.Contains("祁雀坐在一张旧桌子后面", zh);
                StringAssert.Contains("谁也仿不出来", zh);
                Assert.That(zh.Contains("黑泥杯"), Is.False);
                Assert.That(view.ProceedToDeskButton.gameObject.activeSelf, Is.True);
                StringAssert.Contains("沈砾", view.VisitWorkshopButton.GetComponentInChildren<Text>().text);
            }, null, null, null);
        }

        [Test]
        public void WithTheCupYouTradeItInAndQiQueLetsYouPick()
        {
            Walk(1, view =>
            {
                StringAssert.Contains("黑泥杯", view.Pager.FullText);
                Assert.That(view.ProceedToDeskButton.gameObject.activeSelf, Is.False);
                Assert.That(view.VisitOulinAndWestLaneButton.gameObject.activeSelf, Is.False);
                StringAssert.Contains("桌角", view.TradeInCupButton.GetComponentInChildren<Text>().text);
                StringAssert.Contains("揣回包里", view.KeepCupButton.GetComponentInChildren<Text>().text);
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureStoryCanvas(view.Body.GetComponentInParent<Canvas>(), "m16-qi-que-cup-choice-zh");
                view.TradeInCupButton.onClick.Invoke();
            }, view =>
            {
                string zh = view.Pager.FullText.Replace("\n", "");
                StringAssert.Contains("我回来换杯子了", zh);
                StringAssert.Contains("这次你自己挑", zh);
                Assert.That(view.ProceedToDeskButton.gameObject.activeSelf, Is.True);
            }, "I've come back to trade in the cup.", "m16-qi-que-cup-traded");
        }

        [Test]
        public void WithTheCupYouCanKeepIt()
        {
            Walk(1, view => view.KeepCupButton.onClick.Invoke(), view =>
            {
                string zh = view.Pager.FullText.Replace("\n", "");
                StringAssert.Contains("丑杯子，你还想再揣一阵", zh);
                Assert.That(zh.Contains("这次你自己挑"), Is.False);
                Assert.That(view.ProceedToDeskButton.gameObject.activeSelf, Is.True);
            }, "The ugly cup can stay with you a while longer.", null);
        }

        private static void Walk(int cupRecorded, Action<M16EpilogueView> atTable,
            Action<M16EpilogueView> afterChoice, string english, string capture)
        {
            var root = new GameObject("M16 Qi Que cup");
            string language = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values);
                values[M04QiQueCupFacts.CupCarriedKey] = cupRecorded;
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                    (key, value) => values[key] = value))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    view.VisitQiQueButton.onClick.Invoke();
                    atTable(view);
                    if (afterChoice == null)
                        return;
                    afterChoice(view);
                    var canvas = view.Body.GetComponentInParent<Canvas>();
                    view.Pager.FinishAll();
                    if (capture != null)
                        RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains(english, view.Pager.FullText.Replace("\n", " "));
                    view.Pager.FinishAll();
                    if (capture != null)
                        RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-en");
                    view.ProceedToDeskButton.onClick.Invoke();
                    Assert.That(host.Session.Phase, Is.EqualTo(M16Phase.DeskLettersAndRegister));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
