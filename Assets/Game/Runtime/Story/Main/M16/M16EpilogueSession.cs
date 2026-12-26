using System;

namespace Rpg.Runtime
{
    public enum M16Phase
    {
        AfternoonWalk = 0,
        DeskLettersAndRegister = 1,
        FinalStandingAndFadeOut = 2,
        Completed = 3
    }

    /// <summary>
    /// SCENE_SCRIPT_M16 一·祁雀: what you did with the chipped black clay cup
    /// Qi Que gave you in M04, when you still had it at her warehouse.
    /// </summary>
    public enum M16QiQueCupChoice
    {
        None = 0,
        TradedIn = 1,
        KeptInBag = 2
    }

    /// <summary>
    /// Authoritative M16 ("一个普通的下午") playable epilogue state machine.
    /// Allows free, pressure-free afternoon visits, reading only letters from
    /// actually completed cases, choosing the final standing spot, and settling
    /// the respect_agency closing tone without fabricating Shen Li's presence.
    /// </summary>
    public sealed class M16EpilogueSession
    {
        public M16Phase Phase { get; private set; } = M16Phase.AfternoonWalk;
        public M16DeliveredLettersFlags EligibleLetters { get; }
        public RC01ChenYanOutcome? ChenYanLetterOutcome { get; }
        public ST02BidMode? LanternLetterBidMode { get; }
        public RC02Resolution? BorrowedNameLetterResolution { get; }
        public RC05Resolution? ThirdSquadLetterResolution { get; }
        /// <summary>Lan Ruo crossed to Linchao, so she comes by instead of writing.</summary>
        public bool LanRuoInLinchao { get; private set; }
        /// <summary>M15: whether you answered to your true name in front of everyone.</summary>
        public M15FinalIdentityResponse IdentityResponse { get; private set; }
        /// <summary>M15: who read the roster out, and so who wrote beside your name.</summary>
        public M15RollCallReader RollCallReader { get; private set; }
        /// <summary>
        /// M11: whether Hao Lie's squad, enlisted under Lu Jun, took people's
        /// tickets at Huilan. NotInPass without that saved night.
        /// </summary>
        public M11ThirdSquadConscriptionStance ThirdSquadAtHuilan { get; private set; } =
            M11ThirdSquadConscriptionStance.NotInPass;
        public RC03Resolution? BaijiLetterResolution { get; private set; }
        public RC04Resolution? DingYueLetterResolution { get; private set; }
        public ST03BathhouseChoice? BathhouseLetterChoice { get; private set; }
        /// <summary>The road Meng Hui and Sang Jing settled on (ST-04), when their letter is on the desk.</summary>
        public ST04RoadResolution? EchoValleyLetterResolution { get; private set; }
        /// <summary>A stone route other than the closed road was proven (ST-04, closed-road ending).</summary>
        public bool EchoValleyLetterAlternativeRoute { get; private set; }
        /// <summary>Zhongling stone actually reached Linchao over a proven route.</summary>
        public bool EchoValleyLetterStoneDelivered { get; private set; }
        public ST01TheaterChoice? LiuLingLetterTheater { get; private set; }
        /// <summary>Tao Ji's letter carries a ticket back for the Qiaoxi market (ST-06).</summary>
        public bool TaoJiLetterMarketTicket { get; private set; }
        /// <summary>The chair was covered up and never put right (ST-06).</summary>
        public bool TaoJiLetterUnremediatedCoverUp { get; private set; }
        public ST05HomeArrangement? TwoDoorsLetterArrangement { get; private set; }
        public ST05ChengAssignment? TwoDoorsLetterAssignment { get; private set; }
        public M15SteleInscription SteleInscription { get; }
        public bool ShenLiWillingToMeet { get; }
        public M16RespectAgencyTone ClosingTone { get; }
        /// <summary>
        /// SCENE_SCRIPT_M16 二·陶霁: ST-06 was played through and Tao Ji did
        /// not go travelling far, so she has dropped off a freshly planed
        /// wood rack at the workshop door on her way past.
        /// </summary>
        public bool TaoJiLeftWoodRack { get; }
        /// <summary>
        /// SCENE_SCRIPT_M16 一·祁雀·杯子: the M04 save says you took Qi Que's
        /// black clay cup with you, so you still have it at her warehouse.
        /// </summary>
        public bool CarriesQiQueCup { get; private set; }
        /// <summary>
        /// SCENE_SCRIPT_M16 一·欧林·蕊亚: she sits at Oulin's table checking
        /// the fish market's accounts only when M09 actually got her out
        /// (deferred or not rescued is not the same as a reunion).
        /// </summary>
        public bool RuiyaAtOulinsTable { get; private set; }
        /// <summary>SCENE_SCRIPT_M16 欧林·梁伯的鱼: only when it really came over.</summary>
        public bool LiangFishOnTheTable { get; private set; }
        /// <summary>
        /// SCENE_SCRIPT_M16 四·RC-02 收养: RC-05 verified the real Zheng Yuan,
        /// so he came down to the same roof and adds a left-handed line to
        /// Shi Leng's letter.
        /// </summary>
        public bool ZhengYuanUnderTheSameRoof { get; private set; }
        /// <summary>
        /// SCENE_SCRIPT_M16 一·姜婶·铁盒: the M15 roll call settled the pension
        /// (stopped and the missing-years payments set out in instalments).
        /// </summary>
        public bool PensionReconciled { get; private set; }
        /// <summary>
        /// SCENE_SCRIPT_M16 一·小豆的台词: M04 recorded that you taught her the
        /// line really shouted at Whitewater; otherwise she still teaches the
        /// stage line.
        /// </summary>
        public bool XiaodouKnowsTheRealLine { get; private set; }
        /// <summary>
        /// SCENE_SCRIPT_M16 一·韩峤: M10 published his battle-report draft,
        /// so he has lost his seat and his desk at the harbor office is empty.
        /// </summary>
        public bool HanQiaoLostHisSeat { get; private set; }
        /// <summary>
        /// What M10 did with his draft: while he keeps his chair, either the
        /// notice he signed for it or the favour owed for it is still there.
        /// </summary>
        public M10HanLedgerUse? HanLedgerUse { get; private set; }
        /// <summary>
        /// SCENE_SCRIPT_M16 石碑: M12 published the bridge truth, so the false
        /// "all perished" line on the old stele still draws questions.
        /// </summary>
        public bool BridgeTruthPublished { get; private set; }

