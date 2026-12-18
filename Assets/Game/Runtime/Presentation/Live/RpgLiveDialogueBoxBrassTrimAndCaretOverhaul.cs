using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live UGUI ornamental antique-brass corner trim and bobbing pixel-art "advance" caret
    /// for active dialogue/narrative panels. Pure UGUI (zero IMGUI), raycastTarget=false on all
    /// created graphics, never modifies parent RectTransform or Button ColorTint, and skips
    /// Title/Entry scenes so smoke captures remain untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveDialogueBoxBrassTrimAndCaretOverhaul : MonoBehaviour
    {
        public const string TrimObjectName = "RpgLiveDialogueBrassTrim";
        public const string CaretObjectName = "RpgLiveDialogueAdvanceCaret";
        private const float ScanIntervalSeconds = 0.35f;

        private static readonly string[] DialogueNameTokens =
        {
            "Dialogue",
            "Dialog",
            "NarrativeBox",
            "SpeechBox",
            "ConversationPanel",
        };

        private static readonly Color BrassHighlight = new Color(0.95f, 0.82f, 0.45f, 0.96f);
        private static readonly Color BrassMid = new Color(0.76f, 0.59f, 0.27f, 0.94f);
        private static readonly Color DarkOutline = new Color(0.05f, 0.05f, 0.08f, 0.95f);

        private static RpgLiveDialogueBoxBrassTrimAndCaretOverhaul activeInstance;
        private static Texture2D cachedTrimTexture;
        private static Sprite cachedTrimSprite;
        private static Texture2D cachedCaretTexture;
        private static Sprite cachedCaretSprite;

        private float nextScanTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activeInstance = null;
            cachedTrimTexture = null;
            cachedTrimSprite = null;
            cachedCaretTexture = null;
            cachedCaretSprite = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || activeInstance != null)
                return;

            var host = new GameObject("RpgLiveDialogueBoxBrassTrimAndCaretOverhaul");
            DontDestroyOnLoad(host);
            activeInstance = host.AddComponent<RpgLiveDialogueBoxBrassTrimAndCaretOverhaul>();
        }

        public static void ReleaseCachedSprites()
        {
            DestroyUnityObject(ref cachedTrimSprite);
            DestroyUnityObject(ref cachedTrimTexture);
            DestroyUnityObject(ref cachedCaretSprite);
            DestroyUnityObject(ref cachedCaretTexture);
        }

        private static void DestroyUnityObject<T>(ref T obj) where T : UnityEngine.Object
        {
            if (obj == null)
                return;

            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
            obj = null;
        }

        private void Awake()
        {
            if (activeInstance != null && activeInstance != this)
            {
                RpgPresentationMath.DestroySafe(gameObject);
                return;
            }

            activeInstance = this;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            BindActiveDialoguePanels();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (activeInstance == this)
                activeInstance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            BindActiveDialoguePanels();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextScanTime)
                return;

            nextScanTime = Time.unscaledTime + ScanIntervalSeconds;
            BindActiveDialoguePanels();
        }

        public static int BindActiveDialoguePanels()
        {
            Scene active = SceneManager.GetActiveScene();
            if (RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul.IsTitleOrEntryScene(active.name))
                return 0;

            int attached = 0;
            Image[] images = FindObjectsByType<Image>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < images.Length; i++)
            {
                Image img = images[i];
                if (img == null || !IsDialoguePanelCandidate(img.gameObject))
                    continue;

                if (AttachDialogueOrnament(img.rectTransform))
                    attached++;
            }

            return attached;
        }

        public static bool IsDialoguePanelCandidate(GameObject candidate)
        {
            if (candidate == null || IsGeneratedOrnament(candidate.transform))
                return false;

            if (candidate.GetComponent<Button>() != null || candidate.GetComponent<Selectable>() != null)
                return false;

            string name = candidate.name;
            if (string.IsNullOrWhiteSpace(name))
                return false;

            for (int i = 0; i < DialogueNameTokens.Length; i++)
            {
                if (name.IndexOf(DialogueNameTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        private static bool IsGeneratedOrnament(Transform candidate)
        {
            for (Transform current = candidate; current != null; current = current.parent)
            {
                if (current.name == TrimObjectName || current.name == CaretObjectName)
                    return true;
            }

            return false;
        }

        public static bool AttachDialogueOrnament(RectTransform panelRect)
        {
            if (panelRect == null || IsGeneratedOrnament(panelRect) || panelRect.Find(TrimObjectName) != null)
                return false;

            // Ornamental 9-slice brass corner trim matching panel bounds without altering parent RectTransform.
            var trimGo = new GameObject(TrimObjectName, typeof(RectTransform), typeof(Image));
            trimGo.transform.SetParent(panelRect, false);
            var trimRect = trimGo.GetComponent<RectTransform>();
            trimRect.anchorMin = Vector2.zero;
            trimRect.anchorMax = Vector2.one;
            trimRect.offsetMin = Vector2.zero;
            trimRect.offsetMax = Vector2.zero;

            var trimImg = trimGo.GetComponent<Image>();
            trimImg.sprite = GetOrCreateTrimSprite();
            trimImg.type = Image.Type.Sliced;
            trimImg.color = Color.white;
            trimImg.raycastTarget = false;

            // Bottom-right bobbing pixel-art advance triangle caret.
            var caretGo = new GameObject(CaretObjectName, typeof(RectTransform), typeof(Image), typeof(RpgLiveDialogueAdvanceCaretBobber));
            caretGo.transform.SetParent(trimGo.transform, false);
            var caretRect = caretGo.GetComponent<RectTransform>();
            caretRect.anchorMin = new Vector2(1f, 0f);
            caretRect.anchorMax = new Vector2(1f, 0f);
            caretRect.pivot = new Vector2(1f, 0f);
            caretRect.anchoredPosition = new Vector2(-12f, 8f);
            caretRect.sizeDelta = new Vector2(14f, 9f);

            var caretImg = caretGo.GetComponent<Image>();
            caretImg.sprite = GetOrCreateCaretSprite();
            caretImg.preserveAspect = true;
            caretImg.color = Color.white;
            caretImg.raycastTarget = false;

            var bobber = caretGo.GetComponent<RpgLiveDialogueAdvanceCaretBobber>();
            bobber.Bind(caretRect, new Vector2(-12f, 8f));
            return true;
        }

        private static Sprite GetOrCreateTrimSprite()
        {
            if (cachedTrimSprite != null && cachedTrimTexture != null)
                return cachedTrimSprite;

            const int size = 16;
            cachedTrimTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgDialogueBrassTrimTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool outer = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                    bool brass = x == 1 || y == 1 || x == size - 2 || y == size - 2;
                    bool rivet = (x == 2 || x == size - 3) && (y == 2 || y == size - 3);

                    if (outer)
                        cachedTrimTexture.SetPixel(x, y, DarkOutline);
                    else if (brass)
                        cachedTrimTexture.SetPixel(x, y, BrassMid);
                    else if (rivet)
                        cachedTrimTexture.SetPixel(x, y, BrassHighlight);
                    else
                        cachedTrimTexture.SetPixel(x, y, clear);
                }
            }

            cachedTrimTexture.Apply(false, false);
            cachedTrimSprite = Sprite.Create(
                cachedTrimTexture,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                16f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(4, 4, 4, 4));
            return cachedTrimSprite;
        }

        private static Sprite GetOrCreateCaretSprite()
        {
            if (cachedCaretSprite != null && cachedCaretTexture != null)
                return cachedCaretSprite;

            const int w = 11;
            const int h = 7;
            cachedCaretTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgDialogueAdvanceCaretTex",
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                    cachedCaretTexture.SetPixel(x, y, clear);
            }

            // Downward-pointing pixel-art triangle with dark outline.
            int midX = w / 2;
            for (int row = 0; row < 5; row++)
            {
                int y = 1 + row;
                int halfSpan = row;
                for (int dx = -halfSpan - 1; dx <= halfSpan + 1; dx++)
                {
                    int px = midX + dx;
                    if (px < 0 || px >= w)
                        continue;

                    bool isBorder = Mathf.Abs(dx) == halfSpan + 1 || row == 4;
                    cachedCaretTexture.SetPixel(px, y, isBorder ? DarkOutline : BrassHighlight);
                }
            }

            cachedCaretTexture.SetPixel(midX, 0, DarkOutline);
            cachedCaretTexture.Apply(false, false);
            cachedCaretSprite = Sprite.Create(cachedCaretTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            return cachedCaretSprite;
        }
    }

    /// <summary>
    /// Gently bobs the dialogue advance caret in crisp pixel steps.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RpgLiveDialogueAdvanceCaretBobber : MonoBehaviour
    {
        private RectTransform targetRect;
        private Vector2 baseAnchoredPosition;
        private float elapsed;

        internal void Bind(RectTransform rect, Vector2 basePos)
        {
            targetRect = rect;
            baseAnchoredPosition = basePos;
            elapsed = 0f;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.15f);
            if (dt > 0f)
                StepBob(dt);
        }

        public void StepBob(float deltaTime)
        {
            if (targetRect == null)
                return;

            if (deltaTime > 0f)
                elapsed += deltaTime;

            float offsetY = EvaluateSteppedBobOffsetY(elapsed);
            targetRect.anchoredPosition = new Vector2(baseAnchoredPosition.x, baseAnchoredPosition.y + offsetY);
        }

        public static float EvaluateSteppedBobOffsetY(float timeSeconds)
        {
            float wave = Mathf.Sin(timeSeconds * 5.2f);
            return Mathf.Round(wave * 2f);
        }
    }
}
