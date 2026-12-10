using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Rpg.Runtime
{
    /// <summary>The procedural effects one S00 tutorial moment can start.</summary>
    [Flags]
    public enum S00TutorialBattleEffect
    {
        None = 0,
        /// <summary>The hero strikes an off-balance spearman (attack plus the bonus).</summary>
        BonusStrike = 1,
        /// <summary>The raised shield catches a thrust or heavy thrust.</summary>
        ShieldBlock = 2,
        /// <summary>A spearman is put off balance (by the shield or by Steady).</summary>
        GuardBroken = 4,
        /// <summary>A spearman winds up: a heavy thrust comes next turn.</summary>
        WindUp = 8,
    }

    /// <summary>
    /// Where a bridge figure is drawn this frame, read from its world sprite.
    /// </summary>
    public readonly struct S00TutorialFigureAnchor
    {
        public readonly Vector3 Center;
        /// <summary>Top edge of the figure sprite, centered horizontally.</summary>
        public readonly Vector3 Top;
        public readonly int SortingLayerId;
        public readonly int SortingOrder;

        public S00TutorialFigureAnchor(Vector3 center, Vector3 top, int sortingLayerId, int sortingOrder)
        {
            Center = center;
            Top = top;
            SortingLayerId = sortingLayerId;
            SortingOrder = sortingOrder;
        }

        public static S00TutorialFigureAnchor FromRenderer(SpriteRenderer renderer)
        {
            Bounds bounds = renderer.bounds;
            return new S00TutorialFigureAnchor(bounds.center,
                new Vector3(bounds.center.x, bounds.max.y, bounds.center.z),
                renderer.sortingLayerID, renderer.sortingOrder);
        }
    }

    /// <summary>
    /// Finds the drawn figure of an actor: <see cref="S00TutorialBattleEffects.HeroActor"/>
    /// or an ORK enemy index (0..2). False when that figure is not visible.
    /// </summary>
    public delegate bool S00TutorialAnchorSource(int actor, out S00TutorialFigureAnchor anchor);

    /// <summary>
    /// Presentation-only routing from resolved S00 bridgehead tutorial moments
    /// to existing procedural combat effects. It reads only what the director
    /// already reports (<see cref="S00BridgeheadTutorial.HeroActed"/>,
    /// <see cref="S00BridgeheadTutorial.EnemyActed"/> and the turn-start
    /// <see cref="S00BridgeheadTutorial.State"/>); it never reads or writes ORK.
    ///
    /// Effects are anchored on the figures the player actually sees: the
    /// world sprites <see cref="WhitewaterCrossingWorld"/> mirrors from the
    /// prelude stage. The ORK combatant objects are invisible actors elsewhere
    /// in Bootstrap, so they are never used as anchors. Without the crossing
    /// world (the flat canvas stage, whose opaque backdrop would hide world
    /// sprites) no effect plays.
    ///
    /// Each subject gets at most one effect per moment: a shield block plays
    /// the guard on the hero and the broken guard on the spearman it opened.
    /// Hits, falls, victory and defeat keep the feedback they already have
    /// (HUD cards, damage popups, the bridge juice director and readout text).
    /// </summary>
    public sealed class S00TutorialBattleEffects
    {
        /// <summary>The actor index of the hero in <see cref="S00TutorialAnchorSource"/>.</summary>
        public const int HeroActor = -1;

        /// <summary>Name prefix of the crossing world's mirrored stage sprites (WhitewaterCrossingWorld.MirrorPrefix).</summary>
        public const string WorldMirrorPrefix = "S00 world ";

        /// <summary>Stage name of the hero figure (WhitewaterCrossingWorld.PlayerStageName).</summary>
        public const string HeroFigureName = "S00 player";

        private const float Pixel = 1f / 16f;
        // Change only the warning sprite. Keep the ground ring and the
        // regular intent marker centered on the targeted spearman.
        // This tutorial's winding-up third spearman is on the left;
        // put the badge on his outside edge rather than toward another actor.
        public const float WindUpBadgeSideOffset = -11f * Pixel;

        /// <summary>Half the height of the telegraph's 13 px "!" badge.</summary>
        private const float TelegraphBadgeHalfHeight = 6.5f / 16f;

        /// <summary>Explicit effect hosts (tests); a null host uses the play-mode singleton.</summary>
        public sealed class Hosts
        {
            public RpgLiveCombatCriticalImpactStarburstOverhaul Starburst;
            public RpgLiveCombatShieldParrySparkOverhaul ShieldParry;
            public RpgLiveCombatArmorBreakShatterOverhaul ArmorBreak;
            public RpgLiveCombatEnemyTelegraphIndicatorOverhaul Telegraph;
        }

        private readonly S00TutorialAnchorSource anchors;
        private readonly Hosts hosts;
        private S00BridgeheadTutorial tutorial;

        public S00TutorialBattleEffects(S00TutorialAnchorSource anchors, Hosts hosts = null)
        {
            this.anchors = anchors;
            this.hosts = hosts;
        }

        /// <summary>Effects anchored on the figures of a live prelude's crossing world.</summary>
        public static S00TutorialBattleEffects ForStage(WhitewaterPrelude stage)
        {
            return new S00TutorialBattleEffects((int actor, out S00TutorialFigureAnchor anchor) =>
                TryGetFigureAnchor(stage != null ? stage.CrossingWorld : null, actor, out anchor));
        }

        public bool IsAttached => tutorial != null;

        public void Attach(S00BridgeheadTutorial director)
        {
            if (director == null)
                throw new ArgumentNullException(nameof(director));
            Detach();
            tutorial = director;
            tutorial.HeroActed += OnHeroActed;
            tutorial.EnemyActed += OnEnemyActed;
        }

        /// <summary>Unsubscribes. Running effects finish on their own; see <see cref="StopAll"/>.</summary>
        public void Detach()
        {
            if (tutorial == null)
                return;
            tutorial.HeroActed -= OnHeroActed;
            tutorial.EnemyActed -= OnEnemyActed;
            tutorial = null;
        }

        // Both handlers run inside the ORK resolution path before damage is
        // applied, so a presentation failure must never escape into it.
        private void OnHeroActed(S00TutorialAction action)
        {
            try
            {
                // HeroActed is raised while the turn-start state is still current.
                if (tutorial != null)
                    PresentHeroAction(action, tutorial.State);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
        }

        private void OnEnemyActed(int enemyIndex, S00TutorialEnemyResolution resolution)
        {
            try
            {
                PresentEnemyAction(enemyIndex, resolution);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
        }

        // ------------------------------------------------------------ mapping

        /// <summary>The effect a resolved hero command calls for.</summary>
        public static S00TutorialBattleEffect ForHeroAction(S00TutorialAction action, in S00TutorialState turnStart)
        {
            if (action.Kind != S00TutorialActionKind.Attack ||
                action.Target < 0 || action.Target >= S00TutorialState.EnemyCount)
                return S00TutorialBattleEffect.None;
            return turnStart.IsEnemyAlive(action.Target) && turnStart.IsOffBalance(action.Target)
                ? S00TutorialBattleEffect.BonusStrike
                : S00TutorialBattleEffect.None;
        }

        /// <summary>
        /// The effects a resolved spearman action calls for. Off balance comes
        /// only from a shielded thrust or heavy thrust, or from a steadied sway.
        /// Unblocked hits, advancing and an unsteadied sway add nothing here.
        /// </summary>
        public static S00TutorialBattleEffect ForEnemyAction(S00TutorialEnemyResolution resolution)
        {
            S00TutorialBattleEffect effects = S00TutorialBattleEffect.None;
            if (resolution.BecameOffBalance)
            {
                if (resolution.Intent == S00TutorialIntent.Thrust || resolution.Intent == S00TutorialIntent.Heavy)
                    effects |= S00TutorialBattleEffect.ShieldBlock;
                effects |= S00TutorialBattleEffect.GuardBroken;
            }
            if (resolution.BecameCharged)
                effects |= S00TutorialBattleEffect.WindUp;
            return effects;
        }

        /// <summary>Plays the hero command's effect; returns what actually started.</summary>
        public S00TutorialBattleEffect PresentHeroAction(S00TutorialAction action, in S00TutorialState turnStart)
        {
            if ((ForHeroAction(action, turnStart) & S00TutorialBattleEffect.BonusStrike) == 0 ||
                !TryAnchor(action.Target, out S00TutorialFigureAnchor target))
                return S00TutorialBattleEffect.None;
            return PlayBonusStrike(target.Center, hosts?.Starburst)
                ? S00TutorialBattleEffect.BonusStrike
                : S00TutorialBattleEffect.None;
        }

        /// <summary>Plays a spearman action's effects; returns what actually started.</summary>
        public S00TutorialBattleEffect PresentEnemyAction(int enemyIndex, S00TutorialEnemyResolution resolution)
        {
            S00TutorialBattleEffect wanted = ForEnemyAction(resolution);
            S00TutorialBattleEffect played = S00TutorialBattleEffect.None;
            if (wanted == S00TutorialBattleEffect.None || enemyIndex < 0 || enemyIndex >= S00TutorialState.EnemyCount)
                return played;

            if ((wanted & S00TutorialBattleEffect.ShieldBlock) != 0 &&
                TryAnchor(HeroActor, out S00TutorialFigureAnchor hero) &&
                PlayShieldBlock(hero.Center, hosts?.ShieldParry))
                played |= S00TutorialBattleEffect.ShieldBlock;

            if ((wanted & (S00TutorialBattleEffect.GuardBroken | S00TutorialBattleEffect.WindUp)) == 0 ||
                !TryAnchor(enemyIndex, out S00TutorialFigureAnchor enemy))
                return played;
            if ((wanted & S00TutorialBattleEffect.GuardBroken) != 0 && PlayGuardBroken(enemy.Center, hosts?.ArmorBreak))
                played |= S00TutorialBattleEffect.GuardBroken;
            if ((wanted & S00TutorialBattleEffect.WindUp) != 0 && PlayWindUp(enemy, hosts?.Telegraph))
                played |= S00TutorialBattleEffect.WindUp;
            return played;
        }

        private bool TryAnchor(int actor, out S00TutorialFigureAnchor anchor)
        {
            anchor = default;
            return anchors != null && anchors(actor, out anchor);
        }

        // ------------------------------------------------------------ anchors

        /// <summary>World sprite name of an actor's bridge figure in the crossing world.</summary>
        public static string FigureMirrorName(int actor) =>
            WorldMirrorPrefix + (actor == HeroActor ? HeroFigureName : WhitewaterPrelude.DefenseFigureName(actor));

        /// <summary>
        /// The visible world sprite of the hero (<see cref="HeroActor"/>) or of
        /// ORK enemy <paramref name="actor"/>. False without a world, for an
        /// unknown actor, or while that figure is hidden (a fallen spearman).
        /// </summary>
        public static bool TryGetFigureAnchor(RpgStageWorld world, int actor, out S00TutorialFigureAnchor anchor)
        {
            anchor = default;
            if (world == null || world.IsDisposed || world.WorldRoot == null ||
                actor < HeroActor || actor >= S00TutorialState.EnemyCount)
                return false;
            Transform figure = world.WorldRoot.Find(FigureMirrorName(actor));
            if (figure == null || !figure.gameObject.activeInHierarchy ||
                !figure.TryGetComponent(out SpriteRenderer renderer) || !renderer.enabled || renderer.sprite == null)
                return false;
            anchor = S00TutorialFigureAnchor.FromRenderer(renderer);
            return true;
        }

        // ------------------------------------------------------------ effects

        /// <summary>The bonus blow lands on the off-balance spearman.</summary>
        public static bool PlayBonusStrike(Vector3 targetCenter,
            RpgLiveCombatCriticalImpactStarburstOverhaul host = null)
        {
            host = Resolve(host, () => RpgLiveCombatCriticalImpactStarburstOverhaul.Instance);
            if (host == null)
                return false;
            host.TriggerCriticalImpact(targetCenter);
            return true;
        }

        /// <summary>The raised shield catches the spear on the hero.</summary>
        public static bool PlayShieldBlock(Vector3 heroCenter,
            RpgLiveCombatShieldParrySparkOverhaul host = null)
        {
            host = Resolve(host, () => RpgLiveCombatShieldParrySparkOverhaul.Instance);
            if (host == null)
                return false;
            host.TriggerShieldBlock(heroCenter);
            return true;
        }

        /// <summary>The spearman's guard breaks: it is off balance next turn.</summary>
        public static bool PlayGuardBroken(Vector3 enemyCenter,
            RpgLiveCombatArmorBreakShatterOverhaul host = null)
        {
            host = Resolve(host, () => RpgLiveCombatArmorBreakShatterOverhaul.Instance);
            if (host == null)
                return false;
            host.TriggerArmorBreak(enemyCenter);
            return true;
        }

        /// <summary>
        /// Where the heavy-thrust telegraph is anchored so its "!" badge clears
        /// the figure's head by at least one pixel. The badge floats a fixed
        /// <see cref="RpgLiveCombatEnemyTelegraphIndicatorOverhaul.OverheadOffsetY"/>
        /// above the anchor, which is shorter than the 24 px bridge figures.
        /// </summary>
        public static Vector3 WindUpTelegraphAnchor(in S00TutorialFigureAnchor enemy)
        {
            float lowest = enemy.Top.y + Pixel + TelegraphBadgeHalfHeight -
                RpgLiveCombatEnemyTelegraphIndicatorOverhaul.OverheadOffsetY;
            return new Vector3(
                Mathf.Round(enemy.Center.x * 16f) / 16f,
                Mathf.Ceil(lowest * 16f - 0.001f) / 16f,
                enemy.Center.z);
        }

        /// <summary>
        /// The spearman winds up: an amber heavy-thrust warning over its head.
        /// The threat ring sorts just behind the figure; the badge sits above it.
        /// </summary>
        public static bool PlayWindUp(in S00TutorialFigureAnchor enemy,
            RpgLiveCombatEnemyTelegraphIndicatorOverhaul host = null)
        {
            Vector3 anchor = WindUpTelegraphAnchor(enemy);
            int ringOrder = enemy.SortingOrder - 1;
            // Use the shipped serialized material rather than a shader name lookup
            // that could silently disappear from the Player build.
            Material badgeMaterial = Resources.Load<S00BridgeheadTutorialTuning>(
                S00BridgeheadTutorialTuning.ResourcePath)?.WindUpBadgeMaterial;
            if (badgeMaterial != null &&
                (badgeMaterial.shader == null || badgeMaterial.shader.name != "Sprites/Default"))
                badgeMaterial = null;
            if (host != null)
                return host.SpawnTelegraph(anchor, RpgTelegraphThreatKind.HeavyArea,
                    RpgLiveCombatEnemyTelegraphIndicatorOverhaul.DefaultTelegraphDurationSeconds,
                    enemy.SortingLayerId, ringOrder, badgeMaterial, WindUpBadgeSideOffset);
            // This effect exposes no instance on every baseline; its static
            // entry point reaches the play-mode host (lazily where supported).
            return Application.isPlaying &&
                RpgLiveCombatEnemyTelegraphIndicatorOverhaul.ShowEnemyTelegraph(anchor,
                    RpgTelegraphThreatKind.HeavyArea,
                    RpgLiveCombatEnemyTelegraphIndicatorOverhaul.DefaultTelegraphDurationSeconds,
                    enemy.SortingLayerId, ringOrder, badgeMaterial, WindUpBadgeSideOffset);
        }

        /// <summary>
        /// Returns every effect this router can start to its dormant state.
        /// Finds existing hosts only; it never creates one.
        /// </summary>
        public static void StopAll()
        {
            foreach (var effect in FindAll<RpgLiveCombatCriticalImpactStarburstOverhaul>())
                effect.StopBurst();
            foreach (var effect in FindAll<RpgLiveCombatShieldParrySparkOverhaul>())
                effect.StopGuard();
            foreach (var effect in FindAll<RpgLiveCombatArmorBreakShatterOverhaul>())
                effect.StopShatter();
            foreach (var effect in FindAll<RpgLiveCombatEnemyTelegraphIndicatorOverhaul>())
                effect.ClearActiveTelegraphs();
        }

        // The singleton is read only when no host was passed and an effect
        // actually plays: reading Instance may create a lazy host in Play Mode.
        private static T Resolve<T>(T host, Func<T> playModeInstance) where T : Object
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
