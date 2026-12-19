using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapDiscoveryBannerLocaleTests
    {
        [Test]
        public void DiscoveryBannerRefreshesActiveAndQueuedToastsLiveOnLocaleChangesAndUnsubscribesOnDispose()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapDiscoveryBannerLocaleTestRoot");
            RpgMapDiscoveryBannerHud banner = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                banner = new RpgMapDiscoveryBannerHud(root.transform);

                Assert.IsTrue(RpgWorldLandmarkCatalog.TryGetMarker(
                    RpgWorldMapId.EchoWell, "sw.entry-shaft", out RpgMapLandmarkMarker beacon));
                Assert.IsTrue(banner.EnqueueLandmarkDiscovered(beacon));
                Assert.IsTrue(banner.EnqueueQuestCompleted(new RpgLandmarkQuestRewardResult(
                    "q.sw.clear-drain-grate", "清理沉降排水栅", RpgLandmarkQuestState.Completed,
                    true, "主厅涉水噪声下降")));

                Assert.IsTrue(banner.IsShowing);
                Assert.AreEqual(1, banner.QueuedCount);
                Assert.AreEqual("发现新地标 · " + beacon.TitleZh, banner.CurrentHeadline);
                StringAssert.Contains("已解锁快速传送灯标", banner.CurrentSubtitle);

                // Switch to English while landmark toast is active.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.IsTrue(banner.IsShowing);
                Assert.AreEqual("New Landmark · " + beacon.TitleZh, banner.CurrentHeadline);
                StringAssert.Contains("Fast-Travel Beacon Unlocked", banner.CurrentSubtitle);

                // Advance to queued quest completion toast: it renders directly in English.
                banner.Step(4.0f);
                Assert.IsTrue(banner.IsShowing);
                Assert.AreEqual(0, banner.QueuedCount);
                Assert.AreEqual("Landmark Quest Complete · 清理沉降排水栅", banner.CurrentHeadline);
                Assert.AreEqual("主厅涉水噪声下降", banner.CurrentSubtitle);

                // Switch back to Chinese while quest toast is active.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.AreEqual("地标任务完成 · 清理沉降排水栅", banner.CurrentHeadline);

                banner.Step(4.0f);
                Assert.IsFalse(banner.IsShowing);

                // Custom Enqueue copy stays untouched across locale switches.
                Assert.IsTrue(banner.Enqueue("Custom Headline", "Custom Subtitle"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.AreEqual("Custom Headline", banner.CurrentHeadline);
                Assert.AreEqual("Custom Subtitle", banner.CurrentSubtitle);

                banner.Dispose();
                Assert.IsTrue(banner.IsDisposed);
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
            }
            finally
            {
                banner?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }
    }
}
