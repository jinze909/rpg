using System;
using GamingIsLove.Makinom;
using UnityEngine;

namespace Rpg.Runtime
{
    public enum M04ToM05SeaCrossingStage
    {
        CastOff,
        FogPassage,
        LandingObservation,
        OuterHarbor,
        FogFailed,
        Completed,
        /// <summary>The first night's talk before the listening (ShowFogNightDialogue).</summary>
        FogPrelude,
        /// <summary>The reef is behind you; the night's last words before the outer harbor.</summary>
        FogEpilogue
    }

    /// <summary>
    /// End-to-end M04-to-M05 sea-crossing orchestrator that sequences an actual
    /// cast-off (M04CastOffView), the live sailed fog leg (M04SailedFogLegHost),
    /// and—only after a succeeded fog crossing—the Red Salt outer-harbor flow
    /// (M05OuterHarborFlowHost), passing observed tender delay, usable rescue
    /// berths, and Seran letter choices through verbatim without inventing any
    /// departure, crossing, or arrival facts.
    /// </summary>
    public sealed class M04ToM05SeaCrossingHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private readonly Func<FogListeningSession> createFogLeg;
        // Read actual dock observations when the voyage reaches shore, not
        // at pre-departure setup. The owning scene remains the authority.
        private readonly Func<M05LandingReport?> observeLandingAtArrival;
        private readonly M04DepartureRecord departure;
        private int openedSailingSequence;
        private readonly bool useInteractiveLandingObservation;
        // Opens the outer harbor as a walkable scene once the landing is
        // saved (real play); null keeps the M05 card flow.
        private readonly Func<bool> openOuterHarborScene;
        private Action<M05OuterHarborOutcome> onOuterHarborCompleted;
        private Action<FogListeningRecord> onFogFailed;
        private M04CastOffView castOffView;
        private M04SailedFogLegHost fogHost;
        private M05OuterHarborFlowHost outerHarborHost;
        private M05LandingObservationView landingObservationView;
        private M05FogNightCard fogNightCard;
        private bool fogEpilogueShown;
        private M04ToM05SeaCrossingStage stage;
        private float? lastAspect;
        private bool finishedDelivered;
        private bool deliveringCompletion;
        private bool disposed;

        public M04ToM05SeaCrossingStage Stage => stage;
        public M04CastOffView CastOffView => castOffView;
        public M04SailedFogLegHost FogHost => fogHost;
        public M05OuterHarborFlowHost OuterHarborHost => outerHarborHost;
        public M05LandingObservationView LandingObservationView =>
            landingObservationView != null && !landingObservationView.IsDisposed
                ? landingObservationView
                : null;
        public bool IsDisposed => disposed;
        /// <summary>The first night's talk at sea, open before or after the listening.</summary>
        public M05FogNightCard FogNightCard =>
            fogNightCard != null && !fogNightCard.IsDisposed ? fogNightCard : null;
        /// <summary>
        /// SCENE_SCRIPT_M05 一·海峡听雾 around the listening: the night's talk
        /// before it and the last words after a cleared reef. The story sets
        /// it; a crossing resumed past the cast-off plays only the ending.
        /// </summary>
        public bool ShowFogNightDialogue { get; set; }

