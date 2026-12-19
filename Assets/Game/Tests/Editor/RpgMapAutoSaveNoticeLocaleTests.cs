using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapAutoSaveNoticeLocaleTests
    {
        [Test]
        public void AutoSaveNoticeRefreshesLiveOnLocaleChangeStaysHiddenWhenExpiredAndUnsubscribesOnShutdown()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("MapAutoSaveNoticeLocaleTestHost");
            RpgMapPlayModeController controller = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                controller = host.AddComponent<RpgMapPlayModeController>();
                controller.Initialize(RpgWorldMapId.EchoWell);

                // Hidden notice stays hidden on live locale toggle.
                Assert.That(controller.IsAutoSaveNoticeVisible, Is.False);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(controller.IsAutoSaveNoticeVisible, Is.False);

                // Trigger quick auto-save notice in English, then toggle ZH <-> EN without stepping ProcessInputFrame.
                controller.ProcessInputFrame(new RpgMapInputFrame { QuickAutoSavePressed = true }, 0.016f);
                string expectedEn = RpgUiLocalization.Get("map.runtime.quick_save.complete", RpgUiLocalization.English);
                string expectedZh = RpgUiLocalization.Get("map.runtime.quick_save.complete", RpgUiLocalization.Chinese);

                Assert.That(controller.IsAutoSaveNoticeVisible, Is.True);
                Assert.That(controller.AutoSaveNoticeText, Is.EqualTo(expectedEn));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(controller.IsAutoSaveNoticeVisible, Is.True);
                Assert.That(controller.AutoSaveNoticeText, Is.EqualTo(expectedZh));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(controller.AutoSaveNoticeText, Is.EqualTo(expectedEn));

                // After 3s timeout, notice expires and stays hidden on locale change.
                controller.ProcessInputFrame(default, 3.5f);
                Assert.That(controller.IsAutoSaveNoticeVisible, Is.False);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(controller.IsAutoSaveNoticeVisible, Is.False);

                // Shutdown unsubscribes cleanly; re-initializing re-subscribes.
                controller.Shutdown();
                Assert.That(controller.IsInitialized, Is.False);
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));

                controller.Initialize(RpgWorldMapId.EchoWell);
                controller.ProcessInputFrame(new RpgMapInputFrame { QuickAutoSavePressed = true }, 0.016f);
                Assert.That(controller.AutoSaveNoticeText, Is.EqualTo(expectedEn));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(controller.AutoSaveNoticeText, Is.EqualTo(expectedZh));
            }
            finally
            {
                if (controller != null)
                {
                    controller.Shutdown();
                }

                Object.DestroyImmediate(host);
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }
    }
}
