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

        private static float Overlap(Bounds a, Bounds b)
        {
            float width = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x);
            float height = Mathf.Min(a.max.y, b.max.y) - Mathf.Max(a.min.y, b.min.y);
            return width > 0f && height > 0f ? width * height : 0f;
        }
    }
}
