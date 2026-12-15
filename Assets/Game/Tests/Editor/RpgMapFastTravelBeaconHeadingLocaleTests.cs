using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapFastTravelBeaconHeadingLocaleTests
    {
        [Test]
        public void FastTravelBeaconHeadingFollowsLocaleWithoutRebuildingRowsOrWarping()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapFastTravelBeaconHeadingLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot);
                    try
                    {
                        Assert.IsTrue(panel.Show());
                        var canvas = root.transform.Find("MapFastTravelBeaconHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("BeaconWarpModalBox");
                        var header = modal.Find("HeaderLabel").GetComponent<Text>();
                        var rows = modal.Find("BeaconRows");
                        Assert.Greater(rows.childCount, 0);

                        Transform firstRow = rows.GetChild(0);
                        int unlocked = panel.UnlockedBeaconCount;
                        int total = panel.TotalBeaconCount;
                        Vector2 playerPos = boot.Driver.Facade.Session.Host.PlayerPosition;
                        string mapName = boot.Driver.Facade.Session.Host.Layout.Spec.DisplayNameZh;

                        string expectedZh = $"{mapName} · 区域信标快速传送（已点亮 {unlocked}/{total}）";
                        string expectedEn = $"{mapName} · Regional beacon warp ({unlocked}/{total} lit)";

                        Assert.AreEqual(expectedZh, panel.HeaderText);
                        panel.ApplyLayoutForViewportAspect(320f / 568f);
                        Canvas.ForceUpdateCanvases();
                        Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-fast-travel-beacon-heading-320x568-zh", 320, 568);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.AreEqual(expectedEn, panel.HeaderText);
                        Assert.AreSame(firstRow, rows.GetChild(0));
                        Assert.AreEqual(unlocked, panel.UnlockedBeaconCount);
                        Assert.AreEqual(total, panel.TotalBeaconCount);
                        Assert.AreEqual(playerPos, boot.Driver.Facade.Session.Host.PlayerPosition);
                        foreach (float aspect in new[] { 1280f / 720f, 320f / 800f, 320f / 568f })
                        {
                            panel.ApplyLayoutForViewportAspect(aspect);
                            Canvas.ForceUpdateCanvases();
                            Assert.IsFalse(header.resizeTextForBestFit);
                            Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f,
                                "HeaderLabel clips vertically in en at aspect " + aspect);
                        }
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-fast-travel-beacon-heading-320x568-en", 320, 568);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Assert.AreEqual(expectedZh, panel.HeaderText);
                        Assert.AreSame(firstRow, rows.GetChild(0));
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
