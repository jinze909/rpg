using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M05LastFerryTests
    {
        [Test]
        public void WestLampTakesTheRepairerAndOnlyTheDryWrenchSendsTheFerryHome() =>
            CrossAtLowTide(true, RpgUiLocalization.English);

        [Test]
        public void EastLampTakesTheMotherAndTheVoiceIsNotHerSon() =>
            CrossAtLowTide(false, RpgUiLocalization.Chinese);

        private static void CrossAtLowTide(bool west, string language)
        {
            var values = new Dictionary<string, int>();
            M06FamilyLetterDeliveryFactsTests.SeedArrival(values);
            int Read(string key) => values.TryGetValue(key, out int v) ? v : 0;
            void Write(string key, int value) => values[key] = value;
            string previous = RpgUiLocalization.Language;
            var root = new GameObject("M05 last ferry");
            var camera = new GameObject("M05 quay camera", typeof(Camera)).GetComponent<Camera>();
            camera.orthographic = true;
            M05RedSaltHarborSceneHost scene = null;
            const string passenger = "rpg.story.m05.last-ferry-passenger";
            string destination = west ? "rsh.repair-stall" : "rsh.se-breakwater";
            string other = west ? "rsh.se-breakwater" : "rsh.repair-stall";
            string quest = west ? "q.rsh.check-hull-planks" : "q.rsh.hear-fisher-rumors";
            string progress = RpgMapExplorationTracker.QuestProgressKey(quest);
            string reward = RpgWorldOrkExplorationBridge.QuestRewardedKey(quest);
            string route = west ? "m05-ferry-yard-en" : "m05-ferry-fog-zh";
            void Walk(Vector2 dir, float tiles) =>
                scene.StepSurvey(new RpgMapInputFrame { Move = dir }, tiles / scene.ActiveSurvey.Host.BaseMoveSpeed);
            void Use() => scene.StepSurvey(new RpgMapInputFrame { InteractPressed = true }, 0f);
            void Back() => scene.StepSurvey(new RpgMapInputFrame { CloseModalPressed = true }, 0f);
            string Hint() => root.transform.Find("M05 outer berth survey/M05 survey controls/M05 survey hint")
                .GetComponentInChildren<Text>().text;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                scene = new M05RedSaltHarborSceneHost(root.transform, camera, Read, Write,
                    _ => Assert.Fail("A ferry is not a story handoff."), () => Assert.Fail("Unexpected exit."));
                var quay = scene.Exploration;
                Assert.That(quay.StepExploration(Vector2.right, 6f / quay.Explorer.MoveSpeedTilesPerSecond), Is.True);
                Vector2 departure = quay.PlayerPosition;
                Assert.That(quay.TryInteractAtCurrentPosition(), Is.True);
                var world = scene.ActiveSurvey;
                Assert.That(world, Is.Not.Null);
                var backLabel = root.transform.Find("M05 outer berth survey/M05 survey controls/M05 return to quay")
                    .GetComponentInChildren<Text>();
                Assert.That(backLabel.text, Does.StartWith("[Escape]"));
                Walk(Vector2.left, 5);
                Use();
                Walk(Vector2.right, 10);
                Use();
                Use();
                Assert.That(Read(passenger), Is.Zero, "A repeated knot input cannot choose a passenger.");
                Assert.That(Hint(), Does.Contain(west ? "One trip" : "只够送一趟"));
                Walk(Vector2.left, 5);
                Capture(root, world, route + "-choice");
                Walk(west ? Vector2.left : Vector2.right, 7);
                Walk(Vector2.up, 1);
                Assert.That(Hint(), Does.Contain(west ? "mother must wait" : "修船匠得等"));
                Assert.That(world.Host.Tracker.IsMarkerDiscovered(destination), Is.False);
                scene.StepSurvey(new RpgMapInputFrame { RequestedModalToggle = RpgMapModalKind.QuestJournal }, 0f);
                Use();
                Assert.That(Read(passenger), Is.Zero);
                Back();
                scene.StepSurvey(new RpgMapInputFrame { RequestedModalToggle = RpgMapModalKind.WorldAtlas }, 0f);
                scene.StepSurvey(new RpgMapInputFrame { RequestedModalToggle = RpgMapModalKind.QuestJournal }, 0f);
                scene.StepSurvey(new RpgMapInputFrame
                    { RequestedModalToggle = RpgMapModalKind.WorldAtlas, InteractPressed = true }, 0f);
                Assert.That(world.JournalPanel.IsVisible, Is.False);
                Assert.That(world.MinimapHud.IsOverviewMode, Is.True);
                Use();
                Assert.That(Read(passenger), Is.Zero);
                Back();
                Use();
                Assert.That(Read(passenger), Is.EqualTo(west ? 1 : 2));
                Assert.That(world.Host.FindNearbyMarker(out var marker), Is.True);
                Assert.That(marker.Id, Is.EqualTo(destination));
                Assert.That(world.Host.Tracker.IsMarkerDiscovered(destination), Is.True);
                Assert.That(world.Host.Tracker.IsMarkerDiscovered(other), Is.False);
                Assert.That(Vector2.Distance(scene.CameraRig.FramingTarget.position, world.Host.PlayerPosition),
                    Is.LessThan(0.1f));
                Use();
                Assert.That(Read(progress), Is.Zero, "Arrival alone is not an inspection.");
                Capture(root, world, route + "-arrival");
                Walk(Vector2.up, 1);
                Use();
                Use();
                Assert.That(Read(progress), Is.EqualTo(1));
                Assert.That(Hint(), Does.Contain(west ? "Inspector" : "两短一长"));
                var hero = world.Host.HeroVisual.SpriteRenderer;
                string clue = west ? "Decor_rope_coil_" : "Decor_net_pile_";
                var prop = world.Host.ChunkRenderer.RootObject.GetComponentsInChildren<SpriteRenderer>()
                    .Single(item => item.enabled && item.name.StartsWith(clue));
                Assert.That(prop.sortingOrder, Is.LessThan(hero.sortingOrder),
                    "Inspecting the net or coil must not put the prop over the player's face.");
                Capture(root, world, route + "-clue");
                Vector2 wrong = west ? Vector2.right : Vector2.left;
                Walk(wrong, 5);
                Use();
                Assert.That(Hint(), Does.Contain(west ? "sleeve" : "空空"));
                Assert.That(Read(progress), Is.EqualTo(1));
                Assert.That(Read(reward), Is.Zero);
                Walk(-wrong, 10);
                Use();
                Use();
                Assert.That(Read(progress), Is.EqualTo(2));
                Assert.That(Read(reward), Is.EqualTo(1));
                Walk(wrong, 5);
                Walk(Vector2.down, 1);
                string ending = Hint();
                Assert.That(ending, Does.Contain(west ? "supper" : "又喊了一声"));
                Capture(root, world, route + "-outcome");
                Back();
                Assert.That(world.IsDisposed, Is.True);
                Assert.That(quay.PlayerPosition, Is.EqualTo(departure));
                Assert.That(quay.TryInteractAtCurrentPosition(), Is.True);
                Walk(wrong, 7);
                Walk(Vector2.up, 1);
                Use();
                Assert.That(Read(passenger), Is.EqualTo(west ? 1 : 2));
                Assert.That(scene.ActiveSurvey.Host.Tracker.IsMarkerDiscovered(other), Is.False);
                scene.StepSurvey(new RpgMapInputFrame { RequestedModalToggle = RpgMapModalKind.FastTravelBeacons }, 0f);
                Assert.That(scene.ActiveSurvey.JournalPanel.TryClickFastTravel(other), Is.False);
                Assert.That(scene.ActiveSurvey.JournalPanel.TryClickFastTravel(destination), Is.True);
                scene.StepSurvey(default, 0f);
                Assert.That(Hint(), Is.EqualTo(ending));
                Assert.That(Read(M05HarborVisitFacts.VisitedMaskKey), Is.Zero);
                Assert.That(Read(M05LandingFacts.ReadyBerthsKey), Is.EqualTo(10));
                Assert.That(M05LandingFacts.TryResetForNewVisit(Write), Is.True);
                Use();
                Assert.That(scene.ActiveSurvey, Is.Null);
                Assert.That(Read(passenger), Is.Zero);
                Assert.That(Read(progress), Is.Zero);
                Assert.That(Read(reward), Is.Zero);
            }
            finally
            {
                scene?.Dispose();
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(previous);
            }
        }

        // EditMode composition of the mounted map and active UGUI at 16 PPU.
        // Leave the actual Cinemachine/Pixel Perfect camera and its lens alone;
        // the evidence camera renders through its own Pixel Perfect camera so
        // the frames are as sharp as the player's view (M8).
        private static void Capture(GameObject root, RpgMapPlayableSession world, string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var camera = new GameObject("M05 ferry evidence", typeof(Camera)).GetComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 180f / (2 * 16);
            camera.transform.position = world.Host.HeroVisual.ActorObject.transform.position + Vector3.back * 10;
            var overlays = root.GetComponentsInChildren<Canvas>()
                .Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay)
                .Select(c => (canvas: c, order: c.sortingOrder, plane: c.planeDistance, prior: c.worldCamera)).ToArray();
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(960, 540, 24);
            var frame = new Texture2D(960, 540, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                foreach (var c in overlays)
                {
                    c.canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    c.canvas.worldCamera = camera;
                    c.canvas.planeDistance = 1f;
                    c.canvas.sortingOrder = c.order + 1000;
                }
                Canvas.ForceUpdateCanvases();
                RpgFrameCapture.RenderPixelPerfect(camera);
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                frame.Apply();
                Directory.CreateDirectory("artifacts/p0/story");
                File.WriteAllBytes("artifacts/p0/story/" + name + ".png", frame.EncodeToPNG());
            }
            finally
            {
                foreach (var c in overlays)
                {
                    c.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    c.canvas.worldCamera = c.prior;
                    c.canvas.planeDistance = c.plane;
                    c.canvas.sortingOrder = c.order;
                }
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(frame);
                Object.DestroyImmediate(camera.gameObject);
            }
        }
    }
}
