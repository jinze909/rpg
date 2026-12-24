using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_RC02 五·同一个屋顶下: back at the shack on the Jingwan
    /// slope, the real Zheng Yuan comes home once RC-02 is settled with Shi
    /// Leng still under that roof and RC-05 verified him and brought the
    /// squad down with a civilian pardon. The registration line is the
    /// adoption's alone.
    /// </summary>
    public sealed class RC02SameRoofTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        internal static Dictionary<string, int> Seed(RC02Resolution? rc02, RC05Resolution? rc05, bool verified)
        {
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, write), Is.True);
            if (rc05.HasValue)
                Assert.That(RC05ThirdSquadFacts.TryRecord(new RC05ThirdSquadRecord(
                    trialDeliveryVerified: true, rc05.Value, skirmishOccurred: false,
                    realZhengYuanVerified: verified, oldWomanStoneMentioned: false), read, write), Is.True);
            if (rc02.HasValue)
            {
                bool adopt = rc02.Value == RC02Resolution.AdoptAsShiLeng;
                Assert.That(RC02ZhengYuanFacts.TryRecord(new RC02ZhengYuanRecord(
                    RC02IntakeChecks.All, true, rc02.Value,
                    motherCalledShiLeng: adopt, shiLengConsented: adopt,
                    realZhengYuanFound: verified && rc05.HasValue), read, write), Is.True,
                    rc02.Value.ToString());
            }
            return values;
        }

        [Test]
        public void ZhengYuanComesHomeOnlyWithShiLengUnderTheRoofAndTheSquadDown()
        {
            Assert.That(RC02JingwanIntakeVisit.SameRoofBodyKeys(Reader(Seed(
                    RC02Resolution.AdoptAsShiLeng, RC05Resolution.CivilianPardon, true))),
                Is.EqualTo(new[]
                {
                    RC02JingwanIntakeVisit.SameRoofArriveKey, RC02JingwanIntakeVisit.SameRoofDoorKey,
                    RC02JingwanIntakeVisit.SameRoofRegisteredKey
                }));
            Assert.That(RC02JingwanIntakeVisit.SameRoofBodyKeys(Reader(Seed(
                    RC02Resolution.AllowByException, RC05Resolution.CivilianPardon, true))),
                Is.EqualTo(new[] { RC02JingwanIntakeVisit.SameRoofArriveKey, RC02JingwanIntakeVisit.SameRoofDoorKey }),
                "Passed by exception: they meet, and nobody is registered as adopted.");

            Assert.That(RC02JingwanIntakeVisit.SameRoofBodyKeys(Reader(Seed(
                RC02Resolution.ExposeImpostor, RC05Resolution.CivilianPardon, true))), Is.Empty,
                "Exposed, Shi Leng is no longer under that roof.");
            Assert.That(RC02JingwanIntakeVisit.SameRoofBodyKeys(Reader(Seed(
                RC02Resolution.AdoptAsShiLeng, RC05Resolution.ContinueSmuggling, true))), Is.Empty,
                "The squad stays on the mountain.");
            Assert.That(RC02JingwanIntakeVisit.SameRoofBodyKeys(Reader(Seed(
                RC02Resolution.AdoptAsShiLeng, RC05Resolution.EnlistUnderLuJun, true))), Is.Empty,
                "The squad marches with Lu Jun.");
            Assert.That(RC02JingwanIntakeVisit.SameRoofBodyKeys(Reader(Seed(
                RC02Resolution.AdoptAsShiLeng, RC05Resolution.CivilianPardon, false))), Is.Empty,
                "Nobody was verified as Zheng Yuan.");
            Assert.That(RC02JingwanIntakeVisit.SameRoofBodyKeys(Reader(Seed(
                RC02Resolution.AdoptAsShiLeng, null, false))), Is.Empty, "RC-05 not done.");
            Assert.That(RC02JingwanIntakeVisit.SameRoofBodyKeys(Reader(Seed(
                null, RC05Resolution.CivilianPardon, true))), Is.Empty, "RC-02 not settled.");
            Assert.That(RC02JingwanIntakeVisit.SameRoofBodyKeys(null), Is.Empty);
        }

        [Test]
        public void SettledBeforeTheThirdSquadTheHomecomingFollowsThePardon()
        {
            Func<string, int> adopted = Reader(Seed(RC02Resolution.AdoptAsShiLeng, RC05Resolution.CivilianPardon, true));
            string zh = RC05ThirdSquadView.SameRoofAfterward(adopted, true);
            StringAssert.StartsWith("\n后来，你在山上的第三班里找到了真正的郑沅。", zh);
            StringAssert.Contains("外头那个用左手拿筷子的，进屋坐吧。", zh);
            StringAssert.EndsWith("各自盖了章。", zh);
            StringAssert.Contains("the one who holds his chopsticks in his left hand",
                RC05ThirdSquadView.SameRoofAfterward(adopted, false));

            string exception = RC05ThirdSquadView.SameRoofAfterward(
                Reader(Seed(RC02Resolution.AllowByException, RC05Resolution.CivilianPardon, true)), true);
            StringAssert.EndsWith("两个人坐在了同一个屋顶下。", exception);

            Assert.That(RC05ThirdSquadView.SameRoofAfterward(
                Reader(Seed(null, RC05Resolution.CivilianPardon, true)), true), Is.Empty,
                "RC-02 still open: the shack on the Jingwan quay plays it later.");
            Assert.That(RC05ThirdSquadView.SameRoofAfterward(
                Reader(Seed(RC02Resolution.ExposeImpostor, RC05Resolution.CivilianPardon, true)), true), Is.Empty);
            Assert.That(RC05ThirdSquadView.SameRoofAfterward(null, true), Is.Empty);
        }

        [Test]
        public void TheSceneReadsWholePageByPageInEveryLayoutAndLanguage()
        {
            string[] keys =
            {
                RC02JingwanIntakeVisit.SameRoofArriveKey, RC02JingwanIntakeVisit.SameRoofDoorKey,
                RC02JingwanIntakeVisit.SameRoofRegisteredKey
            };
            StringAssert.Contains("外头那个用左手拿筷子的，进屋坐吧。",
                RpgUiLocalization.Get(RC02JingwanIntakeVisit.SameRoofDoorKey, RpgUiLocalization.Chinese));
            var root = new GameObject("RC-02 same roof");
            string language = RpgUiLocalization.Language;
            RpgStoryChoiceCardView card = null;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    int closed = 0;
                    card = new RpgStoryChoiceCardView(root.transform, RC02JingwanIntakeVisit.SameRoofHeadingKey,
                        RpgStoryChoiceCardView.JoinBodyKeys(keys), (RC02JingwanIntakeVisit.CloseKey, () => closed++))
                    {
                        Tall = true,
                        LargePortraitChoiceTargets = true
                    };
                    string[] pages = card.PackBodyPages(keys);
                    card.ShowPages(pages, RC02JingwanIntakeVisit.CloseKey, () => closed++);
                    for (int page = 0; page < pages.Length; page++)
                    {
                        foreach (var (width, height, layout) in new[]
                                 {
                                     (960, 540, "16x9"), (320, 800, "portrait"), (320, 568, "short-portrait")
                                 })
                        {
                            card.LayoutForViewportAspect((float)width / height);
                            Canvas.ForceUpdateCanvases();
                            string context = "rc02-same-roof-p" + (page + 1) + "-" + layout + "-" + suffix;
                            Assert.That(card.Body.preferredHeight,
                                Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f), context);
                            RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, context, width, height);
                        }
                        card.Choice(0).onClick.Invoke();
                    }
                    Assert.That(closed, Is.EqualTo(1));
                    card.Dispose();
                    card = null;
                }
            }
            finally
            {
                card?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }
    }
}
