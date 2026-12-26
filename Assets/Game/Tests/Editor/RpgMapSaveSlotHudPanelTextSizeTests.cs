using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapSaveSlotHudPanelTextSizeTests
    {
        [Test]
        public void SaveSlotHudPanelLabels_FollowLargeTextSizeAndStayInsideBounds()
        {
            bool hadSizePref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            bool previousLarge = RpgTextSize.Large;
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("SaveSlotHudPanelLargeTextSizeRoot");
            try
            {
                var storage = new RpgMapInMemorySaveSlotStorage();
                var manager = new RpgMapSaveSlotManager(storage);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgMapSaveSlotId.AutoSave, out _, out string autoErr), autoErr);
                    Assert.IsTrue(manager.TrySaveSlot(boot, RpgMapSaveSlotId.Slot1, out _, out string slot1Err), slot1Err);

                    using (var panel = new RpgMapSaveSlotHudPanel(root.transform, boot, manager))
                    {
                        Assert.IsTrue(panel.Show());

                        var allTexts = root.GetComponentsInChildren<Text>(true);
                        var allCjkLabels = root.GetComponentsInChildren<RpgCjkText>(true);
                        Assert.That(allTexts.Length, Is.GreaterThan(0));
                        Assert.That(allCjkLabels.Length, Is.EqualTo(allTexts.Length),
                            "Every SaveSlotHudPanel Text must be an RpgCjkText.");
                        foreach (var label in allCjkLabels)
                        {
                            Assert.That(label.FollowsTextSize, Is.True,
                                label.name + " must opt in to RpgTextSize.");
                        }

                        foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                        {
                            RpgUiLocalization.SetLanguage(lang);
                            foreach (float aspect in new[] { 16f / 9f, 320f / 568f })
                            {
                                panel.ApplyLayoutForViewportAspect(aspect);
                                var labels = root.GetComponentsInChildren<RpgCjkText>(false);
                                Assert.That(labels.Length, Is.GreaterThan(0));

                                RpgTextSize.SetLarge(false);
                                Canvas.ForceUpdateCanvases();
                                foreach (var label in labels)
                                {
                                    Assert.That(label.DrawnFontSize, Is.EqualTo(label.fontSize),
                                        $"{label.name} standard size ({lang}, aspect={aspect:F2}).");
                                }

                                RpgTextSize.SetLarge(true);
                                Canvas.ForceUpdateCanvases();
                                bool anyGrew = false;
                                foreach (var label in labels)
                                {
                                    int baseSize = label.fontSize;
                                    int maxLarge = RpgTextSize.Scale(baseSize);
                                    Assert.That(label.DrawnFontSize, Is.InRange(baseSize, maxLarge),
                                        $"{label.name} large size ({lang}, aspect={aspect:F2}).");
                                    if (label.DrawnFontSize > baseSize)
                                        anyGrew = true;
                                    if (!string.IsNullOrEmpty(label.text))
                                    {
                                        Assert.That(label.rectTransform.rect.height + 1f,
                                            Is.GreaterThanOrEqualTo(label.preferredHeight),
                                            $"{label.name} preferredHeight must fit ({lang}, aspect={aspect:F2}).");
                                    }
                                }

                                Assert.That(anyGrew, Is.True,
                                    $"At least one SaveSlotHudPanel label must scale up under RpgTextSize.Large ({lang}, aspect={aspect:F2}).");
                            }
                        }
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                RpgTextSize.SetLarge(previousLarge);
                if (!hadSizePref)
                    PlayerPrefs.DeleteKey(RpgTextSize.PreferenceKey);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
