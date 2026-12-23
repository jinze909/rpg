using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    // RpgCameraRig pixel-safe pan, authored room lens and translated/rotated framing.
    public sealed class RpgCameraRigTests
    {
        [Test]
        public void TranslatedEchoWellCameraSnapsWorldPixelsWithoutCroppingRoomEdges()
        {
            // A translated trial origin is not guaranteed to lie on a 16-PPU
            // grid. The physical camera target must, while both exits remain
            // inside the same authored lens/pan bounds.
            var method = typeof(RpgCameraRig).GetMethod("PixelSafeWorldPan",
                System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            foreach (float origin in new[] { -2.19f, -0.03125f, 0f, 0.18f, 3.117f })
            {
                foreach (float limit in new[] { 0.125f, 0.28f, 0.85f })
                {
                    foreach (float delta in new[] { -9f, -0.19f, -0.015f,
                        0f, 0.015f, 0.19f, 9f })
                    {
                        float worldPan = (float)method.Invoke(null,
                            new object[] { origin, delta, limit });
                        Assert.That(worldPan * RpgCameraRig.PixelsPerUnit,
                            Is.EqualTo(Mathf.Round(worldPan *
                                RpgCameraRig.PixelsPerUnit)).Within(0.0001f),
                            "A translated room must not leave its final camera target on a subpixel.");
                        Assert.That(Mathf.Abs(worldPan - origin),
                            Is.LessThanOrEqualTo(limit + 0.0001f),
                            "Snapping world pixels must not hide a visible exit.");
                    }
                }
            }

            // At the original grid-aligned room origin the historic camera
            // framing stays identical, including its conservative edge clamp.
            foreach (float delta in new[] { -2f, -0.18f, 0f, 0.18f, 2f })
            {
                const float limit = 0.28f;
                int safePixels = Mathf.FloorToInt(limit *
                    RpgCameraRig.PixelsPerUnit);
                float historic = (float)Mathf.Clamp(Mathf.RoundToInt(delta *
                    RpgCameraRig.PixelsPerUnit), -safePixels, safePixels) /
                    RpgCameraRig.PixelsPerUnit;
                float actual = (float)method.Invoke(null,
                    new object[] { 0f, delta, limit });
                Assert.That(actual, Is.EqualTo(historic),
                    "Untranslated camera behavior and lens framing must not change.");
            }

            // If no whole pixel is physically inside the allowed pan range,
            // preserving the room is more important than forcing a crop.
            float noRoomToPan = (float)method.Invoke(null,
                new object[] { 0.013f, 0.02f, 0.003f });
            Assert.That(noRoomToPan, Is.EqualTo(0.013f));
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
        // DISPLAY-003: every walkable world shows the 320x180 view at the
        // largest whole zoom, and a wider or taller landscape screen shows
        // more of the world at that zoom instead of black bars. 16:9 stays
        // exactly as it was; a portrait screen without fill keeps the window.
        [Test]
        public void WorldMapFillsWideAndTallLandscapeScreensWithMoreWorldAtTheSameWholeZoom()
        {
            var root = new GameObject("wide screen world root");
            var frame = new GameObject("wide screen world frame");
            var leader = new GameObject("wide screen world leader");
            var cameraObject = new GameObject("wide screen world camera", typeof(Camera));
            var targets = new System.Collections.Generic.List<RenderTexture>();
            try
            {
                const float mapWidth = 48f, mapHeight = 26f;
                frame.transform.SetParent(root.transform, false);
                frame.transform.localPosition = new Vector3(mapWidth * 0.5f, mapHeight * 0.5f, 0f);
                leader.transform.SetParent(root.transform, false);
                var camera = cameraObject.GetComponent<Camera>();
                camera.orthographic = true;
                camera.enabled = false;
                var rig = cameraObject.AddComponent<RpgCameraRig>();
                rig.InitializeForWorldMap(camera, leader.transform, frame.transform,
                    new Vector2(mapWidth * 0.5f, mapHeight * 0.5f));
                var pixel = cameraObject.GetComponent<UnityEngine.Rendering.Universal.PixelPerfectCamera>();
                Assert.That(pixel, Is.Not.Null);

                var shapes = new (int Width, int Height, int ViewX, int ViewY)[]
                {
                    (960, 540, 320, 180), (1920, 1080, 320, 180),
                    (1260, 540, 420, 180), (2560, 1080, 426, 180), (3440, 1440, 430, 180),
                    (960, 720, 320, 240), (960, 600, 320, 200), (1920, 1200, 320, 200),
                    (1366, 768, 341, 192), (640, 480, 320, 240),
                };
                foreach (var shape in shapes)
                {
                    Assert.That(RpgCameraRig.LandscapeWorldView(shape.Width, shape.Height),
                        Is.EqualTo(new Vector2Int(shape.ViewX, shape.ViewY)), $"{shape.Width}x{shape.Height}");
                    var target = RenderTexture.GetTemporary(shape.Width, shape.Height, 0);
                    targets.Add(target);
                    camera.targetTexture = target;
                    foreach (Vector3 spot in new[] { new Vector3(0.5f, 0.5f, 0f),
                        new Vector3(mapWidth - 0.5f, mapHeight - 0.5f, 0f), new Vector3(24f, 13f, 0f) })
                    {
                        leader.transform.position = spot;
                        rig.RefreshFraming();
                        string label = $"{shape.Width}x{shape.Height} at {spot}";
                        bool reference = shape.ViewX == 320 && shape.ViewY == 180;
                        Assert.That(pixel.refResolutionX, Is.EqualTo(shape.ViewX), label);
                        Assert.That(pixel.refResolutionY, Is.EqualTo(shape.ViewY), label);
                        Assert.That(pixel.cropFrame, Is.EqualTo(reference
                            ? UnityEngine.Rendering.Universal.PixelPerfectCamera.CropFrame.Windowbox
                            : UnityEngine.Rendering.Universal.PixelPerfectCamera.CropFrame.None), label);
                        int zoom = Mathf.Min(shape.Width / shape.ViewX, shape.Height / shape.ViewY);
                        Assert.That(zoom, Is.EqualTo(Mathf.Max(1, Mathf.Min(shape.Width / 320,
                            shape.Height / 180))), $"{label}: the whole zoom must not change.");
                        float halfHeight = shape.ViewY / (2f * RpgCameraRig.PixelsPerUnit);
                        float halfWidth = shape.ViewX / (2f * RpgCameraRig.PixelsPerUnit);
                        Assert.That(rig.VirtualCamera.Lens.OrthographicSize, Is.EqualTo(halfHeight).Within(0.0001f),
                            label);
                        Vector3 centre = rig.FramingTarget.position;
                        Assert.That(centre.x - halfWidth, Is.GreaterThanOrEqualTo(-0.001f),
                            $"{label}: the extra width must not show past the map's left edge.");
                        Assert.That(centre.x + halfWidth, Is.LessThanOrEqualTo(mapWidth + 0.001f), label);
                        Assert.That(centre.y - halfHeight, Is.GreaterThanOrEqualTo(-0.001f),
                            $"{label}: the extra height must not show past the map's bottom edge.");
                        Assert.That(centre.y + halfHeight, Is.LessThanOrEqualTo(mapHeight + 0.001f), label);
                    }
                }

                // A portrait screen without the fill keeps the 320x180 window,
                // and a landscape screen afterwards gets its own view back.
                var portrait = RenderTexture.GetTemporary(320, 800, 0);
                targets.Add(portrait);
                camera.targetTexture = portrait;
                rig.RefreshFraming();
                Assert.That(pixel.refResolutionX, Is.EqualTo(RpgCameraRig.ReferenceWidth));
                Assert.That(pixel.refResolutionY, Is.EqualTo(RpgCameraRig.ReferenceHeight));
                Assert.That(pixel.cropFrame,
                    Is.EqualTo(UnityEngine.Rendering.Universal.PixelPerfectCamera.CropFrame.Windowbox));
                camera.targetTexture = targets[2];
                rig.RefreshFraming();
                Assert.That(pixel.refResolutionX, Is.EqualTo(420));
                Assert.That(rig.VirtualCamera.Lens.OrthographicSize, Is.EqualTo(5.625f).Within(0.0001f));
            }
            finally
            {
                if (cameraObject != null)
                    cameraObject.GetComponent<Camera>().targetTexture = null;
                Object.DestroyImmediate(cameraObject);
                foreach (RenderTexture target in targets)
                    RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(leader);
                Object.DestroyImmediate(frame);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NearSquareWindowsNeverSeePastTheWharfEdges()
        {
            // About 1251 to 1279 pixels a side still takes the 3x zoom, whose
            // view (up to 426 px) is taller than the 26-tile M04 wharf
            // (416 px). The map caps the view and the camera windowboxes it.
            int mapWidth = M04DockVerification.Width * RpgCameraRig.PixelsPerUnit;
            int mapHeight = M04DockVerification.Height * RpgCameraRig.PixelsPerUnit;
            foreach (int side in new[] { 1251, 1260, 1270, 1279 })
            {
                Vector2Int plain = RpgCameraRig.LandscapeWorldView(side, side);
                Assert.That(plain.y, Is.GreaterThan(mapHeight), side + ": the uncapped view overshoots.");
                Vector2Int view = RpgCameraRig.LandscapeWorldView(side, side, mapWidth, mapHeight, out bool capped);
                Assert.That(capped, Is.True, side.ToString());
                Assert.That(view.y, Is.EqualTo(mapHeight), side.ToString());
                Assert.That(view.x, Is.EqualTo(plain.x), side.ToString());
            }

            // Screens the map already covers keep the whole extra view.
            foreach (var screen in new[] { (1920, 1080), (3440, 1440), (1024, 768), (1280, 1024), (1250, 1250) })
            {
                Vector2Int plain = RpgCameraRig.LandscapeWorldView(screen.Item1, screen.Item2);
                Vector2Int view = RpgCameraRig.LandscapeWorldView(screen.Item1, screen.Item2,
                    mapWidth, mapHeight, out bool capped);
                Assert.That(capped, Is.False, screen.ToString());
                Assert.That(view, Is.EqualTo(plain), screen.ToString());
            }

            // A map smaller than the reference view keeps the reference.
            Vector2Int tiny = RpgCameraRig.LandscapeWorldView(1920, 1080, 100, 100, out bool tinyCapped);
            Assert.That(tiny, Is.EqualTo(new Vector2Int(RpgCameraRig.ReferenceWidth, RpgCameraRig.ReferenceHeight)));
            Assert.That(tinyCapped, Is.False);
        }

        [Test]
        public void EveryWalkableWorldIsLargerThanTheWidestAndTallestLandscapeView()
        {
            // DISPLAY-003: wide and tall landscape screens see more world at
            // the same whole zoom. Every world the rig frames must stay larger
            // than that view, or the pan clamp would centre the map and show
            // empty background past both edges. Map triggers and encounters
            // are all near the player, so the extra view shows scenery only.
            RpgStageMap whitewater = RpgStageMap.Load(RpgStageMap.WhitewaterPath);
            RpgStageMap linchao = RpgStageMap.Load(RpgStageMap.LinchaoSquarePath);
            RpgStageMap oldGuard = RpgStageMap.Load(RpgStageMap.OldGuardCampPath);
            RedSaltHarborMapLayout redSalt = RedSaltHarborMapLayout.Build();
            M06MineCampMapLayout mineCamp = M06MineCampMapLayout.Build();
            var worlds = new (string Name, int Width, int Height)[]
            {
                ("S00 Whitewater", whitewater.Width, whitewater.Height),
                ("Linchao square", linchao.Width, linchao.Height),
                ("Old guard camp", oldGuard.Width, oldGuard.Height),
                ("M04 wharf", M04DockVerification.Width, M04DockVerification.Height),
                ("M05 Red Salt", redSalt.Width, redSalt.Height),
                ("M06 mine camp", mineCamp.Width, mineCamp.Height),
            };
            var screens = new (int Width, int Height)[]
            {
                (1920, 1080), (2560, 1080), (3440, 1440), (3840, 1080), (5120, 1440), (2560, 720),
                (1024, 768), (2048, 1536), (1280, 1024), (1920, 1200), (1366, 768),
            };
            foreach (var world in worlds)
            {
                foreach (var screen in screens)
                {
                    Vector2Int view = RpgCameraRig.LandscapeWorldView(screen.Width, screen.Height);
                    string label = $"{world.Name} at {screen.Width}x{screen.Height}";
                    Assert.That(world.Width * RpgCameraRig.PixelsPerUnit, Is.GreaterThanOrEqualTo(view.x),
                        $"{label}: the view is wider than the map.");
                    Assert.That(world.Height * RpgCameraRig.PixelsPerUnit, Is.GreaterThanOrEqualTo(view.y),
                        $"{label}: the view is taller than the map.");
                }
            }
        }
    }
}
