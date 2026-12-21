using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    // SCENE_SCRIPT_M04 section 4 closes on A Yuan's song at the helm and on
    // the chipped cup still in your pack (only if Qi Que's cup was taken).
    public sealed class M04CastOffSongAndCupTests
    {
        private static readonly M04DepartureRecord Confirmed =
            new M04DepartureRecord(M03VoyageChoice.LuJunEscort, 4, 15, 9, false, false);

        [Test]
        public void AYuanSingsAtTheHelmOnceTheShipHasSailed()
        {
            string zh = M04CastOffCopy.Describe(Confirmed, true, true);
            string en = M04CastOffCopy.Describe(Confirmed, true, false);
            Assert.That(zh, Does.Contain("码头和石碑都看不见了。只剩阿鸢在舵边哼的那支歌，词又和昨天不一样。"));
            Assert.That(en, Does.Contain("The quay and the monument are gone. Only A Yuan's humming"));
            Assert.That(M04CastOffCopy.Describe(Confirmed, false, true), Does.Not.Contain("阿鸢"),
                "Still tied to the dock: no song yet.");
        }

        [Test]
        public void TheChippedCupIsStillThereOnlyWhenItWasTaken()
        {
            Assert.That(M04CastOffCopy.Describe(Confirmed, true, true, carryingCup: true),
                Does.EndWith("词又和昨天不一样。\n你摸了摸包里那只缺口的杯子。还在。"));
            Assert.That(M04CastOffCopy.Describe(Confirmed, true, false, carryingCup: true),
                Does.Contain("chipped cup in your pack. Still there."));
            Assert.That(M04CastOffCopy.Describe(Confirmed, true, true, carryingCup: false),
                Does.Not.Contain("杯子"));
            Assert.That(M04CastOffCopy.Describe(Confirmed, false, true, carryingCup: true),
                Does.Not.Contain("杯子"), "The cup line belongs to the sailing, not the wait.");
        }

        [Test]
        public void SailedViewReadsTheSavedCupRecord()
        {
            string savedLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                foreach (int recorded in new[] { 0, 1, 2, 3 })
                {
                    var root = new GameObject("M04 cast-off cup " + recorded);
                    M04CastOffView view = null;
                    try
                    {
                        var saved = new Dictionary<string, int>();
                        ConfirmReady(saved);
                        saved[M04DepartureFacts.SailedKey] = 1;
                        saved[M04QiQueCupFacts.CupCarriedKey] = recorded;
                        view = new M04CastOffView(root.transform,
                            key => saved.TryGetValue(key, out int v) ? v : 0,
                            (key, value) => saved[key] = value, () => { });
                        Assert.That(view.Details.text, Does.Contain("只剩阿鸢在舵边哼的那支歌"));
                        Assert.That(view.Details.text.Contains("缺口的杯子"), Is.EqualTo(recorded == 1),
                            "Only a taken cup (record 1) is still in the pack; record " + recorded);
                    }
                    finally
                    {
                        view?.Dispose();
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(savedLanguage);
            }
        }

        [Test]
        public void TakenCupIsVisibleOnTheShortSailedPageInBothLanguages()
        {
            string previous = RpgUiLocalization.Language;
            foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
            foreach (bool takeCup in new[] { true, false })
            {
                var root = new GameObject("M04 cup short portrait");
                M04CastOffView view = null;
                try
                {
                    RpgUiLocalization.SetLanguage(language);
                    var saved = new Dictionary<string, int>();
                    ConfirmReady(saved);
                    var farewell = new M04QiQueCupEncounter(qiQuePresent: true, debtKnown: false);
                    farewell.Begin();
                    farewell.ExamineGift();
                    if (takeCup)
                        farewell.Choose(M04QiQueCupReply.TeaseUglyCup);
                    else
                        farewell.DeclineGift();
                    farewell.Finish();
                    Assert.That(M04QiQueCupFacts.TryRecord(farewell,
                        key => saved.TryGetValue(key, out int value) ? value : 0,
                        (key, value) => saved[key] = value), Is.True);
                    Assert.That(saved[M04QiQueCupFacts.CupCarriedKey], Is.EqualTo(takeCup ? 1 : 3));
                    saved[M04DepartureFacts.SailedKey] = 1;
                    view = new M04CastOffView(root.transform,
                        key => saved.TryGetValue(key, out int value) ? value : 0,
                        (key, value) => Assert.Fail("Rendering the sailed page must not write " + key), () => { });
                    view.LayoutForViewportAspect(320f / 568f);
                    Canvas.ForceUpdateCanvases();
                    var pager = view.Pager;
                    bool chinese = language == RpgUiLocalization.Chinese;
                    string term = chinese ? "缺口的杯子" : "chipped cup";
                    Assert.That(pager.FullText.Contains(term), Is.EqualTo(takeCup));
                    string visibleTarget = takeCup ? term : (chinese ? "哼的那支歌" : "humming");
                    pager.Sync();
                    pager.RevealPage();
                    for (int pages = 0; !pager.PageText.text.Contains(visibleTarget) &&
                        pager.HasMorePages && pages < 12; pages++)
                    {
                        pager.NextButton.onClick.Invoke();
                        pager.RevealPage();
                    }
                    Assert.That(pager.PageText.text, Does.Contain(visibleTarget));
                    Assert.That(pager.PageText.text.Contains(term), Is.EqualTo(takeCup));
                    Assert.That(pager.PageText.preferredHeight,
                        Is.LessThanOrEqualTo(pager.PageText.rectTransform.rect.height + 1f));
                    RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                        "m04-cast-off-" + (takeCup ? "carried-cup" : "declined-cup") +
                        "-320x568-" + (chinese ? "zh" : "en"), 320, 568);
                }
                finally
                {
                    view?.Dispose();
                    RpgUiLocalization.SetLanguage(previous);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        private static void ConfirmReady(Dictionary<string, int> saved)
        {
            saved[M03LuJunFacts.ConfessionKey] = (int)M03LuConfession.NotAsked + 1;
            saved[M03LuJunFacts.SecrecyKey] = (int)M03SecrecyAnswer.NotTriggered + 1;
            saved[M03LuJunFacts.VoyageKey] = (int)M03VoyageChoice.QiQueMerchant + 1;
            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant, "Verified hull", "A Yuan", 4,
                "Actual shallow tender", true, 15, 9, "Named landing receiver",
                false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest,
                (key, value) => saved[key] = value), Is.True);
        }
    }
}
