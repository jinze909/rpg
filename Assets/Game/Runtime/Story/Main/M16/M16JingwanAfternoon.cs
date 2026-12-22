using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    /// <summary>
    /// M16 route C (SCENE_SCRIPT_M16 一, 〔分岔〕): instead of staying in
    /// Linchao, the player takes the boat to Jingwan. The passage is booked
    /// and the ticket goes on the account first, so the boat lands on
    /// another afternoon (a crossing card, not the same second). On the
    /// Jingwan quay the counting house shows the names this voyage really
    /// landed, the ship debt, the next boat and the list still waiting; the
    /// old warehouse is the new street of lodgings and workshop orders. The
    /// evening is spent on the Jingwan quay: Shen Li's workshop is in
    /// Linchao, so she is not there and says no closing line (the stele and
    /// her workshop door cannot be chosen from here).
    ///
    /// PROVISIONAL (2026-12-17, see SCENE_SCRIPT_M16 暂定细节): the stops
    /// speak of the lists without inventing names or counts; the desk
    /// letters are not read on this route; the ticket is narrated, no money
    /// changes hands.
    ///
    /// Owns its cards and the quay map only. The saved record is M16's own
    /// (M16EpilogueFacts) with the Jingwan quay as the standing spot, written
    /// once through an M16EpilogueSession at the evening; nothing is written
    /// before that.
    /// </summary>
    public sealed class M16JingwanAfternoon : IDisposable
    {
        public const string CrossingHeadingKey = "m16.jingwan.crossing.heading";
        public const string CrossingBodyKey = "m16.jingwan.crossing.body";
        public const string LandKey = "m16.jingwan.crossing.land";
        public const string GoalKey = "m16.jingwan.goal";
        public const string ReturnKey = "m16.jingwan.evening";
        public const string CountingHouseLabelKey = "m16.jingwan.stop.counting_house";
        public const string CountingHouseHeadingKey = "m16.jingwan.counting_house.heading";
        public const string CountingHouseBodyKey = "m16.jingwan.counting_house.body";
        public const string NewStreetLabelKey = "m16.jingwan.stop.new_street";
        public const string NewStreetHeadingKey = "m16.jingwan.new_street.heading";
        public const string NewStreetBodyKey = "m16.jingwan.new_street.body";
        public const string EveningHeadingKey = "m16.jingwan.evening.heading";
        public const string EveningBodyKey = "m16.jingwan.evening.body";
        public const string StandKey = "m16.jingwan.evening.stand";
        public const string WalkOnKey = "m16.jingwan.evening.not_yet";
        public const string EndingKey = "m16.jingwan.ending";
        public const string EndKey = "m16.jingwan.ending.close";
        public const string CloseKey = M10JingwanArrival.CloseKey;
        public const string CountingHouseStop = RpgJingwanQuayPlace.RegistryStop;
        public const string NewStreetStop = RpgJingwanQuayPlace.WarehouseStop;

        /// <summary>The sea is clear by afternoon.</summary>
        public const float CrossingFogDensity = 0.1f;

        private readonly Transform parent;
        private readonly Func<string, int> getInt;
        private readonly Action<string, int> setInt;
        private readonly M16AfternoonArrival visit;
        private readonly Action finished;
        private readonly bool shenWilling;
        private readonly M16RespectAgencyTone closingTone;
        private RpgStoryChoiceCardView card;
        private GameObject quayRoot;
        private bool countingHouseVisited, newStreetVisited;
        private bool onQuay;
        private bool ended;
        private bool disposed;

        private M16JingwanAfternoon(Transform parent, Func<string, int> getInt,
            Action<string, int> setInt, M16AfternoonArrival visit, Action finished)
        {
            this.parent = parent;
            this.getInt = getInt;
            this.setInt = setInt;
            this.visit = visit;
            this.finished = finished;
            shenWilling = M16AfternoonArrival.ShenLiStillAround(getInt);
            closingTone = M16AfternoonArrival.ResolveClosingTone(getInt);
        }

        /// <summary>
        /// Starts the crossing for a visit that has just taken the boat
        /// (M16AfternoonArrival.TryTakeBoatToJingwan). False, with nothing
        /// shown, when the visit is no longer the Jingwan afternoon.
        /// </summary>
        public static bool TryBegin(Transform parent, Func<string, int> getInt,
            Action<string, int> setInt, M16AfternoonArrival visit, Action finished,
            out M16JingwanAfternoon afternoon)
        {
            afternoon = null;
            if (parent == null || getInt == null || setInt == null || visit == null ||
                !visit.AtJingwanAfternoon)
                return false;
            var created = new M16JingwanAfternoon(parent, getInt, setInt, visit, finished);
            var crossing = new RpgStoryChoiceCardView(parent, CrossingHeadingKey, CrossingBodyKey,
                (LandKey, created.Land))
            {
                LargePortraitChoiceTargets = true
            };
            created.card = crossing;
            created.CrossingSea = new FogSeaCardBackdrop(crossing, CrossingFogDensity);
            RpgInputAdapter.SetUiContext();
            afternoon = created;
            return true;
        }

        public RpgStoryChoiceCardView ActiveCard => card != null && !card.IsDisposed ? card : null;
        public RpgMapPlayModeController Map { get; private set; }
        public RpgCampaignRoute Quay => Map != null ? Map.CampaignRoute : null;
        internal FogSeaCardBackdrop CrossingSea { get; private set; }
        public bool OnQuay => !IsDisposed && onQuay;
        /// <summary>On the quay with no card up: the player has the walk.</summary>
        public bool IsWalkingQuay => OnQuay && ActiveCard == null;
        public bool CountingHouseVisited => countingHouseVisited;
        public bool NewStreetVisited => newStreetVisited;
        /// <summary>The evening on the quay is saved and its closing page is up or gone.</summary>
        public bool Ended => ended;

        public bool IsDisposed
        {
            get
            {
                if (disposed) return true;
                if (!onQuay) return ActiveCard == null;
                return Map == null || Quay == null;
            }
        }

        private bool Live => !disposed && !ended && visit.AtJingwanAfternoon;

        private void Land()
        {
            if (!Live || onQuay)
                return;
            CloseCard();
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem != null)
                eventSystem.SetSelectedGameObject(null);
            try
            {
                quayRoot = new GameObject("M16 Jingwan afternoon");
                quayRoot.transform.SetParent(parent, false);
                Map = quayRoot.AddComponent<RpgMapPlayModeController>();
                Map.InitializeCampaign(0, Evening, ReturnKey, Place(getInt));
                // The evening is the end of the story: a stray Interact on
                // the quay must not end it. Only its own button does.
                Map.CampaignRoute.LeaveOnInteract = false;
                Map.CampaignRoute.BindStop(CountingHouseStop, CountingHouseLabelKey,
                    () => Live && card == null, OpenCountingHouse);
                Map.CampaignRoute.BindStop(NewStreetStop, NewStreetLabelKey,
                    () => Live && card == null, OpenNewStreet);
                onQuay = true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("M16 Jingwan quay unavailable: " + error);
                ReleaseQuay();
            }
        }

        /// <summary>
        /// The Jingwan quay a year on, peopled from the save (read only):
        /// Ruiya, Yi Lei and Qi Que are in Linchao; Shi Leng is at his shack
        /// if RC-02 kept him, the old woman sits alone by the intake window
        /// if the impostor was exposed, neither without an RC-02 record;
        /// Cheng Wu is away if ST-05 sent him on the outside survey.
        /// </summary>
        internal static RpgJingwanQuayPlace Place(Func<string, int> getInt)
        {
            RC02Resolution? rc02 = getInt != null &&
                RC02ZhengYuanFacts.TryRead(getInt, out RC02ZhengYuanRecord? record) && record.HasValue
                    ? record.Value.Resolution : (RC02Resolution?)null;
            bool shiLengKept = rc02 == RC02Resolution.AdoptAsShiLeng || rc02 == RC02Resolution.AllowByException;
            bool exposed = rc02 == RC02Resolution.ExposeImpostor;
            bool chengAway = getInt != null &&
                ST05TwoDoorsFacts.TryRead(getInt, out ST05TwoDoorsOutcome? twoDoors) && twoDoors.HasValue &&
                twoDoors.Value.Assignment == ST05ChengAssignment.AcceptOutsideSurvey;
            return new RpgJingwanQuayPlace(() => GoalKey,
                pairAtShack: () => shiLengKept, chengWuAway: () => chengAway,
                shiLengShown: () => shiLengKept, oldWomanAtWindow: () => exposed, m16: true);
        }

        private IRpgCampaignStopView StopCard(string heading, string body, bool tall = false)
        {
            var stop = new RpgStoryChoiceCardView(parent, heading, body, (CloseKey, CloseCard))
            {
                LargePortraitChoiceTargets = true,
                Tall = tall
            };
            card = stop;
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(stop.Panel);
            RpgInputAdapter.SetUiContext();
            return stop;
        }

        private IRpgCampaignStopView OpenCountingHouse()
        {
            if (!Live) return null;
            countingHouseVisited = true;
            return StopCard(CountingHouseHeadingKey, CountingHouseBodyKey, tall: true);
        }

        private IRpgCampaignStopView OpenNewStreet()
        {
            if (!Live) return null;
            newStreetVisited = true;
            return StopCard(NewStreetHeadingKey, NewStreetBodyKey);
        }

        // The quay's Return: evening. One more look before it ends.
        private void Evening()
        {
            if (!Live || !onQuay || ActiveCard != null)
                return;
            var evening = new RpgStoryChoiceCardView(parent, EveningHeadingKey, EveningBodyKey,
                (StandKey, Stand), (WalkOnKey, CloseCard))
            {
                LargePortraitChoiceTargets = true
            };
            card = evening;
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(evening.Panel);
            RpgInputAdapter.SetUiContext();
            if (Quay == null || !Quay.PresentCase(evening))
                CloseCard();
        }

        private void Stand()
        {
            RpgStoryChoiceCardView evening = ActiveCard;
            if (!Live || evening == null)
                return;
            // Shen Li and the closing line are read again: the save must not
            // have moved since the boat was taken.
            if (M16AfternoonArrival.ShenLiStillAround(getInt) != shenWilling ||
                M16AfternoonArrival.ResolveClosingTone(getInt) != closingTone ||
                !M16EpilogueSession.TryCreateFromSavedFacts(getInt, shenWilling, closingTone,
                    out M16EpilogueSession session) ||
                !session.TryProceedToDesk() || !session.TryStepOutsideForEvening() ||
                !session.TryChooseStandingSpotAndCommit(M16StandingSpot.JingwanQuay, getInt, setInt))
            {
                Debug.LogWarning("M16 Jingwan evening could not be saved.");
                CloseCard();
                return;
            }
            ended = true;
            Session = session;
            evening.ShowOutcome(EndingKey, EndKey, Finish);
            Quay?.Hud.RefreshCaseLayout(evening);
        }

        /// <summary>The saved epilogue, once the evening is stood through.</summary>
        public M16EpilogueSession Session { get; private set; }

        private void Finish()
        {
            if (disposed) return;
            Action done = finished;
            Dispose();
            done?.Invoke();
        }

        private void CloseCard()
        {
            RpgStoryChoiceCardView closing = card;
            card = null;
            CrossingSea = null;
            closing?.Dispose();
        }

        private void ReleaseQuay()
        {
            var current = Map;
            Map = null;
            if (current != null) current.Shutdown();
            if (quayRoot != null) RpgUiTheme.SafeDestroyCanvas(quayRoot);
            quayRoot = null;
        }

        public void LayoutForViewportAspect(float aspect) => ActiveCard?.LayoutForViewportAspect(aspect);

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            RpgStoryChoiceCardView closing = card;
            card = null;
            CrossingSea = null;
            closing?.Dispose();
            ReleaseQuay();
        }
    }
}
