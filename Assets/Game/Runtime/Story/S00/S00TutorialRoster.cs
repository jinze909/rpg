using UnityEngine;

namespace Rpg.Runtime
{
    internal static class S00TutorialRoster
    {
        // Bootstrap explores with companions. Only the hero fights. The
        // remaining spearmen join at the start of each attempt, not on load.
        internal static OrkPartyRoster Create(RpgPartyMovementConfig movement)
        {
            var enemies = new OrkBattleSeat[S00TutorialState.EnemyCount];
            enemies[0] = new OrkBattleSeat("Bridgehead spearman");
            for (int i = 1; i < enemies.Length; i++)
                enemies[i] = new OrkBattleSeat("ORK extra enemy " + i, new Vector2(0.75f * i, 0f));
            return new OrkPartyRoster(new[]
            {
                new OrkBattleSeat("Bridgehead hero"),
                new OrkBattleSeat("Companion 2", movement.SecondFollowerOffset, reserve: true),
                new OrkBattleSeat("Companion 3", movement.ThirdFollowerOffset, reserve: true)
            }, enemies, deferExtraEnemies: true);
        }
    }
}
