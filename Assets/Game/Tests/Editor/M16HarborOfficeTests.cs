using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M16 一·港务署和案卷: Han Qiao keeps his chair under an
    /// oversight register unless M10 published his battle-report draft; Yi Lei
    /// sorts Rus's and Lu Jun's files, Rus's by his M07 fate, with Yida's
    /// statement only when M07 handed him to the inspector.
    /// </summary>
    public sealed class M16HarborOfficeTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        private static void PublishHanDraft(Func<string, int> read, Action<string, int> write)
        {
            Assert.That(M09BerthTableFacts.TryRecord(M09SplitCommitTestFacts.StandardTable, read, write),
                Is.True);
            Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                true, M10RosterAccuracy.VerifiedFirstPass, M10BattleReportSource.CarriedFromM02,
                M10HanLedgerUse.PublishDraft, M10SupplyContractStatus.SignedFullCoverage,
                leverageWeakenedByRC02: false, coversRC05MountainFamilies: false,
                bellTowerSeizureHeard: true), read, write), Is.True);
        }

        internal static void PublishBridgeTruth(Func<string, int> read, Action<string, int> write)
        {
            M09SplitCommitTestFacts.SeedStampedHanQiaoTable(read, write);
            Assert.That(M10AssemblyFacts.TryRecord(new M10AssemblyRecord(
                true, M10RosterAccuracy.VerifiedFirstPass, M10BattleReportSource.CarriedFromM02,
                M10HanLedgerUse.KeepConfidential, M10SupplyContractStatus.SignedFullCoverage,
                leverageWeakenedByRC02: false, coversRC05MountainFamilies: false,
                bellTowerSeizureHeard: true), read, write), Is.True);
            Assert.That(M11ReverseRescueFacts.TryRecord(new M11ReverseRescueRecord(
                true, M11PassEntryMethod.LandGateNegotiation, true,
                M11ThirdSquadConscriptionStance.NotInPass,
                M11RescueProvider.FallbackPaidArtisans, 0, false,
                M11ShenDivisionPact.NoneShenAbsent), read, write), Is.True);
            Assert.That(M12BridgeTruthFacts.TryRecord(new M12BridgeTruthRecord(
                false, false, M12LuConfrontationReply.SomeWantNoMoreWar,
                false, M12StatementFlags.RequiredBase, false,
                false, M12TruthDisclosure.PublishTruth), read, write), Is.True);
        }

        [Test]
        public void PublishingTheBridgeTruthInM12EmptiesHisDeskFromASave()
        {
            // M10 kept his ledger confidential; only the M12 bridge truth went public.
            AssertOffice(PublishBridgeTruth, M07RusFate.Arrested, M07YidaChoice.HandToInspector,
                true, "鲁斯被捕了", true, "m16-harbor-office-bridge-public");
        }

        [Test]
        public void HanQiaoKeepsHisChairUnlessM10PublishedTheDraft()
        {
            AssertOffice(null, M07RusFate.Arrested, M07YidaChoice.HandToInspector,
                false, "鲁斯被捕了", true, "m16-harbor-office-han");
            AssertOffice(PublishHanDraft, M07RusFate.Fled, M07YidaChoice.LeaveBehind,
                true, "鲁斯跑了", false, "m16-harbor-office-empty-desk");
        }

        [Test]
        public void PublishingTheBridgeTruthAlsoCostsHanQiaoHisChair()
        {
            M10AssemblyRecord Assembly(M10HanLedgerUse use) => new M10AssemblyRecord(
                true, M10RosterAccuracy.VerifiedFirstPass, M10BattleReportSource.CarriedFromM02,
                use, M10SupplyContractStatus.SignedFullCoverage, false, false, true);
            M12BridgeTruthRecord Bridge(M12TruthDisclosure disclosure) => new M12BridgeTruthRecord(
                false, false, M12LuConfrontationReply.SomeWantNoMoreWar,
                false, M12StatementFlags.RequiredBase, false, false, disclosure);

            Assert.That(M16EpilogueSession.HanQiaoLosesHisSeat(null, null), Is.False);
            Assert.That(M16EpilogueSession.HanQiaoLosesHisSeat(
                Assembly(M10HanLedgerUse.KeepConfidential), null), Is.False);
            Assert.That(M16EpilogueSession.HanQiaoLosesHisSeat(
                Assembly(M10HanLedgerUse.PublishDraft), null), Is.True);
            Assert.That(M16EpilogueSession.HanQiaoLosesHisSeat(
                Assembly(M10HanLedgerUse.KeepConfidential), Bridge(M12TruthDisclosure.PublishTruth)), Is.True);
            Assert.That(M16EpilogueSession.HanQiaoLosesHisSeat(
                null, Bridge(M12TruthDisclosure.PublishTruth)), Is.True);
            Assert.That(M16EpilogueSession.HanQiaoLosesHisSeat(
                Assembly(M10HanLedgerUse.KeepConfidential), Bridge(M12TruthDisclosure.WillingKnowersLedger)), Is.False);
            Assert.That(M16EpilogueSession.HanQiaoLosesHisSeat(
                Assembly(M10HanLedgerUse.KeepConfidential), Bridge(M12TruthDisclosure.SealTruth)), Is.False);
            Assert.That(M16EpilogueSession.HanQiaoLosesHisSeat(
                Assembly(M10HanLedgerUse.PublishDraft), Bridge(M12TruthDisclosure.SealTruth)), Is.True,
                "Sealing the bridge does not undo the M10 exposure.");
        }

        [Test]
        public void RusFileFollowsHisM07Fate()
        {
            AssertOffice(null, M07RusFate.LostContract, M07YidaChoice.LeaveBehind,
                false, "鲁斯丢了合同", false, null);
            AssertOffice(null, M07RusFate.Sheltered, M07YidaChoice.HandToInspector,
                false, "鲁斯有人护着", true, null);
            AssertOffice(null, M07RusFate.Arrested, M07YidaChoice.TakeAlong,
                false, "鲁斯被捕了", false, "m16-harbor-office-yida-took-along");
        }

        private static void AssertOffice(Action<Func<string, int>, Action<string, int>> record,
            M07RusFate rus, M07YidaChoice yida, bool emptyDesk, string rusZh, bool yidaInFile,
            string capture)
        {
            var root = new GameObject("M16 harbor office");
            string language = RpgUiLocalization.Language;
            try
            {
                foreach (bool zh in new[] { true, false })
                foreach (int portraitHeight in capture == null ? new[] { 800 } : new[] { 800, 568 })
                {
                    // A finished passage survives language changes, so open a fresh host for each locale.
                    var values = new Dictionary<string, int>();
                    M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values,
                        moreCases: record, rusFate: rus, yida: yida);
                    RpgUiLocalization.SetLanguage(zh ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                    using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                        () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                        (key, value) => values[key] = value))
                    {
                        Assert.That(host.TryOpen(), Is.True);
                        Assert.That(host.Session.HanQiaoLostHisSeat, Is.EqualTo(emptyDesk));
                        Assert.That(host.Session.RusFate, Is.EqualTo(rus));
                        Assert.That(host.Session.YidaTestimonyInFile, Is.EqualTo(yidaInFile));
                        var view = host.ActiveView;
                        view.VisitOulinAndWestLaneButton.onClick.Invoke();
                        view.VisitOulinAndWestLaneButton.onClick.Invoke();
                        string body = view.Pager.FullText.Replace("\n", zh ? "" : " ");
                        if (zh)
                        {
                            Assert.That(body.Contains("监察的登记册"), Is.EqualTo(!emptyDesk));
                            Assert.That(body.Contains("办公桌空了出来"), Is.EqualTo(emptyDesk));
                            Assert.That(body.Contains("议事厅里有一场听证"), Is.EqualTo(emptyDesk));
                            Assert.That(body.Contains("停战后他赎回过四十一个人"), Is.EqualTo(emptyDesk));
                            StringAssert.Contains("一摞是鲁斯的，一摞是陆钧的", body);
                            StringAssert.Contains(rusZh, body);
                            Assert.That(body.Contains("易达的证词"), Is.EqualTo(yidaInFile));
                            Assert.That(body.Contains("易达跟着船走了，如今在镜湾给人做账"),
                                Is.EqualTo(yida == M07YidaChoice.TakeAlong));
                            Assert.That(body.Contains("易达还在岛上。卷里只写了这一句"),
                                Is.EqualTo(yida == M07YidaChoice.LeaveBehind));
                            StringAssert.Contains("账不会因为结局就消掉。我会一直留着。", body);
                        }
                        else
                        {
                            Assert.That(body.Contains("oversight register"), Is.EqualTo(!emptyDesk));
                            Assert.That(body.Contains("old desk stands empty"), Is.EqualTo(emptyDesk));
                            Assert.That(body.Contains("he ransomed forty-one people back"), Is.EqualTo(emptyDesk));
                            StringAssert.Contains("I'll keep them, always.", body);
                        }
                        var canvas = view.Body.GetComponentInParent<Canvas>();
                        if (capture != null)
                            CaptureLaneAndOffice(view, canvas, capture, zh ? "zh" : "en", portraitHeight,
                                zh ? "姜婶和小豆在晒被子" : "Aunt Jiang and Xiaodou are airing quilts",
                                zh ? (emptyDesk ? "办公桌空了出来" : "监察的登记册")
                                    : (emptyDesk ? "old desk stands empty" : "oversight register"),
                                zh ? "我会一直留着" : "I'll keep them, always.");
                        view.Pager.FinishAll();
                        if (capture != null && portraitHeight == 800)
                            RpgFrameCapture.CaptureStoryCanvas(canvas, capture + (zh ? "-zh" : "-en"));
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CaptureLaneAndOffice(M16EpilogueView view, Canvas canvas, string capture, string locale, int portraitHeight,
            string lane, string desk, string file)
        {
            view.LayoutForViewportAspect(320f / portraitHeight);
            try
            {
                var pager = view.Pager;
                pager.RevealPage();
                Assert.That(pager.PageIndex, Is.Zero, "Start at the West Lane opening, not the file conclusion.");
                var visible = new System.Text.StringBuilder();
                int pages = pager.PageCount;
                for (int i = 0; i < pages; i++)
                {
                    pager.RevealPage();
                    Assert.That(pager.PageIndex, Is.EqualTo(i));
                    Assert.That(pager.PageText.text, Is.Not.Empty);
                    visible.Append(pager.PageText.text);
                    // Capture every real page: a marker can straddle a line or page break.
                    string stage = portraitHeight == 800 ? "-portrait-p" : "-320x568-p";
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, capture + stage + (i + 1)
                        + "-" + locale, 320, portraitHeight);
                    if (!pager.HasMorePages)
                        break;
                    Assert.That(pager.NextButton.gameObject.activeInHierarchy && pager.NextButton.IsInteractable(),
                        Is.True, "The next page must be reachable from the visible control.");
                    pager.NextButton.onClick.Invoke();
                    Assert.That(pager.PageIndex, Is.EqualTo(i + 1), "One click advances one page.");
                }
                string body = Compact(visible.ToString());
                Assert.That(body, Is.EqualTo(Compact(pager.FullText)),
                    "All authored text must survive native short portrait pagination in real page order.");
                int laneAt = body.IndexOf(Compact(lane), StringComparison.Ordinal);
                int deskAt = body.IndexOf(Compact(desk), StringComparison.Ordinal);
                int fileAt = body.IndexOf(Compact(file), StringComparison.Ordinal);
                Assert.That(laneAt, Is.GreaterThanOrEqualTo(0));
                Assert.That(deskAt, Is.GreaterThan(laneAt), "Han's outcome follows the West Lane prose.");
                Assert.That(fileAt, Is.GreaterThan(deskAt), "Yi Lei closes the passage after Han's outcome.");
                Assert.That(pager.PageIndex, Is.EqualTo(pages - 1));
            }
            finally
            {
                view.LayoutForViewportAspect(16f / 9f);
            }
        }

        private static string Compact(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"\s+", "");

    }
}
