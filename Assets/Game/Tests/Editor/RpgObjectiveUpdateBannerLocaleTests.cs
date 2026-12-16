using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgObjectiveUpdateBannerLocaleTests
    {
        [Test]
        public void ActiveObjectiveBannerTagFollowsLiveLocaleAcrossAllKindsAndUnsubscribesOnCleanup()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("ObjectiveBannerLocaleTestHost");
            try
            {
                var director = host.AddComponent<RpgObjectiveUpdateBannerDirector>();

                (ObjectiveBannerKind kind, string zhTag, string enTag, string message)[] cases =
                {
                    (ObjectiveBannerKind.ObjectiveUpdated, "目标更新", "OBJECTIVE", "检查井口铃绳"),
                    (ObjectiveBannerKind.ClueDiscovered, "新线索", "CLUE", "发现盐井账册残页"),
                    (ObjectiveBannerKind.ObjectiveCompleted, "目标达成", "COMPLETE", "完成红盐港交接")
                };

                for (int i = 0; i < cases.Length; i++)
                {
                    var c = cases[i];
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    director.EnqueueBanner(c.kind, c.message);
                    director.StepBanner(0.5f);

                    Assert.IsTrue(director.IsShowingBanner);
                    Assert.AreEqual(1f, director.CurrentAlpha, 0.001f);
                    Assert.AreEqual(c.zhTag, director.CurrentTag);
                    Assert.AreEqual(c.message, director.CurrentMessage);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.IsTrue(director.IsShowingBanner);
                    Assert.AreEqual(1f, director.CurrentAlpha, 0.001f);
                    Assert.AreEqual(c.enTag, director.CurrentTag);
                    Assert.AreEqual(c.message, director.CurrentMessage);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.AreEqual(c.zhTag, director.CurrentTag);

                    // Advance past full duration to clear before next kind.
                    director.StepBanner(4.0f);
                    Assert.IsFalse(director.IsShowingBanner);
                }

                director.CleanupVisuals();
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(host);
            }
        }
    }
}
