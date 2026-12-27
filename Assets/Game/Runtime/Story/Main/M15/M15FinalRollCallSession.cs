using System;

namespace Rpg.Runtime
{
    /// <summary>
    /// Authoritative M15 memorial roll-call and stele inscription session.
    /// Enforces the three-call stop rule (stop on first answer; call three
    /// times without crossing off if unanswered), preserves Xiaoqi's #72
    /// call when unnamed, distinguishes public vs. private identity closure,
    /// and guards stele name carving on actual verified consent.
    /// </summary>
    public sealed class M15FinalRollCallSession
    {
        public bool BridgeTruthSealed { get; }
        public int ConsentedVerifiedNamesCount { get; }
        public bool XiaoqiHasCustomName { get; }
        public string XiaoqiCustomName { get; }
        /// <summary>
        /// How many times Tao Ji has already answered "在" to her own name
        /// before this roll call: once on the Red Salt dock (M07), once at
        /// her father's table (ST-06 supper). 0 means she is not in the
        /// square, so the roll call reads no line for her.
        /// </summary>
        public int TaoJiEarlierAnswers { get; }
        /// <summary>
        /// SCENE_SCRIPT_ST06 六·M15 她未到场: rescued in M07, then ST-06 settled
        /// her as the traveling mender, so she is away. Her name is read and the
        /// roster notes where she is; she does not answer.
        /// </summary>
        public bool TaoJiAway { get; }
        /// <summary>
        /// SCENE_SCRIPT_M15 五·小豆的问题: how M12 handled the bridge truth,
        /// which decides your answer when Xiaodou asks which line is true.
        /// With no M12 record this is SealTruth (NARRATIVE_FACTS default),
        /// and it is always SealTruth when the caller says the truth is sealed.
        /// </summary>
        public M12TruthDisclosure TruthDisclosure { get; }
        /// <summary>
        /// SCENE_SCRIPT_M15 二·对白: Shen Li is still with you after the
        /// passage home, so she sits by you at the dock fire that night.
        /// </summary>
        public bool ShenLiAtTheFire { get; }
        /// <summary>
        /// SCENE_SCRIPT_M15 四·对白: at the M00 memorial you answered only on
        /// the third call (identity_reveal = 应声第3遍), so Han Qiao notes that
        /// this time you did not wait for three.
        /// </summary>
        public bool AnsweredOnThirdCallAtM00 { get; }
        /// <summary>
        /// ROSTER_CASES RC-05: how the third squad's case was settled, or null
        /// when the case was never closed. Only a civilian pardon brings all
        /// twelve down to Linchao to answer "all present"; those who stayed on
        /// the mountain are noted as still there.
        /// </summary>
        public RC05Resolution? ThirdSquadResolution { get; }
        /// <summary>RC-05: Zheng Yuan was confirmed from the old roster and testimony.</summary>
        public bool ZhengYuanVerified { get; }
        /// <summary>The player knows the old woman wiping the stele is Hao Lie's mother.</summary>
        public bool KnowsHaoLiesMother => ThirdSquadResolution.HasValue;
        /// <summary>All twelve came down and stand in the square for the roll call.</summary>
        public bool ThirdSquadPresent => ThirdSquadResolution == RC05Resolution.CivilianPardon;
        /// <summary>
        /// SCENE_SCRIPT_M15 二 (crew_ayuan): how A Yuan came out of the last
        /// passage, or null without an M14 record (read as the standard safe
        /// night). A lost or badly hurt A Yuan replaces the celebration.
        /// </summary>
        public M14AyuanOutcome? AyuanOutcome { get; }
        /// <summary>Oulin joined the extraction (M11), so he is the one cooking the soup.</summary>
        public bool OulinAtTheDock { get; }
        /// <summary>
        /// SCENE_SCRIPT_M15 五·家属的问题: the false battle report (M10) or the
        /// bridge truth (M12) is already public, so a family member at the
        /// stele asks which line to look at.
        /// </summary>
        public bool FalseReportPublic { get; }
        /// <summary>SCENE_SCRIPT_M15 三·蕊亚: how M09 left her, or null without a table.</summary>
        public M09RuiyaOutcome? RuiyaOutcome { get; }
        /// <summary>SCENE_SCRIPT_M15 三·易达: where M07 left him, or null without M07.</summary>
        public M07YidaChoice? YidaChoice { get; }
        /// <summary>SCENE_SCRIPT_M15 三·梁伯: what M07 settled for him, or null without M07.</summary>
        public M07LiangChoice? LiangChoice { get; }
        /// <summary>
        /// SCENE_SCRIPT_M15 三·丁岳 (RC-04): how the reef case ended, or null
        /// when it was never closed. Only a Ding Yue brought ashore answers.
        /// </summary>
        public RC04Resolution? DingYueResolution { get; }
        /// <summary>
        /// SCENE_SCRIPT_M15 五·RC-01 (RC-01 六·M15): Chen Yan's settled
        /// registration, or null while the case is open. Kept marked dead, his
        /// name is read and nobody answers.
        /// </summary>
        public RC01ChenYanOutcome? ChenYanOutcome { get; }
        /// <summary>
        /// SCENE_SCRIPT_M15 三·石棱 (RC-02 六·M15): how the Jingwan intake
        /// case ended, or null while it is open. Only an adopted Shi Leng,
        /// registered under his own name, answers.
        /// </summary>
        public RC02Resolution? ShiLengResolution { get; }