        /// <summary>
        /// SCENE_SCRIPT_M16 一·港务署: Han Qiao has lost his chair once the
        /// battle report (M10 published his draft) or the bridge (M12 三·选项
        /// 公开, which removes him if he is still in post) was made public.
        /// </summary>
        public static bool HanQiaoLosesHisSeat(M10AssemblyRecord? m10, M12BridgeTruthRecord? m12) =>
            (m10.HasValue && m10.Value.ExposedHanQiaoPublicly) ||
            (m12.HasValue && m12.Value.Disclosure == M12TruthDisclosure.PublishTruth);
        /// <summary>SCENE_SCRIPT_M16 一·伊蕾: Rus's file follows his M07 fate.</summary>
        public M07RusFate? RusFate { get; private set; }
        /// <summary>M07 handed Yida to the inspector, so his testimony is in the file.</summary>
        public bool YidaTestimonyInFile { get; private set; }
        /// <summary>
        /// SCENE_SCRIPT_M16 易达: where M07 left him, so the file records only
        /// his verified whereabouts. Null without an M07 record.
        /// </summary>
        public M07YidaChoice? YidaChoice { get; private set; }
        /// <summary>
        /// SCENE_SCRIPT_M16 一·陆钧: how M14 route A settled Lu Jun at the
        /// pass; NotSettledInRouteA when another route was taken or M14 is
        /// not saved.
        /// </summary>
        public M14LuJunDisposition LuJunDisposition { get; private set; }
        /// <summary>
        /// SCENE_SCRIPT_M16 一·生活展示 (border_force_action): M14 went on to
        /// take the shore warehouses, and the harbor is still paying for it.
        /// </summary>
        public bool ShoreWarehousesSeized { get; private set; }
        /// <summary>
        /// SCENE_SCRIPT_M16 陆钧·背诺: you promised Lu Jun secrecy in M03 and
        /// M12 still published the truth or opened a willing-knowers ledger.
        /// He remembers the broken promise; the ending does not erase it.
        /// </summary>
        public bool LuJunRemembersBrokenPromise { get; private set; }

