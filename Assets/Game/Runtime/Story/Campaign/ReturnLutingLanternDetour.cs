using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    /// <summary>
    /// ST-02 ("河面上两盏头灯") in its scripted window: after M02, before the
    /// walk to Lu Jun's camp (STORY_OUTLINE.md, M02 "独立窗口"), word comes
    /// from Luting that both lantern workshops want the player to buy the
    /// same batch of frames on the eve of the festival. Going plays the
    /// whole river tale over Luting's river at night and reads how the
    /// festival ended; not going misses this year's festival. Nothing is
    /// written here: the ST-02 host saves the outcome at the old lock, and
    /// that is the only fact this detour can lead to.
    /// </summary>
    public sealed class ReturnLutingLanternDetour : IDisposable
    {
        public const string HeadingKey = "st02.luting.word.heading";
        public const string BodyKey = "st02.luting.word.body";
        public const string GoKey = "st02.luting.word.go";
        public const string SkipKey = "st02.luting.word.skip";
        public const string EndingHeadingKey = "st02.river_lanterns.title.lead_lanterns";
        public const string EndingBracedKey = "st02.luting.ending.braced";
        public const string EndingDismantledKey = "st02.luting.ending.dismantled";
        public const string EndingCloseKey = "st02.luting.ending.close";
        /// <summary>Card choice that goes to Luting.</summary>
        public const int GoChoice = 0;
        /// <summary>Card choice that misses the festival and goes on to Lu Jun.</summary>
        public const int SkipChoice = 1;

        private readonly Transform parent;
        private readonly Func<string, int> read;
        private readonly ReturnRegionalStoriesHubHost regional;
        private Action finished;
        private RpgStoryChoiceCardView card;
        private ST02LutingRiverBackdrop river;
        private Canvas riverCanvas;
        private bool atLuting;
        private bool ending;
        private bool disposed;

        public RpgStoryChoiceCardView Card => card != null && !card.IsDisposed ? card : null;
        public ST02RiverLanternsView ActiveView => regional.ActiveST02Host?.ActiveView;
        public ReturnRegionalStoriesHubHost Regional => regional;
        public ST02LutingRiverBackdrop River => river != null && !river.IsDisposed ? river : null;
        public bool AtLuting => atLuting;
        public bool ShowingEnding => ending && Card != null;
        public bool IsActive => !disposed && (Card != null || ActiveView != null);
        /// <summary>Runs as the player sets off for Luting.</summary>
        internal Action LeavingTown { get; set; }

        private ReturnLutingLanternDetour(Transform parent, Func<string, int> read,
            Action<string, int> write, Action finished)
        {
            this.parent = parent;
            this.read = read;
            this.finished = finished;
            regional = new ReturnRegionalStoriesHubHost(parent, new ReturnRegionalStoriesHubContext
            {
                AtLutingDock = () => atLuting && !disposed
            }, read, write);
        }

        /// <summary>Shows the word from Luting while ST-02 can still be played;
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
                return regional.IsStoryAvailable(ReturnRegionalStoryId.ST02RiverLanterns);
        }

        /// <summary>Sets off at once, with no word card: the player already
        /// chose this trip elsewhere (the M02 side-trip card). Returns null
        /// when the tale cannot be played, or when it could not open and has
        /// already gone on (<paramref name="finished"/> has then run).</summary>
        internal static ReturnLutingLanternDetour TryGo(Transform parent, Func<string, int> read,
            Action<string, int> write, Action finished, Action leavingTown)
        {
            if (finished == null || !Offered(parent, read, write))
                return null;
            var detour = new ReturnLutingLanternDetour(parent, read, write, finished);
            detour.LeavingTown = leavingTown;
            detour.GoToLuting();
            return detour.disposed ? null : detour;
        }

        public static ReturnLutingLanternDetour TryOffer(Transform parent, Func<string, int> read,
            Action<string, int> write, Action finished)
        {
            if (parent == null || read == null || write == null || finished == null)
                return null;
            var detour = new ReturnLutingLanternDetour(parent, read, write, finished);
            if (!detour.regional.IsStoryAvailable(ReturnRegionalStoryId.ST02RiverLanterns))
            {
                detour.regional.Dispose();
                return null;
            }
            detour.card = new RpgStoryChoiceCardView(parent, HeadingKey, BodyKey,
                (GoKey, detour.GoToLuting), (SkipKey, detour.GoOn))
            {
                LargePortraitChoiceTargets = true
            };
            detour.Tick(0f);
            return detour;
        }

        private void GoToLuting()
        {
            if (disposed || atLuting) return;
            card?.Dispose();
            card = null;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            Action leaving = LeavingTown;
            LeavingTown = null;
            leaving?.Invoke();
            atLuting = true;
            if (!regional.TryOpenStory(ReturnRegionalStoryId.ST02RiverLanterns) || ActiveView == null)
            {
                Debug.LogWarning("ST-02 could not open at Luting; going on to M03.");
                GoOn();
                return;
            }
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(ActiveView.Panel);
            RpgInputAdapter.SetUiContext();
            Tick(0f);
        }

        /// <summary>Keeps the river under whichever panel is up and reads
        /// the festival's end once the tale is saved.</summary>
        public void Tick(float deltaTime)
        {
            if (disposed) return;
            if (atLuting && !ending && ActiveView == null)
            {
                bool settled = regional.IsStorySettled(ReturnRegionalStoryId.ST02RiverLanterns);
                regional.CloseActiveStory();
                if (settled)
                    ShowEnding();
                else
                {
                    // The scene went without a saved outcome: go on rather
                    // than leave the opening waiting on nothing.
                    GoOn();
                    return;
                }
            }
            // Every card and the scene are read over Luting's river at night.
            RectTransform panel = ActiveView != null ? ActiveView.Panel : Card?.Panel;
            Canvas canvas = panel != null ? panel.GetComponentInParent<Canvas>() : null;
            if (canvas != riverCanvas || (canvas != null && River == null))
            {
                river?.Dispose();
                river = null;
                riverCanvas = canvas;
                if (canvas != null)
                    river = new ST02LutingRiverBackdrop(canvas);
                river?.Layout(panel);
            }
            river?.Tick(deltaTime);
        }

        private void ShowEnding()
        {
            ending = true;
            string body = ST02RiverLanternsFacts.TryRead(read, out ST02RiverLanternsRecord? saved) &&
                saved.HasValue && saved.Value.LockRescue == ST02LockRescueMethod.DismantleLanternFrame
                ? EndingDismantledKey
                : EndingBracedKey;
            card = new RpgStoryChoiceCardView(parent, EndingHeadingKey, body, (EndingCloseKey, GoOn))
            {
                Tall = true,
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
            if (!disposed && Card == null && ActiveView == null && !(atLuting && !ending))
                GoOn();
        }

        internal void LayoutForViewportAspect(float aspect)
        {
            Card?.LayoutForViewportAspect(aspect);
            ActiveView?.LayoutForViewportAspect(aspect);
            river?.Layout(ActiveView != null ? ActiveView.Panel : Card?.Panel);
        }

        /// <summary>Teardown of the owning opening: its children are being
        /// destroyed with it, so only drop the references here.</summary>
        internal void Abandon()
        {
            if (disposed) return;
            disposed = true;
            finished = null;
            LeavingTown = null;
            river?.Dispose();
            river = null;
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
            river?.Dispose();
            river = null;
            riverCanvas = null;
            card?.Dispose();
            card = null;
            regional.Dispose();
        }
    }
}
