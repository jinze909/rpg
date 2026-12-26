using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 一·安置账 (rescue_route_cost): after "some are yours",
    /// the ledger reads out what your way out of Red Salt really cost.
    /// </summary>
    public sealed class M15RouteCostsTests
    {
        private const string Prefix = "m15.final_roll_call.harbor.debt_";
        private static readonly string[] AllKeys =
            { "harbor_supply", "freight", "pump", "pier", "fallback" };

        [Test]
        public void TheLedgerReadsOutOnlyTheDebtsYouMade()
        {
            AssertLedger(M07RouteCostFlags.None);
            AssertLedger(M07RouteCostFlags.HarborSupplyDebt, "harbor_supply");
            AssertLedger(M07RouteCostFlags.FreightCapacityLoss, "freight");
            AssertLedger(M07RouteCostFlags.PumpOverhaulShiftCost, "pump");
            AssertLedger(M07RouteCostFlags.PierRepairAndInjuryCost | M07RouteCostFlags.FallbackTransferCost,
                "pier", "fallback");
        }

        private static void AssertLedger(M07RouteCostFlags costs, params string[] expected)
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                {
                    string label = $"{costs} {language} {aspect}";
                    var root = new GameObject("M15 route costs");
                    M15FinalRollCallView view = null;
                    try
                    {
                        RpgUiLocalization.SetLanguage(language);
                        view = new M15FinalRollCallView(root.transform, new M15FinalRollCallSession(false, 0,
                            borderForce: M14BorderForceAction.PursueAndSeizeWarehouses, routeCosts: costs),
                            (r, i, s) => { });
                        view.LayoutForViewportAspect(aspect);
                        string full = view.Pager.FullText;
                        int last = full.IndexOf(RpgUiLocalization.Get("m15.final_roll_call.harbor.dockside"),
                            StringComparison.Ordinal);
                        Assert.That(last, Is.GreaterThanOrEqualTo(0), label);
                        foreach (string key in AllKeys)
                        {
                            int at = full.IndexOf(RpgUiLocalization.Get(Prefix + key), StringComparison.Ordinal);
                            Assert.That(at >= 0, Is.EqualTo(expected.Contains(key)), label + " " + key);
                            if (at < 0)
                                continue;
                            Assert.That(at, Is.GreaterThan(last), label + " " + key);
                            last = at;
                        }
                        Assert.That(full.IndexOf(
                            RpgUiLocalization.Get("m15.final_roll_call.harbor.warehouses_seized"),
                            StringComparison.Ordinal), Is.GreaterThan(last), label);
                        AssertPagesFit(view, label, expected.Length == 2, language, aspect);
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

        private static void AssertPagesFit(M15FinalRollCallView view, string label, bool capture,
            string language, float aspect)
        {
            bool chinese = language == RpgUiLocalization.Chinese;
            bool portrait = aspect < 1f;
            int height = !portrait ? 540 : aspect < 0.5f ? 800 : 568;
            for (int page = 0; page < 80; page++)
            {
                view.Pager.RevealPage();
                Canvas.ForceUpdateCanvases();
                Assert.That(view.Pager.PageText.preferredHeight,
                    Is.LessThanOrEqualTo(view.Pager.PageText.rectTransform.rect.height + 1f),
                    label + " page " + page);
                if (capture && view.Pager.PageText.text.Contains(chinese ? "赤盐" : "Red Salt"))
                    RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                        $"m15-route-cost-{(chinese ? "zh" : "en")}-{(portrait ? 320 : 960)}x{height}",
                        portrait ? 320 : 960, height);
                if (!view.Pager.HasMorePages)
                    return;
                view.Pager.Continue();
            }
            Assert.Fail(label + ": the passage never ended.");
        }

        [Test]
        public void TheSavedRescueReachesTheLedger()
        {
            string previous = RpgUiLocalization.Language;
            var root = new GameObject("M15 route costs from the save");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var values = new Dictionary<string, int>();
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values, recordM15: false);
                using (var host = new M15FinalRollCallHost(root.transform, () => true, () => false, () => 0, null,
                    key => values.TryGetValue(key, out int value) ? value : 0, (key, value) => values[key] = value))
                {
                    Assert.That(host.TryOpen(), Is.True);
                    // The shared seed went out by official handover.
                    Assert.That(host.Session.RouteCosts, Is.EqualTo(M07RouteCostFlags.HarborSupplyDebt));
                    Assert.That(host.ActiveView.Pager.FullText,
                        Does.Contain(RpgUiLocalization.Get(Prefix + "harbor_supply")));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
