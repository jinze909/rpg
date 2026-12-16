using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapTravelItineraryHeadingLocaleTests
    {
        [Test]
        public void TravelItineraryHeadingLocalizesLiveWithoutRebuildingRowsOrClipping()
        {
            string originalLocale = RpgUiLocalization.Language;
            var root = new GameObject("MapTravelItineraryHeadingLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot))
                    {
                        var canvas = root.transform.Find("MapTravelItineraryHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("ItineraryModalBox");
                        var header = modal.Find("HeaderLabel").GetComponent<Text>();
                        var rows = modal.Find("ItineraryLegRows");

                        Assert.IsTrue(panel.Show(RpgWorldMapId.RedSaltHarbor));
                        panel.ApplyLayoutForViewportAspect(320f / 568f);
                        Canvas.ForceUpdateCanvases();

                        Assert.Greater(rows.childCount, 0);
                        Transform firstRow = rows.GetChild(0);
                        int rowCount = panel.DisplayedLegRowCount;
                        RpgMapProvisioningPlan quoteBefore = panel.LastProvisioningPlan;
                        string originZh = boot.Driver.Facade.Session.Host.Layout.Spec.DisplayNameZh;
                        string expectedZh = string.Format(
                            RpgUiLocalization.Get("map.itinerary.panel.header", RpgUiLocalization.Chinese),
                            originZh);
                        string expectedEn = string.Format(
                            RpgUiLocalization.Get("map.itinerary.panel.header", RpgUiLocalization.English),
                            originZh);

                        Assert.AreEqual(expectedZh, panel.HeaderText);
                        Assert.AreEqual(52, header.fontSize);
                        Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f, header.text);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-itinerary-heading-320x568-zh", 320, 568);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Canvas.ForceUpdateCanvases();
                        Assert.AreEqual(expectedEn, panel.HeaderText);
                        Assert.AreEqual(36, header.fontSize);
                        Assert.AreEqual(rowCount, panel.DisplayedLegRowCount);
                        Assert.AreSame(firstRow, rows.GetChild(0));
                        Assert.AreEqual(quoteBefore, panel.LastProvisioningPlan);
                        Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f, header.text);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-itinerary-heading-320x568-en", 320, 568);

                        foreach (var (aspect, expectedEnFont, expectedZhFont) in new[]
                        {
                            (320f / 800f, 36, 52),
                            (16f / 9f, 20, 20),
                        })
                        {
                            panel.ApplyLayoutForViewportAspect(aspect);
                            Canvas.ForceUpdateCanvases();
                            Assert.AreEqual(expectedEn, panel.HeaderText);
                            Assert.AreEqual(expectedEnFont, header.fontSize);
                            Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f,
                                "HeaderLabel clips vertically in en at aspect " + aspect);

                            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                            Canvas.ForceUpdateCanvases();
                            Assert.AreEqual(expectedZh, panel.HeaderText);
                            Assert.AreEqual(expectedZhFont, header.fontSize);
                            Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f,
                                "HeaderLabel clips vertically in zh at aspect " + aspect);

                            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        }
                    }

                    // Disposed panel stays unsubscribed from live locale changes.
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLocale);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
