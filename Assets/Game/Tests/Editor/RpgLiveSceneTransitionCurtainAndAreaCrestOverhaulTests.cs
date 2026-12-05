using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveSceneTransitionCurtainAndAreaCrestOverhaulTests
    {
        [Test]
        public void ArrivalPlaqueUsesSavedBilingualSoundwellTitle()
        {
            var resolve = typeof(RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul).GetMethod(
                "ResolveLocalizedAreaDisplayName",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.That(resolve, Is.Not.Null);
            var en = SoundwellUiLocalization.Get("hud.title", SoundwellUiLocalization.English);
            var zh = SoundwellUiLocalization.Get("hud.title", SoundwellUiLocalization.Chinese);
            Assert.That(en, Is.Not.EqualTo(zh));
            Assert.That(resolve.Invoke(null, new object[] { "SoundwellTrial", SoundwellUiLocalization.English }), Is.EqualTo(en));
            Assert.That(resolve.Invoke(null, new object[] { "SoundwellTrial", SoundwellUiLocalization.Chinese }), Is.EqualTo(zh));
            Assert.That(resolve.Invoke(null, new object[] { "Bootstrap", SoundwellUiLocalization.Chinese }), Is.EqualTo(string.Empty));
        }

        [Test]
        public void TitleAndEntryScenesNeverShowCurtainOrAreaPlaque()
        {
            Assert.That(RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul.IsTitleOrEntryScene("TitleScreen"), Is.True);
            Assert.That(RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul.IsTitleOrEntryScene("Bootstrap"), Is.True);
            Assert.That(RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul.IsTitleOrEntryScene("MainMenu"), Is.True);
            Assert.That(RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul.IsTitleOrEntryScene("SoundwellKeep"), Is.False);

            var host = new GameObject("TransitionTitleSafetyTest");
            try
            {
                var overhaul = host.AddComponent<RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul>();
                overhaul.TriggerSceneArrival("TitleScreen", false);

                Assert.That(overhaul.CurtainAlpha, Is.EqualTo(0f));
                Assert.That(overhaul.PlaqueAlpha, Is.EqualTo(0f));
                Assert.That(overhaul.IsAnimating, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void GameplaySceneArrivalPlaysSteppedCurtainAndAreaPlaqueThenSettlesToZero()
        {
            var host = new GameObject("TransitionGameplayTest");
            try
            {
                var overhaul = host.AddComponent<RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul>();
                overhaul.TriggerSceneArrival("SoundwellKeep", true);

                Assert.That(overhaul.CurtainAlpha, Is.EqualTo(1f));
                Assert.That(overhaul.CurrentAreaLabel, Is.EqualTo("Soundwell Keep"));
                Assert.That(overhaul.IsAnimating, Is.True);

                // Mid-curtain step: stepped opacity between 0 and 1, plaque fading in.
                overhaul.StepAnimation(0.21f);
                Assert.That(overhaul.CurtainAlpha, Is.GreaterThan(0f).And.LessThan(1f));
                Assert.That(overhaul.PlaqueAlpha, Is.GreaterThan(0f));

                // All created graphics must never block UI input or scroll wheel.
                foreach (Graphic g in host.GetComponentsInChildren<Graphic>(true))
                    Assert.That(g.raycastTarget, Is.False, $"Graphic {g.name} must keep raycastTarget=false.");

                // After full duration, curtain and plaque cleanly settle back to 0.
                overhaul.StepAnimation(3.5f);
                Assert.That(overhaul.CurtainAlpha, Is.EqualTo(0f));
                Assert.That(overhaul.PlaqueAlpha, Is.EqualTo(0f));
                Assert.That(overhaul.IsAnimating, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void ResolveAreaDisplayNameAndQuantizeCurtainAlphaWorkDeterministically()
        {
            Assert.That(RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul.ResolveAreaDisplayName("SoundwellKeep"), Is.EqualTo("Soundwell Keep"));
            Assert.That(RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul.ResolveAreaDisplayName("Linchao_Harbor"), Is.EqualTo("Linchao Harbor"));
            Assert.That(RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul.ResolveAreaDisplayName("TitleScreen"), Is.EqualTo(string.Empty));

            float start = RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul.QuantizeCurtainAlpha(0f);
            float mid = RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul.QuantizeCurtainAlpha(0.5f);
            float end = RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul.QuantizeCurtainAlpha(1f);

            Assert.That(start, Is.EqualTo(1f));
            Assert.That(mid, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(end, Is.EqualTo(0f));
        }
    }
}
