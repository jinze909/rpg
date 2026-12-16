using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgBattleCinematicsOverlayLocaleTests
    {
        [Test]
        public void ActiveBattleStingerCopyFollowsLiveLocaleAcrossAllKindsAndUnsubscribesOnCleanup()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("BattleCinematicsLocaleTestHost");
            try
            {
                var director = host.AddComponent<RpgBattleCinematicsOverlayDirector>();

                (BattleStingerKind kind, string zhTitle, string zhSubtitle, string enTitle, string enSubtitle)[] cases =
                {
                    (BattleStingerKind.BattleStart, "遭遇战", "迎敌戒备", "BATTLE ENGAGED", "Ready your party"),
                    (BattleStingerKind.GuardBreak, "破绽击破", "趁势追击", "GUARD BROKEN", "Press the advantage"),
                    (BattleStingerKind.Victory, "战斗胜利", "潮声暂息", "VICTORY", "The tide falls quiet")
                };

                for (int i = 0; i < cases.Length; i++)
                {
                    var c = cases[i];
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    director.TriggerStinger(c.kind);
                    director.StepAnimation(0.25f);

                    Assert.IsTrue(director.IsPlayingStinger);
                    Assert.AreEqual(1f, director.CurrentRibbonAlpha, 0.001f);
                    Assert.AreEqual(c.zhTitle, director.CurrentTitle);
                    Assert.AreEqual(c.zhSubtitle, director.CurrentSubtitle);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.IsTrue(director.IsPlayingStinger);
                    Assert.AreEqual(1f, director.CurrentRibbonAlpha, 0.001f);
                    Assert.AreEqual(c.enTitle, director.CurrentTitle);
                    Assert.AreEqual(c.enSubtitle, director.CurrentSubtitle);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.AreEqual(c.zhTitle, director.CurrentTitle);
                    Assert.AreEqual(c.zhSubtitle, director.CurrentSubtitle);

                    director.CancelStinger();
                    Assert.IsFalse(director.IsPlayingStinger);
                }

                // Custom title/subtitle overrides should stay intact across live locale switches.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                director.TriggerStinger(BattleStingerKind.BattleStart, "Custom Boss", null);
                director.StepAnimation(0.25f);
                Assert.AreEqual("Custom Boss", director.CurrentTitle);
                Assert.AreEqual("迎敌戒备", director.CurrentSubtitle);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.AreEqual("Custom Boss", director.CurrentTitle);
                Assert.AreEqual("Ready your party", director.CurrentSubtitle);

                director.CleanupVisuals();
                Assert.IsFalse(director.IsPlayingStinger);
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(host);
            }
        }
    }
}
