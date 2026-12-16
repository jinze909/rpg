using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgBattleTurnIndicatorLocaleTests
    {
        [Test]
        public void ActiveTurnIndicatorFollowsLiveLocaleAcrossAllPhasesAndUnsubscribesOnCleanup()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("BattleTurnIndicatorLocaleTestHost");
            RpgBattleTurnIndicatorDirector director = null;
            try
            {
                director = host.AddComponent<RpgBattleTurnIndicatorDirector>();

                // PlayerPhase live ZH <-> EN switch without re-calling RefreshLiveBattleState/SetPhase.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                director.SetPhase(BattleTurnPhase.PlayerPhase);
                Text labelText = director.IndicatorCanvas.GetComponentInChildren<Text>(true);
                Assert.That(labelText, Is.Not.Null);
                Assert.That(director.IsIndicatorVisible, Is.True);
                Assert.That(director.CurrentPhase, Is.EqualTo(BattleTurnPhase.PlayerPhase));
                Assert.That(director.CurrentLabel, Is.EqualTo("我方行动"));
                Assert.That(labelText.text, Is.EqualTo("我方行动"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.IsIndicatorVisible, Is.True);
                Assert.That(director.CurrentPhase, Is.EqualTo(BattleTurnPhase.PlayerPhase));
                Assert.That(director.CurrentLabel, Is.EqualTo("PLAYER PHASE"));
                Assert.That(labelText.text, Is.EqualTo("PLAYER PHASE"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.CurrentLabel, Is.EqualTo("我方行动"));
                Assert.That(labelText.text, Is.EqualTo("我方行动"));

                // EnemyPhase live ZH <-> EN switch.
                director.SetPhase(BattleTurnPhase.EnemyPhase);
                Assert.That(director.CurrentLabel, Is.EqualTo("敌方行动"));
                Assert.That(labelText.text, Is.EqualTo("敌方行动"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.CurrentLabel, Is.EqualTo("ENEMY PHASE"));
                Assert.That(labelText.text, Is.EqualTo("ENEMY PHASE"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.CurrentLabel, Is.EqualTo("敌方行动"));
                Assert.That(labelText.text, Is.EqualTo("敌方行动"));

                // GuardBreakPhase live ZH <-> EN switch.
                director.SetPhase(BattleTurnPhase.GuardBreakPhase);
                Assert.That(director.CurrentLabel, Is.EqualTo("破绽追击"));
                Assert.That(labelText.text, Is.EqualTo("破绽追击"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.CurrentLabel, Is.EqualTo("GUARD BREAK"));
                Assert.That(labelText.text, Is.EqualTo("GUARD BREAK"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.CurrentLabel, Is.EqualTo("破绽追击"));
                Assert.That(labelText.text, Is.EqualTo("破绽追击"));

                // Custom label is preserved across locale switch.
                director.SetPhase(BattleTurnPhase.EnemyPhase, "CUSTOM BOSS");
                Assert.That(director.CurrentLabel, Is.EqualTo("CUSTOM BOSS"));
                Assert.That(labelText.text, Is.EqualTo("CUSTOM BOSS"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.CurrentLabel, Is.EqualTo("CUSTOM BOSS"));
                Assert.That(labelText.text, Is.EqualTo("CUSTOM BOSS"));

                // Hidden indicator remains hidden on locale switch.
                director.HideIndicator();
                Assert.That(director.IsIndicatorVisible, Is.False);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.IsIndicatorVisible, Is.False);
                Assert.That(director.CurrentLabel, Is.EqualTo(string.Empty));

                // Cleanup unsubscribes safely.
                director.SetPhase(BattleTurnPhase.PlayerPhase);
                director.CleanupVisuals();
                Assert.That(director.IsIndicatorVisible, Is.False);
                Assert.That(director.IndicatorCanvas, Is.Null);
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
