using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live runtime director strictly subordinate to ORK 3 that automatically
    /// attaches CombatLockBreakHudView and OrkCombatLockBreakAdapter during
    /// active EchoWell acoustic ORK battles, then disposes them cleanly when
    /// battle ends. Whitewater (S00) battles never get this HUD: the
    /// bridgehead runs on the S00 tutorial rules and its own HUD.
    /// Owns zero HP, damage, turn, or defeat authority and never adds
    /// a GraphicRaycaster or intercepts UGUI input.
    /// </summary>
    public sealed class CombatLockBreakRuntimeDirector : MonoBehaviour
    {
        private static CombatLockBreakRuntimeDirector instance;

        private CombatLockBreakHudView hudView;
        private OrkCombatLockBreakAdapter adapter;
        private BattleContextMode activeMode;
        private bool battleAttached;
        // Set when the current battle was refused (not Echo Well), so the mode
        // is inferred once per battle rather than every frame.
        private bool battleRefused;
        private float lastAspect = -1f;

        public static CombatLockBreakRuntimeDirector Instance => instance;
        public bool IsBattleAttached => HasLiveBattleUi();
        public BattleContextMode ActiveMode => activeMode;
        public CombatLockBreakHudView HudView => HasLiveBattleUi() ? hudView : null;
        public OrkCombatLockBreakAdapter Adapter => HasLiveBattleUi() ? adapter : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureDirector()
        {
            if (!Application.isPlaying || instance != null)
                return;
            var go = new GameObject("CombatLockBreakRuntimeDirector");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<CombatLockBreakRuntimeDirector>();
        }

        public static BattleContextMode InferBattleModeFromSnapshots(
            OrkPartyBridge.BattleUnitSnapshot[] snapshots, string activeSceneName = null)
        {
            int allyCount = 0;
            bool enemyLooksLikeWhitewater = false;
            bool enemyLooksLikeBeast = false;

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
                    if (name.IndexOf("beast", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("借声", StringComparison.Ordinal) >= 0)
                    {
                        enemyLooksLikeBeast = true;
                    }
                    else if (name.IndexOf("spear", StringComparison.OrdinalIgnoreCase) >= 0 ||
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

            if (enemyLooksLikeBeast)
                return BattleContextMode.EchoWellParty;
            if (enemyLooksLikeWhitewater || sceneLooksLikeWhitewater)
                return BattleClashVfxDirector.DetectContext(whitewaterActive: true, allyCount: allyCount);

            return allyCount <= 1
                ? BattleContextMode.WhitewaterSolo
                : BattleContextMode.EchoWellParty;
        }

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

        private void LateUpdate()
        {
            OrkPartyBridge party = FindFirstObjectByType<OrkPartyBridge>();
            bool active = party != null && party.BattleInProgress && party.RoleEncounter == null &&
                !WhitewaterDefenseEncounter.OwnsBattlePresentation(party);
            if (!active)
            {
                battleRefused = false;
                if (battleAttached || hudView != null || adapter != null)
                    DetachBattle();
                return;
            }
            if (battleRefused)
                return;

            OrkPartyBridge.BattleUnitSnapshot[] snapshots = party.CaptureBattleSnapshots();
            if (battleAttached && !HasLiveBattleUi())
                DetachBattle();
            if (!battleAttached)
            {
                string sceneName = SceneManager.GetActiveScene().name;
                BattleContextMode mode = InferBattleModeFromSnapshots(snapshots, sceneName);
                if (!AttachForBattle(mode))
                {
                    battleRefused = true;
                    return;
                }
            }

            SyncViewportAspect();
            if (HasLiveBattleUi())
                adapter.ObserveOrkSnapshots(snapshots);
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
