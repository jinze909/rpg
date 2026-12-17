using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapWorldAtlasHeadingLocaleTests
    {
        [Test]
        public void WorldAtlasHeadingLocalizesLiveWithoutRebuildingRows()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapWorldAtlasHeadingLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var panel = new RpgMapWorldAtlasHudPanel(root.transform, boot);
                    try
                    {
                        Assert.IsTrue(panel.Show());
                        RpgMapAtmosphereSnapshot atmo =
                            boot.Driver.Facade.Atmosphere.GetSnapshot(RpgWorldMapId.EchoWell);
                        Transform modal = root.transform.Find("MapAtlasHudPanel/AtlasModalBox");
                        Text header = modal.Find("HeaderLabel").GetComponent<Text>();
                        Transform rows = modal.Find("RegionRows");
                        Assert.AreEqual(4, rows.childCount);

                        Assert.AreEqual(
                            string.Format(RpgUiLocalization.Get("map.atlas.panel.header"),
                                atmo.DayCount, atmo.FormattedClock, atmo.WeatherDisplayName),
                            panel.HeaderText);
                        StringAssert.StartsWith("四境世界图册 · 第 ", panel.HeaderText);

                        Transform firstRow = rows.GetChild(0);
                        Text firstDetail = firstRow.Find("Detail").GetComponent<Text>();
                        StringAssert.Contains("悬赏 ", firstDetail.text);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.AreEqual(
                            string.Format(RpgUiLocalization.Get("map.atlas.panel.header"),
                                atmo.DayCount, atmo.FormattedClock, atmo.WeatherDisplayName),
                            panel.HeaderText);
                        StringAssert.StartsWith("Four-Region World Atlas · Day ", panel.HeaderText);
                        Assert.AreSame(firstRow, rows.GetChild(0));
                        for (int i = 0; i < rows.childCount; i++)
                        {
                            Text detail = rows.GetChild(i).Find("Detail").GetComponent<Text>();
                            StringAssert.Contains("Bounties ", detail.text);
                        }

                        foreach (float aspect in new[] { 960f / 540f, 320f / 800f, 320f / 568f })
                        {
                            panel.LayoutForViewportAspect(aspect);
                            Canvas.ForceUpdateCanvases();
                            Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f,
                                "World atlas HeaderLabel clips vertically in en at aspect " + aspect);
                            Assert.LessOrEqual(firstDetail.preferredHeight, firstDetail.rectTransform.rect.height + 1f,
                                "World atlas row Detail clips vertically in en at aspect " + aspect);
                        }

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Assert.AreEqual(
                            string.Format(RpgUiLocalization.Get("map.atlas.panel.header"),
                                atmo.DayCount, atmo.FormattedClock, atmo.WeatherDisplayName),
                            panel.HeaderText);
                        Assert.AreSame(firstRow, rows.GetChild(0));
                        for (int i = 0; i < rows.childCount; i++)
                        {
                            Text detail = rows.GetChild(i).Find("Detail").GetComponent<Text>();
                            StringAssert.Contains("悬赏 ", detail.text);
                        }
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
        public void EncounterStatusBannerLocalizesLiveAndClearsAfterVictory()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapWorldAtlasStatusLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var panel = new RpgMapWorldAtlasHudPanel(root.transform, boot);
                    try
                    {
                        Assert.IsTrue(panel.Show());
                        var host = boot.Driver.Facade.Session.Host;
                        RpgMapLandmarkMarker danger = default;
                        bool found = false;
                        foreach (RpgMapLandmarkMarker marker in host.Layout.Markers)
                        {
                            if (marker.Category == RpgMapMarkerCategory.DangerZone)
                            {
                                danger = marker;
                                found = true;
                                break;
                            }
                        }
                        Assert.IsTrue(found);
                        Assert.IsTrue(host.Bridge.TryTriggerDangerZoneEncounter(
                            danger.Id, new Vector2(danger.Tile.x + 0.5f, danger.Tile.y + 0.5f)));

                        panel.Refresh();
                        Assert.AreEqual("遭遇战进行中，结束后可旅行或休整", panel.StatusBannerText);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.AreEqual("Encounter in progress; travel or rest once it ends", panel.StatusBannerText);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Assert.AreEqual("遭遇战进行中，结束后可旅行或休整", panel.StatusBannerText);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.AreEqual("Encounter in progress; travel or rest once it ends", panel.StatusBannerText);
                        Assert.IsTrue(host.Bridge.TryResolveDangerZoneVictory(danger.Id, true, out _));
                        panel.Refresh();
                        Assert.AreEqual(string.Empty, panel.StatusBannerText);
                    }
                    finally
                    {
                        panel.Dispose();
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
