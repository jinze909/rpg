using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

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

        [Test]
        public void OverheadIntentMarkersClearObjectivePlateIn960x540WorldProjection()
        {
            const float screenWidth = 960f;
            const float screenHeight = 540f;
            const float aspect = screenWidth / screenHeight;

            var root = new GameObject("S00 overhead screen clearance probe");
            WhitewaterCrossingWorld world = null;
            try
            {
                var art = RpgPixelArtManifest.LoadDefault();
                Assert.That(art, Is.Not.Null);
                Assert.That(art.FerryGuideSideIdle, Is.Not.Null);
                Assert.That(art.BridgeGuardIdle, Is.Not.Null);

                var stageCanvas = new GameObject("S00 Whitewater playable canvas", typeof(RectTransform), typeof(Canvas))
                    .GetComponent<Canvas>();
                stageCanvas.transform.SetParent(root.transform, false);
                stageCanvas.renderMode = RenderMode.ScreenSpaceOverlay;

                CreateStageImage(stageCanvas.transform, "S00 player", art.FerryGuideSideIdle, new Vector2(130f, 14f));
                CreateStageImage(stageCanvas.transform, WhitewaterPrelude.DefenseFigureName(0), art.BridgeGuardIdle, new Vector2(28f, 15f));
                Image middle = CreateStageImage(stageCanvas.transform, WhitewaterPrelude.DefenseFigureName(1), art.BridgeGuardIdle, new Vector2(3f, 22f));
                CreateStageImage(stageCanvas.transform, WhitewaterPrelude.DefenseFigureName(2), art.BridgeGuardIdle, new Vector2(-22f, 20f));

                world = WhitewaterCrossingWorld.Attach(root.transform, stageCanvas);
                Assert.That(world, Is.Not.Null);
                world.Sync();
                Assert.That(S00TutorialBattleEffects.TryGetFigureAnchor(world, 1, out S00TutorialFigureAnchor approaching), Is.True);
                middle.rectTransform.anchoredPosition = new Vector2(3f, 8f);
                world.Sync();
                Assert.That(S00TutorialBattleEffects.TryGetFigureAnchor(world, 1, out S00TutorialFigureAnchor lower), Is.True);
                Assert.That(approaching.Center.y, Is.GreaterThan(lower.Center.y + 0.05f),
                    "The authored pre-battle lane must not be remapped before the defense HUD is active.");

                var defence = root.AddComponent<WhitewaterDefenseEncounter>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                MethodInfo buildHud = typeof(WhitewaterDefenseEncounter).GetMethod("BuildHud", flags);
                MethodInfo layoutHud = typeof(WhitewaterDefenseEncounter).GetMethod("LayoutForViewportAspect", flags);
                Assert.That(buildHud, Is.Not.Null);
                Assert.That(layoutHud, Is.Not.Null);
                buildHud.Invoke(defence, null);
                layoutHud.Invoke(defence, new object[] { aspect });

                middle.rectTransform.anchoredPosition = new Vector2(3f, 25f);
                world.Sync();
                world.SnapCameraToFocus();

                Camera worldCamera = world.WorldCamera;
                Assert.That(worldCamera, Is.Not.Null);
                worldCamera.orthographic = true;
                worldCamera.aspect = aspect;
                worldCamera.orthographicSize = RpgCameraRig.ReferenceHeight / (2f * RpgCameraRig.PixelsPerUnit);

                Canvas hud = root.GetComponentsInChildren<Canvas>(true)
                    .Single(c => c.name == "S00 ORK bridgehead defence HUD");
                var objectiveRect = (RectTransform)hud.transform.Find("S00 bridgehead objective");
                Assert.That(objectiveRect, Is.Not.Null);

                float plateMinX = objectiveRect.anchoredPosition.x - objectiveRect.sizeDelta.x * 0.5f + screenWidth * 0.5f;
                float plateMaxX = objectiveRect.anchoredPosition.x + objectiveRect.sizeDelta.x * 0.5f + screenWidth * 0.5f;
                float plateMinY = objectiveRect.anchoredPosition.y - objectiveRect.sizeDelta.y * 0.5f + screenHeight * 0.5f;

                var anchors = new S00TutorialFigureAnchor?[3];
                for (int i = 0; i < 3; i++)
                {
                    Assert.That(S00TutorialBattleEffects.TryGetFigureAnchor(world, i, out S00TutorialFigureAnchor anchor),
                        Is.True, $"Expected mirrored world anchor for spearman {i}.");
                    anchors[i] = anchor;
                }

                var director = root.AddComponent<WhitewaterBridgeDefenseJuiceDirector>();
                S00TutorialIntent[] intents =
                {
                    S00TutorialIntent.Thrust,
                    S00TutorialIntent.Heavy,
                    S00TutorialIntent.Advance,
                };
                bool[] alive = { true, true, true };
                bool[] offBalance = { false, false, false };

                int middleOverlapPhases = 0;
                for (int i = 0; i < anchors.Length; i++)
                {
                    foreach (float phase in new[] { 0.25f, 0.75f })
                    {
                        director.SyncOverheadIntentMarkersForTest(anchors, intents, alive, offBalance,
                            now: phase / 2.2f - i * 0.17f);
                        SpriteRenderer marker = director.GetOverheadIntentMarkerForTest(i);
                        Assert.That(marker, Is.Not.Null);

                        Bounds bounds = marker.bounds;
                        Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(anchors[i].Value.Top.y + 0.05f),
                            $"Spearman {i}: marker bottom must stay above the sprite head at phase {phase}.");

                        Vector3 minVp = worldCamera.WorldToViewportPoint(bounds.min);
                        Vector3 maxVp = worldCamera.WorldToViewportPoint(bounds.max);
                        float markerMinX = minVp.x * screenWidth;
                        float markerMaxX = maxVp.x * screenWidth;
                        float markerMinY = minVp.y * screenHeight;
                        float markerMaxY = maxVp.y * screenHeight;

                        Assert.That(markerMinX, Is.GreaterThanOrEqualTo(0f), $"Spearman {i}: marker clipped left.");
                        Assert.That(markerMaxX, Is.LessThanOrEqualTo(screenWidth), $"Spearman {i}: marker clipped right.");
                        Assert.That(markerMinY, Is.GreaterThanOrEqualTo(0f), $"Spearman {i}: marker clipped bottom.");
                        Assert.That(markerMaxY, Is.LessThanOrEqualTo(screenHeight), $"Spearman {i}: marker clipped top.");

                        if (markerMaxX > plateMinX && markerMinX < plateMaxX)
                        {
                            if (i == 1)
                                middleOverlapPhases++;
                            Assert.That(markerMaxY, Is.LessThanOrEqualTo(plateMinY - 2f),
                                $"Spearman {i} (phase {phase}): marker top ({markerMaxY:F1}px) must clear " +
                                $"S00 bridgehead objective bottom ({plateMinY:F1}px).");
                        }
                    }
                }

                Assert.That(middleOverlapPhases, Is.EqualTo(2),
                    "The middle spearman must exercise the plate clearance assertion at both bob extrema.");

                director.CleanupVisuals();
            }
            finally
            {
                world?.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        private static Image CreateStageImage(Transform parent, string name, Sprite sprite, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = new Vector2(32f, 32f);
            return image;
        }
    }
}
