using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveInteractableFloatingPromptAndNpcCrestOverhaulTests
    {
        [Test]
        public void AttachCrest_StartsHidden_UsesPointFilteredSpriteAboveOwner_AndIsIdempotent()
        {
            var mechGo = new GameObject("SoundwellSideBell", typeof(SpriteRenderer));
            try
            {
                var sr = mechGo.GetComponent<SpriteRenderer>();
                sr.sortingOrder = 6;

                Assert.That(RpgLiveInteractableFloatingPromptAndNpcCrestOverhaul.AttachCrest(
                    mechGo.transform, RpgLiveInteractCrestStyle.MechanismGold), Is.True);

                Transform crestTf = mechGo.transform.Find(RpgLiveInteractableFloatingPromptAndNpcCrestOverhaul.CrestObjectName);
                Assert.That(crestTf, Is.Not.Null);

                var crestSr = crestTf.GetComponent<SpriteRenderer>();
                Assert.That(crestSr.enabled, Is.False);
                Assert.That(crestSr.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(crestSr.sortingOrder, Is.EqualTo(10));
                Assert.That(crestTf.localPosition.y, Is.GreaterThan(0.5f));

                Assert.That(RpgLiveInteractableFloatingPromptAndNpcCrestOverhaul.AttachCrest(
                    mechGo.transform, RpgLiveInteractCrestStyle.MechanismGold), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(mechGo);
            }
        }

        [Test]
        public void EvaluateProximity_ShowsAndBobsWhenHeroApproaches_HidesWhenFar()
        {
            var mechGo = new GameObject("HarborLever", typeof(SpriteRenderer));
            try
            {
                mechGo.transform.position = new Vector3(10f, 4f, 0f);
                RpgLiveInteractableFloatingPromptAndNpcCrestOverhaul.AttachCrest(
                    mechGo.transform, RpgLiveInteractCrestStyle.MechanismGold);

                Transform crestTf = mechGo.transform.Find(RpgLiveInteractableFloatingPromptAndNpcCrestOverhaul.CrestObjectName);
                var bobber = crestTf.GetComponent<RpgLiveInteractCrestBobber>();

                // Far away: remains hidden
                bobber.EvaluateProximity(new Vector3(20f, 4f, 0f), 0.1f);
                Assert.That(bobber.IsVisible, Is.False);

                // Within proximity: becomes visible and bobs smoothly
                bobber.EvaluateProximity(new Vector3(11.5f, 4f, 0f), 0f);
                Assert.That(bobber.IsVisible, Is.True);
                float startY = crestTf.localPosition.y;

                bobber.EvaluateProximity(new Vector3(11.5f, 4f, 0f), 0.30f);
                Assert.That(Mathf.Abs(crestTf.localPosition.y - startY), Is.GreaterThan(0.02f));

                // Walking away hides it again
                bobber.EvaluateProximity(new Vector3(18f, 4f, 0f), 0.1f);
                Assert.That(bobber.IsVisible, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(mechGo);
            }
        }

        [Test]
        public void TrialCrestFollowsTheBellInsteadOfTheTrialRoot()
        {
            var root = new GameObject("TrialControllerOrigin");
            var bell = new GameObject("PhysicalBell", typeof(SpriteRenderer));
            try
            {
                bell.transform.SetParent(root.transform);
                bell.transform.localPosition = new Vector3(5f, 2f, 0f);
                var mechanism = root.AddComponent<TrialMechanismInteractable>();
                const System.Reflection.BindingFlags instanceFlags =
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var anchor = typeof(TrialMechanismInteractable).GetField("bell", instanceFlags);
                Assert.That(anchor, Is.Not.Null);
                var bind = typeof(RpgLiveInteractableFloatingPromptAndNpcCrestOverhaul).GetMethod(
                    "AttachBellCrest", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                Assert.That(bind, Is.Not.Null);
                Assert.That(bind.Invoke(null, new object[] { mechanism }), Is.False,
                    "A trial without its bell configured must not show a root prompt.");
                anchor.SetValue(mechanism, bell.transform);
                Assert.That(bind.Invoke(null, new object[] { mechanism }), Is.True);
                Assert.That(bind.Invoke(null, new object[] { mechanism }), Is.False);
                string crestName = RpgLiveInteractableFloatingPromptAndNpcCrestOverhaul.CrestObjectName;
                Assert.That(root.transform.Find(crestName), Is.Null);
                var crest = bell.transform.Find(crestName);
                Assert.That(crest, Is.Not.Null);
                Assert.That(crest.position.x, Is.EqualTo(5f));
                bell.transform.localPosition = new Vector3(-4f, 2f, 0f);
                Assert.That(crest.position.x, Is.EqualTo(-4f));
                var bobber = crest.GetComponent<RpgLiveInteractCrestBobber>();
                bobber.EvaluateProximity(bell.transform.position, 0f);
                Assert.That(bobber.IsVisible, Is.False,
                    "Without a configured player and interaction state, proximity alone is not enough.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AttachCrest_SupportsAllThreeCrestStyles()
        {
            foreach (RpgLiveInteractCrestStyle style in new[]
                     {
                         RpgLiveInteractCrestStyle.MechanismGold,
                         RpgLiveInteractCrestStyle.DialogueIvory,
                         RpgLiveInteractCrestStyle.WaypointAzure,
                     })
            {
                var go = new GameObject("StyleTest_" + style);
                try
                {
                    Assert.That(RpgLiveInteractableFloatingPromptAndNpcCrestOverhaul.AttachCrest(go.transform, style), Is.True);
                    var sr = go.transform.Find(RpgLiveInteractableFloatingPromptAndNpcCrestOverhaul.CrestObjectName).GetComponent<SpriteRenderer>();
                    Assert.That(sr.color.a, Is.GreaterThan(0.90f));
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            }
        }
    }
}
