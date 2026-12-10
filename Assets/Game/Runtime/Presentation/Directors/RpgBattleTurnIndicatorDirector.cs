using System;
using GamingIsLove.ORKFramework;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum BattleTurnPhase
    {
        Hidden,
        PlayerPhase,
        EnemyPhase,
        GuardBreakPhase
    }

    /// <summary>
    /// Displays a slim, non-blocking ink-and-brass pixel turn-phase ribbon with a 9x9 point-filtered
    /// phase crest near the top edge during active turn-based encounters. Automatically activates on
    /// live encounters, respects the active UI language, clamps cleanly for portrait viewports, and
    /// hides completely outside battle.
    /// </summary>
    public sealed class RpgBattleTurnIndicatorDirector : MonoBehaviour
    {
        private const int IndicatorSortingOrder = 165;
        private const float ContextPollInterval = 0.35f;
        private const float BadgeHeightPx = 30f;
        private const float TopMarginPx = 10f;
        internal const float RoleBadgeReservedDepthPx = BadgeHeightPx + 4f;

        private static RpgBattleTurnIndicatorDirector _instance;

        private GameObject _canvasRoot;
        private Canvas _canvas;
        private RectTransform _panelRect;
        private readonly Vector3[] _intentCorners = new Vector3[4];
        private RawImage _backdropImage;
        private RawImage _trimTopImage;
        private RawImage _trimBottomImage;
        private RawImage _crestImage;
        private Text _labelText;
        private Texture2D _crestTexture;
        private Texture2D _trimTexture;

        private BattleTurnPhase _currentPhase = BattleTurnPhase.Hidden;
        private string _currentLabel = string.Empty;
        private bool _usingCustomLabel;
        private string _appliedLanguage = string.Empty;
        private Color _currentAccent = new Color(0.94f, 0.80f, 0.44f, 1f);
        private float _elapsed;
        private float _pollTimer;
        private OrkRoleEncounter _observedRoleEncounter;
        private WhitewaterDefenseEncounter _observedWhitewaterEncounter;
        private S00BridgeheadTutorial _observedWhitewaterTutorial;
        private int _latchedWhitewaterEnemySlot = -1;

        public static RpgBattleTurnIndicatorDirector Instance => _instance;
        public Canvas IndicatorCanvas => _canvas;
        public BattleTurnPhase CurrentPhase => _currentPhase;
        public string CurrentLabel => _currentLabel;
        public bool IsIndicatorVisible => _canvasRoot != null && _canvasRoot.activeSelf && _currentPhase != BattleTurnPhase.Hidden;
        public Texture2D CrestTexture => _crestTexture;
        public Texture2D TrimTexture => _trimTexture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeInstance()
        {
            if (!Application.isPlaying || _instance != null)
            {
                return;
            }

            var host = new GameObject("RpgBattleTurnIndicatorDirector");
            UnityEngine.Object.DontDestroyOnLoad(host);
            _instance = host.AddComponent<RpgBattleTurnIndicatorDirector>();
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
            UnbindWhitewaterTutorial();
            CleanupVisuals();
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
            // Once the real role encounter is known, read its authoritative
            // state each frame without more scene-wide searches. A short enemy
            // move can start and finish between two discovery polls.
            if (_observedRoleEncounter != null && _observedRoleEncounter.isActiveAndEnabled &&
                _observedRoleEncounter.IsActive && _observedRoleEncounter.Party != null)
            {
                RefreshRolePhase(_observedRoleEncounter);
            }
            else if (_observedWhitewaterEncounter != null && _observedWhitewaterEncounter.isActiveAndEnabled &&
                _observedWhitewaterEncounter.IsActive && _observedWhitewaterEncounter.BattleInProgress)
            {
                RefreshWhitewaterPhase(_observedWhitewaterEncounter);
            }
            else
            {
                _pollTimer -= dt;
                if (_pollTimer <= 0f || _observedRoleEncounter != null || _observedWhitewaterEncounter != null)
                {
                    _pollTimer = ContextPollInterval;
                    RefreshLiveBattleState();
                }
            }

            if (IsIndicatorVisible)
            {
                StepIndicator(dt);
            }
        }

        public void RefreshLiveBattleState()
        {
            _observedRoleEncounter = null;
            _observedWhitewaterEncounter = null;

            foreach (var encounter in UnityEngine.Object.FindObjectsByType<OrkRoleEncounter>())
            {
                if (!encounter.isActiveAndEnabled || !encounter.IsActive || encounter.Party == null)
                    continue;

                UnbindWhitewaterTutorial();
                _observedRoleEncounter = encounter;
                RefreshRolePhase(encounter);
                return;
            }

            foreach (var encounter in UnityEngine.Object.FindObjectsByType<WhitewaterDefenseEncounter>())
            {
                if (!encounter.isActiveAndEnabled || !encounter.IsActive || !encounter.BattleInProgress)
                    continue;

                _observedWhitewaterEncounter = encounter;
                RefreshWhitewaterPhase(encounter);
                return;
            }

            UnbindWhitewaterTutorial();
            HideIndicator();
        }

        private void BindWhitewaterTutorial(S00BridgeheadTutorial tutorial)
        {
            if (_observedWhitewaterTutorial == tutorial)
                return;

            UnbindWhitewaterTutorial();
            _observedWhitewaterTutorial = tutorial;
            if (_observedWhitewaterTutorial != null)
            {
                _observedWhitewaterTutorial.EnemyActed += OnWhitewaterEnemyActed;
                _observedWhitewaterTutorial.HeroActed += OnWhitewaterHeroActed;
                _observedWhitewaterTutorial.TurnStarted += OnWhitewaterTurnStarted;
            }
        }

        private void UnbindWhitewaterTutorial()
        {
            if (_observedWhitewaterTutorial != null)
            {
                _observedWhitewaterTutorial.EnemyActed -= OnWhitewaterEnemyActed;
                _observedWhitewaterTutorial.HeroActed -= OnWhitewaterHeroActed;
                _observedWhitewaterTutorial.TurnStarted -= OnWhitewaterTurnStarted;
                _observedWhitewaterTutorial = null;
            }

            _latchedWhitewaterEnemySlot = -1;
        }

        private void OnWhitewaterEnemyActed(int enemyIndex, S00TutorialEnemyResolution resolution)
        {
            _latchedWhitewaterEnemySlot = enemyIndex;
            if (_observedWhitewaterEncounter != null && _observedWhitewaterEncounter.isActiveAndEnabled &&
                _observedWhitewaterEncounter.IsActive && _observedWhitewaterEncounter.BattleInProgress)
            {
                RefreshWhitewaterPhase(_observedWhitewaterEncounter);
            }
        }

        private void OnWhitewaterHeroActed(S00TutorialAction action)
        {
            _latchedWhitewaterEnemySlot = -1;
            if (_observedWhitewaterEncounter != null && _observedWhitewaterEncounter.isActiveAndEnabled &&
                _observedWhitewaterEncounter.IsActive && _observedWhitewaterEncounter.BattleInProgress)
            {
                RefreshWhitewaterPhase(_observedWhitewaterEncounter);
            }
        }

        private void OnWhitewaterTurnStarted()
        {
            _latchedWhitewaterEnemySlot = -1;
            if (_observedWhitewaterEncounter != null && _observedWhitewaterEncounter.isActiveAndEnabled &&
                _observedWhitewaterEncounter.IsActive && _observedWhitewaterEncounter.BattleInProgress)
            {
                RefreshWhitewaterPhase(_observedWhitewaterEncounter);
            }
        }

        private void RefreshWhitewaterPhase(WhitewaterDefenseEncounter encounter)
        {
            BindWhitewaterTutorial(encounter.Tutorial);
            var cinematic = RpgBattleCinematicsOverlayDirector.Instance;
            if (cinematic != null && cinematic.IsPlayingStinger)
            {
                HideIndicator();
                return;
            }

            var party = encounter.GetComponent<OrkPartyBridge>();
            int actingEnemyIndex = ResolveActingEnemyIndex(party);
            int enemyCount = party != null && party.Enemies != null ? party.Enemies.Count : 0;
            if (actingEnemyIndex >= 0)
            {
                _latchedWhitewaterEnemySlot = actingEnemyIndex;
            }
            else if (encounter.ChoosingRescuerIndex >= 0)
            {
                _latchedWhitewaterEnemySlot = -1;
            }
            else if (_latchedWhitewaterEnemySlot >= 0)
            {
                if (party != null && party.Enemies != null &&
                    _latchedWhitewaterEnemySlot < party.Enemies.Count &&
                    party.Enemies[_latchedWhitewaterEnemySlot] != null &&
                    !party.Enemies[_latchedWhitewaterEnemySlot].Status.IsDead)
                {
                    actingEnemyIndex = _latchedWhitewaterEnemySlot;
                }
                else
                {
                    _latchedWhitewaterEnemySlot = -1;
                }
            }

            BattleTurnPhase phase = ResolveLivePhase(
                actingEnemyIndex >= 0, encounter.ChoosingRescuerIndex >= 0, false);
            string enemyLabel = phase == BattleTurnPhase.EnemyPhase
                ? ResolveEnemyPhaseLabel(actingEnemyIndex, enemyCount)
                : null;
            ApplyObservedPhase(phase, Mathf.Max(TopMarginPx, Screen.height * 0.155f), enemyLabel);
        }

        private void RefreshRolePhase(OrkRoleEncounter encounter)
        {
            var cinematic = RpgBattleCinematicsOverlayDirector.Instance;
            if (cinematic != null && cinematic.IsPlayingStinger)
            {
                HideIndicator();
                return;
            }

            bool enemyActing = encounter.EnemyChooserActive || encounter.ActiveEnemyAction.HasValue;
            BattleTurnPhase phase = ResolveLivePhase(enemyActing,
                encounter.Party.ChoosingRescuerIndex >= 0 && !encounter.IsPresenting, encounter.IsExposed);
            RectTransform intent = encounter.View?.Canvas?.transform.Find("Enemy intent") as RectTransform;
            if (intent == null || phase == BattleTurnPhase.Hidden)
            {
                HideIndicator();
                return;
            }

            intent.GetWorldCorners(_intentCorners);
            Vector2 bottom = RectTransformUtility.WorldToScreenPoint(null, _intentCorners[0]);
            ApplyObservedPhase(phase, Mathf.Max(TopMarginPx, Screen.height - bottom.y + 4f));
        }

        public void ApplyObservedPhase(BattleTurnPhase phase, float topOffset, string customLabel = null)
        {
            if (phase == BattleTurnPhase.Hidden)
            {
                HideIndicator();
                return;
            }

            string normalizedCustom = string.IsNullOrWhiteSpace(customLabel) ? null : customLabel.Trim();
            bool desiredCustom = normalizedCustom != null;
            if (_currentPhase != phase ||
                _usingCustomLabel != desiredCustom ||
                (desiredCustom && !string.Equals(_currentLabel, normalizedCustom, StringComparison.Ordinal)) ||
                !string.Equals(_appliedLanguage, RpgUiLocalization.Language, StringComparison.Ordinal))
                SetPhase(phase, normalizedCustom);
            _panelRect.anchoredPosition = new Vector2(0f, -topOffset);
        }

        public static bool IsEnemyTurnAction(BaseAction action)
        {
            return action != null &&
                !action.IsType(ActionType.Death) &&
                !action.IsType(ActionType.Join) &&
                !action.IsType(ActionType.ChangeMember) &&
                !action.IsType(ActionType.GridMove);
        }

        public static int ResolveActingEnemyIndex(OrkPartyBridge party)
        {
            if (party == null)
                return -1;

            var enemies = party.Enemies;
            if (enemies != null && enemies.Count > 0)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    var enemy = enemies[i];
                    if (enemy != null && !enemy.Status.IsDead && enemy.Actions != null &&
                        enemy.Actions.IsChoosing)
                        return i;
                }

                for (int i = 0; i < enemies.Count; i++)
                {
                    var enemy = enemies[i];
                    if (enemy != null && !enemy.Status.IsDead && enemy.Actions != null &&
                        IsEnemyTurnAction(enemy.Actions.Current))
                        return i;
                }

                return -1;
            }

            return party.Beast != null && !party.Beast.Status.IsDead &&
                party.Beast.Actions != null &&
                (party.Beast.Actions.IsChoosing || IsEnemyTurnAction(party.Beast.Actions.Current))
                ? 0
                : -1;
        }

        public static string ResolveEnemyPhaseLabel(int enemyIndex, int enemyCount)
        {
            if (enemyIndex < 0 || enemyCount <= 1 || enemyIndex >= enemyCount)
                return null;

            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            return chinese
                ? $"敌方行动 · {enemyIndex + 1}/{enemyCount}"
                : $"ENEMY {enemyIndex + 1}/{enemyCount}";
        }

        public static BattleTurnPhase ResolveLivePhase(bool enemyChooser, bool alliedChooser, bool exposed)
        {
            if (enemyChooser)
                return BattleTurnPhase.EnemyPhase;
            if (alliedChooser)
                return exposed ? BattleTurnPhase.GuardBreakPhase : BattleTurnPhase.PlayerPhase;
            return BattleTurnPhase.Hidden;
        }

        public void RefreshLiveBattleState(bool battleActive)
        {
            if (!battleActive)
            {
                if (_currentPhase != BattleTurnPhase.Hidden)
                {
                    HideIndicator();
                }

                return;
            }

            if (_currentPhase == BattleTurnPhase.Hidden)
            {
                SetPhase(BattleTurnPhase.PlayerPhase);
                return;
            }

            if (!_usingCustomLabel &&
                !string.Equals(_appliedLanguage, RpgUiLocalization.Language, StringComparison.Ordinal))
            {
                SetPhase(_currentPhase);
            }
        }

        public void EnsureVisualsBuilt()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _crestTexture = BuildPixelCrestTexture();
            _trimTexture = BuildPixelTrimTexture();

            _canvasRoot = new GameObject("BattleTurnIndicatorCanvas", typeof(RectTransform), typeof(Canvas));
            _canvasRoot.transform.SetParent(transform, false);

            _canvas = _canvasRoot.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = IndicatorSortingOrder;
            _canvas.overrideSorting = true;

            var panelGo = new GameObject("BattleTurnIndicatorPanel", typeof(RectTransform), typeof(RawImage));
            panelGo.transform.SetParent(_canvasRoot.transform, false);
            _panelRect = panelGo.GetComponent<RectTransform>();
            _panelRect.anchorMin = new Vector2(0.5f, 1f);
            _panelRect.anchorMax = new Vector2(0.5f, 1f);
            _panelRect.pivot = new Vector2(0.5f, 1f);
            _panelRect.sizeDelta = new Vector2(LayoutBadgeWidth(Screen.width), BadgeHeightPx);
            _panelRect.anchoredPosition = new Vector2(0f, -TopMarginPx);

            _backdropImage = panelGo.GetComponent<RawImage>();
            _backdropImage.color = new Color(0.08f, 0.07f, 0.09f, 0.84f);
            _backdropImage.raycastTarget = false;

            _trimTopImage = CreateTrimStrip("BattleTurnTrimTop", _panelRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            _trimBottomImage = CreateTrimStrip("BattleTurnTrimBottom", _panelRect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));

            var crestGo = new GameObject("BattleTurnPixelCrest", typeof(RectTransform), typeof(RawImage));
            crestGo.transform.SetParent(_panelRect, false);
            var crestRect = crestGo.GetComponent<RectTransform>();
            crestRect.anchorMin = new Vector2(0f, 0.5f);
            crestRect.anchorMax = new Vector2(0f, 0.5f);
            crestRect.pivot = new Vector2(0f, 0.5f);
            crestRect.sizeDelta = new Vector2(18f, 18f);
            crestRect.anchoredPosition = new Vector2(10f, 0f);

            _crestImage = crestGo.GetComponent<RawImage>();
            _crestImage.texture = _crestTexture;
            _crestImage.color = Color.white;
            _crestImage.raycastTarget = false;

            var labelGo = new GameObject("BattleTurnPhaseLabel", typeof(RectTransform), typeof(Text));
            labelGo.transform.SetParent(_panelRect, false);
            var labelRect = labelGo.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(1f, 1f);
            labelRect.offsetMin = new Vector2(34f, 2f);
            labelRect.offsetMax = new Vector2(-10f, -2f);

            _labelText = labelGo.GetComponent<Text>();
            _labelText.font = RpgUiLocalization.PresentationFont(ResolveFallbackFont());
            _labelText.fontSize = 14;
            _labelText.fontStyle = FontStyle.Bold;
            _labelText.alignment = TextAnchor.MiddleLeft;
            _labelText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _labelText.verticalOverflow = VerticalWrapMode.Overflow;
            _labelText.raycastTarget = false;

            _canvasRoot.SetActive(false);
        }

        public void SetPhase(BattleTurnPhase phase, string customLabel = null)
        {
            if (phase == BattleTurnPhase.Hidden)
            {
                HideIndicator();
                return;
            }

            EnsureVisualsBuilt();
            _currentPhase = phase;
            ResolvePhaseStyle(phase, out string defaultLabel, out Color accentColor);
            _usingCustomLabel = !string.IsNullOrWhiteSpace(customLabel);
            _currentLabel = _usingCustomLabel ? customLabel.Trim() : defaultLabel;
            _appliedLanguage = RpgUiLocalization.Language;
            _currentAccent = accentColor;

            _panelRect.sizeDelta = new Vector2(LayoutBadgeWidth(Screen.width), BadgeHeightPx);
            _labelText.font = RpgUiLocalization.PresentationFont(ResolveFallbackFont());
            _labelText.text = _currentLabel;
            _labelText.color = Color.Lerp(Color.white, accentColor, 0.35f);
            _trimTopImage.color = accentColor;
            _trimBottomImage.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.65f);
            _crestImage.color = accentColor;

            if (!_canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(true);
            }

            StepIndicator(0f);
        }

        public void HideIndicator()
        {
            _currentPhase = BattleTurnPhase.Hidden;
            _currentLabel = string.Empty;
            _usingCustomLabel = false;
            _appliedLanguage = string.Empty;
            if (_canvasRoot != null && _canvasRoot.activeSelf)
            {
                _canvasRoot.SetActive(false);
            }
        }

        public void StepIndicator(float deltaTime)
        {
            if (!IsIndicatorVisible || _crestImage == null)
            {
                return;
            }

            float dt = Mathf.Max(0f, SanitizeFinite(deltaTime, 0f));
            _elapsed += dt;

            float pulse = 0.84f + 0.16f * Mathf.Sin(_elapsed * 4.6f);
            _crestImage.color = new Color(
                Mathf.Clamp01(_currentAccent.r * pulse + (1f - pulse) * 0.25f),
                Mathf.Clamp01(_currentAccent.g * pulse + (1f - pulse) * 0.25f),
                Mathf.Clamp01(_currentAccent.b * pulse + (1f - pulse) * 0.25f),
                1f);

            float trimAlpha = 0.72f + 0.24f * (0.5f + 0.5f * Mathf.Sin(_elapsed * 3.4f));
            _trimTopImage.color = new Color(_currentAccent.r, _currentAccent.g, _currentAccent.b, trimAlpha);
        }

        public static void ResolvePhaseStyle(BattleTurnPhase phase, out string label, out Color accentColor)
        {
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            switch (phase)
            {
                case BattleTurnPhase.EnemyPhase:
                    label = chinese ? "敌方行动" : "ENEMY PHASE";
                    accentColor = new Color(0.95f, 0.42f, 0.36f, 1f);
                    break;

                case BattleTurnPhase.GuardBreakPhase:
                    label = chinese ? "破绽追击" : "GUARD BREAK";
                    accentColor = new Color(1.00f, 0.80f, 0.34f, 1f);
                    break;

                default:
                    label = chinese ? "我方行动" : "PLAYER PHASE";
                    accentColor = new Color(0.54f, 0.86f, 0.96f, 1f);
                    break;
            }
        }

        public static float LayoutBadgeWidth(float screenWidth)
        {
            float safeScreen = Mathf.Max(0f, SanitizeFinite(screenWidth, 320f));
            if (safeScreen <= 0f)
            {
                return 184f;
            }

            return Mathf.Clamp(Mathf.Round(safeScreen - 48f), 140f, 224f);
        }

        public void CleanupVisuals()
        {
            _currentPhase = BattleTurnPhase.Hidden;
            _currentLabel = string.Empty;
            _usingCustomLabel = false;
            _appliedLanguage = string.Empty;

            if (_canvasRoot != null)
            {
                DestroySafe(_canvasRoot);
                _canvasRoot = null;
                _canvas = null;
                _panelRect = null;
                _backdropImage = null;
                _trimTopImage = null;
                _trimBottomImage = null;
                _crestImage = null;
                _labelText = null;
            }

            if (_crestTexture != null)
            {
                DestroySafe(_crestTexture);
                _crestTexture = null;
            }

            if (_trimTexture != null)
            {
                DestroySafe(_trimTexture);
                _trimTexture = null;
            }
        }

        private RawImage CreateTrimStrip(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.sizeDelta = new Vector2(0f, 2f);
            rect.anchoredPosition = Vector2.zero;

            var img = go.GetComponent<RawImage>();
            img.texture = _trimTexture;
            img.raycastTarget = false;
            return img;
        }

        private static Font ResolveFallbackFont()
        {
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static Texture2D BuildPixelCrestTexture()
        {
            const int size = 9;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgBattleTurn_PixelCrest"
            };

            Color clear = new Color(1f, 1f, 1f, 0f);
            Color outline = new Color(0.16f, 0.11f, 0.08f, 0.96f);
            Color fill = new Color(0.95f, 0.92f, 0.84f, 1f);
            Color core = new Color(1.00f, 0.99f, 0.94f, 1f);

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int manhattan = Mathf.Abs(x - 4) + Mathf.Abs(y - 4);
                    if (manhattan > 4)
                    {
                        pixels[y * size + x] = clear;
                    }
                    else if (manhattan == 4)
                    {
                        pixels[y * size + x] = outline;
                    }
                    else if (manhattan <= 1)
                    {
                        pixels[y * size + x] = core;
                    }
                    else
                    {
                        pixels[y * size + x] = fill;
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildPixelTrimTexture()
        {
            const int width = 16;
            const int height = 2;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "RpgBattleTurn_PixelTrim"
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float edgeFade = (x == 0 || x == width - 1) ? 0.25f : ((x == 1 || x == width - 2) ? 0.65f : 1.0f);
                    float rowAlpha = y == 1 ? 1.0f : 0.65f;
                    pixels[y * width + x] = new Color(1f, 1f, 1f, edgeFade * rowAlpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static float SanitizeFinite(float value, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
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