        public static bool LuJunRemembersTheBrokenPromise(M12BridgeTruthRecord? m12) =>
            m12.HasValue && m12.Value.M03SecrecyPromised &&
            m12.Value.Disclosure != M12TruthDisclosure.SealTruth;
        /// <summary>M09: the loan payment Qi Que missed by giving up a cargo run for you.</summary>
        public bool QiQuePaidLate { get; private set; }
        /// <summary>M13: the harbor office's demand after Han Qiao lost his post.</summary>
        public bool QiQueLoanCalledIn { get; private set; }
        public M16QiQueCupChoice QiQueCupChoice { get; private set; }
        /// <summary>
        /// At the warehouse with the cup in your bag and nothing decided yet;
        /// the walk waits on this one choice before moving on.
        /// </summary>
        public bool QiQueCupPending =>
            Phase == M16Phase.AfternoonWalk && CarriesQiQueCup &&
            (StopsVisited & M16WalkStops.QiQueWarehouseStop) != 0 &&
            QiQueCupChoice == M16QiQueCupChoice.None;
        /// <summary>
        /// SCENE_SCRIPT_M16 二·小七写名: the M15 roll call read out the name
        /// Xiaoqi chose himself (not his number), so he has written it on
        /// the workshop wall in his own hand.
        /// </summary>
        public bool XiaoqiChoseHisName { get; private set; }
        public M16WalkStops StopsVisited { get; private set; } = M16WalkStops.None;
        public M16DeliveredLettersFlags LettersRead { get; private set; } = M16DeliveredLettersFlags.None;
        public bool DeskRegisterReviewed { get; private set; }
        public M16StandingSpot? StandingSpot { get; private set; }
        public M16EpilogueRecord? CompletedRecord { get; private set; }
        public bool IsCompleted => Phase == M16Phase.Completed;

        private bool committing;

        private M16EpilogueSession(
            M16DeliveredLettersFlags eligibleLetters,
            RC01ChenYanOutcome? chenYanLetterOutcome,
            ST02BidMode? lanternLetterBidMode,
            RC02Resolution? borrowedNameLetterResolution,
            RC05Resolution? thirdSquadLetterResolution,
            M15SteleInscription steleInscription,
            bool shenLiWillingToMeet,
            M16RespectAgencyTone closingTone,
            bool taoJiLeftWoodRack)
        {
            EligibleLetters = eligibleLetters;
            ChenYanLetterOutcome = chenYanLetterOutcome;
            LanternLetterBidMode = lanternLetterBidMode;
            BorrowedNameLetterResolution = borrowedNameLetterResolution;
            ThirdSquadLetterResolution = thirdSquadLetterResolution;
            SteleInscription = steleInscription;
            ShenLiWillingToMeet = shenLiWillingToMeet;
            ClosingTone = closingTone;
            TaoJiLeftWoodRack = taoJiLeftWoodRack;
        }

        /// <summary>
        /// Tao Ji drops the wood rack at the workshop only when ST-06 was
        /// actually saved and she stayed home rather than travelling far.
        /// </summary>
        public static bool EvaluateTaoJiLeftWoodRack(Func<string, int> getInt) =>
            getInt != null &&
            ST06TaoJiHomecomingFacts.TryRead(getInt, out ST06HomecomingRecord? st06) &&
            st06.HasValue &&
            !st06.Value.TaoJiTraveledFar;

