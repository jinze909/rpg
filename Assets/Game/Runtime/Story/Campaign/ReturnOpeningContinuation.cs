using System;
using GamingIsLove.Makinom;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Rpg.Runtime
{
    /// <summary>Owns the story panels that follow the memorial play.</summary>
    public sealed class ReturnOpeningContinuation : MonoBehaviour
    {
        private M00HanQiaoMeetingView meeting;
        private M01WestLaneView westLane;
        private M01DockBriefingView dock;
        private M02HarborVisit harborVisit;
        private M02QiQueNightView qiQueNight;
        // M02 night: the thieves at Qi Que's warehouse are fought off before
        // the conversation (FUN-001). Fought once per opening session.
        private M02WarehouseFight warehouseFight;
        private bool warehouseFightDone;
        private M03LuJunView luJun;
        private M03LuJunEncounter completedLuJun;
        private M04XiaodouFarewellView xiaodouFarewell;
        private M04XiaodouFarewell completedXiaodou;
        private bool xiaodouPending;
        private M04QiQueCupView qiQueCup;
        private M04QiQueCupEncounter completedCup;
        private bool cupPending;
        private M04DockPreflightView dockPreflight;
        private bool dockPreflightPending;
        private M04DockVerification dockVerification;
        private M04ToM05SeaCrossingHost seaCrossing;
        private M06MineCampSceneHost mineCamp;
        private M05RedSaltHarborSceneHost redSaltHarbor;
        private RpgStoryPauseView storyPause;
        private bool storyPauseFromGameplay;
        private GameObject storyPauseSelection;
        private int storyPauseResumedFrame = -1;
        public M04ToM05SeaCrossingHost ActiveSeaCrossing => seaCrossing;
        public M04XiaodouFarewellView ActiveXiaodouFarewell => xiaodouFarewell;
        public M04QiQueCupView ActiveQiQueCup => qiQueCup;
        public M04DockPreflightView ActiveDockPreflight => dockPreflight;
        public M04DockVerification ActiveDockVerification => dockVerification;
        public M06MineCampSceneHost ActiveMineCamp => mineCamp;
        public M05RedSaltHarborSceneHost ActiveRedSaltHarbor => redSaltHarbor;
        /// <summary>True while the opening's story scenes are paused.</summary>
        public bool IsStoryPaused => storyPause != null;
        private Action onFinished;
        private bool ransomCountPending;
        private bool meetingFinished;
        private bool qiQueNightPending;
        // The debt discovery for the night walk to Qi Que's warehouse under
        // way on the held M02 town (null when no such walk is under way).
        private bool? qiQueWalkDebt;
        private bool luJunPending;
        private M01PensionChoice? pensionChoice;
        private float layoutAspect;

        // M00 writes a canonical 0/1 choice. A malformed saved value must not
        // invent a remembered stage prompt in either West Lane or M04.
        public static bool TryReadXiaodouPrompted(
            Func<string, int> getInt, out bool prompted)
        {
            prompted = false;
            if (getInt == null)
                return false;
            int value = getInt(M00MemorialSquare.XiaodouPromptedKey);
            if (value != 0 && value != 1)
                return false;
            prompted = value == 1;
            return true;
        }

        private static bool TryReadXiaodouPrompted(out bool prompted)
        {
            prompted = false;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryReadXiaodouPrompted(
                key => variables.GetInt(key), out prompted);
        }

        // Starting a new M03 voyage choice invalidates downstream outcomes
        // from an earlier passage. A previous ship, roster, fog leg, or
        // physical farewell gift must never become facts of the new trip.
        // No new save authority is introduced; the existing Makinom keys
        // are reset before the next route is chosen.
        public static bool TryResetPreviousOutboundFacts(Action<string, int> setInt) =>
            VisitPreviousOutboundResetWrites(setInt);

        public static bool HasPreviousOutboundFacts(Func<string, int> getInt)
        {
            if (getInt == null)
                return false;
            try
            {
                bool hasFacts = false;
                bool completed = VisitPreviousOutboundResetWrites((key, _) =>
                {
                    if (!hasFacts)
                        hasFacts = getInt(key) != 0;
                });
                return hasFacts || !completed;
            }
            catch (Exception)
            {
                // If the store could not be read, never silently allow replacement.
                return true;
            }
        }

        // This is only a visit to the ordered reset plan. Keep delegated overloads
        // callback-only; do not read, write or resolve a native variable store here.
        private static bool VisitPreviousOutboundResetWrites(Action<string, int> setInt)
        {
            if (setInt == null)
                return false;

            // Invalidate every published completion flag first. If a later
            // field reset fails, no previous voyage result can be read back
            // as a completed M04/sea leg while the new visit is pending.
            setInt(M04DepartureFacts.ConfirmedKey, 0);
            setInt(M04RosterFacts.ReconciledKey, 0);
            setInt(FogListeningFacts.CompletedKey, 0);
            setInt(M04QiQueCupFacts.CupCarriedKey, 0);
            setInt(M04XiaodouFarewellFacts.RealLineKey, 0);
            // The next voyage must not inherit letters left or accepted at
            // the previous outer-harbor visit.
            setInt(M05LettersFacts.DecisionKey, 0);
            setInt(M05LettersFacts.DecisionArrivalIdentityKey, 0);
            setInt(M05LandingFacts.ConfirmedKey, 0);
            // A new voyage must not inherit M05 locations visited on an
            // earlier crossing, even if a subsequent reset is interrupted.
            setInt(M05HarborVisitFacts.VisitedMaskKey, 0);
            // The next voyage must start at the actual landing berth, not
            // resume coordinates from a prior confirmed voyage.
            setInt(M05HarborPositionFacts.PositionKey, 0);
            setInt(M05HarborPositionFacts.PositionArrivalIdentityKey, 0);

            // All later confirmed stories belong to the old voyage as well.
            // Invalidate their public markers BEFORE clearing individual
            // fields. A failed later write must never allow old outcomes,
            // rescued people, route costs or the final roll-call to be read as
            // part of a fresh M03 departure.
            setInt(M06MineCampReconFacts.ObservedMaskKey, 0);
            setInt(M06RescuePlanFacts.ConfirmedKey, 0);
            setInt(M07ExtractionFacts.ConfirmedKey, 0);
            setInt(M08DockTruthFacts.ConfirmedKey, 0);
            setInt(M08FirstWorldNoticeFacts.ConfirmedKey, 0);
            setInt(M08WorkshopDepositFacts.CompletedKey, 0);
            setInt(M09BerthTableFacts.ConfirmedKey, 0);
            setInt(M09BerthTableFacts.ShipwrightFeePaidInWorldKey, 0);
            setInt(M09BerthTableFacts.ShipwrightFeePaidInWorldArrivalKey, 0);
            setInt(M10AssemblyFacts.ConfirmedKey, 0);
            setInt(M11ReverseRescueFacts.ConfirmedKey, 0);
            setInt(M12BridgeTruthFacts.ConfirmedKey, 0);
            setInt(M13DepartureRiskFacts.DepartureConfirmedKey, 0);
            setInt(M14FinalPassageFacts.ConfirmedKey, 0);
            setInt(M15FinalRollCallFacts.ConfirmedKey, 0);
            setInt(M16EpilogueFacts.ConfirmedKey, 0);
            setInt(RC01ChenYanFacts.ConfirmedKey, 0);
            setInt(RC02ZhengYuanFacts.ConfirmedKey, 0);
            setInt(RC03BaijiMineFacts.ConfirmedKey, 0);
            setInt(RC04DingYueReefFacts.ConfirmedKey, 0);
            setInt(RC05ThirdSquadFacts.ConfirmedKey, 0);
            setInt(ST06TaoJiHomecomingFacts.ConfirmedKey, 0);

            setInt(ReturnCampaignJourney.FootingKey, 0);
            return M04DepartureFacts.TryResetForNewVisit(setInt) &&
                M04RosterFacts.TryResetForNewVisit(setInt) &&
                FogListeningFacts.TryResetForNewLeg(setInt) &&
                M05LandingFacts.TryResetForNewVisit(setInt) &&
                M06MineCampReconFacts.TryResetForNewVoyage(setInt) &&
                M06RescuePlanFacts.TryResetForNewVoyage(setInt) &&
                M07ExtractionFacts.TryResetForNewVoyage(setInt) &&
                M08DockTruthFacts.TryResetForNewVoyage(setInt) &&
                M08CourtyardDinnerFacts.TryResetForNewVoyage(setInt) &&
                M08FirstWorldNoticeFacts.TryResetForNewVoyage(setInt) &&
                M08WorkshopDepositFacts.TryResetForNewVoyage(setInt) &&
                M09BerthTableFacts.TryResetForNewVoyage(setInt) &&
                M10AssemblyFacts.TryResetForNewVoyage(setInt) &&
                M11ReverseRescueFacts.TryResetForNewVoyage(setInt) &&
                M12BridgeTruthFacts.TryResetForNewVoyage(setInt) &&
                M13DepartureRiskFacts.TryResetForNewVoyage(setInt) &&
                M14FinalPassageFacts.TryResetForNewVoyage(setInt) &&
                M15FinalRollCallFacts.TryResetForNewVoyage(setInt) &&
                M16EpilogueFacts.TryResetForNewVoyage(setInt) &&
                RC01ChenYanFacts.TryResetForNewVoyage(setInt) &&
                RC02ZhengYuanFacts.TryResetForNewVoyage(setInt) &&
                RC03BaijiMineFacts.TryResetForNewVoyage(setInt) &&
                RC04DingYueReefFacts.TryResetForNewVoyage(setInt) &&
                RC05ThirdSquadFacts.TryResetForNewVoyage(setInt) &&
                ST06TaoJiHomecomingFacts.TryResetForNewVoyage(setInt);
        }

        private static bool TryResetPreviousOutboundFacts()
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryResetPreviousOutboundFacts(
                (key, value) => variables.Set(key, value));
        }

        internal void Begin(Action finished)
        {
            onFinished = finished;
            gameObject.AddComponent<M00RollCallSession>().Begin(_ => OpenMeeting());
        }

        /// <summary>
        /// Title Continue: pick the saved story up at Xiaodou's M04 farewell,
        /// the M05 harbor, the M06 camp, the voyage home or the post-M07
        /// campaign entry instead of starting at M00. Driven by this
        /// component's Update like the live mine camp, and finished through
        /// the same CloseOpening (pause, return to title, or the end of the
        /// flow). False, without calling finished, when the saved facts no
        /// longer name that point; the title then stays where it is.
        /// </summary>
        public bool BeginResume(ReturnStoryResumePoint point, Action finished)
        {
            if (finished == null)
                throw new ArgumentNullException(nameof(finished));
            if (onFinished != null || mineCamp != null || redSaltHarbor != null)
                return false;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return false;

            Func<string, int> read = key => variables.GetInt(key);
            Action<string, int> write = (key, value) => variables.Set(key, value);
            if (point == ReturnStoryResumePoint.M04XiaodouFarewell)
                return BeginM04Resume(read, finished);
            if (point == ReturnStoryResumePoint.M05RedSaltHarbor)
            {
                if (!M05RedSaltHarborSceneHost.TryCreateResume(
                        transform, point, read, write, OpenMineCamp, CloseOpening,
                        out M05RedSaltHarborSceneHost resumedHarbor))
                    return false;
                onFinished = finished;
                redSaltHarbor = resumedHarbor;
                return true;
            }
            if (!M06MineCampSceneHost.TryCreateResume(
                    transform, point, read, write, CloseOpening, out M06MineCampSceneHost resumed))
                return false;
            onFinished = finished;
            mineCamp = resumed;
            return true;
        }

        // M04 picks up at Xiaodou's dockside farewell with the saved M03
        // route kept: no bridge battle, no Lu Jun camp and no M03 reset. The
        // farewell and cup replay (their own resets clear only their own
        // answers); the preflight then reaches the wharf, the cast-off, or a
        // sailed leg's crossing, exactly as the continuous opening does.
        private bool BeginM04Resume(Func<string, int> read, Action finished)
        {
            if (ReturnStoryResume.Evaluate(read) != ReturnStoryResumePoint.M04XiaodouFarewell)
                return false;
            onFinished = finished;
            QueueXiaodouFarewell();
            if (xiaodouFarewell != null)
                return true;
            // The farewell could not open: leave nothing half started.
            xiaodouPending = false;
            onFinished = null;
            return false;
        }

        private void OpenMeeting()
        {
            var sequence = new M00HanQiaoMeetingSequence();
            sequence.Begin();
            meeting = new M00HanQiaoMeetingView(transform, sequence,
                _ => FinishMeeting(), RecordRansomCount);
        }

        private void RecordRansomCount()
        {
            ransomCountPending = !M00HanRansomFacts.TryRecordConfirmedCount();
        }

        private void FinishMeeting()
        {
            meetingFinished = true;
            OpenWestLaneWhenReady();
        }

        private void OpenWestLaneWhenReady()
        {
            if (!meetingFinished || ransomCountPending ||
                !M00RollCallFacts.TryRead(out M00RollCallOutcome outcome) ||
                !TryReadXiaodouPrompted(out bool prompted))
                return;

            meeting.Dispose();
            meeting = null;
            meetingFinished = false;
            // Walk from Han Qiao's door behind the memorial through town to
            // the West Lane; the door scene opens when the player knocks.
            WalkThroughTown("M01 walk to the West Lane", "han_qiao_house_door", "jiang_house_door",
                Text("walk.m01.west_lane.goal", RpgUiLocalization.English),
                Text("walk.m01.west_lane.goal", RpgUiLocalization.Chinese),
                backdrop => westLane = new M01WestLaneView(transform, outcome, prompted,
                    FinishWestLane, onLocation: backdrop != null),
                Text("walk.m01.west_lane.arrive", RpgUiLocalization.English),
                Text("walk.m01.west_lane.arrive", RpgUiLocalization.Chinese));
        }

        // Walk copy lives in the EchoWell StringTables (M9).
        private static string Text(string key, string language) =>
            RpgUiLocalization.Get(key, language);

        private LinchaoTownWalk townWalk;
        public LinchaoTownWalk ActiveTownWalk => townWalk;
        // The arrived walk whose town stays on screen behind the door scene.
        private LinchaoTownWalk sceneBackdrop;
        public LinchaoTownWalk ActiveSceneBackdrop => sceneBackdrop;

        // A town walk is presentation between two scenes. On arrival the
        // town stays on screen and the door scene plays on location over it
        // (next receives that held walk). Without the town assets the next
        // scene opens directly on its own card (next receives null), as it
        // always did.
        private void WalkThroughTown(string name, string from, string to,
            string english, string chinese, Action<LinchaoTownWalk> next,
            string englishArrive, string chineseArrive,
            LinchaoTimeOfDay timeOfDay = LinchaoTimeOfDay.Day)
        {
            LinchaoTownWalk walk = null;
            try
            {
                walk = LinchaoTownWalk.Begin(transform, name, from, to, english, chinese, () =>
                {
                    townWalk = null;
                    try
                    {
                        if (walk.IsHolding)
                            LinchaoDoorCast.FaceSpeaker(walk, to);
                    }
                    catch (Exception error)
                    {
                        // The scene still opens where the player stopped.
                        Debug.LogWarning("Linchao door cast unavailable: " + error);
                    }
                    OpenOnLocation(walk, next);
                }, englishArrive, chineseArrive, holdWorldOnArrival: true);
            }
            catch (Exception error)
            {
                Debug.LogWarning("Linchao town walk unavailable; opening the next scene directly: " + error);
                walk = null;
            }
            if (walk == null)
            {
                townWalk = null;
                next(null);
                return;
            }
            townWalk = walk;
            LinchaoSquareWorld world = walk.World;
            try
            {
                // Whoever the door scene is with waits there (LinchaoDoorCast).
                LinchaoDoorCast.StandAt(world, to);
            }
            catch (Exception error)
            {
                Debug.LogWarning("Linchao door cast unavailable: " + error);
            }
            if (world != null && timeOfDay != LinchaoTimeOfDay.Day)
            {
                try
                {
                    world.SetTimeOfDay(timeOfDay);
                }
                catch (Exception error)
                {
                    // The walk still works in daylight.
                    Debug.LogWarning("Linchao time of day unavailable: " + error);
                }
            }
        }

        private void OpenOnLocation(LinchaoTownWalk walk, Action<LinchaoTownWalk> next)
        {
            ReleaseSceneBackdrop();
            sceneBackdrop = walk != null && walk.IsHolding ? walk : null;
            try
            {
                next(sceneBackdrop);
            }
            catch
            {
                // A scene that failed to open must not leave the town frozen
                // on screen behind nothing.
                ReleaseSceneBackdrop();
                throw;
            }
        }

        private void ReleaseSceneBackdrop()
        {
            LinchaoTownWalk backdrop = sceneBackdrop;
            sceneBackdrop = null;
            if (!ReferenceEquals(backdrop, null))
                backdrop.Release();
        }

        private void FinishWestLane(M01PensionChoice choice)
        {
            pensionChoice = choice;
            FinishAfterRecordingChoice();
        }

        private void FinishAfterRecordingChoice()
        {
            if (!pensionChoice.HasValue ||
                !M01HomecomingResponse.TryRecordPensionChoice(pensionChoice.Value))
                return;

            M01PensionChoice recordedChoice = pensionChoice.Value;
            pensionChoice = null;
            westLane.Dispose();
            westLane = null;
            // Leave Aunt Jiang's door before walking on: the next walk builds
            // its own town and camera.
            ReleaseSceneBackdrop();
            WalkThroughTown("M01 walk to the warehouse docks", "jiang_house_door", "warehouse_door",
                Text("walk.m01.warehouse.goal", RpgUiLocalization.English),
                Text("walk.m01.warehouse.goal", RpgUiLocalization.Chinese),
                backdrop => dock = new M01DockBriefingView(transform,
                    () => OpenHarbor(recordedChoice), onLocation: backdrop != null),
                Text("walk.m01.warehouse.arrive", RpgUiLocalization.English),
                Text("walk.m01.warehouse.arrive", RpgUiLocalization.Chinese));
        }

        public M02HarborVisit ActiveHarborVisit => harborVisit;
        public M02QiQueNightView ActiveQiQueNight => qiQueNight;
        /// <summary>The M02 night warehouse fight while it is on screen.</summary>
        public M02WarehouseFight ActiveWarehouseFight =>
            warehouseFight != null && !warehouseFight.IsDisposed ? warehouseFight : null;

        // M02 is reached on foot: from Qi Que's warehouse up to the harbor
        // office, where Han Qiao's desk plays on location. The visit then
        // walks the player on through the same held town (WalkHarborTo):
        // to the ferry warehouse, to the archive at dusk and round to the
        // front hall. Without the town M02 opens on its cards as before.
        private void OpenHarbor(M01PensionChoice recordedChoice)
        {
            dock.Dispose();
            dock = null;
            // Leave the warehouse door before walking on: the next walk builds
            // its own town and camera.
            ReleaseSceneBackdrop();
            WalkThroughTown("M02 walk to the harbor office", M02HarborTown.StartMarker,
                M02HarborTown.HarborOfficeDoorMarker,
                M02HarborTown.HarborOfficeGoalEnglish, M02HarborTown.HarborOfficeGoalChinese,
                backdrop => OpenHarborVisit(recordedChoice, backdrop),
                M02HarborTown.HarborOfficeArriveEnglish, M02HarborTown.HarborOfficeArriveChinese);
            // The old bridge keeper and the archive clerk are out today.
            if (townWalk != null)
                M02HarborTown.Populate(townWalk.World);
        }

        private void OpenHarborVisit(M01PensionChoice recordedChoice, LinchaoTownWalk backdrop)
        {
            bool onLocation = backdrop != null;
            Func<M02HarborPlace, Action, bool> walkTo = null;
            if (onLocation)
            {
                try
                {
                    M02HarborTown.TakePlace(backdrop, M02HarborPlace.HarborOffice);
                    walkTo = WalkHarborTo;
                }
                catch (Exception exception)
                {
                    // The town could not take the office: the visit still
                    // opens, on its cards, so M02 never stalls.
                    Debug.LogWarning("M02 harbor office could not open on location: " + exception.Message);
                    LeaveHarborTown();
                    RpgInputAdapter.SetUiContext();
                    onLocation = false;
                    walkTo = null;
                }
            }
            harborVisit = new M02HarborVisit(transform, recordedChoice, QueueQiQueNight, onLocation, walkTo);
        }

        // The visit asks to walk on to its next place; the held town walks
        // there and the scene opens on arrival. False opens it at once.
        private bool WalkHarborTo(M02HarborPlace place, Action arrived)
        {
            LinchaoTownWalk walk = sceneBackdrop;
            if (walk == null || !walk.IsHolding)
            {
                LeaveHarborTown();
                return false;
            }
            bool started = false;
            try
            {
                started = M02HarborTown.ContinueTo(walk, place, () => ArriveInHarbor(walk, place, arrived));
            }
            catch (Exception error)
            {
                Debug.LogWarning("M02 walk to " + place + " unavailable; continuing on the cards: " + error);
                started = false;
            }
            if (!started)
            {
                // The walk may have switched to gameplay input before failing.
                RpgInputAdapter.SetUiContext();
                LeaveHarborTown();
            }
            return started;
        }

        private void ArriveInHarbor(LinchaoTownWalk walk, M02HarborPlace place, Action arrived)
        {
            M02HarborVisit visit = harborVisit;
            if (visit == null || visit.IsDisposed || !ReferenceEquals(walk, sceneBackdrop))
            {
                // The visit is gone: do not leave the town held on screen
                // behind nothing.
                if (ReferenceEquals(walk, sceneBackdrop))
                    ReleaseSceneBackdrop();
                return;
            }
            M02HarborTown.TakePlace(walk, place);
            try
            {
                arrived();
            }
            catch
            {
                // A scene that failed to open must not leave the town frozen
                // on screen behind nothing; the rest of M02 uses its cards.
                RpgInputAdapter.SetUiContext();
                LeaveHarborTown();
                throw;
            }
        }

        // The town is gone or cannot walk on: release it and let the rest
        // of M02 open on its cards.
        private void LeaveHarborTown()
        {
            ReleaseSceneBackdrop();
            harborVisit?.LeaveLocation();
        }

        // The held town can be destroyed while walking or mid-dialogue.
        // Preserve the current conversation instead of reopening it from page one.
        private void RecoverLostHarborWalk()
        {
            LinchaoTownWalk walk = sceneBackdrop;
            if (walk != null && walk.World != null && !walk.World.IsDisposed)
                return;
            bool lostHeldBackdrop = !ReferenceEquals(walk, null);
            // The stage can disappear before its controller. Stop that walk
            // as well so it cannot leave a flat canvas active behind the card.
            if (walk != null)
                ReleaseSceneBackdrop();
            if (harborVisit != null && (harborVisit.IsWalking || harborVisit.OnLocation))
            {
                sceneBackdrop = null;
                // A failed walk needs to give input back to the next card.
                // An active scene already owns UI input: leave its focus alone.
                if (harborVisit.IsWalking)
                    RpgInputAdapter.SetUiContext();
                harborVisit.LeaveLocation();
            }
            if (lostHeldBackdrop && westLane != null && westLane.OnLocation)
            {
                sceneBackdrop = null;
                westLane.RestoreLostWorldBackdrop();
            }
            if (lostHeldBackdrop && dock != null && dock.OnLocation)
            {
                sceneBackdrop = null;
                dock.RestoreLostWorldBackdrop();
            }
            if (lostHeldBackdrop && qiQueNight != null && qiQueNight.OnLocation)
            {
                sceneBackdrop = null;
                qiQueNight.RestoreLostWorldBackdrop();
            }
            if (qiQueWalkDebt.HasValue && qiQueNight == null && warehouseFight == null && onFinished != null)
            {
                bool debtKnown = qiQueWalkDebt.Value;
                qiQueWalkDebt = null;
                sceneBackdrop = null;
                RpgInputAdapter.SetUiContext();
                OpenQiQueAtWarehouse(null, debtKnown);
            }
        }

        private void QueueQiQueNight()
        {
            // M02's completed office and review are no longer active while
            // the optional dock-warehouse conversation is on screen.
            harborVisit?.Dispose();
            harborVisit = null;
            qiQueNightPending = true;
            OpenQiQueNightWhenReady();
        }

        private void OpenQiQueNightWhenReady()
        {
            if (!qiQueNightPending || qiQueNight != null || warehouseFight != null || onFinished == null ||
                !M02QiQueDebtFacts.TryRead(out bool debtKnown))
                return;

            // Only a question asked at Han Qiao's desk reveals the mortgage.
            // The night conversation neither invents that discovery nor books a ship.
            qiQueNightPending = false;
            WalkToQiQueAtNight(debtKnown);
        }

        // Night falls as the player leaves Han Qiao's door and walks back to
        // the dock warehouse, where Qi Que's conversation plays on location.
        // The held M02 town walks on; without it a night walk starts from
        // the harbor office; without the town the scene opens on its card.
        private void WalkToQiQueAtNight(bool debtKnown)
        {
            LinchaoTownWalk held = sceneBackdrop;
            if (held != null && held.IsHolding)
            {
                bool started = false;
                try
                {
                    started = M02HarborTown.ContinueTo(held, M02HarborPlace.QiQueWarehouse,
                        () => ArriveAtQiQue(held, debtKnown));
                }
                catch (Exception error)
                {
                    Debug.LogWarning("M02 night walk unavailable; opening Qi Que's warehouse directly: " + error);
                    started = false;
                }
                if (started)
                {
                    qiQueWalkDebt = debtKnown;
                    return;
                }
                RpgInputAdapter.SetUiContext();
                ReleaseSceneBackdrop();
                OpenQiQueAtWarehouse(null, debtKnown);
                return;
            }
            ReleaseSceneBackdrop();
            const M02HarborPlace night = M02HarborPlace.QiQueWarehouse;
            WalkThroughTown("M02 walk to the dock warehouse at night", M02HarborTown.HarborOfficeDoorMarker,
                M02HarborTown.QiQueWarehouseDoorMarker,
                M02HarborTown.GoalEnglish(night), M02HarborTown.GoalChinese(night),
                backdrop => OpenQiQueAtWarehouse(backdrop, debtKnown),
                M02HarborTown.ArriveEnglish(night), M02HarborTown.ArriveChinese(night),
                M02HarborTown.TimeAt(night));
            if (townWalk != null)
                M02HarborTown.Populate(townWalk.World);
        }

        private void ArriveAtQiQue(LinchaoTownWalk held, bool debtKnown)
        {
            qiQueWalkDebt = null;
            if (onFinished == null || qiQueNight != null || warehouseFight != null ||
                !ReferenceEquals(held, sceneBackdrop))
            {
                // The opening moved on: do not leave the town held behind nothing.
                if (ReferenceEquals(held, sceneBackdrop))
                    ReleaseSceneBackdrop();
                return;
            }
            OpenQiQueAtWarehouse(held, debtKnown);
        }

        private void OpenQiQueAtWarehouse(LinchaoTownWalk backdrop, bool debtKnown)
        {
            bool onLocation = backdrop != null && backdrop.IsHolding;
            if (onLocation)
                M02HarborTown.TakePlace(backdrop, M02HarborPlace.QiQueWarehouse);
            if (TryStartWarehouseFight(backdrop, debtKnown))
                return;
            OpenQiQueNight(backdrop, debtKnown, onLocation);
        }

        // Starts the thieves' fight at the warehouse door, once. Where ORK
        // cannot run it (no scene assets, as in Edit Mode) the night goes on
        // exactly as before. The fight writes no fact: win or let them go,
        // the same conversation follows.
        private bool TryStartWarehouseFight(LinchaoTownWalk backdrop, bool debtKnown)
        {
            if (warehouseFightDone || warehouseFight != null)
                return false;
            M02WarehouseFight fight = null;
            bool reported = false;
            try
            {
                fight = new M02WarehouseFight(transform, outcome =>
                {
                    if (reported) return;
                    reported = true;
                    FinishWarehouseFight(backdrop, debtKnown);
                });
            }
            catch (Exception error)
            {
                Debug.LogWarning("M02 warehouse fight could not start; the night goes on without it: " + error.Message);
                fight?.Dispose();
                warehouseFightDone = true;
                return false;
            }
            if (reported)
                return true;
            if (!fight.IsAvailable)
            {
                fight.Dispose();
                warehouseFightDone = true;
                return false;
            }
            warehouseFight = fight;
            warehouseFight.LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
            return true;
        }

        private void FinishWarehouseFight(LinchaoTownWalk backdrop, bool debtKnown)
        {
            warehouseFight = null;
            warehouseFightDone = true;
            if (onFinished == null || qiQueNight != null)
                return;
            bool onLocation = backdrop != null && backdrop.IsHolding && ReferenceEquals(backdrop, sceneBackdrop);
            OpenQiQueNight(onLocation ? backdrop : null, debtKnown, onLocation);
        }

        private void OpenQiQueNight(LinchaoTownWalk backdrop, bool debtKnown, bool onLocation)
        {
            try
            {
                qiQueNight = new M02QiQueNightView(transform, debtKnown, QueueLuJun, onLocation);
            }
            catch
            {
                // A scene that failed to open must not leave the town frozen
                // on screen behind nothing.
                RpgInputAdapter.SetUiContext();
                ReleaseSceneBackdrop();
                throw;
            }
            if (!onLocation)
                ReleaseSceneBackdrop();
        }

        private void QueueLuJun()
        {
            qiQueNight?.Dispose();
            qiQueNight = null;
            qiQueWalkDebt = null;
            if (OfferWhiteReed())
                return;
            GoOnAfterWhiteReed();
        }

        // The regional side trips (ST-02 Luting, ST-03/ST-04 Zhongling) come
        // after the troupe's night, in the same window before Lu Jun's camp.
        private void GoOnAfterWhiteReed()
        {
            whiteReed = null;
            if (OfferSideTrips())
                return;
            GoOnToLuJun();
        }

        private void GoOnToLuJun()
        {
            whiteReed = null;
            sideTrips = null;
            // Leave Linchao: Lu Jun's camp is a walk of its own.
            ReleaseSceneBackdrop();
            luJunPending = true;
            OpenLuJunWhenReady();
        }

        private ReturnWhiteReedDetour whiteReed;
        /// <summary>The playbill or the western road to the White Reed troupe
        /// between M02 and M03 (ST-01's first encounter), or null.</summary>
        public ReturnWhiteReedDetour ActiveWhiteReedDetour => whiteReed;

        // The next day at dusk, by the warehouse door: the town stays held
        // behind the playbill. Without the Makinom store the opening goes on.
        private bool OfferWhiteReed()
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null || onFinished == null)
                return false;
            whiteReed = ReturnWhiteReedDetour.TryOffer(transform, key => variables.GetInt(key),
                (key, value) => variables.Set(key, value), GoOnAfterWhiteReed);
            if (whiteReed == null)
                return false;
            LinchaoTownWalk backdrop = sceneBackdrop;
            if (backdrop != null && backdrop.IsHolding && backdrop.World != null)
            {
                try
                {
                    backdrop.World.SetTimeOfDay(LinchaoTimeOfDay.Dusk);
                }
                catch (Exception error)
                {
                    Debug.LogWarning("Linchao dusk unavailable: " + error);
                }
            }
            // The road replaces the town once the player walks west.
            whiteReed.WalkingWest = ReleaseSceneBackdrop;
            return true;
        }

        private ReturnM02SideTripWindow sideTrips;
        /// <summary>The side trips between M02 and M03 (the card naming Luting
        /// and Zhongling, a word card, or a tale under way), or null.</summary>
        public ReturnM02SideTripWindow ActiveSideTrips => sideTrips;
        /// <summary>The word from Luting, ST-02's river tale or its ending
        /// between M02 and M03, or null.</summary>
        public ReturnLutingLanternDetour ActiveLutingLanternDetour => sideTrips?.Luting;
        /// <summary>The word from Zhongling, ST-03's bathhouse tale or its
        /// ending between M02 and M03, or null.</summary>
        public ReturnZhonglingBathhouseDetour ActiveZhonglingBathhouseDetour => sideTrips?.Bathhouse;
        /// <summary>The word from the Zhongling road, ST-04's walk to the
        /// valley between M02 and M03, or null.</summary>
        public ReturnZhonglingEchoValleyDetour ActiveZhonglingEchoValleyDetour => sideTrips?.EchoValley;

        private bool OfferSideTrips()
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null || onFinished == null)
                return false;
            // Each trip's own scenery replaces the town once the player sets off.
            sideTrips = ReturnM02SideTripWindow.TryOpen(transform, key => variables.GetInt(key),
                (key, value) => variables.Set(key, value), ReleaseSceneBackdrop, GoOnToLuJun);
            return sideTrips != null;
        }

        private void OpenLuJunWhenReady()
        {
            if (!luJunPending || luJun != null || onFinished == null ||
                !M02BridgeEvidenceFacts.TryRead(out M02BridgeEvidence evidence) ||
                !M02OfficialDockFacts.TryReadEffective(out bool officialStamp) ||
                !TryResetPreviousOutboundFacts() ||
                !M03LuJunFacts.TryResetForNewVisit())
                return;

            // Use this visit's evidence and stamp. Previous M03 answers
            // must not count as choices made during the new camp visit.
            luJunPending = false;
            WalkIntoCamp(evidence, officialStamp);
        }

        private OldGuardCampWalk campWalk;
        /// <summary>The walk into Lu Jun's camp, or the held camp behind the M03 conversation.</summary>
        public OldGuardCampWalk ActiveCampWalk => campWalk;
        public M03LuJunView ActiveLuJun => luJun;

        // M03 is reached on foot: down the camp road to the player's place at
        // the end of the front rank before Lu Jun's roll table, where the
        // conversation plays on location. Without the camp assets it opens
        // on its card as before.
        private void WalkIntoCamp(M02BridgeEvidence evidence, bool officialStamp)
        {
            OldGuardCampWalk walk = null;
            try
            {
                walk = OldGuardCampWalk.BeginToRollTable(transform, "M03 walk into the old guard camp",
                    () => OpenLuJunAtTable(walk, evidence, officialStamp));
            }
            catch (Exception error)
            {
                Debug.LogWarning("Old guard camp walk unavailable; opening M03 directly: " + error);
                walk = null;
            }
            if (walk == null)
            {
                campWalk = null;
                OpenLuJun(evidence, officialStamp, null);
                return;
            }
            campWalk = walk;
        }

        private void OpenLuJunAtTable(OldGuardCampWalk walk, M02BridgeEvidence evidence, bool officialStamp)
        {
            OldGuardCampWalk backdrop = walk != null && walk.IsHolding ? walk : null;
            if (backdrop == null)
                campWalk = null;
            else
                backdrop.TakeRollCallPlace();
            try
            {
                OpenLuJun(evidence, officialStamp, backdrop);
            }
            catch
            {
                // A scene that failed to open must not leave the camp frozen
                // on screen behind nothing.
                ReleaseCampWalk();
                throw;
            }
        }

        private void OpenLuJun(M02BridgeEvidence evidence, bool officialStamp, OldGuardCampWalk backdrop)
        {
            luJun = new M03LuJunView(transform, evidence, officialStamp, FinishLuJun,
                onLocation: backdrop != null);
            if (backdrop == null)
                return;
            M03LuJunView view = luJun;
            view.InformantWalk = () => WalkToInformant(view);
            view.InformantLeft = ReturnToRollTable;
            view.Refresh();
        }

        // The optional informant is a place in the camp: the held walk walks
        // on to his tent and the view asks him on arrival, exactly as its
        // button does on the card.
        private bool WalkToInformant(M03LuJunView view)
        {
            OldGuardCampWalk walk = campWalk;
            if (walk == null || !walk.IsHolding || view != luJun)
                return false;
            return walk.ContinueToInformant(() =>
            {
                if (view != luJun || view.IsDisposed)
                {
                    // The conversation is gone: do not leave the camp held
                    // on screen behind nothing.
                    ReleaseCampWalk();
                    return;
                }
                if (campWalk != null && campWalk.IsHolding)
                    campWalk.FaceMarker(OldGuardCampWorld.InformantMarker);
                view.ArriveAtInformant();
            });
        }

        // Leaving the tent cuts straight back to the player's place in the
        // front rank (no walk back across the camp); the camera cuts with it.
        private void ReturnToRollTable()
        {
            OldGuardCampWalk walk = campWalk;
            if (walk == null || !walk.IsHolding)
                return;
            walk.TakeRollCallPlace();
        }

        private void ReleaseCampWalk()
        {
            OldGuardCampWalk walk = campWalk;
            campWalk = null;
            // A conversation hidden for the walk to the tent must come back.
            if (luJun != null && luJun.WalkingToInformant)
                luJun.CancelInformantWalk();
            if (!ReferenceEquals(walk, null))
                walk.Release();
        }

        // The camp walk can be destroyed from outside (scene teardown) while
        // the player walks to the tent: show the conversation again.
        private void RecoverLostCampWalk()
        {
            if (luJun != null && luJun.WalkingToInformant && campWalk == null)
            {
                campWalk = null;
                RpgInputAdapter.SetUiContext();
                luJun.CancelInformantWalk();
            }
        }

        private void FinishLuJun(M03LuJunEncounter result)
        {
            completedLuJun = result;
            RecordLuJunWhenReady();
        }

        private void RecordLuJunWhenReady()
        {
            if (completedLuJun == null || !M03LuJunFacts.TryRecord(completedLuJun))
                return;
            completedLuJun = null;
            QueueXiaodouFarewell();
        }

        private void QueueXiaodouFarewell()
        {
            // M03 has recorded the chosen route, but the voyage has not
            // departed: the child can still offer the dockside sweet.
            luJun?.Dispose();
            luJun = null;
            // Leave the camp: the farewell plays at the dock.
            ReleaseCampWalk();
            xiaodouPending = true;
            OpenXiaodouFarewellWhenReady();
        }

        private void OpenXiaodouFarewellWhenReady()
        {
            if (!xiaodouPending || xiaodouFarewell != null || onFinished == null ||
                !TryReadXiaodouPrompted(out bool prompted) ||
                !M04XiaodouFarewellFacts.TryResetForNewVisit())
                return;

            // Reuse only a canonical M00 answer for this farewell.
            xiaodouPending = false;
            xiaodouFarewell = new M04XiaodouFarewellView(transform, prompted,
                FinishXiaodouFarewell);
        }

        private void FinishXiaodouFarewell(M04XiaodouFarewell result)
        {
            completedXiaodou = result;
            RecordXiaodouWhenReady();
        }

        private void RecordXiaodouWhenReady()
        {
            if (completedXiaodou == null ||
                !M04XiaodouFarewellFacts.TryRecord(completedXiaodou))
                return;

            completedXiaodou = null;
            QueueQiQueCup();
        }

        private void QueueQiQueCup()
        {
            // This continuous path already included the M02 dock reunion.
            // A dockside farewell neither books the hull nor recruits her.
            xiaodouFarewell?.Dispose();
            xiaodouFarewell = null;
            cupPending = true;
            OpenQiQueCupWhenReady();
        }

        private void OpenQiQueCupWhenReady()
        {
            if (!cupPending || qiQueCup != null || onFinished == null ||
                !M02QiQueDebtFacts.TryRead(out bool debtKnown) ||
                !M04QiQueCupFacts.TryResetForNewVisit())
                return;

            // Replay cannot inherit a cup from an earlier finished journey.
            // Actual handover is recorded only after this scene completes.
            cupPending = false;
            qiQueCup = new M04QiQueCupView(transform, true, debtKnown,
                FinishQiQueCup);
        }

        private void FinishQiQueCup(M04QiQueCupEncounter result)
        {
            completedCup = result;
            RecordCupWhenReady();
        }

        private void RecordCupWhenReady()
        {
            if (completedCup == null || !M04QiQueCupFacts.TryRecord(completedCup))
                return;
            completedCup = null;
            QueueDockPreflight();
        }

        private void QueueDockPreflight()
        {
            // The cup is really carried, but this M03 route selection has
            // not placed a hull, crew or landing receiver at the dock.
            qiQueCup?.Dispose();
            qiQueCup = null;
            dockPreflightPending = true;
            OpenDockPreflightWhenReady();
        }

        private void OpenDockPreflightWhenReady()
        {
            if (!dockPreflightPending || dockPreflight != null ||
                onFinished == null ||
                !M03LuJunFacts.TryRead(out _, out _,
                    out M03VoyageChoice? route) || !route.HasValue)
                return;

            // A validated M03 saved choice selects the dialogue, but does
            // not confirm readiness, sail, or generate M05 arrival facts.
            dockPreflight = new M04DockPreflightView(
                transform, route.Value, FinishDockPreflight);
            dockPreflightPending = false;
        }

        /// <summary>
        /// Only a confirmed, unsailed M04 departure for the precise M03 route
        /// chosen this visit can offer a real cast-off. A gift or route option
        /// by itself cannot launch the vessel; corrupt flags and stale routes
        /// are ignored instead of creating new voyage facts.
        /// </summary>
        public static bool TryReadCurrentCastOff(
            Func<string, int> getInt, out M04DepartureRecord? departure)
        {
            return TryReadCurrentDeparture(getInt, sailed: false, out departure);
        }

        private static bool TryReadCurrentDeparture(Func<string, int> getInt,
            bool sailed, out M04DepartureRecord? departure)
        {
            departure = null;
            if (getInt == null ||
                !M03LuJunFacts.TryRead(getInt, out _, out _,
                    out M03VoyageChoice? chosenRoute) ||
                !chosenRoute.HasValue ||
                !M04DepartureFacts.TryRead(getInt, out M04DepartureRecord? verified) ||
                !verified.HasValue ||
                verified.Value.Route != chosenRoute.Value ||
                getInt(M04DepartureFacts.SailedKey) != (sailed ? 1 : 0) ||
                (!sailed && !M04DepartureFacts.CanBeginFreshFogLeg(getInt)))
                return false;

            departure = verified;
            return true;
        }

        private void FinishDockPreflight()
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                throw new InvalidOperationException(
                    "The current voyage store is unavailable at dock preflight.");

            Func<string, int> read = key => variables.GetInt(key);
            Action<string, int> write = (key, value) => variables.Set(key, value);
            // A confirmed, unsailed departure offers the cast-off; a resumed
            // save that already sailed this route (landing still pending)
            // goes back on board for the fog leg or the landing, never to
            // the title.
            if (TryReadCurrentCastOff(read, out _) ||
                TryReadCurrentDeparture(read, sailed: true, out _))
            {
                OpenConfirmedCrossing(read, write);
                return;
            }

            // A saved route determines which dock resources are present.
            // Only a live preflight can lead to inspecting those resources.
            if (dockPreflight == null || dockPreflight.IsDisposed ||
                !CanVerifyDeparture(read, dockPreflight.Route))
            {
                CloseOpening();
                return;
            }
            dockVerification = new M04DockVerification(transform, Camera.main,
                dockPreflight.Route, read,
                manifest => ConfirmDockReadiness(manifest, read, write), CloseOpening);
            dockPreflight.Dispose();
            dockPreflight = null;
        }

        private static bool CanVerifyDeparture(Func<string, int> read, M03VoyageChoice route)
        {
            return read(M04DepartureFacts.ConfirmedKey) == 0 &&
                read(M04DepartureFacts.SailedKey) == 0 &&
                read(M04DepartureFacts.SailingSequenceKey) >= 0 &&
                read(M04DepartureFacts.SailingSequenceKey) < int.MaxValue &&
                M04DepartureFacts.CanBeginFreshFogLeg(read) &&
                M03LuJunFacts.TryRead(read, out _, out _, out M03VoyageChoice? chosen) &&
                chosen == route;
        }

        private void ConfirmDockReadiness(M04DepartureManifest manifest,
            Func<string, int> read, Action<string, int> write)
        {
            if (!TryReadCurrentCastOff(read, out M04DepartureRecord? saved))
            {
                if (!CanVerifyDeparture(read, manifest.Route) ||
                    !M04DepartureFacts.TryRecord(manifest, write))
                    throw new InvalidOperationException(
                        "The current voyage changed before its departure preparations could be verified.");
            }
            else if (saved.Value.Route != manifest.Route ||
                saved.Value.AssignedCrew != manifest.AssignedCrew ||
                saved.Value.AvailableBerths != manifest.AvailableBerths ||
                saved.Value.ReturneesToBook != manifest.ReturneesToBook ||
                saved.Value.OfficialRegistrationEffective != manifest.OfficialRegistrationEffective ||
                saved.Value.EscortFlagAccepted != manifest.EscortFlagAccepted)
            {
                throw new InvalidOperationException(
                    "The saved readiness differs from the live dock inspection.");
            }
            OpenConfirmedCrossing(read, write);
        }

        private void OpenConfirmedCrossing(Func<string, int> read, Action<string, int> write)
        {
            if (!M04ToM05SeaCrossingHost.TryOpenWithInteractiveLandingObservation(
                transform, CreateSailedFogLeg, read, write,
                outcome => OpenMineCamp(outcome), _ => CloseOpening(),
                () => OpenRedSaltHarbor(read, write),
                out M04ToM05SeaCrossingHost next))
                throw new InvalidOperationException(
                    "Unable to open the current voyage's M04-to-M05 crossing.");

            seaCrossing = next;
            // The first night at sea is read around the listening.
            seaCrossing.ShowFogNightDialogue = true;
            dockPreflight?.Dispose();
            dockPreflight = null;
            dockVerification?.Dispose();
            dockVerification = null;
        }

        // Once the landing is saved, Red Salt's outer harbor is walked on
        // foot: Seran and the three harbor conversations are found where
        // they stand. Their outcome opens the M06 mine camp like the card
        // flow did. False (no saved landing, unreadable facts) keeps the
        // card flow.
        private bool OpenRedSaltHarbor(Func<string, int> read, Action<string, int> write)
        {
            if (redSaltHarbor != null && !redSaltHarbor.IsDisposed)
                return true;
            if (!M05RedSaltHarborSceneHost.CanOpen(read))
                return false;
            redSaltHarbor = new M05RedSaltHarborSceneHost(
                transform, Camera.main, read, write, OpenMineCamp, CloseOpening);
            return true;
        }

        private void OpenMineCamp(M05OuterHarborOutcome outcome)
        {
            if (mineCamp != null) return;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                throw new InvalidOperationException(
                    "The current voyage store is unavailable when entering the M06 mine camp.");

            Func<string, int> read = key => variables.GetInt(key);
            if (!M05LandingFacts.TryRead(read, out M05LandingReport? savedLanding) ||
                !savedLanding.HasValue ||
                !SameLanding(savedLanding.Value, outcome.Landing) ||
                !M05LettersFacts.TryRead(read, out M05LetterDecision? savedLetters) ||
                savedLetters != outcome.LetterDecision)
                throw new InvalidOperationException(
                    "M06 must receive the same verified M05 landing and letter choice that completed the outer harbor.");

            Action<string, int> write = (key, value) => variables.Set(key, value);
            M06MineCampSceneHost next = new M06MineCampSceneHost(
                transform, Camera.main, read, write, CloseOpening);
            seaCrossing?.Dispose();
            seaCrossing = null;
            redSaltHarbor?.Dispose();
            redSaltHarbor = null;
            mineCamp = next;
        }

        private static bool SameLanding(M05LandingReport a, M05LandingReport b)
        {
            return a.CrewArrived == b.CrewArrived &&
                a.ReadyRescueBerths == b.ReadyRescueBerths &&
                a.TenderArrived == b.TenderArrived &&
                a.ReceiverMet == b.ReceiverMet;
        }

        /// <summary>The hull the sailed fog leg starts with; one scrape leaves it one lower.</summary>
        public const int SailedFogLegHull = 2;

        private FogListeningSession CreateSailedFogLeg()
        {
            // The first shared stretch of reef water is on the way to Red Salt.
            // It decides who reaches the harbor no more than before; a scrape
            // costs berths at the M05 arrival check (M05LandingObservationView,
            // 暂定，待 John 确认).
            return new FogListeningSession(new[]
            {
                new FogListeningCue(FogBearing.Ahead, FogCueKind.ReefSurf, 45),
                new FogListeningCue(FogBearing.Port, FogCueKind.FalseEcho, 40),
                new FogListeningCue(FogBearing.Starboard, FogCueKind.ReefSurf, 55),
                new FogListeningCue(FogBearing.Ahead, FogCueKind.FogBell, 75)
            }, maxListenFocus: 2, maxHullIntegrity: SailedFogLegHull, maxSlowAndSound: 1);
        }

        // ------------------------------------------------------------ pause
        // The opening's story scenes (Han Qiao's meeting, West Lane, the
        // dock, the harbor visit and walks, Qi Que, Lu Jun and the camp,
        // Xiaodou, the cup, the preflight) share one pause: Tab / Start, or
        // Esc / pad B, opens continue, sound, text speed, the dialogue log
        // and a confirmed return to the title. The wharf, the sea crossing,
        // Red Salt and the mine camp keep their own handling.
        private bool CanPauseStory =>
            onFinished != null && storyPause == null && dockVerification == null &&
            seaCrossing == null && mineCamp == null && redSaltHarbor == null &&
            (meeting != null || westLane != null || dock != null || harborVisit != null ||
             qiQueNight != null || luJun != null || xiaodouFarewell != null || qiQueCup != null ||
             dockPreflight != null || townWalk != null || campWalk != null ||
             (whiteReed != null && whiteReed.IsActive) ||
             (sideTrips != null && sideTrips.IsActive));

        private static bool UiCancelPressed()
        {
            EventSystem events = EventSystem.current;
            if (events == null)
                return false;
            var module = events.currentInputModule as InputSystemUIInputModule;
            if (module == null || module.cancel == null || module.cancel.action == null)
                return false;
            return module.cancel.action.WasPressedThisFrame();
        }

        private bool StoryPauseRequested()
        {
            if (RpgInputAdapter.ToggleMenuPressed())
                return true;
            return RpgInputAdapter.IsGameplayContextActive
                ? RpgInputAdapter.ReadGameplay().Back
                : UiCancelPressed();
        }

        /// <summary>Open the shared story pause over the current opening scene.</summary>
        public bool OpenStoryPause()
        {
            if (!CanPauseStory)
                return false;
            storyPauseFromGameplay = RpgInputAdapter.IsGameplayContextActive;
            EventSystem events = EventSystem.current;
            storyPauseSelection = events != null ? events.currentSelectedGameObject : null;
            float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            storyPause = new RpgStoryPauseView(transform, aspect, ResumeStoryPause, ReturnToTitleFromPause);
            RpgInputAdapter.SetUiContext();
            return true;
        }

        private void ResumeStoryPause()
        {
            if (storyPause == null)
                return;
            storyPause.Dispose();
            storyPause = null;
            storyPauseResumedFrame = Time.frameCount;
            if (storyPauseFromGameplay)
                RpgInputAdapter.SetGameplayContext();
            else
                RpgInputAdapter.SetUiContext();
            EventSystem events = EventSystem.current;
            if (events != null && storyPauseSelection != null && storyPauseSelection.activeInHierarchy)
                events.SetSelectedGameObject(storyPauseSelection);
            storyPauseSelection = null;
        }

        private void ReturnToTitleFromPause()
        {
            if (storyPause == null)
                return;
            storyPause.Dispose();
            storyPause = null;
            storyPauseSelection = null;
            CloseOpening();
        }

        private void CloseOpening()
        {
            storyPause?.Dispose();
            storyPause = null;
            qiQueWalkDebt = null;
            ReleaseSceneBackdrop();
            ReleaseCampWalk();
            warehouseFight?.Dispose();
            warehouseFight = null;
            qiQueNight?.Dispose();
            qiQueNight = null;
            whiteReed?.Dispose();
            whiteReed = null;
            sideTrips?.Dispose();
            sideTrips = null;
            luJun?.Dispose();
            luJun = null;
            xiaodouFarewell?.Dispose();
            xiaodouFarewell = null;
            qiQueCup?.Dispose();
            qiQueCup = null;
            dockPreflight?.Dispose();
            dockPreflight = null;
            dockPreflightPending = false;
            dockVerification?.Dispose();
            dockVerification = null;
            mineCamp?.Dispose();
            mineCamp = null;
            redSaltHarbor?.Dispose();
            redSaltHarbor = null;
            seaCrossing?.Dispose();
            seaCrossing = null;
            Action completed = onFinished;
            onFinished = null;
            completed?.Invoke();
        }

        private void Update()
        {
            if (mineCamp != null)
            {
                mineCamp.Tick(Time.unscaledDeltaTime);
                return;
            }
            if (redSaltHarbor != null)
            {
                if (redSaltHarbor.IsDisposed)
                    redSaltHarbor = null;
                else
                {
                    redSaltHarbor.Tick(Time.unscaledDeltaTime);
                    return;
                }
            }

            // While paused, the scenes wait where they are.
            if (storyPause != null)
            {
                float pausedAspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
                storyPause.LayoutForViewportAspect(pausedAspect);
                // Tab / Start backs out of a confirmation before it can resume play.
                if (RpgInputAdapter.ToggleMenuPressed())
                    storyPause.TogglePause();
                return;
            }
            if (storyPauseResumedFrame != Time.frameCount && CanPauseStory && StoryPauseRequested())
            {
                OpenStoryPause();
                return;
            }

            if (ransomCountPending)
                RecordRansomCount();
            if (meetingFinished)
                OpenWestLaneWhenReady();
            if (pensionChoice.HasValue)
                FinishAfterRecordingChoice();

            float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            if (dockVerification != null)
                dockVerification.Tick(RpgInputAdapter.ReadGameplay(), Time.unscaledDeltaTime);
            RecoverLostHarborWalk();
            harborVisit?.Tick(aspect);
            if (qiQueNightPending)
                OpenQiQueNightWhenReady();
            whiteReed?.GoOnIfLost();
            sideTrips?.Tick(Time.unscaledDeltaTime);
            sideTrips?.GoOnIfLost();
            if (luJunPending)
                OpenLuJunWhenReady();
            RecoverLostCampWalk();
            if (completedLuJun != null)
                RecordLuJunWhenReady();
            if (xiaodouPending)
                OpenXiaodouFarewellWhenReady();
            if (completedXiaodou != null)
                RecordXiaodouWhenReady();
            if (cupPending)
                OpenQiQueCupWhenReady();
            if (completedCup != null)
                RecordCupWhenReady();
            if (dockPreflightPending)
                OpenDockPreflightWhenReady();
            if (!Mathf.Approximately(aspect, layoutAspect))
            {
                layoutAspect = aspect;
                meeting?.LayoutForViewportAspect(aspect);
                westLane?.LayoutForViewportAspect(aspect);
                dock?.LayoutForViewportAspect(aspect);
                qiQueNight?.LayoutForViewportAspect(aspect);
                warehouseFight?.LayoutForViewportAspect(aspect);
                whiteReed?.LayoutForViewportAspect(aspect);
                sideTrips?.LayoutForViewportAspect(aspect);
                luJun?.LayoutForViewportAspect(aspect);
                xiaodouFarewell?.LayoutForViewportAspect(aspect);
                qiQueCup?.LayoutForViewportAspect(aspect);
                dockPreflight?.LayoutForViewportAspect(aspect);
                dockVerification?.LayoutForViewportAspect(aspect);
                seaCrossing?.LayoutForViewportAspect(aspect);
            }
        }

        private void OnDestroy()
        {
            storyPause?.Dispose();
            storyPause = null;
            meeting?.Dispose();
            westLane?.Dispose();
            dock?.Dispose();
            // The held town walk and the camp walk are children of this
            // object and are destroyed with it (their worlds dispose
            // themselves in OnDestroy); deactivating and destroying a child
            // mid-teardown is not allowed, so only drop the references here.
            sceneBackdrop = null;
            campWalk = null;
            qiQueWalkDebt = null;
            harborVisit?.Dispose();
            qiQueNight?.Dispose();
            whiteReed?.Abandon();
            whiteReed = null;
            sideTrips?.Abandon();
            sideTrips = null;
            luJun?.Dispose();
            xiaodouFarewell?.Dispose();
            qiQueCup?.Dispose();
            dockPreflight?.Dispose();
            dockVerification?.Dispose();
            mineCamp?.Dispose();
            mineCamp = null;
            redSaltHarbor?.Dispose();
            redSaltHarbor = null;
            seaCrossing?.Dispose();
            seaCrossing = null;
            onFinished = null;
        }
    }
}
