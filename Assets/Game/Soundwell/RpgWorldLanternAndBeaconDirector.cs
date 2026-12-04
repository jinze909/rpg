using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum WorldPropVisualKind
    {
        None,
        LanternLight,
        NpcActor,
        InteractableLandmark
    }

    /// <summary>
    /// Enriches world exploration scenes with organic lantern/brazier warm light halos,
    /// 2-tone pixel ground contact shadows for NPCs, and gently bobbing brass pixel beacons
    /// over interactable landmarks. Keeps all 2D world visuals inside its own isolated root
    /// so existing scene hierarchies and child counts are never mutated.
    /// </summary>
    public sealed class RpgWorldLanternAndBeaconDirector : MonoBehaviour
    {
        private const float ScanInterval = 0.6f;

        private sealed class LanternEntry
        {
            public Transform Target;
            public GameObject VisualObject;
            public RawImage UiImage;
            public SpriteRenderer WorldRenderer;
            public Color BaseColor;
            public Vector3 BaseScale;
            public float Phase;
        }

        private sealed class ShadowEntry
        {
            public Transform Target;
            public GameObject VisualObject;
            public RectTransform UiRect;
            public RectTransform TargetRect;
            public Vector2 UiOffset;
            public Vector3 WorldOffset;
        }

        private sealed class BeaconEntry
        {
            public Transform Target;
            public GameObject VisualObject;
            public RectTransform UiRect;
            public Transform WorldTransform;
            public RawImage UiImage;
            public SpriteRenderer WorldRenderer;
            public Vector2 BaseOffset;
            public float Phase;
        }

        private static RpgWorldLanternAndBeaconDirector _instance;

        private Transform _worldVisualsRoot;
        private Texture2D _lightGlowTexture;
        private Texture2D _contactShadowTexture;
        private Texture2D _beaconDiamondTexture;
        private Sprite _lightGlowSprite;
        private Sprite _contactShadowSprite;
        private Sprite _beaconDiamondSprite;

        private readonly HashSet<int> _registeredIds = new HashSet<int>();
        private readonly List<LanternEntry> _lanterns = new List<LanternEntry>();
        private readonly List<ShadowEntry> _shadows = new List<ShadowEntry>();
        private readonly List<BeaconEntry> _beacons = new List<BeaconEntry>();

        private float _elapsed;
        private float _scanTimer;

        public int TrackedLightCount => _lanterns.Count;
        public int TrackedNpcShadowCount => _shadows.Count;
        public int TrackedBeaconCount => _beacons.Count;
        public Texture2D LightGlowTexture => _lightGlowTexture;
        public Texture2D ContactShadowTexture => _contactShadowTexture;
        public Texture2D BeaconDiamondTexture => _beaconDiamondTexture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgWorldLanternAndBeaconDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgWorldLanternAndBeaconDirector>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this && Application.isPlaying)
            {
                UnityEngine.Object.Destroy(gameObject);
                return;
            }

            if (Application.isPlaying)
            {
                _instance = this;
            }
        }

        private void OnDestroy()
        {
            CleanupAll();
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);
            _scanTimer -= dt;
            if (_scanTimer <= 0f)
            {
                _scanTimer = ScanInterval;
                ScanActiveWorldScene();
            }

            StepEffects(dt);
        }

        public static WorldPropVisualKind ClassifyObjectName(string objectName)
        {
            if (string.IsNullOrWhiteSpace(objectName))
            {
                return WorldPropVisualKind.None;
            }

            string lower = objectName.Trim().ToLowerInvariant();
            if (lower.Contains("hero") || lower.Contains("player") || lower.Contains("camera") ||
                lower.Contains("canvas") || lower.Contains("director") || lower.Contains("shadow") ||
                lower.Contains("beacon") || lower.Contains("glow") || lower.Contains("vfx") ||
                lower.Contains("overlay") || lower.Contains("hud") || lower.Contains("ui_") ||
                lower.Contains("toast") || lower.Contains("banner") || lower.Contains("backdrop"))
            {
                return WorldPropVisualKind.None;
            }

            if (lower.Contains("lantern") || lower.Contains("torch") || lower.Contains("lamp") ||
                lower.Contains("brazier") || lower.Contains("campfire") || lower.Contains("hearth") ||
                lower.Contains("candle"))
            {
                return WorldPropVisualKind.LanternLight;
            }

            if (lower.Contains("interact") || lower.Contains("signpost") || lower.Contains("notice") ||
                lower.Contains("chest") || lower.Contains("shrine") || lower.Contains("bell") ||
                lower.Contains("surveyor"))
            {
                return WorldPropVisualKind.InteractableLandmark;
            }

            if (lower.Contains("npc") || lower.Contains("villager") || lower.Contains("guard") ||
                lower.Contains("merchant") || lower.Contains("elder") || lower.Contains("watchman"))
            {
                return WorldPropVisualKind.NpcActor;
            }

            return WorldPropVisualKind.None;
        }

        public void EnsureAssetsBuilt()
        {
            if (_worldVisualsRoot == null)
            {
                var container = new GameObject("WorldLanternAndBeaconVisuals");
                container.transform.SetParent(transform, false);
                _worldVisualsRoot = container.transform;
            }

            if (_lightGlowTexture == null)
            {
                _lightGlowTexture = BuildWarmGlowTexture(32);
                _lightGlowSprite = Sprite.Create(
                    _lightGlowTexture,
                    new Rect(0f, 0f, _lightGlowTexture.width, _lightGlowTexture.height),
                    new Vector2(0.5f, 0.5f),
                    16f);
            }

            if (_contactShadowTexture == null)
            {
                _contactShadowTexture = BuildTwoToneShadowTexture(16, 8);
                _contactShadowSprite = Sprite.Create(
                    _contactShadowTexture,
                    new Rect(0f, 0f, _contactShadowTexture.width, _contactShadowTexture.height),
                    new Vector2(0.5f, 0.5f),
                    16f);
            }

            if (_beaconDiamondTexture == null)
            {
                _beaconDiamondTexture = BuildPixelBeaconTexture();
                _beaconDiamondSprite = Sprite.Create(
                    _beaconDiamondTexture,
                    new Rect(0f, 0f, _beaconDiamondTexture.width, _beaconDiamondTexture.height),
                    new Vector2(0.5f, 0.5f),
                    16f);
            }
        }

        public bool RegisterProp(GameObject target, WorldPropVisualKind kind)
        {
            if (target == null || kind == WorldPropVisualKind.None)
            {
                return false;
            }

            int id = target.GetInstanceID();
            if (_registeredIds.Contains(id))
            {
                return false;
            }

            EnsureAssetsBuilt();
            _registeredIds.Add(id);

            float phase = (Mathf.Abs(id) % 97) * 0.13f;
            var targetRect = target.GetComponent<RectTransform>();
            var targetSprite = target.GetComponent<SpriteRenderer>();

            switch (kind)
            {
                case WorldPropVisualKind.LanternLight:
                    AttachLanternGlow(target.transform, targetRect, targetSprite, phase);
                    return true;

                case WorldPropVisualKind.NpcActor:
                    AttachContactShadow(target.transform, targetRect, targetSprite);
                    return true;

                case WorldPropVisualKind.InteractableLandmark:
                    AttachContactShadow(target.transform, targetRect, targetSprite);
                    AttachOverheadBeacon(target.transform, targetRect, targetSprite, phase);
                    return true;

                default:
                    return false;
            }
        }

        public void StepEffects(float deltaTime)
        {
            _elapsed += Mathf.Max(0f, deltaTime);

            for (int i = _lanterns.Count - 1; i >= 0; i--)
            {
                LanternEntry entry = _lanterns[i];
                if (entry.Target == null || entry.VisualObject == null)
                {
                    if (entry.VisualObject != null) DestroySafe(entry.VisualObject);
                    _lanterns.RemoveAt(i);
                    continue;
                }

                bool active = entry.Target.gameObject.activeInHierarchy;
                if (entry.VisualObject.activeSelf != active)
                {
                    entry.VisualObject.SetActive(active);
                }

                if (!active)
                {
                    continue;
                }

                if (entry.WorldRenderer != null)
                {
                    entry.VisualObject.transform.position = entry.Target.position;
                }

                float flicker = 1f + 0.08f * Mathf.Sin(_elapsed * 3.7f + entry.Phase)
                                   + 0.04f * Mathf.Sin(_elapsed * 7.3f + entry.Phase * 1.7f);
                entry.VisualObject.transform.localScale = entry.BaseScale * (0.96f + 0.04f * flicker);

                Color c = entry.BaseColor;
                c.a = Mathf.Clamp01(entry.BaseColor.a * flicker);
                if (entry.UiImage != null) entry.UiImage.color = c;
                if (entry.WorldRenderer != null) entry.WorldRenderer.color = c;
            }

            for (int i = _shadows.Count - 1; i >= 0; i--)
            {
                ShadowEntry entry = _shadows[i];
                if (entry.Target == null || entry.VisualObject == null)
                {
                    if (entry.VisualObject != null) DestroySafe(entry.VisualObject);
                    _shadows.RemoveAt(i);
                    continue;
                }

                bool active = entry.Target.gameObject.activeInHierarchy;
                if (entry.VisualObject.activeSelf != active)
                {
                    entry.VisualObject.SetActive(active);
                }

                if (!active)
                {
                    continue;
                }

                if (entry.UiRect != null && entry.TargetRect != null)
                {
                    entry.UiRect.anchoredPosition = entry.TargetRect.anchoredPosition + entry.UiOffset;
                }
                else
                {
                    entry.VisualObject.transform.position = entry.Target.position + entry.WorldOffset;
                }
            }

            for (int i = _beacons.Count - 1; i >= 0; i--)
            {
                BeaconEntry entry = _beacons[i];
                if (entry.Target == null || entry.VisualObject == null)
                {
                    if (entry.VisualObject != null) DestroySafe(entry.VisualObject);
                    _beacons.RemoveAt(i);
                    continue;
                }

                bool active = entry.Target.gameObject.activeInHierarchy;
                if (entry.VisualObject.activeSelf != active)
                {
                    entry.VisualObject.SetActive(active);
                }

                if (!active)
                {
                    continue;
                }

                float bob = Mathf.Sin(_elapsed * 3.2f + entry.Phase);
                float pulse = 0.72f + 0.28f * (0.5f + 0.5f * Mathf.Sin(_elapsed * 4.4f + entry.Phase));
                Color c = new Color(1.00f, 0.87f, 0.48f, pulse);

                if (entry.UiRect != null)
                {
                    entry.UiRect.anchoredPosition = entry.BaseOffset + new Vector2(0f, bob * 3.5f);
                }
                else if (entry.WorldTransform != null)
                {
                    entry.WorldTransform.position = entry.Target.position + new Vector3(entry.BaseOffset.x, entry.BaseOffset.y + bob * 0.12f, 0f);
                }

                if (entry.UiImage != null) entry.UiImage.color = c;
                if (entry.WorldRenderer != null) entry.WorldRenderer.color = c;
            }
        }

        public void CleanupAll()
        {
            for (int i = 0; i < _lanterns.Count; i++)
            {
                if (_lanterns[i].VisualObject != null) DestroySafe(_lanterns[i].VisualObject);
            }

            for (int i = 0; i < _shadows.Count; i++)
            {
                if (_shadows[i].VisualObject != null) DestroySafe(_shadows[i].VisualObject);
            }

            for (int i = 0; i < _beacons.Count; i++)
            {
                if (_beacons[i].VisualObject != null) DestroySafe(_beacons[i].VisualObject);
            }

            _lanterns.Clear();
            _shadows.Clear();
            _beacons.Clear();
            _registeredIds.Clear();

            if (_worldVisualsRoot != null)
            {
                DestroySafe(_worldVisualsRoot.gameObject);
                _worldVisualsRoot = null;
            }

            DestroyAssetSafe(ref _lightGlowSprite);
            DestroyAssetSafe(ref _contactShadowSprite);
            DestroyAssetSafe(ref _beaconDiamondSprite);
            DestroyAssetSafe(ref _lightGlowTexture);
            DestroyAssetSafe(ref _contactShadowTexture);
            DestroyAssetSafe(ref _beaconDiamondTexture);
        }

        private void ScanActiveWorldScene()
        {
            bool hasWorld = false;
            bool blocked = false;

            var behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb == null || !mb.isActiveAndEnabled || !mb.gameObject.activeInHierarchy)
                {
                    continue;
                }

                string typeName = mb.GetType().Name;
                if (string.Equals(typeName, "SoundwellTitleBackdrop", StringComparison.Ordinal) ||
                    string.Equals(typeName, "SoundwellEntrance", StringComparison.Ordinal) ||
                    string.Equals(typeName, "OrkRoleEncounter", StringComparison.Ordinal) ||
                    string.Equals(typeName, "RoleCombatView", StringComparison.Ordinal) ||
                    string.Equals(typeName, "WhitewaterBridgeDefenseDirector", StringComparison.Ordinal))
                {
                    blocked = true;
                    break;
                }

                if (string.Equals(typeName, "RpgStageWorld", StringComparison.Ordinal) ||
                    string.Equals(typeName, "RpgLargeMapChunkRenderer", StringComparison.Ordinal) ||
                    string.Equals(typeName, "RpgHeroWalkCycle", StringComparison.Ordinal))
                {
                    hasWorld = true;
                }
            }

            if (!hasWorld || blocked)
            {
                return;
            }

            var renderers = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer sr = renderers[i];
                if (sr == null || !sr.gameObject.activeInHierarchy ||
                    sr.gameObject.hideFlags != HideFlags.None || !sr.gameObject.scene.IsValid())
                {
                    continue;
                }

                WorldPropVisualKind kind = ClassifyObjectName(sr.gameObject.name);
                if (kind != WorldPropVisualKind.None)
                {
                    RegisterProp(sr.gameObject, kind);
                }
            }
        }

        private void AttachLanternGlow(Transform target, RectTransform targetRect, SpriteRenderer targetSprite, float phase)
        {
            Color glowColor = new Color(1.00f, 0.76f, 0.36f, 0.42f);
            if (targetRect != null)
            {
                var go = new GameObject("WorldLanternGlow", typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(target, false);
                var rect = go.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(72f, 72f);
                rect.anchoredPosition = Vector2.zero;

                var img = go.GetComponent<RawImage>();
                img.texture = _lightGlowTexture;
                img.color = glowColor;
                img.raycastTarget = false;

                _lanterns.Add(new LanternEntry
                {
                    Target = target,
                    VisualObject = go,
                    UiImage = img,
                    BaseColor = glowColor,
                    BaseScale = Vector3.one,
                    Phase = phase
                });
            }
            else
            {
                var go = new GameObject("WorldLanternGlow", typeof(SpriteRenderer));
                go.transform.SetParent(_worldVisualsRoot, false);
                go.transform.position = target.position;
                go.transform.localScale = new Vector3(1.6f, 1.6f, 1f);

                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = _lightGlowSprite;
                sr.color = glowColor;
                sr.sortingOrder = targetSprite != null ? targetSprite.sortingOrder + 1 : 5;

                _lanterns.Add(new LanternEntry
                {
                    Target = target,
                    VisualObject = go,
                    WorldRenderer = sr,
                    BaseColor = glowColor,
                    BaseScale = go.transform.localScale,
                    Phase = phase
                });
            }
        }

        private void AttachContactShadow(Transform target, RectTransform targetRect, SpriteRenderer targetSprite)
        {
            Color shadowTint = new Color(0.06f, 0.08f, 0.14f, 0.58f);
            if (targetRect != null && target.parent != null)
            {
                var go = new GameObject("NpcContactShadow", typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(target.parent, false);
                int targetIndex = target.GetSiblingIndex();
                go.transform.SetSiblingIndex(targetIndex);

                var rect = go.GetComponent<RectTransform>();
                rect.anchorMin = targetRect.anchorMin;
                rect.anchorMax = targetRect.anchorMax;
                rect.pivot = new Vector2(0.5f, 0.5f);
                float width = Mathf.Max(20f, targetRect.sizeDelta.x * 0.72f);
                float height = Mathf.Max(8f, width * 0.36f);
                rect.sizeDelta = new Vector2(width, height);

                Vector2 offset = new Vector2(0f, -Mathf.Max(10f, targetRect.sizeDelta.y * 0.42f));
                rect.anchoredPosition = targetRect.anchoredPosition + offset;

                var img = go.GetComponent<RawImage>();
                img.texture = _contactShadowTexture;
                img.color = shadowTint;
                img.raycastTarget = false;

                _shadows.Add(new ShadowEntry
                {
                    Target = target,
                    VisualObject = go,
                    UiRect = rect,
                    TargetRect = targetRect,
                    UiOffset = offset
                });
            }
            else
            {
                var go = new GameObject("NpcContactShadow", typeof(SpriteRenderer));
                go.transform.SetParent(_worldVisualsRoot, false);
                Vector3 worldOffset = new Vector3(0f, -0.42f, 0f);
                go.transform.position = target.position + worldOffset;
                go.transform.localScale = new Vector3(0.95f, 0.95f, 1f);

                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = _contactShadowSprite;
                sr.color = shadowTint;
                sr.sortingOrder = targetSprite != null ? targetSprite.sortingOrder - 1 : -1;

                _shadows.Add(new ShadowEntry
                {
                    Target = target,
                    VisualObject = go,
                    WorldOffset = worldOffset
                });
            }
        }

        private void AttachOverheadBeacon(Transform target, RectTransform targetRect, SpriteRenderer targetSprite, float phase)
        {
            Color beaconColor = new Color(1.00f, 0.87f, 0.48f, 0.92f);
            if (targetRect != null)
            {
                var go = new GameObject("InteractablePixelBeacon", typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(target, false);
                var rect = go.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(14f, 14f);
                Vector2 baseOffset = new Vector2(0f, Mathf.Max(24f, targetRect.sizeDelta.y * 0.65f));
                rect.anchoredPosition = baseOffset;

                var img = go.GetComponent<RawImage>();
                img.texture = _beaconDiamondTexture;
                img.color = beaconColor;
                img.raycastTarget = false;

                _beacons.Add(new BeaconEntry
                {
                    Target = target,
                    VisualObject = go,
                    UiRect = rect,
                    UiImage = img,
                    BaseOffset = baseOffset,
                    Phase = phase
                });
            }
            else
            {
                var go = new GameObject("InteractablePixelBeacon", typeof(SpriteRenderer));
                go.transform.SetParent(_worldVisualsRoot, false);
                Vector2 baseOffset = new Vector2(0f, 0.95f);
                go.transform.position = target.position + new Vector3(baseOffset.x, baseOffset.y, 0f);

                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = _beaconDiamondSprite;
                sr.color = beaconColor;
                sr.sortingOrder = targetSprite != null ? targetSprite.sortingOrder + 2 : 6;

                _beacons.Add(new BeaconEntry
                {
                    Target = target,
                    VisualObject = go,
                    WorldTransform = go.transform,
                    WorldRenderer = sr,
                    BaseOffset = baseOffset,
                    Phase = phase
                });
            }
        }

        private static Texture2D BuildWarmGlowTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgWorldLantern_WarmGlow"
            };

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float alpha = Mathf.Clamp01(1f - dist);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha * alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildTwoToneShadowTexture(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgWorldNpc_ContactShadow"
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float ny = (y / (float)(height - 1)) * 2f - 1f;
                for (int x = 0; x < width; x++)
                {
                    float nx = (x / (float)(width - 1)) * 2f - 1f;
                    float ellipse = nx * nx + ny * ny;
                    float alpha = ellipse <= 0.42f ? 1.0f : (ellipse <= 0.88f ? 0.55f : 0f);
                    pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildPixelBeaconTexture()
        {
            const int size = 7;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgWorldInteractable_BeaconDiamond"
            };

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dist = Mathf.Abs(x - 3) + Mathf.Abs(y - 3);
                    if (dist <= 1)
                    {
                        pixels[y * size + x] = new Color(1f, 0.98f, 0.86f, 1f);
                    }
                    else if (dist == 2)
                    {
                        pixels[y * size + x] = new Color(1f, 0.85f, 0.42f, 1f);
                    }
                    else if (dist == 3)
                    {
                        pixels[y * size + x] = new Color(0.45f, 0.30f, 0.12f, 0.85f);
                    }
                    else
                    {
                        pixels[y * size + x] = new Color(1f, 1f, 1f, 0f);
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static void DestroyAssetSafe<T>(ref T asset) where T : UnityEngine.Object
        {
            if (asset == null)
            {
                return;
            }

            DestroySafe(asset);
            asset = null;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(obj);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }
    }
}
