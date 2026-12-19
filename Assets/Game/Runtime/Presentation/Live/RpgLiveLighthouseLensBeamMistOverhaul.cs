using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Phase 133: Live on-screen coastal beacon / lighthouse Fresnel lens visual overhaul.
    /// Renders a pixel-snapped warm golden Fresnel lens core, twin sweeping amber sea-beam
    /// shafts, and drifting illuminated sea-spray mist motes when anchored to a beacon lantern.
    /// Dormant until explicitly activated (zero scene-wide renderer scans) and automatically
    /// deactivates if a bound anchor Transform is destroyed or disabled.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveLighthouseLensBeamMistOverhaul : MonoBehaviour
    {
        public const float PixelsPerUnit = 16f;
        public const float PixelStep = 1f / PixelsPerUnit;
        public const int BeamCount = 2;
        public const int MistMoteCount = 5;
        public const float DefaultSweepPeriod = 6.4f;

        private const int BaseSortingOrder = 42;

        private static RpgLiveLighthouseLensBeamMistOverhaul s_instance;
        private static Sprite s_lensCoreSprite;
        private static Sprite s_beamShaftSprite;
        private static Sprite s_mistMoteSprite;

        private readonly List<SpriteRenderer> _beamRenderers = new List<SpriteRenderer>(BeamCount);
        private readonly List<SpriteRenderer> _mistMoteRenderers = new List<SpriteRenderer>(MistMoteCount);

        private SpriteRenderer _lensCoreRenderer;
        private Transform _anchorTransform;
        private bool _hasAnchorTransform;
        private Vector3 _anchorWorldPosition;
        private bool _initialized;
        private bool _active;
        private float _elapsed;
        private float _sweepPeriod = DefaultSweepPeriod;
        private int _sortingOrder = BaseSortingOrder;

        public static RpgLiveLighthouseLensBeamMistOverhaul Instance
        {
            get
            {
                if (s_instance == null && RpgLazyEffectHost.CanCreate)
                {
                    BootstrapLiveInstance();
                }

                return s_instance;
            }
        }
        public bool IsActive => _active;
        public float SweepPhase => _sweepPeriod > 0f ? (_elapsed / _sweepPeriod) % 1f : 0f;
        public SpriteRenderer LensCoreRenderer => _lensCoreRenderer;
        public IReadOnlyList<SpriteRenderer> BeamRenderers => _beamRenderers;
        public IReadOnlyList<SpriteRenderer> MistMoteRenderers => _mistMoteRenderers;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        private static void BootstrapLiveInstance()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (s_instance != null)
            {
                return;
            }

            var host = new GameObject(nameof(RpgLiveLighthouseLensBeamMistOverhaul));
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<RpgLiveLighthouseLensBeamMistOverhaul>();
        }

        private void Awake()
        {
            if (Application.isPlaying && s_instance != null && s_instance != this)
            {
                RpgPresentationMath.DestroySafe(gameObject);
                return;
            }

            if (s_instance == null)
            {
                s_instance = this;
            }
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        private void Update()
        {
            if (!_active)
            {
                return;
            }

            StepEffect(Time.deltaTime);
        }

        public void ActivateOnTransform(Transform lanternAnchor, float sweepPeriod = DefaultSweepPeriod, int sortingOrder = BaseSortingOrder)
        {
            if (lanternAnchor == null || !lanternAnchor.gameObject.activeInHierarchy)
            {
                Deactivate();
                return;
            }

            _anchorTransform = lanternAnchor;
            _hasAnchorTransform = true;
            ActivateInternal(lanternAnchor.position, sweepPeriod, sortingOrder);
        }

        public void ActivateAt(Vector3 lanternWorldPosition, float sweepPeriod = DefaultSweepPeriod, int sortingOrder = BaseSortingOrder)
        {
            _anchorTransform = null;
            _hasAnchorTransform = false;
            ActivateInternal(lanternWorldPosition, sweepPeriod, sortingOrder);
        }

        public void StepEffect(float deltaTime)
        {
            if (!_active)
            {
                return;
            }

            if (_hasAnchorTransform && (_anchorTransform == null || !_anchorTransform.gameObject.activeInHierarchy))
            {
                Deactivate();
                return;
            }

            _elapsed += Mathf.Max(0f, deltaTime);
            if (_anchorTransform != null)
            {
                _anchorWorldPosition = QuantizePosition(_anchorTransform.position);
            }

            ApplyVisualState(_elapsed);
        }

        public void Deactivate()
        {
            _active = false;
            _elapsed = 0f;
            _anchorTransform = null;
            _hasAnchorTransform = false;
            SetRenderersEnabled(false);
        }

        public static Vector3 QuantizePosition(Vector3 position)
        {
            return new Vector3(
                Mathf.Round(position.x * PixelsPerUnit) * PixelStep,
                Mathf.Round(position.y * PixelsPerUnit) * PixelStep,
                position.z);
        }

        public static void ReleaseCachedSprites()
        {
            DestroySpriteAndTexture(ref s_lensCoreSprite);
            DestroySpriteAndTexture(ref s_beamShaftSprite);
            DestroySpriteAndTexture(ref s_mistMoteSprite);
        }

        private void ActivateInternal(Vector3 lanternWorldPosition, float sweepPeriod, int sortingOrder)
        {
            EnsureRenderers();

            _anchorWorldPosition = QuantizePosition(lanternWorldPosition);
            _sweepPeriod = Mathf.Max(0.5f, sweepPeriod);
            _sortingOrder = sortingOrder;
            _elapsed = 0f;
            _active = true;

            ApplyVisualState(0f);
        }

        private void EnsureRenderers()
        {
            if (_initialized && _lensCoreRenderer != null &&
                _beamRenderers.Count == BeamCount && _mistMoteRenderers.Count == MistMoteCount)
            {
                return;
            }

            _beamRenderers.Clear();
            _mistMoteRenderers.Clear();

            EnsureCachedSprites();

            _lensCoreRenderer = CreateChildRenderer("LighthouseFresnelCore", s_lensCoreSprite);

            for (int i = 0; i < BeamCount; i++)
            {
                _beamRenderers.Add(CreateChildRenderer($"LighthouseSeaBeam_{i}", s_beamShaftSprite));
            }

            for (int i = 0; i < MistMoteCount; i++)
            {
                _mistMoteRenderers.Add(CreateChildRenderer($"LighthouseSeaMistMote_{i}", s_mistMoteSprite));
            }

            _initialized = true;
        }

        private SpriteRenderer CreateChildRenderer(string childName, Sprite sprite)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            var sr = child.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.enabled = false;
            return sr;
        }

        private void ApplyVisualState(float elapsed)
        {
            float cycleRad = (elapsed / _sweepPeriod) * Mathf.PI * 2f;
            float pulse = 0.86f + 0.14f * Mathf.Sin(cycleRad * 2f);

            // 1. Warm golden Fresnel lens prism core
            if (_lensCoreRenderer != null)
            {
                _lensCoreRenderer.transform.position = _anchorWorldPosition;
                float coreScale = 0.94f + 0.10f * Mathf.Sin(cycleRad * 2f);
                _lensCoreRenderer.transform.localScale = new Vector3(coreScale, coreScale, 1f);
                _lensCoreRenderer.sortingOrder = _sortingOrder + BeamCount + 1;
                _lensCoreRenderer.color = new Color(1.00f, 0.94f, 0.74f, 0.90f * pulse);
                _lensCoreRenderer.enabled = true;
            }

            // 2. Twin sweeping amber sea-beam shafts fanning across the harbor horizon
            float sweepOffsetDeg = Mathf.Sin(cycleRad) * 14f;
            for (int i = 0; i < _beamRenderers.Count; i++)
            {
                var sr = _beamRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float sideSign = i == 0 ? 1f : -1f;
                float baseAngle = i == 0 ? -8f : 188f;
                float angleDeg = baseAngle + sweepOffsetDeg * sideSign;
                float beamAlpha = (0.34f + 0.14f * Mathf.Sin(cycleRad + i * Mathf.PI)) * pulse;

                Vector3 beamPos = _anchorWorldPosition + new Vector3(sideSign * 2f * PixelStep, 0f, 0f);
                sr.transform.position = QuantizePosition(beamPos);
                sr.transform.rotation = Quaternion.Euler(0f, 0f, angleDeg);
                sr.transform.localScale = new Vector3(1.15f + 0.10f * Mathf.Cos(cycleRad + i), 1f, 1f);
                sr.sortingOrder = _sortingOrder + i;
                sr.color = new Color(1.00f, 0.88f, 0.56f, beamAlpha);
                sr.enabled = true;
            }

            // 3. Drifting sea-spray mist motes catching the warm lantern beam
            for (int i = 0; i < _mistMoteRenderers.Count; i++)
            {
                var sr = _mistMoteRenderers[i];
                if (sr == null)
                {
                    continue;
                }

                float moteT = ((elapsed * (0.28f + i * 0.05f)) + i * 0.21f) % 1f;
                float side = (i % 2 == 0) ? 1f : -1f;
                float distX = side * (6f + moteT * 26f) * PixelStep;
                float driftY = (-2f + Mathf.Sin((moteT * Mathf.PI * 2f) + i) * 3.5f - moteT * 2f) * PixelStep;
                float alpha = Mathf.Sin(moteT * Mathf.PI) * 0.68f;

                sr.transform.position = QuantizePosition(_anchorWorldPosition + new Vector3(distX, driftY, 0f));
                sr.transform.localScale = Vector3.one;
                sr.sortingOrder = _sortingOrder + BeamCount + 2 + i;
                sr.color = new Color(0.98f, 0.95f, 0.80f, alpha);
                sr.enabled = alpha > 0.01f;
            }
        }

        private void SetRenderersEnabled(bool enabledState)
        {
            if (_lensCoreRenderer != null)
            {
                _lensCoreRenderer.enabled = enabledState;
            }

            for (int i = 0; i < _beamRenderers.Count; i++)
            {
                if (_beamRenderers[i] != null)
                {
                    _beamRenderers[i].enabled = enabledState;
                }
            }

            for (int i = 0; i < _mistMoteRenderers.Count; i++)
            {
                if (_mistMoteRenderers[i] != null)
                {
                    _mistMoteRenderers[i].enabled = enabledState;
                }
            }
        }

        private static void EnsureCachedSprites()
        {
            if (s_lensCoreSprite == null)
            {
                s_lensCoreSprite = BuildLensCoreSprite();
            }

            if (s_beamShaftSprite == null)
            {
                s_beamShaftSprite = BuildBeamShaftSprite();
            }

            if (s_mistMoteSprite == null)
            {
                s_mistMoteSprite = BuildMistMoteSprite();
            }
        }

        private static Sprite BuildLensCoreSprite()
        {
            const int size = 10;
            var tex = CreatePointTexture(size, size);
            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float manhattan = Mathf.Abs(x - center) + Mathf.Abs(y - center);
                    if (manhattan <= 1.8f)
                    {
                        pixels[y * size + x] = new Color32(255, 252, 232, 255);
                    }
                    else if (manhattan <= 3.4f)
                    {
                        pixels[y * size + x] = new Color32(255, 224, 138, 210);
                    }
                    else if (manhattan <= 4.6f)
                    {
                        pixels[y * size + x] = new Color32(246, 188, 86, 105);
                    }
                    else
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        private static Sprite BuildBeamShaftSprite()
        {
            const int w = 36;
            const int h = 14;
            var tex = CreatePointTexture(w, h);
            var pixels = new Color32[w * h];
            float halfH = (h - 1) * 0.5f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float coneHalfWidth = Mathf.Lerp(1.6f, halfH, nx);
                    float dy = Mathf.Abs(y - halfH);
                    if (dy <= coneHalfWidth)
                    {
                        float radial = 1f - (dy / Mathf.Max(0.01f, coneHalfWidth));
                        float lengthFade = Mathf.Pow(1f - nx, 1.25f);
                        byte alpha = (byte)Mathf.RoundToInt(220f * radial * lengthFade);
                        pixels[y * w + x] = new Color32(255, 234, 162, alpha);
                    }
                    else
                    {
                        pixels[y * w + x] = new Color32(0, 0, 0, 0);
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.0f, 0.5f), PixelsPerUnit);
        }

        private static Sprite BuildMistMoteSprite()
        {
            const int size = 4;
            var tex = CreatePointTexture(size, size);
            var clear = new Color32(0, 0, 0, 0);
            var center = new Color32(255, 248, 214, 225);
            var edge = new Color32(236, 224, 178, 130);

            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            pixels[1 * size + 1] = center;
            pixels[1 * size + 2] = center;
            pixels[2 * size + 1] = center;
            pixels[2 * size + 2] = center;
            pixels[0 * size + 1] = edge;
            pixels[3 * size + 2] = edge;

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        private static Texture2D CreatePointTexture(int width, int height)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        private static void DestroySpriteAndTexture(ref Sprite sprite)
        {
            if (sprite == null)
            {
                return;
            }

            Texture2D tex = sprite.texture;
            if (Application.isPlaying)
            {
                Destroy(sprite);
                if (tex != null)
                {
                    Destroy(tex);
                }
            }
            else
            {
                DestroyImmediate(sprite);
                if (tex != null)
                {
                    DestroyImmediate(tex);
                }
            }

            sprite = null;
        }
    }
}