        public static bool TryCreateFromSavedFacts(
            Func<string, int> getInt,
            bool shenLiWillingToMeet,
            M16RespectAgencyTone closingTone,
            out M16EpilogueSession session)
        {
            session = null;
            if (getInt == null || !Enum.IsDefined(typeof(M16RespectAgencyTone), closingTone))
                return false;
            if (!M15FinalRollCallFacts.TryRead(getInt, out M15FinalRollCallRecord? m15) ||
                !m15.HasValue)
                return false;

            if (!shenLiWillingToMeet && closingTone != M16RespectAgencyTone.ShenLiDeclinedMeeting)
                return false;
            if (shenLiWillingToMeet && closingTone == M16RespectAgencyTone.ShenLiDeclinedMeeting)
                return false;

            M16DeliveredLettersFlags eligible = M16EpilogueFacts.EvaluateEligibleLetters(getInt);
            RC01ChenYanOutcome? chenYanOutcome = null;
            if ((eligible & M16DeliveredLettersFlags.RC01ChenYan) != 0 &&
                RC01ChenYanFacts.TryRead(getInt, out RC01ChenYanRecord? chenYan) &&
                chenYan.HasValue)
                chenYanOutcome = chenYan.Value.Outcome;
            ST02BidMode? lanternBidMode = null;
            if ((eligible & M16DeliveredLettersFlags.ST02RiverLanterns) != 0 &&
                ST02RiverLanternsFacts.TryRead(getInt, out ST02RiverLanternsRecord? lanterns) &&
                lanterns.HasValue)
                lanternBidMode = lanterns.Value.BidMode;
            RC02Resolution? borrowedNameResolution = null;
            if ((eligible & M16DeliveredLettersFlags.RC02ZhengYuan) != 0 &&
                RC02ZhengYuanFacts.TryRead(getInt, out RC02ZhengYuanRecord? borrowedName) &&
                borrowedName.HasValue)
                borrowedNameResolution = borrowedName.Value.Resolution;
            RC05Resolution? thirdSquadResolution = null;
            if ((eligible & M16DeliveredLettersFlags.RC05ThirdSquad) != 0 &&
                RC05ThirdSquadFacts.TryRead(getInt, out RC05ThirdSquadRecord? thirdSquad) &&
                thirdSquad.HasValue)
                thirdSquadResolution = thirdSquad.Value.Resolution;
            RC03Resolution? baijiResolution = null;
            if ((eligible & M16DeliveredLettersFlags.RC03Baiji) != 0 &&
                RC03BaijiMineFacts.TryRead(getInt, out RC03BaijiMineRecord? baiji) &&
                baiji.HasValue)
                baijiResolution = baiji.Value.Resolution;
            RC04Resolution? dingYueResolution = null;
            if ((eligible & M16DeliveredLettersFlags.RC04DingYue) != 0 &&
                RC04DingYueReefFacts.TryRead(getInt, out RC04ReefRecord? reef) &&
                reef.HasValue)
                dingYueResolution = reef.Value.Resolution;
            ST03BathhouseChoice? bathhouseChoice = null;
            if ((eligible & M16DeliveredLettersFlags.ST03Bathhouse) != 0 &&
                ST03BathhouseFacts.TryRead(getInt, out ST03BathhouseRecord? bathhouse) &&
                bathhouse.HasValue)
                bathhouseChoice = bathhouse.Value.Choice;
            session = new M16EpilogueSession(eligible, chenYanOutcome, lanternBidMode, borrowedNameResolution,
                thirdSquadResolution, m15.Value.SteleInscription, shenLiWillingToMeet, closingTone,
                EvaluateTaoJiLeftWoodRack(getInt));
            session.IdentityResponse = m15.Value.IdentityResponse;
            session.RollCallReader = m15.Value.Reader;
            session.XiaoqiChoseHisName = !m15.Value.XiaoqiCalledByNumberSeventyTwo;
            session.CarriesQiQueCup = M04QiQueCupFacts.TryRead(getInt, out bool carryingCup) && carryingCup;
            session.QiQuePaidLate = M09QiQueLoan.PaidLate(getInt);
            session.QiQueLoanCalledIn = M09QiQueLoan.CalledIn(getInt);
            session.PensionReconciled =
                m15.Value.PensionClosure == M15PensionClosure.StoppedAndReconciled;
            session.XiaodouKnowsTheRealLine =
                M04XiaodouFarewellFacts.TryRead(getInt, out bool taughtRealLine) && taughtRealLine;
            M10AssemblyFacts.TryRead(getInt, out M10AssemblyRecord? m10);
            M12BridgeTruthFacts.TryRead(getInt, out M12BridgeTruthRecord? m12);
            session.HanQiaoLostHisSeat = HanQiaoLosesHisSeat(m10, m12);
            session.HanLedgerUse = m10?.HanLedgerUse;
            session.BridgeTruthPublished =
                m12.HasValue && m12.Value.Disclosure == M12TruthDisclosure.PublishTruth;
            session.LuJunRemembersBrokenPromise = LuJunRemembersTheBrokenPromise(m12);
            if (M14FinalPassageFacts.TryRead(getInt, out M14FinalPassageRecord? m14) && m14.HasValue)
            {
                session.LuJunDisposition = m14.Value.LuJunDisposition;
                session.ShoreWarehousesSeized =
                    m14.Value.BorderForceAction == M14BorderForceAction.PursueAndSeizeWarehouses;
            }
            if (M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? m07) && m07.HasValue)
            {
                session.RusFate = m07.Value.RusFate;
                session.YidaTestimonyInFile = m07.Value.YidaChoice == M07YidaChoice.HandToInspector;
                session.YidaChoice = m07.Value.YidaChoice;
            }
            session.ZhengYuanUnderTheSameRoof =
                RC05ThirdSquadFacts.TryRead(getInt, out RC05ThirdSquadRecord? verifiedSquad) &&
                verifiedSquad.HasValue && verifiedSquad.Value.RealZhengYuanVerified;
            session.LiangFishOnTheTable = M15FinalRollCallSession.ReadLiangFishArrived(getInt);
            session.RuiyaAtOulinsTable =
                M09BerthTableFacts.ReadRuiyaOutcomeOrDeferred(getInt) == M09RuiyaOutcome.Rescued;
            if (M11ReverseRescueFacts.TryRead(getInt, out M11ReverseRescueRecord? m11) && m11.HasValue)
                session.ThirdSquadAtHuilan = m11.Value.ThirdSquadStance;
            session.BaijiLetterResolution = baijiResolution;
            session.LanRuoInLinchao = M09WaitingList.LanRuoCameOver(getInt);
            session.DingYueLetterResolution = dingYueResolution;
            session.BathhouseLetterChoice = bathhouseChoice;
            if ((eligible & M16DeliveredLettersFlags.ST04EchoValley) != 0 &&
                ST04EchoValleyFacts.TryRead(getInt, out ST04EchoValleyOutcome? valley) &&
                valley.HasValue)
            {
                session.EchoValleyLetterResolution = valley.Value.Story.Resolution;
                session.EchoValleyLetterAlternativeRoute = valley.Value.AlternativeStoneTransportVerified;
                session.EchoValleyLetterStoneDelivered = valley.Value.ShowZhonglingStoneOnM15Monument;
            }
            if ((eligible & M16DeliveredLettersFlags.ST06TaoJi) != 0 &&
                ST06TaoJiHomecomingFacts.TryRead(getInt, out ST06HomecomingRecord? taoJi) &&
                taoJi.HasValue)
            {
                session.TaoJiLetterMarketTicket = taoJi.Value.MarketTicketEnclosed;
                session.TaoJiLetterUnremediatedCoverUp = taoJi.Value.HasUnremediatedCoverUpTrustLoss;
            }
            if ((eligible & M16DeliveredLettersFlags.ST01LiuLing) != 0 &&
                ST01RegionalStoryFacts.TryRead(getInt, out ST01RegionalOutcome liuLing))
                session.LiuLingLetterTheater = liuLing.Theater;
            if ((eligible & M16DeliveredLettersFlags.ST05TwoDoors) != 0 &&
                ST05TwoDoorsFacts.TryRead(getInt, out ST05TwoDoorsOutcome? twoDoors) &&
                twoDoors.HasValue)
            {
                session.TwoDoorsLetterArrangement = twoDoors.Value.Home.Arrangement;
                session.TwoDoorsLetterAssignment = twoDoors.Value.Assignment;
            }
            return true;
        }

