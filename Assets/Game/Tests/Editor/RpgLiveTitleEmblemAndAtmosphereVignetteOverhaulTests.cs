using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveTitleEmblemAndAtmosphereVignetteOverhaulTests
    {
        [Test]
        public void EnhanceTitleHeading_AddsShadowOutlineAndPointFilteredBrassCrest_AndIsIdempotent()
        {
            var root = new GameObject("TitleHeadingTestRoot", typeof(RectTransform), typeof(Canvas));
            try
            {
                var titleGo = new GameObject("Soundwell entry title", typeof(RectTransform), typeof(Text));
                titleGo.transform.SetParent(root.transform, false);
                var text = titleGo.GetComponent<Text>();
                text.fontSize = 36;
                text.text = "归来";

                Assert.That(RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul.IsTitleLogoHeading(text), Is.True);
                Assert.That(RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul.EnhanceTitleHeading(text), Is.True);

                Assert.That(titleGo.GetComponent<Shadow>(), Is.Not.Null);
                Assert.That(titleGo.GetComponent<Outline>(), Is.Not.Null);

                Transform crest = titleGo.transform.Find(RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul.TitleCrestName);
                Assert.That(crest, Is.Not.Null);
                var crestImg = crest.GetComponent<Image>();
                Assert.That(crestImg.raycastTarget, Is.False);
                Assert.That(crestImg.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));

                // Second call must be idempotent.
                Assert.That(RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul.EnhanceTitleHeading(text), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RealEntryBuildsOneHeadingEligibleForTheTitleCrest()
        {
            var root = new GameObject("Entry crest integration test");
            bool entryWasActive = SoundwellInputAdapter.IsEntryContextActive;
            bool uiWasActive = SoundwellInputAdapter.IsUiContextActive;
            try
            {
                var entry = root.AddComponent<SoundwellEntrance>();
                if (root.transform.Find("Soundwell entry prompt") == null)
                    typeof(SoundwellEntrance).GetMethod("Awake",
                        BindingFlags.Instance | BindingFlags.NonPublic).Invoke(entry, null);
                var candidates = root.GetComponentsInChildren<Text>(true).Where(
                    RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul.IsTitleLogoHeading).ToArray();
                Assert.That(candidates.Length, Is.EqualTo(1));
                Assert.That(candidates[0].name, Is.EqualTo("Soundwell entry title heading"));
                Assert.That(RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul.EnhanceTitleHeading(candidates[0]), Is.True);
                var crest = candidates[0].transform.Find(RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul.TitleCrestName) as RectTransform;
                Assert.That(crest, Is.Not.Null);
                Assert.That(crest.anchorMin.y, Is.EqualTo(1f));
                Assert.That(crest.anchoredPosition.y - crest.sizeDelta.y / 2f, Is.GreaterThan(0f),
                    "Leave the subtitle area below the heading untouched.");
            }
            finally
            {
                Object.DestroyImmediate(root);
                if (entryWasActive) SoundwellInputAdapter.SetEntryContext();
                else if (uiWasActive) SoundwellInputAdapter.SetUiContext();
                else SoundwellInputAdapter.SetGameplayContext();
            }
        }

        [Test]
        public void IsTitleLogoHeading_SkipsButtonLabelsAndSmallSubtitles()
        {
            var root = new GameObject("TitleFilterTestRoot", typeof(RectTransform), typeof(Canvas));
            try
            {
                var btnGo = new GameObject("TitleButton", typeof(RectTransform), typeof(Image), typeof(Button));
                btnGo.transform.SetParent(root.transform, false);
                var btnTextGo = new GameObject("Title", typeof(RectTransform), typeof(Text));
                btnTextGo.transform.SetParent(btnGo.transform, false);
                var btnText = btnTextGo.GetComponent<Text>();
                btnText.fontSize = 32;

                var subGo = new GameObject("Title subtitle", typeof(RectTransform), typeof(Text));
                subGo.transform.SetParent(root.transform, false);
                var subText = subGo.GetComponent<Text>();
                subText.fontSize = 28;

                Assert.That(RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul.IsTitleLogoHeading(btnText), Is.False);
                Assert.That(RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul.IsTitleLogoHeading(subText), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ExplorationVignette_StartsHidden_UsesNonBlockingCanvas_AndTogglesCleanly()
        {
            var hostGo = new GameObject("VignetteHostTest");
            try
            {
                var overhaul = hostGo.AddComponent<RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul>();
                overhaul.EnsureVignetteOverlay();

                Assert.That(overhaul.VignetteCanvas, Is.Not.Null);
                Assert.That(overhaul.VignetteCanvas.sortingOrder,
                    Is.EqualTo(RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul.VignetteSortingOrder));
                Assert.That(overhaul.VignetteCanvas.GetComponent<RectTransform>(), Is.Not.Null);
                Assert.That(overhaul.VignetteCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
                Assert.That(overhaul.IsVignetteVisible, Is.False);

                overhaul.SetExplorationVignetteState(true, RpgLiveAtmosphereMood.MineCampAmber);
                Assert.That(overhaul.IsVignetteVisible, Is.True);

                RawImage raw = overhaul.VignetteCanvas.GetComponentInChildren<RawImage>(true);
                Assert.That(raw.raycastTarget, Is.False);
                Assert.That(raw.texture.filterMode, Is.EqualTo(FilterMode.Point));

                overhaul.SetExplorationVignetteState(false, RpgLiveAtmosphereMood.HarborNightDusk);
                Assert.That(overhaul.IsVignetteVisible, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void ResolveMood_MapsRegionSceneNamesDeterministically()
        {
            Assert.That(RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul.ResolveMood("M06MineCamp"),
                Is.EqualTo(RpgLiveAtmosphereMood.MineCampAmber));
            Assert.That(RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul.ResolveMood("LinchaoSquare"),
                Is.EqualTo(RpgLiveAtmosphereMood.LinchaoTwilight));
            Assert.That(RpgLiveTitleEmblemAndAtmosphereVignetteOverhaul.ResolveMood("SoundwellHarbor"),
                Is.EqualTo(RpgLiveAtmosphereMood.HarborNightDusk));
        }
    }
}
