using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Soundwell
{
    /// <summary>
    /// A free walk through Linchao between two story scenes: the player
    /// leaves one place in the town on foot and the next scene opens only
    /// when they reach its door and interact. The walk owns no story state;
    /// it reports arrival once and removes itself.
    ///
    /// The town is the shared LinchaoSquareWorld. The walker moves in stage
    /// coordinates against the map's walk mask, exactly like M00's plaza.
    ///
    /// With holdWorldOnArrival the walk does not remove itself on arrival:
    /// it stops taking input, hides its objective, keeps the player standing
    /// at the door and frames the town for the scene that opens there, so
    /// that scene plays on location. Its owner calls Release when the scene
    /// ends.
    /// </summary>
    public sealed class LinchaoTownWalk : MonoBehaviour
    {
        public const float WalkSpeed = 175f;
        /// <summary>How close (in cells) the player must be to the door to knock.</summary>
        public const float ArriveRadius = 1.8f;
        private const float LaneY = 12f;
        /// <summary>
        /// Camera centre below the player (world units) while a scene plays at
        /// the door: the scene's dialogue box covers the bottom of the screen,
        /// so the player is framed in the free band above it.
        /// </summary>
        public const float SceneFocusDrop = 2.1f;

        private LinchaoSquareWorld world;
        private Canvas canvas;
        private RectTransform authoredView;
        private Image player;
        private Text objective;
        private Image objectiveBar;
        private RpgPixelArtManifest art;
        private Vector2 walker;
        private Vector2Int target;
        private string englishGoal;
        private string chineseGoal;
        private string englishArrive;
        private string chineseArrive;
        private Action onArrived;
        private bool arrived;
        private bool handOffNextFrame;
        private bool holdWorldOnArrival;
        private bool holding;
        private bool released;

        public Vector2 WalkerPosition => walker;
        public LinchaoSquareWorld World => world;
        public string ObjectiveText => objective != null ? objective.text : string.Empty;
        public bool HasArrived => arrived;
        /// <summary>True while the arrived walk keeps the town on screen for the next scene.</summary>
        public bool IsHolding => holding && !released;

        /// <summary>True when the player stands at the target door.</summary>
        public bool CanArrive
        {
            get
            {
                if (arrived || world == null || world.Map == null)
                    return false;
                Vector2 feet = world.Map.StageToWorld(new Vector2(walker.x, LaneY + walker.y));
                Vector2 door = new Vector2(target.x + 0.5f, target.y + 0.5f);
                return (feet - door).sqrMagnitude <= ArriveRadius * ArriveRadius;
            }
        }

        /// <summary>
        /// Start a walk from one map marker to another. Returns null when the
        /// town cannot be built; callers then continue to the next scene
        /// directly, as before the town existed.
        /// </summary>
        public static LinchaoTownWalk Begin(Transform parent, string name, string fromMarker, string toMarker,
            string englishGoal, string chineseGoal, Action arrived,
            string englishArrive = "You are there. Press {0} / Pad A.",
            string chineseArrive = "到了。按 {0}／手柄 A。",
            bool holdWorldOnArrival = false)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            if (arrived == null)
                throw new ArgumentNullException(nameof(arrived));
            var host = new GameObject(name);
            host.transform.SetParent(parent, false);
            var walk = host.AddComponent<LinchaoTownWalk>();
            walk.holdWorldOnArrival = holdWorldOnArrival;
            bool built;
            try
            {
                built = walk.Build(fromMarker, toMarker, englishGoal, chineseGoal,
                    englishArrive, chineseArrive, arrived);
            }
            catch
            {
                walk.ReleaseWorld();
                DestroyNow(host);
                throw;
            }
            if (!built)
            {
                // OnDestroy does not run in edit mode: release the town first.
                walk.ReleaseWorld();
                DestroyNow(host);
                return null;
            }
            return walk;
        }

        private void ReleaseWorld()
        {
            if (world != null)
                world.Dispose();
        }

        private bool Build(string fromMarker, string toMarker, string english, string chinese,
            string arriveEnglish, string arriveChinese, Action arrivedAction)
        {
            englishGoal = english;
            chineseGoal = chinese;
            englishArrive = arriveEnglish;
            chineseArrive = arriveChinese;
            onArrived = arrivedAction;
            art = RpgPixelArtManifest.LoadDefault();

            var canvasObject = new GameObject(gameObject.name + " canvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.transform.SetParent(transform, false);
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960f, 540f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            var viewObject = new GameObject(gameObject.name + " authored view", typeof(RectTransform));
            viewObject.transform.SetParent(canvas.transform, false);
            authoredView = (RectTransform)viewObject.transform;
            authoredView.anchorMin = authoredView.anchorMax = new Vector2(0.5f, 0.5f);
            authoredView.sizeDelta = new Vector2(960f, 540f);

            // The world mirrors these stage actors; their canvas copies are
            // culled. The memorial stands on its plinth in every town scene.
            player = RpgStoryArtResolver.CreateOrUpdatePixelIcon(authoredView, "M00 player",
                Vector2.zero, new Vector2(32f, 48f), art?.FerryGuideIdle);
            if (art != null)
            {
                RpgStoryArtResolver.CreateOrUpdatePixelIcon(authoredView, "M00 memorial stone",
                    Vector2.zero, new Vector2(48f, 48f), art.M00MemorialStele);
                RpgStoryArtResolver.CreateOrUpdatePixelIcon(authoredView, "M00 memorial statue",
                    Vector2.zero, new Vector2(48f, 64f), art.M00MemorialStatue);
            }

            // The objective bar spans the bottom edge at any aspect ratio.
            Image footer = SoundwellUiTheme.CreatePanel(canvas.transform, gameObject.name + " objective",
                new Vector2(0f, 40f), new Color(0.05f, 0.07f, 0.08f, 0.88f));
            objectiveBar = footer;
            RectTransform bar = footer.rectTransform;
            bar.anchorMin = new Vector2(0f, 0f);
            bar.anchorMax = new Vector2(1f, 0f);
            bar.pivot = new Vector2(0.5f, 0f);
            bar.offsetMin = new Vector2(24f, 12f);
            bar.offsetMax = new Vector2(-24f, 52f);
            objective = SoundwellUiTheme.CreateLabel(footer.transform, 15, Vector2.zero,
                new Vector2(100f, 34f), SoundwellUiTheme.DefaultPaperColor);
            RectTransform label = objective.rectTransform;
            label.anchorMin = Vector2.zero;
            label.anchorMax = Vector2.one;
            label.offsetMin = new Vector2(12f, 2f);
            label.offsetMax = new Vector2(-12f, -2f);
            objective.alignment = TextAnchor.MiddleCenter;

            world = LinchaoSquareWorld.Attach(this, authoredView);
            if (world == null || world.Map == null || !world.Map.HasWalkMask ||
                !world.Map.TryGetMarker(fromMarker, out Vector2Int from) ||
                !world.Map.TryGetMarker(toMarker, out target))
                return false;
            walker = world.Map.WorldToStage(new Vector2(from.x + 0.5f, from.y + 0.5f)) - new Vector2(0f, LaneY);
            SoundwellInputAdapter.EnsureEventSystem(transform);
            SoundwellInputAdapter.SetGameplayContext();
            PlacePlayer(false);
            Refresh();
            world.Sync();
            SoundwellUiLocalization.Changed += Refresh;
            return true;
        }

        /// <summary>Move the walker next to the target door (tools and tests).</summary>
        public void PlaceAtTarget()
        {
            if (world == null || world.Map == null)
                return;
            walker = world.Map.WorldToStage(new Vector2(target.x + 0.5f, target.y + 0.5f)) - new Vector2(0f, LaneY);
            PlacePlayer(false);
            Refresh();
        }

        private void Update()
        {
            if (handOffNextFrame)
            {
                // The press that knocked has been consumed; the next scene's
                // focused button cannot receive the same Submit.
                handOffNextFrame = false;
                HandOff();
                return;
            }
            if (arrived || world == null)
                return;
            SoundwellControlFrame frame = SoundwellInputAdapter.ReadGameplay();
            Vector2 delta = Vector2.ClampMagnitude(frame.Movement, 1f) * WalkSpeed * Time.unscaledDeltaTime;
            if (delta.sqrMagnitude > 0f)
                walker = Move(walker, delta);
            if (delta.x != 0f)
                player.rectTransform.localScale = new Vector3(delta.x < 0f ? -1f : 1f, 1f, 1f);
            PlacePlayer(delta.sqrMagnitude > 0f);
            Refresh();
            if (frame.Ring && CanArrive)
                Arrive();
        }

        private Vector2 Move(Vector2 from, Vector2 delta)
        {
            Vector2 to = from + delta;
            if (Walkable(to))
                return to;
            var alongX = new Vector2(to.x, from.y);
            if (delta.x != 0f && Walkable(alongX))
                return alongX;
            var alongY = new Vector2(from.x, to.y);
            if (delta.y != 0f && Walkable(alongY))
                return alongY;
            return from;
        }

        private bool Walkable(Vector2 walkerPoint) =>
            world.Map.IsWalkableStage(new Vector2(walkerPoint.x, LaneY + walkerPoint.y));

        private void PlacePlayer(bool moving)
        {
            player.rectTransform.anchoredPosition = new Vector2(Mathf.Round(walker.x), Mathf.Round(LaneY + walker.y));
            if (art == null)
                return;
            Sprite sprite = art.FerryGuideIdle;
            if (moving)
                sprite = (Mathf.FloorToInt(Time.unscaledTime * 7f) & 1) == 0 ? art.FerryGuideWalk1 : art.FerryGuideWalk2;
            RpgStoryArtResolver.ApplyPixelSprite(player, sprite ?? art.FerryGuideIdle);
        }

        private void Refresh()
        {
            if (objective == null)
                return;
            objective.font = SoundwellUiLocalization.PresentationFont(objective.font);
            string keyboard = SoundwellInputAdapter.GameplayKeyboardInteractionLabel();
            if (string.IsNullOrEmpty(keyboard))
                keyboard = Copy("Interact", "互动");
            string text = CanArrive
                ? string.Format(Copy(englishArrive, chineseArrive), keyboard)
                : Copy(englishGoal, chineseGoal);
            if (objective.text != text)
                objective.text = text;
        }

        /// <summary>Knock: only at the door, only once.</summary>
        public bool TryArrive()
        {
            if (!CanArrive)
                return false;
            Arrive();
            return true;
        }

        private void Arrive()
        {
            if (arrived)
                return;
            arrived = true;
            // The scenes after a walk are menus; hand input back to the UI.
            SoundwellInputAdapter.SetUiContext();
            if (Application.isPlaying)
                handOffNextFrame = true;
            else
                HandOff();
        }

        private void HandOff()
        {
            Action callback = onArrived;
            onArrived = null;
            SoundwellUiLocalization.Changed -= Refresh;
            if (holdWorldOnArrival && !released && world != null && !world.IsDisposed)
                HoldForScene();
            else
            {
                gameObject.SetActive(false);
                DestroyNow(gameObject);
            }
            callback?.Invoke();
        }

        // Keep the town as the backdrop of the scene that opens at the door.
        // The world keeps animating and mirroring the player (its own
        // LateUpdate); this walk only stops reading input.
        private void HoldForScene()
        {
            holding = true;
            enabled = false;
            if (objectiveBar != null)
                objectiveBar.gameObject.SetActive(false);
            PlacePlayer(false);
            world.FrameForScene(SceneFocusDrop);
        }

        /// <summary>
        /// End a held walk: release the town and remove the walk. Idempotent;
        /// safe in edit mode, where OnDestroy does not run.
        /// </summary>
        public void Release()
        {
            if (released)
                return;
            released = true;
            holding = false;
            onArrived = null;
            SoundwellUiLocalization.Changed -= Refresh;
            ReleaseWorld();
            if (this == null)
                return;
            gameObject.SetActive(false);
            DestroyNow(gameObject);
        }

        private void OnDestroy()
        {
            SoundwellUiLocalization.Changed -= Refresh;
            onArrived = null;
        }

        private static string Copy(string english, string chinese) =>
            SoundwellUiLocalization.Language == SoundwellUiLocalization.Chinese ? chinese : english;

        private static void DestroyNow(GameObject target)
        {
            if (target == null)
                return;
            if (Application.isPlaying)
                Destroy(target);
            else
                DestroyImmediate(target);
        }
    }
}
