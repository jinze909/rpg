using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M13 二 (新增细节): at Qi Que's chart table the lantern
    /// sways overhead and four weights hold the chart; once all six
    /// preparations are checked, the lantern oil has burned down a notch.
    /// </summary>
    public sealed class M13ChartTableTests
    {
        [Test]
        public void ChartTableShowsTheLanternAndTheFourWeights()
        {
            var root = new GameObject("M13 chart table");
            string language = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M13DepartureRiskSession();
                using (var view = new M13DepartureRiskView(root.transform, session, _ => { }))
                {
                    view.Refresh();
                    string zh = view.Summary.text;
                    StringAssert.Contains("海图上压着四块镇纸：一块石头，一只茶杯，一把扳手，还有一本账册。", zh);
                    StringAssert.Contains("海图上，钟楼的信号绳", zh);
                    Assert.That(zh, Does.Not.Contain("风灯里的油下去了一截"));
                    Assert.That(zh.IndexOf("四块镇纸", System.StringComparison.Ordinal),
                        Is.LessThan(zh.IndexOf("海图上，钟楼的信号绳", System.StringComparison.Ordinal)));

                    Assert.That(session.TryConfirmSafetyPreparation(true), Is.True);
                    view.Refresh();
                    zh = view.Summary.text;
                    StringAssert.Contains("风灯里的油下去了一截。六项准备都核完了。", zh);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    view.Refresh();
                    StringAssert.Contains("Four weights hold the chart flat", view.Summary.text);
                    StringAssert.Contains("The oil in the lantern has burned down a notch. All six preparations are checked.",
                        view.Summary.text);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EnglishShortPortraitShowsTheLanternOilAfterVerification()
        {
            AssertShortPortraitChartTable(false);
        }

        [Test]
        public void ChineseShortPortraitShowsTheLanternOilAfterVerification()
        {
            AssertShortPortraitChartTable(true);
        }

        private static void AssertShortPortraitChartTable(bool zh)
        {
            var root = new GameObject("Actual M13 chart pages on a short screen");
            var originalLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(zh ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                var session = new M13DepartureRiskSession();
                int departures = 0;
                int preparationRequests = 0;
                using (var view = new M13DepartureRiskView(root.transform, session, _ => departures++,
                    onPreparationVerificationRequested: () =>
                    {
                        preparationRequests++;
                        return session.TryConfirmSafetyPreparation(true);
                    }))
                {
                    view.LayoutForViewportAspect(320f / 800f);
                    Assert.That(((RectTransform)view.CompletePrepButton.transform).sizeDelta.y,
                        Is.EqualTo(72f), "Tall portrait keeps its existing proportions.");
                    view.LayoutForViewportAspect(320f / 568f);
                    string chart = Compact(zh ? "海图上压着四块镇纸" : "Four weights hold the chart flat");
                    string oil = Compact(zh ? "风灯里的油下去了一截" : "The oil in the lantern has burned down a notch");
                    string language = zh ? "zh" : "en";
                    var canvas = view.Panel.GetComponentInParent<Canvas>();
                    Assert.That(canvas, Is.Not.Null);
                    AssertShortActionGeometry(view, canvas);
                    Assert.That(view.RouteBButton.IsInteractable(), Is.False,
                        "A larger target cannot unlock the bell-tower route.");

                    string before = ReadChartPages(view, canvas, language + "-before");
                    Assert.That(before, Does.Contain(chart).And.Not.Contain(oil));
                    Assert.That(session.SafetyPreparationComplete, Is.False);
                    Assert.That(preparationRequests, Is.Zero);
                    var button = view.CompletePrepButton;
                    Assert.That(button.GetComponent<CanvasGroup>().blocksRaycasts, Is.True);
                    Assert.That(button.IsInteractable(), Is.True);
                    button.onClick.Invoke();

                    Assert.That(session.SafetyPreparationComplete, Is.True);
                    Assert.That(preparationRequests, Is.EqualTo(1));
                    string after = ReadChartPages(view, canvas, language + "-verified");
                    Assert.That(after, Does.Contain(chart).And.Contain(oil));
                    Assert.That(after.IndexOf(chart, System.StringComparison.Ordinal),
                        Is.LessThan(after.IndexOf(oil, System.StringComparison.Ordinal)));
                    Assert.That(button.IsInteractable(), Is.False);
                    Assert.That(departures, Is.Zero);
                    Assert.That(session.IsDeparted, Is.False);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
                Object.DestroyImmediate(root);
            }
        }

        private static void AssertShortActionGeometry(M13DepartureRiskView view, Canvas canvas)
        {
            Canvas.ForceUpdateCanvases();
            var size = RpgUiTheme.LogicalCanvasSize(320f / 568f);
            var bounds = new Rect(-size * 0.5f, size);
            float previousBottom = float.PositiveInfinity;
            foreach (var button in new[] { view.CompletePrepButton, view.AgreeThreeBellsButton,
                view.AcceptRiskConsentButton, view.RouteAButton, view.RouteBButton, view.RouteCButton })
            {
                var corners = new Vector3[4];
                ((RectTransform)button.transform).GetWorldCorners(corners);
                Vector2 bottom = canvas.transform.InverseTransformPoint(corners[0]);
                Vector2 top = canvas.transform.InverseTransformPoint(corners[2]);
                Assert.That(bounds.Contains(bottom) && bounds.Contains(top), Is.True, button.name);
                Assert.That((top.y - bottom.y) * 568f / size.y, Is.GreaterThanOrEqualTo(43.9f), button.name);
                Assert.That(top.y, Is.LessThan(previousBottom), "Neighboring actions must not overlap.");
                previousBottom = bottom.y;
            }
            var read = new Vector3[4];
            ((RectTransform)view.Pager.NextButton.transform).GetWorldCorners(read);
            var prep = new Vector3[4];
            ((RectTransform)view.CompletePrepButton.transform).GetWorldCorners(prep);
            if (view.Pager.NextButton.gameObject.activeInHierarchy)
                Assert.That(view.Panel.InverseTransformPoint(read[0]).y,
                    Is.GreaterThan(view.Panel.InverseTransformPoint(prep[1]).y),
                    "Turning a chart page stays physically separate from preparation.");
        }

        private static string ReadChartPages(M13DepartureRiskView view, Canvas canvas, string state)
        {
            var pager = view.Pager;
            var read = new System.Text.StringBuilder();
            for (int i = 0, count = pager.PageCount; i < count; i++)
            {
                pager.RevealPage();
                Assert.That(pager.PageIndex, Is.EqualTo(i));
                Canvas.ForceUpdateCanvases();
                var text = pager.PageText;
                Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(text.rectTransform.rect.height + 1f));
                read.Append(text.text);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                    $"m13-chart-lamp-{state}-320x568-p{i + 1}", 320, 568);
                if (!pager.HasMorePages)
                    break;
                Assert.That(pager.NextButton.IsInteractable(), Is.True);
                pager.NextButton.onClick.Invoke();
            }
            return Compact(read.ToString());
        }

        private static string Compact(string text) =>
            System.Text.RegularExpressions.Regex.Replace(text, @"\s+", "");
    }
}