        public bool TryVisitStop(M16WalkStops stop)
        {
            if (Phase != M16Phase.AfternoonWalk)
                return false;
            if (stop != M16WalkStops.WorkshopStop &&
                stop != M16WalkStops.QiQueWarehouseStop &&
                stop != M16WalkStops.OulinDinnerTableStop &&
                stop != M16WalkStops.WestLaneAndHarborOfficeStop)
                return false;
            if ((StopsVisited & stop) != 0 || QiQueCupPending)
                return false;

            StopsVisited |= stop;
            return true;
        }

        /// <summary>Trade the cup in for one you pick, or keep it.</summary>
        public bool TryDecideQiQueCup(M16QiQueCupChoice choice)
        {
            if (!QiQueCupPending ||
                (choice != M16QiQueCupChoice.TradedIn && choice != M16QiQueCupChoice.KeptInBag))
                return false;
            QiQueCupChoice = choice;
            return true;
        }

        public bool TryProceedToDesk()
        {
            if (Phase != M16Phase.AfternoonWalk || QiQueCupPending)
                return false;
            Phase = M16Phase.DeskLettersAndRegister;
            return true;
        }

        public bool TryReadLetter(M16DeliveredLettersFlags letter)
        {
            if (Phase != M16Phase.DeskLettersAndRegister)
                return false;
            if (letter != M16DeliveredLettersFlags.RC01ChenYan &&
                letter != M16DeliveredLettersFlags.RC02ZhengYuan &&
                letter != M16DeliveredLettersFlags.RC05ThirdSquad &&
                letter != M16DeliveredLettersFlags.ST02RiverLanterns &&
                letter != M16DeliveredLettersFlags.RC03Baiji &&
                letter != M16DeliveredLettersFlags.RC04DingYue &&
                letter != M16DeliveredLettersFlags.ST03Bathhouse &&
                letter != M16DeliveredLettersFlags.ST01LiuLing &&
                letter != M16DeliveredLettersFlags.ST05TwoDoors &&
                letter != M16DeliveredLettersFlags.ST04EchoValley &&
                letter != M16DeliveredLettersFlags.ST06TaoJi)
                return false;
            if ((EligibleLetters & letter) == 0 || (LettersRead & letter) != 0)
                return false;

            LettersRead |= letter;
            return true;
        }

