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
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.AreEqual(
                            string.Format(RpgUiLocalization.Get("map.atlas.panel.header"),
                                atmo.DayCount, atmo.FormattedClock, atmo.WeatherDisplayName),
                            panel.HeaderText);
                        StringAssert.StartsWith("Four-Region World Atlas · Day ", panel.HeaderText);
                        Assert.AreSame(firstRow, rows.GetChild(0));

                        foreach (float aspect in new[] { 960f / 540f, 320f / 800f, 320f / 568f })
                        {
                            panel.LayoutForViewportAspect(aspect);
                            Canvas.ForceUpdateCanvases();
                            Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f,
                                "World atlas HeaderLabel clips vertically in en at aspect " + aspect);
                        }

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Assert.AreEqual(
                            string.Format(RpgUiLocalization.Get("map.atlas.panel.header"),
                                atmo.DayCount, atmo.FormattedClock, atmo.WeatherDisplayName),
                            panel.HeaderText);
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
