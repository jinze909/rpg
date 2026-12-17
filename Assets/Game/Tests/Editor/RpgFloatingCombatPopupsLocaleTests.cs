using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgFloatingCombatPopupsLocaleTests
    {
        [Test]
        public void LocalizedStatusPopupsRefreshLiveWhileCustomAndNumericPopupsStayIntactAndCleanupUnsubscribes()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("FloatingCombatPopupsLocaleTestHost");
            RpgFloatingCombatPopupsDirector director = null;
            try
            {
                director = host.AddComponent<RpgFloatingCombatPopupsDirector>();

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                director.SpawnStatus(CombatPopupKind.Guard, new Vector2(0.4f, 0.5f));
                director.SpawnStatus(CombatPopupKind.Expose, new Vector2(0.6f, 0.5f));
                director.SpawnDamage(24, new Vector2(0.5f, 0.6f), isCritical: true);
                director.SpawnStatus(CombatPopupKind.Guard, "CUSTOM", new Vector2(0.5f, 0.4f));

                Assert.That(director.ActivePopupCount, Is.EqualTo(4));
                Assert.That(director.GetActivePopupText(0), Is.EqualTo("格挡"));
                Assert.That(director.GetActivePopupText(1), Is.EqualTo("破防"));
                Assert.That(director.GetActivePopupText(2), Is.EqualTo("-24!"));
                Assert.That(director.GetActivePopupText(3), Is.EqualTo("CUSTOM"));

                // Live switch to English refreshes localized status popups immediately while preserving numeric/custom labels.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.GetActivePopupText(0), Is.EqualTo("GUARD"));
                Assert.That(director.GetActivePopupText(1), Is.EqualTo("EXPOSE"));
                Assert.That(director.GetActivePopupText(2), Is.EqualTo("-24!"));
                Assert.That(director.GetActivePopupText(3), Is.EqualTo("CUSTOM"));

                // Live switch back to Chinese.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.GetActivePopupText(0), Is.EqualTo("格挡"));
                Assert.That(director.GetActivePopupText(1), Is.EqualTo("破防"));

                // Cleanup unsubscribes safely; subsequent spawns re-subscribe cleanly.
                director.CleanupVisuals();
                Assert.That(director.PopupCanvas, Is.Null);
                Assert.That(director.ActivePopupCount, Is.EqualTo(0));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                Assert.That(director.PopupCanvas, Is.Null);

                director.SpawnStatus(CombatPopupKind.Expose, new Vector2(0.5f, 0.5f));
                Assert.That(director.GetActivePopupText(0), Is.EqualTo("EXPOSE"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.GetActivePopupText(0), Is.EqualTo("破防"));
            }
            finally
            {
                if (director != null)
                {
                    director.CleanupVisuals();
                }

                Object.DestroyImmediate(host);
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }
    }
}
