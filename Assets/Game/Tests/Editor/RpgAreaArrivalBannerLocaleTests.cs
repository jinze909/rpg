using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgAreaArrivalBannerLocaleTests
    {
        [Test]
        public void ActiveStoryAreaBannerFollowsLiveLocaleAcrossLinchaoAndOldGuardCampAndUnsubscribesOnCleanup()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("AreaArrivalLocaleTestHost");
            var worldRoot = new GameObject("AreaArrivalLocaleWorldRoot");
            LinchaoSquareWorld linchao = null;
            OldGuardCampWorld camp = null;
            try
            {
                var director = host.AddComponent<RpgAreaArrivalBannerDirector>();
                var refresh = typeof(RpgAreaArrivalBannerDirector).GetMethod("RefreshStoryArea",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(refresh, Is.Not.Null);

                // Linchao Square live ZH <-> EN switch
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                linchao = LinchaoSquareWorld.Attach(worldRoot.transform, worldRoot.transform);
                refresh.Invoke(director, null);
                director.StepAnimation(0.5f);

                Assert.That(director.IsBannerVisible, Is.True);
                Assert.That(director.BannerAlpha, Is.EqualTo(1f).Within(0.01f));
                Assert.That(director.CurrentTitle, Is.EqualTo("临潮广场"));
                Assert.That(director.CurrentSubtitle, Is.EqualTo("潮汐镇 · 中心石阶"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.IsBannerVisible, Is.True);
                Assert.That(director.BannerAlpha, Is.EqualTo(1f).Within(0.01f));
                Assert.That(director.CurrentTitle, Is.EqualTo("LINCHAO SQUARE"));
                Assert.That(director.CurrentSubtitle, Is.EqualTo("Tide Harbor"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.CurrentTitle, Is.EqualTo("临潮广场"));
                Assert.That(director.CurrentSubtitle, Is.EqualTo("潮汐镇 · 中心石阶"));

                linchao.Dispose();
                linchao = null;
                refresh.Invoke(director, null);
                Assert.That(director.IsBannerVisible, Is.False);

                // Old Guard Camp live EN <-> ZH switch
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                camp = OldGuardCampWorld.Attach(worldRoot.transform, worldRoot.transform);
                refresh.Invoke(director, null);
                director.StepAnimation(0.5f);

                Assert.That(director.IsBannerVisible, Is.True);
                Assert.That(director.CurrentTitle, Is.EqualTo("OLD GUARD CAMP"));
                Assert.That(director.CurrentSubtitle, Is.EqualTo("Night Patrol"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.CurrentTitle, Is.EqualTo("旧守备营"));
                Assert.That(director.CurrentSubtitle, Is.EqualTo("夜巡营地 · 残垣哨所"));

                camp.Dispose();
                camp = null;
                refresh.Invoke(director, null);

                // Custom ShowBanner text is preserved on locale switch.
                director.ShowBanner("Custom Area", "Custom Sub", includeCurtain: false);
                director.StepAnimation(0.5f);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.CurrentTitle, Is.EqualTo("Custom Area"));
                Assert.That(director.CurrentSubtitle, Is.EqualTo("Custom Sub"));

                director.CleanupVisuals();
                Assert.That(director.IsBannerVisible, Is.False);
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
            }
            finally
            {
                linchao?.Dispose();
                camp?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(worldRoot);
                Object.DestroyImmediate(host);
            }
        }
    }
}
