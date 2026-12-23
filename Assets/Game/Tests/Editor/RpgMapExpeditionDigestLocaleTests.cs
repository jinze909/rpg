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
                        var statusLabel = modal.Find("StatusRibbonLabel").GetComponent<Text>();
                        var riskLabel = modal.Find("RiskBannerBox/RiskBannerLabel").GetComponent<Text>();
                        var bodyLabel = modal.Find("DigestBodyBox/DigestBodyLabel").GetComponent<Text>();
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

                        string expectedStatusEn = string.Format(
                            "Day {0} {1} | {2} | {3} \"{4}\" | Salt silver {5} | Supplies carried: {6}",
                            original.DayCount, original.FormattedClock, original.WeatherDisplayNameZh,
                            original.FactionNameZh, original.ReputationRankZh, original.SaltSilverBalance,
                            original.TotalOwnedSupplyItemsDisplayZh);
                        string riskPrefixEn = original.TravelRiskLevel == RpgMapTravelRiskLevel.Hazardous
                            ? "Travel risk: high"
                            : (original.TravelRiskLevel == RpgMapTravelRiskLevel.Caution
                                ? "Travel risk: caution"
                                : "Travel risk: steady");
                        string expectedRiskEn = riskPrefixEn + string.Format(
                            " | Map surveyed {0}% | Four-region progress {1}% | Milestones to claim {2} | Hazardous regions {3}",
                            original.ActiveMapCompletionPercent, original.GlobalWorldCompletionPercent,
                            original.ClaimableMilestoneCount, original.HazardousRegionCount);

                        var transitions = new[]
                        {
                            (Language: RpgUiLocalization.English, Heading: "[Expedition campfire journal] ", Status: expectedStatusEn, Risk: expectedRiskEn, Refresh: "Refresh campfire journal", Close: "Close journal", Frame: "en"),
                            (Language: RpgUiLocalization.Chinese, Heading: "【远征营火手记】", Status: statusBefore, Risk: riskBefore, Refresh: "刷新营火手记", Close: "合上手记", Frame: "zh"),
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
                            if (transition.Language == RpgUiLocalization.English)
                            {
                                StringAssert.StartsWith("[Expedition campfire log] " + place, panel.DigestBodyText);
                                StringAssert.Contains("Readiness:", panel.DigestBodyText);
                                StringAssert.Contains("Cartography:", panel.DigestBodyText);
                                StringAssert.Contains("Next step:", panel.DigestBodyText);
                            }
                            else
                            {
                                Assert.AreEqual(bodyBefore, panel.DigestBodyText);
                            }
                            Assert.AreEqual(transition.Status, panel.StatusRibbonText);
                            Assert.AreEqual(transition.Risk, panel.RiskBannerText);
                            Assert.AreEqual(original.SaltSilverBalance, panel.LastDigest.SaltSilverBalance);
                            Assert.AreEqual(original.TravelRiskLevel, panel.LastDigest.TravelRiskLevel);

                            bool isEnglish = transition.Language == RpgUiLocalization.English;
                            var aspectChecks = new[]
                            {
                                (Aspect: 960f / 540f, ExpectedRiskFont: isEnglish ? 13 : 16),
                                (Aspect: 320f / 800f, ExpectedRiskFont: isEnglish ? 28 : 32),
                                (Aspect: 320f / 568f, ExpectedRiskFont: isEnglish ? 24 : 28),
                            };
                            foreach (var check in aspectChecks)
                            {
                                panel.LayoutForViewportAspect(check.Aspect);
                                Canvas.ForceUpdateCanvases();
                                foreach (Text label in new[] { heading, refreshLabel, closeLabel })
                                {
                                    Assert.GreaterOrEqual(label.fontSize, 16,
                                        label.name + " font size floor in " + transition.Language);
                                    Assert.IsFalse(label.resizeTextForBestFit);
                                    Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 1f,
                                        label.name + " overflows available width in " + transition.Language + " at aspect " + check.Aspect);
                                    Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f,
                                        label.name + " clips vertically in " + transition.Language + " at aspect " + check.Aspect);
                                }

                                Assert.AreEqual(check.ExpectedRiskFont, riskLabel.fontSize,
                                    "RiskBannerLabel font size in " + transition.Language + " at aspect " + check.Aspect);
                                foreach (Text banner in new[] { statusLabel, riskLabel, bodyLabel })
                                {
                                    Assert.IsFalse(banner.resizeTextForBestFit);
                                    Assert.LessOrEqual(banner.preferredHeight, banner.rectTransform.rect.height + 1f,
                                        banner.name + " clips vertically in " + transition.Language + " at aspect " + check.Aspect);
                                }

                                if (check.Aspect <= 0.60f)
                                {
                                    float scaleAt320 = 320f / 960f;
                                    Assert.GreaterOrEqual(((RectTransform)refreshLabel.transform.parent).rect.height * scaleAt320, 44f,
                                        "RefreshDigestButton must meet 44px touch target in " + transition.Language + " at aspect " + check.Aspect);
                                    Assert.GreaterOrEqual(((RectTransform)closeLabel.transform.parent).rect.height * scaleAt320, 44f,
                                        "CloseDigestButton must meet 44px touch target in " + transition.Language + " at aspect " + check.Aspect);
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
