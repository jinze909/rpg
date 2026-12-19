using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live runtime director strictly subordinate to ORK 3 that attaches
    /// CombatLockBreakHudView and OrkCombatLockBreakAdapter only during the
    /// ORK battle of the party the Echo Well trial explicitly registered in
    /// <see cref="EchoWellBattlePresentationScope"/>, then disposes them
    /// cleanly when that battle ends. Nothing is inferred from roster size or
    /// enemy names: any other ORK battle stays <see cref="BattleContextMode.Generic"/>
    /// and gets no HUD. Whitewater (S00) battles never get this HUD: the
    /// bridgehead runs on the S00 tutorial rules and its own HUD.
    /// Owns zero HP, damage, turn, or defeat authority and never adds
    /// a GraphicRaycaster or intercepts UGUI input. The host exists only
    /// after the trial calls <see cref="EnsureInstance"/>.
    /// </summary>
    public sealed class CombatLockBreakRuntimeDirector : MonoBehaviour
    {
        private static CombatLockBreakRuntimeDirector instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            instance = null;
        }

        private CombatLockBreakHudView hudView;
        private OrkCombatLockBreakAdapter adapter;
        private BattleContextMode activeMode = BattleContextMode.Generic;
        private bool battleAttached;
        // Set when the registered battle was refused (e.g. a Whitewater scene),
        // so the mode is resolved once per battle rather than every frame.
        private bool battleRefused;
        private float lastAspect = -1f;

        public static CombatLockBreakRuntimeDirector Instance => instance;
        public bool IsBattleAttached => HasLiveBattleUi();
        public BattleContextMode ActiveMode => activeMode;
        public CombatLockBreakHudView HudView => HasLiveBattleUi() ? hudView : null;
        public OrkCombatLockBreakAdapter Adapter => HasLiveBattleUi() ? adapter : null;

        /// <summary>
        /// Creates the director host on demand. Only the Echo Well trial calls
        /// this, when it registers its own ORK encounter in
        /// <see cref="EchoWellBattlePresentationScope"/>; a session that never
        /// starts that encounter (including the mainline Title and S00 flow)
        /// never creates the host or runs its per-frame update.
        /// </summary>
        internal static void EnsureInstance()
        {
            if (instance != null || !RpgLazyEffectHost.CanCreate)
                return;
            var go = new GameObject("CombatLockBreakRuntimeDirector");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<CombatLockBreakRuntimeDirector>();
        }

        /// <summary>
        /// Classifies an ORK battle for presentation. Echo Well behaviour is
        /// explicit opt-in: <paramref name="echoWellTrialRegistered"/> must
        /// come from <see cref="EchoWellBattlePresentationScope"/> for the
        /// battle's own party. Ally count and enemy names never promote a
        /// battle to <see cref="BattleContextMode.EchoWellParty"/>; an
        /// unregistered non-Whitewater battle is <see cref="BattleContextMode.Generic"/>.
        /// </summary>
        public static BattleContextMode InferBattleModeFromSnapshots(
            OrkPartyBridge.BattleUnitSnapshot[] snapshots, string activeSceneName = null,
            bool echoWellTrialRegistered = false)
        {
            int allyCount = 0;
            bool enemyLooksLikeWhitewater = false;

            if (snapshots != null)
            {
                for (int i = 0; i < snapshots.Length; i++)
                {
                    var unit = snapshots[i];
                    if (!unit.IsEnemy)
                    {
                        allyCount++;
                        continue;
                    }

                    string name = unit.Name ?? string.Empty;
                    if (name.IndexOf("spear", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("sapper", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("矛", StringComparison.Ordinal) >= 0 ||
                        name.IndexOf("工兵", StringComparison.Ordinal) >= 0)
                    {
                        enemyLooksLikeWhitewater = true;
                    }
                }
            }

            bool sceneLooksLikeWhitewater = !string.IsNullOrEmpty(activeSceneName) &&
                (activeSceneName.IndexOf("whitewater", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 activeSceneName.IndexOf("s00", StringComparison.OrdinalIgnoreCase) >= 0);

            if (enemyLooksLikeWhitewater || sceneLooksLikeWhitewater)
                return BattleClashVfxDirector.DetectContext(whitewaterActive: true, allyCount: allyCount);
            return BattleClashVfxDirector.DetectContext(whitewaterActive: false, allyCount: allyCount,
                echoWellTrialRegistered: echoWellTrialRegistered);
        }

        /// <summary>
        /// Resolves the presentation mode for <paramref name="party"/>'s
        /// battle, reading the explicit Echo Well registration for that
        /// exact party only.
        /// </summary>
        public static BattleContextMode ResolveBattleMode(OrkPartyBridge party,
            OrkPartyBridge.BattleUnitSnapshot[] snapshots, string activeSceneName = null) =>
            InferBattleModeFromSnapshots(snapshots, activeSceneName,
                EchoWellBattlePresentationScope.IsRegisteredFor(party));

        /// <summary>
        /// Attaches the EchoWell lock-break HUD. Returns false and attaches
        /// nothing for Whitewater modes: the old S00 three-bell rules are
        /// retired and the bridgehead owns its own tutorial HUD.
        /// </summary>
        public bool AttachForBattle(BattleContextMode mode, int startingMomentum = 1)
        {
            if (!Enum.IsDefined(typeof(BattleContextMode), mode))
                throw new ArgumentOutOfRangeException(nameof(mode));

            DetachBattle();
            activeMode = mode;
            if (mode != BattleContextMode.EchoWellParty)
                return false;

            var tracker = new EchoWellAcousticBreakTracker(startingMomentum);
            hudView = new CombatLockBreakHudView(transform, tracker);
            adapter = new OrkCombatLockBreakAdapter(tracker, hudView);

            battleAttached = true;
            lastAspect = -1f;
            SyncViewportAspect();
            return HasLiveBattleUi();
        }

        public bool ObserveSnapshots(OrkPartyBridge.BattleUnitSnapshot[] snapshots)
        {
            if (!HasLiveBattleUi())
            {
                if (battleAttached || hudView != null || adapter != null)
                    DetachBattle();
                return false;
            }
            return adapter.ObserveOrkSnapshots(snapshots);
        }

        public bool ObserveEchoWellAcousticAction(CombatLockKind action, int momentumCost = 0)
        {
            if (!HasLiveBattleUi())
            {
                if (battleAttached || hudView != null || adapter != null)
                    DetachBattle();
                return false;
            }
            return adapter.ObserveEchoWellAcousticAction(action, momentumCost);
        }

        public void DetachBattle()
        {
            battleAttached = false;
            adapter = null;
            if (hudView != null)
            {
                hudView.Dispose();
                hudView = null;
            }
            lastAspect = -1f;
        }

        private bool HasLiveBattleUi()
        {
            return battleAttached && adapter != null && hudView != null && !hudView.IsDisposed;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }
            instance = this;
        }

        /// <summary>
        /// One presentation frame for <paramref name="party"/>'s ORK battle.
        /// Attaches the Echo Well HUD only while that party's battle is active
        /// and the party is the explicitly registered Echo Well trial owner;
        /// otherwise detaches and reports <see cref="BattleContextMode.Generic"/>.
        /// Returns true when the Echo Well HUD is live after this frame.
        /// </summary>
        public bool ObserveBattleFrame(OrkPartyBridge party, bool battleActive,
            OrkPartyBridge.BattleUnitSnapshot[] snapshots, string activeSceneName)
        {
            if (party == null || !battleActive ||
                !EchoWellBattlePresentationScope.IsRegisteredFor(party))
            {
                ResetToNeutral();
                return false;
            }
            if (battleRefused)
                return false;

            if (battleAttached && !HasLiveBattleUi())
                DetachBattle();
            if (!battleAttached)
            {
                BattleContextMode mode = ResolveBattleMode(party, snapshots, activeSceneName);
                if (!AttachForBattle(mode))
                {
                    battleRefused = true;
                    return false;
                }
            }

            SyncViewportAspect();
            if (!HasLiveBattleUi())
                return false;
            adapter.ObserveOrkSnapshots(snapshots);
            return true;
        }

        private void ResetToNeutral()
        {
            battleRefused = false;
            activeMode = BattleContextMode.Generic;
            if (battleAttached || hudView != null || adapter != null)
                DetachBattle();
        }

        private void LateUpdate()
        {
            // Only the explicitly registered Echo Well trial party is ever
            // observed: no per-frame scene-wide scan when nothing opted in.
            OrkPartyBridge party = EchoWellBattlePresentationScope.Owner;
            if (party == null)
            {
                if (battleRefused || battleAttached || hudView != null || adapter != null ||
                    activeMode != BattleContextMode.Generic)
                    ResetToNeutral();
                return;
            }

            bool active = party.BattleInProgress && !EchoWellOrkParty.HasRoleEncounter(party) &&
                !WhitewaterDefenseEncounter.OwnsBattlePresentation(party);
            if (active && battleRefused)
                return;
            ObserveBattleFrame(party, active,
                active ? party.CaptureBattleSnapshots() : null,
                active ? SceneManager.GetActiveScene().name : null);
        }

        private void SyncViewportAspect()
        {
            if (!HasLiveBattleUi())
            {
                if (battleAttached || hudView != null || adapter != null)
                    DetachBattle();
                return;
            }
            float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            if (!float.IsNaN(aspect) && !float.IsInfinity(aspect) && aspect > 0f &&
                Mathf.Abs(aspect - lastAspect) > 0.005f)
            {
                lastAspect = aspect;
                hudView.LayoutForViewportAspect(aspect);
            }
        }

        private void OnDestroy()
        {
            DetachBattle();
            if (instance == this)
                instance = null;
        }
    }
}
