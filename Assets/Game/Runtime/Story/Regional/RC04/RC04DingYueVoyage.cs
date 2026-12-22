using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    /// <summary>
    /// RC-04 ("盐雾里的应声") reached by sea. On the M09 day in Linchao (after
    /// the first world notice, before the berth table) Qi Que's boat waits at
    /// the west end of the quay with her chart while the case is open (the
    /// M08 notice lists it; nothing of it is saved). A card offers it (board,
    /// or keep walking); boarding releases the town for a short crossing card
    /// into the fog. Then the existing case panels play over the fogbound sea
    /// (<see cref="RC04ReefFogBackdrop"/>): three rounds of listening
    /// (RC04ReefListeningView), the reef, and the choice on it
    /// (RC04ReefResolutionView). Once a resolution is saved its ending is read
    /// on a card out of the fog, and the boat takes the player back to the
    /// same Linchao quay.
    ///
    /// PROVISIONAL (2026-12-18, see SCENE_SCRIPT_RC04 入口与暂定细节): Qi Que
    /// agrees to the one short tide window and sails from Linchao (not the
    /// Red Salt outer harbor of the scene script); the boat, the hands and the
    /// way out count as settled while the player is out on her boat.
    ///
    /// Killing the beast (2026-12-19): A Yuan is aboard when the outbound
    /// voyage actually sailed on Qi Que's merchant route (M04's confirmed
    /// departure, the script's <c>voyage_path</c>). On the reef the kill that
    /// fits the boat opens: with A Yuan, asking him to sing in the bow; without
    /// him, asking who will lie in wait behind the rocks with a second decoy.
    /// Either way the crew then fight the beast (<see cref="RC04ReefSkirmish"/>,
    /// resolved by ORK); only a won fight lets the kill be chosen, and once
    /// the beast is dead the ways that leave it alive close. The song, the
    /// crew's word and the fight live in this voyage's memory; backing off
    /// changes nothing.
    ///
    /// The crossing writes nothing; only the case's own resolution writes,
    /// through <see cref="RC04DingYueReefHost"/>.
    /// </summary>
    public sealed class RC04DingYueVoyage : IDisposable
    {
        public const string BoatHeadingKey = "rc04.reef.boat.heading";
        public const string BoatBodyKey = "rc04.reef.boat.body";
        public const string BoardKey = "rc04.reef.boat.board";
        public const string NotYetKey = "rc04.reef.boat.not_yet";
        public const string CrossingHeadingKey = "rc04.reef.crossing.heading";
        public const string CrossingBodyKey = "rc04.reef.crossing.body";
        public const string IntoFogKey = "rc04.reef.crossing.into_fog";
        public const string EndingHeadingKey = "rc04.reef_resolution.title";
        public const string EndingCloseKey = "rc04.reef.ending.close";
        public const string BoatBodyWithAyuanKey = "rc04.reef.boat.body_ayuan";
        public const string SongEndingKey = "rc04.reef.ending.song_qi_que";
        public const string SongHeadingKey = "rc04.beast.song.heading";
        public const string SongBodyKey = "rc04.beast.song.body";
        public const string SingKey = "rc04.beast.song.sing";
        public const string DecoyHeadingKey = "rc04.beast.decoy.heading";
        public const string DecoyBodyKey = "rc04.beast.decoy.body";
        public const string AskCrewKey = "rc04.beast.decoy.ask";
        public const string CrewBodyKey = "rc04.beast.decoy.crew";
        public const string AmbushKey = "rc04.beast.decoy.ambush";
        public const string LeaveItKey = "rc04.beast.back";

        /// <summary>The fog bank dead ahead on the crossing.</summary>
        public const float CrossingFogDensity = 0.55f;
        /// <summary>Inside the fog, while listening and on the reef.</summary>
        public const float ReefFogDensity = 0.9f;
        /// <summary>Out of the fog on the way home.</summary>
        public const float HomeFogDensity = 0.1f;

        private readonly Transform parent;
        private readonly Func<string, int> getInt;
        private readonly Action released;
        private readonly Action finished;
        private readonly int arrival;
        private readonly RC04DingYueReefHost host;
        private RpgStoryChoiceCardView card;
        private RectTransform seaPanel;
        private RC04ReefResolutionView skinnedReef;
        private readonly bool ayuanAboard;
        // Scene evidence for the kill, in memory only: who agreed, and which
        // way the beast was actually killed in a won fight.
        private bool crewAgreed;
        private bool preparing;
        private RC04ReefSkirmish fight;
        private RC04Resolution? beastKilledWith;
        private bool boarded;
        private bool atSea;
        private bool disposed;

        private RC04DingYueVoyage(Transform parent, Func<string, int> getInt, Action<string, int> setInt,
            Action released, Action finished, int arrival)
        {
            this.parent = parent;
            this.getInt = getInt;
            this.released = released;
            this.finished = finished;
            this.arrival = arrival;
            ayuanAboard = AyuanAboard(getInt);
            host = new RC04DingYueReefHost(parent, () => AtSea, VerifiedOnTheReef, getInt, setInt);
            host.Settled = ShowEnding;
            host.PreparationAvailable = CanPrepare;
            host.PreparationRequested = Prepare;
            // Out on Qi Que's own boat: ask Ding Yue first, and she does the sums.
            host.AskDingYueFirst = true;
        }

        /// <summary>
        /// True while the boat is offered: the first notice lists case 4 and
        /// nothing of the case is saved yet.
        /// </summary>
        public static bool Offered(Func<string, int> getInt)
        {
            if (getInt == null || getInt(M05LandingFacts.ArrivalSequenceKey) < 0 ||
                !M08FirstWorldNoticeFacts.TryCaseAvailable(RC04DingYueReefHost.RosterCaseNumber, getInt,
                    out bool available) || !available)
                return false;
            return getInt(RC04DingYueReefFacts.ConfirmedKey) == 0 &&
                getInt(RC04DingYueReefFacts.PendingSignatureKey) == 0 &&
                getInt(RC04DingYueReefFacts.RoundsCompletedKey) == 0 &&
                getInt(RC04DingYueReefFacts.AyuanSongUsedKey) == 0 &&
                getInt(RC04DingYueReefFacts.ResolutionKey) == 0 &&
                getInt(RC04DingYueReefFacts.DecoyPreparedKey) == 0;
        }

        /// <summary>
        /// A Yuan, Qi Que's helmsman, is aboard: the outbound voyage actually
        /// sailed on her merchant route (the script's <c>voyage_path</c>).
        /// </summary>
        public static bool AyuanAboard(Func<string, int> getInt)
        {
            return getInt != null &&
                M04DepartureFacts.TryRead(getInt, out M04DepartureRecord? departure) &&
                departure.HasValue && departure.Value.Route == M03VoyageChoice.QiQueMerchant;
        }

        /// <summary>
        /// Shows the boat card over the held town. <paramref name="released"/>
        /// runs once the player boards (the owner lets the town go);
        /// <paramref name="finished"/> runs when the player keeps walking
        /// instead or comes back from the reef. False, with nothing shown,
        /// when the case is no longer open.
        /// </summary>
        public static bool TryBegin(Transform parent, Func<string, int> getInt, Action<string, int> setInt,
            Action released, Action finished, out RC04DingYueVoyage voyage)
        {
            voyage = null;
            if (parent == null || getInt == null || setInt == null || !Offered(getInt))
                return false;
            var created = new RC04DingYueVoyage(parent, getInt, setInt, released, finished,
                getInt(M05LandingFacts.ArrivalSequenceKey));
            created.card = new RpgStoryChoiceCardView(parent, BoatHeadingKey,
                created.ayuanAboard ? BoatBodyWithAyuanKey : BoatBodyKey,
                (BoardKey, created.Board), (NotYetKey, created.NotYet))
            {
                LargePortraitChoiceTargets = true
            };
            RpgInputAdapter.SetUiContext();
            voyage = created;
            return true;
        }

        public RpgStoryChoiceCardView ActiveCard => card != null && !card.IsDisposed ? card : null;
        public RC04ReefListeningView ActiveListening => host.ActiveListeningView;
        public RC04ReefResolutionView ActiveReef => host.ActiveResolutionView;
        public RC04DingYueReefHost Case => host;
        internal FogSeaCardBackdrop CardSea { get; private set; }
        public RC04ReefFogBackdrop FogSea { get; private set; }
        /// <summary>The player has boarded: the town is gone until the boat is back.</summary>
        public bool Boarded => boarded;
        /// <summary>Out in the fog on Qi Que's boat, in the arrival the voyage began in.</summary>
        public bool AtSea => !disposed && atSea && getInt(M05LandingFacts.ArrivalSequenceKey) == arrival;
        public bool IsSettled => host.IsResolved;
        /// <summary>A Yuan sails with this boat (fixed when it was offered).</summary>
        public bool WithAyuan => ayuanAboard;
        /// <summary>The fight with the beast, while it is on.</summary>
        public RC04ReefSkirmish ActiveFight => fight != null && !fight.IsDisposed ? fight : null;
        /// <summary>The beast was killed in a won fight, this way (not saved until the case is).</summary>
        public RC04Resolution? BeastKilledWith => beastKilledWith;

        public bool IsDisposed =>
            disposed || (ActiveCard == null && ActiveListening == null && ActiveReef == null);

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
            var crossing = new RpgStoryChoiceCardView(parent, CrossingHeadingKey, CrossingBodyKey,
                (IntoFogKey, IntoFog))
            {
                LargePortraitChoiceTargets = true
            };
            card = crossing;
            CardSea = new FogSeaCardBackdrop(crossing, CrossingFogDensity);
            RpgInputAdapter.SetUiContext();
        }

        // Into the fog: the listening panel opens over the fogbound sea.
        private void IntoFog()
        {
            if (disposed || !boarded || atSea) return;
            CloseCard();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            try
            {
                atSea = true;
                if (!host.TryOpenListening() || host.ActiveListeningView == null)
                    throw new InvalidOperationException("The reef case would not open.");
                RpgLiveUiArtSkinOverhaul.SkinHierarchy(host.ActiveListeningView.Panel);
                RpgInputAdapter.SetUiContext();
                Tick();
            }
            catch (Exception error)
            {
                Debug.LogWarning("The Ding Yue reef is unavailable; back to the Linchao quay: " + error);
                Finish();
            }
        }

        // What the reef may record, from what actually happened out here.
        private bool VerifiedOnTheReef(RC04Resolution resolution)
        {
            if (!AtSea) return false;
            switch (resolution)
            {
                case RC04Resolution.KillMimicBeastWithAyuanSong:
                    return ayuanAboard && beastKilledWith == RC04Resolution.KillMimicBeastWithAyuanSong;
                case RC04Resolution.KillMimicBeastWithPreparedDecoy:
                    return !ayuanAboard && crewAgreed &&
                        beastKilledWith == RC04Resolution.KillMimicBeastWithPreparedDecoy;
                default:
                    // A dead beast cannot be lured off or left behind a beacon.
                    return !beastKilledWith.HasValue;
            }
        }

        private bool CanPrepare(RC04Resolution resolution)
        {
            RC04DingYueReefSession session = host.Session;
            if (!AtSea || preparing || fight != null || beastKilledWith.HasValue ||
                session == null || !session.TidalWindowLocated || session.IsResolved ||
                session.AyuanSongPlayed || session.DecoyAmbushPrepared)
                return false;
            if (resolution == RC04Resolution.KillMimicBeastWithAyuanSong)
                return ayuanAboard;
            if (resolution == RC04Resolution.KillMimicBeastWithPreparedDecoy)
                return !ayuanAboard;
            return false;
        }

        // The kill's button on the reef: the reef is set aside for a card
        // over the fog that asks A Yuan, or the crew, first.
        private void Prepare(RC04Resolution resolution)
        {
            if (!CanPrepare(resolution)) return;
            preparing = true;
            ShowReef(canvas: false, panel: false);
            if (resolution == RC04Resolution.KillMimicBeastWithAyuanSong)
                ShowFogCard(SongHeadingKey, SongBodyKey,
                    (SingKey, () => StartFight(ayuanSinging: true)), (LeaveItKey, BackToReef));
            else
                ShowFogCard(DecoyHeadingKey, DecoyBodyKey,
                    (AskCrewKey, AskTheCrew), (LeaveItKey, BackToReef));
        }

        private void AskTheCrew()
        {
            if (disposed || !preparing || ayuanAboard) return;
            crewAgreed = true;
            ShowFogCard(DecoyHeadingKey, CrewBodyKey,
                (AmbushKey, () => StartFight(ayuanSinging: false)), (LeaveItKey, BackToReef));
        }

        private void ShowFogCard(string heading, string body, params (string LabelKey, Action Act)[] choices)
        {
            CloseCard();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            var shown = new RpgStoryChoiceCardView(parent, heading, body, choices)
            {
                LargePortraitChoiceTargets = true
            };
            card = shown;
            CardSea = new FogSeaCardBackdrop(shown, ReefFogDensity);
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(shown.Panel);
            RpgInputAdapter.SetUiContext();
        }

        // The crew fight the beast over the fogbound sea (the reef panel's
        // fog stays under the fight; the panel itself is set aside).
        private void StartFight(bool ayuanSinging)
        {
            if (disposed || !preparing || fight != null || !AtSea ||
                ayuanSinging != ayuanAboard || (!ayuanSinging && !crewAgreed))
                return;
            CloseCard();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            ShowReef(canvas: true, panel: false);
            try
            {
                fight = new RC04ReefSkirmish(parent, ayuanSinging, won => FightFinished(ayuanSinging, won));
            }
            catch (Exception error)
            {
                Debug.LogWarning("The fight on the reef is unavailable; back to the reef: " + error);
                fight = null;
                BackToReef();
                return;
            }
            RpgInputAdapter.SetUiContext();
        }

        private void FightFinished(bool ayuanSinging, bool won)
        {
            fight = null;
            if (disposed) return;
            RC04DingYueReefSession session = host.Session;
            if (won && AtSea && session != null)
            {
                if (ayuanSinging)
                {
                    if (session.TryPlayAyuanVaryingSong())
                        beastKilledWith = RC04Resolution.KillMimicBeastWithAyuanSong;
                }
                else if (session.TryPrepareConsentedDecoyAmbush(
                             safeReturnConfirmed: AtSea,
                             crewVolunteered: crewAgreed,
                             combatCapable: true,
                             extraPreparationCostPaid: true) &&
                         session.TryConfirmDecoyBeastDefeat(actualBattleVictory: true))
                {
                    beastKilledWith = RC04Resolution.KillMimicBeastWithPreparedDecoy;
                }
            }
            BackToReef();
        }

        private void BackToReef()
        {
            if (disposed) return;
            preparing = false;
            CloseCard();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            ShowReef(canvas: true, panel: true);
            ActiveReef?.ReturnFromPreparation();
            RpgInputAdapter.SetUiContext();
        }

        private void ShowReef(bool canvas, bool panel)
        {
            RC04ReefResolutionView reef = ActiveReef;
            if (reef == null || reef.Panel == null) return;
            Transform root = reef.Panel.parent;
            if (root != null && root.gameObject.activeSelf != canvas)
                root.gameObject.SetActive(canvas);
            if (reef.Panel.gameObject.activeSelf != panel)
                reef.Panel.gameObject.SetActive(panel);
        }

        // The resolution is saved and the reef panel has closed: read the
        // ending out of the fog, then sail home.
        private void ShowEnding()
        {
            if (disposed || !host.IsResolved ||
                !RC04DingYueReefFacts.TryRead(getInt, out RC04ReefRecord? saved) || !saved.HasValue)
                return;
            string body;
            switch (saved.Value.Resolution)
            {
                case RC04Resolution.KillMimicBeastWithAyuanSong:
                    // Both were aboard: A Yuan's line and Qi Que's answer.
                    body = SongEndingKey;
                    break;
                case RC04Resolution.KillMimicBeastWithPreparedDecoy:
                    body = "rc04.reef.ending.decoy";
                    break;
                case RC04Resolution.LeaveWithSignalBeacon:
                    body = "rc04.reef.ending.beacon";
                    break;
                default:
                    body = "rc04.reef.ending.lure";
                    break;
            }
            atSea = false;
            ReleaseFogSea();
            CloseCard();
            var ending = new RpgStoryChoiceCardView(parent, EndingHeadingKey, body, (EndingCloseKey, Finish))
            {
                LargePortraitChoiceTargets = true
            };
            card = ending;
            CardSea = new FogSeaCardBackdrop(ending, HomeFogDensity);
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(ending.Panel);
            RpgInputAdapter.SetUiContext();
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
            CardSea = null;
            closing?.Dispose();
        }

        private void ReleaseFogSea()
        {
            RC04ReefFogBackdrop closing = FogSea;
            FogSea = null;
            closing?.Dispose();
        }

        /// <summary>
        /// Per frame from the owner: the fogbound sea goes under whichever
        /// panel is open (listening, then the reef), with the boat above it.
        /// </summary>
        public void Tick()
        {
            if (disposed || !atSea) return;
            RC04ReefResolutionView reef = ActiveReef;
            RectTransform panel = reef != null ? reef.Panel : ActiveListening?.Panel;
            if (panel == null || (panel == seaPanel && FogSea != null && !FogSea.IsDisposed)) return;
            if (reef != null && reef != skinnedReef)
            {
                skinnedReef = reef;
                RpgLiveUiArtSkinOverhaul.SkinHierarchy(reef.Panel);
                RpgInputAdapter.SetUiContext();
            }
            ReleaseFogSea();
            Canvas canvas = panel.GetComponentInParent<Canvas>();
            if (canvas == null) return;
            seaPanel = panel;
            FogSea = new RC04ReefFogBackdrop(canvas, ReefFogDensity);
            FogSea.Layout((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height), panel);
        }

        public void LayoutForViewportAspect(float aspect)
        {
            ActiveCard?.LayoutForViewportAspect(aspect);
            ActiveFight?.View?.LayoutForViewportAspect(aspect);
            RC04ReefListeningView listening = ActiveListening;
            RC04ReefResolutionView reef = ActiveReef;
            listening?.LayoutForViewportAspect(aspect);
            reef?.LayoutForViewportAspect(aspect);
            FogSea?.Layout(aspect, seaPanel);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            atSea = false;
            preparing = false;
            RC04ReefSkirmish closingFight = fight;
            fight = null;
            closingFight?.Dispose();
            CloseCard();
            host.Dispose();
            ReleaseFogSea();
        }
    }
}
