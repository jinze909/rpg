using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgCombatStatusIconsLocaleTests
    {
        [Test]
        public void ActiveStatusBadgesFollowLiveLocaleAcrossAllKindsAndUnsubscribeOnCleanup()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("CombatStatusIconsLocaleTestHost");
            RpgCombatStatusIconsDirector director = null;
            try
            {
                director = host.AddComponent<RpgCombatStatusIconsDirector>();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                director.SetStatus(CombatStatusBadgeKind.GuardUp, 3);
                director.SetStatus(CombatStatusBadgeKind.Broken, 1);
                director.SetStatus(CombatStatusBadgeKind.Focus, 2);
                director.SetStatus(CombatStatusBadgeKind.Inspired, 4);
                director.SetStatus(CombatStatusBadgeKind.Wounded, 5);

                Assert.That(director.IsStripVisible, Is.True);
                Assert.That(director.ActiveBadgeCount, Is.EqualTo(5));
                Text[] labels = director.StatusCanvas.GetComponentsInChildren<Text>(true);
                Assert.That(labels.Length, Is.EqualTo(RpgCombatStatusIconsDirector.MaxVisibleBadges));

                Assert.That(labels[0].text, Is.EqualTo("护 3"));
                Assert.That(labels[1].text, Is.EqualTo("破 1"));
                Assert.That(labels[2].text, Is.EqualTo("凝 2"));
                Assert.That(labels[3].text, Is.EqualTo("振 4"));
                Assert.That(labels[4].text, Is.EqualTo("伤 5"));

                // Live switch to English without calling StepBadges.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.IsStripVisible, Is.True);
                Assert.That(labels[0].text, Is.EqualTo("GRD 3"));
                Assert.That(labels[1].text, Is.EqualTo("BRK 1"));
                Assert.That(labels[2].text, Is.EqualTo("FOC 2"));
                Assert.That(labels[3].text, Is.EqualTo("INS 4"));
                Assert.That(labels[4].text, Is.EqualTo("WND 5"));

                // Live switch back to Chinese without calling StepBadges.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(labels[0].text, Is.EqualTo("护 3"));
                Assert.That(labels[1].text, Is.EqualTo("破 1"));
                Assert.That(labels[2].text, Is.EqualTo("凝 2"));
                Assert.That(labels[3].text, Is.EqualTo("振 4"));
                Assert.That(labels[4].text, Is.EqualTo("伤 5"));

                // Cleared strip stays hidden across locale changes.
                director.ClearStatuses();
                Assert.That(director.IsStripVisible, Is.False);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.IsStripVisible, Is.False);

                // Cleanup unsubscribes safely.
                director.SetStatus(CombatStatusBadgeKind.GuardUp, 2);
                director.CleanupVisuals();
                Assert.That(director.IsStripVisible, Is.False);
                Assert.That(director.StatusCanvas, Is.Null);
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
            }
            finally
            {
                if (director != null)
                {
                    director.CleanupVisuals();
                }

                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(host);
            }
        }
    }
}
