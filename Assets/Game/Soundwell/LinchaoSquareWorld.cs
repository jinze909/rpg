using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Soundwell
{
    /// <summary>
    /// M00 Memorial Day in Linchao as a sunlit harbor town: the memorial
    /// plaza with the stele, statue and small stage, market stalls, rows of
    /// townhouses, the quay and the sea, and a festival crowd. The player
    /// roams the plaza freely (the walk mask comes from the map); the scene
    /// logic in M00MemorialSquare keeps every phase and reach check.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class LinchaoSquareWorld : RpgStageWorld
    {
        public const string RootName = "M00 Linchao square world";
        public const string WorldCameraName = "M00 Linchao world camera";

        private const string Stone = "M00 memorial stone";
        private const string Statue = "M00 memorial statue";
        private const string Xiaodou = "M00 Xiaodou in oversized uniform";

        private static readonly HashSet<string> Replaced = new HashSet<string>(StringComparer.Ordinal)
        {
            "M00 daylight harbor sky", "M00 distant harbor water", "M00 memorial square paving",
            "M00 small stage",
        };

        private static readonly HashSet<string> MirroredNames = new HashSet<string>(StringComparer.Ordinal)
        {
            Stone, Statue, Xiaodou, "M00 old woman wiping Hao Lie’s name",
            "M00 blue-cuffed watcher left", "M00 blue-cuffed watcher right", "M00 player",
        };

        // The stele and statue stand on the map's plinth; the stage actor
        // stands on the platform and is drawn in front of it.
        private static readonly Vector2 StoneGround = new Vector2(50.5f, 22.55f);
        private static readonly Vector2 StatueGround = new Vector2(51.95f, 23.7f);
        private const float OnStageLift = 0.45f;
        private const float OnStageSortY = 21.9f;

        private sealed class Townsperson
        {
            public SpriteRenderer Renderer;
            public float Phase;
            public bool Facing;
        }

        private readonly List<Townsperson> crowd = new List<Townsperson>();

        protected override string ObjectPrefix => "Linchao";
        protected override string MirrorPrefix => "M00 world ";
        protected override string CameraName => WorldCameraName;
        protected override ICollection<string> ReplacedStageArt => Replaced;
        protected override string PlayerStageName => "M00 player";
        protected override Color GlobalLightColor => new Color(1f, 0.95f, 0.86f);
        protected override float GlobalLightIntensity => 1f;
        protected override Color BackgroundColor => new Color(0.36f, 0.56f, 0.72f);
        // M00 keeps its title and narration plates at the top and the objective
        // footer at the bottom: frame the player in the free band between them.
        protected override float FocusDropBelowPlayer => -0.9f;

        protected override bool IsMirrored(string stageName) => MirroredNames.Contains(stageName);

        public int TownspersonCount => crowd.Count;

        /// <summary>Build the town for a live M00 square; null keeps the flat stage.</summary>
        public static LinchaoSquareWorld Attach(Component owner, Transform authoredView) =>
            AttachWorld<LinchaoSquareWorld>(owner, authoredView, RootName,
                RpgStageMap.LinchaoSquarePath, RpgStageAtlas.LinchaoTexturePath, RpgStageAtlas.LinchaoDataPath);

        protected override Vector2 GroundPoint(StageMirror mirror, Vector2 stage)
        {
            if (mirror.Name == Stone)
                return StoneGround;
            if (mirror.Name == Statue)
                return StatueGround;
            Vector2 ground = Map.StageToWorld(stage);
            if (mirror.Name == Xiaodou)
                ground.y += OnStageLift;
            return ground;
        }

        protected override int SortingOrderFor(StageMirror mirror, Vector2 ground) =>
            mirror.Name == Xiaodou ? SortingOrderFor(OnStageSortY) : SortingOrderFor(ground.y);

        protected override void BuildScene()
        {
            // Waves on the quay and a sea breeze over the festival.
            AddAmbience(RpgAmbience.HarborDay(2401), 0.28f);
            BuildCrowd();
        }

        // Festival-goers and vendors at the map's crowd and vendor markers,
        // drawn from the game's own character art with small tints so the
        // plaza reads as busy without new character sheets.
        private void BuildCrowd()
        {
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            if (art == null)
                return;
            Sprite[] people =
            {
                art.SeranLetterCarrier, art.HarborRepairer, art.WhitewaterRetreatCook, art.OuterHarborFisher,
                art.M03VeteranNetMender, art.WhitewaterYoungShieldBearer, art.RescueRiggerIdle,
                art.M03VeteranTidalGuide, art.HarborRepairer, art.SeranLetterCarrier,
                art.OuterHarborFisher, art.WhitewaterRetreatCook,
            };
            Color[] tints =
            {
                Color.white, new Color(1f, 0.86f, 0.78f), new Color(0.84f, 0.9f, 1f), Color.white,
                new Color(1f, 0.96f, 0.82f), new Color(0.95f, 0.85f, 0.95f), Color.white,
                new Color(0.86f, 1f, 0.9f), new Color(1f, 0.84f, 0.84f), Color.white,
                new Color(0.88f, 0.92f, 1f), new Color(1f, 0.93f, 0.84f),
            };
            for (int i = 0; i < people.Length; i++)
                AddTownsperson("crowd_" + (i + 1), people[i], tints[i], i);
            AddTownsperson("vendor_1", art.MiningFamilySaltVendor, Color.white, 20);
            AddTownsperson("vendor_2", art.OuterHarborFisher, new Color(0.9f, 0.95f, 1f), 21);
            AddTownsperson("vendor_3", art.HarborRepairer, new Color(1f, 0.9f, 0.8f), 22);
        }

        private void AddTownsperson(string marker, Sprite sprite, Color tint, int index)
        {
            if (sprite == null || !Map.TryGetMarker(marker, out Vector2Int cell))
                return;
            var ground = new Vector2(cell.x + 0.5f + ((index * 37) % 5 - 2) * 0.08f, cell.y + 0.3f);
            SpriteRenderer renderer = NewSprite("Linchao townsperson " + marker, sprite, ground);
            renderer.color = tint;
            renderer.flipX = index % 2 == 1;
            PlaceOnGround(renderer, ground);
            renderer.sortingOrder = SortingOrderFor(ground.y);
            crowd.Add(new Townsperson { Renderer = renderer, Phase = index * 1.37f, Facing = renderer.flipX });
        }

        // Festival-goers glance around now and then.
        protected override void AnimateScene(float time)
        {
            foreach (Townsperson person in crowd)
            {
                if (person.Renderer == null)
                    continue;
                bool look = Mathf.Repeat(time * 0.23f + person.Phase, 1f) < 0.18f;
                bool flip = look ? !person.Facing : person.Facing;
                if (person.Renderer.flipX != flip)
                    person.Renderer.flipX = flip;
            }
        }
    }
}
