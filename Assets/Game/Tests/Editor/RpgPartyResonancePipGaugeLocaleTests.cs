using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgPartyResonancePipGaugeLocaleTests
    {
        [Test]
        public void ActiveResonanceGaugeFollowsLiveLocalePreservesClampAndUnsubscribesOnCleanup()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("PartyResonancePipGaugeLocaleTestHost");
            RpgPartyResonancePipGaugeDirector director = null;
            try
            {
                director = host.AddComponent<RpgPartyResonancePipGaugeDirector>();

                // Partial charge: live ZH <-> EN caption switch without calling StepGauge.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                director.ShowGauge(currentPips: 3, maxPips: 5, viewportWidth: 260f);
                Assert.That(director.IsGaugeVisible, Is.True);
                Assert.That(director.CurrentPips, Is.EqualTo(3));
                Assert.That(director.MaxPips, Is.EqualTo(5));
                Assert.That(director.IsResonanceFull, Is.False);
                Assert.That(director.CaptionLabelText, Is.EqualTo("共鸣"));
                Assert.That(director.GaugeRect.sizeDelta.x, Is.EqualTo(119.6f).Within(0.01f));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.CaptionLabelText, Is.EqualTo("RESONANCE"));
                Assert.That(director.CurrentPips, Is.EqualTo(3));
                Assert.That(director.GaugeRect.sizeDelta.x, Is.EqualTo(119.6f).Within(0.01f));

                // Full charge state updates live across locale switch.
                director.ShowGauge(currentPips: 5, maxPips: 5, viewportWidth: 320f);
                Assert.That(director.IsResonanceFull, Is.True);
                Assert.That(director.CaptionLabelText, Is.EqualTo("RESONANCE"));
                Assert.That(director.GaugeRect.sizeDelta.x, Is.EqualTo(147.2f).Within(0.01f));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.CaptionLabelText, Is.EqualTo("共鸣"));
                Assert.That(director.IsResonanceFull, Is.True);
                Assert.That(director.GaugeRect.sizeDelta.x, Is.EqualTo(147.2f).Within(0.01f));

                // Hidden gauge remains hidden across locale switches.
                director.HideGauge();
                Assert.That(director.IsGaugeVisible, Is.False);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.IsGaugeVisible, Is.False);

                // Cleanup unsubscribes safely, and re-showing re-subscribes for live updates.
                director.ShowGauge(currentPips: 2, maxPips: 4);
                director.CleanupVisuals();
                Assert.That(director.IsGaugeVisible, Is.False);
                Assert.That(director.GaugeCanvas, Is.Null);
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));

                director.ShowGauge(currentPips: 4, maxPips: 4, viewportWidth: 260f);
                Assert.That(director.CaptionLabelText, Is.EqualTo("RESONANCE"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.CaptionLabelText, Is.EqualTo("共鸣"));
                Assert.That(director.GaugeRect.sizeDelta.x, Is.EqualTo(119.6f).Within(0.01f));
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
