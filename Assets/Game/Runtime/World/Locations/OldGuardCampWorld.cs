using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Rpg.Runtime
{
    /// <summary>The light over Lu Jun's camp; M03 is dusk.</summary>
    public enum OldGuardCampLight
    {
        Dusk,
        Day,
        Night
    }

    /// <summary>
    /// M03 Lu Jun's old guard at dusk on the tidal flats: the camp road, net
    /// poles and tents, cookfires and braziers, the muster ground where some
    /// two dozen veterans in ordinary clothes stand in three ranks facing Lu
    /// Jun's roll table, and the informant's ragged tent at the east edge.
    ///
    /// Presentation only: the walker (OldGuardCampWalk) moves the player and
    /// M03LuJunView / M03LuJunEncounter keep every story state. The cast are
    /// world sprites drawn from the game's existing character art with small
    /// tints, as in LinchaoSquareWorld.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class OldGuardCampWorld : RpgStageWorld
    {
        public const string RootName = "M03 old guard camp world";
        public const string WorldCameraName = "M03 old guard camp world camera";
        public const string PlayerName = "M03 player";
        public const int RankedVeterans = 24;
        public const string LuJunMarker = "lu_jun";
        public const string InformantMarker = "informant";
        public const string CrippledVeteranMarker = "crippled_veteran";
        public const string CarpenterMarker = "carpenter";

        private static readonly HashSet<string> Replaced = new HashSet<string>(StringComparer.Ordinal);

        private sealed class CampPerson
        {
            public string Marker;
            public SpriteRenderer Renderer;
            public float Phase;
            public bool Facing;
            public bool Glances;
        }

        private sealed class Cookfire
        {
            public Light2D Light;
            public float Phase;
        }

        private const float CookfireIntensity = 1.15f;

        private readonly List<CampPerson> cast = new List<CampPerson>();
        private readonly List<Cookfire> cookfires = new List<Cookfire>();
        private int veterans;
        private OldGuardCampLight light;

        protected override string ObjectPrefix => "Old guard camp";
        protected override string MirrorPrefix => "M03 world ";
        protected override string CameraName => WorldCameraName;
        protected override ICollection<string> ReplacedStageArt => Replaced;
        protected override string PlayerStageName => PlayerName;
        // Dusk over the flats: warm, dimming light; fires and lanterns carry the camp.
        protected override Color GlobalLightColor =>
            light == OldGuardCampLight.Day ? new Color(1f, 0.95f, 0.86f)
            : light == OldGuardCampLight.Night ? new Color(0.52f, 0.6f, 0.9f)
            : new Color(1f, 0.86f, 0.8f);
        protected override float GlobalLightIntensity =>
            light == OldGuardCampLight.Day ? 1f : light == OldGuardCampLight.Night ? 0.45f : 0.76f;
        protected override Color BackgroundColor =>
            light == OldGuardCampLight.Day ? new Color(0.36f, 0.56f, 0.72f)
            : light == OldGuardCampLight.Night ? new Color(0.03f, 0.05f, 0.1f)
            : new Color(0.12f, 0.14f, 0.24f);
        protected override bool PropsCastLight => true;

        protected override bool IsMirrored(string stageName) => stageName == PlayerName;

        /// <summary>Veterans standing in the three ranks of the muster ground.</summary>
        public int VeteranCount => veterans;
        /// <summary>Everyone the camp places: the ranks plus the named cast.</summary>
        public int CastCount => cast.Count;
        public int CookfireLightCount => cookfires.Count;

        /// <summary>True when a camp person stands at the named map marker.</summary>
        public bool HasCastAt(string marker)
        {
            foreach (CampPerson person in cast)
                if (person.Marker == marker && person.Renderer != null)
                    return true;
            return false;
        }

        public OldGuardCampLight Light => light;

        /// <summary>Change the light over the camp (M12 and M14 reuse it behind their panels).</summary>
        public void SetLight(OldGuardCampLight value)
        {
            if (IsDisposed)
                return;
            light = value;
            RefreshEnvironment();
        }

        /// <summary>
        /// Stand the ranks and the rest of the cast down, leaving Lu Jun
        /// alone, or call them back out.
        /// </summary>
        public void SetRanksOut(bool value)
        {
            foreach (CampPerson person in cast)
                if (person.Renderer != null && person.Marker != LuJunMarker)
                    person.Renderer.enabled = value;
        }

        /// <summary>Camp people in sight now.</summary>
        public int VisibleCastCount
        {
            get
            {
                int count = 0;
                foreach (CampPerson person in cast)
                    if (person.Renderer != null && person.Renderer.enabled)
                        count++;
                return count;
            }
        }

        /// <summary>Build the camp for a live M03 walk; null when its assets are missing.</summary>
        public static OldGuardCampWorld Attach(Component owner, Transform authoredView) =>
            AttachWorld<OldGuardCampWorld>(owner, authoredView, RootName,
                RpgStageMap.OldGuardCampPath, RpgStageAtlas.OldGuardTexturePath, RpgStageAtlas.OldGuardDataPath);

        protected override void BuildScene()
        {
            // Far surf and wind over the tidal flats; the cookfires crackle.
            AddAmbience(RpgAmbience.ShoreDusk(3031), 0.26f);
            AddAmbience(RpgAmbience.FireCrackle(303), 0.1f);
            BuildCookfireLights();
            BuildCast();
        }

        // Cookfires carry their flame in the sprite under the hanging pot:
        // light it from low in the fire pit, not from a brazier's bowl.
        private void BuildCookfireLights()
        {
            RpgStageCellData[] props = Map.Data.props;
            if (props == null)
                return;
            foreach (RpgStageCellData prop in props)
            {
                if (prop == null || prop.t != "cookfire")
                    continue;
                var anchor = new GameObject(ObjectPrefix + " cookfire glow").transform;
                anchor.SetParent(WorldRoot, false);
                anchor.localPosition = new Vector3(prop.x + 0.5f, prop.y + 0.4f, 0f);
                Light2D light = NewPointLight(anchor, new Color(1f, 0.58f, 0.26f), 5.5f, CookfireIntensity);
                cookfires.Add(new Cookfire { Light = light, Phase = (prop.x * 0.53f + prop.y * 0.29f) % 1f });
            }
        }

        private void BuildCast()
        {
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            if (art == null)
                return;
            // Old soldiers in fishermen's jackets, porters' vests and aprons:
            // the existing veteran, harbor and Whitewater people, tinted so
            // the ranks read as many different men and women.
            Sprite[] people = Available(
                art.M03VeteranNetMender, art.M03VeteranForwardLookout, art.M03VeteranTidalGuide,
                art.M03VeteranStandardBearer, art.M00Veteran, art.WhitewaterRetreatCook,
                art.OuterHarborFisher, art.HarborRepairer, art.RescueRiggerIdle,
                art.SeranLetterCarrier);
            Color[] tints =
            {
                Color.white, new Color(0.92f, 0.88f, 0.82f), new Color(0.86f, 0.9f, 0.96f),
                new Color(1f, 0.92f, 0.84f), new Color(0.9f, 0.94f, 0.88f), new Color(0.95f, 0.86f, 0.86f),
                new Color(0.88f, 0.86f, 0.94f),
            };
            if (people.Length > 0)
                for (int i = 0; i < RankedVeterans; i++)
                {
                    Sprite sprite = people[(i * 5 + i / 8) % people.Length];
                    if (AddPerson("veteran_" + (i + 1), sprite, tints[(i * 3) % tints.Length], i, true,
                            ((i * 37) % 5 - 2) * 0.06f))
                        veterans++;
                }

            // Lu Jun behind his roll table, the veteran whose care he pays and
            // the carpenter leaving his purse, and the mine informant at his tent.
            AddPerson(LuJunMarker, Either(art.M03LuJunRollCall, art.M03LuJunStanding), Color.white, 40, false, 0f);
            AddPerson(CrippledVeteranMarker, Either(art.M00Veteran, art.M03VeteranNetMender),
                new Color(0.9f, 0.88f, 0.84f), 41, true, 0f);
            AddPerson(CarpenterMarker, Either(art.HarborRepairer, art.OuterHarborFisher),
                new Color(1f, 0.93f, 0.82f), 42, true, 0f);
            AddPerson(InformantMarker, Either(art.MiningFamilySaltVendor, art.OuterHarborFisher),
                new Color(0.86f, 0.82f, 0.78f), 43, true, 0f);
        }

        // Unity null semantics: a missing reference is not a sprite.
        private static Sprite Either(Sprite preferred, Sprite fallback) =>
            preferred != null ? preferred : fallback;

        private static Sprite[] Available(params Sprite[] sprites)
        {
            var list = new List<Sprite>(sprites.Length);
            foreach (Sprite sprite in sprites)
                if (sprite != null)
                    list.Add(sprite);
            return list.ToArray();
        }

        private bool AddPerson(string marker, Sprite sprite, Color tint, int index, bool glances, float jitterX)
        {
            if (sprite == null || !Map.TryGetMarker(marker, out Vector2Int cell))
                return false;
            var ground = new Vector2(cell.x + 0.5f + jitterX, cell.y + 0.3f);
            SpriteRenderer renderer = NewSprite("M03 camp " + marker, sprite, ground);
            renderer.color = tint;
            renderer.flipX = glances && index % 2 == 1;
            PlaceOnGround(renderer, ground);
            renderer.sortingOrder = SortingOrderFor(ground.y);
            cast.Add(new CampPerson
            {
                Marker = marker, Renderer = renderer, Phase = index * 1.61f,
                Facing = renderer.flipX, Glances = glances,
            });
            return true;
        }

        protected override void AnimateScene(float time)
        {
            // Veterans glance along the rank now and then; fewer, slower
            // glances than a festival crowd.
            foreach (CampPerson person in cast)
            {
                if (person.Renderer == null || !person.Glances)
                    continue;
                bool look = Mathf.Repeat(time * 0.13f + person.Phase, 1f) < 0.12f;
                bool flip = look ? !person.Facing : person.Facing;
                if (person.Renderer.flipX != flip)
                    person.Renderer.flipX = flip;
            }
            foreach (Cookfire fire in cookfires)
                if (fire.Light != null)
                    fire.Light.intensity = CookfireIntensity *
                        (0.8f + 0.32f * Mathf.PerlinNoise(time * 2.7f, fire.Phase * 13f));
        }
    }
}
