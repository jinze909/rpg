using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgPartyVitalsRibbonDirectorTests
    {
        private GameObject host;
        private RpgPartyVitalsRibbonDirector director;
        private string previousLanguage;

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            host = new GameObject("TestPartyVitalsRibbonDirector");
            director = host.AddComponent<RpgPartyVitalsRibbonDirector>();
        }

        [TearDown]
        public void TearDown()
        {
            if (director != null)
            {
                director.CleanupVisuals();
            }

            if (host != null)
            {
                Object.DestroyImmediate(host);
            }

            RpgUiLocalization.SetLanguage(
                string.IsNullOrEmpty(previousLanguage) ? RpgUiLocalization.Chinese : previousLanguage);
        }

        [Test]
        public void AdvanceSimulationWithoutSetVitals_KeepsRibbonInactiveAndSkipsCanvasBuild()
        {
            director.AdvanceSimulation(0.05f, 1280f, 720f);

            Assert.That(director.OverlayCanvas, Is.Null);
            Assert.That(director.CurrentAlpha, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void OverlayCanvas_IsNonBlockingAndUsesPointFilteredPixelGlyphs()
        {
            director.SetVitals(80, 100, 30, 40);
            director.AdvanceSimulation(0.05f, 1280f, 720f);

            Assert.That(director.OverlayCanvas, Is.Not.Null);
            Assert.That(director.OverlayCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(director.OverlayCanvas.isRootCanvas, Is.True);
            Assert.That(director.OverlayCanvas.sortingOrder, Is.EqualTo(155));
            Assert.That(director.OverlayCanvas.GetComponent<GraphicRaycaster>(), Is.Null);

            Graphic[] graphics = director.OverlayCanvas.GetComponentsInChildren<Graphic>(includeInactive: true);
            Assert.That(graphics.Length, Is.GreaterThan(0));
            foreach (Graphic graphic in graphics)
            {
                Assert.That(graphic.raycastTarget, Is.False, $"Graphic {graphic.name} must not block raycasts.");
            }

            Assert.That(director.HeartTexture, Is.Not.Null);
            Assert.That(director.HeartTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(director.BellTexture, Is.Not.Null);
            Assert.That(director.BellTexture.filterMode, Is.EqualTo(FilterMode.Point));
        }

        [Test]
        public void Labels_RespectSingleInterfaceLanguageWithoutMixing()
        {
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            director.SetVitals(75, 100, 22, 40);
            director.AdvanceSimulation(0.02f, 1280f, 720f);

            Assert.That(director.ActorLabelText, Is.EqualTo("林潮"));
            Assert.That(director.HpLabelText, Does.Contain("生命 75/100"));
            Assert.That(director.HpLabelText, Does.Not.Contain("HP"));
            Assert.That(director.ResonanceLabelText, Does.Contain("共鸣 22/40"));
            Assert.That(director.ResonanceLabelText, Does.Not.Contain("RES"));

            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            director.AdvanceSimulation(0.02f, 1280f, 720f);

            Assert.That(director.ActorLabelText, Is.EqualTo("Lin Chao"));
            Assert.That(director.HpLabelText, Does.Contain("HP 75/100"));
            Assert.That(director.HpLabelText, Does.Not.Contain("生命"));
            Assert.That(director.ResonanceLabelText, Does.Contain("RES 22/40"));
            Assert.That(director.ResonanceLabelText, Does.Not.Contain("共鸣"));
        }

        [Test]
        public void DamageAndHeal_AnimateTrailingBarLowHpPulseAndHealFlash()
        {
            director.SetVitals(100, 100, 40, 40);
            director.AdvanceSimulation(0.05f, 1280f, 720f);
            Assert.That(director.TrailingHpRatio, Is.EqualTo(1f).Within(0.001f));
            Assert.That(director.IsLowHpActive, Is.False);

            director.SetVitals(20, 100, 30, 40);
            Assert.That(director.DisplayedHpRatio, Is.EqualTo(0.2f).Within(0.001f));
            Assert.That(director.TrailingHpRatio, Is.GreaterThan(0.95f));
            Assert.That(director.IsLowHpActive, Is.True);

            for (int i = 0; i < 20; i++)
            {
                director.AdvanceSimulation(0.1f, 1280f, 720f);
            }

            Assert.That(director.TrailingHpRatio, Is.EqualTo(0.2f).Within(0.01f));

            director.SetVitals(60, 100, 35, 40);
            Assert.That(director.HealFlashRemaining, Is.GreaterThan(0f));
            Assert.That(director.IsLowHpActive, Is.False);
        }

        [Test]
        public void PortraitViewportAndNonFiniteInputs_ClampSafelyAndCleanupDestroysCanvas()
        {
            director.SetVitals(64, 100, 18, 40);
            director.AdvanceSimulation(float.NaN, 320f, 800f);

            Assert.That(director.PanelRect, Is.Not.Null);
            Assert.That(director.PanelRect.sizeDelta.x, Is.LessThanOrEqualTo(292f));
            Assert.That(director.PanelRect.sizeDelta.x, Is.GreaterThanOrEqualTo(136f));

            director.AdvanceSimulation(float.PositiveInfinity, float.NaN, float.NegativeInfinity);
            Assert.That(float.IsNaN(director.DisplayedHpRatio), Is.False);
            Assert.That(float.IsNaN(director.CurrentAlpha), Is.False);

            director.CleanupVisuals();
            Assert.That(director.OverlayCanvas, Is.Null);
            Assert.That(director.HeartTexture, Is.Null);
            Assert.That(director.BellTexture, Is.Null);
        }

        [Test]
        public void CleanupVisuals_IsIdempotentAndDestroysCanvasImmediatelyOutsidePlayMode()
        {
            director.SetVitals(70, 100, 25, 40);
            Canvas createdCanvas = director.OverlayCanvas;
            Texture2D createdHeart = director.HeartTexture;
            Texture2D createdBell = director.BellTexture;

            Assert.That(createdCanvas, Is.Not.Null);
            Assert.That(createdHeart, Is.Not.Null);
            Assert.That(createdBell, Is.Not.Null);

            director.CleanupVisuals();

            Assert.That(createdCanvas == null, Is.True);
            Assert.That(createdHeart == null, Is.True);
            Assert.That(createdBell == null, Is.True);
            Assert.DoesNotThrow(() => director.CleanupVisuals());
        }
    }
}
