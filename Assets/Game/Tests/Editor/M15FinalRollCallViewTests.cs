using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M15FinalRollCallViewTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void AssertAndCaptureRollCallFooter(M15FinalRollCallView view, string capture)
        {
            var pager = view.Pager;
            Assert.That(pager.ReserveNextControlFooter, Is.True);
            pager.RevealPage();
            Assert.That(pager.HasMorePages, Is.True);
            Assert.That(pager.NextButton.gameObject.activeInHierarchy, Is.True);
            Canvas.ForceUpdateCanvases();

            var page = new Vector3[4];
            var next = new Vector3[4];
            var panel = new Vector3[4];
            var firstRow = new Vector3[4];
            var secondRow = new Vector3[4];
            Assert.That(pager.PageText.rectTransform.rect.height, Is.EqualTo(84f).Within(0.5f));
            pager.PageText.rectTransform.GetWorldCorners(page);
            ((RectTransform)pager.NextButton.transform).GetWorldCorners(next);
            view.Panel.GetWorldCorners(panel);
            ((RectTransform)view.AddReturnedAliveSteleButton.transform).GetWorldCorners(firstRow);
            ((RectTransform)view.LeaveBlankSteleButton.transform).GetWorldCorners(secondRow);
            Assert.That(page[0].y, Is.GreaterThan(next[1].y));
            Assert.That(next[0].y, Is.GreaterThan(firstRow[1].y));
            Assert.That(firstRow[0].y, Is.GreaterThan(secondRow[1].y));
            Assert.That(secondRow[0].y, Is.GreaterThan(panel[0].y));
            EchoWellSmokeHost.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture);
        }

        [Test]
        public void FullRollCallFlowCarvesConsentedNamesAndSettlesPensionOnce()
        {
            var root = new GameObject("M15 view public carve");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string previousLanguage = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M15FinalRollCallSession(
                    bridgeTruthSealed: false, consentedVerifiedNamesCount: 4);
                int saves = 0;
                view = new M15FinalRollCallView(root.transform, session, (reader, identity, stele) =>
                {
                    saves++;
                    Assert.That(session.TryCompleteRollCall(reader, identity, stele, read, write), Is.True);
                });

                Assert.That(view.Body.text, Does.Contain("七十二"));
                view.HanQiaoReaderButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectIdentityResponse));

                view.PublicTrueNameButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectSteleInscription));
                Assert.That(view.CarveNamesSteleButton.interactable, Is.True);
                AssertAndCaptureRollCallFooter(view, "m15-stele-footer-zh");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                AssertAndCaptureRollCallFooter(view, "m15-stele-footer-en");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                view.CarveNamesSteleButton.onClick.Invoke();
                view.CarveNamesSteleButton.onClick.Invoke();
                Assert.That(saves, Is.EqualTo(1));
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.Completed));
                Assert.That(M15FinalRollCallFacts.TryRead(read, out M15FinalRollCallRecord? saved), Is.True);
                Assert.That(saved.Value.Reader, Is.EqualTo(M15RollCallReader.HanQiao));
                Assert.That(saved.Value.PensionClosure, Is.EqualTo(M15PensionClosure.StoppedAndReconciled));
                Assert.That(saved.Value.SteleInscription, Is.EqualTo(M15SteleInscription.CarveConsentedVerifiedNames));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SealedTruthWithZeroConsentedNamesDisablesCarvingAndAllowsPrivateResponse()
        {
            var root = new GameObject("M15 view sealed private");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M15FinalRollCallView view = null;
            try
            {
                var session = new M15FinalRollCallSession(
                    bridgeTruthSealed: true, consentedVerifiedNamesCount: 0, xiaoqiCustomName: "陈安");
                view = new M15FinalRollCallView(root.transform, session, (reader, identity, stele) =>
                {
                    Assert.That(session.TryCompleteRollCall(reader, identity, stele, read, write), Is.True);
                });

                view.AuntJiangReaderButton.onClick.Invoke();
                view.PublicTrueNameButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectSteleInscription));
                Assert.That(read(M15FinalRollCallFacts.ConfirmedKey), Is.Zero);
                string language = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    // The public answer is shown in the square, but nothing is saved yet.
                    Assert.That(view.Body.text, Does.Contain("front of everyone"));
                    view.PreviousStepButton.onClick.Invoke();
                    Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectIdentityResponse));
                    view.PrivateCustodianButton.onClick.Invoke();
                    Assert.That(view.Body.text, Does.Contain("answer privately afterward"));
                    view.Pager.FinishAll();
                    EchoWellSmokeHost.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m15-review-identity-before-inscription");
                }
                finally { RpgUiLocalization.SetLanguage(language); }
                Assert.That(view.CarveNamesSteleButton.interactable, Is.False);
                Assert.That(view.AddReturnedAliveSteleButton.interactable, Is.True);

                view.AddReturnedAliveSteleButton.onClick.Invoke();
                Assert.That(M15FinalRollCallFacts.TryRead(read, out M15FinalRollCallRecord? saved), Is.True);
                Assert.That(saved.Value.IdentityResponse, Is.EqualTo(M15FinalIdentityResponse.PrivateCustodianResponse));
                Assert.That(saved.Value.PensionClosure, Is.EqualTo(M15PensionClosure.UnchangedOrPrivate));
                Assert.That(saved.Value.XiaoqiCalledByNumberSeventyTwo, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedSteleSaveRetainsInscriptionButtonsForCleanRetry()
        {
            var root = new GameObject("M15 view retry");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M15FinalRollCallView view = null;
            try
            {
                var session = new M15FinalRollCallSession(false, 2);
                int attempts = 0;
                view = new M15FinalRollCallView(root.transform, session, (reader, identity, stele) =>
                {
                    attempts++;
                    if (attempts == 1)
                        throw new InvalidOperationException("Interrupted M15 write");
                    Assert.That(session.TryCompleteRollCall(reader, identity, stele, read, write), Is.True);
                });

                view.ProtagonistReaderButton.onClick.Invoke();
                view.PublicTrueNameButton.onClick.Invoke();

                Assert.Throws<InvalidOperationException>(() => view.KeepOriginalSteleButton.onClick.Invoke());
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectSteleInscription));
                Assert.That(view.KeepOriginalSteleButton.interactable, Is.True);

                view.KeepOriginalSteleButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.Completed));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LocaleSwitchAspectScalingAndDisposalGuardsWorkCleanly()
        {
            var root = new GameObject("M15 view locale");
            string previousLanguage = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new M15FinalRollCallSession(false, 1);
                view = new M15FinalRollCallView(root.transform, session, (_, __, ___) => { });
                Assert.That(view.Heading.text, Does.Contain("FINAL ROLL CALL"));
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Heading.text, Does.Contain("最后一次点名"));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));

                var btn = view.ProtagonistReaderButton;
                view.Dispose();
                btn.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectReader));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
