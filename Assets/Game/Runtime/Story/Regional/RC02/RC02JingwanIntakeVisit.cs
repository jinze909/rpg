using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// RC-02 ("借来的名字") on the live Jingwan quay (SCENE_SCRIPT_RC02 一–四).
    /// Once Ruiya's name is matched, Yi Lei goes back to the intake window,
    /// where a man holding an old woman's elbow says he is Zheng Yuan. The
    /// window plays the three checks in the existing RC-02 view and sends
    /// them home ("come back tomorrow"); at his shack by the net racks the
    /// player hears who he is, and staying to ask why she never said so is
    /// what makes Shi Leng willing to be adopted under his own name. Back at
    /// the window the view opens at the desk: expose, pass by exception, or
    /// adopt. A naming that does not happen ends the sitting for another day.
    ///
    /// The window, the night and his willingness are in-memory scene events
    /// of this arrival (a Continue plays them again). Only the settled
    /// resolution writes, through RC02ZhengYuanHost.
    /// </summary>
    public sealed class RC02JingwanIntakeVisit : IDisposable
    {
        public const string WindowStop = RpgJingwanQuayPlace.IntakeWindowStop;
        public const string ShackStop = RpgJingwanQuayPlace.ShackStop;

        public const string WindowEmptyKey = "rc02.jingwan.window.empty";
        public const string WindowTomorrowKey = "rc02.jingwan.window.tomorrow";
        public const string WindowClosedKey = "rc02.jingwan.window.closed";
        public const string SettledKey = "rc02.jingwan.settled";
        public const string ShackHeadingKey = "rc02.zheng_yuan.title.shack";
        public const string ShackShutKey = "rc02.jingwan.shack.shut";
        public const string ShackNightKey = "rc02.jingwan.shack.night";
        public const string WhoKey = "rc02.zheng_yuan.choice.who";
        public const string RoofKey = "rc02.jingwan.shack.ask_roof";
        public const string KnowsKey = "rc02.jingwan.shack.ask_knows";
        public const string ConfessionKey = "rc02.jingwan.shack.confession";
        public const string AfterKey = "rc02.jingwan.shack.after";
        public const string WhyKey = "rc02.jingwan.shack.ask_why";
        public const string WhyAnswerKey = "rc02.jingwan.shack.why";
        public const string GoKey = "rc02.jingwan.shack.go";
        public const string QuietKey = "rc02.jingwan.shack.quiet";
        public const string CloseKey = M10JingwanArrival.CloseKey;

        private readonly Transform parent;
        private readonly Func<bool> live;
        private readonly Func<string> stopHere;
        private readonly Func<bool> nameMatched;
        private readonly RC02ZhengYuanHost host;
        private Action<IRpgCampaignStopView> relayout;
        private RpgStoryChoiceCardView card;
        private bool sentHome, confessionHeard, willing;
        private bool disposed;

        /// <param name="live">This visit's arrival is current and the player is on the quay.</param>
        /// <param name="stopHere">The quay stop the player stands at, or null.</param>
        /// <param name="nameMatched">Ruiya's name was matched at Yi Lei's bench (she is free for the window).</param>
        public RC02JingwanIntakeVisit(Transform parent, Func<string, int> getInt, Action<string, int> setInt,
            Func<bool> live, Func<string> stopHere, Func<bool> nameMatched)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.parent = parent;
            if (getInt == null) throw new ArgumentNullException(nameof(getInt));
            if (setInt == null) throw new ArgumentNullException(nameof(setInt));
            this.live = live ?? throw new ArgumentNullException(nameof(live));
            this.stopHere = stopHere ?? throw new ArgumentNullException(nameof(stopHere));
            this.nameMatched = nameMatched ?? throw new ArgumentNullException(nameof(nameMatched));
            host = new RC02ZhengYuanHost(parent, () => AtIntakeDesk,
                () => getInt(RC05ThirdSquadFacts.RealZhengYuanVerifiedKey) != 0,
                () => ShiLengWillingForAdoption, getInt, setInt);
        }

        private bool Live => !disposed && live();
        private bool At(string stop) => Live && stopHere() == stop;

        /// <summary>Yi Lei sits at the intake window (after the bench, in this arrival).</summary>
        public bool YiLeiAtWindow => Live && nameMatched();
        public bool AtIntakeDesk => YiLeiAtWindow && At(WindowStop);
        /// <summary>The window sent them home: Shi Leng and the old woman are at the shack.</summary>
        public bool SentHome => Live && sentHome;
        public bool RoofConfessionHeard => Live && confessionHeard;
        public bool ShiLengWillingForAdoption => Live && willing;
        public bool IsSettled => host.IsResolved;

        public RpgStoryChoiceCardView ActiveCard => card != null && !card.IsDisposed ? card : null;
        public RC02ZhengYuanView ActiveView => host.ActiveView;
        public RC02ZhengYuanHost Host => host;

        internal void Bind(RpgCampaignRoute route)
        {
            if (route == null) throw new ArgumentNullException(nameof(route));
            relayout = view => route.Hud.RefreshCaseLayout(view);
            route.BindStop(WindowStop, "rc02.jingwan.stop.window", () => Live, () => Open(WindowStop));
            route.BindStop(ShackStop, "rc02.jingwan.stop.shack", () => Live, () => Open(ShackStop));
        }

        /// <summary>Opens the stop the player stands at (null elsewhere).</summary>
        public IRpgCampaignStopView Open(string stop)
        {
            if (!At(stop) || ActiveCard != null || ActiveView != null)
                return null;
            return stop == WindowStop ? OpenWindow() : stop == ShackStop ? ShackCard() : null;
        }

        // ------------------------------------------------------------ window

        private IRpgCampaignStopView OpenWindow()
        {
            if (IsSettled)
                return Card(null, SettledKey, (CloseKey, CloseCard));
            if (!YiLeiAtWindow)
                return Card(null, WindowEmptyKey, (CloseKey, CloseCard));
            if (sentHome && !confessionHeard)
                return Card(null, WindowTomorrowKey, (CloseKey, CloseCard));
            bool opened = sentHome
                ? host.TryOpen(PlayTheNight, () => { })
                : host.TryOpen(fresh => true, () => sentHome = true);
            if (!opened || ActiveView == null)
                return Card(null, WindowClosedKey, (CloseKey, CloseCard));
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(ActiveView.Panel);
            RpgInputAdapter.SetUiContext();
            return ActiveView;
        }

        // The window's checks and the night at the shack, already played.
        private bool PlayTheNight(RC02ZhengYuanSession session) =>
            session.TryCompleteIntakeCheck(RC02IntakeChecks.UpperLeftToothCheck) &&
            session.TryCompleteIntakeCheck(RC02IntakeChecks.BattleFlankQuestion) &&
            session.TryCompleteIntakeCheck(RC02IntakeChecks.DominantHandQuestion) &&
            confessionHeard && session.TryHearRoofConfession();

        // ------------------------------------------------------------ shack

        private IRpgCampaignStopView ShackCard()
        {
            if (!sentHome || IsSettled)
                return Card(ShackHeadingKey, ShackShutKey, (CloseKey, CloseCard));
            if (!confessionHeard)
                return Card(ShackHeadingKey, ShackNightKey, true,
                    (WhoKey, Confess), (RoofKey, Confess), (KnowsKey, Confess));
            if (!willing)
                return Card(ShackHeadingKey, AfterKey, (WhyKey, AskWhy), (GoKey, CloseCard));
            return Card(ShackHeadingKey, QuietKey, (CloseKey, CloseCard));
        }

        // Every question at the door leads to who he is.
        private void Confess()
        {
            if (!At(ShackStop) || !sentHome) return;
            confessionHeard = true;
            Settle(ConfessionKey);
        }

        private void AskWhy()
        {
            if (!At(ShackStop) || !confessionHeard) return;
            willing = true;
            Settle(WhyAnswerKey);
        }

        // ------------------------------------------------------------ cards

        private RpgStoryChoiceCardView Card(string heading, string body, params (string, Action)[] choices) =>
            Card(heading, body, false, choices);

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

        private void Settle(string body)
        {
            RpgStoryChoiceCardView open = ActiveCard;
            if (open == null) return;
            open.ShowOutcome(body, CloseKey, CloseCard);
            relayout?.Invoke(open);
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
            host.Dispose();
            relayout = null;
        }
    }
}
