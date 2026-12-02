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
    /// </summary>
    public sealed class LinchaoTownWalk : MonoBehaviour
    {
        public const float WalkSpeed = 175f;
        /// <summary>How close (in cells) the player must be to the door to knock.</summary>
        public const float ArriveRadius = 1.8f;
        private const float LaneY = 12f;

        private LinchaoSquareWorld world;
        private Canvas canvas;
        private RectTransform authoredView;
        private Image player;
        private Text objective;
        private RpgPixelArtManifest art;
        private Vector2 walker;
        private Vector2Int target;
        private string englishGoal;
        private string chineseGoal;
        private Action onArrived;
        private bool arrived;

        public Vector2 WalkerPosition => walker;
        public LinchaoSquareWorld World => world;
        public string ObjectiveText => objective != null ? objective.text : string.Empty;
        public bool HasArrived => arrived;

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
            string englishGoal, string chineseGoal, Action arrived)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            if (arrived == null)
                throw new ArgumentNullException(nameof(arrived));
            var host = new GameObject(name);
            host.transform.SetParent(parent, false);
            var walk = host.AddComponent<LinchaoTownWalk>();
            if (!walk.Build(fromMarker, toMarker, englishGoal, chineseGoal, arrived))
            {
                DestroyNow(host);
                return null;
            }
            return walk;
        }

        private bool Build(string fromMarker, string toMarker, string english, string chinese, Action arrivedAction)
        {
            englishGoal = english;
            chineseGoal = chinese;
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

            // The world mirrors this stage actor; its canvas copy is culled.
            player = RpgStoryArtResolver.CreateOrUpdatePixelIcon(authoredView, "M00 player",
                Vector2.zero, new Vector2(32f, 48f), art?.FerryGuideIdle);

            Image footer = SoundwellUiTheme.CreatePanel(authoredView, gameObject.name + " objective",
                new Vector2(760f, 40f), new Color(0.05f, 0.07f, 0.08f, 0.88f));
            footer.rectTransform.anchoredPosition = new Vector2(0f, -238f);
            objective = SoundwellUiTheme.CreateLabel(footer.transform, 15, Vector2.zero,
                new Vector2(740f, 34f), SoundwellUiTheme.DefaultPaperColor);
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
                ? Copy("At the door: press " + keyboard + " / Pad A to knock.",
                    "到门口了：按 " + keyboard + "／手柄 A 敲门。")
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
            Action callback = onArrived;
            onArrived = null;
            SoundwellUiLocalization.Changed -= Refresh;
            gameObject.SetActive(false);
            DestroyNow(gameObject);
            callback?.Invoke();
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
