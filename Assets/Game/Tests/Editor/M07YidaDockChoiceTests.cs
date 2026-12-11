using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M07YidaDockChoiceTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedVerifiedM06(Dictionary<string, int> values, M06RescuePlan plan)
        {
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant,
                "Confirmed hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, 10, true, true), read, write), Is.True);
            Assert.That(M05LettersFacts.TryRecord(
                M05LetterDecision.TakePacket, read, write), Is.True);
            foreach (M06FamilyLetterRecipient recipient in new[]
            {
                M06FamilyLetterRecipient.TaoJi,
                M06FamilyLetterRecipient.LedgerMiner,
                M06FamilyLetterRecipient.PendingMiner
            })
            {
                Assert.That(M06FamilyLetterDeliveryFacts.TryRecord(recipient, read, write), Is.True);
            }
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    plan, true,
                    M06LetterDeliveryOutcome.DeliveredWithPending, true),
                read, write), Is.True);
        }

        private static void AdvanceToDockRollCall(M07ExtractionNightView view, bool pivotFallback = false)
        {
            if (pivotFallback)
                view.PivotFallbackButton.onClick.Invoke();
            else
                view.ExecutePlanButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            view.ArrestRusButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
        }

        [Test]
        public void OfficialHandoverAllowsCyclingAllThreeYidaChoicesAndPersistsSelection()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M07 yida official handover");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M07ExtractionNightHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                host = new M07ExtractionNightHost(
                    root.transform, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);

                M07ExtractionNightView view = host.ActiveView;
                AdvanceToDockRollCall(view);
                Text yidaLabel = view.YidaChoiceButton.GetComponentInChildren<Text>(true);

                Assert.That(view.CanHandYidaToInspector, Is.True);
                Assert.That(view.YidaChoiceButton.gameObject.activeSelf, Is.True);
                Assert.That(view.YidaChoiceButton.interactable, Is.True);
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.HandToInspector));
                Assert.That(yidaLabel.text, Does.Contain("交镜湾监察方"));

                view.YidaChoiceButton.onClick.Invoke();
                Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.LeaveBehind));
                Assert.That(yidaLabel.text, Does.Contain("不带他走"));

                view.YidaChoiceButton.onClick.Invoke();
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong));
                Assert.That(yidaLabel.text, Does.Contain("带他上船"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(yidaLabel.text, Does.Contain("Take aboard"));

                view.YidaChoiceButton.onClick.Invoke();
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.HandToInspector));
                Assert.That(yidaLabel.text, Does.Contain("Hand to inspectors"));

                view.YidaChoiceButton.onClick.Invoke();
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.LeaveBehind));
                Assert.That(yidaLabel.text, Does.Contain("Leave behind"));

                view.LiangStayButton.onClick.Invoke();
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.YidaChoice, Is.EqualTo(M07YidaChoice.LeaveBehind));
                Assert.That(read(M07ExtractionFacts.YidaChoiceKey), Is.EqualTo((int)M07YidaChoice.LeaveBehind));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NonInspectorRouteOmitsInspectorHandoverAndCyclesBetweenTakeAlongAndLeaveBehind()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M07 yida non inspector");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.MinerShutdown);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M07ExtractionNightHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                host = new M07ExtractionNightHost(
                    root.transform, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);

                M07ExtractionNightView view = host.ActiveView;
                AdvanceToDockRollCall(view);
                Text yidaLabel = view.YidaChoiceButton.GetComponentInChildren<Text>(true);

                Assert.That(view.CanHandYidaToInspector, Is.False);
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong),
                    "Without inspectors on site, HandToInspector must fall back to TakeAlong.");
                Assert.That(yidaLabel.text, Does.Contain("带他上船"));

                view.YidaChoiceButton.onClick.Invoke();
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.LeaveBehind));

                view.YidaChoiceButton.onClick.Invoke();
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong));

                view.LiangPersuadeButton.onClick.Invoke();
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.YidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong));
                Assert.That(read(M07ExtractionFacts.YidaChoiceKey), Is.EqualTo((int)M07YidaChoice.TakeAlong));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FallbackOfficialHandoverRestoresInspectorHandoverChoice()
        {
            var root = new GameObject("M07 yida fallback handover");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values, M06RescuePlan.CargoCover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M07ExtractionNightHost host = null;
            try
            {
                host = new M07ExtractionNightHost(
                    root.transform, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);

                M07ExtractionNightView view = host.ActiveView;
                AdvanceToDockRollCall(view, pivotFallback: true);

                Assert.That(view.Session.ExecutedRoute, Is.EqualTo(M07ExecutedRoute.FallbackOfficialHandover));
                Assert.That(view.CanHandYidaToInspector, Is.True);
                Assert.That(view.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.HandToInspector));

                view.LiangStayButton.onClick.Invoke();
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.YidaChoice, Is.EqualTo(M07YidaChoice.HandToInspector));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
