using System;
using System.Collections;
using System.Collections.Generic;
using GamingIsLove.ORKFramework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>Player-facing rescue encounter. All actions and health belong to ORK.</summary>
    public sealed class OrkRoleEncounter : MonoBehaviour, IRpgBattleTurnSource
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void RegisterSceneEntry()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != RpgDevTrialEntry.SceneName || !RpgDevTrialEntry.ConsumeRoleEncounterRequest())
                return;
#if UNITY_EDITOR
            if (IsLegacyEchoWellSmokeActive())
                return;
#endif
            var party = UnityEngine.Object.FindFirstObjectByType<EchoWellOrkParty>();
            if (party != null && party.GetComponent<OrkRoleEncounter>() == null)
                party.gameObject.AddComponent<OrkRoleEncounter>();
        }

#if UNITY_EDITOR
        private static bool IsLegacyEchoWellSmokeActive()
        {
            // The legacy EchoWellTrial smoke test (EchoWellSmokeHost, in the
            // EditorSmoke assembly) uses the developer trial entry to exercise
            // the original EchoWellTrial movement/ring/wrap/retreat room.
            // Do not hijack its scene load with OrkRoleEncounter.
            foreach (MonoBehaviour behaviour in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (behaviour != null && behaviour.GetType().Name == "EchoWellSmokeHost")
                    return true;
            }
            return false;
        }
