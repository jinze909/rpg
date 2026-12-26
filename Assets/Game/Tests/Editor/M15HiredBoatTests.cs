using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// M11 without Shen Li is priced "pay more". The M15 settlement ledger
    /// reads that sum out under your name, and only then.
    /// </summary>
    public sealed class M15HiredBoatTests
    {
        private const string Key = "m15.final_roll_call.harbor.debt_hired_boat";

        [Test]
        public void OnlyTheHiredBoatIsReadOutAtTheLedger()
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                foreach (bool shenCame in new[] { true, false })
                {
                    var values = new Dictionary<string, int>();
                    Func<string, int> read = key => values.TryGetValue(key, out int value) ? value : 0;
                    Action<string, int> write = (key, value) => values[key] = value;
                    Assert.That(M15FinalRollCallSession.ReadHiredBoatPaid(read), Is.False, "No rescue is saved yet.");
                    ReturnFinaleFlowHostTests.SeedThroughM09(values);
                    ReturnFinaleFlowHostTests.RecordM10AndM11(read, write, shenCame);
                    ReturnFinaleFlowHostTests.RecordM12(read, write, shenCame);
                    ReturnFinaleFlowHostTests.RecordM13RouteA(read, write);
                    ReturnFinaleFlowHostTests.RecordM14RouteA(read, write);
                    var root = new GameObject("M15 hired boat from the save");
                    try
                    {
                        using (var host = new M15FinalRollCallHost(root.transform, () => true, () => false,
                            () => 0, null, read, write))
                        {
                            Assert.That(host.TryOpen(), Is.True);
                            Assert.That(host.Session.HiredBoatPaid, Is.EqualTo(!shenCame));
                            Assert.That(host.ActiveView.Pager.FullText.Contains(RpgUiLocalization.Get(Key)),
                                Is.EqualTo(!shenCame), "Shen Li came: " + shenCame);
                        }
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

        [Test]
        public void TheHiredBoatFollowsYourRedSaltDebtAndFitsEveryPage()
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                {
                    string label = $"{language} {aspect}";
                    var root = new GameObject("M15 hired boat");
                    M15FinalRollCallView view = null;
                    try
                    {
                        RpgUiLocalization.SetLanguage(language);
                        view = new M15FinalRollCallView(root.transform, new M15FinalRollCallSession(false, 0,
                            routeCosts: M07RouteCostFlags.HarborSupplyDebt, hiredBoatPaid: true),
                            (r, i, s) => { });
                        view.LayoutForViewportAspect(aspect);
                        string full = view.Pager.FullText;
                        int redSalt = full.IndexOf(
                            RpgUiLocalization.Get("m15.final_roll_call.harbor.debt_harbor_supply"),
                            StringComparison.Ordinal);
                        Assert.That(redSalt, Is.GreaterThanOrEqualTo(0), label);
                        Assert.That(full.IndexOf(RpgUiLocalization.Get(Key), StringComparison.Ordinal),
                            Is.GreaterThan(redSalt), label);
                        AssertPagesFit(view, label, language, aspect);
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

        private static void AssertPagesFit(M15FinalRollCallView view, string label, string language, float aspect)
        {
            bool chinese = language == RpgUiLocalization.Chinese;
            int width = aspect < 1f ? 320 : 960;
            int height = aspect >= 1f ? 540 : aspect < 0.5f ? 800 : 568;
            for (int page = 0; page < 80; page++)
            {
                view.Pager.RevealPage();
                Canvas.ForceUpdateCanvases();
                Assert.That(view.Pager.PageText.preferredHeight,
                    Is.LessThanOrEqualTo(view.Pager.PageText.rectTransform.rect.height + 1f),
                    label + " page " + page);
                if (view.Pager.PageText.text.Contains(chinese ? "回澜关外" : "Huilan"))
                    RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                        $"m15-hired-boat-{(chinese ? "zh" : "en")}-{width}x{height}", width, height);
                if (!view.Pager.HasMorePages)
                    return;
                view.Pager.Continue();
            }
            Assert.Fail(label + ": the passage never ended.");
        }
    }
}
