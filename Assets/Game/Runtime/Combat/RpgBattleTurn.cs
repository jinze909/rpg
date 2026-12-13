using System;
using GamingIsLove.ORKFramework;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>Optional instantaneous cues. A negative slot clears the previous enemy label.</summary>
    public interface IRpgBattleTurnSignals
    {
        event Action<int> ActorChanged;
    }

    public interface IRpgBattleTurnSource : IRpgBattleActivitySource
    {
        bool PresentsResolvedActions { get; }
        IRpgBattleTurnSignals Signals { get; }
        RpgBattleTurn ReadTurn(int lastEnemySlot);
    }

    public interface IRpgBattleArrival
    {
        bool SuppressAreaCrest { get; }
    }

    public enum RpgEnemyImpact { NonStriking, Claw }

    /// <summary>Frame-local presentation values. No command, damage or saved state.</summary>
    public readonly struct RpgBattleTurn
    {
        public readonly int EnemySlot;
        public readonly int EnemyCount;
        public readonly bool PlayerChoosing;
        public readonly bool Exposed;
        public readonly bool UseIntentAnchor;
        public readonly RectTransform IntentAnchor;

        public RpgBattleTurn(int enemySlot, int enemyCount, bool playerChoosing,
            bool exposed = false, bool useIntentAnchor = false, RectTransform intentAnchor = null)
        {
            EnemySlot = enemySlot;
            EnemyCount = enemyCount;
            PlayerChoosing = playerChoosing;
            Exposed = exposed;
            UseIntentAnchor = useIntentAnchor;
            IntentAnchor = intentAnchor;
        }

        public static RpgBattleTurn FromParty(OrkPartyBridge party, int lastEnemySlot)
        {
            if (party == null) return new RpgBattleTurn(-1, 0, false);
            int slot = ResolveActingEnemyIndex(party);
            bool choosing = party.ChoosingMemberIndex >= 0;
            var enemies = party.Enemies;
            if (slot < 0 && !choosing && lastEnemySlot >= 0 && lastEnemySlot < enemies.Count &&
                enemies[lastEnemySlot] != null && !enemies[lastEnemySlot].Status.IsDead)
                slot = lastEnemySlot;
            return new RpgBattleTurn(slot, enemies.Count, choosing);
        }

        public static bool IsEnemyTurnAction(BaseAction action)
        {
            return action != null &&
                !action.IsType(ActionType.Death) &&
                !action.IsType(ActionType.Join) &&
                !action.IsType(ActionType.ChangeMember) &&
                !action.IsType(ActionType.GridMove);
        }

        public static int ResolveActingEnemyIndex(OrkPartyBridge party)
        {
            if (party == null)
                return -1;

            var enemies = party.Enemies;
            if (enemies != null && enemies.Count > 0)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    var enemy = enemies[i];
                    if (enemy != null && !enemy.Status.IsDead && enemy.Actions != null &&
                        enemy.Actions.IsChoosing)
                        return i;
                }

                for (int i = 0; i < enemies.Count; i++)
                {
                    var enemy = enemies[i];
                    if (enemy != null && !enemy.Status.IsDead && enemy.Actions != null &&
                        IsEnemyTurnAction(enemy.Actions.Current))
                        return i;
                }

                return -1;
            }

            return party.PrimaryEnemy != null && !party.PrimaryEnemy.Status.IsDead &&
                party.PrimaryEnemy.Actions != null &&
                (party.PrimaryEnemy.Actions.IsChoosing || IsEnemyTurnAction(party.PrimaryEnemy.Actions.Current))
                ? 0
                : -1;
        }
    }
}
