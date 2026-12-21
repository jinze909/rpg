using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_ST06 二·门槛那封信: at the welcome supper Xiaoman says
    /// "门槛那封信，是我写的。" after swapping the wine for tea, only when Tao
    /// Ji herself received that letter in M06. Otherwise the line is left out.
    /// </summary>
    public sealed class ST06DoorstepLetterTests
    {
        private static string SupperText(Func<bool> readTheLetter)
        {
            var root = new GameObject("ST06 doorstep letter");
            var values = new Dictionary<string, int>();
            ST06TaoJiHomecomingViewTests.SeedM07TaoJiRescued(values);
            Func<string, int> read = key => values.TryGetValue(key, out int value) ? value : 0;
            ST06TaoJiHomecomingView view = null;
            try
            {
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new ST06TaoJiHomecomingView(root.transform, session, _ => { }, readTheLetter);
                view.CoverUpButton.onClick.Invoke();
                view.RemediateCoverUpButton.onClick.Invoke();
                view.HoldWelcomeDinnerButton.onClick.Invoke();
                return view.Body.text;
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static string Copy(string key) => RpgUiLocalization.Get(key);

        [Test]
        public void XiaomanOwnsUpToTheLetterOnlyWhenTaoJiReadIt()
        {
            string body = Copy("st06.taoji_homecoming.supper.body");
            string letter = Copy("st06.taoji_homecoming.supper.doorstep_letter");
            string rollName = Copy("st06.taoji_homecoming.supper.roll_name");

            Assert.That(SupperText(() => true), Is.EqualTo(body + letter + rollName),
                "After the tea, before her father calls her name.");
            Assert.That(SupperText(() => false), Is.EqualTo(body + rollName));
            Assert.That(SupperText(null), Is.EqualTo(body + rollName),
                "Without the M06 reading nothing is assumed.");
        }

        [Test]
        public void HostReadsTheActualVoyageLetterBeforeXiaomanOwnsUp()
        {
            foreach (string locale in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
            {
                AssertSupperFromSavedVoyage(true, locale);
                AssertSupperFromSavedVoyage(false, locale);
            }
        }

        private static void AssertSupperFromSavedVoyage(bool carried, string locale)
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = key => values.TryGetValue(key, out int value) ? value : 0;
            Action<string, int> write = (key, value) => values[key] = value;
            M06FamilyLetterDeliveryFactsTests.SeedArrival(values,
                carried ? M05LetterDecision.TakePacket : M05LetterDecision.LeaveForNextBoat);
            if (carried)
            {
                Assert.That(M06FamilyLetterDeliveryFacts.TryRecord(
                    M06FamilyLetterRecipient.TaoJi, read, write), Is.True);
                Assert.That(M06FamilyLetterDeliveryFacts.TryRecord(
                    M06FamilyLetterRecipient.LedgerMiner, read, write), Is.True);
                Assert.That(M06FamilyLetterDeliveryFacts.TryRecord(
                    M06FamilyLetterRecipient.PendingMiner, read, write), Is.True);
            }
            Assert.That(M06RescuePlanFacts.TryRecord(new M06ReunionRecord(
                M06RescuePlan.OfficialHandover, true, carried
                    ? M06LetterDeliveryOutcome.DeliveredWithPending : M06LetterDeliveryOutcome.NotCarried,
                true), read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecord(new M07ExtractionRecord(
                M07ExecutedRoute.OfficialHandover, M07PumpShutdownState.KeptRunning,
                M07RouteCostFlags.HarborSupplyDebt, boardedFirstBatchCount: 300,
                lowerLevelEvacuatedCount: 0, M07RusFate.Arrested, M07LedgerState.Preserved,
                M07LiangChoice.StayOnIsland, M07YidaChoice.HandToInspector, taoJiRescued: true),
                read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.True);
            var before = new Dictionary<string, int>(values);
            var root = new GameObject("ST06 real M06 letter and supper");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(locale);
                using (var host = new ST06TaoJiHomecomingHost(root.transform, () => true, read, write))
                {
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    // Follow the normal UI ordering: dialogue gates the choices.
                    foreach (Button choice in new[] { view.CoverUpButton, view.RemediateCoverUpButton,
                        view.HoldWelcomeDinnerButton })
                    {
                        view.Pager.FinishAll();
                        view.Pager.RevealPage();
                        ClickAvailable(choice);
                    }
                    const int width = 320;
                    const int height = 568;
                    view.LayoutForViewportAspect((float)width / height);
                    var pager = view.Pager;
                    string body = Copy("st06.taoji_homecoming.supper.body");
                    string letter = Copy("st06.taoji_homecoming.supper.doorstep_letter");
                    string roll = Copy("st06.taoji_homecoming.supper.roll_name");
                    Assert.That(pager.FullText, Is.EqualTo(body + (carried ? letter : "") + roll));
                    var canvas = view.Body.GetComponentInParent<Canvas>();
                    string variant = carried ? "read" : "not-carried";
                    string language = locale == RpgUiLocalization.Chinese ? "zh" : "en";
                    for (int i = 0, count = pager.PageCount; i < count; i++)
                    {
                        pager.RevealPage();
                        Assert.That(pager.PageIndex, Is.EqualTo(i));
                        Canvas.ForceUpdateCanvases();
                        var page = pager.PageText;
                        Assert.That(page.preferredHeight, Is.LessThanOrEqualTo(page.rectTransform.rect.height + 1f));
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                            $"st06-doorstep-letter-{variant}-{language}-320x568-p{i + 1}", width, height);
                        if (!pager.HasMorePages)
                            break;
                        // EditMode deliberately leaves Selectable interactable for tests.
                        // The actual mouse/touch gate is the pager-owned CanvasGroup.
                        var leave = view.SettleButton.GetComponent<CanvasGroup>();
                        Assert.That(leave, Is.Not.Null);
                        Assert.That(leave.alpha, Is.Zero, "An unread page keeps Leave hidden.");
                        Assert.That(leave.blocksRaycasts, Is.False,
                            "A real pointer must not reach Leave while a supper page remains.");
                        ClickAvailable(pager.NextButton);
                    }
                    var finalLeave = view.SettleButton.GetComponent<CanvasGroup>();
                    Assert.That(finalLeave, Is.Not.Null);
                    Assert.That(finalLeave.alpha, Is.EqualTo(1f));
                    Assert.That(finalLeave.blocksRaycasts && view.SettleButton.IsInteractable(), Is.True,
                        "Leaving becomes available after the complete supper.");
                    CollectionAssert.AreEquivalent(before, values,
                        "Reading a saved delivery at supper must not settle the story or write facts.");
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void ClickAvailable(Button button)
        {
            Assert.That(button.IsActive(), Is.True);
            Assert.That(button.IsInteractable(), Is.True);
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            Assert.That(ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler),
                Is.True, "Expected an enabled pointer handler.");
        }

        [Test]
        public void TheSupperKeepsTheScriptsOrderInBothLanguages()
        {
            string zh = RpgUiLocalization.Get("st06.taoji_homecoming.supper.body", RpgUiLocalization.Chinese);
            Assert.That(zh, Does.EndWith("小满起身，给她换了一杯茶。"));
            Assert.That(RpgUiLocalization.Get("st06.taoji_homecoming.supper.doorstep_letter",
                    RpgUiLocalization.Chinese),
                Is.EqualTo("\n小满（坐回去，没看她）：“门槛那封信，是我写的。”"));
            Assert.That(RpgUiLocalization.Get("st06.taoji_homecoming.supper.roll_name",
                    RpgUiLocalization.Chinese),
                Does.StartWith("\n父亲清了清嗓子").And.EndWith("我一直想这么叫你一次。”"));
            Assert.That(RpgUiLocalization.Get("st06.taoji_homecoming.supper.doorstep_letter",
                    RpgUiLocalization.English),
                Does.Contain("The letter about the doorstep. I wrote it."));
        }
    }
}
