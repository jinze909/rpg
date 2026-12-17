using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// The west road's lantern poles are landmarks: one marks the foot of
    /// RC-05's hill path. A pole a nearer prop draws over is no landmark,
    /// and its dusk lamp must sit on the pole, not on whatever hides it.
    /// </summary>
    public sealed class WhiteReedDressingTests
    {
        private const string Pole = "lantern_pole";

        [Test]
        public void EveryLanternPoleIsInSightAndCarriesItsDuskLamp()
        {
            RpgMapDecor[] dressing = RpgCampaignPlace.WhiteReed.Dressing();
            var root = new GameObject("White Reed dressing test");
            RpgMapDecorRenderer decor = null;
            try
            {
                decor = RpgMapDecorRenderer.Build(root.transform, dressing,
                    RpgStageAtlas.LinchaoTexturePath, RpgStageAtlas.LinchaoDataPath);
                Assert.That(decor.Count, Is.EqualTo(dressing.Length));
                IReadOnlyList<SpriteRenderer> drawn = decor.Renderers;
                IReadOnlyList<RpgCampaignPlace.Lamp> lamps = RpgCampaignPlace.WhiteReedEvening.Lamps;
                int poles = 0;
                for (int i = 0; i < dressing.Length; i++)
                {
                    if (dressing[i].Sprite != Pole) continue;
                    poles++;
                    string name = $"pole at ({dressing[i].X}, {dressing[i].Y})";
                    Bounds pole = drawn[i].bounds;
                    float area = pole.size.x * pole.size.y;
                    float covered = 0f;
                    var hiders = new List<string>();
                    for (int j = 0; j < drawn.Count; j++)
                    {
                        if (j == i || drawn[j].sortingOrder < drawn[i].sortingOrder) continue;
                        float overlap = Overlap(pole, drawn[j].bounds);
                        if (overlap <= 0f) continue;
                        covered += overlap;
                        hiders.Add($"{dressing[j].Sprite} at ({dressing[j].X}, {dressing[j].Y})");
                    }
                    Assert.That(covered / area, Is.LessThan(0.25f),
                        $"The {name} is drawn over by " + string.Join(", ", hiders));
                    Assert.That(lamps.Any(lamp =>
                            Mathf.Abs(lamp.Position.x - pole.center.x) < 0.25f &&
                            lamp.Position.y > pole.center.y && lamp.Position.y <= pole.max.y),
                        Is.True, $"At dusk the {name} carries a lamp at its top.");
                }
                Assert.That(poles, Is.EqualTo(3), "Two on the quay, one at the hill path.");

                // RC-05: the hill path's pole stands at the head of its alcove.
                Vector2Int hillPath = RpgCampaignRoute.HillPath;
                int marker = System.Array.FindIndex(dressing, d => d.Sprite == Pole &&
                    d.X >= hillPath.x && d.X <= hillPath.x + 1 && d.Y > hillPath.y);
                Assert.That(marker, Is.GreaterThanOrEqualTo(0),
                    "A lantern pole at the head of the hill-path alcove marks where the path climbs.");
            }
            finally
            {
                decor?.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        // ST-01 and RC-01 both stop at the blue flatbread stall; RC-01's
        // card has the ferryman frying at it. Someone stands behind the
        // counter: drawn behind the stall, centred on it, head above the awning.
        [Test]
        public void TheBlueStallHasItsCookBehindTheCounter()
        {
            RpgMapDecor[] dressing = RpgCampaignPlace.WhiteReed.Dressing();
            int stallIndex = System.Array.FindIndex(dressing, d => d.Sprite == "stall_blue_snacks");
            Assert.That(stallIndex, Is.GreaterThanOrEqualTo(0));
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            Assert.That(art, Is.Not.Null);
            RpgCampaignPlace.Figure[] cooks = RpgCampaignPlace.WhiteReed.Cast(art)
                .Where(f => f.Name == "Flatbread cook").ToArray();
            Assert.That(cooks.Length, Is.EqualTo(1), "One cook at the blue stall.");
            RpgCampaignPlace.Figure cook = cooks[0];
            Assert.That(cook.Sprite, Is.Not.Null);
            Assert.That(cook.Shown, Is.Null, "The stall is staffed whenever the road is walked.");
            Assert.That(RpgCampaignPlace.WhiteReedEvening.Cast(art).Any(f => f.Name == cook.Name), Is.True,
                "At dusk too.");

            var root = new GameObject("White Reed stall test");
            RpgMapDecorRenderer decor = null;
            RpgMapActorVisualBinder actor = null;
            try
            {
                decor = RpgMapDecorRenderer.Build(root.transform, dressing,
                    RpgStageAtlas.LinchaoTexturePath, RpgStageAtlas.LinchaoDataPath);
                SpriteRenderer stall = decor.Renderers[stallIndex];
                actor = new RpgMapActorVisualBinder(root.transform, cook.Name, cook.Sprite,
                    baseSortingOrder: cook.Order);
                actor.Sync(cook.Spot, cook.Facing, RpgActorVisualState.Idle);
                SpriteRenderer drawn = root.transform.Find(cook.Name).GetComponent<SpriteRenderer>();
                Bounds stallBounds = stall.bounds;
                Bounds cookBounds = drawn.bounds;

                Assert.That(drawn.sortingOrder, Is.LessThan(stall.sortingOrder), "Behind the counter.");
                Assert.That(Mathf.Abs(cookBounds.center.x - stallBounds.center.x), Is.LessThan(0.5f),
                    $"Centred on the stall: cook {cookBounds}, stall {stallBounds}.");
                Assert.That(cookBounds.max.y, Is.GreaterThan(stallBounds.max.y + 0.35f),
                    $"Head and shoulders above the awning: cook {cookBounds}, stall {stallBounds}.");
                float hidden = Overlap(cookBounds, stallBounds) / (cookBounds.size.x * cookBounds.size.y);
                Assert.That(hidden, Is.GreaterThan(0.05f).And.LessThan(0.6f),
                    $"Standing at the counter, not floating above or swallowed by it: cook {cookBounds}, stall {stallBounds}.");
            }
            finally
            {
                actor?.Dispose();
                decor?.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        private static float Overlap(Bounds a, Bounds b)
        {
            float width = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x);
            float height = Mathf.Min(a.max.y, b.max.y) - Mathf.Max(a.min.y, b.min.y);
            return width > 0f && height > 0f ? width * height : 0f;
        }
    }
}
