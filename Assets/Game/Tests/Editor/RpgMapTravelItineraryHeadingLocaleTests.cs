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

        [Test]
        public void TravelItineraryFeedbackBannersLocalizeLiveWithoutRebuildingRows()
        {
            string originalLocale = RpgUiLocalization.Language;
            var root = new GameObject("MapTravelItineraryFeedbackLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot))
                {
                    var canvas = root.transform.Find("MapTravelItineraryHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("ItineraryModalBox");
                    var rows = modal.Find("ItineraryLegRows");

                    Assert.IsTrue(panel.Show(RpgWorldMapId.RedSaltHarbor));
                    Assert.Greater(rows.childCount, 0);
                    Transform firstRow = rows.GetChild(0);
                    int rowCount = panel.DisplayedLegRowCount;

                    Assert.AreEqual(
                        RpgUiLocalization.Get("map.itinerary.panel.intro", RpgUiLocalization.Chinese),
                        panel.FeedbackText);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.AreEqual(
                        RpgUiLocalization.Get("map.itinerary.panel.intro", RpgUiLocalization.English),
                        panel.FeedbackText);
                    Assert.AreEqual(rowCount, panel.DisplayedLegRowCount);
                    Assert.AreSame(firstRow, rows.GetChild(0));

                    // Stale origin departure notice localizes live without rebuilding rows.
                    Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.MineCamp));
                    Assert.IsTrue(panel.TryClickDepartFirstLeg());
                    Assert.AreEqual(
                        RpgUiLocalization.Get("map.itinerary.panel.feedback.origin_changed_route", RpgUiLocalization.English),
                        panel.FeedbackText);
                    firstRow = rows.GetChild(0);
                    rowCount = panel.DisplayedLegRowCount;

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.AreEqual(
                        RpgUiLocalization.Get("map.itinerary.panel.feedback.origin_changed_route", RpgUiLocalization.Chinese),
                        panel.FeedbackText);
                    Assert.AreEqual(rowCount, panel.DisplayedLegRowCount);
                    Assert.AreSame(firstRow, rows.GetChild(0));

                    // Confirmed departure writes a raw arrival receipt that survives locale switches.
                    Assert.IsTrue(panel.TryClickDepartFirstLeg());
                    string arrivalReceipt = panel.FeedbackText;
                    Assert.IsFalse(string.IsNullOrEmpty(arrivalReceipt));

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.AreEqual(arrivalReceipt, panel.FeedbackText);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLocale);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TravelItineraryLegRowsLocalizeLiveWithoutRebuildingRows()
        {
            string originalLocale = RpgUiLocalization.Language;
            var root = new GameObject("MapTravelItineraryLegsLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot))
                {
                    var rows = root.transform.Find("MapTravelItineraryHudPanel/ItineraryModalBox/ItineraryLegRows");
                    Assert.IsTrue(panel.Show(RpgWorldMapId.RedSaltHarbor));
                    panel.ApplyLayoutForViewportAspect(320f / 568f);
                    Assert.Greater(rows.childCount, 0);

                    void AssertAllLegRowsFit()
                    {
                        Canvas.ForceUpdateCanvases();
                        for (int i = 0; i < rows.childCount; i++)
                        {
                            Text label = rows.GetChild(i).Find("Label").GetComponent<Text>();
                            Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, label.text);
                        }
                    }

                    Transform firstRow = rows.GetChild(0);
                    Text firstLabel = firstRow.Find("Label").GetComponent<Text>();
                    StringAssert.StartsWith("第 1 段：", firstLabel.text);
                    StringAssert.Contains("落点风险：", firstLabel.text);
                    AssertAllLegRowsFit();

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.AreSame(firstRow, rows.GetChild(0));
                    StringAssert.StartsWith("Leg 1: ", firstLabel.text);
                    StringAssert.Contains("risk at arrival:", firstLabel.text);
                    AssertAllLegRowsFit();

                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    Transform landscapeFirstRow = rows.GetChild(0);
                    Text landscapeFirstLabel = landscapeFirstRow.Find("Label").GetComponent<Text>();
                    StringAssert.StartsWith("Leg 1: ", landscapeFirstLabel.text);
                    AssertAllLegRowsFit();

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.AreSame(landscapeFirstRow, rows.GetChild(0));
                    StringAssert.StartsWith("第 1 段：", landscapeFirstLabel.text);
                    AssertAllLegRowsFit();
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
