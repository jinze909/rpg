using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgBattleActionBannerLocaleTests
    {
        [Test]
        public void ActiveBattleActionBannerUpdatesImmediatelyOnLocaleEventWithoutSteppingAndUnsubscribesOnCleanup()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("BattleActionBannerLocaleTestHost");
            try
            {
                var director = host.AddComponent<RpgBattleActionBannerDirector>();

                (BattleActionBannerKind kind, string zhLabel, string enLabel)[] cases =
                {
                    (BattleActionBannerKind.Strike, "疾步斩击", "Swift Strike"),
                    (BattleActionBannerKind.Guard, "举盾戒备", "Brace & Guard"),
                    (BattleActionBannerKind.Resonance, "声井共鸣", "Echo Well Resonance"),
                    (BattleActionBannerKind.Support, "渡口照应", "Field Mend"),
                    (BattleActionBannerKind.EnemyTelegraph, "敌势逼近", "Incoming Assault")
                };

                for (int i = 0; i < cases.Length; i++)
                {
                    var c = cases[i];
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    director.ShowAction(c.kind, null, 1.5f);
                    director.StepBanner(0.25f, 320f);

                    Assert.IsTrue(director.IsBannerVisible);
                    Assert.AreEqual(c.zhLabel, director.CurrentLabelText);

                    // Locale switch updates immediately via RpgUiLocalization.Changed without another StepBanner call.
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.IsTrue(director.IsBannerVisible);
                    Assert.AreEqual(c.enLabel, director.CurrentLabelText);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.AreEqual(c.zhLabel, director.CurrentLabelText);

                    director.DismissBanner();
                    Assert.IsFalse(director.IsBannerVisible);
                }

                // Explicit custom label stays intact across live locale switches.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                director.ShowAction(BattleActionBannerKind.Strike, "Custom Skill", 1.5f);
                director.StepBanner(0.25f, 320f);
                Assert.AreEqual("Custom Skill", director.CurrentLabelText);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.AreEqual("Custom Skill", director.CurrentLabelText);

                director.CleanupVisuals();
                Assert.IsFalse(director.IsBannerVisible);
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
