using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    /// <summary>
    /// RC-03 ("白矶岛的多数") reached by sea. On the M09 day in Linchao (after
    /// the first world notice, before the berth table) a short-haul boat for
    /// the Red Salt islands waits below the quay steps while the case is
    /// open (M08 notice lists it, nothing of it is saved). A card offers it
    /// (board, or keep walking); boarding releases the town for a crossing
    /// card on the sea, then the boat comes alongside the Baiji pier
    /// (RpgBaijiIslandPlace). Chairman Luo's rota board at the head of the
    /// pier opens the existing case panel (RC03BaijiMineView): the island
    /// visits, the way out and the three-way decision. Once a resolution is
    /// saved its ending is read on a card, and Return takes the boat back
    /// to the same Linchao quay steps.
    ///
    /// PROVISIONAL (2026-12-18, see SCENE_SCRIPT_RC03 入口与暂定细节): the
    /// boat, the crossing and the island are placeholders; on the island the
    /// pump diagram matches, training can be arranged and Lan Ruo agrees
    /// when asked to stay (nothing in the game decides otherwise yet).
    ///
    /// The crossing and the island write nothing; only the case's own
    /// resolution writes, through <see cref="RC03BaijiMineHost"/>. Leaving
    /// the island before deciding loses the visits (they play again).
    /// </summary>
    public sealed class RC03BaijiVoyage : IDisposable
    {
        public const string BoatHeadingKey = "rc03.baiji.boat.heading";
        public const string BoatBodyKey = "rc03.baiji.boat.body";
        public const string BoardKey = "rc03.baiji.boat.board";
        public const string NotYetKey = "rc03.baiji.boat.not_yet";
        public const string CrossingHeadingKey = "rc03.baiji.crossing.heading";
        public const string CrossingBodyKey = "rc03.baiji.crossing.body";
        public const string LandKey = "rc03.baiji.crossing.land";
        public const string BoardLabelKey = "rc03.baiji.stop.board";
        public const string BoardGoalKey = "rc03.baiji.goal.board";
        public const string HomeGoalKey = "rc03.baiji.goal.home";
        public const string EndingCloseKey = "rc03.baiji.ending.close";
        public const string BoardStop = RpgBaijiIslandPlace.BoardStop;

        /// <summary>A bright, clear day on the southern run.</summary>
        public const float CrossingFogDensity = 0.08f;

        private readonly Transform parent;
        private readonly Func<string, int> getInt;
        private readonly Action released;
        private readonly Action finished;
        private readonly int arrival;
        private readonly RC03BaijiMineHost host;
        private RpgStoryChoiceCardView card;
        private GameObject islandRoot;
        private bool boarded;
        private bool ashore;
        private bool disposed;

        private RC03BaijiVoyage(Transform parent, Func<string, int> getInt, Action<string, int> setInt,
            Action released, Action finished, int arrival)
        {
            this.parent = parent;
            this.getInt = getInt;
            this.released = released;
            this.finished = finished;
            this.arrival = arrival;
            host = new RC03BaijiMineHost(parent, () => Ashore, () => Ashore, () => Ashore, () => Ashore,
                getInt, setInt);
            host.Settled = ShowEnding;
        }

        /// <summary>
        /// True while the boat is offered: the first notice lists case 3, M07
        /// left a roster to read and nothing of the case is saved yet.
        /// </summary>
        public static bool Offered(Func<string, int> getInt)
        {
            if (getInt == null || getInt(M05LandingFacts.ArrivalSequenceKey) < 0 ||
                !M08FirstWorldNoticeFacts.TryCaseAvailable(RC03BaijiMineFacts.RosterCaseNumber, getInt,
                    out bool available) || !available)
                return false;
            if (getInt(RC03BaijiMineFacts.ConfirmedKey) != 0 ||
                getInt(RC03BaijiMineFacts.PendingSignatureKey) != 0 ||
                getInt(RC03BaijiMineFacts.VisitsMaskKey) != 0 ||
                getInt(RC03BaijiMineFacts.ResolutionKey) != 0 ||
                getInt(RC03BaijiMineFacts.PumpDiagramKey) != 0 ||
                getInt(RC03BaijiMineFacts.SuccessorTrainingKey) != 0 ||
                getInt(RC03BaijiMineFacts.LanRuoStayConsentKey) != 0 ||
                getInt(RC03BaijiMineFacts.ChairmanLuoNoteKey) != 0)
                return false;
            return RC03BaijiMineSession.TryCreateFromSavedFacts(getInt, out _);
        }

        /// <summary>
        /// Shows the boat card over the held town. <paramref name="released"/>
        /// runs once the player boards (the owner lets the town go);
        /// <paramref name="finished"/> runs when the player keeps walking
        /// instead or comes back from the island. False, with nothing shown,
        /// when the case is no longer open.
        /// </summary>
        public static bool TryBegin(Transform parent, Func<string, int> getInt, Action<string, int> setInt,
            Action released, Action finished, out RC03BaijiVoyage voyage)
        {
            voyage = null;
            if (parent == null || getInt == null || setInt == null || !Offered(getInt))
                return false;
            var created = new RC03BaijiVoyage(parent, getInt, setInt, released, finished,
                getInt(M05LandingFacts.ArrivalSequenceKey));
            created.card = new RpgStoryChoiceCardView(parent, BoatHeadingKey, BoatBodyKey,
                (BoardKey, created.Board), (NotYetKey, created.NotYet))
            {
                LargePortraitChoiceTargets = true
            };
            RpgInputAdapter.SetUiContext();
            voyage = created;
            return true;
        }

        public RpgStoryChoiceCardView ActiveCard => card != null && !card.IsDisposed ? card : null;
        public RC03BaijiMineView ActiveCase => host.ActiveView;
        public RC03BaijiMineHost Case => host;
        public RpgMapPlayModeController Map { get; private set; }
        public RpgCampaignRoute Island => Map != null ? Map.CampaignRoute : null;
        internal FogSeaCardBackdrop CrossingSea { get; private set; }
        /// <summary>The player has boarded: the town is gone until the boat is back.</summary>
        public bool Boarded => boarded;
        /// <summary>Ashore on Baiji Island in the arrival the voyage began in.</summary>
        public bool Ashore => !disposed && ashore && Map != null && getInt(M05LandingFacts.ArrivalSequenceKey) == arrival;
        public bool IsSettled => host.IsResolved;
        public bool HasOpenPanel => ActiveCard != null || ActiveCase != null;

        public bool IsDisposed
        {
            get
            {
                if (disposed) return true;
                if (!ashore) return ActiveCard == null;
                return Map == null || Island == null;
            }
        }

        private bool SameArrival => getInt(M05LandingFacts.ArrivalSequenceKey) == arrival;

        private void NotYet()
        {
            if (disposed || boarded) return;
            Finish();
        }

        private void Board()
        {
            if (disposed || boarded || !SameArrival || !Offered(getInt)) return;
            boarded = true;
            CloseCard();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            released?.Invoke();
            var crossing = new RpgStoryChoiceCardView(parent, CrossingHeadingKey, CrossingBodyKey, (LandKey, Land))
            {
                LargePortraitChoiceTargets = true
            };
            card = crossing;
            CrossingSea = new FogSeaCardBackdrop(crossing, CrossingFogDensity);
            RpgInputAdapter.SetUiContext();
        }

        private void Land()
        {
            if (disposed || !boarded || ashore) return;
            CloseCard();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            try
            {
                islandRoot = new GameObject("RC03 Baiji Island");
                islandRoot.transform.SetParent(parent, false);
                Map = islandRoot.AddComponent<RpgMapPlayModeController>();
                Map.InitializeCampaign(0, SailHome,
                    place: new RpgBaijiIslandPlace(() => IsSettled ? HomeGoalKey : BoardGoalKey));
                // The visits are only in memory: a stray Interact must not
                // sail home and lose them. Only the Return button does.
                Map.CampaignRoute.LeaveOnInteract = false;
                Map.CampaignRoute.BindStop(BoardStop, BoardLabelKey,
                    () => Ashore && !IsSettled && !HasOpenPanel, OpenCase);
                ashore = true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Baiji Island unavailable; back to the Linchao quay: " + error);
                ReleaseIsland();
                Finish();
            }
        }

        // Chairman Luo at his rota board: the case opens here.
        private IRpgCampaignStopView OpenCase()
        {
            if (!Ashore || IsSettled || HasOpenPanel || !host.TryOpen())
                return null;
            RC03BaijiMineView view = host.ActiveView;
            if (view == null) return null;
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(view.Panel);
            RpgInputAdapter.SetUiContext();
            return view;
        }

        // The resolution is saved and the panel has closed: read the ending.
        private void ShowEnding()
        {
            if (disposed || !host.IsResolved ||
                !RC03BaijiMineFacts.TryRead(getInt, out RC03BaijiMineRecord? saved) || !saved.HasValue)
                return;
            string body = saved.Value.Resolution == RC03Resolution.SecretlyEvacuateLanRuo
                ? "rc03.baiji.ending.slip_out"
                : saved.Value.Resolution == RC03Resolution.StayOneYearByConsent
                    ? "rc03.baiji.ending.stay_year"
                    : "rc03.baiji.ending.amend";
            CloseCard();
            var ending = new RpgStoryChoiceCardView(parent, "rc03.baiji_mine.title.island_end", body,
                (EndingCloseKey, CloseCard))
            {
                LargePortraitChoiceTargets = true
            };
            card = ending;
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(ending.Panel);
            RpgInputAdapter.SetUiContext();
            if (Island == null || !Island.PresentCase(ending))
                CloseCard();
        }

        // The island's Return: the boat back to the Linchao quay steps.
        private void SailHome()
        {
            if (disposed || HasOpenPanel) return;
            Finish();
        }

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

        private void ReleaseIsland()
        {
            var current = Map;
            Map = null;
            if (current != null) current.Shutdown();
            if (islandRoot != null) RpgUiTheme.SafeDestroyCanvas(islandRoot);
            islandRoot = null;
        }

        public void LayoutForViewportAspect(float aspect)
        {
            ActiveCard?.LayoutForViewportAspect(aspect);
            ActiveCase?.LayoutForViewportAspect(aspect);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            CloseCard();
            host.Dispose();
            ReleaseIsland();
        }
    }
}
