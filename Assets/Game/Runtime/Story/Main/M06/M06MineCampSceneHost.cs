using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Live M06 mine-camp scene owner entered only after the current M05
    /// arrival and Seran letter choice have been verified. Drives the existing
    /// exploration host from the shared Gameplay input map, owns the single
    /// EchoWell Cinemachine/Pixel Perfect camera for the 96x64 camp, and
    /// hands off settled M06 rescue plans into M07 extraction night and the
    /// post-M07 ReturnCampaignEntryHost.
    /// </summary>
    public sealed class M06MineCampSceneHost : IDisposable
    {
        private readonly Transform parent;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private M06MineCampExplorationHost exploration;
        private RpgCameraRig cameraRig;
        private GameObject cameraFrame;
        private M07ExtractionNightHost extractionNight;
        private ReturnCampaignEntryHost campaignEntry;
        private bool campaignLedgerShown;
        private float layoutAspect;
        private Action onExit;
        private bool disposed;
        private bool ownsGameplayContext;
        private RpgStoryPauseView pause;
        private int resumedPauseFrame = -1;

        public M06MineCampExplorationHost Exploration => exploration;
        public RpgCameraRig CameraRig => cameraRig;
        public M07ExtractionNightHost ActiveExtractionNight => extractionNight;
        public ReturnCampaignEntryHost ActiveCampaignEntry => campaignEntry;
        public bool IsDisposed =>
            disposed || parent == null ||
            (extractionNight == null && campaignEntry == null &&
             (exploration == null || exploration.IsDisposed));

        public M06MineCampSceneHost(
            Transform parent, Camera camera,
            Func<string, int> getInt, Action<string, int> setInt, Action onExit)
        {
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

        public void Tick(float deltaSeconds)
        {
            if (disposed) return;
            if (parent == null)
            {
                Exit();
                return;
            }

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

            if (pause != null || resumedPauseFrame == Time.frameCount)
                return;
            var frame = RpgInputAdapter.ReadGameplay();
            if (frame.Back && !exploration.IsDialogueOpen)
            {
                float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
                pause = new RpgStoryPauseView(parent, aspect, ResumeFromPause, Exit);
                RpgInputAdapter.SetUiContext();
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
                taoJiRescuedInScene: () => false,
                getInt, setInt);
            extractionNight = next;
            if (!next.TryOpen())
            {
                extractionNight = null;
                next.Dispose();
                return;
            }

            DisposeMineCampWorld();
            RpgInputAdapter.SetUiContext();
        }

        private void OpenCampaignEntry()
        {
            if (disposed || parent == null || campaignEntry != null)
                return;

            var midgameContext = new ReturnMidgameFlowContext
            {
                QiDebtAlreadyKnown = () =>
                    M02QiQueDebtFacts.TryRead(getInt, out bool debtKnown) && debtKnown
            };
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
                if (extractionNight.ActiveView != null)
                {
                    SyncPostMineCampAspect();
                    return;
                }
                bool completed = extractionNight.IsCompleted;
                extractionNight.Dispose();
                extractionNight = null;
                if (completed)
                    OpenCampaignEntry();
                else
                    Exit();
                return;
            }

            if (campaignEntry != null)
            {
                if (!campaignEntry.HasAnyActivePanel)
                    AdvanceCampaignEntry();
                else
                    SyncPostMineCampAspect();
            }
        }

        private void SyncPostMineCampAspect()
        {
            float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            if (Mathf.Approximately(aspect, layoutAspect))
                return;
            layoutAspect = aspect;
            extractionNight?.ActiveView?.LayoutForViewportAspect(aspect);
            campaignEntry?.MidgameHub?.ActiveWorkshopHost?.ActiveView?.LayoutForViewportAspect(aspect);
            campaignEntry?.CommandHub?.LedgerHost?.ActiveView?.LayoutForViewportAspect(aspect);
        }

        private void DisposeMineCampWorld()
        {
            pause?.Dispose();
            pause = null;
            cameraRig?.Dispose();
            if (cameraRig != null) DestroyOwned(cameraRig);
            cameraRig = null;
            exploration?.Dispose();
            exploration = null;
            if (cameraFrame != null) DestroyOwned(cameraFrame);
            cameraFrame = null;
        }

        private void ResumeFromPause()
        {
            if (disposed || pause == null) return;
            pause.Dispose();
            pause = null;
            resumedPauseFrame = Time.frameCount;
            RpgInputAdapter.SetGameplayContext();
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
