using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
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
        public const string ApprovalKey = "rpg.story.m02.missing-return-approved";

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
        // M9: copy lives in tools/localization/strings/m02_missing_return.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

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
                return Copy("m02.missing_return.declined", chinese);
            if (review.Approved)
                return Copy("m02.missing_return.approved", chinese);
            if (review.Requested && !review.HasEligibleSupportingRecord)
                return Copy("m02.missing_return.no_grounds", chinese);
            if (review.Requested && review.HasReportDraft)
                return Copy("m02.missing_return.report_draft", chinese);
            if (review.Requested)
                return Copy("m02.missing_return.list_check", chinese);
            string arrival = Copy("m02.missing_return.arrival", chinese);
            string carried = review.HasReportDraft
                ? Copy("m02.missing_return.carried.report_draft", chinese)
                : review.TransferAssistanceAccepted
                ? Copy("m02.missing_return.carried.warrant", chinese)
                : Copy("m02.missing_return.carried.empty_handed", chinese);
            return arrival + carried + Copy("m02.missing_return.han_qiao_looks_up", chinese);
        }
    }
}
