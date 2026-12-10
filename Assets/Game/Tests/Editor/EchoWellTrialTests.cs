using System.Collections;
using System.Linq;
using GamingIsLove.Makinom;
using GamingIsLove.ORKFramework;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Audio;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Rpg.Tests.Editor
{
    public sealed class EchoWellTrialTests
    {
        [Test]
        public void PortraitBattleCardsUseTheNativeUpperBandWithoutCoveringTheWorld()
        {
            const float pixelsPerUiUnit = 1f / 3f;
            const float upperBandPixels = 310f;
            const int rows = 3;
            Vector2 fit = EchoWellView.PortraitBattleCardLayout(320f, 800f, upperBandPixels,
                pixelsPerUiUnit, rows);
            Assert.That(fit.x, Is.GreaterThan(2f));
            Assert.That((2f * EchoWellView.BattleCardWidth * fit.x + 42f) * pixelsPerUiUnit,
                Is.LessThanOrEqualTo(320.1f), "Both columns and their gap must fit.");
            float stack = (rows * EchoWellView.BattleCardHeight + (rows - 1) * 6f) * fit.x;
            float outline = 2f * fit.x;
            Assert.That((fit.y + stack + outline) * pixelsPerUiUnit, Is.EqualTo(304f).Within(0.1f),
                "Even the active outline must stop six pixels before the camera viewport.");
            Assert.That((fit.y - outline) * pixelsPerUiUnit, Is.GreaterThanOrEqualTo(64f),
                "The stack must not occupy the upper caption area.");
            Vector2 fourRows = EchoWellView.PortraitBattleCardLayout(320f, 800f, upperBandPixels,
                pixelsPerUiUnit, 4);
            Assert.That(fourRows.x, Is.EqualTo(fit.x).Within(0.001f));
            Assert.That(fit.y - fourRows.y, Is.EqualTo((EchoWellView.BattleCardHeight + 6f) * fit.x).Within(0.1f),
                "An extra row must move the entire stack up without changing the world gap.");
            Vector2 fallback = new Vector2(1f, 14f);
            Assert.That(EchoWellView.PortraitBattleCardLayout(960f, 540f, 90f, 1f, rows),
                Is.EqualTo(fallback));
            Assert.That(EchoWellView.PortraitBattleCardLayout(320f, 800f, 35f, pixelsPerUiUnit, rows),
                Is.EqualTo(fallback));
            Assert.That(EchoWellView.PortraitBattleCardLayout(320f, 800f, 310f, pixelsPerUiUnit, rows, 230f),
                Is.EqualTo(fallback));
            Assert.That(EchoWellView.PortraitBattleCardLayout(320f, 800f, 310f, 0f, rows),
                Is.EqualTo(fallback));
        }

        [Test]
        public void PortraitBattleCardTextUsesCanvasDensityInsteadOfStretchingSmallGlyphs()
        {
            var canvas = new GameObject("native card canvas", typeof(RectTransform), typeof(Canvas));
            var card = new GameObject("scaled card", typeof(RectTransform));
            var text = new GameObject("card name", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                .GetComponent<Text>();
            try
            {
                card.transform.SetParent(canvas.transform, false);
                text.transform.SetParent(card.transform, false);
                var rect = text.rectTransform;
                rect.anchoredPosition = new Vector2(-30f, 10f);
                var originalSize = new Vector2(140f, 18f);
                float magnification = EchoWellView.PortraitBattleCardLayout(320f, 800f, 310f, 1f / 3f, 3).x;
                card.transform.localScale = Vector3.one * magnification;

                EchoWellView.ApplyBattleCardTextDensity(text, magnification, 14, 17, originalSize, 24f);
                Assert.That(text.fontSize / 3f, Is.GreaterThanOrEqualTo(11f),
                    "The tiny original glyph raster must not simply be enlarged.");
                Assert.That(rect.lossyScale.x, Is.EqualTo(1f).Within(0.001f));
                Assert.That(rect.sizeDelta.x / magnification, Is.EqualTo(originalSize.x).Within(0.001f));
                Assert.That(rect.sizeDelta.y / magnification, Is.EqualTo(24f).Within(0.001f));
                Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2(-30f, 10f)));

                card.transform.localScale = Vector3.one;
                EchoWellView.ApplyBattleCardTextDensity(text, 1f, 14, 17, originalSize, 24f);
                Assert.That(text.fontSize, Is.EqualTo(14));
                Assert.That(rect.sizeDelta, Is.EqualTo(originalSize));
                Assert.That(rect.localScale, Is.EqualTo(Vector3.one));
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void CameraCanFrameASecondAuthoredRoomSizeWithoutChangingConstants()
        {
            var root = new GameObject("smaller trial camera root");
            var camObject = new GameObject("configurable trial camera");
            var player = new GameObject("smaller trial leader");
            try
            {
                player.transform.SetParent(root.transform, false);
                var body = player.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Kinematic;
                var camera = camObject.AddComponent<Camera>();
                camera.orthographic = true;
                camera.aspect = 1f;
                var rig = camObject.AddComponent<RpgCameraRig>();
                var field = typeof(RpgCameraRig).GetField("trialHalfExtents",
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic);
                Assert.That(field, Is.Not.Null);
                field.SetValue(rig, new Vector2(4f, 3.2f));
                rig.Initialize(camera, player.transform, root.transform);
                rig.RefreshFraming();
                Assert.That(rig.VirtualCamera.Lens.OrthographicSize,
                    Is.GreaterThanOrEqualTo(5.625f));
                Assert.That(rig.VirtualCamera.Lens.OrthographicSize,
                    Is.LessThan(8.5f),
                    "The camera lens must use the scene-owned room footprint.");
            }
            finally
            {
                Object.DestroyImmediate(camObject);
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NonFiniteAuthoredCameraValuesCannotPoisonTheLensOrFocus()
        {
            var root = new GameObject("invalid authored camera room");
            var cameraObject = new GameObject("invalid authored camera");
            var leader = new GameObject("finite leader");
            try
            {
                leader.transform.SetParent(root.transform, false);
                leader.transform.localPosition = new Vector3(6f, -2f, 0f);
                var camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = true;
                camera.aspect = 1f;
                var rig = cameraObject.AddComponent<RpgCameraRig>();
                rig.Initialize(camera, leader.transform, root.transform);

                var flags = System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic;
                var owner = typeof(RpgCameraRig);
                owner.GetField("trialHalfExtents", flags).SetValue(rig,
                    new Vector2(float.NaN, float.PositiveInfinity));
                owner.GetField("followFactors", flags).SetValue(rig,
                    new Vector2(float.NaN, float.NegativeInfinity));
                owner.GetField("maxFollowOffsets", flags).SetValue(rig,
                    new Vector2(float.PositiveInfinity, float.NaN));
                owner.GetField("trialEdgeMargin", flags).SetValue(rig, float.NaN);
                rig.RefreshFraming();

                Assert.That(rig.VirtualCamera.Lens.OrthographicSize,
                    Is.EqualTo(8.5f).Within(0.01f),
                    "Invalid authored floats must fall back to the live room lens.");
                Vector3 centre = rig.FramingTarget.position;
                Assert.That(float.IsNaN(centre.x) || float.IsInfinity(centre.x), Is.False);
                Assert.That(float.IsNaN(centre.y) || float.IsInfinity(centre.y), Is.False);
                Assert.That(centre.x, Is.EqualTo(0.25f).Within(0.001f),
                    "At square aspect, horizontal pixel-safe pan is limited by the room edge.");
                Assert.That(centre.y, Is.EqualTo(-0.3125f).Within(0.001f));
            }
            finally
            {
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(leader);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RescueArrivalAndThreatThresholdsAreLevelOwnedFields()
        {
            // A new authored scene can alter these thresholds without
            // silently changing Makinom rescue/route state rules.
            var owner = typeof(TrialFlowController);
            var flags = System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance;
            var fields = new[]
            {
                "safePointPlayerReach", "surveyorSafeArrivalReach",
                "routeMarkerArrivalReach", "cartKitArrivalReach", "returnedBeastLocalY"
            };
            foreach (string field in fields)
                Assert.That(owner.GetField(field, flags), Is.Not.Null,
                    "Missing scene-configurable Story 003 action threshold: " + field);
        }

        [Test]
        public void EscortGateRegionMatchesLocalRouteAcrossTranslatedAndRotatedRoots()
        {
            var root = new GameObject("Escort gate region fixture");
            try
            {
                var cases = new[]
                {
                    (x: -1.2f, expected: EchoWellView.EscortGateRegion.SafeSide),
                    (x: -0.4f, expected: EchoWellView.EscortGateRegion.GatePassage),
                    (x: 0.4f, expected: EchoWellView.EscortGateRegion.GatePassage),
                    (x: 1.4f, expected: EchoWellView.EscortGateRegion.FarSide)
                };
                foreach (Vector3 offset in new[] { Vector3.zero, new Vector3(20f, -11f), new Vector3(-20f, 11f) })
                foreach (float angle in new[] { 0f, 90f, 180f, 270f })
                {
                    root.transform.position = offset;
                    root.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                    foreach (var sample in cases)
                    {
                        Vector2 world = root.transform.TransformPoint(new Vector3(sample.x, 0.3f));
                        Assert.That(EchoWellView.EscortRegionAt(root.transform, world),
                            Is.EqualTo(sample.expected), $"offset {offset}, angle {angle}, x {sample.x}");
                    }
                }
                root.transform.position = Vector3.zero;
                root.transform.rotation = Quaternion.identity;
                Assert.That(EchoWellView.EscortRegionAt(root.transform, new Vector2(-0.65f, 0f)),
                    Is.EqualTo(EchoWellView.EscortGateRegion.SafeSide));
                Assert.That(EchoWellView.EscortRegionAt(root.transform, new Vector2(0.85f, 0f)),
                    Is.EqualTo(EchoWellView.EscortGateRegion.GatePassage));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CameraFramingFollowsTranslatedTrialInsteadOfWorldOrigin()
        {
            var root = new GameObject("offset EchoWell camera root");
            var cameraObject = new GameObject("EchoWell camera translation test");
            var leader = new GameObject("offset EchoWell leader");
            try
            {
                root.transform.position = new Vector3(12f, -7f, 0f);
                leader.transform.SetParent(root.transform, false);
                leader.transform.localPosition = new Vector3(6f, -2f, 0f);
                var body = leader.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Kinematic;
                body.position = root.transform.TransformPoint(new Vector2(6f, -2f));

                var camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = true;
                camera.aspect = 16f / 9f;
                var rig = cameraObject.AddComponent<RpgCameraRig>();
                rig.Initialize(camera, leader.transform, root.transform);
                rig.RefreshFraming();

                Vector3 local = root.transform.InverseTransformPoint(
                    rig.FramingTarget.position);
                Assert.That(local.x, Is.EqualTo(0.8125f).Within(0.063f),
                    "The camera should follow the leader gently in trial-local coordinates.");
                Assert.That(local.y, Is.EqualTo(-0.3125f).Within(0.001f));
                Assert.That(rig.FramingTarget.position.x,
                    Is.GreaterThan(root.transform.position.x),
                    "The camera must frame the translated level instead of world origin.");
                Assert.That(rig.FramingTarget.position.y,
                    Is.EqualTo(root.transform.position.y + local.y).Within(0.001f));

                // A later scene relocation must move the framing with the
                // same room rather than leaving the focus at the old origin.
                Vector3 before = rig.FramingTarget.position;
                root.transform.position += new Vector3(-5f, 4f, 0f);
                body.position = root.transform.TransformPoint(new Vector2(6f, -2f));
                rig.RefreshFraming();
                Vector3 moved = rig.FramingTarget.position;
                Assert.That(moved.x - before.x, Is.EqualTo(-5f).Within(0.001f));
                Assert.That(moved.y - before.y, Is.EqualTo(4f).Within(0.001f));
            }
            finally
            {
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(leader);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CameraFramingKeepsAllRotatedTrialCornersVisibleOnNarrowScreens()
        {
            var root = new GameObject("rotated and translated EchoWell camera root");
            var cameraObject = new GameObject("EchoWell rotated camera test");
            var leader = new GameObject("rotated trial leader");
            try
            {
                root.transform.position = new Vector3(9f, -5f, 0f);
                leader.transform.SetParent(root.transform, false);
                var body = leader.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Kinematic;
                var camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = true;
                camera.aspect = 16f / 9f;
                var rig = cameraObject.AddComponent<RpgCameraRig>();
                rig.Initialize(camera, leader.transform, root.transform);

                foreach (float angle in new[] { 0f, 45f, 90f, 180f })
                foreach (float aspect in new[] { 16f / 9f, 1f, 9f / 16f })
                foreach (Vector2 leaderLocal in new[] {
                    new Vector2(-6f, 2f), new Vector2(6f, -2f) })
                {
                    root.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                    camera.aspect = aspect;
                    body.position = root.transform.TransformPoint(leaderLocal);
                    rig.RefreshFraming();
                    Vector3 centre = rig.FramingTarget.position;
                    float halfHeight = rig.VirtualCamera.Lens.OrthographicSize;
                    if (angle == 0f && Mathf.Approximately(aspect, 1f))
                        Assert.That(halfHeight, Is.EqualTo(8.5f).Within(0.01f),
                            "Unrotated square framing must keep the existing live ORK lens.");
                    float halfWidth = halfHeight * aspect;
                    foreach (float x in new[] { -8.1f, 8.1f })
                    foreach (float y in new[] { -3.2f, 3.2f })
                    {
                        Vector3 corner = root.transform.TransformPoint(
                            new Vector3(x, y, 0f));
                        Assert.That(Mathf.Abs(corner.x - centre.x) + 0.12f,
                            Is.LessThanOrEqualTo(halfWidth + 0.001f),
                            "A rotated level cannot crop an exit horizontally at angle " +
                            angle + " and aspect " + aspect);
                        Assert.That(Mathf.Abs(corner.y - centre.y) + 0.12f,
                            Is.LessThanOrEqualTo(halfHeight + 0.001f),
                            "A rotated level cannot crop an exit vertically at angle " +
                            angle + " and aspect " + aspect);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(leader);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void StaleGameplayInputBeforeTrialInitializationCannotMutateOrExitTheScene()
        {
            // A scene-load/UI handoff may deliver the last keyboard/controller
            // press before EchoWellTrial.Start creates its ORK/Makinom owners.
            // Both entry points must ignore it instead of dereferencing the
            // missing player body or starting an unintended Bootstrap load.
            var root = new GameObject("Uninitialized EchoWell input regression");
            try
            {
                var trial = root.AddComponent<EchoWellTrial>();
                Assert.That(trial.IsReady, Is.False);
                Assert.DoesNotThrow(() => trial.ApplyInput(Vector2.left,
                    true, true, true, true, true));
                var lateBack = RpgControlFrame.FromActions(Vector2.left,
                    true, true, true, true, true, true);
                Assert.DoesNotThrow(() => trial.ApplyControls(lateBack));
                Assert.That(trial.IsReady, Is.False);
                Assert.That(trial.ActionMenuOpen, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void BattleChooserActorLookupIgnoresDestroyedOrMissingActors()
        {
            var actor = new GameObject("EchoWell ORK chooser actor lookup");
            var actors = new[] { actor };
            try
            {
                Assert.That(EchoWellTrial.ResolveBattleActor(actors, 0),
                    Is.SameAs(actor.transform),
                    "A live ORK combatant must retain its real world transform.");
                Assert.That(EchoWellTrial.ResolveBattleActor(actors, -1), Is.Null);
                Assert.That(EchoWellTrial.ResolveBattleActor(actors, actors.Length), Is.Null);
                Assert.That(EchoWellTrial.ResolveBattleActor(null, 0), Is.Null);
                Object.DestroyImmediate(actor);
                Assert.That(EchoWellTrial.ResolveBattleActor(actors, 0), Is.Null,
                    "A destroyed ORK actor must not throw while publishing battle HUD state.");
            }
            finally
            {
                if (actor != null)
                    Object.DestroyImmediate(actor);
            }
        }

        [Test]
        public void OrkGateReachTracksTheRealRotatedTrialPanel()
        {
            var root = new GameObject("moved rotated EchoWell battle gate");
            var rescuer = new GameObject("living ORK gate actor");
            try
            {
                root.transform.position = new Vector3(6f, -2f, 0f);
                root.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                Vector2 panelWorld = root.transform.TransformPoint(
                    new Vector3(-0.55f, 0f, 0f));
                rescuer.transform.position = panelWorld + Vector2.up * 0.77f;

                Assert.That(EchoWellTrial.IsLiveActorAtGate(rescuer, panelWorld),
                    Is.True, "A living actor at the visible panel must be able to operate it.");
                rescuer.transform.position = panelWorld + Vector2.right * 0.81f;
                Assert.That(EchoWellTrial.IsLiveActorAtGate(rescuer, panelWorld),
                    Is.False, "The 0.8 world-unit reach check must still reject distant actors.");

                rescuer.transform.position = new Vector3(-0.55f, 0f, 0f);
                Assert.That(EchoWellTrial.IsLiveActorAtGate(rescuer, panelWorld),
                    Is.False, "The old world-origin panel cannot open a rotated scene gate.");
                rescuer.transform.position = panelWorld;
                rescuer.SetActive(false);
                Assert.That(EchoWellTrial.IsLiveActorAtGate(rescuer, panelWorld),
                    Is.False, "Retired ORK actors cannot operate a panel at any position.");
                Assert.That(EchoWellTrial.IsLiveActorAtGate(null, panelWorld),
                    Is.False);
            }
            finally
            {
                Object.DestroyImmediate(rescuer);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OrkGateReachUsesAcceptedPhysicsStepInsteadOfStaleVisualPosition()
        {
            var actor = new GameObject("ORK stepped gate rescuer");
            try
            {
                Vector2 panel = new Vector2(4.3f, -2.5f);
                var body = actor.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Kinematic;
                body.gravityScale = 0f;
                actor.transform.position = panel + Vector2.right * 1.2f;
                body.position = panel + Vector2.right * 0.40f;
                Assert.That(EchoWellTrial.IsLiveActorAtGate(actor, panel), Is.True,
                    "The accepted ORK Rigidbody step must make the nearby physical gate operable.");

                body.position = panel + Vector2.right * 0.81f;
                Assert.That(EchoWellTrial.IsLiveActorAtGate(actor, panel), Is.False,
                    "A newer physical step outside gate reach must revoke stale visual eligibility.");
                body.position = panel;
                actor.SetActive(false);
                Assert.That(EchoWellTrial.IsLiveActorAtGate(actor, panel), Is.False,
                    "A retired scene actor cannot use a gate even with an in-range physics body.");
            }
            finally
            {
                Object.DestroyImmediate(actor);
            }
        }

        [Test]
        public void RescuedSurveyorCartTargetUsesTransformedVisibleMarker()
        {
            var root = new GameObject("relocated map-kit cart trial");
            try
            {
                root.transform.position = new Vector3(7f, -4f, 0f);
                root.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                var trial = root.AddComponent<EchoWellTrial>();
                Vector2 actualSurveyor = root.transform.TransformPoint(
                    EchoWellTrial.SurveyorPosition);
                Assert.That(Vector2.Distance(trial.SurveyorWorldPosition, actualSurveyor),
                    Is.LessThan(0.001f),
                    "An unloaded view must still resolve the surveyor at the transformed scene origin.");
                Assert.That(Vector2.Distance(trial.SurveyorWorldPosition,
                    EchoWellTrial.SurveyorPosition), Is.GreaterThan(1f),
                    "The legacy origin-space spawn cannot locate the survivor after a scene move.");
                Vector2 actualCart = root.transform.TransformPoint(
                    EchoWellTrial.CartEvidencePosition);
                Assert.That(Vector2.Distance(trial.CartEvidenceWorldPosition, actualCart),
                    Is.LessThan(0.001f),
                    "The rescued surveyor must seek the cart where the moved scene draws it.");
                Assert.That(Vector2.Distance(trial.CartEvidenceWorldPosition,
                    EchoWellTrial.CartEvidencePosition), Is.GreaterThan(1f),
                    "Using the static origin-space cart would strand the map-kit follow-up.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RetiredOrkGateActorCannotOpenPhysicalGate()
        {
            // ORK can call a cached reach predicate after its scene-owned
            // actor has retired. Exercise the exact predicate with no actor;
            // the existing live battle test covers actual gate use.
            var predicate = typeof(EchoWellTrial).GetMethod(
                "HasLiveGateActorInReach",
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Static);
            Assert.That(predicate, Is.Not.Null);
            Assert.That(predicate.Invoke(null, new object[] { null }),
                Is.EqualTo(false),
                "A missing ORK member may not open the gate or dereference GameObject.");

            // Check the extracted public signal registry without inventing a
            // new Makinom/ORK authority or changing the locked test manifest.
            Assert.That(EchoWellSignalKeys.SignalKey,
                Is.EqualTo("rpg.trial.echo-well.bell"));
            Assert.That(EchoWellSignalKeys.GateKey,
                Is.EqualTo("rpg.trial.echo-well.inner-gate"));
            Assert.That(EchoWellSignalKeys.RescueKey,
                Is.EqualTo("rpg.trial.echo-well.surveyor-rescued"));
            Assert.That((int)BellSignal.Ready, Is.Zero);
            Assert.That((int)BellSignal.Ringing, Is.EqualTo(1));
            Assert.That((int)BellSignal.Wrapped, Is.EqualTo(2));
            Assert.That((int)BellSignal.Searching, Is.EqualTo(3));
            AssertIndependentBeastPatrolSignals();
        }

        // This is a helper of the existing registered EditMode regression,
        // not a new undisclosed NUnit test that bypasses strict CI evidence.
        private static void AssertIndependentBeastPatrolSignals()
        {
            var root = new GameObject("isolated beast service");
            var leader = new GameObject("isolated leader");
            var actor = new GameObject("isolated beast");
            try
            {
                Rigidbody2D body = leader.AddComponent<Rigidbody2D>();
                body.gravityScale = 0f;
                actor.transform.position = new Vector3(3f, 0f, 0f);
                var patrol = root.AddComponent<BeastPatrolAndChase>();
                patrol.Configure(actor.transform, body, actor.transform.position);
                int contacts = 0;
                patrol.PlayerCaught += () => contacts++;
                Vector2 sound = new Vector2(1.15f, -1.95f);
                patrol.OnBellSignal(BellSignal.Ringing, sound);
                Assert.That(patrol.Tick(BellSignal.Ringing, sound, false, false,
                    false, false), Is.EqualTo(sound),
                    "Beast chase must use the live bell target, not a UI guess.");

                body.position = new Vector2(3f, 0f);
                actor.transform.position = new Vector3(3f, 0f, 0f);
                patrol.Tick(BellSignal.Ready, sound, false, false, false, false);
                patrol.Tick(BellSignal.Ready, sound, false, false, true, true);
                patrol.Tick(BellSignal.Ready, sound, true, false, true, false);
                patrol.Tick(BellSignal.Ready, sound, false, true, true, false);
                Assert.That(contacts, Is.Zero);
                patrol.Tick(BellSignal.Ready, sound, false, false, true, false);
                Assert.That(contacts, Is.EqualTo(1),
                    "Contact fires only in an open unsafe exploration lane.");
                // Rendering and physics can both tick while the same player
                // collider remains in the beast. It is still one capture.
                patrol.Tick(BellSignal.Ready, sound, false, false, true, false);
                Assert.That(contacts, Is.EqualTo(1),
                    "Continuous overlap cannot count as repeated captures.");
                body.position = new Vector2(0f, 0f);
                patrol.Tick(BellSignal.Ready, sound, false, false, true, false);
                body.position = new Vector2(3f, 0f);
                patrol.Tick(BellSignal.Ready, sound, false, false, true, false);
                Assert.That(contacts, Is.EqualTo(2),
                    "Leaving and re-entering the same unsafe lane must be capturable again.");
                Assert.That(body.position, Is.EqualTo(new Vector2(3f, 0f)),
                    "Only TrialCheckpointManager may relocate a captured player.");
                patrol.ResetPatrol();
                patrol.Tick(BellSignal.Ready, sound, false, false, true, false);
                Assert.That(contacts, Is.EqualTo(3),
                    "Retry must clear the contact latch for the next genuine capture.");
                Assert.That(patrol.Position, Is.EqualTo(new Vector2(3f, 0f)));
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(leader);
                Object.DestroyImmediate(actor);
            }
        }

        [UnityTest]
        public IEnumerator FocusedTrialLanguageButtonKeepsSubmitAndCancelRouting()
        {
            // A keyboard/gamepad player must be able to change the live trial
            // language inside its real focus menu, without losing selection,
            // ringing the bell, or becoming trapped when pressing Cancel.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity",
                OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            float deadline = Time.realtimeSinceStartup + 30f;
            while ((!Maki.Initialized || !ORK.Initialized) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(Maki.Initialized && ORK.Initialized, Is.True);
            var entry = Object.FindFirstObjectByType<RpgTitleEntrance>();
            Assert.That(entry, Is.Not.Null);
            AsyncOperation loading = entry.OpenTrial();
            Assert.That(loading, Is.Not.Null);
            deadline = Time.realtimeSinceStartup + 20f;
            while (!loading.isDone && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(loading.isDone, Is.True);

            EchoWellTrial trial = null;
            deadline = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < deadline)
            {
                trial = Object.FindFirstObjectByType<EchoWellTrial>();
                if (trial != null && trial.IsReady)
                    break;
                yield return null;
            }
            Assert.That(trial != null && trial.IsReady, Is.True);
            trial.ReadInput = false;
            var languageButton = GameObject.Find("EchoWell Language button")
                ?.GetComponent<Button>();
            Assert.That(languageButton, Is.Not.Null);
            var localeRect = (RectTransform)languageButton.transform;
            Assert.That(localeRect.anchorMin, Is.EqualTo(new Vector2(1f, 1f)));
            Assert.That(localeRect.anchorMax, Is.EqualTo(localeRect.anchorMin));
            var focusHint = GameObject.Find("EchoWell action focus hint")?.GetComponent<RectTransform>();
            Assert.That(focusHint, Is.Not.Null);
            Assert.That(focusHint.anchorMin, Is.EqualTo(new Vector2(0f, 1f)));
            Assert.That(focusHint.anchorMax, Is.EqualTo(focusHint.anchorMin));
            Assert.That(focusHint.anchoredPosition.x + focusHint.sizeDelta.x, Is.LessThan(280f),
                "The focus hint must leave the title's center strip unobstructed.");
            var controls = GameObject.Find("EchoWell exploration control hint")?.GetComponent<Text>();
            Assert.That(controls, Is.Not.Null);
            Assert.That(controls.raycastTarget, Is.False);
            Assert.That(controls.GetComponentInParent<Canvas>().renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(controls.rectTransform.anchorMin, Is.EqualTo(focusHint.anchorMin));
            Assert.That(controls.rectTransform.anchoredPosition.y,
                Is.LessThanOrEqualTo(focusHint.anchoredPosition.y - focusHint.sizeDelta.y),
                "The two top-left instructions must not cover each other.");
            Assert.That(controls.text, Is.EqualTo(RpgUiLocalization.Get("hud.controls").Replace("    ", "\n")));
            var worldUi = controls.GetComponentInParent<Canvas>().transform.parent.Find("EchoWell trial UI");
            Assert.That(worldUi, Is.Not.Null);
            // Do not hoist controls into a lambda closure across the editor's
            // Play Mode domain reload. Inspect the live view without captures.
            foreach (var worldLabel in worldUi.GetComponentsInChildren<Text>(true))
                Assert.That(worldLabel.text, Is.Not.EqualTo(controls.text),
                    "The camera must no longer carry a duplicate into the action row.");

            string previousLanguage = RpgUiLocalization.Language;
            string key = RpgUiLocalization.LanguagePreferenceKey;
            bool savedPreference = PlayerPrefs.HasKey(key);
            string previousPreference = PlayerPrefs.GetString(key, string.Empty);
            try
            {
                trial.SetActionMenuOpen(true);
                Assert.That(controls.gameObject.activeSelf, Is.False,
                    "Movement instructions should not be advertised while keys navigate buttons.");
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                Assert.That(languageButton.navigation.mode,
                    Is.EqualTo(Navigation.Mode.Automatic),
                    "Trial locale must be reachable in focused keyboard/gamepad navigation.");
                EventSystem events = EventSystem.current;
                Assert.That(events, Is.Not.Null);
                events.SetSelectedGameObject(languageButton.gameObject);
                yield return null;
                Assert.That(events.currentSelectedGameObject,
                    Is.SameAs(languageButton.gameObject),
                    "A regular world HUD refresh cannot steal language-button focus.");

                ExecuteEvents.Execute(languageButton.gameObject,
                    new BaseEventData(events), ExecuteEvents.submitHandler);
                yield return null;
                Assert.That(RpgUiLocalization.Language,
                    Is.Not.EqualTo(previousLanguage),
                    "Focused UGUI Submit must invoke the actual language action.");
                Assert.That(events.currentSelectedGameObject,
                    Is.SameAs(languageButton.gameObject),
                    "Switching locale must not throw keyboard/gamepad focus away.");
                Assert.That(trial.ActionMenuOpen, Is.True);
                Assert.That(trial.DirectCombatStarted, Is.False);

                ExecuteEvents.Execute(languageButton.gameObject,
                    new BaseEventData(events), ExecuteEvents.cancelHandler);
                yield return null;
                Assert.That(trial.ActionMenuOpen, Is.False,
                    "UGUI Cancel must close the focused menu from Language.");
                Assert.That(controls.gameObject.activeSelf, Is.True);
                Assert.That(controls.text, Is.EqualTo(RpgUiLocalization.Get("hud.controls").Replace("    ", "\n")),
                    "The restored movement hint should match the newly selected language.");
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True,
                    "After Cancel, movement and world controls must be restored.");
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                if (savedPreference)
                    PlayerPrefs.SetString(key, previousPreference);
                else
                    PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator TrialHudIsSkinnedBeforeTheFirstFallbackScan()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return VerifyTrialHudAcrossLiveSkinScans();
            yield return new ExitPlayMode();
        }

        private static IEnumerator VerifyTrialHudAcrossLiveSkinScans()
        {
            float deadline = Time.realtimeSinceStartup + 30f;
            while ((!Maki.Initialized || !ORK.Initialized) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(Maki.Initialized && ORK.Initialized, Is.True);

            var skinner = Object.FindAnyObjectByType<RpgLiveUiArtSkinOverhaul>();
            Assert.That(skinner, Is.Not.Null);
            var entry = Object.FindAnyObjectByType<RpgTitleEntrance>();
            Assert.That(entry, Is.Not.Null);

            // Establish that the same persistent scanner can skin controls
            // before the scene transition and retains its generated art.
            var precedingControl = new GameObject("Previous scene button",
                typeof(RectTransform), typeof(Image), typeof(Button));
            var precedingButton = precedingControl.GetComponent<Button>();
            precedingButton.targetGraphic = precedingControl.GetComponent<Image>();
            RpgLiveUiArtSkinOverhaul.SkinActiveSceneUi();
            Assert.That(precedingControl.transform.Find(RpgLiveUiArtSkinOverhaul.ButtonRimName), Is.Not.Null);
            Assert.That(precedingButton.image.sprite, Is.Not.Null);

            // With automatic scans paused, only synchronous initialization
            // can skin the HUD before the first observation of IsReady.
            skinner.enabled = false;
            try
            {
                var load = entry.OpenTrial();
                Assert.That(load, Is.Not.Null);
                yield return load;

                for (int visit = 0; visit < 2; visit++)
                {
                    EchoWellTrial trial = null;
                    deadline = Time.realtimeSinceStartup + 20f;
                    while (Time.realtimeSinceStartup < deadline)
                    {
                        trial = Object.FindAnyObjectByType<EchoWellTrial>();
                        if (trial != null && trial.IsReady)
                            break;
                        yield return null;
                    }
                    Assert.That(trial != null && trial.IsReady, Is.True, "The saved trial must initialize.");
                    AssertSkinnedTrialHud(trial);
                    RpgLiveUiArtSkinOverhaul.SkinActiveSceneUi();
                    AssertSkinnedTrialHud(trial);
                    if (visit == 0)
                        yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(RpgDevTrialEntry.SceneName);
                }
            }
            finally
            {
                skinner.enabled = true;
            }

            Debug.Log("RPG_TRIAL_ACTION_HUD_STYLE_VALIDATED: visits=2 " +
                "firstReadyFrame=skinned fallbackScan=paused explicitRescan=noDuplicateRims");
        }

        private static void AssertSkinnedTrialHud(EchoWellTrial trial)
        {
            Canvas hud = trial.GetComponentsInChildren<Canvas>(true)
                .Single(canvas => canvas.name == EchoWellView.ActionHudName);
            var buttons = hud.GetComponentsInChildren<Button>(true);
            Assert.That(buttons.Any(button => button.name == "EchoWell Language button"), Is.True);
            foreach (Button button in buttons)
            {
                AssertSingleSkinOverlay(button.transform, RpgLiveUiArtSkinOverhaul.ButtonRimName);
                Assert.That(button.GetComponent<RpgLiveButtonFocusOrnament>(), Is.Not.Null, button.name);
                Assert.That(button.GetComponent<Image>().sprite, Is.Not.Null, button.name);
            }
            var hint = hud.GetComponentsInChildren<Image>(true)
                .Single(image => image.name == "EchoWell trial hint panel");
            AssertSingleSkinOverlay(hint.transform, RpgLiveUiArtSkinOverhaul.PanelFrameName);
            Assert.That(hint.sprite, Is.Not.Null);
        }

        private static void AssertSingleSkinOverlay(Transform owner, string name)
        {
            var overlays = owner.Cast<Transform>().Where(child => child.name == name).ToArray();
            Assert.That(overlays, Has.Length.EqualTo(1), owner.name + " / " + name);
            Assert.That(overlays[0].GetComponent<Image>().sprite, Is.Not.Null, owner.name + " / " + name);
        }

        [UnityTest]
        public IEnumerator PlayerCanRingWrapRetreatAndRetry()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return RunTrialInPlayerLoop();
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator BeastKnockbackKeepsCarriedBellWithRescuerOnContactFrame()
        {
            // Reproduce the real non-combat opening: move the single saved
            // bell, lure the beast, open the physical gate, lift the bell
            // again and step into its actual live contact radius.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return VerifyCarriedBellFollowsBeastKnockback();
            yield return new ExitPlayMode();
        }

        private static IEnumerator AssertRingButtonTracksReboundKey(EchoWellTrial trial)
        {
            var button = trial.GetComponentsInChildren<Button>(true)
                .Single(candidate => candidate.name == "EchoWell Ring button");
            Text caption = button.GetComponentInChildren<Text>();
            Text contextHint = trial.GetComponentsInChildren<Text>(true)
                .Single(candidate => candidate.name == "EchoWell trial hint");
            Canvas contextCanvas = contextHint.GetComponentInParent<Canvas>();
            Assert.That(contextCanvas, Is.SameAs(button.GetComponentInParent<Canvas>()));
            Assert.That(contextCanvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(contextHint.raycastTarget, Is.False,
                "Placing the hint above the commands must not steal a click.");
            Assert.That(contextHint.transform.parent.GetComponent<Image>().raycastTarget, Is.False);
            bool chinese = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            string padPrefix = chinese ? "手柄 " : "Pad ";
            string originalHint = contextHint.text;
            var asset = Resources.Load<InputActionAsset>("Input/RpgControls");
            var ring = asset.FindActionMap("Gameplay", true).FindAction("Ring", true);
            int index = System.Linq.Enumerable.Range(0, ring.bindings.Count)
                .Single(i => ring.bindings[i].path == "<Keyboard>/e");
            string originalOverride = ring.bindings[index].overridePath;
            string originalCaption = caption.text;
            try
            {
                ring.ApplyBindingOverride(index, "<Keyboard>/h");
                yield return null;
                string keyboard = RpgInputAdapter.GameplayKeyboardInteractionLabel();
                string gamepad = RpgInputAdapter.GameplayGamepadInteractionLabel();
                Assert.That(keyboard, Is.Not.Empty);
                Assert.That(gamepad, Is.Not.Empty);
                Assert.That(caption.text, Does.EndWith("[" + keyboard + " / " + gamepad + "]"));
                Assert.That(caption.text, Is.Not.EqualTo(originalCaption));
                Assert.That(contextHint.text, Does.StartWith("[" + keyboard + " / " + padPrefix + gamepad + "]"));
                Assert.That(trial.HasBellTarget, Is.False, "Changing the printed hint cannot ring the bell.");
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    EchoWellSmokeHost.Capture(trial, "15-ring-key-rebound");

                ring.ApplyBindingOverride(index, "");
                yield return null;
                Assert.That(caption.text, Does.EndWith("[" + gamepad + "]"),
                    "A disabled keyboard binding cannot leave a stale key in the button.");
                Assert.That(contextHint.text, Does.StartWith("[" + padPrefix + gamepad + "]"));
            }
            finally
            {
                if (originalOverride == null) ring.RemoveBindingOverride(index);
                else ring.ApplyBindingOverride(index, originalOverride);
            }
            yield return null;
            Assert.That(caption.text, Is.EqualTo(originalCaption));
            Assert.That(contextHint.text, Is.EqualTo(originalHint));
        }

        private static IEnumerator VerifyCarriedBellFollowsBeastKnockback()
        {
            float deadline = Time.realtimeSinceStartup + 30f;
            while ((!Maki.Initialized || !ORK.Initialized) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(Maki.Initialized && ORK.Initialized, Is.True);

            var entry = Object.FindFirstObjectByType<RpgTitleEntrance>();
            Assert.That(entry, Is.Not.Null);
            AsyncOperation loading = entry.OpenTrial();
            Assert.That(loading, Is.Not.Null);
            deadline = Time.realtimeSinceStartup + 20f;
            while (!loading.isDone && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(loading.isDone, Is.True);

            EchoWellTrial trial = null;
            deadline = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < deadline)
            {
                trial = Object.FindFirstObjectByType<EchoWellTrial>();
                if (trial != null && trial.IsReady)
                    break;
                yield return null;
            }
            Assert.That(trial != null && trial.IsReady, Is.True);
            trial.ReadInput = false;
            Rigidbody2D body = trial.PlayerActor.GetComponent<Rigidbody2D>();
            Assert.That(body, Is.Not.Null);
            Vector2 retreat = trial.PlayerPosition;

            var carryPose = trial.PlayerActor.GetComponentInChildren<RpgPlayerVisualAnimation>();
            Assert.That(carryPose, Is.Not.Null);
            MoveTestLeader(body, trial.BellPosition);
            yield return null;
            yield return AssertRingButtonTracksReboundKey(trial);
            trial.ApplyInput(Vector2.zero, false, false, false, true);
            Assert.That(trial.IsCarrying, Is.True);
            Assert.That(carryPose.CurrentState, Is.EqualTo("Action"),
                "The actual lift must animate the leader, like an accepted ring/wrap.");
            // A carry button away from either stand must not discard the bell
            // or silently play a new successful interaction pose.
            MoveTestLeader(body, new Vector2(0f, 0.1f));
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(carryPose.CurrentState, Is.Not.EqualTo("Action"));
            trial.ApplyInput(Vector2.zero, false, false, false, true);
            Assert.That(trial.IsCarrying, Is.True);
            Assert.That(carryPose.CurrentState, Is.Not.EqualTo("Action"),
                "A rejected drop must not pretend an interaction happened.");
            MoveTestLeader(body, EchoWellTrial.SideBellStand);
            Assert.That(trial.CanPlaceBell, Is.True);
            trial.ApplyInput(Vector2.zero, false, false, false, true);
            Assert.That(trial.IsCarrying, Is.False);
            Assert.That(carryPose.CurrentState, Is.EqualTo("Action"),
                "Only an actual placement at a saved stand should replay the action pose.");
            trial.ApplyInput(Vector2.zero, true, false, false);
            Assert.That(trial.HasBellTarget, Is.True);
            MoveTestLeader(body, new Vector2(-0.55f, 0f));
            deadline = Time.realtimeSinceStartup + 8f;
            while (!trial.CanOpenGate && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(trial.CanOpenGate, Is.True,
                "Only the actual ringing side stand can divert the beast.");
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            Assert.That(trial.GateOpen, Is.True);
            yield return null;
            var escapeAfterGate = GameObject.Find("EchoWell escape status")?.GetComponent<Text>();
            Assert.That(escapeAfterGate, Is.Not.Null);
            Assert.That(escapeAfterGate.enabled, Is.True,
                "Opening the real gate must reveal the live escape-lane warning again.");

            MoveTestLeader(body, EchoWellTrial.SideBellStand);
            trial.ApplyInput(Vector2.zero, false, false, false, true);
            Assert.That(trial.IsCarrying, Is.True);
            Assert.That(trial.HasBellTarget, Is.False,
                "Picking up the same bell silences the lure.");
            Vector2 beastAtContact = trial.BeastPosition;
            Assert.That(beastAtContact.x, Is.GreaterThan(0.55f),
                "Only actual contact east of the gate triggers the knockback.");
            int priorContacts = trial.BeastContacts;
            MoveTestLeader(body, beastAtContact);
            yield return null;
            Assert.That(trial.BeastContacts, Is.EqualTo(priorContacts + 1),
                "The real beast, not a manually raised state, must cause the hit.");
            Assert.That(Vector2.Distance(trial.PlayerPosition, retreat),
                Is.LessThan(0.05f),
                "The player must be physically knocked back to RETREAT.");
            Assert.That(trial.IsCarrying, Is.True,
                "Knockback must not silently drop or duplicate the only bell.");
            Assert.That(Vector2.Distance(trial.BellPosition,
                trial.PlayerPosition + new Vector2(0.35f, 0f)),
                Is.LessThan(0.001f),
                "On the very same contact frame, the bell must follow the relocated player.");
            Assert.That(trial.GateOpen, Is.True,
                "The earned gate opening remains intact after the collision.");

            // The leader's checkpoint relocation is instantaneous. The
            // ORK-owned followers are a visual exploration formation: they
            // must regroup at that same safety point, rather than spend
            // seconds walking through the beast's old combat lane.
            yield return null;
            var party = Object.FindFirstObjectByType<EchoWellOrkParty>();
            Assert.That(party != null && party.IsReady, Is.True);
            var config = RpgPartyMovementConfig.Load();
            Assert.That(party.Actors.Count, Is.EqualTo(3));
            Assert.That(Vector2.Distance((Vector2)party.Actors[1].transform.position,
                retreat + config.SecondFollowerOffset), Is.LessThan(0.05f),
                "Rescuer 2 must not trail behind after a real beast contact.");
            Assert.That(Vector2.Distance((Vector2)party.Actors[2].transform.position,
                retreat + config.ThirdFollowerOffset), Is.LessThan(0.05f),
                "Rescuer 3 must rejoin the checkpoint without a phantom crossing.");
            // Physics and the ORK party may update again after the first
            // contact frame. Neither rescuer may snap back to the stale
            // Rigidbody2D Transform position on the following frame.
            yield return null;
            Assert.That(Vector2.Distance((Vector2)party.Actors[1].transform.position,
                retreat + config.SecondFollowerOffset), Is.LessThan(0.05f),
                "Rescuer 2 must stay regrouped through the next update.");
            Assert.That(Vector2.Distance((Vector2)party.Actors[2].transform.position,
                retreat + config.ThirdFollowerOffset), Is.LessThan(0.05f),
                "Rescuer 3 must stay regrouped through the next update.");
        }

        [UnityTest]
        public IEnumerator AcceptedOrkLeaderAttackShowsActualPlayerActionClip()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return VerifyAttackVisualInLiveBattle();
            yield return new ExitPlayMode();
        }

        private static IEnumerator VerifyAttackVisualInLiveBattle()
        {
            float deadline = Time.realtimeSinceStartup + 30f;
            while ((!Maki.Initialized || !ORK.Initialized) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(Maki.Initialized && ORK.Initialized, Is.True);

            var entry = Object.FindFirstObjectByType<RpgTitleEntrance>();
            Assert.That(entry, Is.Not.Null);
            var loading = entry.OpenTrial();
            Assert.That(loading, Is.Not.Null);
            deadline = Time.realtimeSinceStartup + 20f;
            while (!loading.isDone && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(loading.isDone, Is.True);

            EchoWellTrial trial = null;
            EchoWellOrkParty party = null;
            deadline = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < deadline)
            {
                trial = Object.FindFirstObjectByType<EchoWellTrial>();
                party = Object.FindFirstObjectByType<EchoWellOrkParty>();
                if (trial != null && trial.IsReady && party != null && party.IsReady)
                    break;
                yield return null;
            }
            Assert.That(trial != null && trial.IsReady && party != null && party.IsReady,
                Is.True, "The saved EchoWell and three ORK combatants must load.");

            // M9: the scene's dynamic threat, gate and escape labels must
            // translate from saved StringTables, not stay English when the
            // player switches language. No duplicate UI/state is instantiated.
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            yield return null;
            var beastStatus = GameObject.Find("EchoWell beast status")?.GetComponent<Text>();
            var gateStatus = GameObject.Find("EchoWell gate status")?.GetComponent<Text>();
            var escapeStatus = GameObject.Find("EchoWell escape status")?.GetComponent<Text>();
            Assert.That(beastStatus, Is.Not.Null);
            Assert.That(gateStatus, Is.Not.Null);
            Assert.That(escapeStatus, Is.Not.Null);
            Assert.That(escapeStatus.enabled, Is.False,
                "A locked gate must not advertise a clear exit before an actual route exists.");
            Assert.That(beastStatus.text, Is.EqualTo("BEAST  /  LISTENING"));
            Assert.That(gateStatus.text, Is.EqualTo("GATE  /  LOCKED"));
            Assert.That(escapeStatus.text, Is.EqualTo("ESCAPE LANE  /  CLEAR"));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            yield return null;
            Assert.That(beastStatus.text, Is.EqualTo("野兽 / 监听中"));
            Assert.That(gateStatus.text, Is.EqualTo("闸门 / 已锁定"));
            Assert.That(escapeStatus.text, Is.EqualTo("撤离通道 / 畅通"));
            Assert.That(gateStatus.font, Is.Not.Null);
            Assert.That(gateStatus.font.HasCharacter('闸'), Is.True,
                "The dynamic Chinese state text needs a font with actual CJK glyphs.");
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            yield return null;
            Assert.That(gateStatus.text, Is.EqualTo("GATE  /  LOCKED"));

            trial.ReadInput = false;
            var leader = party.Leader.GetComponent<Rigidbody2D>();
            MoveTestLeader(leader, new Vector2(-0.55f, 0f));
            VerifyBattleCameraKeepsBothExitsVisible(leader);
            Assert.That(trial.CanEngageBeast, Is.True);
            // The action that actually launches the ORK encounter must show
            // its caption in both shipped languages, not fixed English.
            var encounterChoice = GameObject.Find("EchoWell Gate button")
                ?.GetComponentInChildren<Text>();
            Assert.That(encounterChoice, Is.Not.Null);
            yield return null;
            Assert.That(encounterChoice.text, Is.EqualTo("ENGAGE BEAST [G / RB]"));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            yield return null;
            Assert.That(encounterChoice.text, Is.EqualTo("迎战野兽 [G / RB]"));
            Assert.That(encounterChoice.font.HasCharacter('兽'), Is.True);
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            yield return null;
            Assert.That(encounterChoice.text, Is.EqualTo("ENGAGE BEAST [G / RB]"));
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            Assert.That(trial.DirectCombatStarted, Is.True);

            var attack = GameObject.Find("EchoWell Attack button")?.GetComponent<Button>();
            var visual = GameObject.Find("EchoWell animated player")
                ?.GetComponent<RpgPlayerVisualAnimation>();
            Assert.That(attack, Is.Not.Null);
            Assert.That(visual, Is.Not.Null);
            // Battle entry itself animates the player. Wait for the *actual*
            // animation controller to return to Idle instead of assuming a
            // single 0.5-second frame delay is enough in GameCI Play Mode.
            // If the visual genuinely gets stuck, fail rather than resetting
            // animation in the test and masking the gameplay regression.
            float settleDeadline = Time.realtimeSinceStartup + 4f;
            while (visual.CurrentState != "Idle" &&
                   Time.realtimeSinceStartup < settleDeadline)
                yield return null;
            Assert.That(visual.CurrentState, Is.EqualTo("Idle"),
                "The battle-entry one-shot must settle before an ORK attack.");
            deadline = Time.realtimeSinceStartup + 10f;
            while (party.ReadyBaseAttackerIndex < 0 &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(party.ReadyBaseAttackerIndex, Is.GreaterThanOrEqualTo(0),
                "The real ORK turn must present an actionable rescuer.");
            // The party can have other legal selectors first. Submit through
            // the same UGUI button; only the actual leader animates.
            for (int choice = 0; choice < 3 && party.ReadyBaseAttackerIndex != 0; choice++)
            {
                Assert.That(attack.interactable, Is.True);
                attack.onClick.Invoke();
                Assert.That(visual.CurrentState, Is.EqualTo("Idle"),
                    "A companion cannot cause the leader's attack animation.");
                yield return null;
            }
            Assert.That(party.ReadyBaseAttackerIndex, Is.EqualTo(0),
                "This test must cover the leader's own legal action.");
            Assert.That(attack.interactable, Is.True);
            attack.onClick.Invoke();
            Assert.That(visual.CurrentState, Is.EqualTo("Action"),
                "Submitting a legal ORK leader attack must play M4's authored Action clip.");
            Assert.That(party.Members[0].Actions.IsChoosing, Is.False,
                "The feedback must accompany an ORK-accepted action, not a fake UI attack.");
            EchoWellSmokeHost.Capture(trial, "16-ork-leader-action",
                visiblePoints: new[] { visual.transform.position, party.Beast.GameObject.transform.position });
        }

        [UnityTest]
        public IEnumerator BellOnlyRescueWorksWithoutOptionalCluesOrEscortRope()
        {
            // The full smoke path already tests collecting rope and cart clues.
            // This separate live-scene regression protects the *optional* branch:
            // the sound-only rescue must stay achievable with neither pickup.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return RunBellOnlyRescueAfterInitialization();
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator PausedEscortRetryClearsWaitingVisualBeforeNextFrame()
        {
            // The real bell rescue can be abandoned while the survivor is
            // waiting behind the player. Retry must restore the world actor,
            // not just clear Makinom escort variables on the next frame.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return RunBellOnlyRescueAfterInitialization(retryDuringEscortPause: true);
            yield return new ExitPlayMode();
        }

        private static IEnumerator RunBellOnlyRescueAfterInitialization(bool retryDuringEscortPause = false)
        {
            // The retreat hint must prioritize an unfinished escort over the
            // generic reset prompt; a player must never be told to reset while
            // the surveyor still needs to reach RETREAT.
            Assert.That(EchoWellView.ReturnRouteHint(true, true), Is.EqualTo(
                RpgUiLocalization.Get("hint.escort_to_retreat")));
            Assert.That(EchoWellView.ReturnRouteHint(true, false), Is.EqualTo(
                RpgUiLocalization.Get("hint.reset_here")));
            Assert.That(EchoWellView.ReturnRouteHint(false, false), Is.EqualTo(
                RpgUiLocalization.Get("hint.return_to_reset")));
            float deadline = Time.realtimeSinceStartup + 30f;
            while ((!Maki.Initialized || !ORK.Initialized) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(Maki.Initialized && ORK.Initialized, Is.True);

            var entry = Object.FindFirstObjectByType<RpgTitleEntrance>();
            Assert.That(entry, Is.Not.Null);
            var entryButtons = entry.GetComponentsInChildren<Button>(true);
            // The developer trial has no title button; the story button is
            // the title's primary action and must lock with the settings.
            Assert.That(entryButtons.Any(button =>
                button.gameObject.name == "Enter EchoWell button"), Is.False,
                "The title must not offer the developer EchoWell trial.");
            var startButton = entryButtons.Single(button =>
                button.gameObject.name == "S00 Whitewater prologue button");
            var sfxButton = entryButtons.Single(button =>
                button.gameObject.name == "EchoWell SFX toggle");
            var languageButton = entryButtons.Single(button =>
                button.gameObject.name == "EchoWell entry Language button");
            Assert.That(startButton.interactable && sfxButton.interactable &&
                languageButton.interactable, Is.True);
            Assert.That(RpgDevTrialEntry.DevTrialEntryEnabled, Is.True,
                "Editor sessions keep the developer trial entry.");
            var load = entry.OpenTrial();
            Assert.That(load, Is.Not.Null);
            Assert.That(startButton.interactable || sfxButton.interactable ||
                languageButton.interactable, Is.False,
                "An accepted entry must lock all UGUI settings until scene handoff.");
            Assert.That(entry.OpenTrial(), Is.SameAs(load),
                "Repeated Entry/Submit during loading must share one scene transition.");
            deadline = Time.realtimeSinceStartup + 12f;
            while (!load.isDone && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(load.isDone, Is.True);

            EchoWellTrial trial = null;
            EchoWellOrkParty party = null;
            deadline = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < deadline)
            {
                trial = Object.FindFirstObjectByType<EchoWellTrial>();
                party = Object.FindFirstObjectByType<EchoWellOrkParty>();
                if (trial != null && party != null && trial.IsReady && party.IsReady)
                    break;
                yield return null;
            }
            Assert.That(trial != null && trial.IsReady && party != null && party.IsReady,
                Is.True, "Use real saved EchoWell and three-member ORK group.");
            trial.ReadInput = false;
            var playerBody = party.Leader.GetComponent<Rigidbody2D>();
            Assert.That(playerBody, Is.Not.Null);
            Vector2 safe = playerBody.position;
            Vector2 initialBell = trial.BellPosition;
            Vector2 initialBeast = trial.BeastPosition;
            // Only the completed comparison path emits a shared opening.
            // Abandon-and-retry is a separate control regression, not a
            // second route-cost sample against the COMBAT opening.
            if (!retryDuringEscortPause)
                RecordRescueRouteStart("BELL", trial, party);

            // The current live route-choice hint must switch EN/zh without
            // auto-entering ORK combat, opening the gate or granting a clue.
            MoveTestLeader(playerBody, new Vector2(-0.55f, 0f));
            Assert.That(trial.CanEngageBeast, Is.True);
            var choiceHint = GameObject.Find("EchoWell trial hint")?.GetComponent<Text>();
            Assert.That(choiceHint, Is.Not.Null);
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            yield return null;
            Assert.That(choiceHint.text, Is.EqualTo(
                RpgUiLocalization.Get("hint.direct_unknown")));
            Assert.That(choiceHint.text, Does.Contain("正面路线"));
            Assert.That(RpgUiLocalization.Get("hint.direct_with_claw"),
                Does.Contain("侧铃架"));
            Assert.That(RpgUiLocalization.Get("hint.beast_contact"),
                Does.Contain("击退"));
            Assert.That(RpgUiLocalization.Get("hint.beast_defeated"),
                Does.Contain("三名队员"));
            Assert.That(trial.DirectCombatStarted || trial.GateOpen, Is.False,
                "Changing locale cannot select battle, open the gate or spend a turn.");
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            yield return null;
            Assert.That(choiceHint.text, Is.EqualTo(
                RpgUiLocalization.Get("hint.direct_unknown")));
            MoveTestLeader(playerBody, safe);
            yield return null;

            // Only the real carry/place/ring actions and the two named stands
            // establish the lure. Do not set Makinom or ORK state in the test.
            MoveTestLeader(playerBody, trial.BellPosition);
            trial.ApplyInput(Vector2.zero, false, false, false, true);
            Assert.That(trial.IsCarrying, Is.True);
            MoveTestLeader(playerBody, EchoWellTrial.SideBellStand);
            trial.ApplyInput(Vector2.zero, false, false, false, true);
            Assert.That(trial.IsCarrying, Is.False);
            Assert.That(Vector2.Distance(trial.BellPosition,
                EchoWellTrial.SideBellStand), Is.LessThan(0.1f));
            trial.ApplyInput(Vector2.zero, true, false, false);
            Assert.That(trial.HasBellTarget, Is.True);
            // The authored copper bell is a separate scene root, not a
            // child of the trial's input controller GameObject.
            Canvas chime = trial.gameObject.scene.GetRootGameObjects()
                .SelectMany(sceneRoot => sceneRoot.GetComponentsInChildren<Canvas>(true))
                .SingleOrDefault(canvas => canvas.name == "RpgBellResonanceRippleDirector");
            Assert.That(chime, Is.Not.Null, "An accepted loud ring creates a chime on the authored bell.");
            Assert.That(chime.transform.parent.name, Is.EqualTo("Copper bell and wet cloth"));
            Assert.That(chime.renderMode, Is.EqualTo(RenderMode.WorldSpace));
            Assert.That(chime.transform.position, Is.EqualTo((Vector3)trial.BellPosition),
                "The chime must follow the real moved bell, not the original stand.");
            Assert.That(chime.GetComponentsInChildren<Image>(true).All(image => !image.raycastTarget),
                Is.True, "The chime must never intercept the action HUD.");
            Image firstRing = chime.transform.Find("BellResonanceRing_0").GetComponent<Image>();
            float chimeDeadline = Time.realtimeSinceStartup + 1.5f;
            while (firstRing.color.a < 0.35f && Time.realtimeSinceStartup < chimeDeadline)
                yield return null;
            Assert.That(firstRing.color.a, Is.GreaterThanOrEqualTo(0.35f));
            Canvas worldHud = trial.GetComponentsInChildren<Canvas>(true)
                .Single(canvas => canvas.name == "EchoWell trial UI");
            Assert.That(chime.sortingOrder, Is.LessThan(worldHud.sortingOrder));
            byte[] visibleChime = EchoWellSmokeHost.Capture(trial,
                "17-side-bell-pixel-chime", 960, 540, chime.transform.position);
            // Compare the same frame and camera with only the visual hidden.
            byte[] hiddenChime;
            chime.enabled = false;
            try
            {
                hiddenChime = EchoWellSmokeHost.Capture(trial,
                    "17-side-bell-pixel-chime-hidden-control", 960, 540, chime.transform.position);
            }
            finally
            {
                chime.enabled = true;
            }
            Assert.That(visibleChime.SequenceEqual(hiddenChime), Is.False,
                "The actual camera must render a difference when the chime is visible.");

            deadline = Time.realtimeSinceStartup + 8f;
            while (trial.BeastPosition.y >= -0.95f && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(trial.BeastPosition.y, Is.LessThan(-0.95f),
                "The beast must really follow the moved bell before the gate unlocks.");

            MoveTestLeader(playerBody, new Vector2(-0.55f, 0f));
            Assert.That(trial.CanOpenGate, Is.True,
                "A placed side bell and real diverted beast must allow the noncombat route.");
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            Assert.That(trial.GateOpen, Is.True);
            Assert.That(trial.DirectCombatStarted || trial.DirectCombatComplete, Is.False,
                "The bell route must not fake an ORK battle victory.");

            // The lower plank really collapses under the player, shows the
            // saved M4 Hit animation and pushes the leader to the existing
            // lower-board recovery tile. It must not grant rescue/ORK victory
            // or silently close the already earned gate.
            var plankHitVisual = GameObject.Find("EchoWell animated player")
                ?.GetComponent<RpgPlayerVisualAnimation>();
            Assert.That(plankHitVisual, Is.Not.Null);
            var weakPlank = GameObject.Find("EchoWell unsafe lower plank")
                ?.GetComponent<SpriteRenderer>();
            Assert.That(weakPlank, Is.Not.Null);
            var intactPlankSprite = weakPlank.sprite;
            Assert.That(intactPlankSprite, Is.SameAs(RpgPixelArtManifest.LoadDefault().EchoWellWeakPlank));
            Assert.That(intactPlankSprite.name, Is.EqualTo("echo_well_weak_plank_intact"));
            Assert.That(intactPlankSprite.rect.width, Is.EqualTo(26));
            Assert.That(intactPlankSprite.rect.height, Is.EqualTo(6));
            Assert.That(intactPlankSprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(intactPlankSprite.pixelsPerUnit, Is.EqualTo(16f));
            Assert.That(weakPlank.transform.localScale, Is.EqualTo(Vector3.one),
                "The weak plank must be authored in whole source pixels, not stretched.");
            Assert.That(trial.LowerPlankBroken, Is.False);
            MoveTestLeader(playerBody, EchoWellTrial.LowerBoardPosition);
            yield return null;
            Assert.That(trial.LowerPlankBroken, Is.True);
            Assert.That(weakPlank.sprite, Is.Not.SameAs(intactPlankSprite),
                "The collapse must open a visible crack, not just fade a solid board.");
            Assert.That(weakPlank.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(weakPlank.transform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(plankHitVisual.CurrentState, Is.EqualTo("Hit"),
                "The actual first collapse must play the saved hit reaction.");
            Assert.That(Vector2.Distance(trial.PlayerPosition,
                EchoWellTrial.LowerBoardPosition), Is.GreaterThan(0.48f),
                "The player cannot stand on the collapsed weak board.");
            Assert.That(trial.GateOpen, Is.True);
            Assert.That(trial.RescueComplete || trial.DirectCombatComplete, Is.False);
            Vector2 plankRecovery = trial.PlayerPosition;
            var plankFormation = RpgPartyMovementConfig.Load();
            Assert.That(party.Actors.Count, Is.EqualTo(3));
            Assert.That(Vector2.Distance((Vector2)party.Actors[1].transform.position,
                plankRecovery + plankFormation.SecondFollowerOffset), Is.LessThan(0.05f),
                "The lower-board knockback must bring rescuer 2 to the same recovery tile.");
            Assert.That(Vector2.Distance((Vector2)party.Actors[2].transform.position,
                plankRecovery + plankFormation.ThirdFollowerOffset), Is.LessThan(0.05f),
                "Rescuer 3 cannot walk through the broken board on an old formation path.");
            // The first fall's one-shot has ended before a second physical
            // mistake. A repeat fall must show another Hit pose, not only
            // silently teleport the same player to the saved recovery tile.
            yield return new WaitForSecondsRealtime(0.45f);
            Assert.That(plankHitVisual.CurrentState, Is.Not.EqualTo("Hit"));
            MoveTestLeader(playerBody, EchoWellTrial.LowerBoardPosition);
            yield return null;
            Assert.That(plankHitVisual.CurrentState, Is.EqualTo("Hit"),
                "A later fall through the broken gap still deserves a fresh hit cue.");
            Assert.That(trial.LowerPlankBroken, Is.True,
                "A repeat fall must not create a second break state.");
            Assert.That(trial.PlayerPosition, Is.EqualTo(plankRecovery),
                "Walking onto an already broken plank must remain impassable.");
            Assert.That(Vector2.Distance((Vector2)party.Actors[1].transform.position,
                plankRecovery + plankFormation.SecondFollowerOffset), Is.LessThan(0.05f));
            Assert.That(Vector2.Distance((Vector2)party.Actors[2].transform.position,
                plankRecovery + plankFormation.ThirdFollowerOffset), Is.LessThan(0.05f));
            yield return null;
            Assert.That(Vector2.Distance((Vector2)party.Actors[1].transform.position,
                plankRecovery + plankFormation.SecondFollowerOffset), Is.LessThan(0.05f),
                "A later follower render must not replay the abandoned plank path.");
            Assert.That(Vector2.Distance((Vector2)party.Actors[2].transform.position,
                plankRecovery + plankFormation.ThirdFollowerOffset), Is.LessThan(0.05f));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            yield return null;
            var plankWarning = GameObject.Find("EchoWell surveyor response")?.GetComponent<Text>();
            Assert.That(plankWarning, Is.Not.Null);
            Assert.That(plankWarning.text, Is.EqualTo(
                RpgUiLocalization.Get("surveyor.plank_snapped")));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            yield return null;

            // Optional exploration must remain optional, including the guide rope.
            Assert.That(trial.RopeObserved || trial.RopeRecovered ||
                trial.CartObserved || trial.CartKitReclaimed ||
                trial.ClawsObserved, Is.False);

            // The first interaction is with the survivor, not the plank:
            // before hearing his firsthand clue, the live prompt must ask for
            // that clue and must not expose the later bracing action.
            MoveTestLeader(playerBody, EchoWellTrial.SurveyorPosition);
            Assert.That(trial.AtSurveyor, Is.True);
            Assert.That(trial.HasSurveyorClue, Is.False);
            Assert.That(trial.CanSecurePlank, Is.False);
            var contextualHint = GameObject.Find("EchoWell trial hint")?.GetComponent<Text>();
            Assert.That(contextualHint, Is.Not.Null);
            Assert.That(contextualHint.text,
                Is.EqualTo(RpgUiLocalization.Get("hint.surveyor_ask")),
                "Before hearing the surveyor's firsthand clue, the prompt must ask for it instead of revealing the brace action.");
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            yield return null;
            Assert.That(contextualHint.text,
                Is.EqualTo(RpgUiLocalization.Get("hint.surveyor_ask")),
                "The live unasked surveyor prompt must switch into Chinese.");
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            yield return null;
            Assert.That(contextualHint.text,
                Is.EqualTo(RpgUiLocalization.Get("hint.surveyor_ask")));
            var worldPose = trial.PlayerActor.GetComponentInChildren<RpgPlayerVisualAnimation>();
            Assert.That(worldPose, Is.Not.Null);
            float worldPoseDeadline = Time.realtimeSinceStartup + 3f;
            while (worldPose.CurrentState != "Idle" && Time.realtimeSinceStartup < worldPoseDeadline)
                yield return null;
            Assert.That(worldPose.CurrentState, Is.EqualTo("Idle"));
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            Assert.That(trial.HasSurveyorClue, Is.True);
            Assert.That(worldPose.CurrentState, Is.EqualTo("Action"),
                "A real spatial world interaction should use the same player action cue as a real bell pickup.");
            yield return new WaitForSecondsRealtime(0.45f);
            yield return null;
            Assert.That(worldPose.CurrentState, Is.EqualTo("Idle"));
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            Assert.That(worldPose.CurrentState, Is.EqualTo("Idle"),
                "The already-earned clue must not animate a fake second inspection.");
            // The actual survivor's warning changes language without
            // rewriting Makinom's plank evidence or advancing the rescue.
            var plankSpeech = GameObject.Find("EchoWell surveyor response")?.GetComponent<Text>();
            Assert.That(plankSpeech, Is.Not.Null);
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            yield return null;
            Assert.That(plankSpeech.text, Is.EqualTo(
                RpgUiLocalization.Get("surveyor.plank_clue")));
            Assert.That(plankSpeech.text, Does.Contain("路标"));
            Assert.That(RpgUiLocalization.Get("surveyor.plank_unsafe"),
                Does.Contain("撑不住"));
            Assert.That(RpgUiLocalization.Get("surveyor.plank_snapped"),
                Does.Contain("木板断了"));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            yield return null;
            Assert.That(plankSpeech.text, Is.EqualTo(
                RpgUiLocalization.Get("surveyor.plank_clue")));
            MoveTestLeader(playerBody, EchoWellTrial.UpperBoardPosition);
            Assert.That(trial.CanSecurePlank, Is.True);
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            yield return null;
            Assert.That(contextualHint.text,
                Is.EqualTo(RpgUiLocalization.Get("hint.plank_brace")),
                "The actual brace-plank instruction must be localized before taking the action.");
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            yield return null;
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            Assert.That(trial.PlankSecured, Is.True);
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            yield return null;
            Assert.That(plankSpeech.text, Is.EqualTo(
                RpgUiLocalization.Get("surveyor.plank_braced")));
            Assert.That(plankSpeech.text, Does.Contain("固定好了"));
            Assert.That(trial.PlankSecured, Is.True);
            Assert.That(contextualHint.text, Is.EqualTo(
                RpgUiLocalization.Get("hint.plank_braced")),
                "The live hint must acknowledge the completed brace instead of repeating the action.");
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            yield return null;
            Assert.That(plankSpeech.text, Is.EqualTo(
                RpgUiLocalization.Get("surveyor.plank_braced")));
            Assert.That(contextualHint.text, Is.EqualTo(
                RpgUiLocalization.Get("hint.plank_braced")));

            deadline = Time.realtimeSinceStartup + 10f;
            while (!trial.CanEscortSurveyor && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(trial.CanEscortSurveyor, Is.True);
            Assert.That(trial.CanTieEscortLine, Is.False,
                "No rope must disable only the optional tied-guide action.");
            // The surveyor advances in EchoWellView.Refresh (LateUpdate).
            // CanEscortSurveyor may become true AFTER that frame's hint was
            // resolved from its earlier position. Wait for the next actual
            // rendered hint; do not fake a view update or bypass the action.
            string leadHint = RpgUiLocalization.Get("hint.plank_lead");
            float liveHintDeadline = Time.realtimeSinceStartup + 1f;
            while (contextualHint.text != leadHint &&
                   Time.realtimeSinceStartup < liveHintDeadline)
                yield return null;
            Assert.That(contextualHint.text, Is.EqualTo(leadHint),
                "Once the plank is safe, the live prompt should explain how to begin escorting.");
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            yield return null;
            Assert.That(contextualHint.text, Is.EqualTo(
                RpgUiLocalization.Get("hint.plank_lead")));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            yield return null;
            Assert.That(contextualHint.text, Is.EqualTo(
                RpgUiLocalization.Get("hint.plank_lead")));
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            Assert.That(trial.SurveyorEscorting, Is.True);
            Assert.That(trial.SurveyorLineTied, Is.False);

            // Only the test-controlled leader moves in small increments. The
            // survivor must follow under his actual scene-local movement logic;
            // no NPC teleport, direct reward flag or forced route completion.
            // The saved escort route deliberately waits on the braced plank
            // until the player first crosses the gate (leader.x <= 0.85).
            // Do not demand close following while the survivor is waiting.
            MoveTestLeader(playerBody, new Vector2(1.4f, 0.7f));
            yield return null;
            Assert.That(Vector2.Distance(trial.SurveyorWorldPosition,
                EchoWellTrial.UpperBoardPosition), Is.LessThan(0.18f),
                "The surveyor must wait on the proven plank until the guide crosses the gate.");
            // The *live* trapped surveyor's gate instruction must be readable
            // in the selected language while he waits on the real plank;
            // changing language must not advance the escort or gate.
            var plankResponse = GameObject.Find("EchoWell surveyor response")?.GetComponent<Text>();
            Assert.That(plankResponse, Is.Not.Null);
            Assert.That(plankResponse.GetComponentInParent<Canvas>(),
                Is.SameAs(contextualHint.GetComponentInParent<Canvas>()));
            Assert.That(plankResponse.raycastTarget, Is.False);
            var speechCorners = new Vector3[4];
            var hintCorners = new Vector3[4];
            ((RectTransform)plankResponse.transform.parent).GetWorldCorners(speechCorners);
            ((RectTransform)contextualHint.transform.parent).GetWorldCorners(hintCorners);
            Assert.That(speechCorners[0].y, Is.GreaterThan(hintCorners[2].y),
                "The waiting surveyor's caption must not appear behind the control hint.");
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            yield return null;
            Assert.That(trial.SurveyorEscorting, Is.True);
            Assert.That(trial.RescueComplete, Is.False);
            Assert.That(plankResponse.text, Is.EqualTo(
                RpgUiLocalization.Get("surveyor.wait_at_plank")));
            Assert.That(plankResponse.text, Does.Contain("踏板"));
            Assert.That(contextualHint.text, Is.EqualTo(
                RpgUiLocalization.Get("hint.escort_gate_first")),
                "The live prompt must tell the player to cross the open gate before the waiting surveyor can move.");
            Assert.That(RpgUiLocalization.Get("surveyor.following"),
                Does.Contain("身后"));
            Assert.That(RpgUiLocalization.Get("hint.escort_gate_first"),
                Does.Contain("闸门"));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            yield return null;
            Assert.That(plankResponse.text, Is.EqualTo(
                RpgUiLocalization.Get("surveyor.wait_at_plank")));
            Assert.That(contextualHint.text, Is.EqualTo(
                RpgUiLocalization.Get("hint.escort_gate_first")));
            var firstSteps = new[]
            {
                new Vector2(0.6f, 0.0f), new Vector2(-0.3f, 0.0f)
            };
            foreach (Vector2 step in firstSteps)
            {
                MoveTestLeader(playerBody, step);
                if (step.x <= 0.85f && trial.SurveyorWorldPosition.x > 0.85f)
                {
                    Vector2 beforeCrossingFollow = trial.SurveyorWorldPosition;
                    // The real player is already west of the gate, but the
                    // survivor is still walking there from the upper plank.
                    // This is NOT a second gate interaction or a new route
                    // quest flag; the actual escort prompt must now point
                    // toward RETREAT instead of the already crossed gate.
                    yield return null;
                    Assert.That(trial.SurveyorEscorting, Is.True);
                    Assert.That(trial.RescueComplete, Is.False);
                    Assert.That(trial.SurveyorWorldPosition.x, Is.GreaterThan(0.85f));
                    Assert.That(trial.SurveyorWorldPosition.x,
                        Is.LessThan(beforeCrossingFollow.x),
                        "Crossing with the physics leader must start the live survivor moving west, not merely change the HUD hint.");
                    Assert.That(contextualHint.text, Is.EqualTo(
                        RpgUiLocalization.Get("hint.escort_to_retreat")),
                        "After the guide crosses the physical gate, direct the still-following survivor to RETREAT.");
                }
                deadline = Time.realtimeSinceStartup + 8f;
                while (Vector2.Distance(trial.SurveyorWorldPosition, step) > 1.35f &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(Vector2.Distance(trial.SurveyorWorldPosition, step),
                    Is.LessThanOrEqualTo(1.35f),
                    "Without a rope, the actual surveyor must remain close to the guide.");
            }
            bool sawWestSideReturnHint = false;
            for (float x = -1.15f; x > safe.x + 0.4f; x -= 0.9f)
            {
                Vector2 step = new Vector2(x, safe.y);
                MoveTestLeader(playerBody, step);
                deadline = Time.realtimeSinceStartup + 8f;
                while (Vector2.Distance(trial.SurveyorWorldPosition, step) > 1.35f &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(Vector2.Distance(trial.SurveyorWorldPosition, step),
                    Is.LessThanOrEqualTo(1.35f),
                    "The survivor must physically follow each return waypoint.");
                if (!sawWestSideReturnHint && trial.SurveyorWorldPosition.x < -0.65f &&
                    Vector2.Distance(step, safe) > 1.2f && !trial.SurveyorWaitingForLeader)
                {
                    yield return null;
                    Assert.That(trial.SurveyorEscorting, Is.True);
                    Assert.That(trial.RescueComplete, Is.False);
                    Assert.That(contextualHint.text, Is.EqualTo(
                        RpgUiLocalization.Get("hint.escort_to_retreat")),
                        "After both actors cross, keep the live return objective until they reach safety.");
                    sawWestSideReturnHint = true;
                }
            }
            Assert.That(sawWestSideReturnHint, Is.True, "Observe the escort on the west side before reaching RETREAT.");
            // The real escort hysteresis must be readable on the actual
            // 16px surveyor, not only in a HUD message. Keep the NPC's route
            // and state under the scene's own movement/refresh logic.
            var surveyorSprite = GameObject.Find("EchoWell trapped surveyor")
                ?.GetComponent<SpriteRenderer>();
            Assert.That(surveyorSprite, Is.Not.Null);
            yield return null;
            Color followingColor = surveyorSprite.color;
            Vector2 pausePosition = trial.SurveyorWorldPosition;
            Assert.That(pausePosition.x, Is.LessThan(-0.65f),
                "The leader-distance pause begins only after the surveyor crosses the gate.");
            // Move to the real open gateway, well beyond the 3.15-unit
            // no-rope breakaway threshold, not a guessed offset that can
            // land inside geometry. Wait for the live LateUpdate to publish
            // its escort hysteresis before asserting the display state.
            MoveTestLeader(playerBody, new Vector2(1.4f, 0f));
            deadline = Time.realtimeSinceStartup + 3f;
            while (!trial.SurveyorWaitingForLeader && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(trial.SurveyorWaitingForLeader, Is.True,
                "The NPC must actually pause when the guide leaves; NPC=" +
                trial.SurveyorWorldPosition + ", leader=" + playerBody.position +
                ", completed=" + trial.RescueComplete);
            yield return null;
            Assert.That(surveyorSprite.color,
                Is.EqualTo(new Color(1f, 0.73f, 0.42f)),
                "Abandoning the guide must visibly amber-mark the waiting surveyor.");
            Assert.That(Vector2.Distance(trial.SurveyorWorldPosition, pausePosition),
                Is.LessThan(0.05f),
                "The waiting surveyor must not teleport to the distant guide.");
            // Language changes while the NPC is genuinely waiting must update
            // both instructions without moving the NPC or changing escort state.
            var pausedHint = GameObject.Find("EchoWell trial hint")?.GetComponent<Text>();
            var pausedResponse = GameObject.Find("EchoWell surveyor response")?.GetComponent<Text>();
            Assert.That(pausedHint, Is.Not.Null);
            Assert.That(pausedResponse, Is.Not.Null);
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            yield return null;
            Assert.That(trial.SurveyorWaitingForLeader, Is.True);
            Assert.That(pausedHint.text, Is.EqualTo(
                RpgUiLocalization.Get("hint.escort_paused")));
            Assert.That(pausedResponse.text, Is.EqualTo(
                RpgUiLocalization.Get("surveyor.wait_for_leader")));
            Assert.That(pausedHint.text, Does.Contain("护送暂停"));
            Assert.That(pausedResponse.text, Does.Contain("走得太远"));
            Assert.That(RpgUiLocalization.Get("hint.escape_blocked"),
                Does.Contain("撤离受阻"));
            Assert.That(RpgUiLocalization.Get("surveyor.beast_gate"),
                Does.Contain("野兽"));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            yield return null;
            Assert.That(trial.SurveyorWaitingForLeader, Is.True);
            Assert.That(pausedHint.text, Is.EqualTo(
                RpgUiLocalization.Get("hint.escort_paused")));
            Assert.That(pausedResponse.text, Is.EqualTo(
                RpgUiLocalization.Get("surveyor.wait_for_leader")));
            if (retryDuringEscortPause)
            {
                // The player has returned to RETREAT but has not brought the
                // actual surveyor home. Retry must not bank a false rescue or
                // leave the waiting (amber) NPC from the abandoned attempt.
                MoveTestLeader(playerBody, safe);
                Assert.That(trial.RescueComplete, Is.False);
                trial.ApplyInput(Vector2.zero, false, false, true);
                var formationConfig = RpgPartyMovementConfig.Load();
                Assert.That(party.Actors.Count, Is.EqualTo(3));
                Assert.That(Vector2.Distance(party.Actors[1].transform.position,
                    safe + formationConfig.SecondFollowerOffset), Is.LessThan(0.05f),
                    "Retry must bring the second rescuer directly to the actual safe point.");
                Assert.That(Vector2.Distance(party.Actors[2].transform.position,
                    safe + formationConfig.ThirdFollowerOffset), Is.LessThan(0.05f),
                    "Retry must bring the third rescuer back without replaying an old path.");
                Assert.That(trial.SurveyorWaitingForLeader, Is.False);
                Assert.That(surveyorSprite.color, Is.EqualTo(followingColor),
                    "Retry must clear the amber waiting sprite before the next render.");
                Assert.That(Vector2.Distance(trial.SurveyorWorldPosition,
                    EchoWellTrial.SurveyorPosition), Is.LessThan(0.001f),
                    "Retry must return the actual survivor to the trapped position.");
                Assert.That(trial.SurveyorEscorting, Is.False);
                Assert.That(trial.GateOpen, Is.False);
                Assert.That(trial.RescueComplete, Is.False);
                yield return null;
                Assert.That(Vector2.Distance(party.Actors[1].transform.position,
                    safe + formationConfig.SecondFollowerOffset), Is.LessThan(0.05f),
                    "A subsequent ORK follower update must not restore the stale retry route.");
                Assert.That(Vector2.Distance(party.Actors[2].transform.position,
                    safe + formationConfig.ThirdFollowerOffset), Is.LessThan(0.05f));
                MoveTestLeader(playerBody, new Vector2(-0.55f, 0f));
                Assert.That(trial.CanEngageBeast, Is.True,
                    "An abandoned bell escort must still allow the original combat route.");
                yield break;
            }
            MoveTestLeader(playerBody, pausePosition);
            deadline = Time.realtimeSinceStartup + 3f;
            while (trial.SurveyorWaitingForLeader && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(trial.SurveyorWaitingForLeader, Is.False,
                "Returning to the NPC must clear the same escort pause state.");
            yield return null;
            Assert.That(surveyorSprite.color, Is.EqualTo(followingColor),
                "Returning to the surveyor must restore the normal follow sprite.");
            Assert.That(trial.RescueComplete, Is.False,
                "Near the exit is not equivalent to bringing the survivor all the way home.");
            var questReward = ORK.Quests.Get(EchoWellOrkParty.RescueQuestGuid).reward;
            var authoredExperience = questReward.experience;
            MoveTestLeader(playerBody, safe);
            yield return null;
            Assert.That(trial.RescueComplete, Is.False,
                "Reaching RETREAT with the guide alone is not a completed rescue while the surveyor is still approaching.");
            Assert.That(contextualHint.text, Is.EqualTo(
                RpgUiLocalization.Get("hint.escort_to_retreat")),
                "At RETREAT, the live prompt must keep the player focused on bringing the surveyor home instead of suggesting Retry.");
            deadline = Time.realtimeSinceStartup + 15f;
            while (!trial.RescueComplete && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(trial.RescueComplete, Is.True,
                "The noncombat route must complete only when the actual survivor reaches RETREAT.");
            Assert.That(questReward.experience, Is.SameAs(authoredExperience),
                "Settlement must leave the shared ORK reward definition intact.");
            AssertRescueReward(party);
            Assert.That(Vector2.Distance(trial.SurveyorWorldPosition, safe),
                Is.LessThanOrEqualTo(0.98f));
            Assert.That(trial.RopeRecovered || trial.CartKitReclaimed ||
                trial.DirectCombatComplete, Is.False);

            // The survivor's first response and rescue completion hint must
            // both follow the selected EN/zh UI locale on the *live* scene,
            // without rewriting Makinom's rescue state or ORK battle data.
            var rescueHint = GameObject.Find("EchoWell trial hint")?.GetComponent<Text>();
            var survivorResponse = GameObject.Find("EchoWell surveyor response")?.GetComponent<Text>();
            Assert.That(rescueHint, Is.Not.Null);
            Assert.That(survivorResponse, Is.Not.Null);
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            yield return null;
            Assert.That(trial.RescueComplete, Is.True);
            Assert.That(rescueHint.text, Is.EqualTo(
                RpgUiLocalization.Get("hint.rescue_complete")));
            Assert.That(survivorResponse.text, Is.EqualTo(
                RpgUiLocalization.Get("surveyor.rescued")));
            Assert.That(rescueHint.text, Does.Contain("救援成功"));
            Assert.That(survivorResponse.text, Does.Contain("测路人"));
            // The earned post-rescue surveyor, physical evidence and cart-route
            // feedback must all use saved EN/zh StringTables, not English literals.
            string[] earnedFeedbackKeys =
            {
                "surveyor.route_posted",
                "surveyor.kit_reclaimed",
                "surveyor.cart_mentioned",
                "surveyor.sign_removed",
                "observed.cart",
                "observed.rope",
                "observed.claws",
                "hint.route_posted",
                "hint.kit_reclaimed",
                "hint.cart_tell_nearby",
                "hint.cart_tell_later",
                "hint.cart_fetching",
                "hint.sign_removed",
            };
            string[] chineseFeedback = earnedFeedbackKeys.Select(RpgUiLocalization.Get).ToArray();
            Assert.That(chineseFeedback.All(value => value.Any(character => character >= '\u4e00' && character <= '\u9fff')),
                Is.True, "Every earned surveyor and route line must contain readable Chinese.");
            var chineseFont = RpgUiLocalization.PresentationFont(
                Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            Assert.That(rescueHint.font, Is.SameAs(chineseFont));
            Assert.That(survivorResponse.font, Is.SameAs(chineseFont));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            yield return null;
            Assert.That(rescueHint.text, Is.EqualTo(
                RpgUiLocalization.Get("hint.rescue_complete")));
            Assert.That(survivorResponse.text, Is.EqualTo(
                RpgUiLocalization.Get("surveyor.rescued")));
            for (int index = 0; index < earnedFeedbackKeys.Length; index++)
                Assert.That(RpgUiLocalization.Get(earnedFeedbackKeys[index]),
                    Is.Not.EqualTo(chineseFeedback[index]),
                    "Switching back to English must restore each authored line.");

            // The optional claw observation is a player-earned clue, not a
            // persistent hint to reveal on an otherwise fresh attempt. Do it
            // after finishing the fixed-cost rescue route to leave the route
            // comparison's recorded interaction counts unchanged.
            Assert.That(trial.ClawsObserved, Is.False);
            MoveTestLeader(playerBody, EchoWellTrial.ClawEvidencePosition);
            Assert.That(trial.CanInspectClaws, Is.True);
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            Assert.That(trial.ClawsObserved, Is.True,
                "The existing world interaction must actually earn the claw clue.");
            MoveTestLeader(playerBody, safe);
            // A successful sound-only rescue can be replayed in-place.
            // Invoke the normal Retry input at the real retreat mark: no
            // test-side Makinom variable reset or fake ORK victory.
            Assert.That(trial.PlayerPosition, Is.EqualTo(safe));
            trial.ApplyInput(Vector2.zero, false, false, true);
            yield return null;
            Assert.That(trial.RescueComplete, Is.False,
                "Retry must clear the earned rescue outcome for another attempt.");
            // Retry resets the Makinom encounter, not the completed ORK quest
            // or the earned group experience. A replay must not erase or farm
            // the reward from the first physical escort to safety.
            AssertRescueReward(party);
            Assert.That(trial.GateOpen, Is.False,
                "The noncombat latch must be closed for a fresh route choice.");
            Assert.That(trial.SurveyorEscorting, Is.False,
                "The previous guide cannot remain attached to the next attempt.");
            Assert.That(trial.PlankSecured, Is.False);
            Assert.That(trial.LowerPlankBroken, Is.False,
                "Retry must restore the physical weak plank for a fresh attempt.");
            Assert.That(weakPlank.sprite, Is.SameAs(intactPlankSprite),
                "Retry must restore the intact pixel silhouette as well as collision.");
            Assert.That(trial.HasSurveyorClue, Is.False);
            Assert.That(trial.ClawsObserved, Is.False,
                "Retry must clear the previously inspected claw trail for fair route discovery.");
            Assert.That(trial.IsCarrying || trial.HasBellTarget ||
                trial.IsSearching || trial.IsWrapped, Is.False,
                "Retry must clear the old bell lure, wrap and carry state.");
            Assert.That(Vector2.Distance(trial.BellPosition, initialBell),
                Is.LessThan(0.1f), "The physical bell must return to its saved stand.");
            Assert.That(Vector2.Distance(trial.BeastPosition, initialBeast),
                Is.LessThan(0.1f), "The beast must restart at the original encounter.");
            MoveTestLeader(playerBody, new Vector2(-0.55f, 0f));
            Assert.That(trial.CanEngageBeast, Is.True,
                "After a bell-route replay, the real ORK combat route must be available again.");

            // ORK can refuse a new encounter if its battle owner still holds
            // an earlier start. The visible button must not play a fake
            // successful attack when that real framework call declines it.
            var leaderPose = trial.PlayerActor.GetComponentInChildren<RpgPlayerVisualAnimation>();
            Assert.That(leaderPose, Is.Not.Null);
            Assert.That(leaderPose.CurrentState, Is.EqualTo("Idle"));
            var startedField = typeof(EchoWellOrkParty).GetField("battleStarted",
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance);
            Assert.That(startedField, Is.Not.Null);
            bool originalStarted = (bool)startedField.GetValue(party);
            try
            {
                startedField.SetValue(party, true);
                trial.ApplyInput(Vector2.zero, false, false, false, false, true);
                Assert.That(trial.DirectCombatStarted, Is.False,
                    "A declined ORK encounter must not create a Makinom battle flag.");
                Assert.That(leaderPose.CurrentState, Is.EqualTo("Idle"),
                    "A rejected Engage must not play a successful action animation.");
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True,
                    "A failed encounter start must return input to exploration.");
            }
            finally
            {
                startedField.SetValue(party, originalStarted);
            }
            Assert.That(trial.CanEngageBeast, Is.True,
                "Restoring the ORK battle owner must preserve the real encounter option.");

            LogAssert.Expect(UnityEngine.LogType.Log, "RPG_ROUTE_COST:BELL:world=4:turn=0:escort=3");
            Debug.Log("RPG_ROUTE_COST:BELL:world=4:turn=0:escort=3");
            Debug.Log("RPG_BELL_ONLY_RESCUE_VALIDATED");
        }

        // M3/M8: exercise the *live battle camera* through the existing ORK
        // Attack path, not a synthetic scene or a second camera controller.
        // Cover both extreme player positions and narrow viewports without
        // changing the player physics or committing a viewport preference.
        internal static void AssertRescueReward(EchoWellOrkParty party)
        {
            Assert.That(EchoWellOrkParty.RescueSettled, Is.True);
            foreach (var member in party.Members)
                Assert.That(member.Status[EchoWellOrkParty.ExperienceStatus].GetValue(),
                    Is.EqualTo(EchoWellOrkParty.RescueExperience));

            var questSetting = ORK.Quests.Get(EchoWellOrkParty.RescueQuestGuid);
            var restoredQuests = new QuestHandler();
            try
            {
                restoredQuests.LoadGame(ORK.Game.Quests.SaveGame());
                Assert.That(restoredQuests.GetQuest(questSetting)?.IsFinished(), Is.True,
                    "ORK must serialize the completed rescue under its stable quest GUID.");
            }
            finally
            {
                ORK.Game.PlayerHandler.Changed -= restoredQuests.PlayerChanged;
            }

            Assert.That(party.SettleRescue(), Is.True);
            foreach (var member in party.Members)
                Assert.That(member.Status[EchoWellOrkParty.ExperienceStatus].GetValue(),
                    Is.EqualTo(EchoWellOrkParty.RescueExperience),
                    "Settling the same rescue again must not grant duplicate experience.");
        }

        internal static void RecordRescueRouteStart(string route, EchoWellTrial trial, EchoWellOrkParty party)
        {
            Vector2 leader = trial.PlayerPosition;
            Vector2 bell = trial.BellPosition;
            Vector2 beast = trial.BeastPosition;
            string hp = string.Join(",", party.Members.Select(member =>
                System.FormattableString.Invariant($"{member.Status[1].GetValue():F2}")));
            string state = System.FormattableString.Invariant(
                $"{leader.x:F2},{leader.y:F2}|{bell.x:F2},{bell.y:F2}|{beast.x:F2},{beast.y:F2}|{hp}|{party.Beast.Status[1].GetValue():F2}|{trial.GateOpen}|{trial.IsCarrying}|{trial.RescueComplete}");
            string marker = $"RPG_ROUTE_START:{route}:{state}";
            LogAssert.Expect(UnityEngine.LogType.Log, marker);
            Debug.Log(marker);
        }

        private static void VerifyBattleCameraKeepsBothExitsVisible(Rigidbody2D leader)
        {
            var rig = Object.FindFirstObjectByType<RpgCameraRig>();
            Assert.That(rig, Is.Not.Null, "Live EchoWell requires the one saved Cinemachine rig.");
            Assert.That(rig.VirtualCamera, Is.Not.Null);
            Assert.That(rig.FramingTarget, Is.Not.Null);
            var camera = rig.GetComponent<Camera>();
            Assert.That(camera, Is.Not.Null);
            Assert.That(camera.orthographic, Is.True);

            Vector2 originalPosition = leader.position;
            float originalAspect = camera.aspect;
            try
            {
                // 21:9 monitors and portrait windows must preserve the same
                // authored exits and pixel framing as the usual desktop ratios.
                foreach (float aspect in new[] { 21f / 9f, 16f / 9f, 4f / 3f, 1f, 3f / 4f, 9f / 16f })
                {
                    camera.aspect = aspect;
                    foreach (float playerX in new[] { -7f, 7f })
                    foreach (float playerY in new[] { -3f, 3f })
                    {
                        MoveTestLeader(leader, new Vector2(playerX, playerY));
                        rig.RefreshFraming();
                        float halfHeight = rig.VirtualCamera.Lens.OrthographicSize;
                        float halfWidth = halfHeight * aspect;
                        Vector3 center = rig.FramingTarget.position;
                        // Both authored source/retreat ends at +/-8.1 require
                        // 0.12 world-unit breathing space. Allow half a source
                        // pixel because the framing target is quantized at 16 PPU.
                        const float requiredEdge = 8.1f + 0.12f - 1f / 32f;
                        Assert.That(halfWidth - Mathf.Abs(center.x),
                            Is.GreaterThanOrEqualTo(requiredEdge),
                            "Cinemachine may follow, but cannot crop either EchoWell exit at aspect " + aspect);
                        Assert.That(halfHeight - Mathf.Abs(center.y),
                            Is.GreaterThanOrEqualTo(3.2f + 0.12f),
                            "Camera follow must keep the trial's upper and lower edges visible.");
                        Assert.That(center.x * RpgCameraRig.PixelsPerUnit,
                            Is.EqualTo(Mathf.Round(center.x * RpgCameraRig.PixelsPerUnit))
                                .Within(0.001f),
                            "Horizontal framing must stay on the 16-PPU pixel grid.");
                        Assert.That(center.y * RpgCameraRig.PixelsPerUnit,
                            Is.EqualTo(Mathf.Round(center.y * RpgCameraRig.PixelsPerUnit))
                                .Within(0.001f),
                            "Vertical framing must stay on the 16-PPU pixel grid.");
                    }
                }
            }
            finally
            {
                camera.aspect = originalAspect;
                MoveTestLeader(leader, originalPosition);
                rig.RefreshFraming();
            }
        }

        private static void MoveTestLeader(Rigidbody2D body, Vector2 position)
        {
            // Teleport *only* the player during this focused branching test.
            // The full smoke path separately verifies real walking/input.
            body.linearVelocity = Vector2.zero;
            body.position = position;
            Physics2D.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator ReturnScreenKeepsRescueOutcomeLocalizedAcrossLanguageChanges()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            double deadline = EditorApplication.timeSinceStartup + 30;
            while ((!Maki.Initialized || !ORK.Initialized) &&
                   EditorApplication.timeSinceStartup < deadline)
                yield return null;
            Assert.That(Maki.Initialized && ORK.Initialized, Is.True);

            var entry = Object.FindFirstObjectByType<RpgTitleEntrance>();
            Assert.That(entry, Is.Not.Null, "The saved Bootstrap entry must be present.");
            var variables = Maki.Game.Variables;
            Assert.That(variables, Is.Not.Null);
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            variables.Set(EchoWellTrial.EntryOutcomeKey, 2);
            variables.Set(EchoWellTrial.EntryCartKitKey, 1);
            variables.Set(EchoWellTrial.EntrySafeRouteKey, 1);
            variables.Set(EchoWellTrial.EntryBeastContactsKey, 0);
            entry.RefreshReturnOutcome();
            Assert.That(entry.ReturnSummaryText, Does.Contain("SURVEYOR SAFE"));
            Assert.That(entry.ReturnSummaryText, Does.Contain("MAP KIT RECOVERED"));
            Assert.That(entry.ReturnSummaryText, Does.Contain("SAFE ROUTE POSTED"));

            // A language toggle must refresh the existing summary immediately,
            // even when Makinom's outcome variables have not changed.
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            Assert.That(entry.ReturnSummaryText, Does.Contain("测路人获救"));
            Assert.That(entry.ReturnSummaryText, Does.Contain("地图工具已取回"));
            Assert.That(entry.ReturnSummaryText, Does.Contain("安全返程路线已标记"));
            var storyLabel = entry.GetComponentsInChildren<Button>(true)
                .Single(button => button.gameObject.name == "S00 Whitewater prologue button")
                .GetComponentInChildren<Text>();
            Assert.That(storyLabel.text, Is.EqualTo(RpgUiLocalization.Get("entry.whitewater_prologue")));
            Assert.That(storyLabel.font.HasCharacter('中'), Is.True,
                "The story entry must use the authored Chinese font and translation.");

            variables.Set(EchoWellTrial.EntryBeastContactsKey, 2);
            entry.RefreshReturnOutcome();
            Assert.That(entry.ReturnSummaryText, Does.Contain("遭遇野兽次数：2"));
            variables.Set(EchoWellTrial.EntryOutcomeKey, 0);
            entry.RefreshReturnOutcome();
            Assert.That(entry.ReturnSummaryText, Does.Contain("撤退"));
            Assert.That(entry.ReturnSummaryText, Does.Contain("遭遇野兽次数：2"));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            Assert.That(entry.ReturnSummaryText, Does.Contain("WITHDREW / BEAST CONTACTS: 2"));

            // A first launch with no return history must stay quiet; a real
            // retreat with no beast contact must still acknowledge the exit.
            variables.Set(EchoWellTrial.EntryBeastContactsKey, 0);
            variables.Set(EchoWellTrial.EntryOutcomeRecordedKey, 0);
            entry.RefreshReturnOutcome();
            Assert.That(entry.ReturnSummaryText, Is.Empty,
                "A fresh entry cannot be misreported as a retreat.");
            variables.Set(EchoWellTrial.EntryOutcomeRecordedKey, 1);
            entry.RefreshReturnOutcome();
            Assert.That(entry.ReturnSummaryText, Does.Contain("WITHDREW / BEAST CONTACTS: 0"),
                "Returning safely without encountering the beast still needs a visible result.");
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            Assert.That(entry.ReturnSummaryText, Does.Contain("撤退"));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);

            // A player must be able to use the same SFX mixer control from
            // actual UGUI, with the button following EN/zh and the saved mute
            // choice surviving fresh AudioSource routing.
            Button sfxButton = entry.GetComponentsInChildren<Button>(true)
                .Single(button => button.gameObject.name == "EchoWell SFX toggle");
            Text sfxLabel = sfxButton.GetComponentInChildren<Text>();
            AudioMixer mixer = Resources.Load<AudioMixer>(RpgAudioBus.MixerResource);
            Assert.That(mixer, Is.Not.Null);
            Assert.That(sfxLabel, Is.Not.Null);
            bool hadMutePref = PlayerPrefs.HasKey(RpgAudioBus.MutePreferenceKey);
            int oldMutePref = PlayerPrefs.GetInt(RpgAudioBus.MutePreferenceKey, 0);
            try
            {
                bool before = RpgAudioBus.IsMuted;
                Assert.That(sfxLabel.text, Is.EqualTo(RpgUiLocalization.Get(
                    before ? "entry.sfx_unmute" : "entry.sfx_mute")));
                sfxButton.onClick.Invoke();
                Assert.That(RpgAudioBus.IsMuted, Is.EqualTo(!before));
                Assert.That(RpgAudioBus.TryGetVolume(mixer, out float changedDb), Is.True);
                Assert.That(changedDb, Is.EqualTo(before ? 0f : -80f).Within(0.1f));
                Assert.That(sfxLabel.text, Is.EqualTo(RpgUiLocalization.Get(
                    before ? "entry.sfx_mute" : "entry.sfx_unmute")));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(sfxLabel.text, Is.EqualTo(RpgUiLocalization.Get(
                    before ? "entry.sfx_mute" : "entry.sfx_unmute")));
                Assert.That(sfxLabel.font.HasCharacter('音'), Is.True);
                var bell = new GameObject("SFX button routed bell").AddComponent<AudioSource>();
                try
                {
                    RpgAudioBus.Route(bell);
                    Assert.That(bell.outputAudioMixerGroup.name, Is.EqualTo("SFX"));
                    Assert.That(RpgAudioBus.TryGetVolume(mixer, out float routedDb), Is.True);
                    Assert.That(routedDb, Is.EqualTo(changedDb).Within(0.1f));
                }
                finally
                {
                    Object.Destroy(bell.gameObject);
                }

                sfxButton.onClick.Invoke();
                Assert.That(RpgAudioBus.IsMuted, Is.EqualTo(before));
                Assert.That(sfxLabel.text, Is.EqualTo(RpgUiLocalization.Get(
                    before ? "entry.sfx_unmute" : "entry.sfx_mute")));
            }
            finally
            {
                RpgAudioBus.SetMuted(mixer, oldMutePref != 0);
                if (!hadMutePref)
                    PlayerPrefs.DeleteKey(RpgAudioBus.MutePreferenceKey);
                PlayerPrefs.Save();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator PlayerLanguageChoiceSurvivesFreshPlayAndUpdatesEntryUi()
        {
            // Simulate a player toggling language before a full Play Mode
            // domain restart; the next Bootstrap UI must be born in Chinese.
            const string key = RpgUiLocalization.LanguagePreferenceKey;
            // UnityTest domain reloads do not retain captured coroutine
            // locals reliably. Preserve the previous editor session values
            // outside the test iterator so cleanup cannot hide the real
            // Play Mode assertion failure or discard a developer's setting.
            const string saved = "rpg.trial.echo-well.m9-test.saved.";
            SessionState.SetBool(saved + "has", PlayerPrefs.HasKey(key));
            SessionState.SetString(saved + "value", PlayerPrefs.GetString(key, string.Empty));
            SessionState.SetString(saved + "language", RpgUiLocalization.Language);
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                RpgUiLocalization.Toggle();
                Assert.That(RpgUiLocalization.Language,
                    Is.EqualTo(RpgUiLocalization.Chinese));
                Assert.That(PlayerPrefs.GetString(key),
                    Is.EqualTo(RpgUiLocalization.Chinese),
                    "The player's own UI toggle must persist the chosen language.");

                // Non-player diagnostic changes must not overwrite the
                // preference that a fresh game session will restore.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(PlayerPrefs.GetString(key),
                    Is.EqualTo(RpgUiLocalization.Chinese));

                EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
                yield return new EnterPlayMode(expectDomainReload: true);
                Assert.That(RpgUiLocalization.Language,
                    Is.EqualTo(RpgUiLocalization.Chinese),
                    "The language must restore before a new Bootstrap scene is presented.");
                var entry = Object.FindFirstObjectByType<RpgTitleEntrance>();
                Assert.That(entry, Is.Not.Null);
                var storyLabel = entry.GetComponentsInChildren<Button>(true)
                    .Single(button => button.gameObject.name == "S00 Whitewater prologue button")
                    .GetComponentInChildren<Text>();
                Assert.That(storyLabel.text, Is.EqualTo(RpgUiLocalization.Get("entry.whitewater_prologue")));
                Assert.That(storyLabel.font.HasCharacter('中'), Is.True,
                    "The freshly constructed story entry must use the saved Chinese table and glyphs.");
                yield return new ExitPlayMode();
            }
            finally
            {
                string previousLanguage = SessionState.GetString(saved + "language",
                    RpgUiLocalization.English);
                RpgUiLocalization.SetLanguage(
                    previousLanguage == RpgUiLocalization.Chinese
                        ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                if (SessionState.GetBool(saved + "has", false))
                    PlayerPrefs.SetString(key, SessionState.GetString(saved + "value",
                        RpgUiLocalization.English));
                else
                    PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        [UnityTearDown]
        public IEnumerator RestoreEditMode()
        {
            if (Application.isPlaying)
                yield return new ExitPlayMode();
        }

        private static IEnumerator RunTrialInPlayerLoop()
        {
            double deadline = EditorApplication.timeSinceStartup + 30;
            while ((!Maki.Initialized || !ORK.Initialized) && EditorApplication.timeSinceStartup < deadline)
                yield return null;

            Assert.That(Maki.Initialized && ORK.Initialized, Is.True, "The saved Bootstrap project must start.");
            // Bootstrap has its own 30-second watchdog. The full end-to-end
            // play-through now contains an additional real cart inspection,
            // physical rescue, sign correction and map-kit recovery. Give the
            // scenario a separate bounded window; individual interaction
            // waits in the smoke host still fail after 10 seconds.
            deadline = EditorApplication.timeSinceStartup + 90;
            var root = new GameObject("EchoWell CI runner");
            Object.DontDestroyOnLoad(root);
            var host = root.AddComponent<EchoWellSmokeHost>();
            LogAssert.Expect(UnityEngine.LogType.Log, "RPG_SIGNAL_VALIDATED");
            host.Run();
            while (!host.ExitCode.HasValue && EditorApplication.timeSinceStartup < deadline)
                yield return null;
            Assert.That(host.ExitCode, Is.EqualTo(0), "The real Play Mode trial must complete.");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
