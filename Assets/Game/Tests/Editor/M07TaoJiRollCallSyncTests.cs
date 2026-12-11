using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M07TaoJiRollCallSyncTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedVerifiedM06(Dictionary<string, int> values)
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
                    M06RescuePlan.OfficialHandover, true,
                    M06LetterDeliveryOutcome.DeliveredWithPending, true),
                read, write), Is.True);
        }

        private static void AdvanceToDockRollCall(M07ExtractionNightView view)
        {
            view.ExecutePlanButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            view.ArrestRusButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
        }

        // After the roll call the view stays open for the voyage home; its
        // rudder page follows the saved Tao Ji answer, and closing the
        // roster marks the voyage (1 without her, 2 with her at the rudder).
        private static void SailHome(M07ExtractionNightHost host, M07ExtractionNightView view,
            bool taoJiAboard, Func<string, int> read)
        {
            Assert.That(host.ActiveView, Is.SameAs(view));
            Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Session.VoyagePage, Is.EqualTo(M07ReturnVoyagePage.RudderTenon));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            Assert.That(view.Body.text.Contains("家里缺个会修东西的人"), Is.EqualTo(taoJiAboard));
            Assert.That(view.Body.text.Contains("陶霁"), Is.EqualTo(taoJiAboard));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            Assert.That(view.Body.text.Contains("Tao Ji"), Is.EqualTo(taoJiAboard));
            view.AdvanceButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            Assert.That(host.ActiveView, Is.Null);
            Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.EqualTo(taoJiAboard
                ? (int)M07ReturnVoyageOutcome.PlayedWithTaoJiAtRudder
                : (int)M07ReturnVoyageOutcome.PlayedWithoutTaoJi));
        }

        [Test]
        public void DockRollCallSuppressesTaoJiAnswerAndLocksST06WhenScenePredicateIsFalseInBothLanguages()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M07TaoJiAbsentRollCallRoot");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            M07ExtractionNightHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                host = new M07ExtractionNightHost(
                    root.transform, () => true, () => false, read, write);
                Assert.That(host.TryOpen(), Is.True);
                M07ExtractionNightView view = host.ActiveView;
                Assert.That(view, Is.Not.Null);

                AdvanceToDockRollCall(view);
                Assert.That(view.Body.text, Does.Not.Contain("陶霁：“在。”"));
                Assert.That(view.Body.text, Does.Contain("码头上没人应声"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.Body.text, Does.Not.Contain("Tao Ji: \"Here.\""));
                Assert.That(view.Body.text, Does.Contain("No one answers on the pier"));

                view.LiangStayButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.HasValue && !saved.Value.TaoJiRescued, Is.True);
                Assert.That(read(M07ExtractionFacts.TaoJiRescuedKey), Is.Zero);
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out _), Is.False);
                SailHome(host, view, taoJiAboard: false, read);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        [Test]
        public void DockRollCallShowsTaoJiAnswerAndUnlocksST06WhenScenePredicateIsTrueInBothLanguages()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M07TaoJiPresentRollCallRoot");
            var values = new Dictionary<string, int>();
            SeedVerifiedM06(values);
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
                Assert.That(view, Is.Not.Null);

                AdvanceToDockRollCall(view);
                Assert.That(view.Body.text, Does.Contain("陶霁：“在。”"));
                Assert.That(view.Body.text, Does.Not.Contain("码头上没人应声"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.Body.text, Does.Contain("Tao Ji: \"Here.\""));
                Assert.That(view.Body.text, Does.Not.Contain("No one answers on the pier"));

                view.LiangStayButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.HasValue && saved.Value.TaoJiRescued, Is.True);
                Assert.That(read(M07ExtractionFacts.TaoJiRescuedKey), Is.EqualTo(1));
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out _), Is.False,
                    "ST-06 waits for the voyage home to close with Tao Ji at the rudder.");
                SailHome(host, view, taoJiAboard: true, read);
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out ST06TaoJiHomecomingSession st06), Is.True);
                Assert.That(st06, Is.Not.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }
    }
}
