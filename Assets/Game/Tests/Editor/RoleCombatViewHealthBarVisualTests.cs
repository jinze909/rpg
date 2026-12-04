using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RoleCombatViewHealthBarVisualTests
    {
        [Test]
        public void EvaluateTrailRatio_DrainsSmoothlyOnDamageAndSnapsUpOnHeal()
        {
            float afterHit = RoleCombatView.EvaluateTrailRatio(1f, 0.5f, 0.2f);
            Assert.That(afterHit, Is.GreaterThan(0.5f).And.LessThan(1f),
                "Trailing damage gauge should lag behind an HP drop for clear hit readability.");

            float settled = RoleCombatView.EvaluateTrailRatio(afterHit, 0.5f, 2f);
            Assert.That(settled, Is.EqualTo(0.5f));

            float healed = RoleCombatView.EvaluateTrailRatio(0.4f, 0.85f, 0.016f);
            Assert.That(healed, Is.EqualTo(0.85f), "Healing should snap the trail up immediately.");

            Assert.That(RoleCombatView.EvaluateTrailRatio(float.NaN, 0.6f, 0.1f), Is.EqualTo(0.6f));
            Assert.That(RoleCombatView.EvaluateTrailRatio(0.8f, float.PositiveInfinity, 0.1f), Is.Zero);
        }

        [Test]
        public void RoleCombatView_BuildsFramedTracksTrailingGaugesAndActivePlatesWithoutBlockingInput()
        {
            var root = new GameObject("RoleHudVisualTestRoot");
            var host = new GameObject("RoleHudEncounterStub");
            var encounter = host.AddComponent<OrkRoleEncounter>();
            RoleCombatView view = null;

            try
            {
                view = new RoleCombatView(root.transform, encounter);
                Transform hud = view.Canvas.transform;
                for (int i = 0; i < 4; i++)
                {
                    Transform track = FindDeep(hud, "ORK health track " + i);
                    Transform trail = FindDeep(hud, "ORK health trail " + i);
                    Transform bar = FindDeep(hud, "ORK health " + i);
                    Transform sheen = FindDeep(hud, "ORK health sheen " + i);

                    Assert.That(track, Is.Not.Null, "Missing framed HP track " + i);
                    Assert.That(trail, Is.Not.Null, "Missing trailing damage bar " + i);
                    Assert.That(bar, Is.Not.Null, "Missing live HP bar " + i);
                    Assert.That(sheen, Is.Not.Null, "Missing top sheen strip " + i);

                    Assert.That(track.GetComponent<Image>().raycastTarget, Is.False);
                    Assert.That(trail.GetComponent<Image>().raycastTarget, Is.False);
                    Assert.That(bar.GetComponent<Image>().raycastTarget, Is.False);
                    Assert.That(sheen.GetComponent<Image>().raycastTarget, Is.False);
                }
                for (int i = 0; i < 3; i++)
                {
                    Transform plate = FindDeep(hud, "ORK rescuer plate " + i);
                    Assert.That(plate, Is.Not.Null);
                    Assert.That(plate.GetComponent<Image>().raycastTarget, Is.False);
                }
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(host);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
                if (child.name == name)
                    return child;
            return null;
        }
    }
}
