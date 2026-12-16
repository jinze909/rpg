using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgBossBreakMeterLocaleTests
    {
        [Test]
        public void ActiveBreakMeterFollowsLiveLocaleAcrossGuardAndBrokenStatesAndUnsubscribesOnCleanup()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("BossBreakMeterLocaleTestHost");
            RpgBossBreakMeterDirector director = null;
            try
            {
                director = host.AddComponent<RpgBossBreakMeterDirector>();

                // Guard state: live ZH <-> EN switch without calling StepMeter.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                director.SetShields(3, 4);
                Assert.That(director.IsMeterVisible, Is.True);
                Assert.That(director.IsBroken, Is.False);
                Assert.That(director.StatusLabelText, Is.EqualTo("架势"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.IsMeterVisible, Is.True);
                Assert.That(director.StatusLabelText, Is.EqualTo("GUARD"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.StatusLabelText, Is.EqualTo("架势"));

                // Broken state: live ZH <-> EN switch without calling StepMeter.
                director.SetShields(0, 4);
                Assert.That(director.IsBroken, Is.True);
                Assert.That(director.StatusLabelText, Is.EqualTo("破防"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.IsBroken, Is.True);
                Assert.That(director.StatusLabelText, Is.EqualTo("BROKEN"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.StatusLabelText, Is.EqualTo("破防"));

                // Hidden meter stays hidden across locale changes.
                director.HideMeter();
                Assert.That(director.IsMeterVisible, Is.False);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.IsMeterVisible, Is.False);

                // Cleanup unsubscribes safely.
                director.SetShields(2, 4);
                director.CleanupVisuals();
                Assert.That(director.IsMeterVisible, Is.False);
                Assert.That(director.MeterCanvas, Is.Null);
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
