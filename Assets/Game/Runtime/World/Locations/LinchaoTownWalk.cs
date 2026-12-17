using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// A free walk through Linchao between two story scenes: the player
    /// leaves one place in the town on foot and the next scene opens only
    /// when they reach its door and interact. The walk owns no story state;
    /// it reports arrival once and removes itself.
    ///
    /// The town is the shared LinchaoSquareWorld. The walker moves in stage
    /// coordinates against the map's walk mask, exactly like M00's plaza
    /// (see RpgStageWalk for the shared walk, hold and release behaviour).
    ///
    /// With holdWorldOnArrival the walk does not remove itself on arrival:
    /// it stops taking input, hides its objective, keeps the player standing
    /// at the door and frames the town for the scene that opens there, so
    /// that scene plays on location. Its owner calls Release when the scene
    /// ends.
    /// </summary>
    public sealed class LinchaoTownWalk : RpgStageWalk
    {
        public LinchaoSquareWorld World => StageWorld as LinchaoSquareWorld;

        private static readonly (Vector2 Centre, string Key)[] ExpansionDistricts =
        {
            (new Vector2(112.5f, 17.5f), "world.linchao.district.fishing_village"),
            (new Vector2(120.5f, 20.5f), "world.linchao.district.east_market"),
            (new Vector2(177.5f, 24.5f), "world.linchao.district.headland"),
            (new Vector2(130.5f, 76.5f), "world.linchao.district.upper_village"),
            (new Vector2(20.5f, 90.5f), "world.linchao.district.terraced_fields"),
            (new Vector2(48.5f, 111.5f), "world.linchao.district.shrine_courtyard"),
        };
        private Image districtPlate;
        private Text districtLabel;
        private int districtLayoutScreenWidth = -1;
        private int districtLayoutScreenHeight = -1;

        protected override string PlayerStageName => "M00 player";

        protected override RpgStageWorld AttachStageWorld(RectTransform authoredView) =>
            LinchaoSquareWorld.Attach(this, authoredView);

        // The memorial stands on its plinth in every town scene.
        protected override void AddStageArt(RectTransform view, RpgPixelArtManifest manifest)
        {
            RpgStoryArtResolver.CreateOrUpdatePixelIcon(view, "M00 memorial stone",
                Vector2.zero, new Vector2(48f, 48f), manifest.M00MemorialStele);
            RpgStoryArtResolver.CreateOrUpdatePixelIcon(view, "M00 memorial statue",
                Vector2.zero, new Vector2(48f, 64f), manifest.M00MemorialStatue);
            districtPlate = RpgUiTheme.CreateBorderedPanel(view, "Linchao district badge",
                new Vector2(-306f, 225f), new Vector2(276f, 40f));
            districtLabel = RpgUiTheme.CreateLabel(districtPlate.transform, 18,
                Vector2.zero, new Vector2(252f, 32f), RpgUiTheme.NameplateTextColor);
            districtLabel.alignment = TextAnchor.MiddleCenter;
            districtPlate.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            RpgUiLocalization.Changed -= HandleLocalizationChanged;
            RpgUiLocalization.Changed += HandleLocalizationChanged;
        }

        protected override void Update()
        {
            base.Update();
            if (this != null && isActiveAndEnabled)
                RefreshDistrictBadge();
        }

        private void OnDisable()
        {
            RpgUiLocalization.Changed -= HandleLocalizationChanged;
            if (districtPlate != null)
                districtPlate.gameObject.SetActive(false);
        }

        protected override void OnDestroy()
        {
            RpgUiLocalization.Changed -= HandleLocalizationChanged;
            base.OnDestroy();
        }

        private void HandleLocalizationChanged()
        {
            if (this != null && isActiveAndEnabled)
                RefreshDistrictBadge();
        }

        private void RefreshDistrictBadge()
        {
            if (districtPlate == null)
                return;
            ApplyDistrictBadgeLayoutIfNeeded(Screen.width, Screen.height);

            // The stage can disappear before the HUD is released. Never keep a
            // district label visible over an absent world or recovered flat stage.
            LinchaoSquareWorld world = World;
            if (world == null || world.IsDisposed || world.Map == null)
            {
                if (districtPlate.gameObject.activeSelf)
                    districtPlate.gameObject.SetActive(false);
                return;
            }

            string name = IsHolding ? string.Empty : DistrictAt(world.Map.StageToWorld(
                new Vector2(WalkerPosition.x, LaneY + WalkerPosition.y)));
            bool visible = !string.IsNullOrEmpty(name);
            if (districtPlate.gameObject.activeSelf != visible)
                districtPlate.gameObject.SetActive(visible);
            if (visible && districtLabel.text != name)
            {
                districtLabel.font = RpgUiLocalization.PresentationFont(districtLabel.font);
                districtLabel.text = name;
            }
        }

        private void ApplyDistrictBadgeLayoutIfNeeded(int screenWidth, int screenHeight)
        {
            if (districtPlate == null || districtLabel == null ||
                screenWidth <= 0 || screenHeight <= 0 ||
                (screenWidth == districtLayoutScreenWidth && screenHeight == districtLayoutScreenHeight))
                return;

            float scale = RpgUiTheme.ReferenceAreaCounterScale(screenWidth, screenHeight);
            bool compactWidth = screenWidth < RpgUiTheme.ReferenceWidth;
            // Scale the whole bordered plate so its fill, border and text stay
            // registered; changing only the outer rect would stretch the frame
            // while leaving its child fill at the old size.
            districtPlate.rectTransform.localScale = new Vector3(scale, scale, 1f);
            districtPlate.rectTransform.anchoredPosition =
                new Vector2(compactWidth ? 0f : -306f, 225f);

            districtLayoutScreenWidth = screenWidth;
            districtLayoutScreenHeight = screenHeight;
        }

        private static string DistrictAt(Vector2 point)
        {
            float closest = 36f;
            string key = null;
            foreach (var district in ExpansionDistricts)
            {
                float distance = (point - district.Centre).sqrMagnitude;
                if (distance >= closest)
                    continue;
                closest = distance;
                key = district.Key;
            }
            return key == null ? string.Empty : RpgUiLocalization.Get(key);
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
            bool holdWorldOnArrival = false) =>
            BeginWalk<LinchaoTownWalk>(parent, name, fromMarker, toMarker, Vector2Int.zero,
                englishGoal, chineseGoal, arrived, englishArrive, chineseArrive, holdWorldOnArrival,
                ArriveRadius, SceneFocusDrop);

        /// <summary>
        /// Start a free walk through the town with several interaction spots
        /// (see RpgStageWalk.AddSpot) instead of one door: the player starts
        /// at a marker plus a cell offset. Returns null when the town cannot
        /// be built.
        /// </summary>
        public static LinchaoTownWalk BeginAtSpots(Transform parent, string name, string fromMarker,
            Vector2Int fromOffset, string englishGoal, string chineseGoal) =>
            BeginSpotWalk<LinchaoTownWalk>(parent, name, fromMarker, fromOffset,
                englishGoal, chineseGoal, SceneFocusDrop);
    }
}
