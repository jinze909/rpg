using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapWorldGazetteerOverviewStatusLocaleTests
    {
        [Test]
        public void GazetteerOverviewStatusFollowsLocaleAndRoutePreferenceWithoutRebuildingRows()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapWorldGazetteerOverviewStatusLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot);
                    try
                    {
                        Assert.IsTrue(panel.Show(RpgMapGazetteerHudTab.RegionOverview));
                        var canvas = root.transform.Find("MapWorldGazetteerHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("GazetteerModalBox");
                        var status = modal.Find("StatusLabel").GetComponent<Text>();
                        var rows = modal.Find("GazetteerRows");
                        Assert.AreEqual(4, rows.childCount);

                        var spec = boot.Driver.Facade.Session.Host.Layout.Spec;
                        string mapName = spec.DisplayNameZh;
                        string mapNameEn = spec.DisplayNameEn;
                        Assert.That(mapNameEn, Is.Not.Empty.And.Not.EqualTo(mapName));
                        string expectedFastestZh = $"当前所在：{mapName}｜共收录 4 处 world-map 巨幅区域｜路径：最短耗时";
                        string expectedFastestEn = $"Current location: {mapNameEn} | 4 large world-map regions recorded | Route: fastest";
                        string expectedSafestEn = $"Current location: {mapNameEn} | 4 large world-map regions recorded | Route: safest first";
                        string expectedSafestZh = $"当前所在：{mapName}｜共收录 4 处 world-map 巨幅区域｜路径：避险优先";

                        Assert.AreEqual(expectedFastestZh, panel.StatusText);
                        StringAssert.StartsWith("【四境风物总录】", panel.HeaderText);
                        panel.ApplyLayoutForViewportAspect(320f / 568f);
                        Canvas.ForceUpdateCanvases();
                        Assert.LessOrEqual(status.preferredHeight, status.rectTransform.rect.height + 1f, status.text);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-gazetteer-overview-status-320x568-zh", 320, 568);

                        Transform firstRow = rows.GetChild(0);
                        Text firstRowLabel = firstRow.Find("Label").GetComponent<Text>();
                        Text firstRowDetail = firstRow.Find("Detail").GetComponent<Text>();
                        Assert.AreEqual("[当前] " + mapName, firstRowLabel.text);
                        StringAssert.Contains("｜环境微事件 ", firstRowDetail.text);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.AreEqual(expectedFastestEn, panel.StatusText);
                        StringAssert.StartsWith("[Four-Region Gazetteer]", panel.HeaderText);
                        Assert.AreEqual("[Here] " + mapNameEn, firstRowLabel.text);
                        StringAssert.Contains(" | Ambient events ", firstRowDetail.text);
                        Assert.AreSame(firstRow, rows.GetChild(0));
                        Assert.AreEqual(RpgMapGazetteerHudTab.RegionOverview, panel.ActiveTab);
                        foreach (float aspect in new[] { 1280f / 720f, 320f / 800f, 320f / 568f })
                        {
                            panel.ApplyLayoutForViewportAspect(aspect);
                            Canvas.ForceUpdateCanvases();
                            Assert.IsFalse(status.resizeTextForBestFit);
                            Assert.LessOrEqual(status.preferredHeight, status.rectTransform.rect.height + 1f,
                                "StatusLabel clips vertically in en at aspect " + aspect);
                        }
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-gazetteer-overview-status-320x568-en", 320, 568);

                        Assert.IsTrue(panel.TryToggleSafestRoute());
                        Assert.AreEqual(expectedSafestEn, panel.StatusText);
                        StringAssert.StartsWith("[Four-Region Gazetteer]", panel.HeaderText);
                        Canvas.ForceUpdateCanvases();
                        Assert.LessOrEqual(status.preferredHeight, status.rectTransform.rect.height + 1f, status.text);

                        Transform safestRow = rows.GetChild(0);
                        Text safestRowLabel = safestRow.Find("Label").GetComponent<Text>();
                        Text safestRowDetail = safestRow.Find("Detail").GetComponent<Text>();
                        Assert.AreEqual("[Here] " + mapNameEn, safestRowLabel.text);
                        StringAssert.Contains(" | Ambient events ", safestRowDetail.text);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Assert.AreEqual(expectedSafestZh, panel.StatusText);
                        StringAssert.StartsWith("【四境风物总录】", panel.HeaderText);
                        Assert.AreEqual("[当前] " + mapName, safestRowLabel.text);
                        StringAssert.Contains("｜环境微事件 ", safestRowDetail.text);
                        Assert.AreSame(safestRow, rows.GetChild(0));
                    }
                    finally
                    {
                        panel.Dispose();
                    }

                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }
    }
}
