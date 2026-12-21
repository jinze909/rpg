using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene-callable RC-04 ("丁岳与借声兽") host orchestrating the M08 roster
    /// availability gate, monotonic M05 arrival identity, three-round salt-fog
    /// listening view, verified tidal-window reef approach handoff, and
    /// four-choice on-reef resolution view with retry-safe Makinom persistence.
    /// </summary>
    public sealed class RC04DingYueReefHost : IDisposable
    {
        public const int RosterCaseNumber = 4;

        private readonly Transform parent;
        private readonly Func<bool> canApproachReef;
        private readonly Func<RC04Resolution, bool> verifiedSceneConditions;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private RC04DingYueReefSession session;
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
        /// <summary>Runs once a resolution is saved and the reef panel has closed.</summary>
        public Action Settled { get; set; }
        /// <summary>
        /// Scene evidence for the reef panel: whether the scene can start
        /// what a kill still lacks (A Yuan's song or the decoy ambush, and
        /// the fight). Null: the kill choices only open on prepared evidence.
        /// </summary>
        public Func<RC04Resolution, bool> PreparationAvailable { get; set; }
        /// <summary>Starts that preparation; the scene brings the player back to the reef.</summary>
        public Action<RC04Resolution> PreparationRequested { get; set; }
        /// <summary>
        /// The reef is reached on Qi Que's own boat: the reef panel opens on
        /// the script's question to Ding Yue (三·揭) before the three ways,
        /// and Qi Que does the sums herself. Off: the condensed reef page.
        /// </summary>
        public bool AskDingYueFirst { get; set; }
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
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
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
                    PreparationAvailableNow, PreparationRequestedNow);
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
                if (AskDingYueFirst)
                    next.AskBeforeChoosing();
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

        private bool PreparationAvailableNow(RC04Resolution resolution)
        {
            Func<RC04Resolution, bool> available = PreparationAvailable;
            return !disposed && !settling && available != null &&
                PreparationRequested != null && available(resolution);
        }

        private void PreparationRequestedNow(RC04Resolution resolution)
        {
            if (!PreparationAvailableNow(resolution)) return;
            PreparationRequested(resolution);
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
            listeningView?.Dispose();
            listeningView = null;
            resolutionView?.Dispose();
            resolutionView = null;
            openedArrivalSequence = null;
        }
    }
}
