using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    /// <summary>
    /// ST-01's first encounter in its scripted window: the day after M02's
    /// night talk, before the walk to Lu Jun's camp (STORY_OUTLINE.md, M02
    /// "独立窗口"). A playbill card offers the western road to the White Reed
    /// troupe's stage door, where the backstage scene plays; skipping it, or
    /// leaving the road before the curtain, misses the troupe's one night.
    /// Only the troupe stop is on the road (the ferry case opens after M08).
    /// Nothing is written here: the backstage host saves the departure at
    /// the curtain, and that is the only fact this detour can lead to.
    /// </summary>
    public sealed class ReturnWhiteReedDetour : IDisposable
    {
        private readonly Transform parent;
        private readonly ReturnRegionalStoriesHubHost regional;
        private Action finished;
        public const string HeadingKey = "st01.playbill.heading";
        public const string BodyKey = "st01.playbill.body";
        public const string GoKey = "st01.playbill.go";
        public const string SkipKey = "st01.playbill.skip";
        /// <summary>Card choice that walks west to the troupe.</summary>
        public const int GoChoice = 0;
        /// <summary>Card choice that misses the show and goes on to Lu Jun.</summary>
        public const int SkipChoice = 1;

        private RpgStoryChoiceCardView card;
        private GameObject root;
        private bool disposed;

        public RpgMapPlayModeController Map { get; private set; }
        public RpgStoryChoiceCardView Card => card != null && !card.IsDisposed ? card : null;
        public ReturnRegionalStoriesHubHost Regional => regional;
        public bool IsActive => !disposed && (Card != null || Map != null);
        /// <summary>Runs as the player sets off, before the road is built.</summary>
        internal Action WalkingWest { get; set; }

        private ReturnWhiteReedDetour(Transform parent, Func<string, int> read,
            Action<string, int> write, Action finished)
        {
            this.parent = parent;
            this.finished = finished;
            regional = new ReturnRegionalStoriesHubHost(parent, new ReturnRegionalStoriesHubContext
            {
                AtWhiteReedBackstage = () => Route != null && Route.AtWhiteReedTroupe,
                LiuLingPresent = () => Route != null && Route.AtWhiteReedTroupe && Route.LiuLingBackstage,
                LiuManPresent = () => Route != null && Route.AtWhiteReedTroupe && Route.LiuManByTheStage,
                AShaoPerforming = () => Route != null && Route.AtWhiteReedTroupe && Route.AShaoOnStage
            }, read, write);
        }

        private RpgCampaignRoute Route => Map != null ? Map.CampaignRoute : null;

        /// <summary>Shows the playbill when the encounter can still be played;
        /// otherwise returns null and the opening goes straight on.
        /// <paramref name="finished"/> runs once, when the player goes on to M03.</summary>
        public static ReturnWhiteReedDetour TryOffer(Transform parent, Func<string, int> read,
            Action<string, int> write, Action finished)
        {
            if (parent == null || read == null || write == null || finished == null)
                return null;
            var detour = new ReturnWhiteReedDetour(parent, read, write, finished);
            if (!detour.regional.IsStoryAvailable(ReturnRegionalStoryId.ST01WhiteReedBackstage))
            {
                detour.regional.Dispose();
                return null;
            }
            detour.card = new RpgStoryChoiceCardView(parent, HeadingKey, BodyKey,
                (GoKey, detour.WalkWest), (SkipKey, detour.GoOn))
            {
                LargePortraitChoiceTargets = true
            };
            return detour;
        }

        private void WalkWest()
        {
            if (disposed || Map != null) return;
            card?.Dispose();
            card = null;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            Action leavingTown = WalkingWest;
            WalkingWest = null;
            leavingTown?.Invoke();
            try
            {
                root = new GameObject("White Reed detour");
                root.transform.SetParent(parent, false);
                Map = root.AddComponent<RpgMapPlayModeController>();
                // The road starts at the Linchao end: the ferry is not a stop yet.
                // The evening after the playbill: the road at dusk, its lanterns
                // and the troupe's stage lit for the one night.
                Map.InitializeCampaign(0, GoOn, "ui.campaign_map.return.missed_tonight",
                    RpgCampaignPlace.WhiteReedEvening);
                // Missing the show is final: a stray Interact on the road
                // must not leave it. Only Return does.
                Map.CampaignRoute.LeaveOnInteract = false;
                // After the show, back on the plain, there is nothing to miss.
                Map.CampaignRoute.NothingLeftToMiss = () =>
                    regional.IsStorySettled(ReturnRegionalStoryId.ST01WhiteReedBackstage);
                Map.CampaignRoute.BindStop(RpgCampaignRoute.TroupeStop,
                    "st01.white_reed.map_label", CanEnterBackstage, OpenBackstage);
            }
            catch (Exception error)
            {
                // Without the road the opening goes on rather than stall.
                Debug.LogWarning("White Reed road unavailable; going on to M03: " + error);
                GoOn();
            }
        }

        private bool CanEnterBackstage() =>
            Route != null && Route.AtWhiteReedTroupe &&
            regional.IsStoryAvailable(ReturnRegionalStoryId.ST01WhiteReedBackstage);

        private IRpgCampaignStopView OpenBackstage()
        {
            if (!CanEnterBackstage() ||
                !regional.TryOpenStory(ReturnRegionalStoryId.ST01WhiteReedBackstage))
                return null;
            var view = regional.ActiveST01WhiteReedHost?.ActiveView;
            if (view == null)
            {
                regional.CloseActiveStory();
                return null;
            }
            // Leaving before the departure choice, or after the farewell,
            // closes the story; nothing is saved until the curtain.
            view.LeaveAfterReading = regional.CloseActiveStory;
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(view.Panel);
            RpgInputAdapter.SetUiContext();
            return view;
        }

        private void GoOn()
        {
            if (disposed) return;
            Action next = finished;
            finished = null;
            Dispose();
            next?.Invoke();
        }

        /// <summary>The playbill or the road was destroyed from outside:
        /// go on to M03 rather than leave the opening waiting on nothing.</summary>
        internal void GoOnIfLost()
        {
            if (!disposed && Card == null && Map == null)
                GoOn();
        }

        /// <summary>Teardown of the owning opening: its children are being
        /// destroyed with it, so drop the road and its root without
        /// deactivating or destroying them here.</summary>
        internal void Abandon()
        {
            if (disposed) return;
            disposed = true;
            finished = null;
            WalkingWest = null;
            card?.Dispose();
            card = null;
            regional.Dispose();
            Map = null;
            root = null;
        }

        internal void LayoutForViewportAspect(float aspect) => Card?.LayoutForViewportAspect(aspect);

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            finished = null;
            WalkingWest = null;
            card?.Dispose();
            card = null;
            regional.Dispose();
            var current = Map;
            Map = null;
            if (current != null) current.Shutdown();
            if (root != null) RpgUiTheme.SafeDestroyCanvas(root);
            root = null;
        }
    }
}
