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
    /// way out count as settled while the player is out on her boat. A Yuan
    /// is not aboard, so the song kill stays shut. The decoy-ambush kill is
    /// fought out as an ORK story battle (<see cref="RC04BeastFight"/>, 2026-12-19):
    /// only a won fight lets it be recorded. Bringing Ding Yue ashore and the
    /// beacon are open as before.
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
            host = new RC04DingYueReefHost(parent, () => AtSea, _ => AtSea, getInt, setInt,
                offerBeastFight: true);
            host.Settled = ShowEnding;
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
            created.card = new RpgStoryChoiceCardView(parent, BoatHeadingKey, BoatBodyKey,
                (BoardKey, created.Board), (NotYetKey, created.NotYet));
            RpgInputAdapter.SetUiContext();
            voyage = created;
            return true;
        }

        public RpgStoryChoiceCardView ActiveCard => card != null && !card.IsDisposed ? card : null;
        public RC04ReefListeningView ActiveListening => host.ActiveListeningView;
        public RC04ReefResolutionView ActiveReef => host.ActiveResolutionView;
        public RC04DingYueReefHost Case => host;
        /// <summary>The decoy-ambush fight over the fogbound sea, if one is on.</summary>
        public RC04BeastFight ActiveBeastFight => host.ActiveBeastFight;
        internal FogSeaCardBackdrop CardSea { get; private set; }
        public RC04ReefFogBackdrop FogSea { get; private set; }
        /// <summary>The player has boarded: the town is gone until the boat is back.</summary>
        public bool Boarded => boarded;
        /// <summary>Out in the fog on Qi Que's boat, in the arrival the voyage began in.</summary>
        public bool AtSea => !disposed && atSea && getInt(M05LandingFacts.ArrivalSequenceKey) == arrival;
        public bool IsSettled => host.IsResolved;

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
                (IntoFogKey, IntoFog));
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
                    body = "rc04.reef.ending.song";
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
            var ending = new RpgStoryChoiceCardView(parent, EndingHeadingKey, body, (EndingCloseKey, Finish));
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
            RC04ReefListeningView listening = ActiveListening;
            RC04ReefResolutionView reef = ActiveReef;
            listening?.LayoutForViewportAspect(aspect);
            reef?.LayoutForViewportAspect(aspect);
            host.ActiveBeastFight?.View?.LayoutForViewportAspect(aspect);
            FogSea?.Layout(aspect, seaPanel);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            atSea = false;
            CloseCard();
            host.Dispose();
            ReleaseFogSea();
        }
    }
}