        public bool TryReviewRegisterNotes()
        {
            if (Phase != M16Phase.DeskLettersAndRegister || DeskRegisterReviewed)
                return false;

            DeskRegisterReviewed = true;
            return true;
        }

        public bool TryStepOutsideForEvening()
        {
            if (Phase != M16Phase.DeskLettersAndRegister)
                return false;
            Phase = M16Phase.FinalStandingAndFadeOut;
            return true;
        }

        public bool TryChooseStandingSpotAndCommit(
            M16StandingSpot spot,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (committing || Phase != M16Phase.FinalStandingAndFadeOut ||
                !Enum.IsDefined(typeof(M16StandingSpot), spot) ||
                getInt == null || setInt == null)
                return false;

            // Storage callbacks may synchronously try to submit another choice.
            // The first submission owns the attempt, including its readback.
            committing = true;
            try
            {
                var record = new M16EpilogueRecord(
                    StopsVisited,
                    LettersRead,
                    DeskRegisterReviewed,
                    spot,
                    ShenLiWillingToMeet,
                    ClosingTone);

                if (!M16EpilogueFacts.TryRead(getInt, out M16EpilogueRecord? existing))
                    return false;

                // Recover idempotently if a prior write committed ConfirmedKey = 1
                // before its acknowledgement was lost.
                if (existing.HasValue)
                {
                    if (!Matches(record, existing.Value))
                        return false;
                }
                else if (getInt(M16EpilogueFacts.ConfirmedKey) != 0 ||
                         !M16EpilogueFacts.TryRecord(record, getInt, setInt))
                {
                    return false;
                }

                if (!M16EpilogueFacts.TryRead(getInt, out M16EpilogueRecord? saved) ||
                    !saved.HasValue || !Matches(record, saved.Value))
                    return false;

                StandingSpot = spot;
                CompletedRecord = saved.Value;
                Phase = M16Phase.Completed;
                return true;
            }
            finally
            {
                committing = false;
            }
        }

        private static bool Matches(M16EpilogueRecord expected, M16EpilogueRecord saved)
        {
            return expected.StopsVisited == saved.StopsVisited &&
                expected.LettersReadMask == saved.LettersReadMask &&
                expected.DeskRegisterReviewed == saved.DeskRegisterReviewed &&
                expected.StandingSpot == saved.StandingSpot &&
                expected.ShenLiWillingToMeet == saved.ShenLiWillingToMeet &&
                expected.ClosingTone == saved.ClosingTone;
        }
    }
}
