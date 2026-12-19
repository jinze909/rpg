using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgPartyVitalsRibbonLocaleTests
    {
        [Test]
        public void VitalsRibbonFollowsLiveLocaleAcrossDefaultCustomFadeHiddenAndCleanupReshow()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("PartyVitalsRibbonLocaleTestHost");
            RpgPartyVitalsRibbonDirector director = null;
            try
            {
                director = host.AddComponent<RpgPartyVitalsRibbonDirector>();

                // Default actor name: live ZH <-> EN refresh without calling AdvanceSimulation.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                director.SetVitals(64, 100, 28, 40);
                director.AdvanceSimulation(0f, 360f, 640f);
                Assert.That(director.OverlayCanvas.gameObject.activeSelf, Is.True);
                Assert.That(director.PanelRect.sizeDelta.x, Is.EqualTo(176f).Within(0.01f));
                Assert.That(director.ActorLabelText, Is.EqualTo("林潮"));
                Assert.That(director.HpLabelText, Is.EqualTo("生命 64/100"));
                Assert.That(director.ResonanceLabelText, Is.EqualTo("共鸣 28/40"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.ActorLabelText, Is.EqualTo("Lin Chao"));
                Assert.That(director.HpLabelText, Is.EqualTo("HP 64/100"));
                Assert.That(director.ResonanceLabelText, Is.EqualTo("RES 28/40"));

                // Custom actor display name persists while HP/RES prefixes switch live.
                director.SetVitals(64, 100, 28, 40, "韩峤");
                Assert.That(director.ActorLabelText, Is.EqualTo("韩峤"));
                Assert.That(director.HpLabelText, Is.EqualTo("HP 64/100"));
                Assert.That(director.ResonanceLabelText, Is.EqualTo("RES 28/40"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.ActorLabelText, Is.EqualTo("韩峤"));
                Assert.That(director.HpLabelText, Is.EqualTo("生命 64/100"));
                Assert.That(director.ResonanceLabelText, Is.EqualTo("共鸣 28/40"));

                // Mid-fade-out live locale refresh updates text without halting fade-out.
                director.ClearOverride();
                director.AdvanceSimulation(0.05f, 360f, 640f);
                float midFadeAlpha = director.CurrentAlpha;
                Assert.That(midFadeAlpha, Is.GreaterThan(0.01f).And.LessThan(1f));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.ActorLabelText, Is.EqualTo("Lin Chao"));
                Assert.That(director.HpLabelText, Is.EqualTo("HP 64/100"));
                Assert.That(director.ResonanceLabelText, Is.EqualTo("RES 28/40"));
                Assert.That(director.CurrentAlpha, Is.EqualTo(midFadeAlpha).Within(0.0001f));

                // Hidden state stays hidden across live locale toggle.
                director.AdvanceSimulation(0.2f, 360f, 640f);
                Assert.That(director.CurrentAlpha, Is.EqualTo(0f).Within(0.0001f));
                Assert.That(director.OverlayCanvas.gameObject.activeSelf, Is.False);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.OverlayCanvas.gameObject.activeSelf, Is.False);
                Assert.That(director.CurrentAlpha, Is.EqualTo(0f).Within(0.0001f));

                // Cleanup unsubscribes safely; subsequent SetVitals re-subscribes and re-applies portrait layout.
                director.CleanupVisuals();
                Assert.That(director.OverlayCanvas, Is.Null);
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                Assert.That(director.OverlayCanvas, Is.Null);

                director.SetVitals(45, 100, 12, 40);
                director.AdvanceSimulation(0f, 360f, 640f);
                Assert.That(director.PanelRect.sizeDelta.x, Is.EqualTo(176f).Within(0.01f));
                Assert.That(director.ActorLabelText, Is.EqualTo("Lin Chao"));
                Assert.That(director.HpLabelText, Is.EqualTo("HP 45/100"));
                Assert.That(director.ResonanceLabelText, Is.EqualTo("RES 12/40"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.ActorLabelText, Is.EqualTo("林潮"));
                Assert.That(director.HpLabelText, Is.EqualTo("生命 45/100"));
                Assert.That(director.ResonanceLabelText, Is.EqualTo("共鸣 12/40"));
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
