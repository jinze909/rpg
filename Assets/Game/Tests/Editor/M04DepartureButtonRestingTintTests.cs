using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M04DepartureButtonRestingTintTests
    {
        [Test]
        public void CustomPaletteButtonsSeedTheirRestingTintImmediately()
        {
            var root = new GameObject("M04 readiness button resting tint");
            M04DepartureReadinessView view = null;
            try
            {
                var ready = new M04DepartureManifest(
                    M03VoyageChoice.HanQiaoOfficial,
                    "Inspected hull",
                    "Confirmed pilot",
                    3,
                    "Inspected tender",
                    true,
                    18,
                    13,
                    "Named landing receiver",
                    true,
                    false);
                view = new M04DepartureReadinessView(root.transform, ready, _ => { }, () => { });
                foreach (Button button in new[] { view.ConfirmButton, view.BackButton })
                {
                    Assert.That(button.targetGraphic, Is.Not.Null, button.name);
                    Assert.That(button.targetGraphic.canvasRenderer.GetColor(),
                        Is.EqualTo(button.colors.normalColor * button.colors.colorMultiplier),
                        button.name);
                }
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
