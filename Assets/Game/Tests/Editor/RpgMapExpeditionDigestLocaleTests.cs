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
                        var refreshLabel = modal.Find("RefreshDigestButton").GetComponentInChildren<Text>(true);
                        var closeLabel = modal.Find("CloseDigestButton").GetComponentInChildren<Text>(true);

                        Assert.AreEqual("刷新营火手记", refreshLabel.text);
                        Assert.AreEqual("合上手记", closeLabel.text);
                        int refreshCountBefore = panel.RefreshCount;
                        string bodyBefore = panel.DigestBodyText;

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.AreEqual("Refresh campfire journal", refreshLabel.text);
                        Assert.AreEqual("Close journal", closeLabel.text);
                        Assert.AreEqual(refreshCountBefore, panel.RefreshCount,
                            "Switching language must update modal action labels without rebuilding the digest.");
                        Assert.AreEqual(bodyBefore, panel.DigestBodyText);

                        foreach (float aspect in new[] { 320f / 568f, 16f / 9f })
                        {
                            panel.LayoutForViewportAspect(aspect);
                            Canvas.ForceUpdateCanvases();
                            foreach (Text label in new[] { refreshLabel, closeLabel })
                            {
                                Assert.IsFalse(label.resizeTextForBestFit);
                                Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 1f,
                                    label.name + " overflows button width at aspect " + aspect);
                                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f,
                                    label.name + " clips vertically at aspect " + aspect);
                            }
                        }

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Assert.AreEqual("刷新营火手记", refreshLabel.text);
                        Assert.AreEqual("合上手记", closeLabel.text);
                        Assert.AreEqual(refreshCountBefore, panel.RefreshCount);
                    }
                    finally
                    {
                        panel.Dispose();
                    }

                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English),
                        "Disposed panel must unsubscribe from localization updates.");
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
