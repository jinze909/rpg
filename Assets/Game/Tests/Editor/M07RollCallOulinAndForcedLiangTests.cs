using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M07RollCallOulinAndForcedLiangTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        private static Dictionary<string, int> SeedVerifiedM06()
        {
            var values = new Dictionary<string, int>();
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
                    M06RescuePlan.OfficialHandover, true, M06LetterDeliveryOutcome.DeliveredWithPending, true),
                read, write), Is.True);
            return values;
        }

        private static void AdvanceToDockRollCall(M07ExtractionNightView view)
        {
            view.ExecutePlanButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            view.ArrestRusButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
        }

        private static Button LiangButton(M07ExtractionNightView view, M07LiangChoice liang) =>
            liang == M07LiangChoice.StayOnIsland ? view.LiangStayButton :
            liang == M07LiangChoice.PersuadedToLeave ? view.LiangPersuadeButton :
            view.LiangForceButton;

        private static string PageText(M07ExtractionNightView view, string language)
        {
            RpgUiLocalization.SetLanguage(language);
            return view.Body.text;
        }

        private static bool HasCjk(string text) => text.Any(c =>
            (c >= '\u3000' && c <= '\u303F') || (c >= '\u4E00' && c <= '\u9FFF') ||
            (c >= '\uFF00' && c <= '\uFFEF'));

        [Test]
        public void DockRollCallIncludesOulinAndForcedBoardingPlaysShenLiObjectionBeforeCastOff()
        {
            string language = RpgUiLocalization.Language;
            try
            {
                foreach (M07LiangChoice choice in new[]
                {
                    M07LiangChoice.StayOnIsland,
                    M07LiangChoice.PersuadedToLeave,
                    M07LiangChoice.ForcedToBoard
                })
                {
                    var root = new GameObject("M07 roll call Oulin and Liang " + choice);
                    Dictionary<string, int> values = SeedVerifiedM06();
                    Func<string, int> read = Reader(values);
                    Action<string, int> write = (k, v) => values[k] = v;
                    M07ExtractionNightHost host = null;
                    try
                    {
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        host = new M07ExtractionNightHost(root.transform, () => true, () => true, read, write);
                        Assert.That(host.TryOpen(), Is.True);
                        M07ExtractionNightView view = host.ActiveView;
                        AdvanceToDockRollCall(view);

                        string rollCallZh = PageText(view, RpgUiLocalization.Chinese);
                        Assert.That(rollCallZh, Does.Contain("沈砾：“欧林。”"));
                        Assert.That(rollCallZh, Does.Contain("欧林：“在。别搜身。”"));
                        string rollCallEn = PageText(view, RpgUiLocalization.English);
                        Assert.That(rollCallEn, Does.Contain("Shen Li: \"Oulin.\""));
                        Assert.That(rollCallEn, Does.Contain("Oulin: \"Here. Don't search me.\""));
                        Assert.That(HasCjk(rollCallEn), Is.False);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        LiangButton(view, choice).onClick.Invoke();
                        if (choice == M07LiangChoice.ForcedToBoard)
                        {
                            Assert.That(view.IsLiangForceConfrontationVisible, Is.True);
                            string confrontationZh = PageText(view, RpgUiLocalization.Chinese);
                            Assert.That(confrontationZh, Does.Contain("沈砾：“他答了‘在’，走不走由他自己定。”"));
                            string confrontationEn = PageText(view, RpgUiLocalization.English);
                            Assert.That(confrontationEn, Does.Contain(
                                "Shen Li: \"He answered 'Here.' Whether he goes is his decision.\""));

                            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                            view.LiangForcePersistButton.onClick.Invoke();
                            Assert.That(view.IsLiangForceResultVisible, Is.True);
                            string resultZh = PageText(view, RpgUiLocalization.Chinese);
                            Assert.That(resultZh, Does.Contain("沈砾在他的名字旁写下“本人不愿，被强带”"));
                            string resultEn = PageText(view, RpgUiLocalization.English);
                            Assert.That(resultEn, Does.Contain("Unwilling, taken aboard by force"));

                            view.LayoutForViewportAspect(320f / 800f);
                            var advanceCaption = view.AdvanceButton.GetComponentInChildren<Text>(true);
                            var continuationRect = (RectTransform)view.AdvanceButton.transform;
                            Vector2 continuationBounds = continuationRect.rect.size;
                            Vector2 continuationPosition = continuationRect.anchoredPosition;
                            Assert.That(continuationBounds.y, Is.EqualTo(72f).Within(0.1f),
                                "The caption change may not shrink the existing consequence hit target.");
                            Assert.That(advanceCaption.text, Is.EqualTo("Continue roll call"));
                            Assert.That(advanceCaption.fontSize, Is.EqualTo(36));
                            Assert.That(advanceCaption.resizeTextMaxSize, Is.EqualTo(36));
                            Assert.That(advanceCaption.preferredWidth,
                                Is.LessThanOrEqualTo(advanceCaption.rectTransform.rect.width));
                            Assert.That(advanceCaption.preferredHeight,
                                Is.LessThanOrEqualTo(advanceCaption.rectTransform.rect.height));
                            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                            Assert.That(advanceCaption.text, Is.EqualTo("继续点名"));
                            Assert.That(continuationRect.rect.size, Is.EqualTo(continuationBounds));
                            Assert.That(continuationRect.anchoredPosition, Is.EqualTo(continuationPosition));
                            Assert.That(advanceCaption.fontSize, Is.EqualTo(36));
                            Assert.That(advanceCaption.preferredWidth,
                                Is.LessThanOrEqualTo(advanceCaption.rectTransform.rect.width));
                            Assert.That(advanceCaption.preferredHeight,
                                Is.LessThanOrEqualTo(advanceCaption.rectTransform.rect.height));
                            view.LayoutForViewportAspect(16f / 9f);
                            Assert.That(advanceCaption.fontSize, Is.EqualTo(15),
                                "The portrait-only readability fix must not change the legacy landscape.");
                            view.AdvanceButton.onClick.Invoke();
                            view.LayoutForViewportAspect(320f / 800f);
                            Assert.That(advanceCaption.fontSize, Is.EqualTo(28),
                                "The enlargement must not persist after leaving Liang's consequence.");
                        }
                        Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
                        Assert.That(view.Session.VoyagePage, Is.EqualTo(M07ReturnVoyagePage.CastOff));

                        string castOffZh = PageText(view, RpgUiLocalization.Chinese);
                        string castOffEn = PageText(view, RpgUiLocalization.English);
                        Assert.That(HasCjk(castOffEn), Is.False);
                        Assert.That(view.Session.DockCapacity.IsKnown, Is.True);
                        Assert.That(view.Session.DockCapacity.BerthShortfall, Is.Zero);
                        Assert.That(view.Session.HasVerifiedNextBoatWaiters, Is.False,
                            "The confirmed plan has 8 returnees and 10 ready berths.");
                        Assert.That(castOffZh, Does.Not.Contain("下一班我来接"));
                        Assert.That(castOffEn, Does.Not.Contain("I'll come back for you on the next run."));

                        if (choice == M07LiangChoice.ForcedToBoard)
                        {
                            Assert.That(castOffZh, Does.Not.Contain("他答了‘在’，走不走由他自己定"));
                            Assert.That(castOffZh, Does.Not.Contain("本人不愿，被强带"));
                            Assert.That(castOffEn, Does.Not.Contain("Whether he goes is his decision."));
                            Assert.That(castOffEn, Does.Not.Contain("Unwilling, taken aboard by force"));
                        }
                        else
                        {
                            Assert.That(castOffZh, Does.Not.Contain("他答了‘在’，走不走由他自己定"));
                            Assert.That(castOffZh, Does.Not.Contain("本人不愿，被强带"));
                            Assert.That(castOffEn, Does.Not.Contain("Unwilling, taken aboard by force"));
                        }
                    }
                    finally
                    {
                        host?.Dispose();
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
            }
        }
    }
}
