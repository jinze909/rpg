using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 一·主结局 and M16 一·生活展示 (border_force_action):
    /// taking the shore warehouses after the bell tower is still being paid
    /// for on the dock and in the epilogue; stopping at the escort is not.
    /// </summary>
    public sealed class M14PursuitCostTests
    {
        private const string Seized = "m15.final_roll_call.harbor.warehouses_seized";
        private const string Left = "m15.final_roll_call.harbor.warehouses_left";
        private const string StillPaying = "m16.epilogue.afternoon.warehouses_seized";

        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        private static Action<Func<string, int>, Action<string, int>> RouteB(M14BorderForceAction action) =>
            (read, write) =>
            {
                Assert.That(M13DepartureRiskFacts.TryRecordDeparture(new M13DepartureRecord(
                    M13ApproachRoute.RouteBBellTowerAssault, true, false, false, true), read, write), Is.True);
                Assert.That(M14FinalPassageSession.TryCreateFromSavedFacts(read, out var m14), Is.True);
                Assert.That(m14.TryResolveRouteBBellTowerAssault(true, action), Is.True);
                Assert.That(m14.TryVerifyCivilianExit(18, 4, 3), Is.True);
                Assert.That(m14.TrySettleAyuanAndCommit(M14AyuanOutcome.Safe, read, write), Is.True);
            };

        [Test]
        public void TheDockShowsWhatHappenedAfterTheBellTower()
        {
            AssertDock(M14BorderForceAction.PursueAndSeizeWarehouses, Seized);
            AssertDock(M14BorderForceAction.StopAtEscort, Left);
            AssertDock(M14BorderForceAction.NotRouteB, null);
        }

        private static void AssertDock(M14BorderForceAction action, string expected)
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                {
                    string label = $"{action} {language} {aspect}";
                    var root = new GameObject("M14 pursuit cost on the dock");
                    M15FinalRollCallView view = null;
                    try
                    {
                        RpgUiLocalization.SetLanguage(language);
                        view = new M15FinalRollCallView(root.transform,
                            new M15FinalRollCallSession(false, 0, borderForce: action), (r, i, s) => { });
                        view.LayoutForViewportAspect(aspect);
                        string full = view.Pager.FullText;
                        foreach (string key in new[] { Seized, Left })
                            Assert.That(full.Contains(RpgUiLocalization.Get(key)), Is.EqualTo(key == expected),
                                label + " " + key);
                        if (expected != null)
                            Assert.That(full.IndexOf(RpgUiLocalization.Get(expected), StringComparison.Ordinal),
                                Is.GreaterThan(full.IndexOf(
                                    RpgUiLocalization.Get("m15.final_roll_call.harbor.dockside"),
                                    StringComparison.Ordinal)), label);
                        AssertPagesFit(view.Pager, view.Panel.GetComponentInParent<Canvas>(), label,
                            expected == null ? null : RpgUiLocalization.Get(expected).Substring(0, 6),
                            action == M14BorderForceAction.StopAtEscort ? "m14-pursuit-dock-escort"
                                : "m14-pursuit-dock-seized", language, aspect);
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
                RpgUiLocalization.SetLanguage(previous);
            }
        }

        private static void AssertPagesFit(RpgDialoguePager pager, Canvas canvas, string label,
            string captureText, string capture, string language, float aspect)
        {
            bool portrait = aspect < 1f;
            int height = !portrait ? 540 : aspect < 0.5f ? 800 : 568;
            string suffix = language == RpgUiLocalization.Chinese ? "zh" : "en";
            for (int page = 0; page < 80; page++)
            {
                pager.RevealPage();
                Canvas.ForceUpdateCanvases();
                Assert.That(pager.PageText.preferredHeight,
                    Is.LessThanOrEqualTo(pager.PageText.rectTransform.rect.height + 1f), label + " page " + page);
                if (captureText != null && pager.PageText.text.Contains(captureText))
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        $"{capture}-{suffix}-{(portrait ? 320 : 960)}x{height}", portrait ? 320 : 960, height);
                if (!pager.HasMorePages)
                    return;
                pager.Continue();
            }
            Assert.Fail(label + ": the passage never ended.");
        }

        [Test]
        public void TheSavedDecisionReachesTheRollCallAndTheEpilogue()
        {
            foreach (var action in new[]
            {
                M14BorderForceAction.PursueAndSeizeWarehouses, M14BorderForceAction.StopAtEscort
            })
            {
                bool seized = action == M14BorderForceAction.PursueAndSeizeWarehouses;
                string previous = RpgUiLocalization.Language;
                var root = new GameObject("M14 pursuit cost in M16");
                try
                {
                    foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(language);
                        var values = new Dictionary<string, int>();
                        M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values,
                            moreCases: RouteB(action));
                        Assert.That(M15FinalRollCallSession.ReadBorderForce(Reader(values)), Is.EqualTo(action));
                        using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                            () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                            (key, value) => values[key] = value))
                        {
                            Assert.That(host.TryOpen(), Is.True);
                            Assert.That(host.Session.ShoreWarehousesSeized, Is.EqualTo(seized));
                            Assert.That(host.ActiveView.Pager.FullText.Contains(RpgUiLocalization.Get(StillPaying)),
                                Is.EqualTo(seized), action + " " + language);
                            AssertPagesFit(host.ActiveView.Pager,
                                host.ActiveView.Body.GetComponentInParent<Canvas>(), action + " " + language,
                                null, null, language, 16f / 9f);
                        }
                    }
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(previous);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
            Assert.That(M15FinalRollCallSession.ReadBorderForce(null), Is.EqualTo(M14BorderForceAction.NotRouteB));
            Assert.That(M15FinalRollCallSession.ReadBorderForce(_ => 0), Is.EqualTo(M14BorderForceAction.NotRouteB));
        }
    }
}
