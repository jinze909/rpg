using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    // PartyMovement2D battle-step geometry: arena bounds and occupied footprints.
    public sealed class PartyMovement2DTests
    {
        [Test]
        public void RotatedTriggerBoxAllowsEmptyCornerButBlocksItsRealBody()
        {
            // ORK's trigger-only actors are excluded from CircleCast, but
            // their visible rotated body must still occupy the true shape.
            // The old world AABB rejected the first unobstructed step.
            var root = new GameObject("EchoWell rotated box motor");
            var moving = new GameObject("moving rescuer");
            var blocker = new GameObject("rotated ORK box actor");
            try
            {
                var motor = root.AddComponent<PartyMovement2D>();
                moving.transform.position = new Vector2(-4f, -1f);
                blocker.transform.position = new Vector2(-3.3f, -0.6f);
                blocker.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
                var box = blocker.AddComponent<BoxCollider2D>();
                box.size = new Vector2(0.3f, 0.8f);
                box.isTrigger = true;
                Physics2D.SyncTransforms();
                var members = new[] { moving, blocker };
                Assert.That(motor.TryStepDestination(moving, Vector2.right,
                    members, null, 0.5f, out Vector2 clearStep), Is.True,
                    "An empty corner of the rotated box's world AABB must be walkable.");
                Assert.That(clearStep, Is.EqualTo(new Vector2(-3.5f, -1f)));

                blocker.transform.position = new Vector2(-3.65f, -1f);
                Physics2D.SyncTransforms();
                Assert.That(motor.TryStepDestination(moving, Vector2.right,
                    members, null, 0.5f, out _), Is.False,
                    "A step passing through the actual rotated box must remain blocked.");
            }
            finally
            {
                Object.DestroyImmediate(blocker);
                Object.DestroyImmediate(moving);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AuthoredArenaExtentsConstrainTheWholeCombatantFootprint()
        {
            // Future trial rooms can define different collision boundaries.
            var smaller = new Vector2(2f, 1f);
            Assert.That(PartyMovement2D.FitsBattleStepInArena(
                new Vector2(1.7f, 0f), 0.25f, smaller), Is.True);
            Assert.That(PartyMovement2D.FitsBattleStepInArena(
                new Vector2(1.8f, 0f), 0.25f, smaller), Is.False);
            Assert.That(PartyMovement2D.FitsBattleStepInArena(
                new Vector2(0f, -0.8f), 0.25f, smaller), Is.False);
            Assert.That(PartyMovement2D.FitsBattleStepInArena(
                Vector2.zero, 0.1f, new Vector2(-1f, 1f)), Is.False);
            Assert.That(PartyMovement2D.FitsBattleStepInArena(
                Vector2.zero, 0.1f, smaller), Is.True);
        }

        [Test]
        public void CorruptedBattleBoundsNeverAuthorizeAnOutOfArenaStep()
        {
            // Invalid scene serialization and motion math cannot enlarge
            // the ORK arena or consume a real actor's single movement step.
            var authoredBounds = new Vector2(6.7f, 2.85f);
            Assert.That(PartyMovement2D.FitsBattleStepInArena(
                new Vector2(1f, 0f), 0.3f, authoredBounds), Is.True);
            foreach (float bad in new[]
            {
                float.NaN, float.PositiveInfinity, float.NegativeInfinity
            })
            {
                Assert.That(PartyMovement2D.FitsBattleStepInArena(
                    Vector2.zero, bad, authoredBounds), Is.False);
                Assert.That(PartyMovement2D.FitsBattleStepInArena(
                    new Vector2(bad, 0f), 0.3f, authoredBounds), Is.False);
                Assert.That(PartyMovement2D.FitsBattleStepInArena(
                    new Vector2(0f, bad), 0.3f, authoredBounds), Is.False);
                Assert.That(PartyMovement2D.FitsBattleStepInArena(
                    Vector2.zero, 0.3f, new Vector2(bad, 2.85f)), Is.False);
                Assert.That(PartyMovement2D.FitsBattleStepInArena(
                    Vector2.zero, 0.3f, new Vector2(6.7f, bad)), Is.False);
            }

            Assert.That(PartyMovement2D.FitsBattleStepInArena(
                new Vector2(6.5f, 0f), 0.3f, authoredBounds), Is.False,
                "A valid arena must still reject the actor's overhanging footprint.");
        }

        [Test, Order(8)]
        public void BattleStepRespectsArenaBoundsAfterMovingAndRotatingTrial()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("moved rotated ORK battle arena");
            var actor = new GameObject("translated rescuer");
            try
            {
                root.transform.position = new Vector3(20f, -13f, 0f);
                root.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                var movement = root.AddComponent<PartyMovement2D>();
                actor.AddComponent<CircleCollider2D>().radius = 0.3f;
                var actors = new List<GameObject> { actor };
                // At 90 degrees world-up is the arena's local-east.
                actor.transform.position = root.transform.TransformPoint(
                    new Vector3(5.75f, 0f, 0f));
                Physics2D.SyncTransforms();
                Assert.That(movement.TryStepDestination(actor, Vector2.up,
                    actors, null, 0.5f, out Vector2 permitted), Is.True,
                    "A valid step may not be rejected by the old world-origin bounds.");
                Vector2 expected = root.transform.TransformPoint(new Vector3(6.25f, 0f, 0f));
                Assert.That(Vector2.Distance(permitted, expected),
                    Is.LessThan(0.0001f));

                actor.transform.position = root.transform.TransformPoint(
                    new Vector3(6.20f, 0f, 0f));
                Physics2D.SyncTransforms();
                Assert.That(movement.TryStepDestination(actor, Vector2.up,
                    actors, null, 0.5f, out _), Is.False,
                    "An ORK movement footprint must still remain inside the relocated arena.");
            }
            finally
            {
                Object.DestroyImmediate(actor);
                Object.DestroyImmediate(root);
            }
        }

        // A trigger-only ORK actor still occupies the wide physical space of
        // its box. A successful step preview must never pass through it even
        // though Physics2D.CircleCast intentionally ignores triggers.
        [Test, Order(9)]
        public void TriggerOnlyBoxActorBlocksTheFullBattleStepFootprint()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Isolated battle-step geometry");
            var actor = new GameObject("Active rescuer");
            var blocker = new GameObject("Trigger-only large actor");
            try
            {
                var movement = root.AddComponent<PartyMovement2D>();
                actor.AddComponent<CircleCollider2D>().radius = 0.3f;
                blocker.transform.position = new Vector3(1f, 0.7f, 0f);
                var trigger = blocker.AddComponent<BoxCollider2D>();
                trigger.size = new Vector2(1.2f, 1.2f);
                trigger.isTrigger = true;
                var actors = new List<GameObject> { actor, blocker };
                Physics2D.SyncTransforms();
                Assert.That(movement.TryStepDestination(actor, Vector2.right,
                    actors, null, 1f, out _), Is.False,
                    "The trigger box reaches into the rescuer's real movement lane.");

                blocker.transform.position = new Vector3(1f, 2f, 0f);
                Physics2D.SyncTransforms();
                Assert.That(movement.TryStepDestination(actor, Vector2.right,
                    actors, null, 1f, out Vector2 destination), Is.True,
                    "A distant box cannot reserve an unrelated movement lane.");
                Assert.That(destination, Is.EqualTo(Vector2.right));
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(actor);
                Object.DestroyImmediate(blocker);
            }
        }
    }
}
