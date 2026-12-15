using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgFloatingCombatPopupsTests
    {
        private GameObject _host;
        private RpgFloatingCombatPopupsDirector _director;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("FloatingCombatPopupsTestHost");
            _director = _host.AddComponent<RpgFloatingCombatPopupsDirector>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_director != null)
            {
                _director.CleanupVisuals();
            }

            if (_host != null)
            {
                UnityEngine.Object.DestroyImmediate(_host);
            }
        }

        [Test]
        public void ObservedHealthDelta_ShowsOnceAndRespectsTheEncounterCamera()
        {
            var cameraHost = new GameObject("Popup projection camera", typeof(Camera));
            try
            {
                Camera camera = cameraHost.GetComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 3f;
                camera.aspect = 2f;
                camera.rect = new Rect(0.15f, 0.1f, 0.7f, 0.8f);
                camera.transform.position = new Vector3(0f, 0f, -10f);

                Assert.That(_director.TrySpawnHealthDelta(7, 7, camera, Vector3.zero), Is.False);
                Assert.That(_director.TrySpawnHealthDelta(7, 3, camera, new Vector3(20f, 0f, 0f)), Is.False);
                Assert.That(_director.TrySpawnHealthDelta(7, 3, camera, Vector3.zero), Is.True);
                Assert.That(_director.ActivePopupCount, Is.EqualTo(1));
                Assert.That(_director.PopupCanvas.GetComponentInChildren<Text>().text, Is.EqualTo("-4"));

                Assert.That(_director.TrySpawnHealthDelta(3, 6, camera, Vector3.zero), Is.True);
                Assert.That(_director.ActivePopupCount, Is.EqualTo(2));
                Assert.That(System.Array.Exists(_director.PopupCanvas.GetComponentsInChildren<Text>(),
                    label => label.text == "+3"), Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(cameraHost);
            }
        }

        [Test]
        public void SpawnDamageAndHealingUseTheBundledFontForSignedCombatLabels()
        {
            Font bundled = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.That(bundled, Is.Not.Null);
            foreach (char glyph in "-+!0123456789格挡")
                Assert.That(bundled.HasCharacter(glyph), Is.True, $"Missing popup glyph: {glyph}");

            string previousLanguage = RpgUiLocalization.Language;
            var anchor = new Vector2(0.55f, 0.52f);
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                _director.SpawnDamage(4, anchor);
                _director.SpawnDamage(24, anchor, isCritical: true);
                _director.SpawnHeal(15, anchor);

                // Switch while the same popup canvas is alive.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                _director.SpawnDamage(4, anchor);
                _director.SpawnStatus(CombatPopupKind.Guard, "格挡", anchor);

                Text[] labels = _director.PopupCanvas.GetComponentsInChildren<Text>();
                Assert.That(labels.Length, Is.EqualTo(5));
                AssertPopupLabel(labels[0], bundled, "-4", 28, anchor);
                AssertPopupLabel(labels[1], bundled, "-24!", 34, anchor);
                AssertPopupLabel(labels[2], bundled, "+15", 28, anchor);
                AssertPopupLabel(labels[3], bundled, "-4", 28, anchor);
                AssertPopupLabel(labels[4], bundled, "格挡", 28, anchor);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        private static void AssertPopupLabel(Text label, Font font, string text, int fontSize, Vector2 anchor)
        {
            Assert.That(label.font, Is.SameAs(font));
            Assert.That(label.text, Is.EqualTo(text));
            Assert.That(label.fontSize, Is.EqualTo(fontSize));
            Assert.That(label.rectTransform.anchorMin, Is.EqualTo(anchor));
            Assert.That(label.rectTransform.anchorMax, Is.EqualTo(anchor));
            Assert.That(label.rectTransform.sizeDelta, Is.EqualTo(new Vector2(240f, 52f)));
            Assert.That(label.preferredWidth, Is.GreaterThan(0f).And.LessThan(240f));
            Assert.That(label.raycastTarget, Is.False);
        }

        [Test]
        public void Curves_GuardAgainstNonFiniteInputsAndFollowElasticArcProfile()
        {
            Assert.That(RpgFloatingCombatPopupsDirector.EvaluatePopScale(float.NaN, false), Is.GreaterThan(0.5f));
            Assert.That(RpgFloatingCombatPopupsDirector.EvaluatePopScale(0.14f, true),
                Is.GreaterThan(RpgFloatingCombatPopupsDirector.EvaluatePopScale(0.14f, false)));
            Assert.That(RpgFloatingCombatPopupsDirector.EvaluatePopScale(0.5f, false), Is.EqualTo(1f).Within(0.001f));

            Vector2 peakOffset = RpgFloatingCombatPopupsDirector.EvaluateArcOffset(0.8f, 20f, 50f);
            Assert.That(peakOffset.y, Is.GreaterThan(45f));
            Assert.That(float.IsNaN(RpgFloatingCombatPopupsDirector.EvaluateArcOffset(float.PositiveInfinity, float.NaN, float.NaN).x),
                Is.False);

            Assert.That(RpgFloatingCombatPopupsDirector.EvaluateAlpha(0.5f), Is.EqualTo(1f));
            Assert.That(RpgFloatingCombatPopupsDirector.EvaluateAlpha(1.0f), Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void SpawnAndStepPopups_CreatesNonBlockingOutlinedLabelsAndCleansUpAfterLifetime()
        {
            _director.SpawnDamage(24, new Vector2(0.55f, 0.52f), isCritical: true);
            _director.SpawnHeal(15, new Vector2(0.32f, 0.45f));
            _director.SpawnStatus(CombatPopupKind.Guard, "格挡", new Vector2(0.35f, 0.48f));

            Assert.That(_director.PopupCanvas, Is.Not.Null);
            Assert.That(_director.PopupCanvas.sortingOrder, Is.EqualTo(72));
            Assert.That(_director.PopupCanvas.GetComponent<GraphicRaycaster>(), Is.Null);
            Assert.That(_director.ActivePopupCount, Is.EqualTo(3));

            var graphics = _director.PopupCanvas.GetComponentsInChildren<Graphic>(true);
            Assert.That(graphics.Length, Is.EqualTo(3));
            for (int i = 0; i < graphics.Length; i++)
            {
                Assert.That(graphics[i].raycastTarget, Is.False);
                Assert.That(graphics[i].GetComponent<Outline>(), Is.Not.Null);
            }

            _director.StepPopups(0.25f);
            Assert.That(_director.ActivePopupCount, Is.EqualTo(3));

            _director.StepPopups(1.2f);
            Assert.That(_director.ActivePopupCount, Is.EqualTo(0));

            _director.CleanupVisuals();
            Assert.That(_director.PopupCanvas, Is.Null);
        }
    }
}