        public static bool TryOpen(
            Transform parent,
            Func<FogListeningSession> createFogLeg,
            M05LandingReport? observedLanding,
            Action<M05OuterHarborOutcome> onOuterHarborCompleted,
            Action<FogListeningRecord> onFogFailed,
            out M04ToM05SeaCrossingHost host)
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
            {
                host = null;
                return false;
            }
            return TryOpen(
                parent,
                createFogLeg,
                observedLanding,
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value),
                onOuterHarborCompleted,
                onFogFailed,
                out host);
        }

        // Compatibility with existing callers that already hold a witnessed
        // landing report (or are resuming a previously saved landing).
        public static bool TryOpen(
            Transform parent,
            Func<FogListeningSession> createFogLeg,
            M05LandingReport? observedLanding,
            Func<string, int> getInt,
            Action<string, int> setInt,
            Action<M05OuterHarborOutcome> onOuterHarborCompleted,
            Action<FogListeningRecord> onFogFailed,
            out M04ToM05SeaCrossingHost host)
        {
            return TryOpenWithLandingObservation(
                parent, createFogLeg, () => observedLanding, getInt, setInt,
                onOuterHarborCompleted, onFogFailed, out host);
        }

        // Use this path for real gameplay: observed crew, tender and berth
        // counts must come from a live dock observation AFTER the fog crossing.
        // The provider is not evaluated at cast-off or during the fog leg.
        public static bool TryOpenWithLandingObservation(
            Transform parent,
            Func<FogListeningSession> createFogLeg,
            Func<M05LandingReport?> observeLandingAtArrival,
            Func<string, int> getInt,
            Action<string, int> setInt,
            Action<M05OuterHarborOutcome> onOuterHarborCompleted,
            Action<FogListeningRecord> onFogFailed,
            out M04ToM05SeaCrossingHost host)
        {
            return TryOpenWithLandingObservationCore(parent, createFogLeg,
                observeLandingAtArrival, getInt, setInt, onOuterHarborCompleted,
                onFogFailed, useInteractiveLandingObservation: false, out host);
        }

        /// <summary>
        /// Real-play path for a scene that has no separate world observer yet:
        /// after a successful fog crossing, ask the player to inspect and enter
        /// the actual dock state. Nothing is copied from the departure manifest.
        /// </summary>
        public static bool TryOpenWithInteractiveLandingObservation(
            Transform parent,
            Func<FogListeningSession> createFogLeg,
            Action<M05OuterHarborOutcome> onOuterHarborCompleted,
            Action<FogListeningRecord> onFogFailed,
            out M04ToM05SeaCrossingHost host)
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
            {
                host = null;
                return false;
            }
            return TryOpenWithInteractiveLandingObservation(parent, createFogLeg,
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value),
                onOuterHarborCompleted, onFogFailed, out host);
        }

        public static bool TryOpenWithInteractiveLandingObservation(
            Transform parent,
            Func<FogListeningSession> createFogLeg,
            Func<string, int> getInt,
            Action<string, int> setInt,
            Action<M05OuterHarborOutcome> onOuterHarborCompleted,
            Action<FogListeningRecord> onFogFailed,
            out M04ToM05SeaCrossingHost host)
        {
            return TryOpenWithLandingObservationCore(parent, createFogLeg,
                () => null, getInt, setInt, onOuterHarborCompleted, onFogFailed,
                useInteractiveLandingObservation: true, out host);
        }

        /// <summary>
        /// Real play: as the interactive overload above,         /// but once the landing is saved the outer harbor opens through
        /// <paramref name="openOuterHarborScene"/> (the walkable Red Salt
        /// harbor). It returns false to fall back to the M05 card flow.
        /// </summary>
        public static bool TryOpenWithInteractiveLandingObservation(
            Transform parent,
            Func<FogListeningSession> createFogLeg,
            Func<string, int> getInt,
            Action<string, int> setInt,
            Action<M05OuterHarborOutcome> onOuterHarborCompleted,
            Action<FogListeningRecord> onFogFailed,
            Func<bool> openOuterHarborScene,
            out M04ToM05SeaCrossingHost host)
        {
            return TryOpenWithLandingObservationCore(parent, createFogLeg,
                () => null, getInt, setInt, onOuterHarborCompleted, onFogFailed,
                useInteractiveLandingObservation: true, out host, openOuterHarborScene);
        }

        private static bool TryOpenWithLandingObservationCore(
            Transform parent,
            Func<FogListeningSession> createFogLeg,
            Func<M05LandingReport?> observeLandingAtArrival,
            Func<string, int> getInt,
            Action<string, int> setInt,
            Action<M05OuterHarborOutcome> onOuterHarborCompleted,
            Action<FogListeningRecord> onFogFailed,
            bool useInteractiveLandingObservation,
            out M04ToM05SeaCrossingHost host,
            Func<bool> openOuterHarborScene = null)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (createFogLeg == null) throw new ArgumentNullException(nameof(createFogLeg));
            if (observeLandingAtArrival == null)
                throw new ArgumentNullException(nameof(observeLandingAtArrival));
            if (onOuterHarborCompleted == null) throw new ArgumentNullException(nameof(onOuterHarborCompleted));
            if (onFogFailed == null) throw new ArgumentNullException(nameof(onFogFailed));
            host = null;
            if (getInt == null || setInt == null)
                return false;

            // Require a verified M04 manifest matching the currently chosen M03 route.
            if (!M03LuJunFacts.TryRead(getInt, out _, out _, out M03VoyageChoice? chosenRoute) ||
                !chosenRoute.HasValue ||
                !M04DepartureFacts.TryRead(getInt, out M04DepartureRecord? departure) ||
                !departure.HasValue ||
                departure.Value.Route != chosenRoute.Value ||
                !M04DepartureFacts.TryReadSailed(getInt, out bool sailed))
                return false;

            int sailedBit = getInt(M04DepartureFacts.SailedKey);
            if (sailedBit != 0 && sailedBit != 1)
                return false;

            if (!sailed)
            {
                // Reject torn fog data *before* cast-off. Otherwise the UI
                // could sail and then strand the player at the fog handoff.
                if (getInt(FogListeningFacts.CompletedKey) != 0 ||
                    FogListeningFacts.HasUnconfirmedPayload(getInt))
                    return false;
                host = new M04ToM05SeaCrossingHost(
                    parent, getInt, setInt, createFogLeg, observeLandingAtArrival,
                    departure.Value, useInteractiveLandingObservation,
                    onOuterHarborCompleted, onFogFailed, openOuterHarborScene);
                host.OpenCastOff();
                return true;
            }

            if (!FogListeningFacts.TryRead(getInt, out FogListeningRecord? savedFog))
                return false;

            if (!savedFog.HasValue)
            {
                if (getInt(FogListeningFacts.CompletedKey) != 0 ||
                    FogListeningFacts.HasUnconfirmedPayload(getInt))
                    return false;
                var candidate = new M04ToM05SeaCrossingHost(
                    parent, getInt, setInt, createFogLeg, observeLandingAtArrival,
                    departure.Value, useInteractiveLandingObservation,
                    onOuterHarborCompleted, onFogFailed, openOuterHarborScene);
                if (!candidate.TryOpenFogPassage())
                {
                    candidate.Dispose();
                    return false;
                }
                host = candidate;
                return true;
            }

            // A failed fog crossing cannot silently enter M05 or overwrite itself.
            if (!savedFog.Value.Succeeded)
                return false;

            var resumeCandidate = new M04ToM05SeaCrossingHost(
                parent, getInt, setInt, createFogLeg, observeLandingAtArrival,
                departure.Value, useInteractiveLandingObservation,
                onOuterHarborCompleted, onFogFailed, openOuterHarborScene);
            if (!resumeCandidate.TryOpenOuterHarbor())
            {
                resumeCandidate.Dispose();
                return false;
            }
            host = resumeCandidate;
            return true;
        }

        private M04ToM05SeaCrossingHost(
            Transform parent,
            Func<string, int> getInt,
            Action<string, int> setInt,
            Func<FogListeningSession> createFogLeg,
            Func<M05LandingReport?> observeLandingAtArrival,
            M04DepartureRecord departure,
            bool useInteractiveLandingObservation,
            Action<M05OuterHarborOutcome> onOuterHarborCompleted,
            Action<FogListeningRecord> onFogFailed,
            Func<bool> openOuterHarborScene = null)
        {
            this.parent = parent;
            this.openOuterHarborScene = openOuterHarborScene;
            this.getInt = getInt;
            this.setInt = setInt;
            this.createFogLeg = createFogLeg;
            this.observeLandingAtArrival = observeLandingAtArrival;
            this.departure = departure;
            openedSailingSequence = getInt(M04DepartureFacts.SailingSequenceKey);
            this.useInteractiveLandingObservation = useInteractiveLandingObservation;
            this.onOuterHarborCompleted = onOuterHarborCompleted;
            this.onFogFailed = onFogFailed;
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed) return;
            if (parent == null)
            {
                Dispose();
                return;
            }
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            lastAspect = aspect;
            castOffView?.LayoutForViewportAspect(aspect);
            fogHost?.LayoutForViewportAspect(aspect);
            FogNightCard?.LayoutForViewportAspect(aspect);
            landingObservationView?.LayoutForViewportAspect(aspect);
            outerHarborHost?.LayoutForViewportAspect(aspect);
        }

        private void OpenCastOff()
        {
            stage = M04ToM05SeaCrossingStage.CastOff;
            castOffView = new M04CastOffView(parent, getInt, setInt, OnCastOffSailed);
            if (lastAspect.HasValue)
                castOffView.LayoutForViewportAspect(lastAspect.Value);
        }

        private void OnCastOffSailed()
        {
            if (disposed || parent == null || stage != M04ToM05SeaCrossingStage.CastOff)
                return;

            if (ShowFogNightDialogue)
            {
                // The first night falls before the listening begins.
                fogNightCard = new M05FogNightCard(parent, ComposeFogPrelude,
                    "m05.fog_night.prelude.continue", BeginFogAfterPrelude);
                if (lastAspect.HasValue)
                    fogNightCard.LayoutForViewportAspect(lastAspect.Value);
                stage = M04ToM05SeaCrossingStage.FogPrelude;
                openedSailingSequence = getInt(M04DepartureFacts.SailingSequenceKey);
                castOffView?.Dispose();
                castOffView = null;
                return;
            }

            // Open the fog host before releasing castOffView so a failed
            // handoff keeps M04CastOffView armed for a clean retry without
            // double-sailing or stranding the player with zero canvases.
            if (!TryOpenFogPassage())
                throw new InvalidOperationException(
                    "Unable to open sailed M04 fog passage after cast-off.");

            // Cast-off increments the monotonic sailing identity. Capture the
            // actual new trip, not the pre-departure sequence from host creation.
            openedSailingSequence = getInt(M04DepartureFacts.SailingSequenceKey);
            castOffView?.Dispose();
            castOffView = null;
        }

        private bool BeginFogAfterPrelude()
        {
            if (disposed || parent == null || stage != M04ToM05SeaCrossingStage.FogPrelude)
                return false;
            if (!TryOpenFogPassage())
                return false;
            M05FogNightCard closing = fogNightCard;
            fogNightCard = null;
            closing?.Dispose();
            return true;
        }

        // Qi Que sails only on her own boat (her merchant route, or the
        // civilian half of a mixed one); otherwise the pilot teaches.
        private bool QiQueAboard =>
            departure.Route == M03VoyageChoice.QiQueMerchant ||
            departure.Route == M03VoyageChoice.MixedWithCivilian;

        private string ComposeFogPrelude(bool chinese)
        {
            string lang = chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English;
            string L(string key) => RpgUiLocalization.Get(key, lang);
            bool qiQue = QiQueAboard;
            return L("m05.fog_night.prelude.nightfall") +
                (qiQue ? L("m05.fog_night.prelude.song") : string.Empty) +
                L(qiQue ? "m05.fog_night.prelude.name" : "m05.fog_night.prelude.thud") +
                L("m05.fog_night.prelude.reef") +
                L(qiQue ? "m05.fog_night.prelude.teach_qi_que" : "m05.fog_night.prelude.teach_pilot");
        }

        private string ComposeFogEpilogue(bool chinese)
        {
            string lang = chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English;
            string L(string key) => RpgUiLocalization.Get(key, lang);
            bool qiQue = QiQueAboard;
            // SCENE_SCRIPT_M05 section 1 writes the standard path, Qi Que's
            // boat slipping round the waiting boat; other routes skip it.
            return (qiQue ? L("m05.fog_night.epilogue.slip_past") : string.Empty) +
                L(qiQue ? "m05.fog_night.epilogue.fee" : "m05.fog_night.epilogue.clear") +
                L("m05.fog_night.epilogue.a_yuan") +
                (qiQue ? L("m05.fog_night.epilogue.song") : string.Empty);
        }

        private bool TryOpenFogPassage()
        {
            FogListeningSession leg = createFogLeg();
            if (leg == null ||
                !M04SailedFogLegHost.TryOpen(
                    parent, leg, getInt, setInt, OnFogCompleted, out M04SailedFogLegHost nextFog))
                return false;

            fogHost = nextFog;
            stage = M04ToM05SeaCrossingStage.FogPassage;
            if (lastAspect.HasValue)
                fogHost.LayoutForViewportAspect(lastAspect.Value);
            return true;
        }

        private void OnFogCompleted(FogListeningRecord record)
        {
            if (disposed || finishedDelivered || parent == null ||
                stage != M04ToM05SeaCrossingStage.FogPassage)
                return;

            if (!record.Succeeded)
            {
                // The fog outcome has already been saved by M04SailedFogLegHost.
                // Do not tear down Continue until the scene's failure handoff
                // actually accepts it. If navigation throws, the same saved
                // failure can be delivered again without replaying the fog
                // encounter, rewriting its result, or claiming M05 arrival.
                stage = M04ToM05SeaCrossingStage.FogFailed;
                try
                {
                    onFogFailed?.Invoke(record);
                }
                catch
                {
                    if (!disposed)
                        stage = M04ToM05SeaCrossingStage.FogPassage;
                    throw;
                }
                if (disposed) return;
                finishedDelivered = true;
                onFogFailed = null;
                onOuterHarborCompleted = null;
                fogHost?.Dispose();
                fogHost = null;
                return;
            }

            if (ShowFogNightDialogue && !fogEpilogueShown)
            {
                // The reef is behind you: the night's last words play over
                // the cleared fog before the outer harbor.
                fogEpilogueShown = true;
                stage = M04ToM05SeaCrossingStage.FogEpilogue;
                fogNightCard = new M05FogNightCard(parent, ComposeFogEpilogue,
                    "m05.fog_night.epilogue.continue", FinishFogEpilogue);
                if (lastAspect.HasValue)
                    fogNightCard.LayoutForViewportAspect(lastAspect.Value);
                return;
            }

            // Open M05 before disposing fogHost so a failed outer-harbor
            // handoff leaves FogListeningView's Continue button armed for
            // retry without double-writing FogListeningFacts.
            if (!TryOpenOuterHarbor())
                throw new InvalidOperationException(
                    "Unable to open M05 outer-harbor flow after succeeded fog crossing.");

            fogHost?.Dispose();
            fogHost = null;
        }

        private bool FinishFogEpilogue()
        {
            if (disposed || parent == null || stage != M04ToM05SeaCrossingStage.FogEpilogue)
                return false;
            if (!TryOpenOuterHarbor())
                return false;
            fogHost?.Dispose();
            fogHost = null;
            M05FogNightCard closing = fogNightCard;
            fogNightCard = null;
            closing?.Dispose();
            return true;
        }

        private bool TryOpenOuterHarbor()
        {
            // A persisted landing needs no new observation. Otherwise sample
            // an owning scene provider after the fog crossing; if none exists,
            // the interactive observer records what the player actually sees.
            if (!M05LandingFacts.TryRead(getInt, out M05LandingReport? savedLanding))
                return false;
            if (savedLanding.HasValue)
                return TryOpenOuterHarborFlow(null);

            M05LandingReport? observation = observeLandingAtArrival();
            if (observation.HasValue)
                return TryOpenOuterHarborFlow(observation);

            if (!useInteractiveLandingObservation)
                return false;

            landingObservationView = new M05LandingObservationView(
                parent, departure, getInt, OnLandingObserved);
            stage = M04ToM05SeaCrossingStage.LandingObservation;
            if (lastAspect.HasValue)
                landingObservationView.LayoutForViewportAspect(lastAspect.Value);
            return true;
        }

        private void OnLandingObserved(M05LandingReport report)
        {
            if (disposed || parent == null ||
                stage != M04ToM05SeaCrossingStage.LandingObservation ||
                landingObservationView == null ||
                landingObservationView.IsDisposed)
                return;

            M05LandingObservationView submittingView = landingObservationView;
            void RequireLiveObservation()
            {
                if (disposed || parent == null ||
                    stage != M04ToM05SeaCrossingStage.LandingObservation ||
                    landingObservationView != submittingView || submittingView.IsDisposed)
                    throw new InvalidOperationException("The M05 observation is no longer active.");
            }

            int ReadOwned(string key)
            {
                RequireLiveObservation();
                int value = getInt(key);
                RequireLiveObservation();
                return value;
            }

            void RequireSameSailing()
            {
                if (ReadOwned(M04DepartureFacts.SailingSequenceKey) != openedSailingSequence)
                    throw new InvalidOperationException(
                        "The M05 observation belongs to a previous sailing.");
            }

            int ReadCurrent(string key)
            {
                RequireSameSailing();
                int value = ReadOwned(key);
                RequireSameSailing();
                return value;
            }

            void WriteCurrent(string key, int value)
            {
                // Fact callbacks can reset the voyage while this panel is still
                // visible. Stop before writing the remaining old report.
                RequireSameSailing();
                setInt(key, value);
                RequireSameSailing();
            }

            if (!M05LandingFacts.TryRead(ReadCurrent, out M05LandingReport? savedLanding))
                throw new InvalidOperationException(
                    "Unable to read the current M05 landing state.");
            if (savedLanding.HasValue)
            {
                if (!SameLanding(savedLanding.Value, report))
                    throw new InvalidOperationException(
                        "The saved M05 landing differs from the current dock observation.");
            }
            else if (ReadCurrent(M05LandingFacts.ConfirmedKey) != 0 ||
                !M05LandingFacts.TryRecord(report, ReadCurrent, WriteCurrent))
            {
                throw new InvalidOperationException(
                    "Unable to persist the observed M05 arrival.");
            }

            if (!TryOpenOuterHarborFlow(null, ReadCurrent, RequireSameSailing))
                throw new InvalidOperationException(
                    "Unable to open M05 outer-harbor flow after the observed arrival.");
        }

        private bool TryOpenOuterHarborFlow(M05LandingReport? observation,
            Func<string, int> readLanding = null, Action requireObservation = null)
        {
            requireObservation?.Invoke();
            // Real play walks the harbor once the landing is saved.
            if (!observation.HasValue && openOuterHarborScene != null &&
                M05LandingFacts.TryRead(readLanding ?? getInt, out M05LandingReport? saved) && saved.HasValue)
            {
                requireObservation?.Invoke();
                if (openOuterHarborScene())
                {
                    // A successful scene transition may retire this host.
                    if (disposed)
                        return true;
                    requireObservation?.Invoke();
                    stage = M04ToM05SeaCrossingStage.OuterHarbor;
                    landingObservationView?.Dispose();
                    landingObservationView = null;
                    return true;
                }
            }

            requireObservation?.Invoke();
            if (!M05OuterHarborFlowHost.TryOpen(
                parent, observation, getInt, setInt,
                OnOuterHarborFlowCompleted, out M05OuterHarborFlowHost nextHarbor))
                return false;

            try
            {
                requireObservation?.Invoke();
                if (lastAspect.HasValue)
                    nextHarbor.LayoutForViewportAspect(lastAspect.Value);
                requireObservation?.Invoke();
            }
            catch
            {
                nextHarbor.Dispose();
                throw;
            }

            outerHarborHost = nextHarbor;
            stage = M04ToM05SeaCrossingStage.OuterHarbor;
            landingObservationView?.Dispose();
            landingObservationView = null;
            return true;
        }

        private static bool SameLanding(M05LandingReport a, M05LandingReport b)
        {
            return a.CrewArrived == b.CrewArrived &&
                a.ReadyRescueBerths == b.ReadyRescueBerths &&
                a.TenderArrived == b.TenderArrived &&
                a.ReceiverMet == b.ReceiverMet;
        }

        private void OnOuterHarborFlowCompleted(M05OuterHarborOutcome outcome)
        {
            if (disposed || finishedDelivered || deliveringCompletion ||
                stage != M04ToM05SeaCrossingStage.OuterHarbor)
                return;

            // The next scene must accept this verified M05 outcome before we
            // retire the last harbor beat. Otherwise a transient navigation
            // error strands the player after Seran's saved letter choice with
            // no remaining Continue button to retry the same journey.
            deliveringCompletion = true;
            try
            {
                onOuterHarborCompleted?.Invoke(outcome);
            }
            finally
            {
                deliveringCompletion = false;
            }

            // The callback can legitimately dispose the host while replacing
            // the scene. Never revive its UI or call it a second time.
            if (disposed) return;
            finishedDelivered = true;
            stage = M04ToM05SeaCrossingStage.Completed;
            outerHarborHost?.Dispose();
            outerHarborHost = null;
            onOuterHarborCompleted = null;
            onFogFailed = null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onOuterHarborCompleted = null;
            onFogFailed = null;
            castOffView?.Dispose();
            castOffView = null;
            fogNightCard?.Dispose();
            fogNightCard = null;
            fogHost?.Dispose();
            fogHost = null;
            landingObservationView?.Dispose();
            landingObservationView = null;
            outerHarborHost?.Dispose();
            outerHarborHost = null;
        }
    }
}
