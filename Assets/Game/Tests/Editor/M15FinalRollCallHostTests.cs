using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M15FinalRollCallHostTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        [Test]
        public void HostCannotOpenBeforeCeremonyReadyWithNegativeCountOrNonZeroConfirmedKey()
        {
            var root = new GameObject("M15 host prerequisites");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool ready = false;
            int consented = 3;
            M15FinalRollCallHost host = null;
            try
            {
                host = new M15FinalRollCallHost(
                    root.transform, () => ready, () => false, () => consented, null, read, write);
                Assert.That(host.TryOpen(), Is.False);

                ready = true;
                consented = -1;
                Assert.That(host.TryOpen(), Is.False);

                consented = 3;
                values[M15FinalRollCallFacts.ConfirmedKey] = 2;
                Assert.That(host.TryOpen(), Is.False);

                values[M15FinalRollCallFacts.ConfirmedKey] = 0;
                Assert.That(host.TryOpen(), Is.True);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);
                Assert.That(host.IsCompleted, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PublicRollCallFlowCarvesConsentedNamesPersistsOnceAndBlocksReopen()
        {
            var root = new GameObject("M15 host public carve");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M15FinalRollCallHost host = null;
            M15FinalRollCallHost duplicate = null;
            try
            {
                host = new M15FinalRollCallHost(
                    root.transform, () => true, () => false, () => 4, () => null, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.HanQiaoReaderButton.onClick.Invoke();
                view.PublicTrueNameButton.onClick.Invoke();
                view.CarveNamesSteleButton.onClick.Invoke();

                Assert.That(host.IsCompleted, Is.True);
                Assert.That(host.ActiveView, Is.SameAs(view));
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.Completed));
                view.Pager.FinishAll();
                view.CloseEndingButton.onClick.Invoke();
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(M15FinalRollCallFacts.TryRead(
                    read, out M15FinalRollCallRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Reader, Is.EqualTo(M15RollCallReader.HanQiao));
                Assert.That(saved.Value.PensionClosure, Is.EqualTo(M15PensionClosure.StoppedAndReconciled));
                Assert.That(saved.Value.SteleInscription, Is.EqualTo(M15SteleInscription.CarveConsentedVerifiedNames));
                Assert.That(saved.Value.XiaoqiCalledByNumberSeventyTwo, Is.True);

                duplicate = new M15FinalRollCallHost(
                    root.transform, () => true, () => false, () => 4, null, read, write);
                Assert.That(duplicate.TryOpen(), Is.False);
            }
            finally
            {
                duplicate?.Dispose();
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinalSteleChoiceKeepsEndingOpenUntilContinue()
        {
            var root = new GameObject("M15 host ending page");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string previousLanguage = RpgUiLocalization.Language;
            M15FinalRollCallHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                host = new M15FinalRollCallHost(
                    root.transform, () => true, () => false, () => 3, () => null, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.ProtagonistReaderButton.onClick.Invoke();
                view.PrivateCustodianButton.onClick.Invoke();
                view.AddReturnedAliveSteleButton.onClick.Invoke();

                // Saved at the moment of choice, but the view stays on the result.
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(read(M15FinalRollCallFacts.ConfirmedKey), Is.Not.Zero);
                Assert.That(host.ActiveView, Is.SameAs(view));
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.Completed));
                Assert.That(view.AddReturnedAliveSteleButton.gameObject.activeSelf, Is.False);
                Assert.That(view.LeaveBlankSteleButton.gameObject.activeSelf, Is.False);
                Assert.That(view.PreviousStepButton.gameObject.activeSelf, Is.False);

                view.Pager.FinishAll();
                Assert.That(view.Body.text, Does.Contain("They came back alive"));
                Assert.That(view.Body.text, Does.Contain("not one is crossed off"));
                Assert.That(view.CloseEndingButton.gameObject.activeSelf, Is.True);
                Assert.That(view.CloseEndingButton.interactable, Is.True);
                Assert.That(view.CloseEndingButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Is.EqualTo("Continue"));
                EchoWellSmokeHost.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m15-ending-returned-alive-en");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.Pager.FinishAll();
                Assert.That(view.Body.text, Does.Contain("他们活着回来了"));
                Assert.That(view.CloseEndingButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Is.EqualTo("继续"));
                EchoWellSmokeHost.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), "m15-ending-returned-alive-zh");

                // A completed ceremony cannot reopen over the ending page.
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(host.ActiveView, Is.SameAs(view));

                view.CloseEndingButton.onClick.Invoke();
                Assert.That(view.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.TryOpen(), Is.False);
                Assert.That(M15FinalRollCallFacts.TryRead(
                    read, out M15FinalRollCallRecord? saved), Is.True);
                Assert.That(saved.Value.SteleInscription, Is.EqualTo(M15SteleInscription.AddReturnedAliveLine));
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LateConsentTruthOrNameChangesBlockStaleSteleUntilRestored()
        {
            var root = new GameObject("M15 changing ceremony evidence");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            bool sealedTruth = false;
            int consented = 2;
            string name = " 小七 ";
            M15FinalRollCallHost host = null;
            try
            {
                host = new M15FinalRollCallHost(
                    root.transform, () => true, () => sealedTruth,
                    () => consented, () => name, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.ProtagonistReaderButton.onClick.Invoke();
                view.PublicTrueNameButton.onClick.Invoke();

                // Previously verified consent is withdrawn before carving.
                consented = 0;
                view.CarveNamesSteleButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.False);
                Assert.That(host.ActiveView, Is.SameAs(view));
                Assert.That(read(M15FinalRollCallFacts.ConfirmedKey), Is.Zero);

                // Even restored consent is not enough if the live sealed
                // bridge-truth decision changed after this dialog opened.
                consented = 2;
                sealedTruth = true;
                view.CarveNamesSteleButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.False);

                sealedTruth = false;
                name = "另一个名字";
                view.CarveNamesSteleButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.False);
                Assert.That(read(M15FinalRollCallFacts.ConfirmedKey), Is.Zero);

                // Whitespace normalization matches the name seen at entry.
                name = "小七";
                view.CarveNamesSteleButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(host.ActiveView, Is.SameAs(view));
                view.Pager.FinishAll();
                view.CloseEndingButton.onClick.Invoke();
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(M15FinalRollCallFacts.TryRead(
                    read, out M15FinalRollCallRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.ConsentedVerifiedNamesCount, Is.EqualTo(2));
                Assert.That(saved.Value.XiaoqiCalledByNumberSeventyTwo, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CompetingSavedRollCallWithSameButtonsCannotAcknowledgeDifferentRoster()
        {
            var root = new GameObject("M15 competing saved ceremony");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            int writes = 0;
            Action<string, int> write = (key, value) =>
            {
                writes++;
                values[key] = value;
            };
            M15FinalRollCallHost host = null;
            try
            {
                host = new M15FinalRollCallHost(
                    root.transform, () => true, () => false,
                    () => 2, () => null, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.HanQiaoReaderButton.onClick.Invoke();
                view.PublicTrueNameButton.onClick.Invoke();

                // Another ceremony completed identical UI choices but with
                // different consent and Xiaoqi name facts. An old dialog
                // must neither overwrite nor falsely acknowledge that save.
                Assert.That(M15FinalRollCallFacts.TryRecord(
                    new M15FinalRollCallRecord(
                        M15RollCallReader.HanQiao,
                        M15FinalIdentityResponse.PublicTrueName,
                        M15PensionClosure.StoppedAndReconciled,
                        M15SteleInscription.KeepOriginal,
                        1,
                        false), read, write), Is.True);
                int beforeRetry = writes;

                view.KeepOriginalSteleButton.onClick.Invoke();
                Assert.That(writes, Is.EqualTo(beforeRetry));
                Assert.That(host.Session.IsCompleted, Is.False);
                Assert.That(host.ActiveView, Is.SameAs(view));
                Assert.That(M15FinalRollCallFacts.TryRead(
                    read, out M15FinalRollCallRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.ConsentedVerifiedNamesCount, Is.EqualTo(1));
                Assert.That(saved.Value.XiaoqiCalledByNumberSeventyTwo, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedWriteAndCommitThenThrowRecoverWithoutDuplicateWrites()
        {
            var root = new GameObject("M15 host retry");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            int preCommitFails = 0;
            int confirmCommits = 0;
            Action<string, int> unstable = (k, v) =>
            {
                if (k == M15FinalRollCallFacts.SteleInscriptionKey && preCommitFails++ == 0)
                    throw new InvalidOperationException("Interrupted before confirm");
                values[k] = v;
                if (k == M15FinalRollCallFacts.ConfirmedKey && v == 1 && ++confirmCommits == 1)
                    throw new InvalidOperationException("Lost ack after confirm");
            };
            M15FinalRollCallHost host = null;
            try
            {
                host = new M15FinalRollCallHost(
                    root.transform, () => true, () => true, () => 0, () => "陈安", read, unstable);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.AuntJiangReaderButton.onClick.Invoke();
                view.PrivateCustodianButton.onClick.Invoke();
                Assert.That(view.CarveNamesSteleButton.interactable, Is.False);

                Assert.Throws<InvalidOperationException>(() =>
                    view.AddReturnedAliveSteleButton.onClick.Invoke());
                Assert.That(host.IsCompleted, Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);

                Assert.Throws<InvalidOperationException>(() =>
                    view.AddReturnedAliveSteleButton.onClick.Invoke());
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(confirmCommits, Is.EqualTo(1));

                // The retry acknowledges the saved record without writing and
                // still brings the player to the ending page.
                view.AddReturnedAliveSteleButton.onClick.Invoke();
                Assert.That(confirmCommits, Is.EqualTo(1));
                Assert.That(host.Session.IsCompleted, Is.True);
                Assert.That(host.ActiveView, Is.SameAs(view));
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.Completed));
                view.Pager.FinishAll();
                view.CloseEndingButton.onClick.Invoke();
                Assert.That(confirmCommits, Is.EqualTo(1));
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ConsentWithdrawnDuringPayloadWritePreventsConfirmationUntilRestored()
        {
            var root = new GameObject("M15 consent withdrawn during settlement");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            int consented = 2;
            int confirmationWrites = 0;
            bool withdraw = true;
            M15FinalRollCallHost host = null;
            try
            {
                host = new M15FinalRollCallHost(
                    root.transform, () => true, () => false, () => consented, null,
                    read, (key, value) =>
                    {
                        values[key] = value;
                        if (key == M15FinalRollCallFacts.SteleInscriptionKey && withdraw)
                        {
                            withdraw = false;
                            consented = 0;
                        }
                        if (key == M15FinalRollCallFacts.ConfirmedKey)
                            confirmationWrites++;
                    });
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.HanQiaoReaderButton.onClick.Invoke();
                view.PublicTrueNameButton.onClick.Invoke();
                view.CarveNamesSteleButton.onClick.Invoke();

                Assert.That(withdraw, Is.False);
                Assert.That(confirmationWrites, Is.Zero);
                Assert.That(read(M15FinalRollCallFacts.ConfirmedKey), Is.Zero);
                Assert.That(host.IsCompleted, Is.False);
                Assert.That(host.Session.IsCompleted, Is.False);
                Assert.That(host.ActiveView, Is.SameAs(view));
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectSteleInscription));

                consented = 2;
                view.CarveNamesSteleButton.onClick.Invoke();
                Assert.That(confirmationWrites, Is.EqualTo(1));
                Assert.That(host.Session.IsCompleted, Is.True);
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.Completed));
                Assert.That(M15FinalRollCallFacts.TryRead(read, out var saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.SteleInscription, Is.EqualTo(M15SteleInscription.CarveConsentedVerifiedNames));
                Assert.That(saved.Value.ConsentedVerifiedNamesCount, Is.EqualTo(2));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CeremonyWithdrawalAtCommitTimeBlocksWriteUntilReadyAgain()
        {
            var root = new GameObject("M15 host readiness");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            bool ready = true;
            M15FinalRollCallHost host = null;
            try
            {
                host = new M15FinalRollCallHost(
                    root.transform, () => ready, () => false, () => 2, null, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.ProtagonistReaderButton.onClick.Invoke();
                view.PublicTrueNameButton.onClick.Invoke();

                ready = false;
                view.KeepOriginalSteleButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.False);
                Assert.That(host.ActiveView, Is.Not.Null);

                ready = true;
                view.KeepOriginalSteleButton.onClick.Invoke();
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(host.ActiveView, Is.SameAs(view));
                view.Pager.FinishAll();
                view.CloseEndingButton.onClick.Invoke();
                Assert.That(host.ActiveView, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DisposalCleansUpViewAndIgnoresStaleSteleButtonClicks()
        {
            var root = new GameObject("M15 host dispose");
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M15FinalRollCallHost host = null;
            try
            {
                host = new M15FinalRollCallHost(
                    root.transform, () => true, () => false, () => 1, null, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.ProtagonistReaderButton.onClick.Invoke();
                view.PrivateCustodianButton.onClick.Invoke();
                var leaveBlankBtn = view.LeaveBlankSteleButton;

                host.Dispose();
                leaveBlankBtn.onClick.Invoke();
                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(host.IsCompleted, Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
