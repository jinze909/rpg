using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapBestiaryHudPanelPortraitTests
    {
        [Test]
        public void BestiaryHudPanel_NarrowPortraitLayout_FitsRowsDetailEmptyStateAndRestoresLegacy()
        {
            var root = new GameObject("BestiaryNarrowPortraitLayout");
            string oldLocale = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapBestiaryHudPanel(root.transform, boot))
                {
                    var facade = boot.Driver.Facade;
                    var dossiers = facade.ThreatCodex.BuildMapDossiers(facade.Session.Host.Layout);
                    Assert.Greater(dossiers.Count, 0);

                    var canvas = root.transform.Find("MapBestiaryHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("BestiaryModalBox").GetComponent<RectTransform>();
                    var header = modal.Find("HeaderLabel").GetComponent<Text>();
                    var detail = modal.Find("DetailLabel").GetComponent<Text>();
                    var rows = modal.Find("DossierRows").GetComponent<RectTransform>();
                    var empty = modal.Find("EmptyDossierLabel").GetComponent<Text>();
                    var filterBtn = modal.Find("ToggleUnstudiedFilterButton").GetComponent<RectTransform>();
                    var tierBtn = modal.Find("CycleDossierTierButton").GetComponent<RectTransform>();
                    var closeBtn = modal.Find("CloseBestiaryButton").GetComponent<RectTransform>();

                    Assert.IsTrue(panel.Show());
                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Canvas.ForceUpdateCanvases();

                    Assert.IsTrue(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(new Vector2(916f, 2160f), modal.sizeDelta);
                    Assert.AreEqual(34, header.fontSize);
                    Assert.AreEqual(30, detail.fontSize);
                    Assert.AreEqual(32, empty.fontSize);
                    Assert.Greater(filterBtn.anchorMin.y, closeBtn.anchorMax.y);
                    Assert.Greater(tierBtn.anchorMin.y, closeBtn.anchorMax.y);
                    Assert.Less(filterBtn.anchorMax.x, tierBtn.anchorMin.x);
                    Assert.AreEqual(0.04f, closeBtn.anchorMin.x, 0.001f);
                    Assert.AreEqual(0.96f, closeBtn.anchorMax.x, 0.001f);

                    float previousBottom = 0f;
                    foreach (Transform child in rows)
                    {
                        if (!child.gameObject.activeInHierarchy)
                            continue;
                        var rect = child.GetComponent<RectTransform>();
                        Assert.LessOrEqual(rect.anchoredPosition.y, previousBottom + 0.1f, child.name);
                        previousBottom = rect.anchoredPosition.y - rect.rect.height;
                        Assert.GreaterOrEqual(previousBottom, -rows.rect.height - 0.1f, child.name);
                        var rowTitle = child.Find("Title").GetComponent<Text>();
                        var rowDetail = child.Find("Detail").GetComponent<Text>();
                        var studyButton = child.Find("StudyButton").GetComponent<RectTransform>();
                        var studyBtnText = child.Find("StudyButton/Text").GetComponent<Text>();
                        Assert.AreEqual(36, rowTitle.fontSize, child.name);
                        Assert.AreEqual(28, rowDetail.fontSize, child.name);
                        Assert.AreEqual(30, studyBtnText.fontSize, child.name);
                        var scaler = canvas.GetComponent<CanvasScaler>();
                        Assert.AreEqual(CanvasScaler.ScreenMatchMode.Expand, scaler.screenMatchMode);
                        float nativeScale = Mathf.Min(320f / scaler.referenceResolution.x,
                            800f / scaler.referenceResolution.y);
                        Assert.GreaterOrEqual(studyButton.rect.height * nativeScale, 44f, child.name);
                        Assert.GreaterOrEqual(studyButton.rect.width * nativeScale, 44f, child.name);
                        Assert.LessOrEqual(studyBtnText.preferredHeight,
                            studyBtnText.rectTransform.rect.height + 1f, studyBtnText.text);
                        if (studyButton.GetComponent<Button>().interactable)
                        {
                            StringAssert.StartsWith("研读\n+", studyBtnText.text);
                            StringAssert.EndsWith("盐银", studyBtnText.text);
                            var generator = new TextGenerator();
                            Assert.IsTrue(generator.Populate(studyBtnText.text,
                                studyBtnText.GetGenerationSettings(studyBtnText.rectTransform.rect.size)));
                            Assert.AreEqual(2, generator.lineCount, "Action and reward should each fit one line.");
                        }
                        Assert.AreEqual(FontStyle.Bold, rowTitle.fontStyle, child.name);
                        StringAssert.Contains("弱点：", rowDetail.text);
                        StringAssert.Contains("推荐补给：", rowDetail.text);
                        Assert.Greater(rowTitle.rectTransform.anchorMin.y, rowDetail.rectTransform.anchorMax.y);
                        Assert.Less(rowTitle.rectTransform.anchorMax.x, studyButton.anchorMin.x);
                        Assert.Less(rowDetail.rectTransform.anchorMax.x, studyButton.anchorMin.x);
                        Assert.LessOrEqual(rowTitle.preferredHeight, rowTitle.rectTransform.rect.height + 1f, rowTitle.text);
                        Assert.LessOrEqual(rowDetail.preferredHeight, rowDetail.rectTransform.rect.height + 1f, rowDetail.text);
                    }

                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-bestiary-portrait-list-zh", 320, 800);

                    // Short portrait phone (320x568) adapts modal height while keeping all rows inside bounds.
                    panel.ApplyLayoutForViewportAspect(320f / 568f);
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(new Vector2(916f, 1534f), modal.sizeDelta);
                    float shortPrevBottom = 0f;
                    foreach (Transform child in rows)
                    {
                        if (!child.gameObject.activeInHierarchy)
                            continue;
                        var rect = child.GetComponent<RectTransform>();
                        Assert.LessOrEqual(rect.anchoredPosition.y, shortPrevBottom + 0.1f, child.name);
                        shortPrevBottom = rect.anchoredPosition.y - rect.rect.height;
                        Assert.GreaterOrEqual(shortPrevBottom, -rows.rect.height - 0.1f, child.name);
                        var rowTitle = child.Find("Title").GetComponent<Text>();
                        var rowDetail = child.Find("Detail").GetComponent<Text>();
                        Assert.LessOrEqual(rowTitle.preferredHeight, rowTitle.rectTransform.rect.height + 1f, rowTitle.text);
                        Assert.LessOrEqual(rowDetail.preferredHeight, rowDetail.rectTransform.rect.height + 1f, rowDetail.text);
                    }
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-bestiary-portrait-short-zh", 320, 568);

                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(new Vector2(916f, 2160f), modal.sizeDelta);

                    Assert.IsTrue(panel.TryClickStudyDossier(dossiers[0].MarkerId));
                    Canvas.ForceUpdateCanvases();
                    StringAssert.Contains("战术建议", panel.DetailText);
                    Assert.LessOrEqual(detail.preferredHeight, detail.rectTransform.rect.height + 1f, detail.text);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-bestiary-portrait-studied-zh", 320, 800);

                    Assert.IsTrue(panel.TryStudyAllUnstudied(out int batchCount, out _));
                    Assert.Greater(batchCount, 0);
                    Assert.IsTrue(panel.TrySetUnstudiedOnly(true));
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(0, panel.DisplayedDossierRowCount);
                    Assert.IsTrue(empty.gameObject.activeSelf);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-bestiary-portrait-empty-zh", 320, 800);

                    // Invalid aspect values must not disturb active narrow-portrait state.
                    panel.ApplyLayoutForViewportAspect(float.NaN);
                    panel.ApplyLayoutForViewportAspect(float.PositiveInfinity);
                    panel.ApplyLayoutForViewportAspect(0f);
                    panel.ApplyLayoutForViewportAspect(-0.4f);
                    Assert.IsTrue(panel.IsNarrowPortraitLayout);

                    // Restoring 16:9 returns legacy geometry and font sizes cleanly.
                    Assert.IsTrue(panel.TrySetUnstudiedOnly(false));
                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    Canvas.ForceUpdateCanvases();
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(new Vector2(900f, 530f), modal.sizeDelta);
                    Assert.AreEqual(18, header.fontSize);
                    Assert.AreEqual(16, detail.fontSize);
                    Assert.AreEqual(16, empty.fontSize);
                    Assert.AreEqual(dossiers.Count, panel.DisplayedDossierRowCount);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-bestiary-legacy-restored-zh", 960, 540);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(oldLocale);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
