using System.Reflection;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorldLanternAndBeaconTests
    {
        private GameObject _host;
        private GameObject _canvasRoot;
        private RpgWorldLanternAndBeaconDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("WorldLanternBeaconTestHost");
            _director = _host.AddComponent<RpgWorldLanternAndBeaconDirector>();
            _canvasRoot = new GameObject("MockWorldCanvas", typeof(RectTransform), typeof(Canvas));
        }

        [TearDown]
        public void TearDown()
        {
            if (_director != null)
            {
                _director.CleanupAll();
            }

            if (_canvasRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(_canvasRoot);
            }

            if (_host != null)
            {
                UnityEngine.Object.DestroyImmediate(_host);
            }
        }

        [Test]
        public void SceneScan_UsesLiveWorldWithoutMutatingAuthoredHierarchy()
        {
            var owner = new GameObject("Linchao scan owner");
            LinchaoSquareWorld world = null;
            Texture2D texture = null;
            Sprite sprite = null;
            try
            {
                world = LinchaoSquareWorld.Attach(owner.transform, _canvasRoot.transform);
                Assert.That(world, Is.Not.Null);
                var scan = typeof(RpgWorldLanternAndBeaconDirector).GetMethod("ScanActiveWorldScene",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(scan, Is.Not.Null);
                scan.Invoke(_director, null);
                int startCount = _director.TrackedLightCount;

                texture = new Texture2D(8, 8);
                sprite = Sprite.Create(texture, new Rect(0f, 0f, 8f, 8f), Vector2.one * 0.5f);
                var outside = new GameObject("Offstage lantern", typeof(SpriteRenderer));
                outside.transform.SetParent(owner.transform, false);
                outside.GetComponent<SpriteRenderer>().sprite = sprite;
                scan.Invoke(_director, null);
                Assert.That(_director.TrackedLightCount, Is.EqualTo(startCount));

                var stage = new GameObject("Dock Lantern Test", typeof(SpriteRenderer));
                stage.transform.SetParent(world.WorldRoot, false);
                stage.GetComponent<SpriteRenderer>().sprite = sprite;
                int before = world.WorldRoot.childCount;
                scan.Invoke(_director, null);
                scan.Invoke(_director, null);
                Assert.That(_director.TrackedLightCount, Is.EqualTo(startCount + 1));
                Assert.That(world.WorldRoot.childCount, Is.EqualTo(before));
                Assert.That(stage.transform.childCount, Is.Zero);
            }
            finally
            {
                world?.Dispose();
                UnityEngine.Object.DestroyImmediate(owner);
                if (sprite != null) UnityEngine.Object.DestroyImmediate(sprite);
                if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void ClassifyObjectName_SeparatesLanternsNpcsLandmarksAndIgnoredObjects()
        {
            Assert.That(RpgWorldLanternAndBeaconDirector.ClassifyObjectName("HarborLantern_01"),
                Is.EqualTo(WorldPropVisualKind.LanternLight));
            Assert.That(RpgWorldLanternAndBeaconDirector.ClassifyObjectName("CampGuardNpc"),
                Is.EqualTo(WorldPropVisualKind.NpcActor));
            Assert.That(RpgWorldLanternAndBeaconDirector.ClassifyObjectName("SurveyorSignpost"),
                Is.EqualTo(WorldPropVisualKind.InteractableLandmark));
            Assert.That(RpgWorldLanternAndBeaconDirector.ClassifyObjectName("HeroWalkRoot"),
                Is.EqualTo(WorldPropVisualKind.None));
            Assert.That(RpgWorldLanternAndBeaconDirector.ClassifyObjectName("SoundwellBackdrop"),
                Is.EqualTo(WorldPropVisualKind.None));
        }

        [Test]
        public void RegisterPropAndStepEffects_BuildsIsolatedReadableAssetsWithoutBlockingRaycasts()
        {
            var lantern = new GameObject("DockLantern", typeof(RectTransform));
            lantern.transform.SetParent(_canvasRoot.transform, false);

            var npc = new GameObject("SquareVillagerNpc", typeof(RectTransform));
            npc.transform.SetParent(_canvasRoot.transform, false);
            npc.GetComponent<RectTransform>().sizeDelta = new Vector2(36f, 48f);

            var landmark = new GameObject("BellShrineInteract", typeof(SpriteRenderer));
            landmark.transform.SetParent(_host.transform, false);

            Assert.That(_director.RegisterProp(lantern, WorldPropVisualKind.LanternLight), Is.True);
            Assert.That(_director.RegisterProp(lantern, WorldPropVisualKind.LanternLight), Is.False);
            Assert.That(_director.RegisterProp(npc, WorldPropVisualKind.NpcActor), Is.True);
            Assert.That(_director.RegisterProp(landmark, WorldPropVisualKind.InteractableLandmark), Is.True);

            Assert.That(_director.TrackedLightCount, Is.EqualTo(1));
            Assert.That(_director.TrackedNpcShadowCount, Is.EqualTo(2));
            Assert.That(_director.TrackedBeaconCount, Is.EqualTo(1));

            // 2D SpriteRenderer landmark hierarchy must remain untouched (visuals live under isolated director root).
            Assert.That(landmark.transform.childCount, Is.EqualTo(0));

            // NPC UI contact shadow must sit behind NPC in sibling order and never block raycasts.
            var shadowTransform = _canvasRoot.transform.Find("NpcContactShadow");
            Assert.That(shadowTransform, Is.Not.Null);
            Assert.That(shadowTransform.GetSiblingIndex(), Is.LessThan(npc.transform.GetSiblingIndex()));
            Assert.That(shadowTransform.GetComponent<RawImage>().raycastTarget, Is.False);
            Assert.That(lantern.transform.Find("WorldLanternGlow").GetComponent<RawImage>().raycastTarget, Is.False);

            // Readable procedural textures
            Assert.That(_director.LightGlowTexture.GetPixel(16, 16).a, Is.GreaterThan(0.85f));
            Assert.That(_director.LightGlowTexture.GetPixel(0, 0).a, Is.LessThan(0.01f));
            Assert.That(_director.ContactShadowTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.ContactShadowTexture.GetPixel(8, 4).a, Is.EqualTo(1f));
            Assert.That(_director.ContactShadowTexture.GetPixel(0, 0).a, Is.EqualTo(0f));
            Assert.That(_director.BeaconDiamondTexture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(_director.BeaconDiamondTexture.GetPixel(3, 3).a, Is.EqualTo(1f));
            Assert.That(_director.BeaconDiamondTexture.GetPixel(0, 0).a, Is.EqualTo(0f));

            for (int i = 0; i < 20; i++)
            {
                _director.StepEffects(0.05f);
            }

            _director.CleanupAll();
            Assert.That(_director.TrackedLightCount, Is.EqualTo(0));
            Assert.That(_director.TrackedNpcShadowCount, Is.EqualTo(0));
            Assert.That(_director.TrackedBeaconCount, Is.EqualTo(0));
            Assert.That(_director.LightGlowTexture, Is.Null);
        }
    }
}
