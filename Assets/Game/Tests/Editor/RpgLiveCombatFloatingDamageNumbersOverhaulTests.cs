using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveCombatFloatingDamageNumbersOverhaulTests
    {
        [Test]
        public void SpawnNumberFormatsDamageCritAndHealAndNeverBlocksRaycasts()
        {
            var host = new GameObject("CombatNumbersFormatTest");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatFloatingDamageNumbersOverhaul>();

                Assert.That(overhaul.SpawnNumber(Vector3.zero, 0, RpgLiveCombatNumberKind.Damage), Is.False);
                Assert.That(overhaul.SpawnNumber(new Vector3(1f, 2f, 0f), 28, RpgLiveCombatNumberKind.Damage), Is.True);
                Assert.That(overhaul.SpawnNumber(new Vector3(2f, 2f, 0f), 64, RpgLiveCombatNumberKind.CriticalDamage), Is.True);
                Assert.That(overhaul.SpawnNumber(new Vector3(0f, 1f, 0f), 35, RpgLiveCombatNumberKind.Heal), Is.True);

                Assert.That(overhaul.ActivePopupCount, Is.EqualTo(3));
                Assert.That(overhaul.GetActivePopupTextAt(0), Is.EqualTo("28"));
                Assert.That(overhaul.GetActivePopupTextAt(1), Is.EqualTo("64!"));
                Assert.That(overhaul.GetActivePopupTextAt(2), Is.EqualTo("+35"));

                foreach (Graphic g in host.GetComponentsInChildren<Graphic>(true))
                    Assert.That(g.raycastTarget, Is.False, $"Graphic {g.name} must keep raycastTarget=false.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SpawnNumberUsesTheBundledPixelFontAcrossEnglishAndChinese()
        {
            Font bundled = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.That(bundled, Is.Not.Null);

            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("CombatNumbersPixelFontTest");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatFloatingDamageNumbersOverhaul>();

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(overhaul.SpawnNumber(new Vector3(1f, 2f, 0f), 28, RpgLiveCombatNumberKind.Damage), Is.True);
                Assert.That(overhaul.SpawnNumber(new Vector3(2f, 2f, 0f), 64, RpgLiveCombatNumberKind.CriticalDamage), Is.True);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(overhaul.SpawnNumber(new Vector3(0f, 1f, 0f), 35, RpgLiveCombatNumberKind.Heal), Is.True);

                Text[] labels = host.GetComponentsInChildren<Text>(true);
                Assert.That(labels.Length, Is.EqualTo(RpgLiveCombatFloatingDamageNumbersOverhaul.MaxPooledNumbers));
                foreach (Text label in labels)
                {
                    Assert.That(label.font, Is.SameAs(bundled), $"Label {label.name} must use the bundled pixel font.");
                    Assert.That(label.raycastTarget, Is.False);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void StepPopupsAdvancesLifecycleAndRecyclesAfterDuration()
        {
            var host = new GameObject("CombatNumbersLifecycleTest");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatFloatingDamageNumbersOverhaul>();
                Assert.That(overhaul.SpawnNumber(Vector3.zero, 42, RpgLiveCombatNumberKind.Damage), Is.True);
                Assert.That(overhaul.ActivePopupCount, Is.EqualTo(1));

                overhaul.StepPopups(0.40f);
                Assert.That(overhaul.ActivePopupCount, Is.EqualTo(1));

                overhaul.StepPopups(0.60f);
                Assert.That(overhaul.ActivePopupCount, Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void CurvesAndPoolReuseRemainBoundedUnderBurstTraffic()
        {
            Assert.That(RpgLiveCombatFloatingDamageNumbersOverhaul.EvaluatePopOffsetY(0f), Is.EqualTo(0f));
            Assert.That(RpgLiveCombatFloatingDamageNumbersOverhaul.EvaluatePopOffsetY(1f), Is.GreaterThan(40f));
            Assert.That(RpgLiveCombatFloatingDamageNumbersOverhaul.EvaluatePopupAlpha(0.3f), Is.EqualTo(1f));
            Assert.That(RpgLiveCombatFloatingDamageNumbersOverhaul.EvaluatePopupAlpha(1f), Is.EqualTo(0f));
            Assert.That(
                RpgLiveCombatFloatingDamageNumbersOverhaul.EvaluatePopScale(0.18f, RpgLiveCombatNumberKind.CriticalDamage),
                Is.GreaterThan(RpgLiveCombatFloatingDamageNumbersOverhaul.EvaluatePopScale(0.18f, RpgLiveCombatNumberKind.Damage)));

            var host = new GameObject("CombatNumbersPoolCapTest");
            try
            {
                var overhaul = host.AddComponent<RpgLiveCombatFloatingDamageNumbersOverhaul>();
                for (int i = 1; i <= RpgLiveCombatFloatingDamageNumbersOverhaul.MaxPooledNumbers + 5; i++)
                {
                    overhaul.StepPopups(0.01f);
                    Assert.That(overhaul.SpawnNumber(Vector3.zero, i, RpgLiveCombatNumberKind.Damage), Is.True);
                }

                Assert.That(overhaul.ActivePopupCount, Is.EqualTo(RpgLiveCombatFloatingDamageNumbersOverhaul.MaxPooledNumbers));
                overhaul.ClearAllPopups();
                Assert.That(overhaul.ActivePopupCount, Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
