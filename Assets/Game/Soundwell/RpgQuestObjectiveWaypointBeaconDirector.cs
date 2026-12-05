using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    public enum RpgQuestWaypointPreset
    {
        MainStoryBeacon = 0,
        SideBountyMarker = 1,
        UrgentRescueFlare = 2,
    }

    /// <summary>
    /// Standalone non-blocking pixel-art quest objective waypoint beacon with
    /// vertical light spire, ground pulse halo, and bobbing diamond crest.
    /// Inactive when idle so smoke captures remain untouched.
    /// </summary>
    public sealed class RpgQuestObjectiveWaypointBeaconDirector : IDisposable
    {
        public const int DefaultSortingOrder = 159;
        public const int LayerCount = 3;

        private readonly GameObject _rootObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _rootRect;
        private readonly RectTransform _haloRect;
        private readonly Image _haloImage;
        private readonly RectTransform _beamRect;
        private readonly Image _beamImage;
        private readonly RectTransform _crestRect;
        private readonly Image _crestImage;
        private readonly Texture2D _haloTexture;
        private readonly Texture2D _beamTexture;
        private readonly Texture2D _crestTexture;
        private readonly Sprite _haloSprite;
        private readonly Sprite _beamSprite;
        private readonly Sprite _crestSprite;

        private bool _disposed;
        private float _elapsed;
        private float _intensity = 1f;
        private Vector2 _waypointAnchor = new Vector2(0.5f, 0.35f);

        public Canvas OverlayCanvas => _canvas;
        public bool IsActive { get; private set; }
        public RpgQuestWaypointPreset ActivePreset { get; private set; }

        public RpgQuestObjectiveWaypointBeaconDirector(Transform parent = null, int sortingOrder = DefaultSortingOrder)
        {
            _rootObject = new GameObject("RpgQuestObjectiveWaypointBeaconDirector", typeof(RectTransform));
            if (parent != null)
            {
                _rootObject.transform.SetParent(parent, false);
            }

            _rootRect = _rootObject.GetComponent<RectTransform>();
            _rootRect.anchorMin = Vector2.zero;
            _rootRect.anchorMax = Vector2.one;
            _rootRect.offsetMin = Vector2.zero;
            _rootRect.offsetMax = Vector2.zero;

            _canvas = _rootObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = sortingOrder;
            _canvas.pixelPerfect = true;

            _haloTexture = CreateGroundHaloTexture();
            _beamTexture = CreateLightBeamTexture();
            _crestTexture = CreateDiamondCrestTexture();

            _haloSprite = Sprite.Create(_haloTexture, new Rect(0f, 0f, _haloTexture.width, _haloTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _beamSprite = Sprite.Create(_beamTexture, new Rect(0f, 0f, _beamTexture.width, _beamTexture.height), new Vector2(0.5f, 0.5f), 16f);
            _crestSprite = Sprite.Create(_crestTexture, new Rect(0f, 0f, _crestTexture.width, _crestTexture.height), new Vector2(0.5f, 0.5f), 16f);

            _haloImage = CreateLayerImage("WaypointGroundHalo", _haloSprite);
            _haloRect = _haloImage.rectTransform;

            _beamImage = CreateLayerImage("WaypointLightBeam", _beamSprite);
            _beamRect = _beamImage.rectTransform;

            _crestImage = CreateLayerImage("WaypointDiamondCrest", _crestSprite);
            _crestRect = _crestImage.rectTransform;

            _rootObject.SetActive(false);
        }

        public void ShowWaypoint(RpgQuestWaypointPreset preset, Vector2 normalizedAnchor, float intensity = 1f)
        {
            if (_disposed)
            {
                return;
            }

            ActivePreset = preset;
            _waypointAnchor = new Vector2(
                Mathf.Clamp(normalizedAnchor.x, 0.08f, 0.92f),
                Mathf.Clamp(normalizedAnchor.y, 0.10f, 0.72f));
            _intensity = Mathf.Clamp(intensity, 0.2f, 1.5f);
            IsActive = true;
            _elapsed = 0f;

            if (!_rootObject.activeSelf)
            {
                _rootObject.SetActive(true);
            }

            Step(0f, null);
        }

        public void Step(float deltaTime, Vector2? viewportSize = null)
        {
            if (_disposed || !IsActive)
            {
                return;
            }

            if (deltaTime > 0f)
            {
                _elapsed += Mathf.Min(deltaTime, 0.25f);
            }

            Vector2 size = ResolveViewportSize(viewportSize);
            bool narrowPortrait = size.x < size.y * 0.72f;
            float unitScale = narrowPortrait
                ? Mathf.Clamp(size.x / 320f, 0.75f, 1.15f)
                : Mathf.Clamp(size.y / 360f, 0.85f, 1.80f);

            GetPresetStyle(ActivePreset, out Color beamColor, out Color crestColor, out float bobFreq);

            float marginX = Mathf.Clamp(size.x * 0.08f, 16f, 48f);
            float marginY = Mathf.Clamp(size.y * 0.08f, 18f, 48f);
            float baseX = Mathf.Clamp(_waypointAnchor.x * size.x, marginX, size.x - marginX);
            float baseY = Mathf.Clamp(_waypointAnchor.y * size.y, marginY, size.y - marginY);

            float wave = Mathf.Sin(_elapsed * bobFreq);
            float pulse = 0.5f + 0.5f * wave;
            float alphaScale = Mathf.Clamp01(_intensity);

            float haloW = Mathf.Round(24f * unitScale * (0.90f + 0.22f * pulse));
            float haloH = Mathf.Max(4f, Mathf.Round(10f * unitScale * (0.90f + 0.18f * pulse)));
            _haloRect.sizeDelta = new Vector2(haloW, haloH);
            _haloRect.anchoredPosition = new Vector2(Mathf.Round(baseX), Mathf.Round(baseY));

            Color resolvedHalo = beamColor;
            resolvedHalo.a = Mathf.Clamp01(0.55f * (0.72f + 0.28f * pulse) * alphaScale);
            _haloImage.color = resolvedHalo;

            float beamW = Mathf.Max(4f, Mathf.Round(10f * unitScale * (0.92f + 0.12f * pulse)));
            float beamH = Mathf.Round(Mathf.Min(size.y * 0.36f, 72f * unitScale));
            float beamY = Mathf.Clamp(baseY + beamH * 0.5f, 12f, size.y - 12f);
            _beamRect.sizeDelta = new Vector2(beamW, beamH);
            _beamRect.anchoredPosition = new Vector2(Mathf.Round(baseX), Mathf.Round(beamY));

            Color resolvedBeam = beamColor;
            resolvedBeam.a = Mathf.Clamp01(beamColor.a * (0.76f + 0.24f * pulse) * alphaScale);
            _beamImage.color = resolvedBeam;

            float crestPx = Mathf.Max(8f, Mathf.Round(12f * unitScale));
            float bobPx = wave * 5f * unitScale;
            float crestY = Mathf.Clamp(baseY + beamH + 8f * unitScale + bobPx, 12f, size.y - 12f);
            _crestRect.sizeDelta = new Vector2(crestPx, crestPx);
            _crestRect.anchoredPosition = new Vector2(Mathf.Round(baseX), Mathf.Round(crestY));

            Color resolvedCrest = crestColor;
            resolvedCrest.a = Mathf.Clamp01(crestColor.a * alphaScale);
            _crestImage.color = resolvedCrest;
        }

        public void Hide()
        {
            if (_disposed)
            {
                return;
            }

            IsActive = false;
            if (_rootObject != null && _rootObject.activeSelf)
            {
                _rootObject.SetActive(false);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            IsActive = false;

            DestroyAsset(_haloSprite);
            DestroyAsset(_beamSprite);
            DestroyAsset(_crestSprite);
            DestroyAsset(_haloTexture);
            DestroyAsset(_beamTexture);
            DestroyAsset(_crestTexture);

            if (_rootObject != null)
            {
                DestroyAsset(_rootObject);
            }
        }

        private Image CreateLayerImage(string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_rootObject.transform, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);

            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = false;
            image.raycastTarget = false;
            return image;
        }

        private Vector2 ResolveViewportSize(Vector2? viewportSize)
        {
            if (viewportSize.HasValue && viewportSize.Value.x > 1f && viewportSize.Value.y > 1f)
            {
                return viewportSize.Value;
            }

            if (_rootRect != null && _rootRect.rect.width > 1f && _rootRect.rect.height > 1f)
            {
                return _rootRect.rect.size;
            }

            return new Vector2(Mathf.Max(320f, Screen.width), Mathf.Max(180f, Screen.height));
        }

        private static void GetPresetStyle(
            RpgQuestWaypointPreset preset,
            out Color beam,
            out Color crest,
            out float bobFreq)
        {
            switch (preset)
            {
                case RpgQuestWaypointPreset.SideBountyMarker:
                    beam = new Color(0.42f, 0.90f, 0.96f, 0.52f);
                    crest = new Color(0.84f, 0.98f, 1.00f, 0.96f);
                    bobFreq = 4.2f;
                    break;
                case RpgQuestWaypointPreset.UrgentRescueFlare:
                    beam = new Color(1.00f, 0.42f, 0.36f, 0.58f);
                    crest = new Color(1.00f, 0.84f, 0.56f, 0.98f);
                    bobFreq = 7.4f;
                    break;
                default:
                    beam = new Color(1.00f, 0.82f, 0.36f, 0.56f);
                    crest = new Color(1.00f, 0.96f, 0.72f, 0.98f);
                    bobFreq = 5.0f;
                    break;
            }
        }

        private static Texture2D CreateGroundHaloTexture()
        {
            const int width = 12;
            const int height = 6;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgQuestWaypointHaloTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            float cx = (width - 1) * 0.5f;
            float cy = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x - cx) / 5.2f;
                    float ny = (y - cy) / 2.4f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    if (d <= 0.65f)
                    {
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, 0.45f));
                    }
                    else if (d <= 1.02f)
                    {
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, 0.90f));
                    }
                    else
                    {
                        texture.SetPixel(x, y, clear);
                    }
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateLightBeamTexture()
        {
            const int width = 6;
            const int height = 16;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgQuestWaypointBeamTex",
            };

            for (int y = 0; y < height; y++)
            {
                float verticalFade = 1f - (y / (float)(height - 1)) * 0.85f;
                for (int x = 0; x < width; x++)
                {
                    float centerMask = (x == 2 || x == 3) ? 1.0f : ((x == 1 || x == 4) ? 0.55f : 0.20f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, verticalFade * centerMask));
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D CreateDiamondCrestTexture()
        {
            const int size = 9;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgQuestWaypointCrestTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color core = new Color(1f, 1f, 1f, 1.0f);
            Color rim = new Color(1f, 1f, 1f, 0.65f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int manhattan = Mathf.Abs(x - 4) + Mathf.Abs(y - 4);
                    if (manhattan <= 2)
                    {
                        texture.SetPixel(x, y, core);
                    }
                    else if (manhattan == 3 || manhattan == 4)
                    {
                        texture.SetPixel(x, y, rim);
                    }
                    else
                    {
                        texture.SetPixel(x, y, clear);
                    }
                }
            }

            texture.Apply(false, false);
            return texture;
        }

        private static void DestroyAsset(UnityEngine.Object asset)
        {
            if (asset == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(asset);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }
    }
}
