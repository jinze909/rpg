using System;
using System.Collections;
using System.Reflection;
using GamingIsLove.Makinom;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M02HarborVisitLifecycleTests
    {
        private GameObject root;
        private M02HarborVisit visit;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("M02HarborVisitLifecycleRoot");
        }

        [TearDown]
        public void TearDown()
        {
            visit?.Dispose();
            visit = null;
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
        }

        [Test]
        public void Constructor_UndefinedPriorChoice_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new M02HarborVisit(root.transform, (M01PensionChoice)999, () => { }));
        }

        [Test]
        public void ExternalParentTeardown_SetsIsDisposedImmediately_AndTickDisposesWithoutCallback()
        {
            int finished = 0;
            visit = new M02HarborVisit(root.transform,
                M01PensionChoice.RegisterLivingIdentity, () => finished++);
            Assert.That(visit.IsDisposed, Is.False);

            UnityEngine.Object.DestroyImmediate(root);
            root = null;

            Assert.That(visit.IsDisposed, Is.True);
            Assert.DoesNotThrow(() => visit.Tick(16f / 9f));
            Assert.That(finished, Is.Zero);
        }

        [Test]
        public void FailedFinalHandoffKeepsReviewPendingUntilSuccessfulRetry()
        {
            int attempts = 0;
            visit = new M02HarborVisit(root.transform,
                M01PensionChoice.LeaveWithoutDecision, () =>
                {
                    attempts++;
                    if (attempts == 1)
                        throw new InvalidOperationException("Simulated scene handoff failure");
                });

            var review = new M02MissingReturnReview(
                M01PensionChoice.LeaveWithoutDecision, M02BridgeEvidence.None, false);
            review.Begin();
            M02MissingReturnOutcome outcome = review.Leave();

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            FieldInfo pending = typeof(M02HarborVisit).GetField("reviewOutcome", flags);
            MethodInfo complete = typeof(M02HarborVisit).GetMethod("CompleteReview", flags);
            Assert.That(pending, Is.Not.Null);
            Assert.That(complete, Is.Not.Null);
            pending.SetValue(visit, outcome);

            TargetInvocationException error =
                Assert.Throws<TargetInvocationException>(() => complete.Invoke(visit, null));
            Assert.That(error.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(pending.GetValue(visit), Is.SameAs(outcome));
            Assert.That(attempts, Is.EqualTo(1));
            Assert.That(visit.IsDisposed, Is.False);

            Assert.DoesNotThrow(() => complete.Invoke(visit, null));
            Assert.That(attempts, Is.EqualTo(2));
            Assert.That(pending.GetValue(visit), Is.Null);
            Assert.DoesNotThrow(() => complete.Invoke(visit, null));
            Assert.That(attempts, Is.EqualTo(2), "A completed visit must not deliver twice.");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator RealHarborClueShowsOnlyAfterStoryFactsRecordIt()
        {
            yield return new EnterPlayMode();
            yield return SceneManager.LoadSceneAsync(SoundwellEntrance.BootstrapSceneName);
            float deadline = Time.realtimeSinceStartup + 45f;
            while ((!Maki.Initialized || Maki.Game?.Variables == null ||
                RpgItemPickupToastDirector.Instance == null) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(Maki.Game?.Variables, Is.Not.Null);
            var toast = RpgItemPickupToastDirector.Instance;
            Assert.That(toast, Is.Not.Null);
            string language = SoundwellUiLocalization.Language;
            var liveRoot = new GameObject("Live M02 clue proof");
            try
            {
                SoundwellUiLocalization.SetLanguage(SoundwellUiLocalization.Chinese);
                using var live = new M02HarborVisit(liveRoot.transform,
                    M01PensionChoice.LeaveWithoutDecision, () => { }, onLocation: true);
                live.Tick(16f / 9f);
                Assert.That(M02BridgeEvidenceFacts.TryRead(out var before), Is.True);
                Assert.That(before, Is.EqualTo(M02BridgeEvidence.None));
                Assert.That(toast.IsToastVisible, Is.False);
                GameObject.Find("M02 harbor leave").GetComponent<Button>().onClick.Invoke();
                live.Tick(16f / 9f);
                var clue = GameObject.Find("M02 evidence 0").GetComponent<Button>();
                Assert.That(clue.gameObject.activeInHierarchy, Is.True);
                clue.onClick.Invoke();
                Assert.That(M02BridgeEvidenceFacts.TryRead(out var after), Is.True);
                Assert.That(after, Is.EqualTo(M02BridgeEvidence.CleanCableCut));
                Assert.That(toast.IsToastVisible, Is.True);
                Assert.That(toast.ItemNameLabelText, Is.EqualTo("断缆切口"));
                Assert.That(toast.ToastRect.anchorMin, Is.EqualTo(new Vector2(0f, 1f)),
                    "The notice belongs above the scene, not above the bottom evidence controls.");
                toast.StepToast(0.2f, Screen.width);
                SoundwellSmokeHost.CaptureStoryCanvas(toast.ToastCanvas, "m02-real-recorded-clue-toast");
                toast.DismissToast();
                clue.onClick.Invoke();
                Assert.That(toast.IsToastVisible, Is.False, "Reading the same clue again must stay quiet.");
            }
            finally
            {
                SoundwellUiLocalization.SetLanguage(language);
                UnityEngine.Object.Destroy(liveRoot);
            }
            yield return new ExitPlayMode();
        }

        [Test]
        public void Dispose_IsIdempotent_AndIgnoresSubsequentTicks()
        {
            int finished = 0;
            visit = new M02HarborVisit(root.transform,
                M01PensionChoice.LeaveWithoutDecision, () => finished++);

            Assert.DoesNotThrow(() => visit.Dispose());
            Assert.DoesNotThrow(() => visit.Dispose());
            Assert.That(visit.IsDisposed, Is.True);
            Assert.DoesNotThrow(() => visit.Tick(16f / 9f));
            Assert.That(finished, Is.Zero);
        }
    }
}
