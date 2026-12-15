using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapExpeditionDigestLocaleTests
    {
        [Test]
        public void ChangingLanguageUpdatesActionButtonsWithoutRebuildingDigestOrClipping()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapExpeditionDigestLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var panel = new RpgMapExpeditionDigestHudPanel(root.transform, boot);
                    try
                    {
                        Assert.IsTrue(panel.Show(3f));
                        var canvas = root.transform.Find("MapExpeditionDigestHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("DigestModalBox").GetComponent<RectTransform>();
                        var heading = modal.Find("HeaderLabel").GetComponent<Text>();
                        var refreshLabel = modal.Find("RefreshDigestButton").GetComponentInChildren<Text>(true);
                        var closeLabel = modal.Find("CloseDigestButton").GetComponentInChildren<Text>(true);

                        Assert.AreEqual("刷新营火手记", refreshLabel.text);
                        Assert.AreEqual("合上手记", closeLabel.text);
                        var original = panel.LastDigest;
                        string place = $"{original.MapDisplayNameZh} · {original.DistrictDisplayNameZh}";
                        Assert.AreEqual("【远征营火手记】" + place, heading.text);
                        string statusBefore = panel.StatusRibbonText;
                        string riskBefore = panel.RiskBannerText;
                        int refreshCountBefore = panel.RefreshCount;
                        string bodyBefore = panel.DigestBodyText;

                        var transitions = new[]
                        {
                            (Language: RpgUiLocalization.English, Heading: "[Expedition campfire journal] ", Refresh: "Refresh campfire journal", Close: "Close journal", Frame: "en"),
                            (Language: RpgUiLocalization.Chinese, Heading: "【远征营火手记】", Refresh: "刷新营火手记", Close: "合上手记", Frame: "zh"),
                        };

                        foreach (var transition in transitions)
                        {
                            RpgUiLocalization.SetLanguage(transition.Language);
                            Assert.IsTrue(panel.IsVisible,
                                "Switching language must keep the expedition digest modal visible.");
                            Assert.AreEqual(transition.Heading + place, heading.text);
                            Assert.AreEqual(transition.Refresh, refreshLabel.text);
                            Assert.AreEqual(transition.Close, closeLabel.text);
                            Assert.AreEqual(refreshCountBefore, panel.RefreshCount,
                                "Switching language must update modal action labels without rebuilding the digest.");
                            Assert.AreEqual(bodyBefore, panel.DigestBodyText);
                            Assert.AreEqual(statusBefore, panel.StatusRibbonText);
                            Assert.AreEqual(riskBefore, panel.RiskBannerText);
                            Assert.AreEqual(original.SaltSilverBalance, panel.LastDigest.SaltSilverBalance);
                            Assert.AreEqual(original.TravelRiskLevel, panel.LastDigest.TravelRiskLevel);

                            foreach (float aspect in new[] { 960f / 540f, 320f / 800f, 320f / 568f })
                            {
                                panel.LayoutForViewportAspect(aspect);
                                Canvas.ForceUpdateCanvases();
                                foreach (Text label in new[] { heading, refreshLabel, closeLabel })
                                {
                                    Assert.GreaterOrEqual(label.fontSize, 16,
                                        label.name + " font size floor in " + transition.Language);
                                    Assert.IsFalse(label.resizeTextForBestFit);
                                    Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 1f,
                                        label.name + " overflows available width in " + transition.Language + " at aspect " + aspect);
                                    Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f,
                                        label.name + " clips vertically in " + transition.Language + " at aspect " + aspect);
                                }
                            }

                            RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                "map-expedition-digest-heading-320x568-" + transition.Frame, 320, 568);
                        }
                    }
                    finally
                    {
                        panel.Dispose();
                    }

                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English),
                        "Disposed panel must unsubscribe from localization updates (en).");
                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese),
                        "Disposed panel must unsubscribe from localization updates (zh-Hans).");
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
