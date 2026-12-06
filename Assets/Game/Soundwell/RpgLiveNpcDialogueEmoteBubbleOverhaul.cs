using System;
using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// Live on-screen pixel-art NPC/character overhead emote speech bubble
    /// (Alert !, Question ?, Heart, Ellipsis ..., Sparkle) rendered via URP 2D SpriteRenderers
    /// with 1/16 world-unit pixel snapping. Dormant until triggered via TriggerEmote.
    /// </summary>
    public sealed class RpgLiveNpcDialogueEmoteBubbleOverhaul : MonoBehaviour
    {
        public enum EmoteKind
        {
            Alert = 0,
            Question = 1,
            Heart = 2,
            Ellipsis = 3,
            Sparkle = 4
        }

        private const float PixelsPerUnit = 16f;
        private const float DefaultDuration = 1.6f;
        private const float PopDuration = 0.18f;
        private const float FadeOutDuration = 0.25f;
        private const int BubbleSortingOrder = 1320;
        private const int GlyphSortingOrder = 1321;

        private static RpgLiveNpcDialogueEmoteBubbleOverhaul s_instance;
        private static Sprite s_bubbleSprite;
        private static Texture2D s_bubbleTexture;
        private static readonly Sprite[] s_glyphSprites = new Sprite[5];
        private static readonly Texture2D[] s_glyphTextures = new Texture2D[5];

        private SpriteRenderer _bubbleRenderer;
        private SpriteRenderer _glyphRenderer;
        private Vector3 _anchorWorldPos;
        private EmoteKind _activeKind;
        private float _elapsed;
        private float _duration;
        private bool _isPlayingEmote;

        public static RpgLiveNpcDialogueEmoteBubbleOverhaul Instance => s_instance;
        public bool IsPlayingEmote => _isPlayingEmote;
        public EmoteKind ActiveKind => _activeKind;
        public SpriteRenderer BubbleRenderer => _bubbleRenderer;
        public SpriteRenderer GlyphRenderer => _glyphRenderer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_instance = null;
            ReleaseCachedSprites();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapAfterSceneLoad()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            EnsureRuntimeInstance();
        }

        public static RpgLiveNpcDialogueEmoteBubbleOverhaul EnsureRuntimeInstance()
        {
            if (!Application.isPlaying)
            {
                return null;
            }

            if (s_instance != null)
            {
                return s_instance;
            }

            var go = new GameObject("RpgLiveNpcDialogueEmoteBubbleOverhaul");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RpgLiveNpcDialogueEmoteBubbleOverhaul>();
            return s_instance;
        }

        public static bool TriggerEmoteGlobal(Vector3 worldPos, EmoteKind kind, float duration = DefaultDuration)
        {
            var instance = EnsureRuntimeInstance();
            if (instance == null)
            {
                return false;
            }

            instance.TriggerEmote(worldPos, kind, duration);
            return true;
        }

        public static void ClearEmoteGlobal()
        {
            if (s_instance != null)
            {
                s_instance.ClearEmote();
            }
        }

        public void TriggerEmote(Vector3 worldPos, EmoteKind kind, float duration = DefaultDuration)
        {
            EnsureRenderers();
            _anchorWorldPos = worldPos;
            _activeKind = kind;
            _duration = Mathf.Max(0.45f, duration);
            _elapsed = 0f;
            _isPlayingEmote = true;

            _bubbleRenderer.sprite = GetOrCreateBubbleSprite();
            _glyphRenderer.sprite = GetOrCreateGlyphSprite(kind);
            _bubbleRenderer.enabled = true;
            _glyphRenderer.enabled = true;

            ApplyVisualFrame(0f);
        }

        public void ClearEmote()
        {
            _isPlayingEmote = false;
            _elapsed = 0f;
            if (_bubbleRenderer != null)
            {
                _bubbleRenderer.enabled = false;
            }

            if (_glyphRenderer != null)
            {
                _glyphRenderer.enabled = false;
            }
        }

        public void StepSimulation(float deltaTime)
        {
            if (!_isPlayingEmote || deltaTime < 0f)
            {
                return;
            }

            _elapsed += deltaTime;
            if (_elapsed >= _duration)
            {
                ClearEmote();
                return;
            }

            ApplyVisualFrame(_elapsed);
        }

        private void Awake()
        {
            if (s_instance == null)
            {
                s_instance = this;
            }

            EnsureRenderers();
            ClearEmote();
        }

        private void Update()
        {
            if (_isPlayingEmote)
            {
                StepSimulation(Time.deltaTime);
            }
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        private void EnsureRenderers()
        {
            if (_bubbleRenderer == null)
            {
                var bubbleGo = new GameObject("EmoteBubbleFrame");
                bubbleGo.transform.SetParent(transform, false);
                _bubbleRenderer = bubbleGo.AddComponent<SpriteRenderer>();
                _bubbleRenderer.sortingOrder = BubbleSortingOrder;
                _bubbleRenderer.enabled = false;
            }

            if (_glyphRenderer == null)
            {
                var glyphGo = new GameObject("EmoteBubbleGlyph");
                glyphGo.transform.SetParent(_bubbleRenderer.transform, false);
                glyphGo.transform.localPosition = new Vector3(0f, 1f / PixelsPerUnit, 0f);
                _glyphRenderer = glyphGo.AddComponent<SpriteRenderer>();
                _glyphRenderer.sortingOrder = GlyphSortingOrder;
                _glyphRenderer.enabled = false;
            }
        }

        private void ApplyVisualFrame(float t)
        {
            float scaleX = 1f;
            float scaleY = 1f;
            float bobY = 0f;
            float alpha = 1f;

            if (t < PopDuration)
            {
                float u = Mathf.Clamp01(t / PopDuration);
                float overshoot = Mathf.Sin(u * Mathf.PI);
                scaleX = Mathf.Lerp(0.55f, 1f, u) + overshoot * 0.14f;
                scaleY = Mathf.Lerp(0.45f, 1f, u) + overshoot * 0.22f;
                bobY = Mathf.Lerp(-2f / PixelsPerUnit, 1f / PixelsPerUnit, u);
            }
            else
            {
                float idleT = t - PopDuration;
                bobY = Mathf.Sin(idleT * 4.5f) * (1.25f / PixelsPerUnit);
            }

            float remaining = _duration - t;
            if (remaining < FadeOutDuration)
            {
                alpha = Mathf.Clamp01(remaining / FadeOutDuration);
                bobY += (1f - alpha) * (2f / PixelsPerUnit);
            }

            Vector3 snapped = QuantizeToPixel(new Vector3(
                _anchorWorldPos.x,
                _anchorWorldPos.y + (14f / PixelsPerUnit) + bobY,
                _anchorWorldPos.z));

            _bubbleRenderer.transform.position = snapped;
            _bubbleRenderer.transform.localScale = new Vector3(scaleX, scaleY, 1f);
            _bubbleRenderer.color = new Color(1f, 1f, 1f, alpha);
            _glyphRenderer.color = new Color(1f, 1f, 1f, alpha);
        }

        public static Vector3 QuantizeToPixel(Vector3 pos)
        {
            return new Vector3(
                Mathf.Round(pos.x * PixelsPerUnit) / PixelsPerUnit,
                Mathf.Round(pos.y * PixelsPerUnit) / PixelsPerUnit,
                pos.z);
        }

        public static Sprite GetOrCreateBubbleSprite()
        {
            if (s_bubbleSprite != null && s_bubbleTexture != null)
            {
                return s_bubbleSprite;
            }

            const int w = 15;
            const int h = 13;
            s_bubbleTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgLiveNpcEmoteBubbleTex"
            };

            var clear = new Color32(0, 0, 0, 0);
            var outline = new Color32(46, 36, 31, 255);
            var fill = new Color32(248, 241, 224, 248);
            var shade = new Color32(226, 214, 189, 248);

            var pixels = new Color32[w * h];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            // Rounded parchment body rows y = 3..12
            for (int y = 3; y < h; y++)
            {
                int xMin = (y == 3 || y == h - 1) ? 2 : (y == 4 || y == h - 2 ? 1 : 0);
                int xMax = w - 1 - xMin;
                for (int x = xMin; x <= xMax; x++)
                {
                    bool isBorder = y == 3 || y == h - 1 || x == xMin || x == xMax ||
                                    ((y == 4 || y == h - 2) && (x == 1 || x == w - 2));
                    if (isBorder)
                    {
                        pixels[y * w + x] = outline;
                    }
                    else
                    {
                        pixels[y * w + x] = y == 4 ? shade : fill;
                    }
                }
            }

            // Bottom pointer tail centered at x = 7, rows y = 0..3
            pixels[3 * w + 6] = shade;
            pixels[3 * w + 7] = shade;
            pixels[3 * w + 8] = shade;
            pixels[2 * w + 5] = outline;
            pixels[2 * w + 6] = shade;
            pixels[2 * w + 7] = shade;
            pixels[2 * w + 8] = outline;
            pixels[1 * w + 6] = outline;
            pixels[1 * w + 7] = outline;
            pixels[0 * w + 7] = outline;

            s_bubbleTexture.SetPixels32(pixels);
            s_bubbleTexture.Apply(false, false);

            s_bubbleSprite = Sprite.Create(
                s_bubbleTexture,
                new Rect(0, 0, w, h),
                new Vector2(0.5f, 0.0f),
                PixelsPerUnit);
            s_bubbleSprite.name = "RpgLiveNpcEmoteBubbleSprite";
            return s_bubbleSprite;
        }

        public static Sprite GetOrCreateGlyphSprite(EmoteKind kind)
        {
            int idx = (int)kind;
            if (idx < 0 || idx >= s_glyphSprites.Length)
            {
                idx = 0;
            }

            if (s_glyphSprites[idx] != null && s_glyphTextures[idx] != null)
            {
                return s_glyphSprites[idx];
            }

            const int size = 9;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = $"RpgLiveNpcEmoteGlyph_{kind}"
            };

            var clear = new Color32(0, 0, 0, 0);
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            string[] mask;
            Color32 primary;
            Color32 accent;

            switch (kind)
            {
                case EmoteKind.Alert:
                    primary = new Color32(198, 52, 42, 255);
                    accent = new Color32(238, 118, 72, 255);
                    mask = new[]
                    {
                        "....#....",
                        "...###...",
                        "...#+#...",
                        "...###...",
                        "....#....",
                        "....#....",
                        ".........",
                        "...###...",
                        "....#...."
                    };
                    break;

                case EmoteKind.Question:
                    primary = new Color32(42, 108, 176, 255);
                    accent = new Color32(114, 176, 224, 255);
                    mask = new[]
                    {
                        "..#####..",
                        ".##+++##.",
                        ".##...##.",
                        ".....##..",
                        "....##...",
                        "....#....",
                        ".........",
                        "....#....",
                        "........."
                    };
                    break;

                case EmoteKind.Heart:
                    primary = new Color32(214, 72, 98, 255);
                    accent = new Color32(246, 152, 166, 255);
                    mask = new[]
                    {
                        ".........",
                        ".##...##.",
                        "#+##.##+#",
                        "#########",
                        "#########",
                        ".#######.",
                        "..#####..",
                        "...###...",
                        "....#...."
                    };
                    break;

                case EmoteKind.Ellipsis:
                    primary = new Color32(72, 56, 46, 255);
                    accent = new Color32(126, 104, 88, 255);
                    mask = new[]
                    {
                        ".........",
                        ".........",
                        ".........",
                        ".+..+..+.",
                        "##.##.##.",
                        ".........",
                        ".........",
                        ".........",
                        "........."
                    };
                    break;

                default: // Sparkle
                    primary = new Color32(214, 156, 42, 255);
                    accent = new Color32(252, 226, 128, 255);
                    mask = new[]
                    {
                        "....#....",
                        "....#....",
                        "...#+#...",
                        "..##+##..",
                        "####+####",
                        "..##+##..",
                        "...#+#...",
                        "....#....",
                        "....#...."
                    };
                    break;
            }

            for (int row = 0; row < size; row++)
            {
                int y = size - 1 - row;
                string line = mask[row];
                for (int x = 0; x < size; x++)
                {
                    char c = line[x];
                    if (c == '#')
                    {
                        pixels[y * size + x] = primary;
                    }
                    else if (c == '+')
                    {
                        pixels[y * size + x] = accent;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
            sprite.name = $"RpgLiveNpcEmoteGlyphSprite_{kind}";
            s_glyphTextures[idx] = tex;
            s_glyphSprites[idx] = sprite;
            return sprite;
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(s_bubbleSprite);
            DestroyUnityObject(s_bubbleTexture);
            s_bubbleSprite = null;
            s_bubbleTexture = null;

            for (int i = 0; i < s_glyphSprites.Length; i++)
            {
                DestroyUnityObject(s_glyphSprites[i]);
                DestroyUnityObject(s_glyphTextures[i]);
                s_glyphSprites[i] = null;
                s_glyphTextures[i] = null;
            }
        }

        private static void DestroyUnityObject(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }
    }
}