        /// <summary>
        /// SCENE_SCRIPT_M15 一·主结局 (border_force_action): what the player did
        /// once the bell tower had opened the pass. The dock shows the cost.
        /// </summary>
        public M14BorderForceAction BorderForce { get; }

        /// <summary>
        /// SCENE_SCRIPT_M15 一·安置账 (rescue_route_cost): what getting people
        /// out of Red Salt was recorded as costing, read out under your name.
        /// </summary>
        public M07RouteCostFlags RouteCosts { get; }

        /// <summary>
        /// M11 without Shen Li: hired shipwrights got you out of Huilan for
        /// extra pay, so that sum is yours in the ledger too.
        /// </summary>
        public bool HiredBoatPaid { get; }

        /// <summary>
        /// SCENE_SCRIPT_M15 三·梁伯 and M16 欧林家: he stayed on the island and
        /// his salt-fried fish came over on a merchant ship.
        /// </summary>
        public bool LiangFishArrived { get; }

        /// <summary>
        /// The fish needs a ship that calls at the island: he stayed in M07,
        /// and the M10 supply contract covers everyone who did.
        /// </summary>
        public static bool ReadLiangFishArrived(Func<string, int> getInt) =>
            getInt != null &&
            M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? m07) && m07.HasValue &&
            m07.Value.LiangChoice == M07LiangChoice.StayOnIsland &&
            M10AssemblyFacts.TryRead(getInt, out M10AssemblyRecord? m10) && m10.HasValue &&
            m10.Value.SupplyContract == M10SupplyContractStatus.SignedFullCoverage;

        /// <summary>Lan Ruo came over on the second batch, so she answers for herself.</summary>
        public bool LanRuoPresent { get; }
        /// <summary>What the player already saw on the quay, so it is not told twice.</summary>
        public M15DocksideParts DocksideSeen { get; }

        /// <summary>True only when the saved M11 rescue was the hired boat.</summary>
        public static bool ReadHiredBoatPaid(Func<string, int> getInt) =>
            getInt != null && M11ReverseRescueFacts.TryRead(getInt, out M11ReverseRescueRecord? m11) &&
            m11.HasValue && m11.Value.UsedHigherCostFallback;

        /// <summary>The saved M14 decision, NotRouteB without an established passage.</summary>
        public static M14BorderForceAction ReadBorderForce(Func<string, int> getInt) =>
            getInt != null && M14FinalPassageFacts.TryRead(getInt, out M14FinalPassageRecord? m14) && m14.HasValue
                ? m14.Value.BorderForceAction
                : M14BorderForceAction.NotRouteB;

