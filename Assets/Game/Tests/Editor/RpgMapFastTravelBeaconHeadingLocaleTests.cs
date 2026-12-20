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
                        var map = boot.Driver.Facade.Session.Host.Layout.Spec;
                        Assert.AreNotEqual(map.DisplayNameZh, map.DisplayNameEn);

                        string expectedZh = $"{map.DisplayNameZh} · 区域信标快速传送（已点亮 {unlocked}/{total}）";
                        string expectedEn = $"{map.DisplayNameEn} · Regional beacon warp ({unlocked}/{total} lit)";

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

        [Test]
        public void FastTravelBeaconStatusBannersLocalizeLiveWithoutRebuildingRows()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapFastTravelBeaconStatusLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var host = boot.Driver.Facade.Session.Host;
                    RpgMapLandmarkMarker beacon = default;
                    bool found = false;
                    foreach (var marker in RpgWorldLandmarkCatalog.GetMarkers(RpgWorldMapId.EchoWell))
                    {
                        if (marker.SupportsFastTravel)
                        {
                            beacon = marker;
                            found = true;
                            break;
                        }
                    }
                    Assert.IsTrue(found);
                    if (!host.Tracker.IsMarkerDiscovered(beacon.Id))
                        Assert.IsTrue(host.Tracker.TryDiscoverMarker(beacon.Id));

                    using (var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot))
                    {
                        Assert.IsTrue(panel.Show());
                        var modal = root.transform.Find("MapFastTravelBeaconHudPanel/BeaconWarpModalBox");
                        var rows = modal.Find("BeaconRows");
                        var statusLabel = modal.Find("StatusLabel").GetComponent<Text>();

                        Assert.IsTrue(panel.TryClickWarp(beacon.Id));
                        StringAssert.Contains("已传送至【" + beacon.TitleZh + "】", panel.StatusText);

                        Transform rowBeforeSwitch = rows.GetChild(0);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        StringAssert.Contains("Warped to [" + beacon.TitleEn + "]", panel.StatusText);
                        Assert.AreSame(rowBeforeSwitch, rows.GetChild(0));
                        Canvas.ForceUpdateCanvases();
                        Assert.LessOrEqual(statusLabel.preferredHeight, statusLabel.rectTransform.rect.height + 1f);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        StringAssert.Contains("已传送至【" + beacon.TitleZh + "】", panel.StatusText);
                        Assert.AreSame(rowBeforeSwitch, rows.GetChild(0));

                        // Switch map clears prior region's warp receipt so locale switches keep it empty.
                        Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                        panel.Refresh();
                        Assert.That(panel.StatusText, Is.Empty);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.That(panel.StatusText, Is.Empty);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FastTravelBeaconRowsLocalizeLiveWithoutRebuildingRows()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapFastTravelBeaconRowsLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.RedSaltHarbor,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var host = boot.Driver.Facade.Session.Host;
                    const string litMarkerId = "rsh.salt-market";
                    Assert.IsTrue(host.Tracker.TryDiscoverMarker(litMarkerId));

                    using (var panel = new RpgMapFastTravelBeaconHudPanel(root.transform, boot))
                    {
                        Assert.IsTrue(panel.Show());
                        var rows = root.transform.Find("MapFastTravelBeaconHudPanel/BeaconWarpModalBox/BeaconRows");
                        Transform litRow = rows.Find("BeaconRow_" + litMarkerId);
                        Assert.IsNotNull(litRow);

                        var litMarker = System.Linq.Enumerable.Single(host.Layout.Markers, marker => marker.Id == litMarkerId);
                        Assert.AreNotEqual(litMarker.TitleZh, litMarker.TitleEn);
                        Transform unexploredRow = null;
                        foreach (Transform row in rows)
                        {
                            Button warpButton = row.Find("WarpButton").GetComponent<Button>();
                            if (!warpButton.interactable)
                            {
                                unexploredRow = row;
                                break;
                            }
                        }
                        Assert.IsNotNull(unexploredRow);

                        const string rowPrefix = "BeaconRow_";
                        Assert.IsTrue(unexploredRow.name.StartsWith(rowPrefix, System.StringComparison.Ordinal));
                        var unexploredMarker = System.Linq.Enumerable.Single(host.Layout.Markers, marker => marker.Id == unexploredRow.name.Substring(rowPrefix.Length));
                        Text litLabel = litRow.Find("Label").GetComponent<Text>();
                        Text litDetails = litRow.Find("RouteDetails").GetComponent<Text>();
                        Text unexploredLabel = unexploredRow.Find("Label").GetComponent<Text>();
                        Text unexploredDetails = unexploredRow.Find("RouteDetails").GetComponent<Text>();

                        Assert.AreEqual("[已点亮] " + litMarker.TitleZh, litLabel.text);
                        StringAssert.Contains("坐标 ", litDetails.text);
                        StringAssert.Contains("直线 ", litDetails.text);
                        Assert.AreEqual("[未探索] " + unexploredMarker.TitleZh, unexploredLabel.text);
                        StringAssert.Contains("坐标 ", unexploredDetails.text);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.AreSame(litRow, rows.Find("BeaconRow_" + litMarkerId));
                        Assert.AreEqual("[Lit] " + litMarker.TitleEn, litLabel.text);
                        StringAssert.Contains("Tile ", litDetails.text);
                        StringAssert.Contains("tiles straight", litDetails.text);
                        Assert.AreEqual("[Unexplored] " + unexploredMarker.TitleEn, unexploredLabel.text);
                        StringAssert.Contains("Tile ", unexploredDetails.text);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Assert.AreSame(litRow, rows.Find("BeaconRow_" + litMarkerId));
                        Assert.AreEqual("[已点亮] " + litMarker.TitleZh, litLabel.text);
                        StringAssert.Contains("坐标 ", litDetails.text);
                        Assert.AreEqual("[未探索] " + unexploredMarker.TitleZh, unexploredLabel.text);
                    }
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
