using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveUiArtSkinOverhaulTests
    {
        [Test]
        public void SkinButton_ReplacesFlatColorRectWithPointFilteredSlicedBrassFrame_WithoutBreakingRaycastOrTint()
        {
            var root = new GameObject("UiSkinButtonTestRoot", typeof(RectTransform), typeof(Canvas));
            try
            {
                var btnGo = new GameObject("TestTitleButton", typeof(RectTransform), typeof(Image), typeof(Button));
                btnGo.transform.SetParent(root.transform, false);
                var rect = btnGo.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(240f, 44f);
                rect.anchoredPosition = new Vector2(0f, -20f);

                var image = btnGo.GetComponent<Image>();
                image.color = new Color(0.18f, 0.22f, 0.28f, 0.95f);
                var button = btnGo.GetComponent<Button>();
                button.targetGraphic = image;
                Color initialRendererColor = image.canvasRenderer.GetColor();

                bool skinned = RpgLiveUiArtSkinOverhaul.SkinButton(button);
                Assert.That(skinned, Is.True);
                Assert.That(image.sprite, Is.Not.Null);
                Assert.That(image.type, Is.EqualTo(Image.Type.Sliced));
                Assert.That(image.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));

                // Must preserve exact button geometry and ColorTint state.
                Assert.That(rect.sizeDelta, Is.EqualTo(new Vector2(240f, 44f)));
                Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2(0f, -20f)));
                Assert.That(image.canvasRenderer.GetColor(), Is.EqualTo(initialRendererColor));

                // Decorative rim and focus overlays must never block UI raycasts.
                Transform rim = btnGo.transform.Find(RpgLiveUiArtSkinOverhaul.ButtonRimName);
                Transform focusRim = btnGo.transform.Find(RpgLiveUiArtSkinOverhaul.FocusGlowName);
                Transform cursor = btnGo.transform.Find(RpgLiveUiArtSkinOverhaul.FocusCursorName);
                Assert.That(rim, Is.Not.Null);
                Assert.That(focusRim, Is.Not.Null);
                Assert.That(cursor, Is.Not.Null);
                Assert.That(rim.GetComponent<Image>().raycastTarget, Is.False);
                Assert.That(focusRim.GetComponent<Image>().raycastTarget, Is.False);
                Assert.That(cursor.GetComponent<Image>().raycastTarget, Is.False);

                // Calling twice is idempotent.
                Assert.That(RpgLiveUiArtSkinOverhaul.SkinButton(button), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FocusOrnament_TogglesGoldenRimAndPixelCursorOnHoverAndSelect()
        {
            var root = new GameObject("UiFocusTestRoot", typeof(RectTransform), typeof(Canvas));
            try
            {
                var btnGo = new GameObject("FocusTestButton", typeof(RectTransform), typeof(Image), typeof(Button));
                btnGo.transform.SetParent(root.transform, false);
                var button = btnGo.GetComponent<Button>();
                button.targetGraphic = btnGo.GetComponent<Image>();

                RpgLiveUiArtSkinOverhaul.SkinButton(button);
                var ornament = btnGo.GetComponent<RpgLiveButtonFocusOrnament>();
                var focusRim = btnGo.transform.Find(RpgLiveUiArtSkinOverhaul.FocusGlowName).GetComponent<Image>();
                var cursor = btnGo.transform.Find(RpgLiveUiArtSkinOverhaul.FocusCursorName).GetComponent<Image>();

                Assert.That(ornament.IsHighlighted, Is.False);
                Assert.That(focusRim.enabled, Is.False);
                Assert.That(cursor.enabled, Is.False);

                ornament.OnSelect(null);
                Assert.That(ornament.IsHighlighted, Is.True);
                Assert.That(focusRim.enabled, Is.True);
                Assert.That(cursor.enabled, Is.True);

                ornament.OnDeselect(null);
                Assert.That(ornament.IsHighlighted, Is.False);
                Assert.That(focusRim.enabled, Is.False);
                Assert.That(cursor.enabled, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FocusCursor_ScalesForTallPortraitButtons_AndResizesBackForDesktop()
        {
            RpgLiveButtonFocusOrnament.ComputeCursorMetrics(
                new Rect(0f, 0f, 326f, 46f), out float desktopSize, out float desktopBaseX, out float desktopBob);
            Assert.That(desktopSize, Is.EqualTo(12f));
            Assert.That(desktopBaseX, Is.EqualTo(11f));
            Assert.That(desktopBob, Is.EqualTo(2f));

            RpgLiveButtonFocusOrnament.ComputeCursorMetrics(
                new Rect(0f, 0f, 700f, 134f), out float portraitSize, out float portraitBaseX, out float portraitBob);
            Assert.That(portraitSize, Is.EqualTo(34f));
            Assert.That(portraitBaseX, Is.EqualTo(31f));
            Assert.That(portraitBob, Is.EqualTo(6f));

            RpgLiveButtonFocusOrnament.ComputeCursorMetrics(
                new Rect(0f, 0f, 120f, 100f), out float narrowSize, out _, out _);
            Assert.That(narrowSize, Is.LessThanOrEqualTo(16f));

            var root = new GameObject("UiFocusPortraitScaleRoot", typeof(RectTransform), typeof(Canvas));
            try
            {
                var btnGo = new GameObject("PauseRowButton", typeof(RectTransform), typeof(Image), typeof(Button));
                btnGo.transform.SetParent(root.transform, false);
                var btnRect = btnGo.GetComponent<RectTransform>();
                btnRect.sizeDelta = new Vector2(326f, 46f);
                var button = btnGo.GetComponent<Button>();
                button.targetGraphic = btnGo.GetComponent<Image>();

                RpgLiveUiArtSkinOverhaul.SkinButton(button);
                var ornament = btnGo.GetComponent<RpgLiveButtonFocusOrnament>();
                var cursorRect = btnGo.transform.Find(RpgLiveUiArtSkinOverhaul.FocusCursorName)
                    .GetComponent<RectTransform>();

                ornament.OnSelect(null);
                Assert.That(cursorRect.sizeDelta, Is.EqualTo(new Vector2(12f, 12f)));

                // Simulate portrait phone resize (e.g. M00 pause 700x134 row).
                btnRect.sizeDelta = new Vector2(700f, 134f);
                ornament.OnSelect(null);
                Assert.That(cursorRect.sizeDelta, Is.EqualTo(new Vector2(34f, 34f)));
                Assert.That(cursorRect.anchoredPosition.x, Is.InRange(25f, 37f));

                // Rotate back to desktop 16:9 size.
                btnRect.sizeDelta = new Vector2(326f, 46f);
                ornament.OnSelect(null);
                Assert.That(cursorRect.sizeDelta, Is.EqualTo(new Vector2(12f, 12f)));
                Assert.That(cursorRect.anchoredPosition.x, Is.InRange(9f, 13f));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SkinPanelImage_UpgradesNamedMenuPanels_WhileSkippingFullScreenBackdropsAndSmallDots()
        {
            var root = new GameObject("UiPanelTestRoot", typeof(RectTransform), typeof(Canvas));
            try
            {
                var panelGo = new GameObject("TitleMenuPanel", typeof(RectTransform), typeof(Image));
                panelGo.transform.SetParent(root.transform, false);
                var panelRect = panelGo.GetComponent<RectTransform>();
                panelRect.sizeDelta = new Vector2(320f, 180f);
                var panelImg = panelGo.GetComponent<Image>();
                panelImg.color = new Color(0.10f, 0.12f, 0.16f, 0.88f);

                Assert.That(RpgLiveUiArtSkinOverhaul.SkinPanelImage(panelImg), Is.True);
                Assert.That(panelImg.sprite, Is.Not.Null);
                Assert.That(panelImg.type, Is.EqualTo(Image.Type.Sliced));
                Assert.That(panelGo.transform.Find(RpgLiveUiArtSkinOverhaul.PanelFrameName), Is.Not.Null);

                // Full-screen dark backdrop must never be framed.
                var backdropGo = new GameObject("EchoWell entry backdrop", typeof(RectTransform), typeof(Image));
                backdropGo.transform.SetParent(root.transform, false);
                var bdRect = backdropGo.GetComponent<RectTransform>();
                bdRect.anchorMin = Vector2.zero;
                bdRect.anchorMax = Vector2.one;
                bdRect.offsetMin = Vector2.zero;
                bdRect.offsetMax = Vector2.zero;
                var bdImg = backdropGo.GetComponent<Image>();
                bdImg.color = new Color(0.05f, 0.06f, 0.09f, 0.95f);

                Assert.That(RpgLiveUiArtSkinOverhaul.SkinPanelImage(bdImg), Is.False);
                Assert.That(bdImg.sprite, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SkinButton_SkipsButtonsInsideExcludedBackdropOrDirectorHierarchies()
        {
            var root = new GameObject("EchoWell entry backdrop", typeof(RectTransform), typeof(Canvas));
            try
            {
                var btnGo = new GameObject("BackdropNestedBtn", typeof(RectTransform), typeof(Image), typeof(Button));
                btnGo.transform.SetParent(root.transform, false);
                var button = btnGo.GetComponent<Button>();
                button.targetGraphic = btnGo.GetComponent<Image>();

                Assert.That(RpgLiveUiArtSkinOverhaul.SkinButton(button), Is.False);
                Assert.That(btnGo.GetComponent<Image>().sprite, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
