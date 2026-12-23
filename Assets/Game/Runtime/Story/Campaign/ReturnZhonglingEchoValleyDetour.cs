using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    /// <summary>
    /// ST-04 ("钟岭的回声会咬人") in its scripted window: after M02, before the
    /// walk to Lu Jun's camp (STORY_OUTLINE.md, M02 "独立窗口": 钟岭调查
    /// ST-03、ST-04), after the word about the bathhouse. Word comes that pack
    /// trains keep vanishing on the Zhongling road and the old bell in the
    /// valley rings by itself. Going walks the Zhongling mountain road
    /// (<see cref="RpgZhonglingRoadPlace"/>), where
    /// <see cref="ST04ZhonglingRoadVisit"/> binds the mule cart, the old
    /// bell, the high ground and the valley mouth; not going, or leaving the
    /// road before the road choice, writes nothing. Nothing is written here:
    /// the ST-04 host saves the road choice, the only fact this detour can
    /// lead to.
    /// </summary>
    public sealed class ReturnZhonglingEchoValleyDetour : IDisposable
    {
        public const string HeadingKey = "st04.zhongling.word.heading";
        public const string BodyKey = "st04.zhongling.word.body";
        public const string GoKey = "st04.zhongling.word.go";
        public const string SkipKey = "st04.zhongling.word.skip";
        /// <summary>Card choice that sets off for the Zhongling road.</summary>
        public const int GoChoice = 0;
        /// <summary>Card choice that stays away and goes on to Lu Jun.</summary>
        public const int SkipChoice = 1;

        private readonly Transform parent;
        private readonly Func<string, int> read;
        private readonly Action<string, int> write;
        private Action finished;
        private RpgStoryChoiceCardView card;
        private ST04ZhonglingRoadVisit visit;
        private GameObject root;
        private bool disposed;

        public RpgMapPlayModeController Map { get; private set; }
        public RpgCampaignRoute Road => Map != null ? Map.CampaignRoute : null;
        public ST04ZhonglingRoadVisit Visit => visit;
        public RpgStoryChoiceCardView Card => card != null && !card.IsDisposed ? card : null;
        public bool IsActive => !disposed && (Card != null || Map != null);
        /// <summary>Runs as the player sets off, before the road is built.</summary>
        internal Action LeavingTown { get; set; }

        private ReturnZhonglingEchoValleyDetour(Transform parent, Func<string, int> read,
            Action<string, int> write, Action finished)
        {
            this.parent = parent;
            this.read = read;
            this.write = write;
            this.finished = finished;
        }

        /// <summary>True while ST-04 can still be played (nothing settled,
        /// no torn record), as the regional hub reads it.</summary>
        public static bool Offered(Transform parent, Func<string, int> read, Action<string, int> write)
        {
            if (parent == null || read == null || write == null)
                return false;
            using (var regional = new ReturnRegionalStoriesHubHost(parent,
                       new ReturnRegionalStoriesHubContext(), read, write))
                return regional.IsStoryAvailable(ReturnRegionalStoryId.ST04EchoValley);
        }

        /// <summary>Shows the word from the Zhongling road while ST-04 can
        /// still be played; otherwise returns null and the opening goes
        /// straight on. <paramref name="finished"/> runs once, when the player
        /// goes on to M03.</summary>
        public static ReturnZhonglingEchoValleyDetour TryOffer(Transform parent, Func<string, int> read,
            Action<string, int> write, Action finished)
        {
            if (finished == null || !Offered(parent, read, write))
                return null;
            var detour = new ReturnZhonglingEchoValleyDetour(parent, read, write, finished);
            detour.card = new RpgStoryChoiceCardView(parent, HeadingKey, BodyKey,
                (GoKey, detour.SetOff), (SkipKey, detour.GoOn))
            {
                LargePortraitChoiceTargets = true
            };
            RpgInputAdapter.SetUiContext();
            return detour;
        }

        private void SetOff()
        {
            if (disposed || Map != null) return;
            card?.Dispose();
            card = null;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            Action leaving = LeavingTown;
            LeavingTown = null;
            leaving?.Invoke();
            try
            {
                root = new GameObject("ST04 Zhongling road");
                root.transform.SetParent(parent, false);
                Map = root.AddComponent<RpgMapPlayModeController>();
                Map.InitializeCampaign(0, LeaveRoad,
                    place: new RpgZhonglingRoadPlace(() => visit?.GoalKey));
                // The marks are only in memory: a stray Interact must not
                // leave the road and lose them. Only Return does.
                Map.CampaignRoute.LeaveOnInteract = false;
                visit = new ST04ZhonglingRoadVisit(parent, read, write,
                    () => !disposed && Road != null, () => Road?.StopHere, GoOn);
                visit.Bind(Map.CampaignRoute);
            }
            catch (Exception error)
            {
                // Without the road the opening goes on rather than stall.
                Debug.LogWarning("Zhongling road unavailable; going on to M03: " + error);
                GoOn();
            }
        }

        // The road's Return: leave Zhongling (nothing is saved before the road choice).
        private void LeaveRoad()
        {
            if (disposed || (visit != null && visit.HasOpenPanel)) return;
            GoOn();
        }

        private void GoOn()
        {
            if (disposed) return;
            Action next = finished;
            finished = null;
            Dispose();
            next?.Invoke();
        }

        /// <summary>The card or the road was destroyed from outside: go on to
        /// M03 rather than leave the opening waiting on nothing.</summary>
        internal void GoOnIfLost()
        {
            if (!disposed && Card == null && Map == null)
                GoOn();
        }

        internal void LayoutForViewportAspect(float aspect)
        {
            Card?.LayoutForViewportAspect(aspect);
            visit?.LayoutForViewportAspect(aspect);
        }

        /// <summary>Teardown of the owning opening: its children are being
        /// destroyed with it, so drop the road and its root without
        /// deactivating or destroying them here.</summary>
        internal void Abandon()
        {
            if (disposed) return;
            disposed = true;
            finished = null;
            LeavingTown = null;
            card?.Dispose();
            card = null;
            visit?.Dispose();
            visit = null;
            Map = null;
            root = null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            finished = null;
            LeavingTown = null;
            card?.Dispose();
            card = null;
            visit?.Dispose();
            visit = null;
            var current = Map;
            Map = null;
            if (current != null) current.Shutdown();
            if (root != null) RpgUiTheme.SafeDestroyCanvas(root);
            root = null;
        }
    }
}
