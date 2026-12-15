using System.Collections;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Rpg.Tests.Editor
{
    // RpgPlayerVisualAnimation one-shot clips in unscaled time.
    public sealed class RpgPlayerVisualAnimationTests
    {
        [UnityTest]
        public IEnumerator LeaderActionAndHitFeedbackExpireDuringPausedOrkClock()
        {
            // Model ORK's scaled-time pause without invoking a fake action or
            // changing battle state. The real M4 Animator must still finish
            // its strictly visual one-shots in wall-clock time.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            var actor = new GameObject("EchoWell paused-time visual test");
            actor.AddComponent<SpriteRenderer>();
            var visual = actor.AddComponent<RpgPlayerVisualAnimation>();
            float originalTimeScale = Time.timeScale;
            try
            {
                visual.Initialize();
                Assert.That(visual.Controller, Is.Not.Null);
                Assert.That(visual.Controller.updateMode, Is.EqualTo(AnimatorUpdateMode.UnscaledTime));
                Time.timeScale = 0f;

                visual.PlayAction();
                Assert.That(visual.CurrentState, Is.EqualTo("Action"));
                yield return new WaitForSecondsRealtime(0.47f);
                visual.UpdateMotion(false);
                Assert.That(visual.CurrentState, Is.EqualTo("Idle"),
                    "Leader's action must not be trapped when ORK pauses scaled time.");

                visual.PlayHit();
                Assert.That(visual.CurrentState, Is.EqualTo("Hit"));
                yield return new WaitForSecondsRealtime(0.16f);
                // Two fast contact notifications are one on-screen reaction,
                // not permission to hold the first hit frame indefinitely.
                visual.PlayHit();
                Assert.That(visual.CurrentState, Is.EqualTo("Hit"));
                yield return new WaitForSecondsRealtime(0.24f);
                visual.UpdateMotion(false);
                Assert.That(visual.CurrentState, Is.EqualTo("Idle"),
                    "Repeated contact must not restart or extend an in-flight hit reaction.");
                visual.PlayHit();
                Assert.That(visual.CurrentState, Is.EqualTo("Hit"),
                    "A later, separate hit must still show new feedback.");
                yield return new WaitForSecondsRealtime(0.38f);
                visual.UpdateMotion(false);
                Assert.That(visual.CurrentState, Is.EqualTo("Idle"),
                    "A hit reaction must also expire without scaled-time progress.");
            }
            finally
            {
                Time.timeScale = originalTimeScale;
                Object.Destroy(actor);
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
