using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapHudSharedLabelsTests
    {
        [Test]
        public void StatusOverlayHudLabelsUseSharedPresentationFontAndBestFitBounds()
        {
            var root = new GameObject("Status overlay shared label probe");
            RpgMapStatusOverlayHud hud = null;
            try
            {
                hud = new RpgMapStatusOverlayHud(root.transform);
                hud.LayoutForViewportAspect(16f / 9f);
                Font expectedFont = RpgUiLocalization.ResolveUiTextFontOrBuiltin();
                var canvas = root.GetComponentInChildren<Canvas>();
                Text environment = canvas.transform.Find("EnvironmentStatusPanel/EnvironmentLabel").GetComponent<Text>();
                Text waypoint = canvas.transform.Find("WaypointEconomyPanel/WaypointEconomyLabel").GetComponent<Text>();
                Text toast = canvas.transform.Find("ToastBannerPanel/ToastLabel").GetComponent<Text>();

                foreach (var entry in new[]
                {
                    (Label: environment, ExpectedSize: 18, ExpectedAlign: TextAnchor.MiddleLeft),
                    (Label: waypoint, ExpectedSize: 18, ExpectedAlign: TextAnchor.MiddleRight),
                    (Label: toast, ExpectedSize: 17, ExpectedAlign: TextAnchor.MiddleCenter)
                })
                {
                    Assert.AreSame(expectedFont, entry.Label.font, entry.Label.name);
                    Assert.AreEqual(entry.ExpectedSize, entry.Label.fontSize, entry.Label.name);
                    Assert.IsTrue(entry.Label.resizeTextForBestFit, entry.Label.name);
                    Assert.AreEqual(12, entry.Label.resizeTextMinSize, entry.Label.name);
                    Assert.AreEqual(entry.ExpectedAlign, entry.Label.alignment, entry.Label.name);
                    Assert.IsFalse(entry.Label.raycastTarget, entry.Label.name);
                    Assert.AreEqual(HorizontalWrapMode.Wrap, entry.Label.horizontalOverflow, entry.Label.name);
                    Assert.AreEqual(VerticalWrapMode.Truncate, entry.Label.verticalOverflow, entry.Label.name);
                }
            }
            finally
            {
                hud?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void QuickMenuDockLabelsUseSharedPresentationFontAndKeepDesktopFixedType()
        {
            var root = new GameObject("QuickMenu shared label probe");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var router = new RpgMapMenuRouter(root.transform, boot, new RpgMapCampHavenService()))
                using (var dock = new RpgMapQuickMenuDockHud(root.transform, router))
                {
                    dock.LayoutForViewportAspect(16f / 9f);
                    Font expectedFont = RpgUiLocalization.ResolveUiTextFontOrBuiltin();
                    Transform panel = root.transform.Find("MapQuickMenuDockHud/QuickMenuDockPanel");
                    Assert.IsNotNull(panel);
                    Button[] buttons = panel.GetComponentsInChildren<Button>(true);
                    Assert.AreEqual(dock.DisplayedButtonCount, buttons.Length);

                    foreach (Button button in buttons)
                    {
                        Text label = button.transform.Find("Text")?.GetComponent<Text>();
                        Assert.IsNotNull(label, button.name);
                        Assert.AreSame(expectedFont, label.font, button.name);
                        Assert.AreEqual(16, label.fontSize, button.name);
                        Assert.IsFalse(label.resizeTextForBestFit, button.name);
                        Assert.AreEqual(TextAnchor.MiddleCenter, label.alignment, button.name);
                        Assert.IsFalse(label.raycastTarget, button.name);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
