using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgBattleResolutionBannerLocaleTests
    {
        [Test]
        public void ActiveResolutionBannerFollowsLiveLocaleAcrossAllKindsAndUnsubscribesOnCleanup()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("BattleResolutionBannerLocaleTestHost");
            RpgBattleResolutionBannerDirector director = null;
            try
            {
                director = host.AddComponent<RpgBattleResolutionBannerDirector>();

                // Victory: live ZH <-> EN switch without calling StepBanner.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                director.ShowResolution(BattleResolutionKind.Victory);
                Assert.That(director.IsBannerVisible, Is.True);
                Assert.That(director.TitleLabelText, Is.EqualTo("战局已定"));
                Assert.That(director.SubtitleLabelText, Is.EqualTo("压制成功"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.IsBannerVisible, Is.True);
                Assert.That(director.TitleLabelText, Is.EqualTo("VICTORY"));
                Assert.That(director.SubtitleLabelText, Is.EqualTo("Encounter Cleared"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.TitleLabelText, Is.EqualTo("战局已定"));
                Assert.That(director.SubtitleLabelText, Is.EqualTo("压制成功"));

                // ObjectiveResolved: live ZH <-> EN switch.
                director.ShowResolution(BattleResolutionKind.ObjectiveResolved);
                Assert.That(director.TitleLabelText, Is.EqualTo("局势平息"));
                Assert.That(director.SubtitleLabelText, Is.EqualTo("以理止戈"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.TitleLabelText, Is.EqualTo("TRUCE SECURED"));
                Assert.That(director.SubtitleLabelText, Is.EqualTo("Resolved Without Bloodshed"));

                // Retreat: live EN <-> ZH switch.
                director.ShowResolution(BattleResolutionKind.Retreat);
                Assert.That(director.TitleLabelText, Is.EqualTo("RETREATED"));
                Assert.That(director.SubtitleLabelText, Is.EqualTo("Disengaged Safely"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.TitleLabelText, Is.EqualTo("安全撤离"));
                Assert.That(director.SubtitleLabelText, Is.EqualTo("暂避锋芒"));

                // Custom title is preserved while default subtitle updates live.
                director.ShowResolution(BattleResolutionKind.Victory, customTitle: "DUEL WON");
                Assert.That(director.TitleLabelText, Is.EqualTo("DUEL WON"));
                Assert.That(director.SubtitleLabelText, Is.EqualTo("压制成功"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.TitleLabelText, Is.EqualTo("DUEL WON"));
                Assert.That(director.SubtitleLabelText, Is.EqualTo("Encounter Cleared"));

                // Dismissed banner stays hidden on locale switch.
                director.DismissBanner();
                Assert.That(director.IsBannerVisible, Is.False);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.IsBannerVisible, Is.False);

                // Cleanup unsubscribes safely.
                director.ShowResolution(BattleResolutionKind.Victory);
                director.CleanupVisuals();
                Assert.That(director.IsBannerVisible, Is.False);
                Assert.That(director.BannerCanvas, Is.Null);
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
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
