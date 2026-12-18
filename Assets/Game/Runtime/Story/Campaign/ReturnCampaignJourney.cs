using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    /// <summary>Optional trips from the existing post-workshop story ledger.</summary>
    internal sealed class ReturnCampaignJourney
    {
        internal const string FootingKey = "rpg.story.map.white-reed.footing";
        private readonly Transform parent;
        private readonly Func<string, int> read;
        private readonly Action<string, int> write;
        private readonly ReturnMidgameFlowHost flow;
        private readonly ReturnStoryLedgerHost ledger;
        private readonly ReturnRosterCasesHubHost cases;
        private readonly ReturnRegionalStoriesHubHost regional;
        private M08FirstWorldNoticeHost notice;
        private Canvas morning;
        private int arrival;
        private bool transitioning;

        internal RpgMapPlayModeController Map { get; private set; }
        /// <summary>RC-05 on the hill path and the salt landing (this departure).</summary>
        internal RC05MountainRoadVisit MountainRoad { get; private set; }
        /// <summary>ST-06: Tao Ji at the stage where Qiaoxi's well was (this departure).</summary>
        internal ST06WhiteReedStageVisit Homecoming { get; private set; }
        internal M08FirstWorldNoticeView Notice => notice?.ActiveView;

        internal ReturnCampaignJourney(Transform parent, Func<string, int> read,
            Action<string, int> write, ReturnMidgameFlowHost flow, ReturnHarborCommandHubHost hub)
        {
            this.parent = parent;
            this.read = read;
            this.write = write;
            this.flow = flow;
            ledger = hub.LedgerHost;
            cases = hub.RosterHub;
            regional = hub.RegionalHub;
        }

        internal void OfferDeparture()
        {
            ReturnStoryLedgerView view = ledger.ActiveView;
            var stage = flow.EvaluateNextRequiredStage();
            int sequence = read(M05LandingFacts.ArrivalSequenceKey);
            if (view == null || view.IsDisposed || sequence < 0) return;
            if (stage == ReturnMidgameStage.M08FirstWorldNotice ||
                stage == ReturnMidgameStage.M09BerthTable)
                view.OfferDeparture(stage == ReturnMidgameStage.M08FirstWorldNotice,
                    () => Depart(view, stage, sequence));
        }

        private void Depart(ReturnStoryLedgerView view, ReturnMidgameStage stage, int sequence)
        {
            if (transitioning || Map != null || notice != null || parent == null) return;
            transitioning = true;
            try
            {
                if (stage != flow.EvaluateNextRequiredStage() ||
                    sequence != read(M05LandingFacts.ArrivalSequenceKey) ||
                    view != ledger.ActiveView || !view.DepartureButton.isActiveAndEnabled) return;
                arrival = sequence;
                view.Suspend(true);
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(null);
                if (stage == ReturnMidgameStage.M08FirstWorldNotice)
                {
                    RestUntilDawn();
                    return;
                }

                var root = new GameObject("Campaign journey");
                root.transform.SetParent(parent, false);
                Map = root.AddComponent<RpgMapPlayModeController>();
                Map.InitializeCampaign(read(FootingKey), ReturnToLedger);
                Map.CampaignRoute.BindStop(RpgCampaignRoute.FerryStop,
                    "rc01.white_reed.map_label", CanInvestigate, OpenCase);
                // RC-05: the hill path toward Zhongling and the salt landing.
                var route = Map.CampaignRoute;
                MountainRoad = new RC05MountainRoadVisit(parent, read, write,
                    () => Map != null && Map.CampaignRoute == route && OnTheRoadThisArrival(),
                    () => route.StopHere,
                    () => cases.IsCaseAvailable(ReturnRosterCaseId.RC05ThirdSquad));
                MountainRoad.Bind(route);
                // The troupe played its one night between M02 and M03
                // (ReturnWhiteReedDetour); by now it has moved on.
                Map.CampaignRoute.ClearTroupe();
                // ST-06: the empty stage stands on Qiaoxi's filled-in well,
                // and Tao Ji, home from Red Salt, stands in front of it.
                Homecoming = new ST06WhiteReedStageVisit(parent, read, write,
                    () => Map != null && Map.CampaignRoute == route && OnTheRoadThisArrival(),
                    () => route.StopHere);
                Homecoming.Bind(route);
            }
            catch
            {
                Close();
                view.Suspend(false);
                throw;
            }
            finally { transitioning = false; }
        }

        // The player explicitly ends the night. The original notice host
        // checks the live morning scene again when the player signs off.
        private void RestUntilDawn()
        {
            morning = RpgUiTheme.CreateScreenCanvas(parent, "Linchao morning", 139);
            var sea = new FogSeaStage((RectTransform)morning.transform, RpgPixelArtManifest.LoadDefault());
            sea.ShowAmbient(0f);
            sea.Root.anchorMin = sea.Root.anchorMax = new Vector2(0.5f, 1f);
            sea.Root.localScale = Vector3.one * 0.80f;
            sea.Root.anchoredPosition = new Vector2(0f, -120f);
            notice = new M08FirstWorldNoticeHost(parent,
                () => morning != null && morning.isActiveAndEnabled && sea.Root.gameObject.activeInHierarchy,
                read, write);
            if (!notice.TryOpen())
            {
                ReturnToLedger();
                return;
            }
            var opened = Notice;
            opened.AcknowledgeButton.onClick.AddListener(() =>
            {
                if (opened.IsDelivered && notice != null) ReturnToLedger();
            });
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(opened.Panel);
        }

        internal bool AtWhiteReedFerry => Map != null && Map.CampaignRoute.AtFerry &&
            arrival == read(M05LandingFacts.ArrivalSequenceKey);

        // The road's cases run before the M10 assembly, in this arrival only.
        private bool OnTheRoadThisArrival() =>
            arrival == read(M05LandingFacts.ArrivalSequenceKey) &&
            flow.EvaluateNextRequiredStage() == ReturnMidgameStage.M09BerthTable;

        private bool CanInvestigate() =>
            AtWhiteReedFerry && flow.EvaluateNextRequiredStage() == ReturnMidgameStage.M09BerthTable &&
            cases.IsCaseAvailable(ReturnRosterCaseId.RC01ChenYan);

        private IRpgCampaignStopView OpenCase()
        {
            if (!CanInvestigate() || !cases.TryOpenCase(ReturnRosterCaseId.RC01ChenYan))
                return null;
            var view = cases.ActiveRC01Host.ActiveView;
            view.LeaveAfterReading = cases.CloseActiveCase;
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(view.Panel);
            RpgInputAdapter.SetUiContext();
            return view;
        }

        private void ReturnToLedger()
        {
            if (!ledger.IsOpen) return;
            Close();
            ledger.ActiveView.Suspend(false);
            if (!ledger.TryOpenOrRefresh()) return;
            OfferDeparture();
            var button = ledger.ActiveView?.DepartureButton;
            if (button != null) button.Select();
        }

        internal void Close()
        {
            notice?.Dispose();
            notice = null;
            if (morning != null) RpgUiTheme.SafeDestroyCanvas(morning.gameObject);
            morning = null;
            var current = Map;
            Map = null;
            MountainRoad?.Dispose();
            MountainRoad = null;
            Homecoming?.Dispose();
            Homecoming = null;
            if (current == null) return;
            cases.CloseActiveCase();
            regional.CloseActiveStory();
            int? footing = current.CampaignRoute?.Footing;
            current.Shutdown();
            RpgUiTheme.SafeDestroyCanvas(current.gameObject);
            if (footing.HasValue && arrival == read(M05LandingFacts.ArrivalSequenceKey) &&
                flow.EvaluateNextRequiredStage() == ReturnMidgameStage.M09BerthTable &&
                read(FootingKey) != footing)
                write(FootingKey, footing.Value);
        }
    }
}