#endif

        public enum Threat { Gather, Lunge, Howl }

        private EchoWellOrkParty party;
        private RoleCombatView view;
        private EchoWellLargeMapLayout layout;
        private EchoWellRescueAftermath aftermath;
        private bool leaving;
        private Threat pendingThreat = Threat.Gather;
        private int targetIndex;
        private bool interrupted;
        private bool covered;
        private int lastRoundTurn = -1;
        private int[] roundStartPartyHp = new int[3];
        private readonly Dictionary<Transform, Vector3> restingPositions = new Dictionary<Transform, Vector3>();
        private readonly HashSet<Combatant> submittedActions = new HashSet<Combatant>();
        private readonly HashSet<Combatant> turnSubmittedParty = new HashSet<Combatant>();
        private bool configured;
        private bool observedBattle;
        private int presentationCount;
        private int lastCommandFrame = -1;
        private bool ending;
        private string lastExchange = string.Empty;
        private RpgLargeMapChunkRenderer mapRenderer;
        private readonly List<LineRenderer> threatLines = new List<LineRenderer>();
        private Material lineMaterial;
        private AudioSource audioSource;
        private AudioClip hitSound;
        private AdventureArt art;
        private SpriteRenderer beastRenderer;
        private Sprite performingBeastPose;
        private int lastVisualBeastHp;
        private int[] lastVisualPartyHp = Array.Empty<int>();
        private float beastRecoilUntil;

        // The trial camera may be retained by another scene/test. Never leak
        // role-combat framing or disabled follow components into exploration.
        private Camera encounterCamera;
        private Vector3 previousCameraPosition;
        private bool previousCameraOrthographic;
        private float previousCameraOrthographicSize;
        private Rect previousCameraRect;
        private Unity.Cinemachine.CinemachineBrain previousCameraBrain;
        private bool previousBrainEnabled;
        private RpgCameraRig previousCameraRig;
        private bool previousRigEnabled;
        private UnityEngine.Rendering.Universal.PixelPerfectCamera previousPixelCamera;
        private UnityEngine.Rendering.Universal.PixelPerfectCamera.CropFrame previousCropFrame;
        private int previousPixelWidth, previousPixelHeight;

        bool IRpgBattleTurnSource.PresentsResolvedActions => true;
        IRpgBattleTurnSignals IRpgBattleTurnSource.Signals => null;

        RpgBattleTurn IRpgBattleTurnSource.ReadTurn(int lastEnemySlot) =>
            new RpgBattleTurn(EnemyChooserActive || ActiveEnemyAction.HasValue ? 0 : -1, 1,
                party != null && party.ChoosingRescuerIndex >= 0 && !IsPresenting, IsExposed, true,
                FindEnemyIntentRect());

        public static RpgEnemyImpact? ImpactOf(Threat? threat) =>
            !threat.HasValue ? (RpgEnemyImpact?)null :
            threat == Threat.Lunge ? RpgEnemyImpact.Claw : RpgEnemyImpact.NonStriking;

        public OrkPartyBridge Party => party;
        public bool IsConfigured => configured;
        public bool IsPresenting => presentationCount > 0;
        // Read-only QA diagnostics for ORK's turn-based action submission.
        public int SubmittedActionCount => submittedActions.Count;
        public int TurnSubmittedPartyCount => turnSubmittedParty.Count;
        public bool PlannedPerformed => lastRoundTurn > 1;
        public int ActivePresentationCount => presentationCount;
        public bool EnemyChooserActive => party != null && party.Beast != null &&
            party.Beast.Actions.IsChoosing;
        public bool EnemyThreatSubmitted => false;
        public bool IsActive => configured && party != null && party.BattleInProgress;
        /// <summary>Same predicate presentation directors used to scan for: enabled and active.</summary>
        bool IRpgBattleActivitySource.IsBattleInProgress => this != null && isActiveAndEnabled && IsActive;
        public bool IsInterrupted => interrupted;
        public bool IsExposed => party != null && party.Beast != null &&
            party.Beast.Variables.GetInt("rpg.combat.role-exposed") > 0;
        public Threat PendingThreat => pendingThreat;
        public int TargetIndex => targetIndex;
        public RoleCombatView View => view;
        public EchoWellRescueAftermath Aftermath => aftermath;
        public bool CanContinue => ending && !IsPresenting && !leaving;
        internal (Threat Kind, int TargetIndex, bool Interrupted)? ActiveEnemyAction { get; private set; }

        private IEnumerator Start()
        {
            party = GetComponent<EchoWellOrkParty>();
            while (party != null && !party.IsReady)
                yield return null;
            if (party == null) yield break;
            party.RoleEncounter = this;
            ConfigureWorld();

            foreach (Combatant member in party.Members)
                InitializeHealth(member, 16);
            InitializeHealth(party.Beast, 36);
            lastVisualBeastHp = party.Beast.Status[OrkPartyBridge.HealthStatusIndex].GetValue();
            lastVisualPartyHp = new int[party.Members.Count];
            for (int i = 0; i < lastVisualPartyHp.Length; i++)
                lastVisualPartyHp[i] = party.Members[i] != null
                    ? party.Members[i].Status[OrkPartyBridge.HealthStatusIndex].GetValue() : 0;
            party.Beast.Variables.Set("rpg.combat.role-exposed", 0);
            pendingThreat = Threat.Gather;
            targetIndex = 0;
            interrupted = false;
            covered = false;
            lastRoundTurn = -1;
            turnSubmittedParty.Clear();
            submittedActions.Clear();
            configured = true;
            view = new RoleCombatView(transform, this);
            SetExchange("救出被困的人。看清借声兽的动作，再决定怎样配合。",
                "Rescue the trapped surveyor. Read the beast, then choose your response.");
            // Leave Beast.AI untouched (same native ORK Turn-Based setup proven
            // by EchoWellOrkBattleTests) so enemy turns never deadlock.
            if (!party.TryStartDirectEncounter())
                ShowStartFailure();
        }

        private static void InitializeHealth(Combatant actor, int amount)
        {
            StatusValue health = actor.Status[OrkPartyBridge.HealthStatusIndex];
            if (health.MaxStatusValue != null)
                health.MaxStatusValue.InitValue(amount);
            health.InitValue(amount);
        }

        private int MaxLivingMemberTurn()
        {
            int maxTurn = -1;
            foreach (Combatant member in party.Members)
                if (member != null && !member.Status.IsDead && member.Battle.Turn > maxTurn)
                    maxTurn = member.Battle.Turn;
            return maxTurn;
        }

        private void SnapshotPartyHealth()
        {
            if (roundStartPartyHp.Length != party.Members.Count)
                roundStartPartyHp = new int[party.Members.Count];
            for (int i = 0; i < party.Members.Count; i++)
                roundStartPartyHp[i] = party.Members[i] != null
                    ? party.Members[i].Status[OrkPartyBridge.HealthStatusIndex].GetValue()
                    : 0;
        }

        private void Update()
        {
            if (!configured || party == null) return;
            if (leaving || aftermath != null)
                PublishLowHpRatio(1f);
            if (leaving) return;
            if (aftermath != null)
            {
                aftermath.Tick(RpgInputAdapter.ReadGameplay(), Time.deltaTime);
                return;
            }
            if (view == null) return;
            if (!ending && party.EncounterStartFailed)
                ShowStartFailure();
            if (party.BattleInProgress)
            {
                int currentTurn = MaxLivingMemberTurn();
                if (!observedBattle)
                {
                    observedBattle = true;
                    lastRoundTurn = currentTurn;
                    SnapshotPartyHealth();
                }
                else if (currentTurn > lastRoundTurn && lastRoundTurn >= 0 &&
                    !party.Beast.Status.IsDead)
                {
                    // ORK's native turn-based loop completed the enemy action
                    // and advanced the party to the next turn. Resolve the
                    // telegraphed threat outcome and advance to the next beat.
                    lastRoundTurn = currentTurn;
                    ResolveCompletedEnemyTurn();
                }
            }
            else if (observedBattle && !ending)
            {
                ending = true;
                DismissRoleActionBanner(view?.Canvas);
                submittedActions.Clear();
                turnSubmittedParty.Clear();
                SetExchange(party.Beast.Status.IsDead
                    ? "借声兽退倒了，通道已经安全。" : "小队没能守住，重新整队再来。",
                    party.Beast.Status.IsDead
                    ? "The beast falls. The passage is safe." : "The party fell. Regroup and try again.");
            }
            RefreshBeastPose();
            RefreshPartyHealthPopups();
            PublishLowHpRatio(party.BattleInProgress ? LowestLivingHpRatio() : 1f);
            view.Refresh(lastExchange, ending);
        }

        private float lastLowHpRatio = 1f;

        private float LowestLivingHpRatio()
        {
            float lowest = 1f;
            foreach (Combatant member in party.Members)
            {
                if (member == null || member.Status.IsDead)
                    continue;

                StatusValue health = member.Status[OrkPartyBridge.HealthStatusIndex];
                if (health != null)
                    lowest = CombineLivingHpRatio(lowest, health.GetValue(), health.GetMaxValue());
            }

            return lowest;
        }

        internal static float CombineLivingHpRatio(float lowest, int current, int maximum)
        {
            return maximum > 0 && current > 0
                ? Mathf.Min(lowest, Mathf.Clamp01((float)current / maximum))
                : lowest;
        }

        private void PublishLowHpRatio(float ratio)
        {
            if (ratio == lastLowHpRatio)
                return;
            lastLowHpRatio = ratio;
            RpgLiveLowHpEdgePulseWarningOverhaul.ReportPartyHpRatio(ratio);
        }

        private void LateUpdate()
        {
            // ORK presentation coroutines can finish after Update. Publish the
            // current telegraph at render time rather than leaving a stale line
            // disabled on the first frame of the next legal player turn.
            if (!configured || party == null || leaving || aftermath != null || view == null)
                return;
            RefreshThreatLines();
        }

        private void ResolveCompletedEnemyTurn()
        {
            Threat resolved = pendingThreat;
            int resolvedTarget = Mathf.Clamp(targetIndex, 0, party.Members.Count - 1);
            bool wasInterrupted = interrupted;
            bool wasCovered = covered;

            if (resolved == Threat.Gather || wasInterrupted)
            {
                // Restore any 1-HP scratch from ORK's native placeholder enemy
                // base attack so Gather and cancelled threats deal zero damage.
                for (int i = 0; i < party.Members.Count; i++)
                {
                    Combatant member = party.Members[i];
                    if (member == null || i >= roundStartPartyHp.Length) continue;
                    StatusValue hp = member.Status[OrkPartyBridge.HealthStatusIndex];
                    if (hp.GetValue() < roundStartPartyHp[i])
                        hp.SetValueAccess(roundStartPartyHp[i],
                            false, false, false, true, false, null);
                }
            }
            else
            {
                int baseDamage = resolved == Threat.Lunge ? 8 : 4;
                int actualDamage = wasCovered ? Mathf.Max(1, Mathf.RoundToInt(baseDamage * 0.25f)) : baseDamage;
                for (int i = 0; i < party.Members.Count; i++)
                {
                    Combatant member = party.Members[i];
                    if (member == null || i >= roundStartPartyHp.Length) continue;
                    int desiredHp = (resolved == Threat.Howl || i == resolvedTarget)
                        ? Mathf.Max(0, roundStartPartyHp[i] - actualDamage)
                        : roundStartPartyHp[i];
                    StatusValue hp = member.Status[OrkPartyBridge.HealthStatusIndex];
                    if (hp.GetValue() != desiredHp)
                        hp.SetValueAccess(desiredHp,
                            false, false, false, true, false, null);
                }
            }

            StartCoroutine(Present(party.Beast, party.Members[resolvedTarget],
                (resolved, resolvedTarget, wasInterrupted), resolved == Threat.Gather,
                coveredStrike: wasCovered));

            pendingThreat = resolved == Threat.Lunge ? Threat.Howl : Threat.Lunge;
            targetIndex = resolved == Threat.Gather
                ? resolvedTarget
                : (resolvedTarget + 1) % party.Members.Count;
            interrupted = false;
            covered = false;
            turnSubmittedParty.Clear();
            SnapshotPartyHealth();
        }

        private void ConfigureWorld()
        {
            GetComponent<TrialFlowController>().enabled = false;
            foreach (Canvas legacy in GetComponentsInChildren<Canvas>(true))
                legacy.gameObject.SetActive(false);
            foreach (SpriteRenderer legacy in GetComponentsInChildren<SpriteRenderer>(true))
                legacy.enabled = false;
            foreach (UnityEngine.Tilemaps.TilemapRenderer legacy in GetComponentsInChildren<UnityEngine.Tilemaps.TilemapRenderer>(true))
                legacy.enabled = false;
            foreach (TextMesh legacy in GetComponentsInChildren<TextMesh>(true))
                legacy.gameObject.SetActive(false);

            art = Resources.Load<AdventureArt>("AdventureArt");
            if (art == null || art.Actors == null || art.Actors.Length < 4 ||
                art.Actors[3] == null || art.BeastWindup == null ||
                art.BeastLunge == null || art.BeastRecoil == null || art.BeastStagger == null)
                throw new InvalidOperationException("The player encounter requires the authored actors and beast poses in AdventureArt.");
            layout = EchoWellLargeMapLayout.Build();
            mapRenderer = RpgLargeMapChunkRenderer.BuildForEchoWell(transform, layout, art.EchoWellTiles);
            Vector2[] positions = { new Vector2(39, 28), new Vector2(37, 29), new Vector2(37, 26), new Vector2(45, 28) };
            for (int i = 0; i < 4; i++)
            {
                Combatant actor = i == 3 ? party.Beast : party.Members[i];
                var body = actor.GameObject.GetComponent<Rigidbody2D>();
                if (body != null) { body.linearVelocity = Vector2.zero; body.position = positions[i]; }
                actor.GameObject.transform.position = positions[i];
                var visual = new GameObject("Rescue actor visual " + i).AddComponent<SpriteRenderer>();
                visual.transform.SetParent(actor.GameObject.transform, false);
                visual.sprite = art.Actors[i];
                visual.sortingOrder = 30;
                visual.flipX = i == 3;
                if (i == 3)
                    beastRenderer = visual;
            }
            Camera camera = Camera.main;
            if (camera != null)
            {
                encounterCamera = camera;
                previousCameraPosition = camera.transform.position;
                previousCameraOrthographic = camera.orthographic;
                previousCameraOrthographicSize = camera.orthographicSize;
                previousCameraRect = camera.rect;
                previousCameraBrain = camera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
                if (previousCameraBrain != null)
                {
                    previousBrainEnabled = previousCameraBrain.enabled;
                    previousCameraBrain.enabled = false;
                }
                previousCameraRig = camera.GetComponent<RpgCameraRig>();
                if (previousCameraRig != null)
                {
                    previousRigEnabled = previousCameraRig.enabled;
                    previousCameraRig.enabled = false;
                }
                previousPixelCamera = camera.GetComponent<UnityEngine.Rendering.Universal.PixelPerfectCamera>();
                if (previousPixelCamera != null)
                {
                    previousCropFrame = previousPixelCamera.cropFrame;
                    previousPixelWidth = previousPixelCamera.refResolutionX;
                    previousPixelHeight = previousPixelCamera.refResolutionY;
                }
                camera.transform.position = new Vector3(41f, 28f, -10f);
                camera.orthographic = true;
                camera.orthographicSize = 5.625f;
            }
            lineMaterial = new Material(Shader.Find("Sprites/Default"));
            for (int i = 0; i < 3; i++)
            {
                var line = new GameObject("Queued beast target " + i).AddComponent<LineRenderer>();
                line.transform.SetParent(transform, false);
                line.sharedMaterial = lineMaterial;
                line.positionCount = 2;
                line.startWidth = line.endWidth = 1f / 16f;
                line.sortingOrder = 29;
                line.enabled = false;
                threatLines.Add(line);
            }
            audioSource = gameObject.AddComponent<AudioSource>();
            RpgAudioBus.Route(audioSource);
            hitSound = AudioClip.Create("Rescue impact", 4410, 1, 44100, false);
            var samples = new float[4410];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = Mathf.Sin(i * 0.19f) * Mathf.Exp(-i / 520f) * 0.25f;
            hitSound.SetData(samples, 0);
            Physics2D.SyncTransforms();
        }

        private void RefreshPartyHealthPopups()
        {
            // Check the battle first: reading Instance creates the lazy hosts.
            if (!observedBattle || encounterCamera == null)
                return;
            var popups = RpgFloatingCombatPopupsDirector.Instance;
            var sparks = RpgCombatHitSparkDirector.Instance;
            if (popups == null && sparks == null)
                return;

            int count = Math.Min(lastVisualPartyHp.Length, party.Members.Count);
            for (int i = 0; i < count; i++)
            {
                Combatant member = party.Members[i];
                if (member == null || member.GameObject == null)
                    continue;

                int hp = member.Status[OrkPartyBridge.HealthStatusIndex].GetValue();
                if (hp == lastVisualPartyHp[i])
                    continue;

                // Present the committed health result, including a real
                // bandage recovery; no extra animation for a cancelled hit.
                Vector3 rootPosition = member.GameObject.transform.position;
                if (popups != null)
                    popups.TrySpawnHealthDelta(lastVisualPartyHp[i], hp,
                        encounterCamera, rootPosition + Vector3.up * 0.72f);
                if (sparks != null)
                    sparks.TryTriggerHealthLoss(lastVisualPartyHp[i], hp,
                        encounterCamera, rootPosition + Vector3.up * 0.27f);
                lastVisualPartyHp[i] = hp;
            }
        }

        private void RefreshBeastPose()
        {
            if (beastRenderer == null || party.Beast == null)
                return;

            // Read the same ORK health value as the battle HUD. Presentation
            // never changes combat state or adds a second damage event.
            int hp = party.Beast.Status[OrkPartyBridge.HealthStatusIndex].GetValue();
            float now = Time.unscaledTime;
            if (hp != lastVisualBeastHp)
            {
                var beastPopups = RpgFloatingCombatPopupsDirector.Instance;
                if (beastPopups != null)
                    beastPopups.TrySpawnHealthDelta(lastVisualBeastHp, hp,
                        encounterCamera, beastRenderer.bounds.center + Vector3.up * beastRenderer.bounds.extents.y);
                var beastSparks = RpgCombatHitSparkDirector.Instance;
                if (beastSparks != null)
                    beastSparks.TryTriggerHealthLoss(lastVisualBeastHp, hp,
                        encounterCamera, beastRenderer.bounds.center);
                if (hp > 0 && hp < lastVisualBeastHp)
                    beastRecoilUntil = now + 0.32f;
                lastVisualBeastHp = hp;
            }

            if (party.Beast.Status.IsDead)
                return;

            Sprite pose = art.Actors[3];
            if (!ending)
            {
                // An accepted lunge travels during the same short window as recoil.
                // Keep the outgoing pose readable if a previous hit is still fading.
                if (performingBeastPose == art.BeastLunge)
                    pose = performingBeastPose;
                else if (now < beastRecoilUntil)
                    pose = art.BeastRecoil;
                else if (performingBeastPose != null)
                    pose = performingBeastPose;
                else if (interrupted)
                    pose = art.BeastStagger;
                else if (pendingThreat != Threat.Gather)
                    pose = art.BeastWindup;
            }

            if (beastRenderer.sprite != pose)
                beastRenderer.sprite = pose;
        }

        private void RefreshThreatLines()
        {
            for (int i = 0; i < threatLines.Count; i++)
            {
                LineRenderer line = threatLines[i];
                line.enabled = IsActive && !IsPresenting && !interrupted &&
                    (pendingThreat == Threat.Howl ||
                        (pendingThreat == Threat.Lunge && i == targetIndex));
                if (!line.enabled) continue;
                line.startColor = line.endColor = pendingThreat == Threat.Howl
                    ? new Color(0.95f, 0.65f, 0.20f, 0.7f) : new Color(0.95f, 0.27f, 0.23f, 0.7f);
                line.SetPosition(0, party.Beast.GameObject.transform.position + Vector3.up * 0.5f);
                line.SetPosition(1, party.Members[i].GameObject.transform.position + Vector3.up * 0.5f);
            }
        }

        public bool CanChoose(int option)
        {
            if (!IsActive || IsPresenting || option < 0 || option > 1) return false;
            if (lastCommandFrame == Time.frameCount) return false;
            int index = party.ChoosingRescuerIndex;
            if (index < 0 || index >= party.Members.Count) return false;
            Combatant actor = party.Members[index];
            if (actor == null || !actor.Actions.IsChoosing || submittedActions.Contains(actor))
                return false;
            if (index == 1 && option == 1)
                return !interrupted && pendingThreat == Threat.Lunge;
            if (index == 2 && option == 0)
                return !interrupted && pendingThreat == Threat.Howl;
            return true;
        }

        public bool Choose(int option)
        {
            if (!CanChoose(option)) return false;
            int index = party.ChoosingRescuerIndex;
            Combatant actor = party.Members[index];
            var button = option == 0 ? view?.PrimaryButton : view?.SecondaryButton;
            var captionLabel = button != null
                ? button.GetComponentInChildren<UnityEngine.UI.Text>() : null;
            string caption = captionLabel != null ? captionLabel.text : null;

            // Player attacks use the exact native ORK AbilityShortcut.Use path
            // proven by OrkPartyBridge.TryAttackBeast, plus role scaling.
            if ((index == 0 && option == 0) || (index == 1 && option == 0))
            {
                AbilityShortcut attack = actor.Abilities.GetCurrentBaseAttack();
                if (attack == null || !attack.CanTarget(actor, party.Beast))
                    return false;
                bool consumeExposed = index == 1 && IsExposed;
                int bonusDamage = index == 1 ? (consumeExposed ? 9 : 3) : 1;
                if (!attack.Use(actor, new List<Combatant> { party.Beast }, true))
                    return false;
                lastCommandFrame = Time.frameCount;
                submittedActions.Add(actor);
                turnSubmittedParty.Add(actor);
                StatusValue beastHp = party.Beast.Status[OrkPartyBridge.HealthStatusIndex];
                if (bonusDamage > 0 && !party.Beast.Status.IsDead)
                    beastHp.SetValueAccess(Mathf.Max(0, beastHp.GetValue() - bonusDamage),
                        false, false, false, true, false, null);
                if (consumeExposed)
                    party.Beast.Variables.Set("rpg.combat.role-exposed", 0);
                ShowAcceptedAction(BattleActionBannerKind.Strike, caption);
                StartCoroutine(Present(actor, party.Beast, null, false, consumeExposed));
                return true;
            }

            // Spend the role's major action through ORK's existing, verified
            // DefendShortcut lifecycle instead of queuing a scene-authored
            // NoneAction. The old queued utility could remain unfinished while
            // all four combatants were Available, stranding the native chooser.
            if (!party.CanGuard(index) ||
                !actor.Shortcuts.DefendShortcut.Use(
                    actor, new List<Combatant> { actor }, true))
                return false;

            lastCommandFrame = Time.frameCount;
            submittedActions.Add(actor);
            turnSubmittedParty.Add(actor);

            // Only apply the role's supplementary effect after ORK accepted
            // and consumed the native action. ORK still owns turns, combatants,
            // the defense status, health values, and victory.
            if (index == 0 && option == 1)
            {
                targetIndex = index;
                covered = true;
                SetExchange("前卫举盾接下这次袭击，伤害降低。",
                    "The vanguard covers the party and weakens the next strike.");
            }
            else if ((index == 1 && option == 1) || (index == 2 && option == 0))
            {
                Threat countered = index == 1 ? Threat.Lunge : Threat.Howl;
                if (pendingThreat == countered)
                {
                    interrupted = true;
                    party.Beast.Variables.Set("rpg.combat.role-exposed", 1);
                    // ORK accepted the native action and the threat is now
                    // cancelled: flash the counter on the staggered beast.
                    if (beastRenderer != null)
                        RpgEchoWellBattleEffects.PlayInterruptCounter(beastRenderer.bounds.center);
                    SetExchange(index == 1
                            ? "铃声引偏猛扑！借声兽露出了破绽。" : "湿布压住回声！嚎叫被打断。",
                        index == 1
                            ? "The decoy bell cancels the lunge. The beast is exposed!"
                            : "The wet cloth muffles the echo. The howl is cancelled!");
                }
            }
            else
            {
                int injuredIndex = -1;
                Combatant injured = null;
                for (int i = 0; i < party.Members.Count; i++)
                {
                    Combatant member = party.Members[i];
                    if (!member.Status.IsDead && (injured == null ||
                        member.Status[OrkPartyBridge.HealthStatusIndex].GetValue() <
                        injured.Status[OrkPartyBridge.HealthStatusIndex].GetValue()))
                    {
                        injured = member;
                        injuredIndex = i;
                    }
                }
                if (injured != null)
                {
                    StatusValue health = injured.Status[OrkPartyBridge.HealthStatusIndex];
                    int beforeHeal = health.GetValue();
                    int healed = Mathf.Min(health.GetMaxValue(), beforeHeal + 5);
                    health.SetValueAccess(healed, false, false, false, true, false, null);
                    if (health.GetValue() > beforeHeal && injured.GameObject != null)
                    {
                        // Feedback follows committed ORK recovery, never a
                        // full-health click or a rejected support action.
                        RpgLiveCombatHealAndBuffAuraOverhaul.TriggerHealAura(
                            injured.GameObject.transform.position, sortingOrder: 29);
                    }
                    if (injuredIndex >= 0 && injuredIndex < roundStartPartyHp.Length)
                        roundStartPartyHp[injuredIndex] = healed;
                    SetExchange("支援队员完成包扎，受伤的伙伴恢复了体力。",
                        "The support bandages the wounded ally, restoring health.");
                }
            }

            var kind = index == 0 ? BattleActionBannerKind.Guard
                : index == 2 && option == 1 ? BattleActionBannerKind.Support
                : BattleActionBannerKind.Resonance;
            ShowAcceptedAction(kind, caption);
            StartCoroutine(Present(actor, actor, null, true));
            return true;
        }

        private void ShowAcceptedAction(BattleActionBannerKind kind, string caption)
        {
            if (string.IsNullOrWhiteSpace(caption)) return;
            var intent = FindEnemyIntentRect();
            var banner = RpgBattleActionBannerDirector.Instance;
            if (intent != null && banner != null)
                banner.ShowAction(kind, caption, roleIntent: intent);
        }

        private RectTransform FindEnemyIntentRect() =>
            view != null && view.Canvas != null
                ? view.Canvas.transform.Find("Enemy intent") as RectTransform
                : null;

        private static void DismissRoleActionBanner(Canvas canvas)
        {
            var banner = RpgBattleActionBannerDirector.Instance;
            if (banner != null)
                banner.DismissRoleAction(canvas);
        }

        private void ShowStartFailure()
        {
            ending = true;
            SetExchange("队伍未能进入交锋。回港重新整队。",
                "The party could not enter combat. Return to port and regroup.");
        }

        public void ContinueAfterBattle()
        {
            if (!CanContinue || aftermath != null) return;
            RpgEchoWellBattleEffects.StopAll();
            // Only the Echo Well trial party owns the rescue quest settlement.
            if (!party.EncounterWon || !(party is EchoWellOrkParty trialParty))
            {
                Leave();
                return;
            }

            aftermath = new EchoWellRescueAftermath(trialParty, layout, art, Leave);
            DismissRoleActionBanner(view.Canvas);
            view.Dispose();
            view = null;
            foreach (LineRenderer line in threatLines)
                line.enabled = false;
            if (beastRenderer != null)
                beastRenderer.enabled = false;
            for (int i = 0; i < party.Members.Count; i++)
            {
                Combatant member = party.Members[i];
                if (!member.Status.IsDead) continue;
                Transform visual = FindVisual(member);
                if (visual != null) visual.gameObject.SetActive(false);
            }
        }

        public void Leave()
        {
            if (party == null || IsPresenting || leaving) return;
            leaving = true;
            DismissRoleActionBanner(view?.Canvas);
            party.ResetEncounter();
            GetComponent<TrialFlowController>().ReturnToBootstrap();
        }

        private void SetExchange(string zh, string en) =>
            lastExchange = RpgUiLocalization.Language == RpgUiLocalization.Chinese ? zh : en;

        private IEnumerator Present(Combatant actor, Combatant target,
            (Threat Kind, int TargetIndex, bool Interrupted)? enemyAction, bool utility, bool exposedStrike = false,
            bool coveredStrike = false)
        {
            bool enemy = enemyAction.HasValue;
            bool interruptedAction = enemyAction?.Interrupted ?? false;
            var enemyEffect = RpgEchoWellBattleEffects.EnemyActionEffect.None;
            presentationCount++;
            if (enemyAction is { } action)
            {
                // The queued threat advances as soon as this action resolves.
                // Hold the outgoing action for its pose and HUD.
                ActiveEnemyAction = action;
                performingBeastPose = interruptedAction ? art.BeastStagger
                    : action.Kind == Threat.Lunge ? art.BeastLunge : art.BeastWindup;
                enemyEffect = RpgEchoWellBattleEffects.ResolveEnemyActionEffect(
                    action.Kind, interruptedAction, coveredStrike);
            }
            try
            {
                // Gather is a charge-up, not a landing: show it with the
                // windup pose, rooted at the beast's feet. It runs inside the
                // try so a failing effect cannot leave presentationCount raised.
                if (enemyEffect == RpgEchoWellBattleEffects.EnemyActionEffect.FocusCharge &&
                    !ending && actor?.GameObject != null)
                    RpgEchoWellBattleEffects.PlayGatherCharge(actor.GameObject.transform.position);
                Transform visual = enemy && beastRenderer != null ? beastRenderer.transform : FindVisual(actor);
                Vector3 home = visual != null ? visual.localPosition : Vector3.zero;
                if (visual != null) restingPositions[visual] = home;
                float elapsed = 0f;
                while (elapsed < 0.32f && actor != null && actor.GameObject != null)
                {
                    elapsed += Time.unscaledDeltaTime;
                    if (visual != null)
                    {
                        if (!TryGetPresentationMotion(actor.GameObject, target?.GameObject,
                            utility || interruptedAction, out Vector3 direction, out float distance))
                            break;
                        Vector3 offset = direction * Mathf.Sin(Mathf.Clamp01(elapsed / 0.32f) * Mathf.PI) * distance;
                        if (enemy && visual.parent != null)
                            offset = visual.parent.InverseTransformVector(offset);
                        visual.localPosition = home + offset;
                    }
                    yield return null;
                }
                if (visual != null) visual.localPosition = home;
                if (this != null && actor != null && actor.GameObject != null && !ending)
                {
                    bool hasTarget = target != null && target.GameObject != null;
                    if (hasTarget && !utility && !interruptedAction && audioSource != null)
                        audioSource.PlayOneShot(hitSound);
                    if (hasTarget && RpgLiveCombatBladeSlashAndHitFlashOverhaul.TryResolveRoleImpactStyle(
                        utility, interruptedAction, ImpactOf(enemyAction?.Kind), exposedStrike, out var slashStyle))
                    {
                        Transform struck = !enemy && beastRenderer != null ? beastRenderer.transform : FindVisual(target);
                        if (struck != null && struck.TryGetComponent<SpriteRenderer>(out var struckRenderer))
                            RpgLiveCombatBladeSlashAndHitFlashOverhaul.TriggerBladeSlash(
                                struckRenderer.bounds.center, slashStyle, struckRenderer);
                    }
                    if (hasTarget && exposedStrike && !enemy && beastRenderer != null)
                        RpgEchoWellBattleEffects.PlayExposedPunish(beastRenderer.bounds.center);
                    if (hasTarget && enemyEffect == RpgEchoWellBattleEffects.EnemyActionEffect.ShieldBlock)
                    {
                        // Cover always guards from the vanguard's slot.
                        Transform guard = party.Members.Count > 0 ? FindVisual(party.Members[0]) : null;
                        if (guard != null && guard.TryGetComponent<SpriteRenderer>(out var guardRenderer))
                            RpgEchoWellBattleEffects.PlayCoveredHit(guardRenderer.bounds.center);
                    }
                    if (hasTarget && enemyEffect == RpgEchoWellBattleEffects.EnemyActionEffect.SonicShockwave &&
                        beastRenderer != null)
                        RpgEchoWellBattleEffects.PlayHowlShockwave(beastRenderer.bounds.center);
                    if (!utility)
                        SetExchange(interruptedAction ? "袭击已被打断，小队毫发无伤。" : enemy ? "借声兽的袭击落下了！" : "攻击命中，继续寻找下一次配合。",
                            interruptedAction ? "Interrupted. The party takes no damage." : enemy ? "The beast strikes!" : "Hit! Prepare the next combination.");
                }
                yield return new WaitForSecondsRealtime(0.16f);
            }
            finally
            {
                if (enemy)
                {
                    ActiveEnemyAction = null;
                    performingBeastPose = null;
                }
                else if (actor != null)
                    submittedActions.Remove(actor);
                presentationCount = Mathf.Max(0, presentationCount - 1);
            }
        }

        private static bool TryGetPresentationMotion(GameObject actor, GameObject target,
            bool shortPose, out Vector3 direction, out float distance)
        {
            // ORK may remove a defeated target while the coroutine is yielding.
            // Its visual lifecycle must not interrupt the accepted action's cleanup.
            direction = Vector3.zero;
            distance = 0f;
            if (actor == null || target == null)
                return false;

            Vector3 delta = target.transform.position - actor.transform.position;
            direction = delta.normalized;
            distance = shortPose ? 0.12f : Mathf.Max(0.3f, delta.magnitude - 0.8f);
            return true;
        }

        private static Transform FindVisual(Combatant actor)
        {
            if (actor == null || actor.GameObject == null) return null;
            foreach (SpriteRenderer renderer in actor.GameObject.GetComponentsInChildren<SpriteRenderer>())
                if (renderer.enabled && renderer.color.a > 0f) return renderer.transform;
            return null;
        }

        private void OnEnable()
        {
            RpgBattleActivity.Register(this);
        }

        private void OnDisable()
        {
            RpgBattleActivity.Unregister(this);
            if (configured)
                PublishLowHpRatio(1f);
        }

        private void OnDestroy()
        {
            DismissRoleActionBanner(view?.Canvas);
            RpgEchoWellBattleEffects.StopAll();
            aftermath?.Dispose();
            // Restore the owning camera before another scene uses its live
            // pixel-perfect framing; do not resurrect destroyed scene objects.
            if (encounterCamera != null)
            {
                encounterCamera.transform.position = previousCameraPosition;
                encounterCamera.orthographic = previousCameraOrthographic;
                encounterCamera.orthographicSize = previousCameraOrthographicSize;
                encounterCamera.rect = previousCameraRect;
            }
            if (previousPixelCamera != null)
            {
                previousPixelCamera.refResolutionX = previousPixelWidth;
                previousPixelCamera.refResolutionY = previousPixelHeight;
                previousPixelCamera.cropFrame = previousCropFrame;
            }
            if (previousCameraRig != null)
                previousCameraRig.enabled = previousRigEnabled;
            if (previousCameraBrain != null)
                previousCameraBrain.enabled = previousBrainEnabled;

            foreach (var item in restingPositions)
                if (item.Key != null) item.Key.localPosition = item.Value;
            mapRenderer?.Dispose();
            RpgPresentationMath.DestroySafe(lineMaterial);
            lineMaterial = null;
            RpgPresentationMath.DestroySafe(hitSound);
            hitSound = null;
            view?.Dispose();
        }


    }
}
