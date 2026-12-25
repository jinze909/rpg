using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapQuestJournalPanelTextSizeTests
    {
        [Test]
        public void QuestJournalLabels_FollowLargeTextSizeAndStayInsideBounds()
        {
            bool hadSizePref = PlayerPrefs.HasKey(RpgTextSize.PreferenceKey);
            bool previousLarge = RpgTextSize.Large;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (bool useEnglish in new[] { false, true })
                {
                    RpgUiLocalization.SetLanguage(useEnglish ? RpgUiLocalization.English : RpgUiLocalization.Chinese);
                    var root = new GameObject(useEnglish ? "QuestJournalTextSizeEn" : "QuestJournalTextSizeZh");
                    RpgMapQuestJournalPanel panel = null;
                    try
                    {
                        var tracker = new RpgMapExplorationTracker(RpgWorldMapId.RedSaltHarbor);
                        panel = new RpgMapQuestJournalPanel(root.transform, tracker, useEnglish: useEnglish);
                        panel.AddCloseButton();
                        Assert.That(panel.Show(RpgQuestJournalTab.ActiveQuests), Is.True);

                        var allLabels = panel.RootObject.GetComponentsInChildren<RpgCjkText>(true);
                        Assert.That(allLabels.Length, Is.GreaterThanOrEqualTo(6),
                            "Quest journal panel must create RpgCjkText labels.");
                        foreach (var label in allLabels)
                            Assert.That(label.FollowsTextSize, Is.True, label.name + " must follow RpgTextSize.");

                        VerifyViewport(panel, useEnglish, 960, 540);
                        VerifyViewport(panel, useEnglish, 320, 568);
                    }
                    finally
                    {
                        panel?.Dispose();
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                RpgTextSize.SetLarge(previousLarge);
                if (!hadSizePref)
                    PlayerPrefs.DeleteKey(RpgTextSize.PreferenceKey);
            }
        }

        private static void VerifyViewport(RpgMapQuestJournalPanel panel, bool useEnglish, int width, int height)
        {
            Canvas canvas = panel.RootObject.GetComponent<Canvas>();
            var cameraObj = new GameObject("JournalTextSizeCamera", typeof(Camera));
            var rt = RenderTexture.GetTemporary(width, height, 24);
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldPlane = canvas.planeDistance;
            try
            {
                var cam = cameraObj.GetComponent<Camera>();
                cam.enabled = false;
                cam.orthographic = true;
                cam.targetTexture = rt;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
                Canvas.ForceUpdateCanvases();

                var labels = panel.RootObject.GetComponentsInChildren<RpgCjkText>(false);
                Assert.That(labels.Length, Is.GreaterThan(0));

                RpgTextSize.SetLarge(false);
                Canvas.ForceUpdateCanvases();
                foreach (var label in labels)
                {
                    if (string.IsNullOrEmpty(label.text))
                        continue;
                    int expectedBase = label.resizeTextForBestFit ? label.resizeTextMaxSize : label.fontSize;
                    Assert.That(label.DrawnFontSize, Is.EqualTo(expectedBase),
                        $"{label.name} standard size (en={useEnglish}, {width}x{height}).");
                }

                RpgTextSize.SetLarge(true);
                Canvas.ForceUpdateCanvases();
                int scaledCount = 0;
                foreach (var label in labels)
                {
                    if (string.IsNullOrEmpty(label.text))
                        continue;
                    int expectedBase = label.resizeTextForBestFit ? label.resizeTextMaxSize : label.fontSize;
                    int expectedLarge = RpgTextSize.Scale(expectedBase);
                    Assert.That(label.DrawnFontSize, Is.InRange(expectedBase, expectedLarge),
                        $"{label.name} large size (en={useEnglish}, {width}x{height}).");
                    if (label.DrawnFontSize > expectedBase)
                        scaledCount++;
                }

                Assert.That(scaledCount, Is.GreaterThan(0),
                    $"At least one quest journal label must scale up under large text (en={useEnglish}, {width}x{height}).");
            }
            finally
            {
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldPlane;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(cameraObj);
            }
        }
    }
}
