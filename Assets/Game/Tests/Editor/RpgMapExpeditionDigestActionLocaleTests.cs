using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapExpeditionDigestActionLocaleTests
    {
        [Test]
        public void ActionButtonsFollowLiveLanguageWithoutRefreshingDigestOrClipping()
        {
            string previous = RpgUiLocalization.Language;
            var root = new GameObject("DigestActionLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    RpgMapExpeditionDigestHudPanel panel = new RpgMapExpeditionDigestHudPanel(root.transform, boot);
                    try
                    {
                        Assert.IsTrue(panel.Show(1f));
                        var canvas = root.transform.Find("MapExpeditionDigestHudPanel").GetComponent<Canvas>();
                        var refreshLabel = canvas.transform.Find("DigestModalBox/RefreshDigestButton")
                            .GetComponentInChildren<Text>(true);
                        var closeLabel = canvas.transform.Find("DigestModalBox/CloseDigestButton")
                            .GetComponentInChildren<Text>(true);

                        Assert.AreEqual(
                            RpgUiLocalization.Get("map.expedition.digest.refresh_button", RpgUiLocalization.Chinese),
                            refreshLabel.text);
                        Assert.AreEqual(
                            RpgUiLocalization.Get("map.expedition.digest.close_button", RpgUiLocalization.Chinese),
                            closeLabel.text);

                        int refreshCountBeforeSwitch = panel.RefreshCount;

                        foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                        {
                            RpgUiLocalization.SetLanguage(language);
                            Assert.AreEqual(refreshCountBeforeSwitch, panel.RefreshCount,
                                "Switching language must not rebuild the expedition digest.");
                            Assert.IsTrue(panel.IsVisible);
                            Assert.AreEqual(
                                RpgUiLocalization.Get("map.expedition.digest.refresh_button", language),
                                refreshLabel.text);
                            Assert.AreEqual(
                                RpgUiLocalization.Get("map.expedition.digest.close_button", language),
                                closeLabel.text);

                            foreach (float aspect in new[] { 960f / 540f, 320f / 800f, 320f / 568f })
                            {
                                panel.LayoutForViewportAspect(aspect);
                                Canvas.ForceUpdateCanvases();
                                foreach (Text label in new[] { refreshLabel, closeLabel })
                                {
                                    Assert.GreaterOrEqual(label.fontSize, 16, label.name + " font size floor");
                                    Assert.IsFalse(label.resizeTextForBestFit, label.name + " must not silently shrink");
                                    Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f,
                                        $"{label.name} clipped vertically in {language} at aspect {aspect:F3}");
                                    Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 1f,
                                        $"{label.name} clipped horizontally in {language} at aspect {aspect:F3}");
                                }
                            }
                        }
                    }
                    finally
                    {
                        panel.Dispose();
                    }

                    // Disposed panel must detach cleanly from localization changes.
                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                Object.DestroyImmediate(root);
            }
        }
    }
}