        /// <summary>M10 published Han Qiao's draft or M12 published the bridge truth.</summary>
        public static bool ReadFalseReportPublic(Func<string, int> getInt)
        {
            if (getInt == null)
                return false;
            M10AssemblyFacts.TryRead(getInt, out M10AssemblyRecord? m10);
            M12BridgeTruthFacts.TryRead(getInt, out M12BridgeTruthRecord? m12);
            return M16EpilogueSession.HanQiaoLosesHisSeat(m10, m12);
        }
        public bool IsCompleted { get; private set; }
        public M15FinalRollCallRecord? CompletedRecord { get; private set; }
        private bool committing;

        public M15FinalRollCallSession(
            bool bridgeTruthSealed,
            int consentedVerifiedNamesCount,
            string xiaoqiCustomName = null,
            int taoJiEarlierAnswers = 0,
            M12TruthDisclosure? truthDisclosure = null,
            bool shenLiAtTheFire = false,
            bool answeredOnThirdCallAtM00 = false,
            RC05Resolution? thirdSquadResolution = null,
            bool zhengYuanVerified = false,
            M14AyuanOutcome? ayuanOutcome = null,
            bool oulinAtTheDock = false,
            bool falseReportPublic = false,
            M09RuiyaOutcome? ruiyaOutcome = null,
            M07YidaChoice? yidaChoice = null,
            M07LiangChoice? liangChoice = null,
            RC04Resolution? dingYueResolution = null,
            RC01ChenYanOutcome? chenYanOutcome = null,
            RC02Resolution? shiLengResolution = null,
            bool taoJiAway = false,
            M14BorderForceAction borderForce = M14BorderForceAction.NotRouteB,
            M07RouteCostFlags routeCosts = M07RouteCostFlags.None,
            bool hiredBoatPaid = false,
            bool liangFishArrived = false,
            bool lanRuoPresent = false,
            M15DocksideParts docksideSeen = M15DocksideParts.None)
        {
            if (consentedVerifiedNamesCount < 0)
                throw new ArgumentOutOfRangeException(nameof(consentedVerifiedNamesCount));
            if (taoJiEarlierAnswers < 0 || taoJiEarlierAnswers > 2)
                throw new ArgumentOutOfRangeException(nameof(taoJiEarlierAnswers));

            BridgeTruthSealed = bridgeTruthSealed;
            ConsentedVerifiedNamesCount = consentedVerifiedNamesCount;
            XiaoqiCustomName = string.IsNullOrWhiteSpace(xiaoqiCustomName)
                ? null
                : xiaoqiCustomName.Trim();
            XiaoqiHasCustomName = XiaoqiCustomName != null;
            TaoJiEarlierAnswers = taoJiEarlierAnswers;
            TruthDisclosure = bridgeTruthSealed || !truthDisclosure.HasValue
                ? M12TruthDisclosure.SealTruth
                : truthDisclosure.Value;
            ShenLiAtTheFire = shenLiAtTheFire;
            AnsweredOnThirdCallAtM00 = answeredOnThirdCallAtM00;
            ThirdSquadResolution = thirdSquadResolution;
            ZhengYuanVerified = thirdSquadResolution.HasValue && zhengYuanVerified;
            AyuanOutcome = ayuanOutcome;
            OulinAtTheDock = oulinAtTheDock;
            FalseReportPublic = falseReportPublic;
            RuiyaOutcome = ruiyaOutcome;
            YidaChoice = yidaChoice;
            LiangChoice = liangChoice;
            DingYueResolution = dingYueResolution;
            ChenYanOutcome = chenYanOutcome;
            ShiLengResolution = shiLengResolution;
            TaoJiAway = taoJiAway && taoJiEarlierAnswers == 0;
            BorderForce = borderForce;
            RouteCosts = routeCosts;
            HiredBoatPaid = hiredBoatPaid;
            LanRuoPresent = lanRuoPresent;
            DocksideSeen = docksideSeen;
            LiangFishArrived = liangFishArrived && liangChoice == M07LiangChoice.StayOnIsland;
        }

