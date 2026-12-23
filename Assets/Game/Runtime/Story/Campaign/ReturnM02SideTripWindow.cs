using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    /// <summary>
    /// The regional side trips in M02's window, after the White Reed playbill
    /// and before Lu Jun's camp (STORY_OUTLINE.md, M02 "独立窗口"): Luting's
    /// lantern festival (ST-02) and Zhongling (the bathhouse ST-03, then the
    /// mountain road ST-04). While both places can still be visited, one card
    /// names both and lets the player pick one or go straight on to the camp,
    /// instead of three word cards in a row. After a trip the card comes back
    /// with what is left; once only one place is left, that place's own word
    /// card asks. Nothing is written here: each tale's host saves its own
    /// outcome, and declining a trip is not a saved fact.
    /// </summary>
    public sealed class ReturnM02SideTripWindow : IDisposable
    {
        public const string HeadingKey = "m02.side_trips.heading";
        public const string BodyKey = "m02.side_trips.body";
        public const string LutingKey = ReturnLutingLanternDetour.GoKey;
        public const string ZhonglingKey = ReturnZhonglingBathhouseDetour.GoKey;
        public const string GoOnKey = "m02.side_trips.go_on";
        /// <summary>Card choice that sets off for Luting.</summary>
        public const int LutingChoice = 0;
        /// <summary>Card choice that sets off for Zhongling.</summary>
        public const int ZhonglingChoice = 1;
        /// <summary>Card choice that goes straight on to Lu Jun's camp.</summary>
        public const int GoOnChoice = 2;

        private readonly Transform parent;
        private readonly Func<string, int> read;
        private readonly Action<string, int> write;
        private readonly Action leavingTown;
        private Action finished;
        private RpgStoryChoiceCardView card;
        private ReturnLutingLanternDetour luting;
        private ReturnZhonglingBathhouseDetour bathhouse;
        private ReturnZhonglingEchoValleyDetour echoValley;
        private bool lutingAsked;
        private bool zhonglingAsked;
        private bool disposed;

        /// <summary>The card naming both places, while it is up.</summary>
        public RpgStoryChoiceCardView Card => card != null && !card.IsDisposed ? card : null;
        public ReturnLutingLanternDetour Luting => luting;
        public ReturnZhonglingBathhouseDetour Bathhouse => bathhouse;
        public ReturnZhonglingEchoValleyDetour EchoValley => echoValley;
        public bool IsDisposed => disposed;
        public bool IsActive => !disposed && (Card != null ||
            (luting != null && luting.IsActive) ||
            (bathhouse != null && bathhouse.IsActive) ||
            (echoValley != null && echoValley.IsActive));

        private ReturnM02SideTripWindow(Transform parent, Func<string, int> read,
            Action<string, int> write, Action leavingTown, Action finished)
        {
            this.parent = parent;
            this.read = read;
            this.write = write;
            this.leavingTown = leavingTown;
            this.finished = finished;
        }

        /// <summary>Opens the window while any side trip can still be taken;
        /// otherwise returns null and the opening goes straight on.
        /// <paramref name="leavingTown"/> runs as the player sets off on a
        /// trip; <paramref name="finished"/> runs once, when the player goes
        /// on to Lu Jun's camp.</summary>
        public static ReturnM02SideTripWindow TryOpen(Transform parent, Func<string, int> read,
            Action<string, int> write, Action leavingTown, Action finished)
        {
            if (parent == null || read == null || write == null || finished == null)
                return null;
            var window = new ReturnM02SideTripWindow(parent, read, write, leavingTown, finished);
            if (!window.ShowWhatIsLeft())
            {
                window.disposed = true;
                return null;
            }
            return window;
        }

        private bool LutingOpen => !lutingAsked &&
            ReturnLutingLanternDetour.Offered(parent, read, write);

        private bool ZhonglingOpen => !zhonglingAsked &&
            (ReturnZhonglingBathhouseDetour.Offered(parent, read, write) ||
             ReturnZhonglingEchoValleyDetour.Offered(parent, read, write));

        // Both places: one card. One place: its own word card. None: false.
        private bool ShowWhatIsLeft()
        {
            luting = null;
            bathhouse = null;
            echoValley = null;
            bool lutingOpen = LutingOpen;
            bool zhonglingOpen = ZhonglingOpen;
            if (lutingOpen && zhonglingOpen)
            {
                card = new RpgStoryChoiceCardView(parent, HeadingKey, BodyKey,
                    (LutingKey, GoToLuting), (ZhonglingKey, GoToZhongling), (GoOnKey, GoOn))
                {
                    LargePortraitChoiceTargets = true
                };
                RpgInputAdapter.SetUiContext();
                return true;
            }
            if (lutingOpen)
            {
                lutingAsked = true;
                luting = ReturnLutingLanternDetour.TryOffer(parent, read, write, AfterTrip);
                if (luting != null)
                {
                    luting.LeavingTown = LeaveTown;
                    return true;
                }
            }
            if (zhonglingOpen)
            {
                zhonglingAsked = true;
                if (OfferZhongling(direct: false))
                    return true;
            }
            return false;
        }

        private void GoToLuting()
        {
            if (disposed || Card == null) return;
            CloseCard();
            lutingAsked = true;
            if (!ReturnLutingLanternDetour.Offered(parent, read, write))
            {
                AfterTrip();
                return;
            }
            // Null here means the tale could not open and has gone on already.
            ReturnLutingLanternDetour started = ReturnLutingLanternDetour.TryGo(
                parent, read, write, AfterTrip, LeaveTown);
            if (started != null)
                luting = started;
        }

        private void GoToZhongling()
        {
            if (disposed || Card == null) return;
            CloseCard();
            zhonglingAsked = true;
            if (!OfferZhongling(direct: true))
                AfterTrip();
        }

        // In Zhongling the bathhouse comes first, then word of the road.
        // From the card the player has already chosen Zhongling, so the
        // bathhouse opens at once; asked on its own, it asks first.
        private bool OfferZhongling(bool direct)
        {
            if (ReturnZhonglingBathhouseDetour.Offered(parent, read, write))
            {
                if (direct)
                {
                    ReturnZhonglingBathhouseDetour started = ReturnZhonglingBathhouseDetour.TryGo(
                        parent, read, write, AfterBathhouse, LeaveTown);
                    if (started != null)
                        bathhouse = started;
                    return true;
                }
                bathhouse = ReturnZhonglingBathhouseDetour.TryOffer(parent, read, write, AfterBathhouse);
                if (bathhouse != null)
                {
                    bathhouse.LeavingTown = LeaveTown;
                    return true;
                }
            }
            return OfferEchoValley();
        }

        private bool OfferEchoValley()
        {
            echoValley = ReturnZhonglingEchoValleyDetour.TryOffer(parent, read, write, AfterTrip);
            if (echoValley == null)
                return false;
            echoValley.LeavingTown = LeaveTown;
            return true;
        }

        private void AfterBathhouse()
        {
            bathhouse = null;
            if (disposed) return;
            if (!OfferEchoValley())
                AfterTrip();
        }

        private void AfterTrip()
        {
            if (disposed) return;
            if (!ShowWhatIsLeft())
                GoOn();
        }

        private void LeaveTown() => leavingTown?.Invoke();

        private void CloseCard()
        {
            RpgStoryChoiceCardView closing = card;
            card = null;
            closing?.Dispose();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private void GoOn()
        {
            if (disposed) return;
            lutingAsked = true;
            zhonglingAsked = true;
            Action next = finished;
            finished = null;
            Dispose();
            next?.Invoke();
        }

        /// <summary>Keeps each trip's backdrop moving and reads how it ended.</summary>
        public void Tick(float deltaTime)
        {
            if (disposed) return;
            luting?.Tick(deltaTime);
            if (disposed) return;
            bathhouse?.Tick(deltaTime);
        }

        /// <summary>A card or a scene was destroyed from outside: go on to
        /// Lu Jun's camp rather than leave the opening waiting on nothing.</summary>
        internal void GoOnIfLost()
        {
            if (disposed) return;
            if (card != null && card.IsDisposed)
            {
                card = null;
                GoOn();
                return;
            }
            luting?.GoOnIfLost();
            if (disposed) return;
            bathhouse?.GoOnIfLost();
            if (disposed) return;
            echoValley?.GoOnIfLost();
        }

        internal void LayoutForViewportAspect(float aspect)
        {
            Card?.LayoutForViewportAspect(aspect);
            luting?.LayoutForViewportAspect(aspect);
            bathhouse?.LayoutForViewportAspect(aspect);
            echoValley?.LayoutForViewportAspect(aspect);
        }

        /// <summary>Teardown of the owning opening: its children are being
        /// destroyed with it, so only drop the references here.</summary>
        internal void Abandon()
        {
            if (disposed) return;
            disposed = true;
            finished = null;
            card?.Dispose();
            card = null;
            luting?.Abandon();
            luting = null;
            bathhouse?.Abandon();
            bathhouse = null;
            echoValley?.Abandon();
            echoValley = null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            finished = null;
            card?.Dispose();
            card = null;
            luting?.Dispose();
            luting = null;
            bathhouse?.Dispose();
            bathhouse = null;
            echoValley?.Dispose();
            echoValley = null;
        }
    }
}
