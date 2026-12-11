using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class CombatLockBreakHudViewTests
    {
        [Test]
        public void EchoWellHudShowsPartialMitigationAndBrokenEscapeWindow()
        {
            var root = new GameObject("EchoWell lock-break HUD test");
            var tracker = new EchoWellAcousticBreakTracker(startingMomentum: 1);
            string prevLang = RpgUiLocalization.Language;
            CombatLockBreakHudView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view = new CombatLockBreakHudView(root.transform, tracker);
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(1f));
                Assert.That(view.Panel.sizeDelta.y, Is.LessThan(70f));
                Assert.That(root.GetComponentInChildren<GraphicRaycaster>(), Is.Null,
                    "Visual-only HUD must not intercept ORK battle clicks.");
                Assert.That(view.ObjectiveLabel.text, Does.Contain("2/2"));
                Assert.That(view.LocksLabel.text, Does.Contain("湿布消音"));
                Assert.That(view.LocksLabel.text, Does.Contain("铜铃诱敌"));

                Assert.That(tracker.ApplyAcousticCounter(CombatLockKind.WetClothMuffle), Is.True);
                view.Refresh();
                Assert.That(view.ObjectiveLabel.text, Does.Contain("1/2"));
                Assert.That(view.LocksLabel.text, Does.Contain("25%"));

                Assert.That(tracker.ApplyAcousticCounter(CombatLockKind.DecoyBellRing, momentumCost: 1), Is.True);
                view.Refresh();
                Assert.That(view.ObjectiveLabel.text, Does.Contain("BREAK"));
                Assert.That(view.LocksLabel.text, Does.Contain("已破锁"));
                Assert.That(view.MomentumLabel.text, Does.Contain("0/3"));

                // Switching language refreshes the HUD without a manual Refresh.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(view.LocksLabel.text, Does.Contain("LOCKS BROKEN"));
                Assert.That(view.MomentumLabel.text, Does.Contain("Momentum"));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NullArgumentsRejectedAndParentTeardownDisposesCleanly()
        {
            var root = new GameObject("Lock-break HUD teardown");
            var tracker = new EchoWellAcousticBreakTracker();
            CombatLockBreakHudView view = null;
            try
            {
                Assert.Throws<ArgumentNullException>(() =>
                    new CombatLockBreakHudView(null, tracker));
                Assert.Throws<ArgumentNullException>(() =>
                    new CombatLockBreakHudView(root.transform, null));
                Assert.That(root.transform.childCount, Is.Zero);

                view = new CombatLockBreakHudView(root.transform, tracker);
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));

                UnityEngine.Object.DestroyImmediate(root);
                root = null;
                Assert.DoesNotThrow(() => view.Refresh());
                Assert.That(view.IsDisposed, Is.True);
            }
            finally
            {
                view?.Dispose();
                if (root != null)
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChineseNarrowPortraitStacksReadableLockBreakRowsAndRestoresLandscape()
        {
            AssertNarrowPortraitHudLayout(RpgUiLocalization.Chinese, "zh");
        }

        [Test]
        public void EnglishNarrowPortraitStacksReadableLockBreakRowsAndRestoresLandscape()
        {
            AssertNarrowPortraitHudLayout(RpgUiLocalization.English, "en");
        }

        private static void AssertNarrowPortraitHudLayout(string language, string suffix)
        {
            var root = new GameObject("EchoWell lock-break HUD portrait " + suffix);
            var tracker = new EchoWellAcousticBreakTracker(startingMomentum: 1);
            string prevLang = RpgUiLocalization.Language;
            CombatLockBreakHudView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                view = new CombatLockBreakHudView(root.transform, tracker);
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                Assert.That(canvas, Is.Not.Null);
                Assert.That(root.GetComponentInChildren<GraphicRaycaster>(), Is.Null);

                // Active locks state on narrow portrait (320x800).
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(920f, 248f)));
                Assert.That(view.Panel.anchoredPosition, Is.EqualTo(new Vector2(0f, -146f)));
                AssertPortraitLabelsFitWithoutOverlap(view);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "combat-lock-break-hud-portrait-active-" + suffix, 320, 800);

                // Partial mitigation + broken state on narrow portrait (longest objective line).
                Assert.That(tracker.ApplyAcousticCounter(CombatLockKind.WetClothMuffle), Is.True);
                view.Refresh();
                AssertPortraitLabelsFitWithoutOverlap(view);

                Assert.That(tracker.ApplyAcousticCounter(CombatLockKind.DecoyBellRing, momentumCost: 1), Is.True);
                view.Refresh();
                AssertPortraitLabelsFitWithoutOverlap(view);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "combat-lock-break-hud-portrait-broken-" + suffix, 320, 800);

                // Restore 16:9 legacy layout and verify exact legacy metrics.
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(780f, 58f)));
                Assert.That(view.Panel.anchoredPosition, Is.EqualTo(new Vector2(0f, -44f)));
                Assert.That(view.ObjectiveLabel.fontSize, Is.EqualTo(14));
                Assert.That(view.ObjectiveLabel.resizeTextForBestFit, Is.True);
                Assert.That(view.MomentumLabel.fontSize, Is.EqualTo(14));
                Assert.That(view.MomentumLabel.resizeTextForBestFit, Is.True);
                Assert.That(view.MomentumLabel.alignment, Is.EqualTo(TextAnchor.MiddleRight));
                Assert.That(view.LocksLabel.fontSize, Is.EqualTo(13));
                Assert.That(view.LocksLabel.resizeTextForBestFit, Is.True);
                RpgFrameCapture.CaptureOverlayCanvasAt(
                    canvas, "combat-lock-break-hud-legacy-layout-" + suffix, 960, 540);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertPortraitLabelsFitWithoutOverlap(CombatLockBreakHudView view)
        {
            Canvas.ForceUpdateCanvases();
            var labels = new[] { view.MomentumLabel, view.ObjectiveLabel, view.LocksLabel };
            var expectedSizes = new[] { 30, 29, 28 };
            Rect panelRect = view.Panel.rect;
            var bounds = new Bounds[labels.Length];
            using (var generator = new TextGenerator())
            {
                for (int i = 0; i < labels.Length; i++)
                {
                    Text label = labels[i];
                    Assert.That(label.fontSize, Is.EqualTo(expectedSizes[i]));
                    Assert.That(label.resizeTextForBestFit, Is.False);
                    bounds[i] = RectTransformUtility.CalculateRelativeRectTransformBounds(
                        view.Panel, label.rectTransform);
                    Assert.That(panelRect.Contains(bounds[i].min, true) &&
                        panelRect.Contains(bounds[i].max, true), Is.True,
                        label.name + " must stay inside portrait HUD panel.");

                    var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = label.fontSize;
                    settings.scaleFactor = 1f;
                    Assert.That(generator.GetPreferredHeight(label.text, settings),
                        Is.LessThanOrEqualTo(label.rectTransform.rect.height + 0.5f),
                        label.name + " text must fit without vertical clipping.");

                    for (int j = 0; j < i; j++)
                        Assert.That(bounds[i].Intersects(bounds[j]), Is.False,
                            "Portrait HUD rows must not overlap.");
                }
            }
        }
    }
}
