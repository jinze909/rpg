using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 三·梁伯 and M16 欧林家: Uncle Liang's salt-fried fish
    /// reaches the stone steps and Oulin's table only when he stayed on the
    /// island and the M10 contract sends ships there for everyone.
    /// </summary>
    public sealed class LiangFishTests
    {
        private const string Fish = "m15.final_roll_call.rollcall.liang_fish";
        private const string AskedLater = "m15.final_roll_call.rollcall.liang_asked_later";
        private const string TableFish = "m16.epilogue.afternoon.east_lane_liang_fish";

        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        [Test]
        public void TheFishNeedsBothAManWhoStayedAndAContractThatReachesHim()
        {
            foreach (var liang in new[]
                { M07LiangChoice.StayOnIsland, M07LiangChoice.PersuadedToLeave, M07LiangChoice.ForcedToBoard })
            foreach (var contract in new[]
                { M10SupplyContractStatus.SignedFullCoverage, M10SupplyContractStatus.PartialGapToM13 })
            {
                var values = new Dictionary<string, int>();
                ReturnFinaleFlowHostTests.SeedThroughM09(values);
                Assert.That(M15FinalRollCallSession.ReadLiangFishArrived(Reader(values)), Is.False,
                    "No contract is signed yet.");
                RecordContract(contract, Reader(values), (key, value) => values[key] = value);
                values[M07ExtractionFacts.LiangChoiceKey] = (int)liang;
                Assert.That(M15FinalRollCallSession.ReadLiangFishArrived(Reader(values)),
                    Is.EqualTo(liang == M07LiangChoice.StayOnIsland &&
                        contract == M10SupplyContractStatus.SignedFullCoverage), $"{liang} {contract}");
            }
        }

        private static void RecordContract(M10SupplyContractStatus contract, Func<string, int> read,
            Action<string, int> write) =>
            Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                true, M10RosterAccuracy.VerifiedFirstPass, M10BattleReportSource.CarriedFromM02,
                M10HanLedgerUse.KeepConfidential, contract, false, false, true), read, write), Is.True);

        [Test]
        public void TheRollCallShowsWhatBecameOfHim()
        {
            InEveryLayout((root, language, aspect, label) =>
            {
                AssertRollCall(root, language, aspect, label, M07LiangChoice.StayOnIsland, true, true, Fish);
                AssertRollCall(root, language, aspect, label, M07LiangChoice.StayOnIsland, true, false, null);
                AssertRollCall(root, language, aspect, label, M07LiangChoice.PersuadedToLeave, true, true, null);
                AssertRollCall(root, language, aspect, label, M07LiangChoice.ForcedToBoard, true, false, AskedLater);
                AssertRollCall(root, language, aspect, label, M07LiangChoice.ForcedToBoard, false, false, null);
            });
        }

        private static void AssertRollCall(Transform root, string language, float aspect, string label,
            M07LiangChoice liang, bool shenLi, bool fish, string expected)
        {
            label += $" {liang} {shenLi} {fish}";
            var view = new M15FinalRollCallView(root, new M15FinalRollCallSession(false, 0,
                shenLiAtTheFire: shenLi, liangChoice: liang, liangFishArrived: fish), (r, i, s) => { });
            try
            {
                view.LayoutForViewportAspect(aspect);
                view.AuntJiangReaderButton.onClick.Invoke();
                foreach (string key in new[] { Fish, AskedLater })
                    Assert.That(view.Pager.FullText.Contains(RpgUiLocalization.Get(key).Trim()),
                        Is.EqualTo(key == expected), label + " " + key);
                AssertPagesFit(view.Pager, view.Panel, label,
                    expected == Fish ? "steps" : expected == AskedLater ? "asked" : null, language, aspect,
                    language == RpgUiLocalization.Chinese ? "梁伯" : "Uncle Liang");
            }
            finally
            {
                view.Dispose();
            }
        }

        [Test]
        public void OulinsTableHasTheSameFish()
        {
            InEveryLayout((root, language, aspect, label) =>
            {
                foreach (var contract in new[]
                    { M10SupplyContractStatus.SignedFullCoverage, M10SupplyContractStatus.PartialGapToM13 })
                {
                    bool fish = contract == M10SupplyContractStatus.SignedFullCoverage;
                    var values = new Dictionary<string, int>();
                    M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values, moreCases: (read, write) =>
                    {
                        M09SplitCommitTestFacts.SeedStampedHanQiaoTable(read, write);
                        RecordContract(contract, read, write);
                    });
                    using (var host = new M16EpilogueHost(root, () => true, () => true,
                        () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                        (key, value) => values[key] = value))
                    {
                        Assert.That(host.TryOpen(), Is.True, label);
                        M16EpilogueView view = host.ActiveView;
                        view.LayoutForViewportAspect(aspect);
                        view.VisitOulinAndWestLaneButton.onClick.Invoke();
                        Assert.That(view.Pager.FullText.Contains(RpgUiLocalization.Get(TableFish)),
                            Is.EqualTo(fish), label);
                        AssertPagesFit(view.Pager, view.Panel, label, fish ? "table" : null, language, aspect,
                            language == RpgUiLocalization.Chinese ? "梁伯" : "Uncle Liang");
                    }
                }
            });
        }

        private static void InEveryLayout(Action<Transform, string, float, string> check)
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                {
                    var root = new GameObject("Uncle Liang's fish");
                    try
                    {
                        RpgUiLocalization.SetLanguage(language);
                        check(root.transform, language, aspect, $"{language} {aspect}");
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
            }
        }

        private static void AssertPagesFit(RpgDialoguePager pager, RectTransform panel, string label,
            string capture, string language, float aspect, string captureWhen)
        {
            int width = aspect < 1f ? 320 : 960;
            int height = aspect >= 1f ? 540 : aspect < 0.5f ? 800 : 568;
            for (int page = 0; page < 80; page++)
            {
                // A new canvas takes its real scale here. The page is laid out
                // for that scale on the next Sync, as LateUpdate does in play.
                Canvas.ForceUpdateCanvases();
                pager.RevealPage();
                Assert.That(pager.PageText.preferredHeight,
                    Is.LessThanOrEqualTo(pager.PageText.rectTransform.rect.height + 1f), label + " page " + page);
                if (capture != null && pager.PageText.text.Contains(captureWhen))
                    RpgFrameCapture.CaptureOverlayCanvasAt(panel.GetComponentInParent<Canvas>(),
                        $"liang-fish-{capture}-{(language == RpgUiLocalization.Chinese ? "zh" : "en")}-{width}x{height}",
                        width, height);
                if (!pager.HasMorePages)
                    return;
                pager.Continue();
            }
            Assert.Fail(label + ": the passage never ended.");
        }
    }
}
