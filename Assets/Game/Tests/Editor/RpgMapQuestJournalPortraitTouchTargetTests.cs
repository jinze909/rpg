using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapQuestJournalPortraitTouchTargetTests
    {
        private GameObject root;
        private RpgMapQuestJournalPanel panel;
        private string originalLanguage;

        [SetUp]
        public void SetUp()
        {
            originalLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            root = new GameObject("QuestJournalPortraitTouchTargetTestHost");
        }

        [TearDown]
        public void TearDown()
        {
            panel?.Dispose();
            panel = null;
            RpgUiLocalization.SetLanguage(originalLanguage);
            if (root != null)
                Object.DestroyImmediate(root);
        }

        [Test]
        public void NarrowPortrait_AllJournalButtonsMeet44Px_320x568_ZhAndEn()
        {
            VerifyJournalTouchTargets(320, 568, true);
        }

        [Test]
        public void NarrowPortrait_AllJournalButtonsMeet44Px_320x800_ZhAndEn()
        {
            VerifyJournalTouchTargets(320, 800, false);
        }

        [Test]
        public void NarrowPortrait_AllJournalButtonsMeet44Px_390x844_ZhAndEn()
        {
            VerifyJournalTouchTargets(390, 844, false);
        }

        [Test]
        public void Desktop16x9_PreservesCompactCloseAndTabHeights()
        {
            panel = new RpgMapQuestJournalPanel(root.transform, new RpgMapExplorationTracker(RpgWorldMapId.MineCamp));
            panel.AddCloseButton();
            Assert.That(panel.Show(RpgQuestJournalTab.FastTravelBeacons), Is.True);

            Canvas canvas = panel.RootObject.GetComponent<Canvas>();
            var cameraObject = new GameObject("Journal desktop check", typeof(Camera));
            var desktop = RenderTexture.GetTemporary(960, 540, 24);
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            try
            {
                camera.targetTexture = desktop;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                Canvas.ForceUpdateCanvases();

                var closeRect = (RectTransform)canvas.transform.Find("JournalPanel/Close journal");
                Assert.That(closeRect, Is.Not.Null);
                Assert.That(closeRect.rect.width, Is.EqualTo(38f).Within(0.1f));
                Assert.That(closeRect.rect.height, Is.EqualTo(38f).Within(0.1f));
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(desktop);
                Object.DestroyImmediate(cameraObject);
            }
        }

        private void VerifyJournalTouchTargets(int width, int height, bool captureFrames)
        {
            foreach (bool useEnglish in new[] { false, true })
            {
                panel?.Dispose();
                RpgUiLocalization.SetLanguage(useEnglish ? RpgUiLocalization.English : RpgUiLocalization.Chinese);
                panel = new RpgMapQuestJournalPanel(
                    root.transform,
                    new RpgMapExplorationTracker(RpgWorldMapId.MineCamp),
                    useEnglish: useEnglish);
                panel.AddCloseButton();
                Assert.That(panel.Show(RpgQuestJournalTab.FastTravelBeacons), Is.True);

                Canvas canvas = panel.RootObject.GetComponent<Canvas>();
                var panelRect = (RectTransform)canvas.transform.Find("JournalPanel");
                var scroll = panelRect.Find("Rows").GetComponent<ScrollRect>();
                var cameraObject = new GameObject("Journal portrait check", typeof(Camera));
                var target = RenderTexture.GetTemporary(width, height, 24);
                Camera camera = cameraObject.GetComponent<Camera>();
                camera.enabled = false;
                string localeTag = useEnglish ? "en" : "zh";
                try
                {
                    camera.targetTexture = target;
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = 1f;
                    Canvas.ForceUpdateCanvases();
                    LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);

                    Button[] buttons = panelRect.GetComponentsInChildren<Button>(false);
                    Assert.That(buttons.Length, Is.GreaterThanOrEqualTo(5),
                        "Expected close button, three tabs, and at least one row action button.");

                    foreach (Button button in buttons)
                    {
                        var rect = (RectTransform)button.transform;
                        Assert.That(rect.rect.height, Is.GreaterThanOrEqualTo(44f),
                            $"{button.name} height at {width}x{height} ({localeTag}) was {rect.rect.height:F2}px");
                        Assert.That(rect.rect.width, Is.GreaterThanOrEqualTo(44f),
                            $"{button.name} width at {width}x{height} ({localeTag}) was {rect.rect.width:F2}px");
                    }

                    // Close button and header text must not overlap.
                    var closeRect = (RectTransform)panelRect.Find("Close journal");
                    var headerRect = (RectTransform)panelRect.Find("HeaderText");
                    Assert.That(closeRect, Is.Not.Null);
                    Assert.That(headerRect, Is.Not.Null);
                    Assert.That(RelativeRect(panelRect, closeRect).Overlaps(RelativeRect(panelRect, headerRect)), Is.False,
                        $"Close button overlapped HeaderText at {width}x{height} ({localeTag})");

                    // Tab buttons must not overlap each other.
                    var tabButtons = panelRect.Find("TabBar").GetComponentsInChildren<Button>(false);
                    Assert.That(tabButtons.Length, Is.EqualTo(3));
                    foreach (Button tab in tabButtons)
                    {
                        Rect tabBounds = RelativeRect(panelRect, (RectTransform)tab.transform);
                        foreach (Button other in tabButtons.Where(b => b != tab))
                        {
                            Assert.That(tabBounds.Overlaps(RelativeRect(panelRect, (RectTransform)other.transform)), Is.False,
                                $"{tab.name} overlapped {other.name} at {width}x{height} ({localeTag})");
                        }
                    }
                }
                finally
                {
                    camera.targetTexture = null;
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.worldCamera = null;
                    RenderTexture.ReleaseTemporary(target);
                    Object.DestroyImmediate(cameraObject);
                }

                if (captureFrames)
                {
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "map-quest-journal-actions-320x568-" + localeTag, width, height);
                }
            }
        }

        private static Rect RelativeRect(RectTransform rootRect, RectTransform child)
        {
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(rootRect, child);
            return Rect.MinMaxRect(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y);
        }
    }
}
