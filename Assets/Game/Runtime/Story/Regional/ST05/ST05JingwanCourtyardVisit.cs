using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// ST-05 ("两扇门的乔迁宴") on the live Jingwan quay (SCENE_SCRIPT_ST05
    /// 一–三). The courtyard gate of doors 17 and 18 stands on the quay's
    /// house row. Stopping there shows the crowd at the gate; going in opens
    /// the existing ST05TwoDoorsView through the regional host, which plays
    /// the bed on the stairs, the flea market, the supper and Cheng Wu's
    /// letter, and writes the household and his own decision. When he has
    /// decided, the panel shows how it ended before the player walks on.
    ///
    /// The view's steps are the player's acts in the courtyard, so its
    /// scene proofs hold while the player stands at the gate. Provisional
    /// (2026-12-17, see SCENE_SCRIPT_ST05 暂定): sending the bed back is
    /// paid by the couple, as the choice says; trying one shared room is
    /// open as their joint choice, the table having settled money, keys
    /// and time first. A household saved without Cheng Wu's decision
    /// reopens at the letter.
    /// </summary>
    public sealed class ST05JingwanCourtyardVisit : IDisposable
    {
        public const string CourtyardStop = RpgJingwanQuayPlace.CourtyardStop;

        public const string StopLabelKey = "st05.jingwan.stop.courtyard";
        public const string HeadingKey = "st05.jingwan.gate.heading";
        public const string GateBodyKey = "st05.jingwan.gate.body";
        public const string LetterBodyKey = "st05.jingwan.gate.letter";
        public const string GoInKey = "st05.jingwan.gate.go_in";
        public const string NotNowKey = "st05.jingwan.gate.not_now";
        public const string ClosedKey = "st05.jingwan.gate.closed";
        public const string StayedKey = "st05.jingwan.settled.stayed";
        public const string LeftKey = "st05.jingwan.settled.left";
        public const string EndingStaysKey = "st05.two_doors.ending.stays";
        public const string EndingLeavesKey = "st05.two_doors.ending.leaves";
        public const string CloseKey = M10JingwanArrival.CloseKey;

        private readonly Transform parent;
        private readonly Func<string, int> getInt;
        private readonly Func<bool> live;
        private readonly Func<string> stopHere;
        private readonly ReturnRegionalStoriesHubHost regional;
        private Action<IRpgCampaignStopView> present;
        private RpgStoryChoiceCardView card;
        private StopPanel panel;
        private bool disposed;

        /// <param name="live">This visit's arrival is current and the player is on the quay.</param>
        /// <param name="stopHere">The quay stop the player stands at, or null.</param>
        public ST05JingwanCourtyardVisit(Transform parent, Func<string, int> getInt,
            Action<string, int> setInt, Func<bool> live, Func<string> stopHere)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            if (setInt == null) throw new ArgumentNullException(nameof(setInt));
            this.live = live ?? throw new ArgumentNullException(nameof(live));
            this.stopHere = stopHere ?? throw new ArgumentNullException(nameof(stopHere));
            Func<bool> here = () => AtJingwanCourtyard;
            regional = new ReturnRegionalStoriesHubHost(parent, new ReturnRegionalStoriesHubContext
            {
                AtJingwanCourtyard = here,
                ReturnHaulageFeePaid = here,
                MarketGiftsTested = here,
                CourtyardResolved = here,
                PartnersHeard = here,
                MutualTrialConsent = here,
                ChengJobTermsReady = here,
                ST05Completed = ShowEnding
            }, getInt, setInt);
        }

        private bool Live => !disposed && live();

        /// <summary>At the courtyard gate of doors 17 and 18.</summary>
        public bool AtJingwanCourtyard => Live && stopHere() == CourtyardStop;
        public bool IsSettled => regional.IsStorySettled(ReturnRegionalStoryId.ST05TwoDoors);
        /// <summary>ST-05 can still be played (not settled, facts readable).</summary>
        public bool IsOpen => Live && regional.IsStoryAvailable(ReturnRegionalStoryId.ST05TwoDoors);
        /// <summary>Cheng Wu took the survey job: he is no longer at his window.</summary>
        public bool ChengWuAway => Assignment == ST05ChengAssignment.AcceptOutsideSurvey;

        private ST05ChengAssignment? Assignment =>
            ST05TwoDoorsFacts.TryRead(getInt, out ST05TwoDoorsOutcome? saved) && saved.HasValue
                ? saved.Value.Assignment : null;

        /// <summary>The household is saved and only Cheng Wu's letter is left.</summary>
        private bool HouseholdSaved =>
            ST05TwoDoorsFacts.TryRead(getInt, out ST05TwoDoorsOutcome? saved) && saved.HasValue &&
            !saved.Value.Assignment.HasValue;

        public RpgStoryChoiceCardView ActiveCard => card != null && !card.IsDisposed ? card : null;
        public ST05TwoDoorsView ActiveView => regional.ActiveST05Host?.ActiveView;
        public ReturnRegionalStoriesHubHost Regional => regional;

        internal void Bind(RpgCampaignRoute route)
        {
            if (route == null) throw new ArgumentNullException(nameof(route));
            present = view => route.Hud.PresentCase(view);
            route.BindStop(CourtyardStop, StopLabelKey, () => Live, () => Open(CourtyardStop));
        }

        /// <summary>Opens the gate card at the courtyard (null elsewhere).</summary>
        public IRpgCampaignStopView Open(string stop)
        {
            if (stop != CourtyardStop || !AtJingwanCourtyard || ActiveCard != null || ActiveView != null)
                return null;
            RpgStoryChoiceCardView opened;
            if (IsSettled)
                opened = Card(HeadingKey, ChengWuAway ? LeftKey : StayedKey, (CloseKey, CloseCard));
            else if (!IsOpen)
                opened = Card(HeadingKey, ClosedKey, (CloseKey, CloseCard));
            else
                opened = Card(HeadingKey, HouseholdSaved ? LetterBodyKey : GateBodyKey,
                    (GoInKey, GoIn), (NotNowKey, CloseCard));
            panel = new StopPanel { Current = opened };
            return panel;
        }

        /// <summary>Into the courtyard: the ST-05 story replaces the gate card.</summary>
        private void GoIn()
        {
            StopPanel holder = panel;
            if (!AtJingwanCourtyard || holder == null ||
                !regional.TryOpenStory(ReturnRegionalStoryId.ST05TwoDoors))
                return;
            ST05TwoDoorsView view = ActiveView;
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

        // Cheng Wu has decided and the story's view has closed: show how it
        // ended, with the way back to the quay.
        private void ShowEnding()
        {
            StopPanel holder = panel;
            if (!Live || holder == null || !IsSettled)
                return;
            RpgStoryChoiceCardView ending = Card(HeadingKey,
                ChengWuAway ? EndingLeavesKey : EndingStaysKey, (CloseKey, CloseCard));
            holder.Current = ending;
            present?.Invoke(holder);
        }

        private RpgStoryChoiceCardView Card(string heading, string body, params (string, Action)[] choices)
        {
            CloseCard();
            card = new RpgStoryChoiceCardView(parent, heading, body, choices,
                new RpgStoryChoiceCardOptions { LargePortraitChoiceTargets = true });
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
        /// The panel the quay holds open at the gate: the gate card, then
        /// the ST-05 story, then how it ended.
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
