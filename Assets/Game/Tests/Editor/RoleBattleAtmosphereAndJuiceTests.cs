using NUnit.Framework;
using System.Reflection;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RoleBattleAtmosphereAndJuiceTests
    {
        [Test]
        public void AllWorldVfxSpritesMatchSixteenPpuPointFilteredPixelArt()
        {
            Sprite[] sprites =
            {
                RoleBattleAtmosphereAndJuiceDirector.ContactShadowSprite(),
                RoleBattleAtmosphereAndJuiceDirector.TurnRingSprite(),
                RoleBattleAtmosphereAndJuiceDirector.SlashSprite(),
                RoleBattleAtmosphereAndJuiceDirector.ImpactRingSprite(),
                RoleBattleAtmosphereAndJuiceDirector.SparkSprite(),
                RoleBattleAtmosphereAndJuiceDirector.DustMoteSprite(),
            };

            foreach (Sprite sprite in sprites)
            {
                Assert.That(sprite, Is.Not.Null);
                Assert.That(sprite.pixelsPerUnit, Is.EqualTo(16f), sprite.name + " must match 16 PPU world art.");
                Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Point), sprite.name + " must stay point-filtered.");
                Assert.That(sprite.texture.GetPixel(0, 0).a, Is.EqualTo(0f), sprite.name + " must not be a flat solid box.");
            }
        }

        [Test]
        public void SquashStretchAndWhiteFlashCurvesAreVolumeConservingAndFiniteGuarded()
        {
            Vector2 peak = RoleBattleAtmosphereAndJuiceDirector.EvaluateSquashStretch(0.12f);
            Assert.That(peak.x, Is.LessThan(0.92f));
            Assert.That(peak.y, Is.GreaterThan(1.08f));
            Assert.That(peak.x * peak.y, Is.EqualTo(1f).Within(0.02f));
            Assert.That(RoleBattleAtmosphereAndJuiceDirector.EvaluateSquashStretch(1f), Is.EqualTo(Vector2.one));
            Assert.That(RoleBattleAtmosphereAndJuiceDirector.EvaluateSquashStretch(float.NaN), Is.EqualTo(Vector2.one));

            Assert.That(RoleBattleAtmosphereAndJuiceDirector.EvaluateWhiteFlash(0.05f), Is.EqualTo(1f));
            Assert.That(RoleBattleAtmosphereAndJuiceDirector.EvaluateWhiteFlash(0.75f), Is.Zero);
            Assert.That(RoleBattleAtmosphereAndJuiceDirector.EvaluateWhiteFlash(float.PositiveInfinity), Is.Zero);
        }

        private static void InvokeVfxStep(RoleBattleAtmosphereAndJuiceDirector director,
            string name, params object[] args)
        {
            var method = typeof(RoleBattleAtmosphereAndJuiceDirector).GetMethod(
                name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, name);
            method.Invoke(director, args);
        }

        [Test]
        public void ImpactJuiceSpawnsWorldBurstDeformsAndRestoresActorAndCameraWithoutDrift()
        {
            var directorObj = new GameObject("RoleJuiceTestDirector");
            var actorObj = new GameObject("MockBeastVisual");
            var camObj = new GameObject("MockBattleCamera", typeof(Camera));

            var actorRenderer = actorObj.AddComponent<SpriteRenderer>();
            Vector3 restScale = new Vector3(1.15f, 0.95f, 1f);
            Color restColor = new Color(0.82f, 0.78f, 0.88f, 1f);
            actorObj.transform.localScale = restScale;
            actorRenderer.color = restColor;

            Vector3 restCamPos = new Vector3(41f, 28f, -10f);
            camObj.transform.position = restCamPos;
            var cam = camObj.GetComponent<Camera>();

            try
            {
                var director = directorObj.AddComponent<RoleBattleAtmosphereAndJuiceDirector>();
                InvokeVfxStep(director, "TriggerImpactJuice",
                    actorRenderer,
                    new Vector3(45f, 28f, 0f),
                    new Color(1f, 0.88f, 0.44f, 1f),
                    -28f,
                    0.16f,
                    1f);

                // Slash + Ring + 10 Sparks = 12 world SpriteRenderers spawned under the director.
                SpriteRenderer[] vfxRenderers = directorObj.GetComponentsInChildren<SpriteRenderer>(true);
                Assert.That(vfxRenderers.Length, Is.EqualTo(12));

                // Mid-impact: actor flashes pure white, squashes/stretches, camera kicks.
                InvokeVfxStep(director, "StepEffects", 0.03f, 0.03f, cam);
                Assert.That(actorRenderer.color, Is.EqualTo(Color.white));
                Assert.That(actorObj.transform.localScale.x, Is.LessThan(restScale.x));
                Assert.That(actorObj.transform.localScale.y, Is.GreaterThan(restScale.y));
                Assert.That(camObj.transform.position, Is.Not.EqualTo(restCamPos));

                // Settlement: exact actor scale/color, exact camera position, and zero leaked VFX.
                InvokeVfxStep(director, "StepEffects", 0.5f, 0.53f, cam);
                Assert.That(actorObj.transform.localScale, Is.EqualTo(restScale));
                Assert.That(actorRenderer.color, Is.EqualTo(restColor));
                Assert.That(camObj.transform.position, Is.EqualTo(restCamPos));
                Assert.That(directorObj.GetComponentsInChildren<SpriteRenderer>(true).Length, Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(directorObj);
                Object.DestroyImmediate(actorObj);
                Object.DestroyImmediate(camObj);
            }
        }
    }
}
