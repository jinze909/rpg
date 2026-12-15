using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M07RollCallChoiceAndRosterTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        private static M07ExtractionNightSession AtDockRollCall(
            M06RescuePlan plan, int readyRescueBerths = 10,
            int receiverVesselReadyBerths = 0)
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;

            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant, "Confirmed hull", "A Yuan", 4,
                "Shallow tender", true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, readyRescueBerths, true, true,
                    receiverVesselReadyBerths), read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(plan, true, M06LetterDeliveryOutcome.NotCarried, true),
                read, write), Is.True);

            Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(
                read, out M07ExtractionNightSession session), Is.True);
            session.ExecuteRoute(blockedInField: false, boardedFirstBatchCount: 4);
            session.AdvanceTunnelOpening();
            session.ResolveRusConfrontation(M07RusFate.Fled, M07LedgerState.Preserved);
            session.AdvanceReturnLettersCheck();
            Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
            return session;
        }

        private static M07ExtractionNightView OpenView(
            Transform parent, M06RescuePlan plan, bool taoJiAtGangway,
            M07YidaChoice defaultYidaChoice = M07YidaChoice.HandToInspector,
            int readyRescueBerths = 10, int receiverVesselReadyBerths = 0)
        {
            return new M07ExtractionNightView(
                parent, AtDockRollCall(plan, readyRescueBerths, receiverVesselReadyBerths),
                (liang, yida) => { },
                defaultYidaChoice: defaultYidaChoice,
                taoJiRescuedInScene: () => taoJiAtGangway);
        }

        [Test]
        public void RollCallNamesOulinAndSeventyTwoButCallsTaoJiOnlyWhenSheReachesTheGangway()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M07 roll-call roster regression");
            try
            {
                foreach (string language in new[]
                {
                    RpgUiLocalization.English,
                    RpgUiLocalization.Chinese
                })
                {
                    RpgUiLocalization.SetLanguage(language);
                    bool chinese = language == RpgUiLocalization.Chinese;
                    M07ExtractionNightView absent = OpenView(
                        root.transform, M06RescuePlan.CargoCover, taoJiAtGangway: false);
                    try
                    {
                        string text = absent.Body.text;
                        StringAssert.Contains(chinese ? "欧林" : "Oulin", text);
                        StringAssert.Contains(chinese ? "七十二" : "Seventy-two", text);
                        StringAssert.DoesNotContain(chinese ? "沈砾：“陶霁。”" : "Shen Li: \"Tao Ji.\"", text);
                        StringAssert.DoesNotContain(chinese ? "陶霁：“在。”" : "Tao Ji: \"Here.\"", text);
                    }
                    finally { absent.Dispose(); }

                    M07ExtractionNightView present = OpenView(
                        root.transform, M06RescuePlan.CargoCover, taoJiAtGangway: true);
                    try
                    {
                        string text = present.Body.text;
                        StringAssert.Contains(chinese ? "沈砾：“陶霁。”" : "Shen Li: \"Tao Ji.\"", text);
                        StringAssert.Contains(chinese ? "陶霁：“在。”" : "Tao Ji: \"Here.\"", text);
                    }
                    finally { present.Dispose(); }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ForcedLiangChoiceShowsShenLiObjectionAndResultInBothLanguages()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M07 forced Liang confrontation regression");
            try
            {
                foreach (string language in new[]
                {
                    RpgUiLocalization.English,
                    RpgUiLocalization.Chinese
                })
                {
                    RpgUiLocalization.SetLanguage(language);
                    bool chinese = language == RpgUiLocalization.Chinese;
                    var session = AtDockRollCall(M06RescuePlan.CargoCover);
                    int submissions = 0;
                    M07LiangChoice? submittedChoice = null;
                    M07ExtractionNightView view = null;
                    try
                    {
                        view = new M07ExtractionNightView(root.transform, session,
                            (liang, yida) =>
                            {
                                submissions++;
                                submittedChoice = liang;
                            },
                            taoJiRescuedInScene: () => false);

                        view.LiangForceButton.onClick.Invoke();
                        Assert.That(view.IsLiangForceConfrontationVisible, Is.True);
                        StringAssert.Contains(chinese
                            ? "沈砾一步跨过来，站到梁伯那边拦住你"
                            : "Shen Li steps across and blocks your way beside him",
                            view.Body.text);
                        StringAssert.Contains(chinese
                            ? "他答了‘在’，走不走由他自己定"
                            : "He answered 'Here.' Whether he goes is his decision",
                            view.Body.text);
                        Assert.That(submissions, Is.Zero);

                        view.LiangForceBackDownButton.onClick.Invoke();
                        Assert.That(view.IsLiangForceConfrontationVisible, Is.False);
                        Assert.That(submissions, Is.Zero);

                        view.LiangForceButton.onClick.Invoke();
                        view.LiangForcePersistButton.onClick.Invoke();
                        Assert.That(view.IsLiangForceResultVisible, Is.True);
                        StringAssert.Contains(chinese
                            ? "船工把梁伯架上了船"
                            : "The crew haul Uncle Liang aboard",
                            view.Body.text);
                        StringAssert.Contains(chinese
                            ? "本人不愿，被强带"
                            : "Unwilling, taken aboard by force",
                            view.Body.text);
                        StringAssert.Contains(chinese
                            ? "她不会原谅这一次"
                            : "She will not forgive this",
                            view.Body.text);
                        Assert.That(submissions, Is.Zero);

                        view.AdvanceButton.onClick.Invoke();
                        Assert.That(submissions, Is.EqualTo(1));
                        Assert.That(submittedChoice, Is.EqualTo(M07LiangChoice.ForcedToBoard));
                    }
                    finally { view?.Dispose(); }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void YidaChoiceCyclesOnlyThroughOptionsSupportedByTheExecutedRoute()
        {
            var root = new GameObject("M07 Yida choice regression");
            M07ExtractionNightView official = null;
            M07ExtractionNightView cargo = null;
            try
            {
                official = OpenView(root.transform, M06RescuePlan.OfficialHandover,
                    taoJiAtGangway: false, defaultYidaChoice: M07YidaChoice.TakeAlong);
                Assert.That(official.CanHandYidaToInspector, Is.True);
                Assert.That(official.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong));
                official.YidaChoiceButton.onClick.Invoke();
                Assert.That(official.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.HandToInspector));
                official.YidaChoiceButton.onClick.Invoke();
                Assert.That(official.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.LeaveBehind));
                official.YidaChoiceButton.onClick.Invoke();
                Assert.That(official.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong));

                cargo = OpenView(root.transform, M06RescuePlan.CargoCover,
                    taoJiAtGangway: false, defaultYidaChoice: M07YidaChoice.HandToInspector);
                Assert.That(cargo.CanHandYidaToInspector, Is.False);
                Assert.That(cargo.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong),
                    "A non-inspector route must not retain an unavailable handover choice.");
                cargo.YidaChoiceButton.onClick.Invoke();
                Assert.That(cargo.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.LeaveBehind));
                cargo.YidaChoiceButton.onClick.Invoke();
                Assert.That(cargo.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong));
            }
            finally
            {
                official?.Dispose();
                cargo?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
        [Test]
        public void FullyReservedDockDisablesAdditionalYidaAndLiangBoarding()
        {
            var root = new GameObject("M07 full dock capacity gate");
            M07ExtractionNightView view = null;
            try
            {
                view = OpenView(root.transform, M06RescuePlan.CargoCover,
                    taoJiAtGangway: false, readyRescueBerths: 8);

                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.LeaveBehind));
                Assert.That(view.YidaChoiceButton.interactable, Is.False);
                Assert.That(view.LiangStayButton.interactable, Is.True);
                Assert.That(view.LiangPersuadeButton.interactable, Is.False);
                Assert.That(view.LiangForceButton.interactable, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void YidaConsumesTheFirstExtraBerthBeforeLiangCanBoard()
        {
            var root = new GameObject("M07 shared extra berth allocation");
            M07ExtractionNightView view = null;
            try
            {
                view = OpenView(root.transform, M06RescuePlan.CargoCover,
                    taoJiAtGangway: false,
                    defaultYidaChoice: M07YidaChoice.TakeAlong,
                    readyRescueBerths: 9);

                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong));
                Assert.That(view.YidaChoiceButton.interactable, Is.True);
                Assert.That(view.LiangPersuadeButton.interactable, Is.False);
                Assert.That(view.LiangForceButton.interactable, Is.False);

                view.YidaChoiceButton.onClick.Invoke();
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.LeaveBehind));
                Assert.That(view.LiangPersuadeButton.interactable, Is.True);
                Assert.That(view.LiangForceButton.interactable, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TwoVerifiedExtraBerthsAllowYidaAndLiangToBoardTogether()
        {
            var root = new GameObject("M07 two extra berth allocation");
            M07ExtractionNightView view = null;
            try
            {
                view = OpenView(root.transform, M06RescuePlan.CargoCover,
                    taoJiAtGangway: false,
                    defaultYidaChoice: M07YidaChoice.TakeAlong,
                    readyRescueBerths: 10);

                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong));
                Assert.That(view.LiangPersuadeButton.interactable, Is.True);
                Assert.That(view.LiangForceButton.interactable, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TaoJiVesselSelectorShowsOnlyVerifiedPlayerAndReceiverOptions()
        {
            var root = new GameObject("M07 Tao Ji vessel selector capacity");
            M07ExtractionNightView view = null;
            try
            {
                view = OpenView(root.transform, M06RescuePlan.CargoCover,
                    taoJiAtGangway: true, readyRescueBerths: 0,
                    receiverVesselReadyBerths: 3);
                Assert.That(view.TaoJiVesselButton.gameObject.activeInHierarchy, Is.True);
                Assert.That(view.SelectedTaoJiVesselAssignment,
                    Is.EqualTo(M07TaoJiVesselAssignment.ReceiverVessel));
                Assert.That(view.TaoJiVesselButton.interactable, Is.True);
                view.TaoJiVesselButton.onClick.Invoke();
                Assert.That(view.SelectedTaoJiVesselAssignment,
                    Is.EqualTo(M07TaoJiVesselAssignment.WaitingNextRun));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

    }
}
