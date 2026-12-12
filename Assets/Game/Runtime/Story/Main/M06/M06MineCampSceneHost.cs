using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live M06 mine-camp scene owner entered only after the current M05
    /// arrival and Seran letter choice have been verified. Drives the existing
    /// exploration host from the shared Gameplay input map, owns the single
    /// EchoWell Cinemachine/Pixel Perfect camera for the 96x64 camp, and
    /// hands off settled M06 rescue plans into M07 extraction night and the
    /// post-M07 ReturnCampaignEntryHost. The camp world, hero and camera stay
    /// frozen behind the M07 panel; once the roll call is settled and the
    /// boat sails (M07's voyage home) the camp world and hero are hidden
    /// behind M07's sea, and everything is released when M07 ends. The
    /// title's Continue reuses the same post-mine-camp flow without the camp
    /// (TryCreateResume).
    /// </summary>
    public sealed class M06MineCampSceneHost : IDisposable
    {
        /// <summary>
        /// Share of the visible height the camera drops while M07 is open, so
        /// the frozen hero sits in the upper half above the bottom panel
        /// (its top edge is at about 0.51 of the 960x540 reference area).
        /// </summary>
        public const float M07BackdropFramingDrop = 0.18f;

        private readonly Transform parent;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private M06MineCampExplorationHost exploration;
        private RpgCameraRig cameraRig;
        private GameObject cameraFrame;
        private M07ExtractionNightHost extractionNight;
        private ReturnCampaignEntryHost campaignEntry;
        private ReturnMidgameFlowContext midgameContext;
        private bool campaignLedgerShown;
        private bool campHiddenForVoyage;
        private float layoutAspect;
        private Action onExit;
        private bool disposed;
        private bool ownsGameplayContext;
        private RpgStoryPauseView pause;
        private bool pauseFromGameplay;
        private GameObject pauseSelection;
        private int resumedPauseFrame = -1;

        public bool IsPaused => pause != null;
        public M06MineCampExplorationHost Exploration => exploration;
        public RpgCameraRig CameraRig => cameraRig;
        public M07ExtractionNightHost ActiveExtractionNight => extractionNight;
        /// <summary>True while M07's voyage home hides the frozen camp world and hero.</summary>
        public bool IsCampHiddenForVoyage => campHiddenForVoyage;
        public ReturnCampaignEntryHost ActiveCampaignEntry => campaignEntry;
        public bool IsDisposed =>
            disposed || parent == null ||
            (extractionNight == null && campaignEntry == null &&
             (exploration == null || exploration.IsDisposed));

        public M06MineCampSceneHost(
            Transform parent, Camera camera,
            Func<string, int> getInt, Action<string, int> setInt, Action onExit,
            ReturnMidgameFlowContext midgameContext = null)
        {
            this.midgameContext = midgameContext;
            this.parent = parent != null ? parent :
                throw new ArgumentNullException(nameof(parent));
            this.onExit = onExit ?? throw new ArgumentNullException(nameof(onExit));
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));

            if (!M05LandingFacts.TryRead(getInt, out M05LandingReport? landing) ||
                !landing.HasValue ||
                !M05LettersFacts.TryRead(getInt, out _))
                throw new InvalidOperationException(
                    "M06 requires the verified current M05 landing and a readable Seran letter choice.");

            exploration = new M06MineCampExplorationHost(
                parent, getInt, setInt, BeginExtractionNight);
            try
            {
                camera = camera != null ? camera : Camera.main;
                if (camera == null)
                    throw new InvalidOperationException(
                        "M06 mine-camp exploration requires the Bootstrap Main Camera.");

                M06MineCampMapLayout layout = exploration.Layout;
                Transform mapRoot = exploration.ChunkRenderer.RootObject.transform;
                cameraFrame = new GameObject("M06 mine camp camera bounds");
                cameraFrame.transform.SetParent(parent, false);
                cameraFrame.transform.SetPositionAndRotation(
                    mapRoot.TransformPoint(new Vector3(
                        layout.Width * 0.5f, layout.Height * 0.5f, 0f)),
                    mapRoot.rotation);
                cameraFrame.transform.localScale = mapRoot.localScale;

                cameraRig = camera.gameObject.AddComponent<RpgCameraRig>();
                cameraRig.InitializeForWorldMap(
                    camera, exploration.HeroVisual.ActorObject.transform,
                    cameraFrame.transform,
                    new Vector2(layout.Width * 0.5f, layout.Height * 0.5f));

                RpgInputAdapter.SetGameplayContext();
                ownsGameplayContext = true;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        // Title Continue: no camp world, hero, camera rig or gameplay input;
        // only the post-mine-camp flow (M07's voyage home or the campaign
        // entry) under the UI input context. onExit is attached only once
        // something is open, so a refused resume never reports an exit.
        private M06MineCampSceneHost(
            Transform parent, Func<string, int> getInt, Action<string, int> setInt,
            ReturnMidgameFlowContext midgameContext = null)
        {
            this.midgameContext = midgameContext;
            this.parent = parent;
            this.getInt = getInt;
            this.setInt = setInt;
            RpgInputAdapter.SetUiContext();
            ownsGameplayContext = true;
        }

        /// <summary>
        /// Open the story where the title's Continue picks it up: the voyage
        /// home of a saved extraction whose roster was never closed, or the
        /// post-M07 campaign entry (next main chapter, else the story ledger).
        /// The mine camp itself is not rebuilt. Fails closed, without calling
        /// onExit, when the saved facts no longer name that resume point or
        /// nothing can be shown; the caller then returns to the title.
        /// </summary>
        public static bool TryCreateResume(
            Transform parent, ReturnStoryResumePoint point,
            Func<string, int> getInt, Action<string, int> setInt, Action onExit,
            out M06MineCampSceneHost host, Camera camera = null,
            ReturnMidgameFlowContext midgameContext = null)
        {
            host = null;
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (getInt == null) throw new ArgumentNullException(nameof(getInt));
            if (setInt == null) throw new ArgumentNullException(nameof(setInt));
            if (onExit == null) throw new ArgumentNullException(nameof(onExit));
            if (point == ReturnStoryResumePoint.None || ReturnStoryResume.Evaluate(getInt) != point)
                return false;

            if (point == ReturnStoryResumePoint.M06MineCamp)
            {
                Camera activeCamera = camera != null ? camera : Camera.main;
                if (activeCamera == null)
                    return false;
                host = new M06MineCampSceneHost(
                    parent, activeCamera, getInt, setInt, onExit, midgameContext);
                return true;
            }

            var resumed = new M06MineCampSceneHost(parent, getInt, setInt, midgameContext);
            try
            {
                if (point == ReturnStoryResumePoint.M07ExtractionNight)
                    resumed.BeginExtractionNight();
                else if (point == ReturnStoryResumePoint.ReturnVoyage)
                    resumed.OpenResumedReturnVoyage();
                else
                    resumed.OpenCampaignEntry();
            }
            catch
            {
                resumed.Dispose();
                throw;
            }

            bool opened = !resumed.disposed &&
                (resumed.extractionNight?.ActiveView != null ||
                 (resumed.campaignEntry != null && resumed.campaignEntry.HasAnyActivePanel));
            if (!opened)
            {
                resumed.Dispose();
                return false;
            }
            resumed.onExit = onExit;
            host = resumed;
            return true;
        }

        private void OpenResumedReturnVoyage()
        {
            if (disposed || parent == null || extractionNight != null || campaignEntry != null)
                return;
            var next = new M07ExtractionNightHost(
                parent,
                nightExtractionReady: () =>
                    !disposed && extractionNight != null && !extractionNight.IsDisposed,
                taoJiRescuedInScene: TaoJiMetInMineCamp,
                getInt, setInt);
            extractionNight = next;
            if (!next.TryOpenReturnVoyage())
            {
                extractionNight = null;
                next.Dispose();
            }
        }

        public void Tick(float deltaSeconds)
        {
            if (disposed) return;
            if (parent == null)
            {
                Exit();
                return;
            }

            if (pause != null)
            {
                float pausedAspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
                pause.LayoutForViewportAspect(pausedAspect);
                if (RpgInputAdapter.ToggleMenuPressed())
                    pause.TogglePause();
                return;
            }
            if (resumedPauseFrame == Time.frameCount)
                return;

            if (extractionNight != null || campaignEntry != null)
            {
                TickPostMineCampFlow();
                return;
            }

            if (exploration == null || exploration.IsDisposed)
            {
                Exit();
                return;
            }

            var frame = RpgInputAdapter.ReadGameplay();
            if ((frame.Back || RpgInputAdapter.ToggleMenuPressed()) && !exploration.IsDialogueOpen)
            {
                OpenPause();
                return;
            }
            if (exploration.IsDialogueOpen) return;

            if (!float.IsNaN(deltaSeconds) && !float.IsInfinity(deltaSeconds) && deltaSeconds > 0f)
                exploration.StepMovement(frame.Movement, deltaSeconds);
            if (frame.Ring) exploration.TryInteractAtCurrentPosition();
        }

        private void BeginExtractionNight()
        {
            if (disposed || parent == null || extractionNight != null || campaignEntry != null)
                return;
            if (!M06RescuePlanFacts.TryRead(getInt, out M06ReunionRecord? savedPlan) ||
                !savedPlan.HasValue)
                return;

            var next = new M07ExtractionNightHost(
                parent,
                nightExtractionReady: () =>
                    !disposed && extractionNight != null && !extractionNight.IsDisposed,
                taoJiRescuedInScene: TaoJiMetInMineCamp,
                getInt, setInt);
            extractionNight = next;
            if (!next.TryOpen())
            {
                extractionNight = null;
                next.Dispose();
                return;
            }

            // Keep the camp, hero and camera rendered behind the bottom M07
            // panel instead of an empty screen. Freezing hides the camp HUD
            // (district badge, prompt, minimap) so no title overlaps M07.
            exploration?.SetFrozen(true);
            // Lower the camera (still clamped to the camp) so the panel does
            // not cover the hero. The world-map lens shows exactly
            // ReferenceHeight / PixelsPerUnit world units vertically.
            cameraRig?.SetFramingBias(new Vector2(0f,
                -M07BackdropFramingDrop *
                (RpgCameraRig.ReferenceHeight / (float)RpgCameraRig.PixelsPerUnit)));
            RpgInputAdapter.SetUiContext();
        }

        // SCENE_SCRIPT_M06/M07: Tao Ji comes to the gangway and answers the
        // roll call only if the player actually met her in M06, i.e. handed
        // her the letter in the pump room. Read live when the dock roll call
        // is shown and settled.
        private bool TaoJiMetInMineCamp()
        {
            return M06FamilyLetterDeliveryFacts.TryRead(
                    getInt, out M06FamilyLetterDeliverySnapshot letters) &&
                letters.IsHandled(M06FamilyLetterRecipient.TaoJi);
        }

        private void OpenCampaignEntry()
        {
            if (disposed || parent == null || campaignEntry != null)
                return;

            midgameContext ??= new ReturnMidgameFlowContext();
            midgameContext.QiDebtAlreadyKnown = () =>
                M02QiQueDebtFacts.TryRead(getInt, out bool debtKnown) && debtKnown;
            midgameContext.ShenLiPresentAtDock = () =>
                nightTown != null && nightTown.ShenLiOnQuay;
            midgameContext.RealDaybreakObserved = () =>
                nightTown != null && nightTown.RealDaybreakObserved;
            campaignEntry = new ReturnCampaignEntryHost(
                parent, getInt, setInt, midgameContext: midgameContext);
            campaignLedgerShown = false;
            AdvanceCampaignEntry();
        }

        private void AdvanceCampaignEntry()
        {
            if (disposed || campaignEntry == null || campaignEntry.IsDisposed)
                return;
            if (campaignEntry.HasAnyActivePanel)
                return;
            if (campaignEntry.TryOpenOptionalM09NightCrossing())
                return;
            if (campaignEntry.TryOpenNextMainStoryStage())
                return;
            if (!campaignLedgerShown)
            {
                campaignLedgerShown = true;
                if (campaignEntry.TryOpenStoryLedger(Exit))
                    return;
            }
            Exit();
        }

        private void TickPostMineCampFlow()
        {
            if (extractionNight != null)
            {
                M07ExtractionNightView night = extractionNight.ActiveView;
                if (night != null)
                {
                    M07ExtractionStage stage = night.Session.Stage;
                    if (stage == M07ExtractionStage.ReturnVoyage ||
                        stage == M07ExtractionStage.Completed)
                        HideMineCampForVoyage();
                    if (PostMineCampPauseRequested())
                    {
                        OpenPause();
                        return;
                    }
                    SyncPostMineCampAspect();
                    return;
                }
                // M07 hands off only after its voyage home reached the closed
                // roster. A view closed earlier (even after the roll call has
                // committed) exits like an abandoned M07.
                bool completed = extractionNight.IsReturnVoyageCompleted;
                extractionNight.Dispose();
                extractionNight = null;
                if (completed)
                {
                    // The frozen camp backdrop ends with M07.
                    DisposeMineCampWorld();
                    OpenCampaignEntry();
                }
                else
                {
                    Exit();
                }
                return;
            }

            if (campaignEntry != null)
            {
                if (!campaignEntry.HasAnyActivePanel)
                {
                    AdvanceCampaignEntry();
                    return;
                }
                if (PostMineCampPauseRequested())
                {
                    OpenPause();
                    return;
                }
                SyncPostMineCampAspect();
            }
        }

        public bool OpenPause()
        {
            if (disposed || parent == null || pause != null)
                return false;
            bool inPostMineCamp = extractionNight != null || campaignEntry != null;
            if (inPostMineCamp)
            {
                bool hasPanel = extractionNight?.ActiveView != null ||
                    (campaignEntry != null && campaignEntry.HasAnyActivePanel);
                if (!hasPanel)
                    return false;
            }
            else if (exploration == null || exploration.IsDisposed || exploration.IsDialogueOpen)
            {
                return false;
            }

            pauseFromGameplay = !inPostMineCamp && RpgInputAdapter.IsGameplayContextActive;
            EventSystem events = EventSystem.current;
            pauseSelection = events != null ? events.currentSelectedGameObject : null;
            float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            pause = new RpgStoryPauseView(parent, aspect, ResumeFromPause, Exit);
            RpgInputAdapter.SetUiContext();
            return true;
        }

        private static bool PostMineCampPauseRequested() =>
            RpgInputAdapter.ToggleMenuPressed() || UiCancelPressed();

        private static bool UiCancelPressed()
        {
            EventSystem events = EventSystem.current;
            if (events == null)
                return false;
            var module = events.currentInputModule as InputSystemUIInputModule;
            return module != null && module.cancel != null && module.cancel.action != null &&
                module.cancel.action.WasPressedThisFrame();
        }

        // The boat has left the pier: the camp map, its props and the frozen
        // hero stop rendering behind M07's sea. They stay alive (hidden) and
        // are disposed with the rest of the camp when M07 ends.
        private void HideMineCampForVoyage()
        {
            if (campHiddenForVoyage || exploration == null || exploration.IsDisposed)
                return;
            campHiddenForVoyage = true;
            GameObject world = exploration.ChunkRenderer?.RootObject;
            if (world != null)
                world.SetActive(false);
        }

        private void SyncPostMineCampAspect()
        {
            float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            if (Mathf.Approximately(aspect, layoutAspect))
                return;
            layoutAspect = aspect;
            extractionNight?.ActiveView?.LayoutForViewportAspect(aspect);
            campaignEntry?.MidgameHub?.ActiveWorkshopHost?.ActiveView?.LayoutForViewportAspect(aspect);
            campaignEntry?.MidgameHub?.ActiveNightCrossingHost?.ActiveView?.LayoutForViewportAspect(aspect);
            campaignEntry?.CommandHub?.LedgerHost?.ActiveView?.LayoutForViewportAspect(aspect);
        }

        private void DisposeMineCampWorld()
        {
            pause?.Dispose();
            pause = null;
            pauseSelection = null;
            cameraRig?.Dispose();
            if (cameraRig != null) DestroyOwned(cameraRig);
            cameraRig = null;
            exploration?.Dispose();
            exploration = null;
            campHiddenForVoyage = false;
            if (cameraFrame != null) DestroyOwned(cameraFrame);
            cameraFrame = null;
        }

        private void ResumeFromPause()
        {
            if (disposed || pause == null) return;
            pause.Dispose();
            pause = null;
            resumedPauseFrame = Time.frameCount;
            if (pauseFromGameplay)
                RpgInputAdapter.SetGameplayContext();
            else
                RpgInputAdapter.SetUiContext();
            EventSystem events = EventSystem.current;
            if (events != null && pauseSelection != null && pauseSelection.activeInHierarchy)
                events.SetSelectedGameObject(pauseSelection);
            pauseSelection = null;
        }

        public void Exit()
        {
            if (disposed) return;
            Action completed = onExit;
            onExit = null;
            Dispose();
            completed?.Invoke();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            extractionNight?.Dispose();
            extractionNight = null;
            campaignEntry?.Dispose();
            campaignEntry = null;
            campaignLedgerShown = false;
            DisposeMineCampWorld();
            if (ownsGameplayContext)
            {
                RpgInputAdapter.SetEntryContext();
                ownsGameplayContext = false;
            }
            onExit = null;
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
