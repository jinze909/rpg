using System;
using GamingIsLove.Makinom;

namespace Rpg.Soundwell
{
    public enum M02ReviewStage
    {
        NotStarted,
        AtOffice,
        Completed
    }

    /// <summary>
    /// Formal M02 missing-return review, distinct from the M01 wish to apply.
    /// Only a signed war-report draft or an actual transfer-assistance pledge
    /// can support Han Qiao's later approval. Merely seeing the clean cable,
    /// the keeper's notes, or the bell signal cannot substitute for them.
    /// </summary>
    public sealed class M02MissingReturnReview
    {
        private readonly M01PensionChoice priorChoice;
        private readonly bool hasReportDraft;
        private readonly bool assistanceAccepted;
        private bool requested;
        private bool stamped;

        public M02MissingReturnReview(M01PensionChoice priorChoice,
            M02BridgeEvidence recordedEvidence, bool assistanceAccepted)
        {
            M01HomecomingResponse.PensionPathFor(priorChoice);
            const M02BridgeEvidence known =
                M02BridgeEvidence.CleanCableCut | M02BridgeEvidence.FerrymanLog |
                M02BridgeEvidence.ThirdBellSignal | M02BridgeEvidence.WarReportDraft;
            if ((recordedEvidence & ~known) != M02BridgeEvidence.None)
                throw new ArgumentOutOfRangeException(nameof(recordedEvidence));

            this.priorChoice = priorChoice;
            hasReportDraft = (recordedEvidence & M02BridgeEvidence.WarReportDraft) != 0;
            this.assistanceAccepted = assistanceAccepted;
        }

        public M02ReviewStage Stage { get; private set; }
        public bool Requested => requested;
        public bool Approved => stamped;
        public bool HasEligibleSupportingRecord => hasReportDraft || assistanceAccepted;
        /// <summary>The player brought the signed war-report draft copy (presentation reads it).</summary>
        public bool HasReportDraft => hasReportDraft;
        /// <summary>The player agreed at the desk to check the transfer list (presentation reads it).</summary>
        public bool TransferAssistanceAccepted => assistanceAccepted;
        public bool CanRequest =>
            priorChoice == M01PensionChoice.RequestMissingReturnReview ||
            priorChoice == M01PensionChoice.LeaveWithoutDecision;
        public bool CanStamp => Stage == M02ReviewStage.AtOffice &&
            requested && !stamped && HasEligibleSupportingRecord;

        public void Begin()
        {
            Require(M02ReviewStage.NotStarted);
            Stage = M02ReviewStage.AtOffice;
        }

        public void Request()
        {
            Require(M02ReviewStage.AtOffice);
            if (!CanRequest || requested)
                throw new InvalidOperationException(
                    "A missing-return review can only be requested explicitly on an unsettled path.");
            requested = true;
        }

        public void Stamp()
        {
            Require(M02ReviewStage.AtOffice);
            if (!CanStamp)
                throw new InvalidOperationException(
                    "Han Qiao cannot approve missing-return status without a request and qualifying evidence.");
            stamped = true;
        }

        public M02MissingReturnOutcome Leave()
        {
            Require(M02ReviewStage.AtOffice);
            Stage = M02ReviewStage.Completed;
            return new M02MissingReturnOutcome(requested, stamped);
        }

        // Makinom records approval only after the player leaves the desk.
        // When that host write fails, restore AtOffice while keeping the
        // player's request and stamp state so the same outcome can be retried.
        public void Leave(Action<M02MissingReturnOutcome> recordWithHost)
        {
            if (recordWithHost == null)
                throw new ArgumentNullException(nameof(recordWithHost));
            M02ReviewStage before = Stage;
            M02MissingReturnOutcome outcome = Leave();
            try
            {
                recordWithHost(outcome);
            }
            catch
            {
                Stage = before;
                throw;
            }
        }

        private void Require(M02ReviewStage expected)
        {
            if (Stage != expected)
                throw new InvalidOperationException("Missing-return review is not at " + expected + ".");
        }
    }

    /// <summary>
    /// Effective pension status is derived from the original M01 historical
    /// choice plus the M02 stamp. Never overwrite the M01 choice or pretend
    /// that requesting a review is an approval.
    /// </summary>
    public sealed class M02MissingReturnOutcome
    {
        internal M02MissingReturnOutcome(bool requested, bool approved)
        {
            Requested = requested;
            Approved = approved;
        }

        public bool Requested { get; }
        public bool Approved { get; }

        public string EffectivePensionPath(M01PensionChoice priorChoice)
        {
            if (Approved && (priorChoice == M01PensionChoice.RequestMissingReturnReview ||
                             priorChoice == M01PensionChoice.LeaveWithoutDecision))
                return "改登记为失踪归还";
            return M01HomecomingResponse.PensionPathFor(priorChoice);
        }
    }

    /// <summary>
    /// Makinom owns the story variables, ORK owns save lifecycle. The host
    /// calls this only after the player actually receives the M02 stamp.
    /// A failed store write must not be represented as successful approval.
    /// </summary>
    public static class M02MissingReturnFacts
    {
        public const string ApprovalKey = "rpg.return.m02.missing-return-approved";

        public static bool TryRecordApproved(M02MissingReturnOutcome outcome)
        {
            if (outcome == null)
                throw new ArgumentNullException(nameof(outcome));
            if (!outcome.Approved)
                throw new InvalidOperationException("Only a stamped approval may be recorded.");
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return false;
            return TryRecordApproved(outcome,
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value));
        }

