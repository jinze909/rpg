using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class SoundwellTitleBackdropVisualTests
    {
        [Test]
        public void Build_CreatesLayeredNightLightingReflectionsAndEmbers_OnNestedCanvas()
        {
            var host = new GameObject("TitleBackdropTestCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                RectTransform root = SoundwellTitleBackdrop.Build(host.transform, null);
                Assert.IsNotNull(root);
                Assert.IsNotNull(root.GetComponent<Canvas>(), "Backdrop should keep a nested Canvas to isolate menu text batches.");
                Assert.IsNotNull(root.GetComponent<SoundwellTitleBackdropMotion>());

                Assert.IsNotNull(root.Find("Soundwell entry moon halo"));
                Assert.IsNotNull(root.Find("Soundwell entry moon corona"));
                Assert.IsNotNull(root.Find("Soundwell entry tower beacon glow"));
                Assert.IsNotNull(root.Find("Soundwell entry town hearth glow"));
                Assert.IsNotNull(root.Find("Soundwell entry town reflection 0"));
                Assert.IsNotNull(root.Find("Soundwell entry ember 0"));
                Assert.IsNotNull(root.Find("Soundwell entry star sparkle 0"));

                Graphic[] graphics = root.GetComponentsInChildren<Graphic>(true);
                Assert.Greater(graphics.Length, 80);
                foreach (Graphic graphic in graphics)
                    Assert.IsFalse(graphic.raycastTarget, graphic.name + " should not intercept title menu raycasts.");

                bool hasWarmStar = false;
                bool hasCoolStar = false;
                for (int i = 0; i < 64; i++)
                {
                    Transform starTransform = root.Find("Soundwell entry star " + i);
                    Assert.IsNotNull(starTransform);
                    Color c = starTransform.GetComponent<Image>().color;
                    if (c.r > c.b + 0.05f)
                        hasWarmStar = true;
                    if (c.b > c.r + 0.05f)
                        hasCoolStar = true;
                }
                Assert.IsTrue(hasWarmStar, "Night sky should include warm-tinted stars for color temperature variety.");
                Assert.IsTrue(hasCoolStar, "Night sky should include cool-tinted stars for color temperature variety.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Motion_SampleAt_AnimatesLightingReflectionsAndEmbersDeterministically()
        {
            var host = new GameObject("TitleBackdropMotionTestCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                RectTransform root = SoundwellTitleBackdrop.Build(host.transform, null);
                var motion = root.GetComponent<SoundwellTitleBackdropMotion>();
                var ember = root.Find("Soundwell entry ember 0").GetComponent<Image>();
                var reflection = root.Find("Soundwell entry town reflection 3").GetComponent<Image>();
                var towerGlow = root.Find("Soundwell entry tower beacon glow").GetComponent<RawImage>();

                motion.SampleAt(0f);
                Vector2 emberAnchor0 = ember.rectTransform.anchorMin;
                float towerAlpha0 = towerGlow.canvasRenderer.GetAlpha();

                motion.SampleAt(2.35f);
                Vector2 emberAnchor1 = ember.rectTransform.anchorMin;
                float towerAlpha1 = towerGlow.canvasRenderer.GetAlpha();
                float reflectionAlpha1 = reflection.canvasRenderer.GetAlpha();

                Assert.AreNotEqual(emberAnchor0, emberAnchor1, "Embers should drift across unscaled time.");
                Assert.AreNotEqual(towerAlpha0, towerAlpha1, "Bell-tower beacon glow should breathe across unscaled time.");
                Assert.GreaterOrEqual(reflectionAlpha1, 0f);
                Assert.LessOrEqual(reflectionAlpha1, 1f);
                Assert.IsFalse(float.IsNaN(emberAnchor1.x) || float.IsNaN(emberAnchor1.y));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Build_WithDefaultArtManifest_AddsLanternCoreAndWaterReflections()
        {
            var host = new GameObject("TitleBackdropArtTestCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
                RectTransform root = SoundwellTitleBackdrop.Build(host.transform, art);
                if (art != null && art.OfficialVoyageDeck != null)
                {
                    Assert.IsNotNull(root.Find("Soundwell entry lantern core"));
                    Assert.IsNotNull(root.Find("Soundwell entry lantern reflection 0"));
                    Assert.IsNotNull(root.Find("Soundwell entry lantern reflection 4"));

                    var motion = root.GetComponent<SoundwellTitleBackdropMotion>();
                    var boat = root.Find("Soundwell entry boat").GetComponent<Image>();
                    var core = root.Find("Soundwell entry lantern core").GetComponent<RawImage>();
                    motion.SampleAt(0f);
                    float boatY0 = boat.rectTransform.anchoredPosition.y;
                    float coreY0 = core.rectTransform.anchoredPosition.y;
                    motion.SampleAt(1.4f);
                    float boatY1 = boat.rectTransform.anchoredPosition.y;
                    float coreY1 = core.rectTransform.anchoredPosition.y;
                    Assert.AreEqual(boatY1 - boatY0, coreY1 - coreY0, 0.01f, "Lantern core should bob in sync with the boat.");
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
