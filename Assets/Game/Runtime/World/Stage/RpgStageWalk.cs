using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// A free walk through a stage world between two story beats: the player
    /// crosses a real place on foot and the next scene opens only when they
    /// reach its marker and interact. The walk owns no story state; it
    /// reports arrival once.
    ///
    /// The walker moves in stage coordinates against the map's walk mask,
    /// exactly like M00's plaza, and the world mirrors it as the hero
    /// (four-direction RpgHeroWalkCycle, or the authored two-frame walk when
    /// the generated sheet is missing). Subclasses name the world to build
    /// and the stage art it needs.
    ///
    /// With holdWorldOnArrival the walk does not remove itself on arrival:
    /// it stops taking input, hides its objective, keeps the player standing
    /// at the target and frames the world for the scene that opens there, so
    /// that scene plays on location. A held walk can walk on to another
    /// marker in the same world (ContinueTo) and hold again on arrival. Its
    /// owner calls Release when the scene ends.
    /// </summary>
    public abstract class RpgStageWalk : MonoBehaviour
    {
        public const float WalkSpeed = 175f;
        /// <summary>How close (in cells) the player must be to the target to interact.</summary>
        public const float ArriveRadius = 1.8f;
        /// <summary>
        /// Camera centre below the player (world units) while a scene plays at
        /// the target: the scene's dialogue box covers the bottom of the
        /// screen, so the player is framed in the free band above it.
        /// </summary>
        public const float SceneFocusDrop = 2.1f;
        public const string DefaultArriveEnglish = "You are there. Press {0} / Pad A.";
        public const string DefaultArriveChinese = "到了。按 {0}／手柄 A。";
        protected const float LaneY = 12f;

        private RpgStageWorld stageWorld;
        private Canvas canvas;
        private RectTransform authoredView;
        private Image player;
        private Text objective;
        private Image objectiveBar;
        private RpgPixelArtManifest art;
        private RpgHeroWalkCycle heroWalk;
        private Vector2 walker;
        private Vector2Int target;
        private float arriveRadius = ArriveRadius;
        private float sceneFocusDrop = SceneFocusDrop;
        private int scenePortraitContentWidth;
        private float sceneFocusShift;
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
        private bool listening;

        public Vector2 WalkerPosition => walker;
        /// <summary>The world this walk crosses (null once it failed to build).</summary>
        public RpgStageWorld StageWorld => stageWorld;
        public string ObjectiveText => objective != null ? objective.text : string.Empty;
        public bool HasArrived => arrived;
        /// <summary>True while the arrived walk keeps the world on screen for the next scene.</summary>
        public bool IsHolding => holding && !released;
        /// <summary>The cell the player walks to.</summary>
        public Vector2Int TargetCell => target;
        public float ArrivalRadius => arriveRadius;
        /// <summary>Camera drop below the player while a scene plays at the target.</summary>
        public float HeldFocusDrop => sceneFocusDrop;
        /// <summary>Camera shift right of the player while a scene plays at the target.</summary>
        public float HeldFocusShift => sceneFocusShift;
        public RpgHeroFacing PlayerFacing => heroWalk != null ? heroWalk.Facing : RpgHeroFacing.Side;

        /// <summary>True when the player stands at the target.</summary>
        public bool CanArrive
        {
            get
            {
                if (arrived || stageWorld == null || stageWorld.Map == null)
                    return false;
                Vector2 door = new Vector2(target.x + 0.5f, target.y + 0.5f);
                return (Feet() - door).sqrMagnitude <= arriveRadius * arriveRadius;
            }
        }

        /// <summary>The stage name of the walker's Image; the world mirrors it as the player.</summary>
        protected abstract string PlayerStageName { get; }

        /// <summary>Build the world under this walk for the given authored view; null when unavailable.</summary>
        protected abstract RpgStageWorld AttachStageWorld(RectTransform authoredView);

        /// <summary>Extra stage actors the world mirrors (created before the world attaches).</summary>
        protected virtual void AddStageArt(RectTransform view, RpgPixelArtManifest manifest) { }

        /// <summary>
        /// Start a walk of type T from one map marker to another (plus an
        /// optional cell offset). Returns null when the world cannot be
        /// built; callers then continue to the next scene directly.
        /// </summary>
        protected static T BeginWalk<T>(Transform parent, string name, string fromMarker, string toMarker,
            Vector2Int toOffset, string englishGoal, string chineseGoal, Action arrived,
            string englishArrive, string chineseArrive, bool holdWorldOnArrival,
            float arriveRadius, float sceneFocusDrop, float sceneFocusShift = 0f) where T : RpgStageWalk
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            if (arrived == null)
                throw new ArgumentNullException(nameof(arrived));
            var host = new GameObject(name);
            host.transform.SetParent(parent, false);
            T walk = host.AddComponent<T>();
            RpgStageWalk setup = walk;
            setup.holdWorldOnArrival = holdWorldOnArrival;
            setup.arriveRadius = arriveRadius > 0f && !float.IsInfinity(arriveRadius) ? arriveRadius : ArriveRadius;
            setup.sceneFocusDrop = float.IsNaN(sceneFocusDrop) || float.IsInfinity(sceneFocusDrop)
                ? SceneFocusDrop : sceneFocusDrop;
            setup.sceneFocusShift = float.IsNaN(sceneFocusShift) || float.IsInfinity(sceneFocusShift)
                ? 0f : sceneFocusShift;
            bool built;
            try
            {
                built = setup.Build(fromMarker, toMarker, toOffset, englishGoal, chineseGoal,
                    englishArrive ?? DefaultArriveEnglish, chineseArrive ?? DefaultArriveChinese, arrived);
            }
            catch
            {
                // Build may already have switched to gameplay input; the
                // caller's fallback is a menu card.
                RpgInputAdapter.SetUiContext();
                setup.ReleaseWorld();
                DestroyNow(host);
                throw;
            }
            if (!built)
            {
                // OnDestroy does not run in edit mode: release the world first.
                setup.ReleaseWorld();
                DestroyNow(host);
                return null;
            }
            return walk;
        }

        private void ReleaseWorld()
        {
            Unlisten();
            if (stageWorld != null)
                stageWorld.Dispose();
        }

        private bool Build(string fromMarker, string toMarker, Vector2Int toOffset, string english,
            string chinese, string arriveEnglish, string arriveChinese, Action arrivedAction)
        {
            englishGoal = english;
            chineseGoal = chinese;
            englishArrive = arriveEnglish;
            chineseArrive = arriveChinese;
            onArrived = arrivedAction;
            art = RpgPixelArtManifest.LoadDefault();
            heroWalk = new RpgHeroWalkCycle(art != null ? art.FerryGuideIdle : null, player != null ? player.transform : transform);

            var canvasObject = new GameObject(gameObject.name + " canvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.transform.SetParent(transform, false);
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960f, 540f);
            RpgUiTheme.FitReferenceArea(scaler);
            canvasObject.AddComponent<GraphicRaycaster>();

            var viewObject = new GameObject(gameObject.name + " authored view", typeof(RectTransform));
            viewObject.transform.SetParent(canvas.transform, false);
            authoredView = (RectTransform)viewObject.transform;
            authoredView.anchorMin = authoredView.anchorMax = new Vector2(0.5f, 0.5f);
            authoredView.sizeDelta = new Vector2(960f, 540f);

            // The world mirrors these stage actors; their canvas copies are culled.
            player = RpgStoryArtResolver.CreateOrUpdatePixelIcon(authoredView, PlayerStageName,
                Vector2.zero, new Vector2(32f, 48f), art?.FerryGuideIdle);
            if (art != null)
                AddStageArt(authoredView, art);

            // The objective bar spans the bottom edge at any aspect ratio.
            Image footer = RpgUiTheme.CreatePanel(canvas.transform, gameObject.name + " objective",
                new Vector2(0f, 40f), new Color(0.05f, 0.07f, 0.08f, 0.88f));
            objectiveBar = footer;
            RectTransform bar = footer.rectTransform;
            bar.anchorMin = new Vector2(0f, 0f);
            bar.anchorMax = new Vector2(1f, 0f);
            bar.pivot = new Vector2(0.5f, 0f);
            bar.offsetMin = new Vector2(24f, 12f);
            bar.offsetMax = new Vector2(-24f, 52f);
            objective = RpgUiTheme.CreateLabel(footer.transform, 15, Vector2.zero,
                new Vector2(100f, 34f), RpgUiTheme.DefaultPaperColor);
            RectTransform label = objective.rectTransform;
            label.anchorMin = Vector2.zero;
            label.anchorMax = Vector2.one;
            label.offsetMin = new Vector2(12f, 2f);
            label.offsetMax = new Vector2(-12f, -2f);
            objective.alignment = TextAnchor.MiddleCenter;

            stageWorld = AttachStageWorld(authoredView);
            if (stageWorld == null || stageWorld.Map == null || !stageWorld.Map.HasWalkMask ||
                !stageWorld.Map.TryGetMarker(fromMarker, out Vector2Int from) ||
                !stageWorld.Map.TryGetMarker(toMarker, out Vector2Int to))
                return false;
            target = to + toOffset;
            walker = CellToWalker(from);
            RpgInputAdapter.EnsureEventSystem(transform);
            RpgInputAdapter.SetGameplayContext();
            PlacePlayer(Vector2.zero, false);
            Refresh();
            stageWorld.Sync();
            Listen();
            return true;
        }

        private Vector2 CellToWalker(Vector2Int cell) =>
            stageWorld.Map.WorldToStage(new Vector2(cell.x + 0.5f, cell.y + 0.5f)) - new Vector2(0f, LaneY);

        private Vector2 Feet() => stageWorld.Map.StageToWorld(new Vector2(walker.x, LaneY + walker.y));

        /// <summary>Move the walker next to the target (tools and tests).</summary>
        public void PlaceAtTarget()
        {
            if (stageWorld == null || stageWorld.Map == null)
                return;
            walker = CellToWalker(target);
            PlacePlayer(Vector2.zero, false);
            Refresh();
        }

        /// <summary>
        /// Put the walker at a walkable stage point (e.g. back at the spot a
        /// held scene started from). A held walk re-frames the world for its
        /// scene. Returns false for a blocked point.
        /// </summary>
        public bool PlaceWalker(Vector2 walkerPoint)
        {
            if (released || stageWorld == null || stageWorld.Map == null || stageWorld.IsDisposed ||
                float.IsNaN(walkerPoint.x) || float.IsNaN(walkerPoint.y) || !Walkable(walkerPoint))
                return false;
            walker = walkerPoint;
            PlacePlayer(Vector2.zero, false);
            Refresh();
            if (IsHolding)
                stageWorld.FrameForScene(sceneFocusDrop, sceneFocusShift, scenePortraitContentWidth);
            else
                stageWorld.Sync();
            return true;
        }

        /// <summary>Put the walker on the centre of a walkable map cell (see PlaceWalker).</summary>
        public bool PlaceAtCell(Vector2Int cell)
        {
            if (released || stageWorld == null || stageWorld.Map == null || stageWorld.IsDisposed)
                return false;
            return PlaceWalker(CellToWalker(cell));
        }

        /// <summary>
        /// Change how a held scene frames the player (camera drop below and
        /// shift right of the player, world units). A holding walk re-frames
        /// now; otherwise the framing applies at the next arrival.
        /// </summary>
        public void SetSceneFraming(float drop, float shiftX, int portraitContentWidth = 0)
        {
            if (float.IsNaN(drop) || float.IsInfinity(drop) || float.IsNaN(shiftX) || float.IsInfinity(shiftX))
                return;
            sceneFocusDrop = drop;
            sceneFocusShift = shiftX;
            scenePortraitContentWidth = portraitContentWidth;
            if (IsHolding && stageWorld != null && !stageWorld.IsDisposed)
                stageWorld.FrameForScene(sceneFocusDrop, sceneFocusShift, scenePortraitContentWidth);
        }

        /// <summary>Turn the standing player toward a map cell (e.g. the person they talk to).</summary>
        public void FaceToward(Vector2Int cell)
        {
            if (stageWorld == null || stageWorld.Map == null || player == null)
                return;
            Vector2 to = new Vector2(cell.x + 0.5f, cell.y + 0.5f) - Feet();
            if (to.sqrMagnitude < 1e-6f)
                return;
            if (heroWalk != null && heroWalk.HasSheet)
            {
                if (Mathf.Abs(to.x) > Mathf.Abs(to.y))
                    heroWalk.Face(RpgHeroFacing.Side, to.x < 0f);
                else
                    heroWalk.Face(to.y > 0f ? RpgHeroFacing.Up : RpgHeroFacing.Down);
            }
            else if (Mathf.Abs(to.x) > 1e-3f)
                player.rectTransform.localScale = new Vector3(to.x < 0f ? -1f : 1f, 1f, 1f);
            PlacePlayer(Vector2.zero, false);
            if (stageWorld != null && !stageWorld.IsDisposed)
                stageWorld.Sync();
        }

        protected virtual void Update()
        {
            if (handOffNextFrame)
            {
                // The press that arrived has been consumed; the next scene's
                // focused button cannot receive the same Submit.
                handOffNextFrame = false;
                HandOff();
                return;
            }
            if (arrived || stageWorld == null || stageWorld.IsDisposed)
                return;
            RpgControlFrame frame = RpgInputAdapter.ReadGameplay();
            Vector2 input = Vector2.ClampMagnitude(frame.Movement, 1f);
            Vector2 delta = input * WalkSpeed * Time.unscaledDeltaTime;
            Vector2 previous = walker;
            if (delta.sqrMagnitude > 0f)
                walker = Move(walker, delta);
            bool moved = (walker - previous).sqrMagnitude > 1e-6f;
            PlacePlayer(input, moved);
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
            stageWorld.IsWalkableStage(new Vector2(walkerPoint.x, LaneY + walkerPoint.y));

        // Face the way the player pushes and play the walk only when the
        // walker actually moved (pushing into a wall just turns), like M00.
        private void PlacePlayer(Vector2 input, bool moved)
        {
            if (player == null)
                return;
            player.rectTransform.anchoredPosition = new Vector2(Mathf.Round(walker.x), Mathf.Round(LaneY + walker.y));
            Sprite sprite = null;
            if (heroWalk != null && heroWalk.HasSheet)
            {
                sprite = heroWalk.Step(input, moved, Time.unscaledTime);
                player.rectTransform.localScale = new Vector3(heroWalk.ScaleX, 1f, 1f);
            }
            else if (art != null)
            {
                if (input.x != 0f)
                    player.rectTransform.localScale = new Vector3(input.x < 0f ? -1f : 1f, 1f, 1f);
                sprite = art.FerryGuideIdle;
                if (moved)
                    sprite = (Mathf.FloorToInt(Time.unscaledTime * 7f) & 1) == 0
                        ? art.FerryGuideWalk1 : art.FerryGuideWalk2;
            }
            if (sprite == null && art != null)
                sprite = art.FerryGuideIdle;
            if (sprite != null)
                RpgStoryArtResolver.ApplyPixelSprite(player, sprite);
        }

        private void Refresh()
        {
            if (objective == null)
                return;
            objective.font = RpgUiLocalization.PresentationFont(objective.font);
            string keyboard = RpgInputAdapter.GameplayKeyboardInteractionLabel();
            if (string.IsNullOrEmpty(keyboard))
                keyboard = RpgUiLocalization.Get("walk.interact");
            string text = CanArrive
                ? string.Format(Copy(englishArrive, chineseArrive), keyboard)
                : Copy(englishGoal, chineseGoal);
            if (objective.text != text)
                objective.text = text;
        }

        /// <summary>Interact at the target: only there, only once per leg.</summary>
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
            RpgInputAdapter.SetUiContext();
            if (Application.isPlaying)
                handOffNextFrame = true;
            else
                HandOff();
        }

        private void HandOff()
        {
            Action callback = onArrived;
            onArrived = null;
            Unlisten();
            if (holdWorldOnArrival && !released && stageWorld != null && !stageWorld.IsDisposed)
                HoldForScene();
            else
            {
                // OnDestroy does not run in edit mode: release the world first.
                ReleaseWorld();
                gameObject.SetActive(false);
                DestroyNow(gameObject);
            }
            callback?.Invoke();
        }

        // Keep the world as the backdrop of the scene that opens at the
        // target. The world keeps animating and mirroring the player (its own
        // LateUpdate); this walk only stops reading input.
        private void HoldForScene()
        {
            holding = true;
            enabled = false;
            if (objectiveBar != null)
                objectiveBar.gameObject.SetActive(false);
            PlacePlayer(Vector2.zero, false);
            stageWorld.FrameForScene(sceneFocusDrop, sceneFocusShift, scenePortraitContentWidth);
        }

        /// <summary>
        /// Walk on from a held stop to another marker in the same world: the
        /// objective returns, the world drops its scene framing and the player
        /// walks again. On arrival the walk holds again and calls arrived.
        /// Returns false unless this walk is holding.
        /// </summary>
        public bool ContinueTo(string toMarker, Vector2Int toOffset, string english, string chinese,
            Action arrived, string englishArriveText = null, string chineseArriveText = null)
        {
            if (arrived == null)
                throw new ArgumentNullException(nameof(arrived));
            if (!IsHolding || stageWorld == null || stageWorld.IsDisposed || stageWorld.Map == null ||
                !stageWorld.Map.TryGetMarker(toMarker, out Vector2Int to))
                return false;
            target = to + toOffset;
            englishGoal = english;
            chineseGoal = chinese;
            englishArrive = englishArriveText ?? DefaultArriveEnglish;
            chineseArrive = chineseArriveText ?? DefaultArriveChinese;
            onArrived = arrived;
            this.arrived = false;
            handOffNextFrame = false;
            holding = false;
            holdWorldOnArrival = true;
            if (objectiveBar != null)
                objectiveBar.gameObject.SetActive(true);
            stageWorld.FrameForScene(null);
            RpgInputAdapter.SetGameplayContext();
            enabled = true;
            Listen();
            PlacePlayer(Vector2.zero, false);
            Refresh();
            return true;
        }

        /// <summary>
        /// End a held walk: release the world and remove the walk. Idempotent;
        /// safe in edit mode, where OnDestroy does not run.
        /// </summary>
        public void Release()
        {
            if (released)
                return;
            released = true;
            holding = false;
            onArrived = null;
            Unlisten();
            ReleaseWorld();
            if (this == null)
                return;
            gameObject.SetActive(false);
            DestroyNow(gameObject);
        }

        protected virtual void OnDestroy()
        {
            Unlisten();
            onArrived = null;
        }

        private void Listen()
        {
            if (listening)
                return;
            listening = true;
            RpgUiLocalization.Changed += Refresh;
        }

        private void Unlisten()
        {
            listening = false;
            RpgUiLocalization.Changed -= Refresh;
        }

        protected static string Copy(string english, string chinese) =>
            RpgUiLocalization.Language == RpgUiLocalization.Chinese ? chinese : english;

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
