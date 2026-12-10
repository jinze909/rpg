using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class WhitewaterDefenseOverheadIntentMarkerTests
    {
        [Test]
        public void ResolveOverheadIntentKindPrioritizesDeathAndOffBalanceOverBaseIntent()
        {
            Assert.That(
                WhitewaterBridgeDefenseJuiceDirector.ResolveOverheadIntentKind(
                    S00TutorialIntent.Heavy, isAlive: false, isOffBalance: true),
                Is.EqualTo(S00OverheadIntentVisualKind.None),
                "Dead spearmen must never display an overhead intent marker.");

            Assert.That(
                WhitewaterBridgeDefenseJuiceDirector.ResolveOverheadIntentKind(
                    S00TutorialIntent.Thrust, isAlive: true, isOffBalance: true),
                Is.EqualTo(S00OverheadIntentVisualKind.OffBalance),
                "Off-balance spearmen must show the off-balance marker instead of their normal strike.");

            Assert.That(
                WhitewaterBridgeDefenseJuiceDirector.ResolveOverheadIntentKind(
                    S00TutorialIntent.Thrust, isAlive: true, isOffBalance: false),
                Is.EqualTo(S00OverheadIntentVisualKind.Thrust));
            Assert.That(
                WhitewaterBridgeDefenseJuiceDirector.ResolveOverheadIntentKind(
                    S00TutorialIntent.Heavy, isAlive: true, isOffBalance: false),
                Is.EqualTo(S00OverheadIntentVisualKind.Heavy));
            Assert.That(
                WhitewaterBridgeDefenseJuiceDirector.ResolveOverheadIntentKind(
                    S00TutorialIntent.Brace, isAlive: true, isOffBalance: false),
                Is.EqualTo(S00OverheadIntentVisualKind.Brace));
            Assert.That(
                WhitewaterBridgeDefenseJuiceDirector.ResolveOverheadIntentKind(
                    S00TutorialIntent.Sway, isAlive: true, isOffBalance: false),
                Is.EqualTo(S00OverheadIntentVisualKind.Sway));
            Assert.That(
                WhitewaterBridgeDefenseJuiceDirector.ResolveOverheadIntentKind(
                    S00TutorialIntent.Advance, isAlive: true, isOffBalance: false),
                Is.EqualTo(S00OverheadIntentVisualKind.Advance));
            Assert.That(
                WhitewaterBridgeDefenseJuiceDirector.ResolveOverheadIntentKind(
                    S00TutorialIntent.None, isAlive: true, isOffBalance: false),
                Is.EqualTo(S00OverheadIntentVisualKind.None));
        }

        [Test]
        public void OverheadIntentMarkersTrackThreeSpearmenAboveHeadAndCleanUpOnBattleEnd()
        {
            var host = new GameObject("S00 overhead intent test host");
            try
            {
                var director = host.AddComponent<WhitewaterBridgeDefenseJuiceDirector>();

                var a0 = new S00TutorialFigureAnchor(
                    new Vector3(1.0f, 0.5f, 0f), new Vector3(1.0f, 1.4f, 0f),
                    sortingLayerId: 0, sortingOrder: 20);
                var a1 = new S00TutorialFigureAnchor(
                    new Vector3(2.2f, 0.5f, 0f), new Vector3(2.2f, 1.5f, 0f),
                    sortingLayerId: 0, sortingOrder: 22);
                var a2 = new S00TutorialFigureAnchor(
                    new Vector3(3.4f, 0.5f, 0f), new Vector3(3.4f, 1.6f, 0f),
                    sortingLayerId: 0, sortingOrder: 24);

                S00TutorialFigureAnchor?[] anchors = { a0, a1, a2 };
                S00TutorialIntent[] intents =
                {
                    S00TutorialIntent.Thrust,
                    S00TutorialIntent.Sway,
                    S00TutorialIntent.Heavy,
                };
                bool[] alive = { true, true, true };
                bool[] offBalance = { false, false, false };

                director.SyncOverheadIntentMarkersForTest(anchors, intents, alive, offBalance, now: 0f);
                Assert.That(director.ActiveOverheadIntentMarkerCount, Is.EqualTo(3));

                SpriteRenderer m0 = director.GetOverheadIntentMarkerForTest(0);
                SpriteRenderer m1 = director.GetOverheadIntentMarkerForTest(1);
                SpriteRenderer m2 = director.GetOverheadIntentMarkerForTest(2);
                Assert.That(m0, Is.Not.Null);
                Assert.That(m1, Is.Not.Null);
                Assert.That(m2, Is.Not.Null);

                Assert.That(m0.transform.position.x, Is.EqualTo(a0.Top.x).Within(1e-4f));
                Assert.That(m0.transform.position.y, Is.GreaterThan(a0.Top.y));
                Assert.That(m1.transform.position.y, Is.GreaterThan(a1.Top.y));
                Assert.That(m2.transform.position.y, Is.GreaterThan(a2.Top.y));

                Assert.That(m0.sortingOrder, Is.GreaterThan(a0.SortingOrder));
                Assert.That(m1.sortingOrder, Is.GreaterThan(a1.SortingOrder));
                Assert.That(m2.sortingOrder, Is.GreaterThan(a2.SortingOrder));

                Assert.That(m0.sprite, Is.Not.Null);
                Assert.That(m1.sprite, Is.Not.Null);
                Assert.That(m2.sprite, Is.Not.Null);
                Assert.That(m0.sprite, Is.Not.SameAs(m1.sprite));
                Assert.That(m1.sprite, Is.Not.SameAs(m2.sprite));
                Assert.That(m0.color, Is.EqualTo(
                    WhitewaterBridgeDefenseJuiceDirector.ResolveOverheadIntentColor(
                        S00OverheadIntentVisualKind.Thrust)));
                Assert.That(m2.color, Is.EqualTo(
                    WhitewaterBridgeDefenseJuiceDirector.ResolveOverheadIntentColor(
                        S00OverheadIntentVisualKind.Heavy)));

                // Check the actual bottom edge of each marker at both bob extrema,
                // accounting for the per-slot bob phase offset.
                for (int i = 0; i < anchors.Length; i++)
                {
                    foreach (float phase in new[] { 0.25f, 0.75f })
                    {
                        director.SyncOverheadIntentMarkersForTest(anchors, intents, alive, offBalance,
                            now: phase / 2.2f - i * 0.17f);
                        SpriteRenderer marker = director.GetOverheadIntentMarkerForTest(i);
                        Assert.That(marker.bounds.min.y, Is.GreaterThanOrEqualTo(anchors[i].Value.Top.y + 0.05f),
                            $"Spearman {i}: the actual marker bottom must clear the head throughout its bob.");
                    }
                }

                // Spearman 0 falls, spearman 1 is off-balance, spearman 2 braces.
                alive[0] = false;
                offBalance[1] = true;
                intents[2] = S00TutorialIntent.Brace;
                director.SyncOverheadIntentMarkersForTest(anchors, intents, alive, offBalance, now: 0.25f);

                Assert.That(director.ActiveOverheadIntentMarkerCount, Is.EqualTo(2));
                Assert.That(m0.gameObject.activeSelf, Is.False, "Dead spearman marker must hide.");
                Assert.That(m1.gameObject.activeSelf, Is.True);
                Assert.That(m1.color, Is.EqualTo(
                    WhitewaterBridgeDefenseJuiceDirector.ResolveOverheadIntentColor(
                        S00OverheadIntentVisualKind.OffBalance)));
                Assert.That(m2.color, Is.EqualTo(
                    WhitewaterBridgeDefenseJuiceDirector.ResolveOverheadIntentColor(
                        S00OverheadIntentVisualKind.Brace)));

                director.CleanupVisuals();
                Assert.That(director.ActiveOverheadIntentMarkerCount, Is.Zero);
                Assert.That(director.GetOverheadIntentMarkerForTest(0), Is.Null);
                Assert.That(director.GetOverheadIntentMarkerForTest(1), Is.Null);
                Assert.That(director.GetOverheadIntentMarkerForTest(2), Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }
    }
}
