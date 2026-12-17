using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapBestiaryHudThemeTests
    {
        [Test]
        public void LabelsUseThemeBestFitAndSyncMaxSizeAcrossLayouts()
        {
            var host = new GameObject("Bestiary theme test host");
            RpgMapSceneBootstrapper bootstrapper = null;
            RpgMapBestiaryHudPanel panel = null;
            try
            {
                bootstrapper = new RpgMapSceneBootstrapper(hostObject: host);
                panel = new RpgMapBestiaryHudPanel(host.transform, bootstrapper);

                Text[] labels = host.GetComponentsInChildren<Text>(true);
                Assert.That(labels.Length, Is.GreaterThanOrEqualTo(6));
                foreach (Text label in labels)
                {
                    Assert.That(label.resizeTextForBestFit, Is.True, label.name);
                    Assert.That(label.resizeTextMinSize, Is.EqualTo(10), label.name);
                    Assert.That(label.resizeTextMaxSize, Is.EqualTo(label.fontSize), label.name);
                    Assert.That(label.raycastTarget, Is.False, label.name);
                }

                panel.ApplyLayoutForViewportAspect(0.45f);
                Text header = labels.Single(t => t.name == "HeaderLabel");
                Assert.That(header.fontSize, Is.EqualTo(34));
                foreach (Text label in host.GetComponentsInChildren<Text>(true))
                    Assert.That(label.resizeTextMaxSize, Is.EqualTo(label.fontSize), label.name);

                panel.ApplyLayoutForViewportAspect(16f / 9f);
                Assert.That(header.fontSize, Is.EqualTo(18));
                foreach (Text label in host.GetComponentsInChildren<Text>(true))
                    Assert.That(label.resizeTextMaxSize, Is.EqualTo(label.fontSize), label.name);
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
