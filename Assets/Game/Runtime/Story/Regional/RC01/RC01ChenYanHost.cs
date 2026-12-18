using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-callable RC-01 ("砚叔的两个家") host. Enforces M08 case-1
    /// availability, live ferry presence, monotonic M05 arrival identity, and
    /// clean ConfirmedKey before opening RC01ChenYanView.
    /// </summary>
    public sealed class RC01ChenYanHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<bool> atWhiteReedFerry;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private RC01ChenYanSession session;
        private RC01ChenYanView activeView;
        private int? openedArrivalSequence;
        private bool disposed;
        private bool settling;
        private bool opening;

        public RC01ChenYanSession Session => session;
        public RC01ChenYanView ActiveView =>
            (activeView != null && !activeView.IsDisposed) ? activeView : null;
        public bool IsDisposed => disposed;
        public bool IsResolved =>
            RC01ChenYanFacts.TryRead(getInt, out RC01ChenYanRecord? saved) &&
            saved.HasValue;

        public RC01ChenYanHost(
            Transform parent,
            Func<bool> atWhiteReedFerry,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            this.atWhiteReedFerry = atWhiteReedFerry ??
                throw new ArgumentNullException(nameof(atWhiteReedFerry));
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
        }

        public bool TryOpen()
        {
            if (opening || settling || disposed || parent == null)
                return false;

            opening = true;
            try
            {
                if (activeView != null && activeView.IsDisposed)
                {
                    activeView.Dispose();
                    activeView = null;
                    openedArrivalSequence = null;
                }

                bool CanPublish() => !disposed && parent != null && activeView == null;
                if (!CanPublish() || !atWhiteReedFerry() || !CanPublish())
                    return false;

                int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);

                // The opening reservation prevents nested publication; each
                // external read must still belong to this ferry and voyage.
                void RequireOpening()
                {
                    if (!CanPublish() || !atWhiteReedFerry() || !CanPublish() ||
                        getInt(M05LandingFacts.ArrivalSequenceKey) != arrival ||
                        !CanPublish() || !atWhiteReedFerry() || !CanPublish())
                        throw new AbandonedRosterException();
                }

                int ReadWhileOpening(string key)
                {
                    RequireOpening();
                    int value = getInt(key);
                    RequireOpening();
                    return value;
                }

                if (ReadWhileOpening(RC01ChenYanFacts.ConfirmedKey) != 0 ||
                    ReadWhileOpening(RC01ChenYanFacts.PendingSignatureKey) != 0 ||
                    ReadWhileOpening(RC01ChenYanFacts.ApprovalSignatureKey) != 0 ||
                    ReadWhileOpening(RC01ChenYanFacts.CluesMaskKey) != 0 ||
                    ReadWhileOpening(RC01ChenYanFacts.TalkOrderKey) != 0 ||
                    ReadWhileOpening(RC01ChenYanFacts.OutcomeKey) != 0 ||
                    ReadWhileOpening(RC01ChenYanFacts.LinSuNoteKey) != 0 ||
                    !RC01ChenYanSession.TryCreateFromSavedFacts(
                        ReadWhileOpening, out RC01ChenYanSession created))
                    return false;

                RequireOpening();
                var view = new RC01ChenYanView(parent, created,
                    HandleOutcomeSubmitted, HandleDeferred,
                    ReadRegistrationPrompt,
                    RecordSelectedHouseholdConsent,
                    RecordSelectedAuthorityApproval);
                try
                {
                    RequireOpening();
                }
                catch
                {
                    view.Dispose();
                    throw;
                }

                session = created;
                openedArrivalSequence = arrival;
                activeView = view;
                // Re-read after publication: resumed approvals use callbacks
                // guarded by this live view and its original ferry arrival.
                view.Refresh();
                return !view.IsDisposed;
            }
            catch (AbandonedRosterException)
            {
                return false;
            }
            finally
            {
                opening = false;
            }
        }

        /// <summary>
        /// Records one household's answer only while this exact ferry visit
        /// and its original M05 arrival are still active.
        /// </summary>
        public bool TryRecordHouseholdConsent(
            RC01Household household, RC01ChenYanOutcome outcome, bool agrees)
        {
            return TryApplyCurrentRegistration((currentSession, read, write) =>
                currentSession.TryRecordHouseholdConsent(
                    household, outcome, agrees, read, write));
        }

        /// <summary>
        /// Records the named official's approval through the same encounter
        /// and arrival guard as the household answers.
        /// </summary>
        public bool TryRecordAuthorityApproval(
            RC01ChenYanOutcome outcome, RC01Registrar registrar)
        {
            return TryApplyCurrentRegistration((currentSession, read, write) =>
                currentSession.TryRecordAuthorityApproval(
                    outcome, registrar, read, write));
        }

        public bool HasRequiredRegistrationApprovals()
        {
            bool hasApprovals = false;
            bool applied = TryApplyCurrentRegistration((currentSession, read, write) =>
            {
                hasApprovals = currentSession.HasRequiredRegistrationApprovals(read);
                return true;
            });
            return applied && hasApprovals;
        }

        /// <summary>
        /// Reads the next approval conversation only for the live ferry visit
        /// and the same M05 arrival that opened this view.
        /// </summary>
        public bool TryGetRegistrationPrompt(out RC01RegistrationPrompt prompt)
        {
            prompt = RC01RegistrationPrompt.Unavailable;
            RC01RegistrationPrompt observed = RC01RegistrationPrompt.Unavailable;
            bool readPrompt = false;
            bool applied = TryApplyCurrentRegistration((currentSession, read, write) =>
            {
                if (!currentSession.SelectedOutcome.HasValue)
                    return false;
                readPrompt = RC01ChenYanFacts.TryReadRegistrationPrompt(
                    currentSession.SelectedOutcome.Value, read, out observed);
                return readPrompt;
            });
            if (!applied || !readPrompt)
                return false;
            prompt = observed;
            return true;
        }

        private RC01RegistrationPrompt ReadRegistrationPrompt() =>
            TryGetRegistrationPrompt(out RC01RegistrationPrompt prompt)
                ? prompt : RC01RegistrationPrompt.Unavailable;

        private bool RecordSelectedHouseholdConsent(RC01Household household, bool agrees)
        {
            RC01ChenYanOutcome? outcome = session?.SelectedOutcome;
            return outcome.HasValue &&
                TryRecordHouseholdConsent(household, outcome.Value, agrees);
        }

        private bool RecordSelectedAuthorityApproval(RC01Registrar registrar)
        {
            RC01ChenYanOutcome? outcome = session?.SelectedOutcome;
            return outcome.HasValue &&
                TryRecordAuthorityApproval(outcome.Value, registrar);
        }

        private void HandleOutcomeSubmitted(RC01ChenYanOutcome outcome)
        {
            var expectedView = activeView;
            var expectedSession = session;
            int? expectedArrival = openedArrivalSequence;

            bool IsCurrent() =>
                !disposed && parent != null && expectedView != null &&
                !expectedView.IsDisposed && ReferenceEquals(activeView, expectedView) &&
                expectedSession != null && ReferenceEquals(session, expectedSession) &&
                expectedArrival.HasValue && openedArrivalSequence == expectedArrival;

            if (settling || !IsCurrent())
                return;

            settling = true;
            try
            {
                // A save callback can retire the view, move the player or
                // replace the voyage. Check the original encounter around
                // each fact callback, not only when the player clicks.
                void RequireCurrent()
                {
                    if (!IsCurrent() || !atWhiteReedFerry() || !IsCurrent() ||
                        getInt(M05LandingFacts.ArrivalSequenceKey) != expectedArrival.Value ||
                        !IsCurrent() || !atWhiteReedFerry() || !IsCurrent())
                        throw new AbandonedRosterException();
                }

                int ReadWhileCurrent(string key)
                {
                    RequireCurrent();
                    int value = getInt(key);
                    RequireCurrent();
                    return value;
                }

                void WriteWhileCurrent(string key, int value)
                {
                    RequireCurrent();
                    setInt(key, value);
                    RequireCurrent();
                }

                RequireCurrent();
                if (!expectedSession.TrySettleRosterEntry(outcome,
                        ReadWhileCurrent, WriteWhileCurrent) || !IsCurrent())
                    return;

                openedArrivalSequence = null;
                // A journey keeps the already-settled last page on screen.
                // Only its return button is live. Standalone callers close now.
                if (expectedView.LeaveAfterReading == null)
                {
                    expectedView.Dispose();
                    activeView = null;
                }
            }
            catch (AbandonedRosterException)
            {
                // Preserve an already-written intent for the existing
                // exact-choice recovery path; never invent confirmation.
            }
            finally
            {
                settling = false;
            }
        }

        private bool TryApplyCurrentRegistration(
            Func<RC01ChenYanSession, Func<string, int>, Action<string, int>, bool> apply)
        {
            if (apply == null || settling || disposed || parent == null ||
                activeView == null || session == null || !openedArrivalSequence.HasValue)
                return false;

            RC01ChenYanView expectedView = activeView;
            RC01ChenYanSession expectedSession = session;
            int expectedArrival = openedArrivalSequence.Value;

            bool IsCurrent() =>
                !disposed && parent != null && expectedView != null &&
                !expectedView.IsDisposed && ReferenceEquals(activeView, expectedView) &&
                expectedSession != null && ReferenceEquals(session, expectedSession) &&
                openedArrivalSequence == expectedArrival;

            if (!IsCurrent() ||
                expectedSession.Stage != RC01InvestigationStage.AwaitingRegistration)
                return false;

            settling = true;
            try
            {
                // Consent callbacks are save boundaries too: a callback may
                // move the player, replace the voyage, or dispose this view.
                void RequireCurrent()
                {
                    if (!IsCurrent() || !atWhiteReedFerry() || !IsCurrent() ||
                        getInt(M05LandingFacts.ArrivalSequenceKey) != expectedArrival ||
                        !IsCurrent() || !atWhiteReedFerry() || !IsCurrent())
                        throw new AbandonedRosterException();
                }

                int ReadWhileCurrent(string key)
                {
                    RequireCurrent();
                    int value = getInt(key);
                    RequireCurrent();
                    return value;
                }

                void WriteWhileCurrent(string key, int value)
                {
                    RequireCurrent();
                    setInt(key, value);
                    RequireCurrent();
                }

                RequireCurrent();
                bool result = apply(expectedSession, ReadWhileCurrent, WriteWhileCurrent);
                RequireCurrent();
                return result;
            }
            catch (AbandonedRosterException)
            {
                return false;
            }
            finally
            {
                settling = false;
            }
        }

        private void HandleDeferred()
        {
            if (settling || disposed || activeView == null)
                return;

            RC01ChenYanView expectedView = activeView;
            if (expectedView.IsDisposed)
            {
                activeView = null;
                openedArrivalSequence = null;
                return;
            }

            expectedView.Dispose();
            if (ReferenceEquals(activeView, expectedView))
            {
                activeView = null;
                openedArrivalSequence = null;
            }
        }

        private sealed class AbandonedRosterException : Exception { }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            activeView?.Dispose();
            activeView = null;
            openedArrivalSequence = null;
        }
    }
}
