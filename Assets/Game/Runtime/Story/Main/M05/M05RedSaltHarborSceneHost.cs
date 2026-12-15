using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live M05 Red Salt outer-harbor scene, entered once the current
    /// voyage's landing is saved. The player walks the 140x84 harbor on foot:
    /// Seran waits with the eight letters, the repair stall, the fisher with
    /// the fog rumour and the salt market are found where they stand. Drives
    /// the existing RedSaltHarborExplorationHost (which owns the M05 save
    /// facts for each conversation) from the shared Gameplay input map and
    /// owns the single EchoWell Cinemachine/Pixel Perfect camera, like the
    /// M06 mine camp. When Seran's choice and all three conversations are
    /// saved for this landing, the scene hands the same outcome the card
    /// flow produced to the next scene.
    /// </summary>
    public sealed class M05RedSaltHarborSceneHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<string, int> getInt;
        private readonly GameObject harborRoot;
        private readonly Action<string, int> setInt;
        private RedSaltHarborExplorationHost exploration;
        private M05HarborSurvey survey;
        public RpgMapPlayableSession ActiveSurvey => survey?.Session;
        private RpgCameraRig cameraRig;
        private GameObject cameraFrame;
        private Action<M05OuterHarborOutcome> onCompleted;
        private Action onExit;
        private bool disposed;
        private bool ownsGameplayContext;
        private RpgStoryPauseView pause;
        private int resumedPauseFrame = -1;
        // Set for one frame once the harbor is done: the camera rig is
        // released first (Unity destroys its Cinemachine brain at the end
        // of the frame) and the next scene opens on the following tick.
        private M05OuterHarborOutcome? handoff;

        public RedSaltHarborExplorationHost Exploration => exploration;
        public RpgCameraRig CameraRig => cameraRig;
        public bool IsDisposed =>
            disposed || parent == null || exploration == null || exploration.IsDisposed;

        /// <summary>
        /// Whether the harbor can be walked for the current voyage: a saved
        /// landing and a readable (unset or valid) Seran letter choice.
        /// </summary>
        public static bool CanOpen(Func<string, int> getInt)
        {
            return getInt != null &&
                M05LandingFacts.TryRead(getInt, out M05LandingReport? landing) &&
                landing.HasValue &&
                M05LettersFacts.TryRead(getInt, out _) &&
                M05HarborVisitFacts.TryRead(getInt, out _);
        }

        public static bool TryCreateResume(
            Transform parent, ReturnStoryResumePoint point,
            Func<string, int> getInt, Action<string, int> setInt,
            Action<M05OuterHarborOutcome> onCompleted, Action onExit,
            out M05RedSaltHarborSceneHost host, Camera camera = null)
        {
            host = null;
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (getInt == null) throw new ArgumentNullException(nameof(getInt));
            if (setInt == null) throw new ArgumentNullException(nameof(setInt));
            if (onCompleted == null) throw new ArgumentNullException(nameof(onCompleted));
            if (onExit == null) throw new ArgumentNullException(nameof(onExit));
            if (point != ReturnStoryResumePoint.M05RedSaltHarbor ||
                ReturnStoryResume.Evaluate(getInt) != point ||
                !CanOpen(getInt))
                return false;

            Camera activeCamera = camera != null ? camera : Camera.main;
            if (activeCamera == null)
                return false;
            host = new M05RedSaltHarborSceneHost(
                parent, activeCamera, getInt, setInt, onCompleted, onExit);
            return true;
        }

        public M05RedSaltHarborSceneHost(
            Transform parent, Camera camera,
            Func<string, int> getInt, Action<string, int> setInt,
            Action<M05OuterHarborOutcome> onCompleted, Action onExit)
        {
            this.parent = parent != null ? parent :
                throw new ArgumentNullException(nameof(parent));
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
            this.onCompleted = onCompleted ?? throw new ArgumentNullException(nameof(onCompleted));
            this.onExit = onExit ?? throw new ArgumentNullException(nameof(onExit));
            if (!CanOpen(getInt))
                throw new InvalidOperationException(
                    "The Red Salt harbor walk needs the current voyage's saved landing.");

            harborRoot = new GameObject("M05 harbor walk");
            harborRoot.transform.SetParent(parent, false);
            try
            {
                exploration = new RedSaltHarborExplorationHost(harborRoot.transform,
                    getInt, setInt, openSurvey: OpenSurvey);
                camera = camera != null ? camera : Camera.main;
                if (camera != null)
                {
                    RedSaltHarborMapLayout layout = exploration.Layout;
                    Transform mapRoot = exploration.ChunkRenderer.RootObject.transform;
                    cameraFrame = new GameObject("M05 Red Salt camera bounds");
                    cameraFrame.transform.SetParent(parent, false);
                    cameraFrame.transform.SetPositionAndRotation(
                        mapRoot.TransformPoint(new Vector3(
                            layout.Width * 0.5f, layout.Height * 0.5f, 0f)),
                        mapRoot.rotation);
                    cameraFrame.transform.localScale = mapRoot.localScale;

                    cameraRig = camera.gameObject.AddComponent<RpgCameraRig>();
                    // A phone held upright sees harbor, not a 320x180 strip:
                    // the same 144 art px, 2x portrait fill as the M04 wharf
                    // the player has just left, so the zoom does not jump.
                    // Landscape framing is unchanged.
                    cameraRig.SetPortraitContentWidth(144);
                    cameraRig.InitializeForWorldMap(
                        camera, exploration.HeroVisual.ActorObject.transform,
                        cameraFrame.transform,
                        new Vector2(layout.Width * 0.5f, layout.Height * 0.5f),
                        fillPortrait: true, matchLensToPortraitZoom: true);
                }
                else if (Application.isPlaying)
                {
                    throw new InvalidOperationException(
                        "The Red Salt harbor walk requires the Bootstrap Main Camera.");
                }

                RpgInputAdapter.SetGameplayContext();
                ownsGameplayContext = true;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>
        /// The outcome once Seran's choice and every harbor conversation are
        /// saved for the current landing.
        /// </summary>
        public bool TryReadOutcome(out M05OuterHarborOutcome outcome)
        {
            outcome = default;
            if (survey != null || exploration == null || exploration.IsDisposed || exploration.IsDialogueOpen ||
                !exploration.HarborWalkCompleted ||
                !M05LandingFacts.TryRead(getInt, out M05LandingReport? landing) || !landing.HasValue ||
                !M05LettersFacts.TryRead(getInt, out M05LetterDecision? letters) || !letters.HasValue)
                return false;
            outcome = new M05OuterHarborOutcome(landing.Value, letters.Value);
            return true;
        }

        public void Tick(float deltaSeconds)
        {
            if (disposed) return;
            if (parent == null || exploration == null || exploration.IsDisposed)
            {
                Exit();
                return;
            }

            if (survey != null)
            {
                StepSurvey(RpgInputAdapter.ReadWorldMap(), deltaSeconds);
                return;
            }

            if (handoff.HasValue)
            {
                Complete(handoff.Value);
                return;
            }
            if (TryReadOutcome(out M05OuterHarborOutcome outcome))
            {
                ReleaseCamera();
                handoff = outcome;
                return;
            }

            if (pause != null || resumedPauseFrame == Time.frameCount)
                return;
            var frame = RpgInputAdapter.ReadGameplay();
            // Back pauses (continue, sound, text speed, dialogue log, or a
            // confirmed return to the title) instead of leaving at once,
            // like the wharf and the M06 camp.
            if (frame.Back && !exploration.IsDialogueOpen)
            {
                float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
                pause = new RpgStoryPauseView(parent, aspect, ResumeFromPause, Exit);
                RpgInputAdapter.SetUiContext();
                return;
            }
            if (exploration.IsDialogueOpen) return;

            if (!float.IsNaN(deltaSeconds) && !float.IsInfinity(deltaSeconds) && deltaSeconds > 0f)
                exploration.StepExploration(frame.Movement, deltaSeconds);
            if (frame.Ring) exploration.TryInteractAtCurrentPosition();
        }

        // As with StepExploration, dispatch a single world input frame. A ferry
        // crossing or a journal jump must cut past the unloaded chunks.
        public void StepSurvey(RpgMapInputFrame frame, float seconds)
        {
            if (disposed || survey == null) return;
            if (!survey.Tick(seconds, frame))
            {
                CloseSurvey();
                return;
            }

            var world = survey.Session.Host;
            if (cameraRig != null && cameraRig.FramingTarget != null &&
                Vector2.Distance(cameraRig.FramingTarget.position, world.HeroVisual.ActorObject.transform.position)
                    > RpgWorldMapScale.LogicalScreenTilesX)
                cameraRig.FollowWorldMap(world.HeroVisual.ActorObject.transform,
                    new Vector2(world.Layout.Width, world.Layout.Height) * 0.5f);
        }

        private bool OpenSurvey()
        {
            if (disposed || pause != null || handoff.HasValue || survey != null ||
                cameraRig == null || !CanOpen(getInt))
                return false;

            survey = new M05HarborSurvey(parent, getInt, setInt);
            try
            {
                harborRoot.SetActive(false);
                RpgMapExplorationHost world = survey.Session.Host;
                cameraRig.FollowWorldMap(world.HeroVisual.ActorObject.transform,
                    new Vector2(world.Layout.Width, world.Layout.Height) * 0.5f);
                RpgInputAdapter.SetWorldMapContext();
                return true;
            }
            catch
            {
                CloseSurvey();
                throw;
            }
        }

        private void CloseSurvey()
        {
            survey.Dispose();
            survey = null;
            harborRoot.SetActive(true);
            cameraRig.FollowWorldMap(exploration.HeroVisual.ActorObject.transform,
                new Vector2(exploration.Layout.Width, exploration.Layout.Height) * 0.5f);
            RpgInputAdapter.SetGameplayContext();
            resumedPauseFrame = Time.frameCount;
            exploration.RefreshHud();
        }

        internal bool IsPaused => pause != null;

        private void ResumeFromPause()
        {
            if (disposed || pause == null) return;
            pause.Dispose();
            pause = null;
            resumedPauseFrame = Time.frameCount;
            RpgInputAdapter.SetGameplayContext();
        }

        // The M06 camp adds its own Cinemachine brain to the same camera;
        // the harbor's must be gone first.
        private void ReleaseCamera()
        {
            cameraRig?.Dispose();
            if (cameraRig != null) DestroyOwned(cameraRig);
            cameraRig = null;
        }

        private void Complete(M05OuterHarborOutcome outcome)
        {
            Action<M05OuterHarborOutcome> next = onCompleted;
            if (next == null) return;
            // Hand the camera and input back before the next scene (the M06
            // camp) takes them; the outcome is already saved.
            onCompleted = null;
            onExit = null;
            Dispose();
            next(outcome);
        }

        public void Exit()
        {
            if (disposed) return;
            Action completed = onExit;
            onExit = null;
            onCompleted = null;
            Dispose();
            completed?.Invoke();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            pause?.Dispose();
            pause = null;
            survey?.Dispose();
            survey = null;
            if (ownsGameplayContext)
            {
                RpgInputAdapter.SetEntryContext();
                ownsGameplayContext = false;
            }
            cameraRig?.Dispose();
            if (cameraRig != null) DestroyOwned(cameraRig);
            cameraRig = null;
            exploration?.Dispose();
            exploration = null;
            if (harborRoot != null) DestroyOwned(harborRoot);
            if (cameraFrame != null) DestroyOwned(cameraFrame);
            cameraFrame = null;
            onExit = null;
            onCompleted = null;
        }

        private static void DestroyOwned(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(value);
            else
                UnityEngine.Object.DestroyImmediate(value);
        }
    }
}