        /// <summary>The settled RC-02 resolution, or null while the intake case is open.</summary>
        public static RC02Resolution? ReadShiLengResolution(Func<string, int> getInt) =>
            getInt != null && RC02ZhengYuanFacts.TryRead(getInt, out RC02ZhengYuanRecord? intake) && intake.HasValue
                ? intake.Value.Resolution
                : (RC02Resolution?)null;

        /// <summary>The settled RC-01 outcome, or null while the ferry case is open.</summary>
        public static RC01ChenYanOutcome? ReadChenYanOutcome(Func<string, int> getInt) =>
            getInt != null && RC01ChenYanFacts.TryRead(getInt, out RC01ChenYanRecord? chenYan) && chenYan.HasValue
                ? chenYan.Value.Outcome
                : (RC01ChenYanOutcome?)null;

        /// <summary>The saved RC-04 resolution, or null when the reef case was never closed.</summary>
        public static RC04Resolution? ReadDingYueResolution(Func<string, int> getInt) =>
            getInt != null && RC04DingYueReefFacts.TryRead(getInt, out RC04ReefRecord? reef) && reef.HasValue
                ? reef.Value.Resolution
                : (RC04Resolution?)null;

        /// <summary>The saved M14 outcome for A Yuan, or null without one.</summary>
        public static M14AyuanOutcome? ReadAyuanOutcome(Func<string, int> getInt) =>
            M13DepartureRiskFacts.TryReadAyuanOutcome(getInt, out M14AyuanOutcome? outcome) ? outcome : null;

        /// <summary>The saved RC-05 record, or null when the case was never closed.</summary>
        public static RC05ThirdSquadRecord? ReadThirdSquad(Func<string, int> getInt) =>
            RC05ThirdSquadFacts.TryRead(getInt, out RC05ThirdSquadRecord? record) ? record : null;

        /// <summary>Whether the saved M00 roll call was answered on the third call.</summary>
        public static bool ReadAnsweredOnThirdCallAtM00(Func<string, int> getInt) =>
            M00RollCallFacts.TryRead(getInt, out M00RollCallOutcome outcome) &&
            outcome == M00RollCallOutcome.AnsweredThird;

        /// <summary>The saved M12 bridge-truth handling, or null without one.</summary>
        public static M12TruthDisclosure? ReadTruthDisclosure(Func<string, int> getInt) =>
            getInt != null &&
            M12BridgeTruthFacts.TryRead(getInt, out M12BridgeTruthRecord? m12) && m12.HasValue
                ? m12.Value.Disclosure
                : (M12TruthDisclosure?)null;

