using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-callable RC-04 ("丁岳与借声兽") host orchestrating the M08 roster
    /// availability gate, monotonic M05 arrival identity, three-round salt-fog
    /// listening view, verified tidal-window reef approach handoff, and
    /// four-choice on-reef resolution view with retry-safe Makinom persistence.
    /// When the scene offers it, the decoy-ambush kill is fought out as an
    /// ORK story skirmish (<see cref="RC04BeastFight"/>) before the existing
    /// commit; only a won fight prepares and verifies the session's ambush.
    /// </summary>
    public sealed class RC04DingYueReefHost : IDisposable
    {
        public const int RosterCaseNumber = 4;

        private readonly Transform parent;
        private readonly Func<bool> canApproachReef;
        private readonly Func<RC04Resolution, bool> verifiedSceneConditions;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private readonly bool offerBeastFight;
        private RC04DingYueReefSession session;
        private IDisposable activeBeastFight;
        private RC04ReefListeningView listeningView;
        private RC04ReefResolutionView resolutionView;
        private int? openedArrivalSequence;
        private bool approachConfirmed;
        private bool disposed;
        private bool settling;
        private bool approaching;

        public RC04DingYueReefSession Session => session;
        public RC04ReefListeningView ActiveListeningView =>
            (listeningView != null && !listeningView.IsDisposed) ? listeningView : null;
        public RC04ReefResolutionView ActiveResolutionView =>
            (resolutionView != null && !resolutionView.IsDisposed) ? resolutionView : null;
        public bool ApproachConfirmed => approachConfirmed;
        /// <summary>The decoy-ambush fight on screen, if any.</summary>
        public RC04BeastFight ActiveBeastFight =>
            activeBeastFight is RC04BeastFight fight && !fight.IsDisposed ? fight : null;
        /// <summary>
        /// Builds the fight (Unity parent, report). Tests replace it to
        /// report an outcome without ORK; the scene always fights in ORK.
        /// </summary>
        internal Func<Transform, Action<bool>, IDisposable> BeastFightFactory { get; set; } =
            (uiParent, finished) => new RC04BeastFight(uiParent, finished);
        /// <summary>Runs once a resolution is saved and the reef panel has closed.</summary>
        public Action Settled { get; set; }
        public bool IsDisposed => disposed;
        public bool IsResolved =>
            RC04DingYueReefFacts.TryRead(getInt, out RC04ReefRecord? saved) &&
            saved.HasValue;

        public RC04DingYueReefHost(
            Transform parent,
            Func<bool> canApproachReef,
            Func<RC04Resolution, bool> verifiedSceneConditions,
            Func<string, int> getInt,
            Action<string, int> setInt)
            : this(parent, canApproachReef, verifiedSceneConditions, getInt, setInt, false)
        {
        }

        /// <param name="offerBeastFight">
        /// True where the scene can stage the decoy ambush as an ORK fight
        /// (Qi Que's boat at sea): the decoy-kill choice then opens
        /// <see cref="RC04BeastFight"/> instead of staying shut.
        /// </param>
        public RC04DingYueReefHost(
            Transform parent,
            Func<bool> canApproachReef,
            Func<RC04Resolution, bool> verifiedSceneConditions,
            Func<string, int> getInt,
            Action<string, int> setInt,
            bool offerBeastFight)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.offerBeastFight = offerBeastFight;
            this.parent = parent;
            this.canApproachReef = canApproachReef ??
                throw new ArgumentNullException(nameof(canApproachReef));
            this.verifiedSceneConditions = verifiedSceneConditions ??
                throw new ArgumentNullException(nameof(verifiedSceneConditions));
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
        }

        public bool TryOpenListening()
        {
            if (approaching || settling)
                return false;

            if (listeningView != null && listeningView.IsDisposed)
            {
                listeningView.Dispose();
                listeningView = null;
            }
            if (resolutionView != null && resolutionView.IsDisposed)
            {
                resolutionView.Dispose();
                resolutionView = null;
                approachConfirmed = false;
            }
            if (disposed || parent == null || listeningView != null || resolutionView != null ||
                getInt(RC04DingYueReefFacts.ConfirmedKey) != 0 ||
                getInt(RC04DingYueReefFacts.PendingSignatureKey) != 0 ||
                getInt(RC04DingYueReefFacts.RoundsCompletedKey) != 0 ||
                getInt(RC04DingYueReefFacts.AyuanSongUsedKey) != 0 ||
                getInt(RC04DingYueReefFacts.ResolutionKey) != 0 ||
                getInt(RC04DingYueReefFacts.DecoyPreparedKey) != 0)
                return false;

            if (!M08FirstWorldNoticeFacts.TryCaseAvailable(
                    RosterCaseNumber, getInt, out bool available) ||
                !available)
                return false;

            // Reopening a retired view may resume the same arrival, but
            // its listening and preparation cannot prove a different voyage.
            int arrival = getInt(M05LandingFacts.ArrivalSequenceKey);
            if (session == null || openedArrivalSequence != arrival)
            {
                session = new RC04DingYueReefSession();
                approachConfirmed = false;
            }
            openedArrivalSequence = arrival;
            listeningView = new RC04ReefListeningView(
                parent, session, HandleApproachRequested);
            return true;
        }

        private bool HandleApproachRequested(RC04DingYueReefSession activeSession)
        {
            var expectedView = listeningView;
            var expectedSession = session;
            int? expectedArrival = openedArrivalSequence;

            bool OwnsApproach() =>
                !disposed && parent != null && expectedView != null &&
                !expectedView.IsDisposed && ReferenceEquals(listeningView, expectedView) &&
                expectedSession != null && ReferenceEquals(session, expectedSession) &&
                ReferenceEquals(activeSession, expectedSession) &&
                expectedSession.TidalWindowLocated && !expectedSession.IsResolved &&
                expectedArrival.HasValue && openedArrivalSequence == expectedArrival &&
                resolutionView == null;

            if (approaching || settling || !OwnsApproach())
                return false;

            approaching = true;
            try
            {
                void RequireArrival()
                {
                    if (!OwnsApproach() ||
                        getInt(M05LandingFacts.ArrivalSequenceKey) != expectedArrival.Value ||
                        !OwnsApproach())
                        throw new AbandonedReefException();
                }

                void RequireApproach()
                {
                    RequireArrival();
                    if (!canApproachReef())
                        throw new AbandonedReefException();
                    RequireArrival();
                }

                int ReadWhileApproaching(string key)
                {
                    RequireArrival();
                    int value = getInt(key);
                    RequireArrival();
                    return value;
                }

                RequireApproach();
                if (!M08FirstWorldNoticeFacts.TryCaseAvailable(
                        RosterCaseNumber, ReadWhileApproaching, out bool available) ||
                    !available)
                    return false;

                RequireApproach();
                // Keep the original listening view until construction and
                // its scene-evidence callbacks have finished successfully.
                var next = new RC04ReefResolutionView(
                    parent, expectedSession, verifiedSceneConditions, HandleResolutionRequested,
                    offerBeastFight ? new Func<Action<bool>, IDisposable>(StartBeastFight) : null);
                try
                {
                    RequireApproach();
                    if (next.IsDisposed)
                        throw new AbandonedReefException();
                }
                catch
                {
                    next.Dispose();
                    throw;
                }

                expectedView.Dispose();
                listeningView = null;
                resolutionView = next;
                approachConfirmed = true;
                return true;
            }
            catch (AbandonedReefException)
            {
                return false;
            }
            finally
            {
                approaching = false;
            }
        }

        private bool HandleResolutionRequested(RC04Resolution resolution)
        {
            var expectedView = resolutionView;
            var expectedSession = session;
            int? expectedArrival = openedArrivalSequence;

            bool IsCurrent() =>
                !disposed && parent != null && approachConfirmed &&
                expectedView != null && !expectedView.IsDisposed &&
                ReferenceEquals(resolutionView, expectedView) &&
                expectedSession != null && ReferenceEquals(session, expectedSession) &&
                expectedSession.TidalWindowLocated && expectedArrival.HasValue &&
                openedArrivalSequence == expectedArrival;

            if (settling || !IsCurrent())
                return false;

            settling = true;
            try
            {
                void RequireCurrent()
                {
                    if (!IsCurrent() ||
                        getInt(M05LandingFacts.ArrivalSequenceKey) != expectedArrival.Value ||
                        !IsCurrent() || !verifiedSceneConditions(resolution) ||
                        !IsCurrent() ||
                        getInt(M05LandingFacts.ArrivalSequenceKey) != expectedArrival.Value ||
                        !IsCurrent())
                        throw new AbandonedReefException();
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
                if (!M08FirstWorldNoticeFacts.TryCaseAvailable(
                        RosterCaseNumber, ReadWhileCurrent, out bool available) ||
                    !available)
                    return false;

                // A torn payload can only resume its original decision.
                if (!RC04DingYueReefFacts.TryRead(
                        ReadWhileCurrent, out RC04ReefRecord? existing) &&
                    (ReadWhileCurrent(RC04DingYueReefFacts.ConfirmedKey) != 0 ||
                     ReadWhileCurrent(RC04DingYueReefFacts.PendingSignatureKey) == 0))
                    return false;

                // A lost acknowledgement must not write the same result twice.
                if (existing.HasValue)
                {
                    if (!MatchesSessionOutcome(existing.Value, resolution))
                        return false;
                }
                else if (!expectedSession.TryResolveReef(
                             resolution, ReadWhileCurrent, WriteWhileCurrent))
                {
                    return false;
                }

                if (!RC04DingYueReefFacts.TryRead(
                        ReadWhileCurrent, out RC04ReefRecord? persisted) ||
                    !persisted.HasValue || !MatchesSessionOutcome(persisted.Value, resolution) ||
                    !IsCurrent())
                    return false;

                expectedView.Dispose();
                resolutionView = null;
                openedArrivalSequence = null;
                Settled?.Invoke();
                return true;
            }
            catch (AbandonedReefException)
            {
                // Preserve exact pending intent and any already committed result.
                return false;
            }
            finally
            {
                settling = false;
            }
        }

        // The reef panel's decoy-kill choice: the ambush is fought in ORK.
        // A won fight is the actual battle the session needs; only then is
        // the consented ambush prepared and the kill verified, so falling
        // back leaves the session (and every saved key) as it was.
        private IDisposable StartBeastFight(Action<bool> finished)
        {
            if (activeBeastFight is RC04BeastFight stale && stale.IsDisposed)
                activeBeastFight = null;
            if (disposed || parent == null || finished == null || activeBeastFight != null ||
                session == null || session.IsResolved || !session.TidalWindowLocated)
                return null;
            RC04DingYueReefSession owner = session;
            int? arrival = openedArrivalSequence;
            IDisposable started = null;
            bool reported = false;
            started = BeastFightFactory(parent, won =>
            {
                if (reported) return;
                reported = true;
                if (ReferenceEquals(activeBeastFight, started))
                    activeBeastFight = null;
                // A fight that outlived its reef visit proves nothing.
                bool current = !disposed && ReferenceEquals(session, owner) &&
                    openedArrivalSequence == arrival;
                finished(current && won && ConfirmAmbushVictory(owner));
            });
            if (!reported)
                activeBeastFight = started;
            return started;
        }

        private bool ConfirmAmbushVictory(RC04DingYueReefSession owner)
        {
            if (owner.IsResolved || owner.AyuanSongPlayed)
                return false;
            if (!owner.DecoyAmbushPrepared)
            {
                // Safe return: the scene still holds the boat and its tide
                // window. The hands who fought are the ones who agreed to;
                // the won fight is the capability. The extra preparation is
                // the decoy and the ambush laid inside that one tide window
                // (provisional, SCENE_SCRIPT_RC04 入口与暂定细节).
                bool safeReturn = canApproachReef() &&
                    verifiedSceneConditions(RC04Resolution.KillMimicBeastWithPreparedDecoy);
                if (!owner.TryPrepareConsentedDecoyAmbush(
                        safeReturnConfirmed: safeReturn,
                        crewVolunteered: true,
                        combatCapable: true,
                        extraPreparationCostPaid: true))
                    return false;
            }
            return owner.DecoyBeastDefeatVerified ||
                owner.TryConfirmDecoyBeastDefeat(actualBattleVictory: true);
        }

        private void EndBeastFight()
        {
            IDisposable fight = activeBeastFight;
            activeBeastFight = null;
            fight?.Dispose();
        }

        private sealed class AbandonedReefException : Exception { }

        private bool MatchesSessionOutcome(RC04ReefRecord saved, RC04Resolution resolution)
        {
            return session != null &&
                saved.Resolution == resolution &&
                saved.ListeningRoundsCompleted == session.CompletedListeningRounds &&
                saved.AyuanSongUsed == session.AyuanSongPlayed &&
                saved.DecoyAmbushPrepared == session.DecoyAmbushPrepared;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            EndBeastFight();
            listeningView?.Dispose();
            listeningView = null;
            resolutionView?.Dispose();
            resolutionView = null;
            openedArrivalSequence = null;
        }
    }
}
