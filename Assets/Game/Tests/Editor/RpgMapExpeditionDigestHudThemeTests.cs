using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapExpeditionDigestHudThemeTests
    {
        [Test]
        public void LabelsUseThemeFactoryWithoutBestFitShrinkAndButtonsStartAtRestingTint()
        {
            var host = new GameObject("Digest theme test host");
            RpgMapSceneBootstrapper bootstrapper = null;
            RpgMapExpeditionDigestHudPanel panel = null;
            try
            {
                bootstrapper = new RpgMapSceneBootstrapper(hostObject: host);
                panel = new RpgMapExpeditionDigestHudPanel(host.transform, bootstrapper);

                Transform panelRoot = host.transform.Find("MapExpeditionDigestHudPanel");
                Assert.That(panelRoot, Is.Not.Null);

                Text[] labels = panelRoot.GetComponentsInChildren<Text>(true);
                Assert.That(labels.Length, Is.EqualTo(6));
                foreach (Text label in labels)
                {
                    Assert.That(label.font, Is.Not.Null, label.name);
                    Assert.That(label.resizeTextForBestFit, Is.False, label.name);
                    Assert.That(label.resizeTextMinSize, Is.EqualTo(10), label.name);
                    Assert.That(label.resizeTextMaxSize, Is.EqualTo(label.fontSize), label.name);
                    Assert.That(label.raycastTarget, Is.False, label.name);
                }

                panel.LayoutForViewportAspect(0.45f);
                Text header = labels.Single(t => t.name == "HeaderLabel");
                Assert.That(header.fontSize, Is.GreaterThanOrEqualTo(28));
                foreach (Text label in labels)
                    Assert.That(label.resizeTextMaxSize, Is.EqualTo(label.fontSize), label.name);

                panel.LayoutForViewportAspect(16f / 9f);
                Assert.That(header.fontSize, Is.EqualTo(20));
                foreach (Text label in labels)
                    Assert.That(label.resizeTextMaxSize, Is.EqualTo(label.fontSize), label.name);

                Assert.That(panel.Show(), Is.True);
                Button[] buttons = panelRoot.GetComponentsInChildren<Button>(true);
                Assert.That(buttons.Length, Is.EqualTo(2));
                foreach (Button btn in buttons)
                {
                    Assert.That(btn.targetGraphic, Is.Not.Null, btn.name);
                    Color expected = btn.colors.normalColor * btn.colors.colorMultiplier;
                    Color actual = btn.targetGraphic.canvasRenderer.GetColor();
                    Assert.That(actual.r, Is.EqualTo(expected.r).Within(1e-3f), btn.name);
                    Assert.That(actual.g, Is.EqualTo(expected.g).Within(1e-3f), btn.name);
                    Assert.That(actual.b, Is.EqualTo(expected.b).Within(1e-3f), btn.name);
                    Assert.That(actual.a, Is.EqualTo(expected.a).Within(1e-3f), btn.name);
                }
            }
            finally
            {
                panel?.Dispose();
                bootstrapper?.Dispose();
                Object.DestroyImmediate(host);
            }
        }
    }
}