        /// <summary>
        /// SCENE_SCRIPT_M15 三·陶霁: counts the answers that actually happened.
        /// The Red Salt dock answer needs her rescued in M07; the supper answer
        /// needs the ST-06 welcome supper saved. She is not counted (and not
        /// read) when she was never brought out, or when ST-06 saved that she
        /// has gone travelling far.
        /// </summary>
        /// <summary>Rescued in M07 and away as the traveling mender after ST-06.</summary>
        public static bool ReadTaoJiAway(Func<string, int> getInt) =>
            getInt != null &&
            M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? m07) &&
            m07.HasValue && m07.Value.TaoJiRescued &&
            ST06TaoJiHomecomingFacts.TryRead(getInt, out ST06HomecomingRecord? st06) &&
            st06.HasValue && st06.Value.TaoJiTraveledFar;

        public static int CountTaoJiEarlierAnswers(Func<string, int> getInt)
        {
            if (getInt == null ||
                !M07ExtractionFacts.TryRead(getInt, out M07ExtractionRecord? m07) ||
                !m07.HasValue || !m07.Value.TaoJiRescued)
                return 0;
            if (!ST06TaoJiHomecomingFacts.TryRead(getInt, out ST06HomecomingRecord? st06) ||
                !st06.HasValue)
                return 1;
            if (st06.Value.TaoJiTraveledFar)
                return 0;
            return st06.Value.WelcomeDinnerHeld ? 2 : 1;
        }

        /// <summary>
        /// Yan military roll-call rule: up to 3 calls; stop immediately once
        /// the person answers; unanswered names take all 3 calls and remain
        /// on the roster ("下次"), never struck off.
        /// </summary>
        public static int CallsSpokenForEntry(bool answeredInPerson)
        {
            return answeredInPerson ? 1 : 3;
        }

        public string FormatXiaoqiRollCallEntry(bool zh)
        {
            if (XiaoqiHasCustomName)
                return M14StraitArrival.XiaoqiNameIn(XiaoqiCustomName, zh);
            return zh ? "七十二（未起名）" : "#72 (unnamed)";
        }

        public bool CanChooseSteleInscription(M15SteleInscription inscription)
        {
            if (!Enum.IsDefined(typeof(M15SteleInscription), inscription))
                return false;
            if (inscription == M15SteleInscription.CarveConsentedVerifiedNames)
                return ConsentedVerifiedNamesCount > 0;
            // Anonymous "They returned alive" line is permitted even if bridge
            // truth is sealed, without disclosing unconsented names or liability.
            return true;
        }

        public bool TryCompleteRollCall(
            M15RollCallReader reader,
            M15FinalIdentityResponse identityResponse,
            M15SteleInscription steleInscription,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (committing || IsCompleted || getInt == null || setInt == null ||
                !CanChooseSteleInscription(steleInscription))
                return false;

            // A storage callback can synchronously re-enter this session.
            // The first submission owns the entire write and readback.
            committing = true;
            try
            {
                M15PensionClosure pension = identityResponse == M15FinalIdentityResponse.PublicTrueName
                    ? M15PensionClosure.StoppedAndReconciled
                    : M15PensionClosure.UnchangedOrPrivate;

                var record = new M15FinalRollCallRecord(
                    reader,
                    identityResponse,
                    pension,
                    steleInscription,
                    ConsentedVerifiedNamesCount,
                    xiaoqiCalledByNumberSeventyTwo: !XiaoqiHasCustomName);

                if (!M15FinalRollCallFacts.IsValidRecord(record) ||
                    !M15FinalRollCallFacts.TryRead(getInt, out M15FinalRollCallRecord? existing))
                    return false;

                // A writer can commit the record before its acknowledgement is lost.
                // A retry may acknowledge only that exact record, without new writes.
                if (existing.HasValue)
                {
                    if (!Matches(record, existing.Value))
                        return false;
                }
                else if (!M15FinalRollCallFacts.TryRecord(record, getInt, setInt))
                {
                    return false;
                }

                // Returning from a writer is not proof that the confirmed record
                // actually landed. Do not move the UI to Completed until readback.
                if (!M15FinalRollCallFacts.TryRead(getInt, out M15FinalRollCallRecord? persisted) ||
                    !persisted.HasValue || !Matches(record, persisted.Value))
                    return false;

                CompletedRecord = persisted.Value;
                IsCompleted = true;
                return true;
            }
            finally
            {
                committing = false;
            }
        }

        private static bool Matches(M15FinalRollCallRecord expected, M15FinalRollCallRecord actual)
        {
            return expected.Reader == actual.Reader &&
                expected.IdentityResponse == actual.IdentityResponse &&
                expected.PensionClosure == actual.PensionClosure &&
                expected.SteleInscription == actual.SteleInscription &&
                expected.ConsentedVerifiedNamesCount == actual.ConsentedVerifiedNamesCount &&
                expected.XiaoqiCalledByNumberSeventyTwo == actual.XiaoqiCalledByNumberSeventyTwo;
        }
    }
}
