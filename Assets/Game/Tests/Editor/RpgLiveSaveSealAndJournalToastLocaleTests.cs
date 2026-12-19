using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveSaveSealAndJournalToastLocaleTests
    {
        [Test]
        public void LocalizedToastsFollowLiveLocaleWhileCustomLabelsAndHiddenStateStayIntact()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("LiveSaveSealToastLocaleTestHost");
            RpgLiveSaveSealAndJournalToastOverhaul toast = null;
            try
            {
                toast = host.AddComponent<RpgLiveSaveSealAndJournalToastOverhaul>();

                // SaveSeal default toast refreshes live ZH <-> EN without re-triggering.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(toast.TriggerLocalizedToast(RpgToastCrestKind.SaveSeal), Is.True);
                toast.StepToast(0.4f);
                Assert.That(toast.IsToastVisible, Is.True);
                Assert.That(toast.CurrentLabel, Is.EqualTo("已封存记录"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(toast.IsToastVisible, Is.True);
                Assert.That(toast.CurrentLabel, Is.EqualTo("Record Sealed"));

                // JournalQuill default toast refreshes live EN <-> ZH.
                Assert.That(toast.TriggerLocalizedToast(RpgToastCrestKind.JournalQuill), Is.True);
                toast.StepToast(0.4f);
                Assert.That(toast.CurrentLabel, Is.EqualTo("Journal Updated"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(toast.CurrentLabel, Is.EqualTo("行记已更新"));

                // Explicit custom label stays intact across live locale toggle.
                Assert.That(toast.TriggerToast("Custom Seal", RpgToastCrestKind.SaveSeal), Is.True);
                toast.StepToast(0.4f);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(toast.CurrentLabel, Is.EqualTo("Custom Seal"));

                // Cleared toast stays hidden across live locale toggle.
                toast.ClearToast();
                Assert.That(toast.IsToastVisible, Is.False);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(toast.IsToastVisible, Is.False);

                // Destroy unsubscribes cleanly without throwing on subsequent locale changes.
                Object.DestroyImmediate(host);
                host = null;
                toast = null;
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
            }
            finally
            {
                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }

                RpgLiveSaveSealAndJournalToastOverhaul.ReleaseCachedSprites();
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }
    }
}
