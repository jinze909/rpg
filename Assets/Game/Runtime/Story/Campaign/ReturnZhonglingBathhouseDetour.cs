using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    /// <summary>
    /// ST-03 ("第三声钟") in its scripted window: after M02, before the walk
    /// to Lu Jun's camp (STORY_OUTLINE.md, M02 "独立窗口"), word comes from
    /// Zhongling that He Di's bathhouse has been shut for half a year and
    /// someone keeps leaving notes in her late master's hand. Going plays
    /// the whole tale at Zhongling by night and reads how the bathhouse
    /// ended; not going leaves the notes unanswered. Nothing is written
    /// here: the ST-03 host saves the chosen plan, and that is the only
    /// fact this detour can lead to.
    /// The care-home interview, the safe route down, the trial night and the
    /// transport budget are each walked through on the scene's own pages
    /// (PROVISIONAL: no Zhongling map yet, so being there stands in for them).
    /// </summary>
    public sealed class ReturnZhonglingBathhouseDetour : IDisposable
    {
        public const string HeadingKey = "st03.zhongling.word.heading";
        public const string BodyKey = "st03.zhongling.word.body";
        public const string GoKey = "st03.zhongling.word.go";
        public const string SkipKey = "st03.zhongling.word.skip";
        public const string EndingHeadingKey = "st03.bathhouse.title.third_bell";
        public const string EndingSubsidizedKey = "st03.bathhouse.ending.subsidized";
        public const string EndingElderBackroomKey = "st03.bathhouse.ending.elder_backroom";
        public const string EndingSellKey = "st03.bathhouse.ending.sell";
        public const string EndingCloseKey = "st03.zhongling.ending.close";
        /// <summary>Card choice that goes to Zhongling.</summary>
        public const int GoChoice = 0;
        /// <summary>Card choice that leaves the notes unanswered and goes on to Lu Jun.</summary>
        public const int SkipChoice = 1;

        private readonly Transform parent;
        private readonly Func<string, int> read;
        private readonly ReturnRegionalStoriesHubHost regional;
        private Action finished;
        private RpgStoryChoiceCardView card;
        private ST03ZhonglingNightBackdrop night;
        private Canvas nightCanvas;
        private bool atZhongling;
        private bool ending;
        private bool disposed;

        public RpgStoryChoiceCardView Card => card != null && !card.IsDisposed ? card : null;
        public ST03BathhouseView ActiveView => regional.ActiveST03Host?.ActiveView;
        public ReturnRegionalStoriesHubHost Regional => regional;
        public ST03ZhonglingNightBackdrop Night => night != null && !night.IsDisposed ? night : null;
        public bool AtZhongling => atZhongling;
        public bool ShowingEnding => ending && Card != null;
        public bool IsActive => !disposed && (Card != null || ActiveView != null);
        /// <summary>Runs as the player sets off for Zhongling.</summary>
        internal Action LeavingTown { get; set; }

        private ReturnZhonglingBathhouseDetour(Transform parent, Func<string, int> read,
            Action<string, int> write, Action finished)
        {
            this.parent = parent;
            this.read = read;
            this.finished = finished;
            Func<bool> there = () => atZhongling && !disposed;
            regional = new ReturnRegionalStoriesHubHost(parent, new ReturnRegionalStoriesHubContext
            {
                AtZhonglingBathhouse = there,
                CareHomeInterviewReady = there,
                SafeRouteReady = there,
                TrialNightReady = there,
                TransportBudgetReady = there
            }, read, write);
        }

        /// <summary>Shows the word from Zhongling while ST-03 can still be played;
        /// otherwise returns null and the opening goes straight on.
        /// <paramref name="finished"/> runs once, when the player goes on to M03.</summary>
        /// <summary>True while this tale can still be played (nothing
        /// settled, no torn record), as the regional hub reads it.</summary>
        public static bool Offered(Transform parent, Func<string, int> read, Action<string, int> write)
        {
            if (parent == null || read == null || write == null)
                return false;
            using (var regional = new ReturnRegionalStoriesHubHost(parent,
                       new ReturnRegionalStoriesHubContext(), read, write))
                return regional.IsStoryAvailable(ReturnRegionalStoryId.ST03Bathhouse);
        }

        /// <summary>Sets off at once, with no word card: the player already
        /// chose this trip elsewhere (the M02 side-trip card). Returns null
        /// when the tale cannot be played, or when it could not open and has
        /// already gone on (<paramref name="finished"/> has then run).</summary>
        internal static ReturnZhonglingBathhouseDetour TryGo(Transform parent, Func<string, int> read,
            Action<string, int> write, Action finished, Action leavingTown)
        {
            if (finished == null || !Offered(parent, read, write))
                return null;
            var detour = new ReturnZhonglingBathhouseDetour(parent, read, write, finished);
            detour.LeavingTown = leavingTown;
            detour.GoToZhongling();
            return detour.disposed ? null : detour;
        }

        public static ReturnZhonglingBathhouseDetour TryOffer(Transform parent, Func<string, int> read,
            Action<string, int> write, Action finished)
        {
            if (parent == null || read == null || write == null || finished == null)
                return null;
            var detour = new ReturnZhonglingBathhouseDetour(parent, read, write, finished);
            if (!detour.regional.IsStoryAvailable(ReturnRegionalStoryId.ST03Bathhouse))
            {
                detour.regional.Dispose();
                return null;
            }
            detour.card = new RpgStoryChoiceCardView(parent, HeadingKey, BodyKey,
                (GoKey, detour.GoToZhongling), (SkipKey, detour.GoOn))
            {
                LargePortraitChoiceTargets = true
            };
            detour.Tick(0f);
            return detour;
        }

        private void GoToZhongling()
        {
            if (disposed || atZhongling) return;
            card?.Dispose();
            card = null;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            Action leaving = LeavingTown;
            LeavingTown = null;
            leaving?.Invoke();
            atZhongling = true;
            if (!regional.TryOpenStory(ReturnRegionalStoryId.ST03Bathhouse) || ActiveView == null)
            {
                Debug.LogWarning("ST-03 could not open at Zhongling; going on to M03.");
                GoOn();
                return;
            }
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(ActiveView.Panel);
            RpgInputAdapter.SetUiContext();
            Tick(0f);
        }

        /// <summary>Keeps Zhongling's night under whichever panel is up and
        /// reads how the bathhouse ended once the plan is saved.</summary>
        public void Tick(float deltaTime)
        {
            if (disposed) return;
            if (atZhongling && !ending && ActiveView == null)
            {
                bool settled = regional.IsStorySettled(ReturnRegionalStoryId.ST03Bathhouse);
                regional.CloseActiveStory();
                if (settled)
                    ShowEnding();
                else
                {
                    // The scene went without a saved plan: go on rather
                    // than leave the opening waiting on nothing.
                    GoOn();
                    return;
                }
            }
            RectTransform panel = ActiveView != null ? ActiveView.Panel : Card?.Panel;
            Canvas canvas = panel != null ? panel.GetComponentInParent<Canvas>() : null;
            if (canvas != nightCanvas || (canvas != null && Night == null))
            {
                night?.Dispose();
                night = null;
                nightCanvas = canvas;
                if (canvas != null)
                    night = new ST03ZhonglingNightBackdrop(canvas);
            }
        }

        private void ShowEnding()
        {
            ending = true;
            string body = EndingSubsidizedKey;
            if (ST03BathhouseFacts.TryRead(read, out ST03BathhouseRecord? saved) && saved.HasValue)
            {
                if (saved.Value.Choice == ST03BathhouseChoice.ElderRunLaundryBackroom)
                    body = EndingElderBackroomKey;
                else if (saved.Value.Choice == ST03BathhouseChoice.SellAndRelocateToCareHome)
                    body = EndingSellKey;
            }
            card = new RpgStoryChoiceCardView(parent, EndingHeadingKey, body, (EndingCloseKey, GoOn))
            {
                LargePortraitChoiceTargets = true
            };
            RpgInputAdapter.SetUiContext();
        }

        private void GoOn()
        {
            if (disposed) return;
            Action next = finished;
            finished = null;
            Dispose();
            next?.Invoke();
        }

        /// <summary>The card or the scene was destroyed from outside: go on
        /// to M03 rather than leave the opening waiting on nothing.</summary>
        internal void GoOnIfLost()
        {
            if (!disposed && Card == null && ActiveView == null && !(atZhongling && !ending))
                GoOn();
        }

        internal void LayoutForViewportAspect(float aspect)
        {
            Card?.LayoutForViewportAspect(aspect);
            ActiveView?.LayoutForViewportAspect(aspect);
        }

        /// <summary>Teardown of the owning opening: its children are being
        /// destroyed with it, so only drop the references here.</summary>
        internal void Abandon()
        {
            if (disposed) return;
            disposed = true;
            finished = null;
            LeavingTown = null;
            night?.Dispose();
            night = null;
            card?.Dispose();
            card = null;
            regional.Dispose();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            finished = null;
            LeavingTown = null;
            night?.Dispose();
            night = null;
            nightCanvas = null;
            card?.Dispose();
            card = null;
            regional.Dispose();
        }
    }
}
