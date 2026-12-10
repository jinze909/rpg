using System.Collections;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Rpg.Tests.Editor
{
    // PartyFormationFollower history, rotated formation offsets and the
    // presentation-only companion poses shown for accepted ORK actions.
    public sealed class PartyFormationFollowerTests
    {
        [Test]
        public void FormationTrajectoryRingKeepsLatestSamplesWithoutShiftingOldest()
        {
            var root = new GameObject("EchoWell ring sampling regression");
            var leader = new GameObject("trajectory leader");
            var settings = ScriptableObject.CreateInstance<RpgPartyMovementConfig>();
            try
            {
                leader.transform.SetParent(root.transform);
                var follower = root.AddComponent<PartyFormationFollower>();
                follower.Configure(leader.transform, root.transform, settings);
                var record = typeof(PartyFormationFollower).GetMethod("RecordLeader",
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic);
                var count = typeof(PartyFormationFollower).GetField("historyCount",
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic);
                var first = typeof(PartyFormationFollower).GetMethod("HistoryAt",
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic);
                Assert.That(record, Is.Not.Null);
                Assert.That(count, Is.Not.Null);
                Assert.That(first, Is.Not.Null);
                for (int i = 1; i <= 80; i++)
                {
                    leader.transform.position = new Vector3(i * 0.05f, 0f, 0f);
                    record.Invoke(follower, null);
                }
                Assert.That((int)count.GetValue(follower), Is.EqualTo(32));
                var oldest = first.Invoke(follower, new object[] { 0 });
                var position = (Vector3)oldest.GetType().GetField("Position").GetValue(oldest);
                Assert.That(position.x, Is.EqualTo(49f * 0.05f).Within(0.001f),
                    "The ring must preserve the most recent 32 actual leader samples.");
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(settings);
            }
        }

        [UnityTest]
        public IEnumerator RotatedTrialFollowersKeepLocalOffsetsAtSpawnAndCheckpoint()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);

            GameObject root = null;
            try
            {
                root = new GameObject("rotated EchoWell formation root");
                root.transform.position = new Vector3(11f, -6f, 0f);
                root.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                var leader = new GameObject("real formation leader");
                leader.transform.SetParent(root.transform, false);
                leader.transform.localPosition = new Vector3(-2f, 0f, 0f);
                var body = leader.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Kinematic;
                body.position = leader.transform.position;

                var config = RpgPartyMovementConfig.Load();
                var formation = root.AddComponent<PartyFormationFollower>();
                formation.Configure(leader.transform, root.transform, config);
                var second = formation.CreateFollower(1, "rotated second rescuer",
                    config.SecondFollowerOffset, Color.white);
                var third = formation.CreateFollower(2, "rotated third rescuer",
                    config.ThirdFollowerOffset, Color.white);
                foreach (var entry in new[] {
                    (actor: second, offset: config.SecondFollowerOffset),
                    (actor: third, offset: config.ThirdFollowerOffset) })
                {
                    Vector3 expected = leader.transform.position +
                        root.transform.TransformVector(entry.offset);
                    Assert.That(Vector3.Distance(entry.actor.transform.position, expected),
                        Is.LessThan(0.001f),
                        "A follower must spawn beside the real leader in trial-local formation.");
                }

                second.SetActive(true);
                third.SetActive(true);
                formation.SetFrameworkReady();
                Vector2 checkpoint = root.transform.TransformPoint(new Vector2(1f, -0.5f));
                body.position = checkpoint;
                formation.RegroupAfterCheckpoint(checkpoint);
                formation.RenderFollowers(false, false, false);
                foreach (var entry in new[] {
                    (actor: second, offset: config.SecondFollowerOffset),
                    (actor: third, offset: config.ThirdFollowerOffset) })
                {
                    Vector3 expected = (Vector3)checkpoint +
                        root.transform.TransformVector(entry.offset);
                    Assert.That(Vector3.Distance(entry.actor.transform.position, expected),
                        Is.LessThan(0.001f),
                        "Checkpoint regroup and the next follower render must use the rotated formation.");
                }
            }
            finally
            {
                if (root != null)
                    Object.Destroy(root);
            }
            yield return null;
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator MostRecentAcceptedCompanionPoseCannotReplayEarlierAction()
        {
            // ORK may hand the next rescuer a turn before a previous visual
            // one-shot expires. The visible sprite must follow the latest
            // accepted command, not replay stale Attack/Guard/Step art.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            var root = new GameObject("EchoWell companion latest-action regression");
            var leader = new GameObject("formation leader");
            leader.transform.SetParent(root.transform, false);
            var formation = root.AddComponent<PartyFormationFollower>();
            try
            {
                formation.Configure(leader.transform, root.transform,
                    RpgPartyMovementConfig.Load());
                var second = formation.CreateFollower(1, "rescuer 2",
                    new Vector2(-1f, 0f), Color.white);
                var third = formation.CreateFollower(2, "rescuer 3",
                    new Vector2(-2f, 0f), Color.white);
                second.SetActive(true);
                third.SetActive(true);
                formation.SetFrameworkReady();

                // A rigidbody target can be moved before its Transform has
                // rendered the next physics step. The currently accepted
                // ORK action must face the REAL target on either side.
                var physicalThreat = new GameObject("ORK physics-first facing target");
                physicalThreat.transform.SetParent(root.transform, false);
                var threatBody = physicalThreat.AddComponent<Rigidbody2D>();
                threatBody.bodyType = RigidbodyType2D.Kinematic;
                threatBody.gravityScale = 0f;
                foreach (int index in new[] { 1, 2 })
                {
                    var actor = index == 1 ? second : third;
                    var visual = actor.GetComponent<SpriteRenderer>();
                    var art = RpgPixelArtManifest.LoadDefault();
                    Sprite attack = index == 1 ? art.RescueRiggerSideIdle : art.S00PlayerSlash;
                    Sprite guard = index == 1 ? art.RescueRiggerSideBrace : art.S00PlayerHold;
                    Sprite walking = index == 1 ? art.RescueRiggerWalk1 : art.FerryGuideSideWalk1;
                    formation.ShowAttackPose(index, null);
                    formation.RenderFollowers(true, false, false);
                    Assert.That(visual.sprite, Is.SameAs(attack));

                    formation.ShowGuardPose(index, null, true);
                    formation.RenderFollowers(true, false, false);
                    Assert.That(visual.sprite, Is.SameAs(guard),
                        "Fresh ORK Guard must not be overwritten by a prior Attack window.");

                    formation.ShowStepPose(index, Vector2.left);
                    formation.RenderFollowers(true, false, false);
                    Assert.That(visual.sprite, Is.SameAs(walking),
                        "Fresh ORK Step must not replay the old timed Guard.");

                    formation.ShowAttackPose(index, null);
                    formation.RenderFollowers(true, false, false);
                    Assert.That(visual.sprite, Is.SameAs(attack),
                        "Fresh ORK Attack must replace Step without moving the scene actor.");

                    foreach (bool threatOnRight in new[] { true, false })
                    {
                        float physicsX = threatOnRight ? 8f : -8f;
                        physicalThreat.transform.position = new Vector3(-physicsX, 0f, 0f);
                        threatBody.position = new Vector2(physicsX, 0f);
                        formation.ShowAttackPose(index, physicalThreat.transform);
                        Assert.That(visual.flipX, Is.EqualTo(!threatOnRight),
                            "Attack pose must face the Rigidbody2D target even before its Transform catches up.");
                        formation.ShowGuardPose(index, physicalThreat.transform, true);
                        Assert.That(visual.flipX, Is.EqualTo(!threatOnRight),
                            "The authored guard pose must face the actual physical threat.");
                    }
                }

                // A companion should react to an actual lower ORK HP reading,
                // but never to the first snapshot or repeated unchanged HP.
                // These presentation-only inputs cannot mutate combat state.
                var secondVisual = second.GetComponent<SpriteRenderer>();
                var thirdVisual = third.GetComponent<SpriteRenderer>();
                Color secondTint = secondVisual.color;
                Color thirdTint = thirdVisual.color;
                formation.RefreshCompanionHealth(1, 5f, true);
                formation.RefreshCompanionHealth(2, 5f, true);
                formation.RenderFollowers(true, false, false);
                Assert.That(secondVisual.color, Is.EqualTo(secondTint));
                Assert.That(thirdVisual.color, Is.EqualTo(thirdTint));
                formation.RefreshCompanionHealth(1, 5f, true);
                formation.RefreshCompanionHealth(2, 5f, true);
                formation.RenderFollowers(true, false, false);
                Assert.That(secondVisual.color, Is.EqualTo(secondTint),
                    "An unchanged ORK HP value cannot manufacture a hit flash.");
                Assert.That(thirdVisual.color, Is.EqualTo(thirdTint));
                formation.RefreshCompanionHealth(1, 4f, true);
                formation.RefreshCompanionHealth(2, 4f, true);
                formation.RenderFollowers(true, false, false);
                Assert.That(secondVisual.color, Is.Not.EqualTo(secondTint));
                Assert.That(thirdVisual.color, Is.Not.EqualTo(thirdTint));
                yield return new WaitForSecondsRealtime(0.38f);
                formation.RenderFollowers(true, false, false);
                Assert.That(secondVisual.color, Is.EqualTo(secondTint),
                    "The damage cue must expire independently of ORK turn timing.");
                Assert.That(thirdVisual.color, Is.EqualTo(thirdTint));
                formation.RefreshCompanionHealth(1, 3f, true);
                formation.RefreshCompanionHealth(2, 3f, true);
                formation.RenderFollowers(true, false, false);
                Assert.That(secondVisual.color, Is.Not.EqualTo(secondTint));
                Assert.That(thirdVisual.color, Is.Not.EqualTo(thirdTint));
                formation.ResetPoses();
                formation.RenderFollowers(false, false, false);
                Assert.That(secondVisual.color, Is.EqualTo(secondTint),
                    "Retreat or replay must clear the previous fight's hit cue.");
                Assert.That(thirdVisual.color, Is.EqualTo(thirdTint));
            }
            finally
            {
                Object.Destroy(root);
            }
            yield return null;
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator FollowerExplorationFreezesButBattleCueExpiresDuringPausedOrkClock()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            var root = new GameObject("paused EchoWell formation");
            var leader = new GameObject("paused formation leader");
            var config = RpgPartyMovementConfig.Load();
            float oldScale = Time.timeScale;
            try
            {
                leader.transform.SetParent(root.transform, false);
                var formation = root.AddComponent<PartyFormationFollower>();
                formation.Configure(leader.transform, root.transform, config);
                GameObject actor = formation.CreateFollower(1, "paused rescuer",
                    config.SecondFollowerOffset, Color.white);
                actor.SetActive(true);
                formation.SetFrameworkReady();
                var renderer = actor.GetComponent<SpriteRenderer>();
                Sprite idle = renderer.sprite;
                Vector3 before = actor.transform.position;
                Time.timeScale = 0f;
                leader.transform.position += Vector3.right;
                formation.RenderFollowers(false, false, false);
                Assert.That(Vector3.Distance(actor.transform.position, before),
                    Is.LessThan(0.00001f),
                    "Exploration followers must not slide while Time.timeScale is zero.");
                formation.ShowAttackPose(1, null);
                formation.RenderFollowers(true, false, false);
                Assert.That(renderer.sprite, Is.Not.SameAs(idle),
                    "The real ORK attack still shows a short visible pose.");
                yield return new WaitForSecondsRealtime(0.45f);
                formation.RenderFollowers(true, false, false);
                Assert.That(renderer.sprite, Is.SameAs(idle),
                    "The ORK battle pause must not leave a rescuer stuck attacking.");
            }
            finally
            {
                Time.timeScale = oldScale;
                Object.Destroy(root);
            }
            yield return new ExitPlayMode();
        }

        [UnityTearDown]
        public IEnumerator RestoreEditMode()
        {
            if (Application.isPlaying)
                yield return new ExitPlayMode();
        }
    }
}
