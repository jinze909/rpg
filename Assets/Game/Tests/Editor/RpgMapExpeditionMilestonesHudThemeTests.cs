using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapExpeditionMilestonesHudThemeTests
    {
        [Test]
        public void LabelsUseThemeFactoryWithoutBestFitShrinkAndSyncMaxSizeAcrossLayouts()
        {
            var host = new GameObject("Milestones theme test host");
            RpgMapSceneBootstrapper bootstrapper = null;
            RpgMapExpeditionMilestonesHudPanel panel = null;
            try
            {
                bootstrapper = new RpgMapSceneBootstrapper(hostObject: host);
                panel = new RpgMapExpeditionMilestonesHudPanel(host.transform, bootstrapper);

                Transform panelRoot = host.transform.Find("MapExpeditionMilestonesHudPanel");
                Assert.That(panelRoot, Is.Not.Null);

                Text[] labels = panelRoot.GetComponentsInChildren<Text>(true);
                Assert.That(labels.Length, Is.GreaterThanOrEqualTo(5));
                foreach (Text label in labels)
                {
                    Assert.That(label.font, Is.Not.Null, label.name);
                    Assert.That(label.resizeTextForBestFit, Is.False, label.name);
                    Assert.That(label.resizeTextMinSize, Is.EqualTo(10), label.name);
                    Assert.That(label.resizeTextMaxSize, Is.EqualTo(label.fontSize), label.name);
                    Assert.That(label.raycastTarget, Is.False, label.name);
                }

                panel.ApplyLayoutForViewportAspect(0.45f);
                Text header = panelRoot.GetComponentsInChildren<Text>(true).Single(t => t.name == "HeaderLabel");
                Assert.That(header.fontSize, Is.GreaterThanOrEqualTo(36));
                foreach (Text label in panelRoot.GetComponentsInChildren<Text>(true))
                    Assert.That(label.resizeTextMaxSize, Is.EqualTo(label.fontSize), label.name);

                panel.ApplyLayoutForViewportAspect(16f / 9f);
                Assert.That(header.fontSize, Is.EqualTo(15));
                foreach (Text label in panelRoot.GetComponentsInChildren<Text>(true))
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
