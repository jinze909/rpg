using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgUiThemeScreenCanvasTests
    {
        [Test]
        public void CreateScreenCanvasConfiguresOverlayCanvasScalerAndRaycaster()
        {
            var root = new GameObject("UiTheme screen canvas test root");
            try
            {
                Canvas canvas = RpgUiTheme.CreateScreenCanvas(root.transform, "Screen canvas", 154);

                Assert.That(canvas, Is.Not.Null);
                GameObject canvasObject = canvas.gameObject;
                Assert.That(canvasObject.name, Is.EqualTo("Screen canvas"));
                Assert.That(canvasObject.transform.parent, Is.SameAs(root.transform));
                Assert.That(canvasObject.transform, Is.InstanceOf<RectTransform>());
                Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
                Assert.That(canvas.sortingOrder, Is.EqualTo(154));

                var scaler = canvasObject.GetComponent<CanvasScaler>();
                Assert.That(scaler, Is.Not.Null);
                Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(scaler.referenceResolution, Is.EqualTo(
                    new Vector2(RpgUiTheme.ReferenceWidth, RpgUiTheme.ReferenceHeight)));
                Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(960f, 540f)));
                Assert.That(scaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
                Assert.That(scaler.matchWidthOrHeight, Is.EqualTo(0.5f));

                Assert.That(canvasObject.GetComponent<GraphicRaycaster>(), Is.Not.Null);
                Assert.That(canvasObject.transform.childCount, Is.EqualTo(0),
                    "The screen canvas is empty; views build their own panels on it.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
