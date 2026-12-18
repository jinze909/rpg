using System.Collections.Generic;
using GamingIsLove.ORKFramework;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// World-space visual craft and combat juice layer for the live EchoWell
    /// rescue encounter (OrkRoleEncounter). Pure presentation — never modifies
    /// ORK combat math, turn order, input routing, or HUD canvas hierarchy.
    ///
    /// Applies industry 2D pixel-art RPG craft benchmarks:
    /// - 2-tone pixel ground contact shadows under all 4 combatants (16 PPU)
    /// - Animated golden turn-focus ground ring beneath the active rescuer
    /// - Pulsing stagger aura around the Echo Beast when exposed
    /// - Drifting world-space ambient echo dust motes across the arena
    /// - On real ORK HP drops: 3-frame pure-white hit flash, volume-conserving
    ///   squash-and-stretch, pixel crescent slash + shockwave ring + 10
    ///   directional sparks, and drift-free delta-only micro camera shake.
    /// </summary>
    public sealed class RoleBattleAtmosphereAndJuiceDirector : MonoBehaviour
    {
        private const float WorldPpu = 16f;
        private const int DustMoteCount = 14;
        private const int SparksPerHit = 10;

        private sealed class ActorJuiceState
        {
            public SpriteRenderer Renderer;
            public Color RestColor;
            public Vector3 RestScale;
            public float Elapsed;
            public float Duration;
            public float HitDirX;
        }

        private sealed class WorldBurstVfx
        {
            public GameObject Root;
            public SpriteRenderer SlashRenderer;
            public SpriteRenderer RingRenderer;
            public Transform[] SparkTransforms;
            public SpriteRenderer[] SparkRenderers;
            public Color BaseColor;
            public float BaseAngleDeg;
            public float Elapsed;
            public float Duration;
        }

        private sealed class AmbientMote
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public Vector3 Anchor;
            public float Phase;
            public float Speed;
            public float BaseAlpha;
        }

        private static RoleBattleAtmosphereAndJuiceDirector instance;
        private static Sprite contactShadowSprite;
        private static Sprite turnRingSprite;
        private static Sprite slashSprite;
        private static Sprite impactRingSprite;
        private static Sprite sparkSprite;
        private static Sprite dustMoteSprite;

        private GameObject worldFxRoot;
        private readonly Dictionary<Transform, SpriteRenderer> contactShadows =
            new Dictionary<Transform, SpriteRenderer>();
        private Transform turnRingTransform;
        private SpriteRenderer turnRingRenderer;
        private Transform exposedAuraTransform;
        private SpriteRenderer exposedAuraRenderer;
        private readonly List<AmbientMote> motes = new List<AmbientMote>();
        private readonly Dictionary<SpriteRenderer, ActorJuiceState> actorJuices =
            new Dictionary<SpriteRenderer, ActorJuiceState>();
        private readonly List<WorldBurstVfx> bursts = new List<WorldBurstVfx>();
        private readonly Dictionary<Combatant, int> lastKnownHp = new Dictionary<Combatant, int>();

        private bool attachedToEncounter;
        private float shakeElapsed;
        private float shakeDuration;
        private float shakeIntensity;
        private Vector3 appliedCameraOffset;
        private Camera shakenCamera;

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            instance = null;
            contactShadowSprite = null;
            turnRingSprite = null;
            slashSprite = null;
            impactRingSprite = null;
            sparkSprite = null;
            dustMoteSprite = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureDirector()
        {
            if (!Application.isPlaying || instance != null)
                return;
            var go = new GameObject("RoleBattleAtmosphereAndJuiceDirector");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<RoleBattleAtmosphereAndJuiceDirector>();
        }

        /// <summary>
        /// Volume-conserving squash-and-stretch (scale.x * scale.y ~ 1)
        /// settling to exact (1, 1) at normalizedTime >= 1.
        /// </summary>
        public static Vector2 EvaluateSquashStretch(float normalizedTime, float intensity = 0.18f)
        {
            if (!IsFinite(normalizedTime) || !IsFinite(intensity))
                return Vector2.one;
            float t = Mathf.Clamp01(normalizedTime);
            float strength = Mathf.Clamp(intensity, 0f, 0.35f);
            if (t >= 1f || strength < 0.0001f)
                return Vector2.one;

            float squash;
            if (t < 0.24f)
            {
                float p = Mathf.Sin((t / 0.24f) * Mathf.PI * 0.5f);
                squash = -strength * p;
            }
            else
            {
                float u = (t - 0.24f) / 0.76f;
                float env = (1f - u) * (1f - u);
                squash = -strength * env * Mathf.Cos(u * Mathf.PI * 2.5f);
            }

            float sx = Mathf.Clamp(1f + squash, 0.68f, 1.42f);
            float sy = 1f / sx;
            return new Vector2(sx, sy);
        }

        /// <summary>
        /// Pure-white impact flash weight: holds 1.0 during initial ~60ms
        /// contact frames, then fades cleanly to 0.
        /// </summary>
        public static float EvaluateWhiteFlash(float normalizedTime)
        {
            if (!IsFinite(normalizedTime))
                return 0f;
            float t = Mathf.Clamp01(normalizedTime);
            if (t <= 0.22f)
                return 1f;
            if (t >= 0.58f)
                return 0f;
            float u = (t - 0.22f) / 0.36f;
            return (1f - u) * (1f - u);
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                RpgPresentationMath.DestroySafe(gameObject);
                return;
            }
            instance = this;
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            if (!IsFinite(dt) || dt < 0f)
                dt = 0f;

            OrkRoleEncounter encounter = FindFirstObjectByType<OrkRoleEncounter>();
            bool active = encounter != null && encounter.IsConfigured &&
                          encounter.IsActive && encounter.Party != null;

            if (!active)
            {
                if (attachedToEncounter || worldFxRoot != null ||
                    actorJuices.Count > 0 || bursts.Count > 0 || appliedCameraOffset.sqrMagnitude > 0f)
                    CleanupEncounterVisuals();
                return;
            }

            if (!attachedToEncounter)
                AttachToEncounter(encounter);

            SyncContactShadowsAndRings(encounter, Time.unscaledTime);
            ObserveHealthDrops(encounter);
            StepEffects(dt, Time.unscaledTime, Camera.main);
        }

        private void AttachToEncounter(OrkRoleEncounter encounter)
        {
            CleanupEncounterVisuals();
            attachedToEncounter = true;

            worldFxRoot = new GameObject("Role battle atmosphere VFX");
            worldFxRoot.transform.SetParent(transform, false);

            // Active rescuer golden ground ring.
            var ringGo = new GameObject("Role active turn ring");
            ringGo.transform.SetParent(worldFxRoot.transform, false);
            turnRingTransform = ringGo.transform;
            turnRingRenderer = ringGo.AddComponent<SpriteRenderer>();
            turnRingRenderer.sprite = TurnRingSprite();
            turnRingRenderer.color = new Color(1f, 0.84f, 0.40f, 0.85f);
            turnRingRenderer.sortingOrder = 29;
            turnRingRenderer.enabled = false;

            // Echo Beast exposed stagger aura.
            var auraGo = new GameObject("Role exposed stagger aura");
            auraGo.transform.SetParent(worldFxRoot.transform, false);
            exposedAuraTransform = auraGo.transform;
            exposedAuraRenderer = auraGo.AddComponent<SpriteRenderer>();
            exposedAuraRenderer.sprite = ImpactRingSprite();
            exposedAuraRenderer.color = new Color(1f, 0.72f, 0.28f, 0.55f);
            exposedAuraRenderer.sortingOrder = 29;
            exposedAuraRenderer.enabled = false;

            // Ambient drifting echo dust motes across the arena around camera center.
            Vector3 center = Camera.main != null
                ? new Vector3(Camera.main.transform.position.x, Camera.main.transform.position.y, 0f)
                : new Vector3(41f, 28f, 0f);
            for (int i = 0; i < DustMoteCount; i++)
            {
                float hx = Hash(i * 13 + 3) * 2f - 1f;
                float hy = Hash(i * 17 + 7) * 2f - 1f;
                var moteGo = new GameObject("Role ambient mote " + i);
                moteGo.transform.SetParent(worldFxRoot.transform, false);
                var sr = moteGo.AddComponent<SpriteRenderer>();
                sr.sprite = DustMoteSprite();
                bool warm = i % 3 == 0;
                float baseAlpha = warm ? 0.42f : 0.28f;
                sr.color = warm
                    ? new Color(1f, 0.86f, 0.54f, baseAlpha)
                    : new Color(0.68f, 0.86f, 0.96f, baseAlpha);
                sr.sortingOrder = 32;
                motes.Add(new AmbientMote
                {
                    Transform = moteGo.transform,
                    Renderer = sr,
                    Anchor = center + new Vector3(hx * 6.5f, hy * 2.8f, 0f),
                    Phase = Hash(i * 29 + 11) * Mathf.PI * 2f,
                    Speed = 0.45f + 0.35f * Hash(i * 31 + 5),
                    BaseAlpha = baseAlpha
                });
            }

            SeedHealthSnapshots(encounter.Party);
        }

        private void SeedHealthSnapshots(OrkPartyBridge party)
        {
            lastKnownHp.Clear();
            if (party == null) return;
            if (party.Members != null)
            {
                for (int i = 0; i < party.Members.Count; i++)
                {
                    Combatant m = party.Members[i];
                    if (m != null)
                        lastKnownHp[m] = ReadHp(m);
                }
            }
            if (party.Beast != null)
                lastKnownHp[party.Beast] = ReadHp(party.Beast);
        }

        private void SyncContactShadowsAndRings(OrkRoleEncounter encounter, float time)
        {
            OrkPartyBridge party = encounter.Party;
            if (party == null || worldFxRoot == null)
                return;

            if (party.Members != null)
            {
                for (int i = 0; i < party.Members.Count; i++)
                    UpdateActorShadow(party.Members[i], false);
            }
            UpdateActorShadow(party.Beast, true);

            // Active rescuer turn ground ring.
            int activeIdx = party.ChoosingRescuerIndex;
            if (turnRingRenderer != null && party.Members != null &&
                activeIdx >= 0 && activeIdx < party.Members.Count &&
                party.Members[activeIdx] != null && party.Members[activeIdx].GameObject != null &&
                !encounter.IsPresenting)
            {
                Vector3 pos = party.Members[activeIdx].GameObject.transform.position;
                turnRingTransform.position = pos + new Vector3(0f, -0.34f, 0f);
                float pulse = 1f + 0.08f * Mathf.Sin(time * 5.2f);
                turnRingTransform.localScale = new Vector3(pulse, pulse * 0.55f, 1f);
                turnRingRenderer.enabled = true;
            }
            else if (turnRingRenderer != null)
            {
                turnRingRenderer.enabled = false;
            }

            // Exposed opening stagger aura on the Echo Beast.
            if (exposedAuraRenderer != null && encounter.IsExposed &&
                party.Beast != null && party.Beast.GameObject != null && !party.Beast.Status.IsDead)
            {
                exposedAuraTransform.position = party.Beast.GameObject.transform.position + new Vector3(0f, 0.1f, 0f);
                float s = 1.25f + 0.16f * Mathf.Sin(time * 6.4f);
                exposedAuraTransform.localScale = new Vector3(s, s, 1f);
                Color c = exposedAuraRenderer.color;
                c.a = 0.36f + 0.24f * (0.5f + 0.5f * Mathf.Sin(time * 6.4f));
                exposedAuraRenderer.color = c;
                exposedAuraRenderer.enabled = true;
            }
            else if (exposedAuraRenderer != null)
            {
                exposedAuraRenderer.enabled = false;
            }
        }

        private void UpdateActorShadow(Combatant actor, bool isBeast)
        {
            if (actor == null || actor.GameObject == null || worldFxRoot == null)
                return;
            Transform actorTransform = actor.GameObject.transform;
            if (!contactShadows.TryGetValue(actorTransform, out SpriteRenderer shadow) || shadow == null)
            {
                var shadowGo = new GameObject("Contact shadow " + actor.GameObject.name);
                shadowGo.transform.SetParent(worldFxRoot.transform, false);
                shadow = shadowGo.AddComponent<SpriteRenderer>();
                shadow.sprite = ContactShadowSprite();
                shadow.sortingOrder = 28;
                contactShadows[actorTransform] = shadow;
            }

            bool alive = !actor.Status.IsDead;
            shadow.enabled = alive;
            if (!alive)
                return;

            SpriteRenderer visual = FindActiveVisual(actor);
            Vector3 worldPos = visual != null ? visual.transform.position : actorTransform.position;
            shadow.transform.position = new Vector3(worldPos.x, worldPos.y - (isBeast ? 0.44f : 0.38f), 0f);
            float scale = isBeast ? 1.55f : 1.05f;
            shadow.transform.localScale = new Vector3(scale, scale, 1f);
            shadow.color = new Color(0.04f, 0.06f, 0.11f, 0.52f);
        }

        private void ObserveHealthDrops(OrkRoleEncounter encounter)
        {
            OrkPartyBridge party = encounter.Party;
            if (party == null) return;

            if (party.Members != null)
            {
                for (int i = 0; i < party.Members.Count; i++)
                    CheckActorDamage(party.Members[i], isEnemy: false);
            }
            CheckActorDamage(party.Beast, isEnemy: true);
        }

        private void CheckActorDamage(Combatant actor, bool isEnemy)
        {
            if (actor == null || actor.GameObject == null)
                return;
            int currentHp = ReadHp(actor);
            if (!lastKnownHp.TryGetValue(actor, out int prevHp))
            {
                lastKnownHp[actor] = currentHp;
                return;
            }
            lastKnownHp[actor] = currentHp;
            int loss = prevHp - currentHp;
            if (loss <= 0)
                return;

            SpriteRenderer visual = FindActiveVisual(actor);
            Vector3 hitPos = visual != null
                ? visual.transform.position + new Vector3(0f, 0.12f, 0f)
                : actor.GameObject.transform.position + new Vector3(0f, 0.12f, 0f);
            Color burstColor = isEnemy
                ? new Color(1f, 0.88f, 0.44f, 1f)
                : new Color(0.98f, 0.34f, 0.28f, 1f);
            float angleDeg = isEnemy ? -28f : 152f;
            float shake = Mathf.Clamp(0.08f + loss * 0.012f, 0.08f, 0.22f);
            TriggerImpactJuice(visual, hitPos, burstColor, angleDeg, shake, isEnemy ? 1f : -1f);
        }

        /// <summary>
        /// Triggers world-space hit flash, volume-conserving squash-and-stretch,
        /// pixel crescent slash + shockwave ring + 10 directional sparks, and
        /// delta-only micro camera shake.
        /// </summary>
        public void TriggerImpactJuice(
            SpriteRenderer targetRenderer,
            Vector3 worldHitPos,
            Color burstColor,
            float slashAngleDeg,
            float cameraShakeIntensity,
            float hitDirX)
        {
            if (worldFxRoot == null)
            {
                worldFxRoot = new GameObject("Role battle atmosphere VFX");
                worldFxRoot.transform.SetParent(transform, false);
            }

            if (targetRenderer != null)
            {
                if (actorJuices.TryGetValue(targetRenderer, out ActorJuiceState existing))
                {
                    targetRenderer.transform.localScale = existing.RestScale;
                    targetRenderer.color = existing.RestColor;
                }
                actorJuices[targetRenderer] = new ActorJuiceState
                {
                    Renderer = targetRenderer,
                    RestColor = targetRenderer.color,
                    RestScale = targetRenderer.transform.localScale,
                    Elapsed = 0f,
                    Duration = 0.26f,
                    HitDirX = hitDirX
                };
            }

            SpawnWorldBurst(worldHitPos, burstColor, slashAngleDeg);

            if (IsFinite(cameraShakeIntensity) && cameraShakeIntensity > 0f)
            {
                shakeElapsed = 0f;
                shakeDuration = 0.14f;
                shakeIntensity = Mathf.Clamp(cameraShakeIntensity, 0.02f, 0.26f);
            }
        }

        private void SpawnWorldBurst(Vector3 pos, Color color, float angleDeg)
        {
            var root = new GameObject("Role hit burst VFX");
            root.transform.SetParent(worldFxRoot.transform, false);
            root.transform.position = pos;

            var slashGo = new GameObject("Slash arc");
            slashGo.transform.SetParent(root.transform, false);
            slashGo.transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            var slashSr = slashGo.AddComponent<SpriteRenderer>();
            slashSr.sprite = SlashSprite();
            slashSr.color = color;
            slashSr.sortingOrder = 34;

            var ringGo = new GameObject("Impact ring");
            ringGo.transform.SetParent(root.transform, false);
            var ringSr = ringGo.AddComponent<SpriteRenderer>();
            ringSr.sprite = ImpactRingSprite();
            ringSr.color = Color.Lerp(color, Color.white, 0.5f);
            ringSr.sortingOrder = 33;

            var sparkTransforms = new Transform[SparksPerHit];
            var sparkRenderers = new SpriteRenderer[SparksPerHit];
            Color sparkTint = Color.Lerp(color, Color.white, 0.55f);
            for (int i = 0; i < SparksPerHit; i++)
            {
                var sparkGo = new GameObject("Hit spark " + i);
                sparkGo.transform.SetParent(root.transform, false);
                var sr = sparkGo.AddComponent<SpriteRenderer>();
                sr.sprite = SparkSprite();
                sr.color = sparkTint;
                sr.sortingOrder = 35;
                sparkTransforms[i] = sparkGo.transform;
                sparkRenderers[i] = sr;
            }

            bursts.Add(new WorldBurstVfx
            {
                Root = root,
                SlashRenderer = slashSr,
                RingRenderer = ringSr,
                SparkTransforms = sparkTransforms,
                SparkRenderers = sparkRenderers,
                BaseColor = color,
                BaseAngleDeg = angleDeg,
                Elapsed = 0f,
                Duration = 0.26f
            });
        }

        public void StepEffects(float dt, float unscaledTime, Camera camera)
        {
            if (!IsFinite(dt) || dt < 0f)
                return;

            // 1. Ambient arena motes.
            for (int i = 0; i < motes.Count; i++)
            {
                AmbientMote m = motes[i];
                if (m.Transform == null || m.Renderer == null)
                    continue;
                float cycle = Mathf.Repeat(m.Phase * 0.15f + unscaledTime * 0.14f * m.Speed, 1f);
                float dx = 0.35f * Mathf.Sin(unscaledTime * m.Speed + m.Phase);
                float dy = (cycle - 0.5f) * 1.6f;
                m.Transform.position = m.Anchor + new Vector3(dx, dy, 0f);
                float env = Mathf.Sin(cycle * Mathf.PI);
                Color c = m.Renderer.color;
                c.a = m.BaseAlpha * env;
                m.Renderer.color = c;
            }

            // 2. Actor squash-and-stretch + pure-white impact flash.
            if (actorJuices.Count > 0)
            {
                var done = new List<SpriteRenderer>();
                foreach (var pair in actorJuices)
                {
                    ActorJuiceState state = pair.Value;
                    if (state.Renderer == null)
                    {
                        done.Add(pair.Key);
                        continue;
                    }
                    state.Elapsed += dt;
                    float t = Mathf.Clamp01(state.Elapsed / state.Duration);
                    Vector2 squash = EvaluateSquashStretch(t);
                    float white = EvaluateWhiteFlash(t);

                    state.Renderer.transform.localScale = new Vector3(
                        state.RestScale.x * squash.x,
                        state.RestScale.y * squash.y,
                        state.RestScale.z);
                    state.Renderer.color = Color.Lerp(state.RestColor, Color.white, white);

                    if (state.Elapsed >= state.Duration)
                    {
                        state.Renderer.transform.localScale = state.RestScale;
                        state.Renderer.color = state.RestColor;
                        done.Add(pair.Key);
                    }
                }
                for (int i = 0; i < done.Count; i++)
                    actorJuices.Remove(done[i]);
            }

            // 3. World-space slash, shockwave ring, and directional pixel sparks.
            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                WorldBurstVfx fx = bursts[i];
                if (fx.Root == null)
                {
                    bursts.RemoveAt(i);
                    continue;
                }
                fx.Elapsed += dt;
                float t = Mathf.Clamp01(fx.Elapsed / fx.Duration);
                float easeOut = 1f - (1f - t) * (1f - t);

                if (fx.SlashRenderer != null)
                {
                    fx.SlashRenderer.transform.localScale = new Vector3(
                        Mathf.Lerp(0.45f, 1.55f, easeOut),
                        Mathf.Lerp(1.15f, 0.55f, t),
                        1f);
                    Color sc = fx.BaseColor;
                    sc.a = 1f - t * t;
                    fx.SlashRenderer.color = sc;
                }
                if (fx.RingRenderer != null)
                {
                    float r = Mathf.Lerp(0.35f, 1.85f, easeOut);
                    fx.RingRenderer.transform.localScale = new Vector3(r, r, 1f);
                    Color rc = fx.RingRenderer.color;
                    rc.a = 0.85f * (1f - t) * (1f - t);
                    fx.RingRenderer.color = rc;
                }
                for (int s = 0; s < fx.SparkTransforms.Length; s++)
                {
                    if (fx.SparkTransforms[s] == null || fx.SparkRenderers[s] == null)
                        continue;
                    float spread = ((s / (float)(fx.SparkTransforms.Length - 1)) - 0.5f) * 150f;
                    float rad = (fx.BaseAngleDeg + spread) * Mathf.Deg2Rad;
                    float dist = (0.75f + 0.55f * Hash(s * 17 + 3)) * easeOut;
                    float drop = 0.28f * t * t;
                    fx.SparkTransforms[s].localPosition = new Vector3(
                        Mathf.Cos(rad) * dist,
                        Mathf.Sin(rad) * dist - drop,
                        0f);
                    Color pc = fx.SparkRenderers[s].color;
                    pc.a = Mathf.Clamp01((1f - t) * 1.2f);
                    fx.SparkRenderers[s].color = pc;
                }

                if (fx.Elapsed >= fx.Duration)
                {
                    RpgPresentationMath.DestroySafe(fx.Root);
                    bursts.RemoveAt(i);
                }
            }

            // 4. Delta-only drift-free micro camera shake.
            UpdateCameraShake(dt, camera);
        }

        private void UpdateCameraShake(float dt, Camera camera)
        {
            if (shakenCamera != null && appliedCameraOffset.sqrMagnitude > 0f)
                shakenCamera.transform.position -= appliedCameraOffset;
            appliedCameraOffset = Vector3.zero;

            if (shakeDuration <= 0f || camera == null)
            {
                shakenCamera = null;
                return;
            }

            shakeElapsed += dt;
            if (shakeElapsed >= shakeDuration)
            {
                shakeDuration = 0f;
                shakeIntensity = 0f;
                shakenCamera = null;
                return;
            }

            float t = Mathf.Clamp01(shakeElapsed / shakeDuration);
            float damp = (1f - t) * (1f - t);
            float ox = Mathf.Sin(shakeElapsed * 92f) * shakeIntensity * damp;
            float oy = Mathf.Cos(shakeElapsed * 118f) * shakeIntensity * 0.65f * damp;
            appliedCameraOffset = new Vector3(ox, oy, 0f);
            shakenCamera = camera;
            shakenCamera.transform.position += appliedCameraOffset;
        }

        public void CleanupEncounterVisuals()
        {
            if (shakenCamera != null && appliedCameraOffset.sqrMagnitude > 0f)
                shakenCamera.transform.position -= appliedCameraOffset;
            appliedCameraOffset = Vector3.zero;
            shakenCamera = null;
            shakeDuration = 0f;

            foreach (var pair in actorJuices)
            {
                ActorJuiceState state = pair.Value;
                if (state.Renderer != null)
                {
                    state.Renderer.transform.localScale = state.RestScale;
                    state.Renderer.color = state.RestColor;
                }
            }
            actorJuices.Clear();

            for (int i = 0; i < bursts.Count; i++)
                RpgPresentationMath.DestroySafe(bursts[i]?.Root);
            bursts.Clear();

            motes.Clear();
            contactShadows.Clear();
            lastKnownHp.Clear();
            turnRingTransform = null;
            turnRingRenderer = null;
            exposedAuraTransform = null;
            exposedAuraRenderer = null;

            RpgPresentationMath.DestroySafe(worldFxRoot);
            worldFxRoot = null;
            attachedToEncounter = false;
        }

        private static int ReadHp(Combatant actor) =>
            actor != null ? actor.Status[OrkPartyBridge.HealthStatusIndex].GetValue() : 0;

        private static SpriteRenderer FindActiveVisual(Combatant actor)
        {
            if (actor == null || actor.GameObject == null)
                return null;
            foreach (SpriteRenderer sr in actor.GameObject.GetComponentsInChildren<SpriteRenderer>())
                if (sr.enabled && sr.color.a > 0f)
                    return sr;
            return null;
        }

        private static float Hash(int i)
        {
            uint x = (uint)(i * 747796405 + 2891336453);
            x = ((x >> (int)((x >> 28) + 4u)) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return (x & 0xFFFFFF) / (float)0x1000000;
        }

        // -------------------------------------------------- 16-PPU pixel sprites

        public static Sprite ContactShadowSprite()
        {
            if (contactShadowSprite != null && contactShadowSprite.texture != null)
                return contactShadowSprite;
            const int w = 16, h = 8;
            var tex = NewPointTexture("RoleVfx_ContactShadow", w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - 7.5f) / 7.2f;
                    float ny = (y - 3.5f) / 3.2f;
                    float d = nx * nx + ny * ny;
                    if (d <= 0.55f)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.95f));
                    else if (d <= 1f)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.48f));
                    else
                        tex.SetPixel(x, y, Color.clear);
                }
            tex.Apply(false, false);
            contactShadowSprite = ToWorldSprite(tex, "RoleVfx_ContactShadow");
            return contactShadowSprite;
        }

        public static Sprite TurnRingSprite()
        {
            if (turnRingSprite != null && turnRingSprite.texture != null)
                return turnRingSprite;
            const int n = 24;
            var tex = NewPointTexture("RoleVfx_TurnRing", n, n);
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - c, dy = y - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 8.8f && r <= 11.2f)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.92f));
                    else if (r >= 7.5f && r < 8.8f)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.35f));
                    else
                        tex.SetPixel(x, y, Color.clear);
                }
            tex.Apply(false, false);
            turnRingSprite = ToWorldSprite(tex, "RoleVfx_TurnRing");
            return turnRingSprite;
        }

        public static Sprite SlashSprite()
        {
            if (slashSprite != null && slashSprite.texture != null)
                return slashSprite;
            const int w = 32, h = 16;
            var tex = NewPointTexture("RoleVfx_Slash", w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    float ny = (y / (float)(h - 1)) * 2f - 1f;
                    float arc = 0.44f * (1f - nx * nx) - 0.14f;
                    float half = 0.36f * Mathf.Pow(Mathf.Clamp01(1f - nx * nx), 0.65f);
                    float dist = Mathf.Abs(ny - arc);
                    if (half > 0.02f && dist <= half)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, dist < half * 0.55f ? 1f : 0.62f));
                    else
                        tex.SetPixel(x, y, Color.clear);
                }
            tex.Apply(false, false);
            slashSprite = ToWorldSprite(tex, "RoleVfx_Slash");
            return slashSprite;
        }

        public static Sprite ImpactRingSprite()
        {
            if (impactRingSprite != null && impactRingSprite.texture != null)
                return impactRingSprite;
            const int n = 24;
            var tex = NewPointTexture("RoleVfx_ImpactRing", n, n);
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - c, dy = y - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 8.6f && r <= 11.1f)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.95f));
                    else
                        tex.SetPixel(x, y, Color.clear);
                }
            tex.Apply(false, false);
            impactRingSprite = ToWorldSprite(tex, "RoleVfx_ImpactRing");
            return impactRingSprite;
        }

        public static Sprite SparkSprite()
        {
            if (sparkSprite != null && sparkSprite.texture != null)
                return sparkSprite;
            const int n = 5;
            var tex = NewPointTexture("RoleVfx_Spark", n, n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int m = Mathf.Abs(x - 2) + Mathf.Abs(y - 2);
                    if (m == 0) tex.SetPixel(x, y, Color.white);
                    else if (m == 1) tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.85f));
                    else if (m == 2 && (x == 2 || y == 2)) tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.42f));
                    else tex.SetPixel(x, y, Color.clear);
                }
            tex.Apply(false, false);
            sparkSprite = ToWorldSprite(tex, "RoleVfx_Spark");
            return sparkSprite;
        }

        public static Sprite DustMoteSprite()
        {
            if (dustMoteSprite != null && dustMoteSprite.texture != null)
                return dustMoteSprite;
            const int n = 3;
            var tex = NewPointTexture("RoleVfx_DustMote", n, n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int m = Mathf.Abs(x - 1) + Mathf.Abs(y - 1);
                    tex.SetPixel(x, y, m == 0 ? Color.white : m == 1 ? new Color(1f, 1f, 1f, 0.45f) : Color.clear);
                }
            tex.Apply(false, false);
            dustMoteSprite = ToWorldSprite(tex, "RoleVfx_DustMote");
            return dustMoteSprite;
        }

        private static Texture2D NewPointTexture(string name, int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
        }

        private static Sprite ToWorldSprite(Texture2D tex, string name)
        {
            var sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                WorldPpu);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        private void OnDestroy()
        {
            CleanupEncounterVisuals();
            if (instance == this)
                instance = null;
        }
    }
}