        public static bool TryRecordApproved(M02MissingReturnOutcome outcome,
            Func<string, int> getInt, Action<string, int> setInt)
        {
            if (outcome == null)
                throw new ArgumentNullException(nameof(outcome));
            if (!outcome.Approved)
                throw new InvalidOperationException("Only a stamped approval may be recorded.");
            if (getInt == null || setInt == null ||
                M06RescuePlanFacts.HasOrphanedDownstreamFacts(getInt))
                return false;
            setInt(ApprovalKey, 1);
            return true;
        }

        public static bool TryReadApproved(out bool approved)
        {
            approved = false;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return false;
            return TryReadApproved(key => variables.GetInt(key), out approved);
        }

        public static bool TryReadApproved(Func<string, int> getInt, out bool approved)
        {
            approved = false;
            if (getInt == null)
                return false;
            approved = getInt(ApprovalKey) == 1;
            return true;
        }
    }

    public static class M02MissingReturnCopy
    {
        // Han Qiao's lit room after dark. What the player carries in (the
        // signed draft, the warrant, or nothing) shows in the scene; his
        // answer follows from it.
        public static string Description(M02MissingReturnReview review, bool chinese)
        {
            if (review == null)
                throw new ArgumentNullException(nameof(review));
            if (review.Stage == M02ReviewStage.NotStarted)
                throw new InvalidOperationException("Begin the review before rendering it.");

            if (!review.CanRequest)
                return chinese
                    ? "前厅的人散尽了，只有韩峤屋里还亮着灯。\n他从粮册上抬起眼，见是你，又低下头去。\n韩峤：“户籍的事，你自己拿了主意，我这儿不替你改。天黑了，早些回去歇着。”"
                    : "The front hall has emptied; only Han Qiao's lamp is still lit.\nHe looks up from the grain ledger, sees it is you, and looks back down.\nHan Qiao: \"You've made up your own mind about your papers. I won't change that for you. It's dark. Go and get some rest.\"";
            if (review.Approved)
                return chinese
                    ? "他在申请上写了一行字，盖了印。印泥是红的，按得很重。\n韩峤：“这笔数先挂在港务署的账上。姜婶这十二年的抚恤，等会盟前后再一并清算。”\n韩峤：“拿给船坞看，他们就给你备船。”"
                    : "He writes a line on the petition and stamps it. The seal paste is red, and he presses down hard.\nHan Qiao: \"The sum stays on the harbor ledger for now. Aunt Jiang's twelve years of pension, we settle in full around the summit.\"\nHan Qiao: \"Show it at the official dock and they'll fit out a ship for you.\"";
            if (review.Requested && !review.HasEligibleSupportingRecord)
                return chinese
                    ? "你把申请递过去：“把我登记为失踪归还。姜婶那十二年的抚恤，慢慢清算。”\n韩峤把申请压在镇纸底下，没有提笔。\n韩峤：“申请我收着，等条件成熟再说。没有能批注的凭据，名单你也没答应替我核，我拿什么批？”"
                    : "You hand him the petition. \"Register me as missing-return. Aunt Jiang's twelve years of pension can be settled bit by bit.\"\nHan Qiao slides it under his paperweight and leaves the brush where it lies.\nHan Qiao: \"I'll keep it on file until the time is right. No grounds I can annotate, and you haven't agreed to check the list. What would I sign it on?\"";
            if (review.Requested && review.HasReportDraft)
                return chinese
                    ? "你把战报底稿的副本放在桌上，摊开，署名朝着他：“把我登记为失踪归还。姜婶那十二年的抚恤，作为迟到的补偿，慢慢清算。”\n韩峤低头，看见自己的署名。\n他没有去拿那张纸，也没有把它推开。屋里很静，能听见外面的潮水一层一层往石阶上爬。\n他沉默了片刻，片刻比你想的长。\n韩峤：“……可以。”"
                    : "You lay the copy of the battle report draft on his desk, open, the signature facing him. \"Register me as missing-return. Aunt Jiang's twelve years of pension can be settled bit by bit, as late compensation.\"\nHan Qiao looks down and sees his own name.\nHe doesn't pick the page up, and he doesn't push it away. The room is so quiet you can hear the tide climbing the stone steps outside, one step at a time.\nHe is silent a moment, longer than you expected.\nHan Qiao: \"...Very well.\"";
            if (review.Requested)
                return chinese
                    ? "你把申请递过去：“把我登记为失踪归还。姜婶那十二年的抚恤，慢慢清算。”\n韩峤翻开先前给你看的那份移交名册，按在申请旁边。\n韩峤：“那份名单就托你核了。”\n他看了你一会儿，把笔蘸饱了墨。"
                    : "You hand him the petition. \"Register me as missing-return. Aunt Jiang's twelve years of pension can be settled bit by bit.\"\nHan Qiao opens the transfer list he showed you earlier and lays it beside the petition.\nHan Qiao: \"Then I'm counting on you to check that list.\"\nHe studies you a moment, then wets his brush.";
            string arrival = chinese
                ? "天已经暗了。长廊上的人散得差不多，只有韩峤的屋里还亮着灯。"
                : "It is dark now. The corridor has nearly emptied; only Han Qiao's room is still lit.";
            string carried = review.HasReportDraft
                ? (chinese ? "\n战报底稿的副本揣在你怀里，纸角硌着胸口。"
                    : "\nThe copy of the battle report draft is inside your coat; its corner presses against your chest.")
                : review.TransferAssistanceAccepted
                ? (chinese ? "\n那份赎人文书还折在你怀里。"
                    : "\nThe ransom warrant is still folded inside your coat.")
                : (chinese ? "\n你两手空空，只带着一句话来。"
                    : "\nYou come empty-handed, with only something to say.");
            return arrival + carried + (chinese
                ? "\n韩峤从粮册上抬起头。\n韩峤：“这么晚了，还有事？”"
                : "\nHan Qiao looks up from the grain ledger.\nHan Qiao: \"This late? What is it?\"");
        }
    }
}
