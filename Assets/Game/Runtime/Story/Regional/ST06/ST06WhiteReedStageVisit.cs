using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// ST-06 ("旧铺的新招牌") on the west road (SCENE_SCRIPT_ST06 一–六).
    /// Qiaoxi's old well was filled in and the touring stage on White Reed
    /// Plain stands on it. After the troupe has moved on, Tao Ji stands in
    /// front of the empty stage. Stopping there shows the filled-in well;
    /// going with her opens the existing ST06TaoJiHomecomingView through the
    /// regional host (the broken chair at the old shop, owning up, the
    /// welcome supper). Once it is saved, the panel ends by the stage, as
    /// the script does, and Tao Ji is no longer on the road.
    ///
    /// The view's steps are the player's acts at the Tao family shop, so its
    /// scene proof holds while the player stands at the stage. Provisional
    /// (2026-12-17, see SCENE_SCRIPT_ST06 暂定): the story opens only on the
    /// west road before the M09 berth table; walking the two new bridges is
    /// told on the gate card, not walked.
    /// </summary>
    public sealed class ST06WhiteReedStageVisit : IDisposable
    {
        public const string StageStop = RpgCampaignRoute.TroupeStop;

        public const string StopLabelKey = "st06.white_reed.stop.stage";
        public const string HeadingKey = "st06.white_reed.well.heading";
        public const string WellBodyKey = "st06.white_reed.well.body";
        /// <summary>She came home on the receiver vessel: the player did not
        /// see her fix the rudder (SCENE_SCRIPT_ST06 一·未同船).</summary>
        public const string WellStrangerBodyKey = "st06.white_reed.well.body_stranger";
        public const string GoWithHerKey = "st06.white_reed.well.go_with_her";
        public const string NotNowKey = "st06.white_reed.well.not_now";
        public const string EndingHeadingKey = "st06.taoji_homecoming.title.stage";
        public const string EndingBodyKey = "st06.taoji_homecoming.stage.body";
        public const string CloseKey = M10JingwanArrival.CloseKey;

        // PLACEHOLDER (ART_REVIEW_REQUIRED): the harbor repairer's sprite
        // stands in for Tao Ji until she has her own. She waits on the plain
        // beside the stage alcove, where the well was.
        internal static readonly Vector2 TaoJiSpot = new Vector2(20.3f, 22.6f);

        private readonly Transform parent;
        private readonly Func<string, int> getInt;
        private readonly Func<bool> live;
        private readonly Func<string> stopHere;
        private readonly ReturnRegionalStoriesHubHost regional;
        private Action<IRpgCampaignStopView> present;
        private RpgStoryChoiceCardView card;
        private StopPanel panel;
        private bool disposed;

        /// <param name="live">This visit's arrival is current and the player is on the road.</param>
        /// <param name="stopHere">The road stop the player stands at, or null.</param>
        public ST06WhiteReedStageVisit(Transform parent, Func<string, int> getInt,
            Action<string, int> setInt, Func<bool> live, Func<string> stopHere)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            if (setInt == null) throw new ArgumentNullException(nameof(setInt));
            this.live = live ?? throw new ArgumentNullException(nameof(live));
            this.stopHere = stopHere ?? throw new ArgumentNullException(nameof(stopHere));
            regional = new ReturnRegionalStoriesHubHost(parent, new ReturnRegionalStoriesHubContext
            {
                TaoJiAtWoodshop = () => AtStage,
                ST06Completed = ShowEnding
            }, getInt, setInt);
        }

        private bool Live => !disposed && live();

        /// <summary>In front of the stage on White Reed Plain, where the well was.</summary>
        public bool AtStage => Live && stopHere() == StageStop;
        public bool IsSettled => regional.IsStorySettled(ReturnRegionalStoryId.ST06TaoJiHomecoming);
        /// <summary>Tao Ji came home from Red Salt and nothing of ST-06 is saved yet.</summary>
        public bool Offered => Live && regional.IsStoryAvailable(ReturnRegionalStoryId.ST06TaoJiHomecoming);
        /// <summary>Tao Ji stands by the stage while her homecoming is open or on screen.</summary>
        public bool TaoJiByTheStage => Offered || (Live && HasOpenPanel);

        /// <summary>She came home at the rudder of the player's vessel.</summary>
        public bool SameBoat => M07ExtractionFacts.TryReadReturnVoyage(getInt, out M07ReturnVoyageOutcome voyage) &&
            voyage == M07ReturnVoyageOutcome.PlayedWithTaoJiAtRudder;

        public RpgStoryChoiceCardView ActiveCard => card != null && !card.IsDisposed ? card : null;
        public ST06TaoJiHomecomingView ActiveView => regional.ActiveST06Host?.ActiveView;
        public bool HasOpenPanel => ActiveCard != null || ActiveView != null;
        public ReturnRegionalStoriesHubHost Regional => regional;

        internal void Bind(RpgCampaignRoute route)
        {
            if (route == null) throw new ArgumentNullException(nameof(route));
            present = view => route.Hud.PresentCase(view);
            route.BindStop(StageStop, StopLabelKey, () => Offered, () => Open(StageStop));
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            route.AddFigure("Tao Ji", art != null ? art.HarborRepairer : null,
                TaoJiSpot, Vector2Int.right, 6, () => TaoJiByTheStage);
        }

        /// <summary>Opens the filled-in well at the stage (null elsewhere).</summary>
        public IRpgCampaignStopView Open(string stop)
        {
            if (stop != StageStop || !AtStage || !Offered || HasOpenPanel)
                return null;
            RpgStoryChoiceCardView opened = Card(HeadingKey, SameBoat ? WellBodyKey : WellStrangerBodyKey, true,
                (GoWithHerKey, GoWithHer), (NotNowKey, CloseCard));
            panel = new StopPanel { Current = opened };
            return panel;
        }

        /// <summary>Home with her: the ST-06 story replaces the well card.</summary>
        private void GoWithHer()
        {
            StopPanel holder = panel;
            if (!AtStage || holder == null ||
                !regional.TryOpenStory(ReturnRegionalStoryId.ST06TaoJiHomecoming))
                return;
            ST06TaoJiHomecomingView view = ActiveView;
            if (view == null)
            {
                regional.CloseActiveStory();
                return;
            }
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(view.Panel);
            holder.Current = view;
            CloseCard();
            present?.Invoke(holder);
            RpgInputAdapter.SetUiContext();
        }

        // The homecoming is saved and its view has closed: by the stage,
        // before the player walks on (SCENE_SCRIPT_ST06 六).
        private void ShowEnding()
        {
            StopPanel holder = panel;
            if (!Live || holder == null || !IsSettled)
                return;
            RpgStoryChoiceCardView ending = Card(EndingHeadingKey, EndingBodyKey, false, (CloseKey, CloseCard));
            holder.Current = ending;
            present?.Invoke(holder);
        }

        private RpgStoryChoiceCardView Card(string heading, string body, bool tall, params (string, Action)[] choices)
        {
            CloseCard();
            card = new RpgStoryChoiceCardView(parent, heading, body, choices)
            {
                Tall = tall,
                LargePortraitChoiceTargets = true
            };
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(card.Panel);
            RpgInputAdapter.SetUiContext();
            return card;
        }

        private void CloseCard()
        {
            RpgStoryChoiceCardView closing = card;
            card = null;
            closing?.Dispose();
        }

        public void LayoutForViewportAspect(float aspect)
        {
            ActiveCard?.LayoutForViewportAspect(aspect);
            ActiveView?.LayoutForViewportAspect(aspect);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            CloseCard();
            regional.Dispose();
            panel = null;
            present = null;
        }

        /// <summary>
        /// The panel the road holds open at the stage: the well card, then
        /// the ST-06 story, then the ending by the stage.
        /// </summary>
        private sealed class StopPanel : IRpgCampaignStopView
        {
            public IRpgCampaignStopView Current;
            public RectTransform Panel => Current?.Panel;
            public bool IsDisposed => Current == null || Current.IsDisposed;
            public void LayoutForViewportAspect(float aspect) => Current?.LayoutForViewportAspect(aspect);
        }
    }
}
