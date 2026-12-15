using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Presentation-only routing from accepted or resolved Echo Well battle
    /// moments to the procedural combat effects. It never reads or writes ORK
    /// state: callers pass a world anchor only after ORK accepted the action or
    /// resolved the enemy turn. Each moment plays at most one of these six
    /// effects, alongside any feedback the battle already had.
    /// Without an explicit host the effects resolve their play-mode singleton,
    /// so nothing renders outside Play Mode or before a battle moment occurs.
    /// </summary>
    public static class RpgEchoWellBattleEffects
    {
        /// <summary>The additional effect a resolved enemy action plays.</summary>
        public enum EnemyActionEffect
        {
            None,
            FocusCharge,
            ShieldBlock,
            SonicShockwave
        }

        /// <summary>
        /// Height of a 16x24 character sprite's visual center above its
        /// transform: the shared character sheet places the pivot 3 px above
        /// the sprite's bottom edge, so the center sits 9 px (9/16 unit) higher.
        /// </summary>
        public const float CharacterCenterHeight = 9f / 16f;

        /// <summary>
        /// The Gather ring lies on the ground, so it sorts just under the
        /// battle actors (order 30), level with the threat lines and turn ring.
        /// </summary>
        public const int GroundRingSortingOrder = 29;

        /// <summary>
        /// Picks one effect for a resolved enemy action. An interrupted action
        /// plays nothing here (the interrupt itself already flashed). Gather
        /// charges on the beast. A covered hit shows the guard, which takes
        /// precedence over the howl's shockwave. An uncovered lunge already has
        /// the claw slash, hit sparks and camera shake, so it adds nothing.
        /// </summary>
        public static EnemyActionEffect ResolveEnemyActionEffect(
            OrkRoleEncounter.Threat threat, bool interrupted, bool covered)
        {
            if (interrupted)
                return EnemyActionEffect.None;
            if (threat == OrkRoleEncounter.Threat.Gather)
                return EnemyActionEffect.FocusCharge;
            if (covered)
                return EnemyActionEffect.ShieldBlock;
            return threat == OrkRoleEncounter.Threat.Howl
                ? EnemyActionEffect.SonicShockwave
                : EnemyActionEffect.None;
        }

        /// <summary>An exposed Punish strike lands on the beast.</summary>
        public static bool PlayExposedPunish(Vector3 beastCenter,
            RpgLiveCombatCriticalImpactStarburstOverhaul host = null)
        {
            host = Resolve(host, () => RpgLiveCombatCriticalImpactStarburstOverhaul.Instance);
            if (host == null)
                return false;
            host.TriggerCriticalImpact(beastCenter);
            return true;
        }

        /// <summary>A beast hit lands on the party while the vanguard covers it.</summary>
        public static bool PlayCoveredHit(Vector3 guardCenter,
            RpgLiveCombatShieldParrySparkOverhaul host = null)
        {
            host = Resolve(host, () => RpgLiveCombatShieldParrySparkOverhaul.Instance);
            if (host == null)
                return false;
            host.TriggerShieldBlock(guardCenter);
            return true;
        }

        /// <summary>The beast gathers itself; the ground ring sits at its feet.</summary>
        public static bool PlayGatherCharge(Vector3 beastFeet,
            RpgLiveCombatFocusChargeAuraOverhaul host = null)
        {
            host = Resolve(host, () => RpgLiveCombatFocusChargeAuraOverhaul.Instance);
            if (host == null)
                return false;
            host.TriggerFocusCharge(beastFeet);
            if (host.RingRenderer != null)
                host.RingRenderer.sortingOrder = GroundRingSortingOrder;
            return true;
        }

        /// <summary>An uncovered howl lands; the sound wave leaves the beast.</summary>
        public static bool PlayHowlShockwave(Vector3 beastCenter,
            RpgLiveCombatSonicBellShockwaveOverhaul host = null)
        {
            host = Resolve(host, () => RpgLiveCombatSonicBellShockwaveOverhaul.Instance);
            if (host == null)
                return false;
            host.TriggerSonicShockwave(beastCenter);
            return true;
        }

        /// <summary>ORK accepted an Interrupt that cancels the telegraphed threat.</summary>
        public static bool PlayInterruptCounter(Vector3 beastCenter,
            RpgLiveCombatCounterattackFlashCrossOverhaul host = null)
        {
            host = Resolve(host, () => RpgLiveCombatCounterattackFlashCrossOverhaul.Instance);
            if (host == null)
                return false;
            host.TriggerCounterattackFlash(beastCenter);
            return true;
        }

        /// <summary>
        /// ORK accepted a trial battle step. The afterimages are horizontal
        /// chevrons, so vertical steps play nothing rather than a sideways trail.
        /// </summary>
        public static bool PlayBattleStepTrail(Vector3 actorPositionBeforeStep, Vector2 direction,
            RpgLiveCombatDodgeDashTrailOverhaul host = null)
        {
            if (Mathf.Abs(direction.x) <= 0.01f)
                return false;
            host = Resolve(host, () => RpgLiveCombatDodgeDashTrailOverhaul.Instance);
            if (host == null)
                return false;
            host.TriggerDodgeTrail(actorPositionBeforeStep + Vector3.up * CharacterCenterHeight,
                direction.x < 0f ? -1f : 1f);
            return true;
        }

        /// <summary>
        /// Returns every effect this router can start to its dormant state.
        /// Called when a battle scene is left so no effect outlives it.
        /// </summary>
        public static void StopAll()
        {
            foreach (var effect in FindAll<RpgLiveCombatCriticalImpactStarburstOverhaul>())
                effect.StopBurst();
            foreach (var effect in FindAll<RpgLiveCombatShieldParrySparkOverhaul>())
                effect.StopGuard();
            foreach (var effect in FindAll<RpgLiveCombatFocusChargeAuraOverhaul>())
                effect.ClearFocusCharge();
            foreach (var effect in FindAll<RpgLiveCombatSonicBellShockwaveOverhaul>())
                effect.SetDormant();
            foreach (var effect in FindAll<RpgLiveCombatCounterattackFlashCrossOverhaul>())
                effect.ClearCounterattackFlash();
            foreach (var effect in FindAll<RpgLiveCombatDodgeDashTrailOverhaul>())
                effect.StopEffect();
        }

        // The singleton is read only when no host was passed: reading Instance
        // creates the lazy host in Play Mode.
        private static T Resolve<T>(T host, System.Func<T> playModeInstance) where T : Object
        {
            if (host != null)
                return host;
            if (!Application.isPlaying)
                return null;
            T instance = playModeInstance();
            return instance != null ? instance : null;
        }

        private static T[] FindAll<T>() where T : Object =>
            Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }
}
