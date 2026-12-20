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
            bool answeredOnThirdCallAtM00 = false)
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
        }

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
                return XiaoqiCustomName;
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
