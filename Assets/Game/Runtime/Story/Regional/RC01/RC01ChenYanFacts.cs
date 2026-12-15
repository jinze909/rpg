using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    [Flags]
    public enum RC01FerryClues
    {
        None = 0,
        WristScar = 1 << 0,
        DoughHumTune = 1 << 1,
        BlankShrineTablet = 1 << 2,
        All = WristScar | DoughHumTune | BlankShrineTablet
    }

    public enum RC01TalkOrder
    {
        LinSuFirst = 1,
        QiuniangFirst = 2
    }

    public enum RC01TalkAtmosphere
    {
        GuardedWithQiuniang = 1,
        CalmWithLinSu = 2
    }

    public enum RC01ChenYanOutcome
    {
        RestoreLivingName = 1,
        KeepMarkedDead = 2,
        IssueNewReturneeName = 3
    }

    public enum RC01Household
    {
        LinSu = 1,
        Qiuniang = 2
    }

    public enum RC01Registrar
    {
        HanQiao = 1,
        YiLei = 2
    }

    /// <summary>
    /// Next explicit approval conversation for a pending identity registration.
    /// A refusal is final for this saved outcome; unavailable/corrupt evidence
    /// never gets presented as consent or official approval.
    /// </summary>
    public enum RC01RegistrationPrompt
    {
        Unavailable = 0,
        LinSuConsent = 1,
        QiuniangConsent = 2,
        AuthorityApproval = 3,
        Refused = 4,
        Approved = 5
    }

    /// <summary>
    /// Immutable RC-01 ("砚叔的两个家") roster-case outcome persisted in Makinom.
    /// Enforces SCENE_SCRIPT_RC01.md v1.2:
    /// - Strictly requires M08 first world notice and M07 rescue roster (case 1).
    /// - Requires all 3 ferry clues (wrist scar, dough-kneading tune, blank shrine
    ///   tablet) and interviews with both Lin Su and Qiuniang before settling.
    /// - Records Lin Su's handwritten register note alongside the chosen outcome.
    /// </summary>
    public readonly struct RC01ChenYanRecord
    {
        public RC01ChenYanRecord(
            RC01FerryClues cluesFound,
            RC01TalkOrder talkOrder,
            RC01ChenYanOutcome outcome,
            bool linSuRegisterNoteRecorded)
        {
            CluesFound = cluesFound;
            TalkOrder = talkOrder;
            Outcome = outcome;
            LinSuRegisterNoteRecorded = linSuRegisterNoteRecorded;
        }

        public RC01FerryClues CluesFound { get; }
        public RC01TalkOrder TalkOrder { get; }
        public RC01ChenYanOutcome Outcome { get; }
        public bool LinSuRegisterNoteRecorded { get; }

        public RC01TalkAtmosphere Atmosphere =>
            TalkOrder == RC01TalkOrder.LinSuFirst
                ? RC01TalkAtmosphere.GuardedWithQiuniang
                : RC01TalkAtmosphere.CalmWithLinSu;
    }

    public static class RC01ChenYanFacts
    {
        public const int RosterCaseNumber = 1;
        public const string ConfirmedKey = "rpg.story.rc01.case-confirmed";
        public const string PendingSignatureKey = "rpg.story.rc01.pending-roster-signature";
        public const string CluesMaskKey = "rpg.story.rc01.clues-mask";
        public const string TalkOrderKey = "rpg.story.rc01.talk-order";
        public const string OutcomeKey = "rpg.story.rc01.chen-yan";
        public const string LinSuNoteKey = "rpg.story.rc01.linsu-register-note";
        public const string PendingOutcomeKey = "rpg.story.rc01.pending-outcome";
        public const string PendingCluesMaskKey = "rpg.story.rc01.pending-clues-mask";
        public const string PendingTalkOrderKey = "rpg.story.rc01.pending-talk-order";
        public const string ApprovalSignatureKey = "rpg.story.rc01.registration-approval-signature";
        public const string ChenYanRestoreConsentKey = "rpg.story.rc01.chen-yan-restore-consent";
        public const string ChenYanKeepDeadConsentKey = "rpg.story.rc01.chen-yan-keep-dead-consent";
        public const string ChenYanNewNameConsentKey = "rpg.story.rc01.chen-yan-new-name-consent";
        public const string LinSuRestoreConsentKey = "rpg.story.rc01.linsu-restore-consent";
        public const string LinSuNewNameConsentKey = "rpg.story.rc01.linsu-new-name-consent";
        public const string QiuniangRestoreConsentKey = "rpg.story.rc01.qiuniang-restore-consent";
        public const string QiuniangNewNameConsentKey = "rpg.story.rc01.qiuniang-new-name-consent";
        public const string AuthorityRestoreApprovalKey = "rpg.story.rc01.authority-restore-approval";
        public const string AuthorityNewNameApprovalKey = "rpg.story.rc01.authority-new-name-approval";

        public static bool IsValidRecord(RC01ChenYanRecord record, Func<string, int> getInt)
        {
            return IsLegacyValidRecord(record, getInt) &&
                getInt(PendingCluesMaskKey) == (int)record.CluesFound &&
                getInt(PendingTalkOrderKey) == (int)record.TalkOrder &&
                HasRequiredApprovals(record.Outcome, getInt);
        }

        private static bool IsLegacyValidRecord(RC01ChenYanRecord record, Func<string, int> getInt)
        {
            if (getInt == null || record.CluesFound != RC01FerryClues.All ||
                !Enum.IsDefined(typeof(RC01TalkOrder), record.TalkOrder) ||
                !Enum.IsDefined(typeof(RC01ChenYanOutcome), record.Outcome) ||
                !record.LinSuRegisterNoteRecorded)
                return false;

            return CaseAvailable(getInt);
        }

        // A lost acknowledgement cannot let a second registration replace
        // Chen Yan's chosen outcome or which household was heard first.
        // Both fields are persisted in this intent before the story payload.
        private static int Signature(RC01ChenYanRecord record)
        {
            return 1000 + (int)record.Outcome * 10 + (int)record.TalkOrder;
        }

        private static int ApprovalSignature(RC01ChenYanRecord record)
        {
            return 2000 + (int)record.Outcome * 10 + (int)record.TalkOrder;
        }

        private static bool CompatiblePending(Func<string, int> read,
            string key, int expected)
        {
            int actual = read(key);
            return actual == 0 || actual == expected;
        }

        private static bool IsIdentityRegistrationOutcome(RC01ChenYanOutcome outcome) =>
            outcome == RC01ChenYanOutcome.RestoreLivingName ||
            outcome == RC01ChenYanOutcome.IssueNewReturneeName;

        private static string ChenYanConsentKey(RC01ChenYanOutcome outcome)
        {
            switch (outcome)
            {
                case RC01ChenYanOutcome.RestoreLivingName: return ChenYanRestoreConsentKey;
                case RC01ChenYanOutcome.KeepMarkedDead: return ChenYanKeepDeadConsentKey;
                case RC01ChenYanOutcome.IssueNewReturneeName: return ChenYanNewNameConsentKey;
                default: return null;
            }
        }

        private static string HouseholdConsentKey(
            RC01Household household, RC01ChenYanOutcome outcome)
        {
            if (outcome == RC01ChenYanOutcome.RestoreLivingName)
                return household == RC01Household.LinSu ? LinSuRestoreConsentKey :
                    household == RC01Household.Qiuniang ? QiuniangRestoreConsentKey : null;
            if (outcome == RC01ChenYanOutcome.IssueNewReturneeName)
                return household == RC01Household.LinSu ? LinSuNewNameConsentKey :
                    household == RC01Household.Qiuniang ? QiuniangNewNameConsentKey : null;
            return null;
        }

        private static string AuthorityApprovalKey(RC01ChenYanOutcome outcome)
        {
            switch (outcome)
            {
                case RC01ChenYanOutcome.RestoreLivingName: return AuthorityRestoreApprovalKey;
                case RC01ChenYanOutcome.IssueNewReturneeName: return AuthorityNewNameApprovalKey;
                default: return null;
            }
        }

        private static bool CaseAvailable(Func<string, int> getInt)
        {
            return M08FirstWorldNoticeFacts.TryCaseAvailable(
                RosterCaseNumber, getInt, out bool available) && available;
        }

        private static bool TryWriteImmutableDecision(
            string key, int value, RC01ChenYanOutcome outcome,
            Func<string, int> getInt, Action<string, int> setInt)
        {
            if (string.IsNullOrEmpty(key) || value <= 0 ||
                getInt == null || setInt == null || !Enum.IsDefined(typeof(RC01ChenYanOutcome), outcome) ||
                !CaseAvailable(getInt) || getInt(ConfirmedKey) != 0 ||
                getInt(PendingSignatureKey) != 0 || getInt(ApprovalSignatureKey) != 0)
                return false;

            int pendingOutcome = getInt(PendingOutcomeKey);
            if (pendingOutcome != 0 && pendingOutcome != (int)outcome)
                return false;

            int existing = getInt(key);
            if (existing == value) return true;
            if (existing != 0) return false;

            setInt(key, value);
            return getInt(key) == value;
        }

        /// <summary>
        /// Records Chen Yan's own decision. An agreement also pins the selected
        /// outcome so a later visit resumes that exact pending registration.
        /// The pending marker is written first; either half can be retried.
        /// </summary>
        public static bool TryRecordChenYanConsent(
            RC01ChenYanOutcome outcome, bool agrees,
            RC01FerryClues cluesFound, RC01TalkOrder talkOrder,
            Func<string, int> getInt, Action<string, int> setInt)
        {
            string key = ChenYanConsentKey(outcome);
            if (key == null || getInt == null || setInt == null || !CaseAvailable(getInt) ||
                cluesFound != RC01FerryClues.All ||
                !Enum.IsDefined(typeof(RC01TalkOrder), talkOrder))
                return false;

            int desired = agrees ? 1 : 2;
            int pending = getInt(PendingOutcomeKey);
            int existing = getInt(key);
            if (getInt(ConfirmedKey) != 0)
                return pending == (int)outcome && existing == desired;
            if (pending != 0 && pending != (int)outcome)
                return false;
            if (!agrees && pending == (int)outcome)
                return false;
            if (existing != 0 && existing != desired)
                return false;

            if (agrees)
            {
                int pendingClues = getInt(PendingCluesMaskKey);
                int pendingOrder = getInt(PendingTalkOrderKey);
                if ((pending != 0 || existing != 0) &&
                    ((pendingClues != 0 && pendingClues != (int)cluesFound) ||
                     (pendingOrder != 0 && pendingOrder != (int)talkOrder)))
                    return false;

                // These context fields precede the pending outcome marker.
                // A crash before the marker leaves a clean, retryable attempt.
                if (pendingClues != (int)cluesFound)
                    setInt(PendingCluesMaskKey, (int)cluesFound);
                if (getInt(PendingCluesMaskKey) != (int)cluesFound)
                    return false;

                if (pendingOrder != (int)talkOrder)
                    setInt(PendingTalkOrderKey, (int)talkOrder);
                if (getInt(PendingTalkOrderKey) != (int)talkOrder)
                    return false;

                if (pending == 0)
                    setInt(PendingOutcomeKey, (int)outcome);
                if (getInt(PendingOutcomeKey) != (int)outcome)
                    return false;
            }

            if (existing == 0)
                setInt(key, desired);

            return getInt(key) == desired &&
                (!agrees || getInt(PendingOutcomeKey) == (int)outcome);
        }

        /// <summary>
        /// Records one household's independent answer for a specific legal
        /// outcome. A player's selection cannot stand in for either answer.
        /// </summary>
        public static bool TryRecordHouseholdConsent(
            RC01Household household, RC01ChenYanOutcome outcome, bool agrees,
            Func<string, int> getInt, Action<string, int> setInt)
        {
            if (!IsIdentityRegistrationOutcome(outcome))
                return false;
            string key = HouseholdConsentKey(household, outcome);
            return TryWriteImmutableDecision(key, agrees ? 1 : 2, outcome, getInt, setInt);
        }

        /// <summary>
        /// Only a named registrar can record approval, and only after both
        /// households have agreed to this same registration outcome.
        /// </summary>
        public static bool TryRecordAuthorityApproval(
            RC01ChenYanOutcome outcome, RC01Registrar registrar,
            Func<string, int> getInt, Action<string, int> setInt)
        {
            if (!IsIdentityRegistrationOutcome(outcome) ||
                !Enum.IsDefined(typeof(RC01Registrar), registrar) ||
                getInt == null ||
                getInt(HouseholdConsentKey(RC01Household.LinSu, outcome)) != 1 ||
                getInt(HouseholdConsentKey(RC01Household.Qiuniang, outcome)) != 1)
                return false;

            return TryWriteImmutableDecision(
                AuthorityApprovalKey(outcome), (int)registrar, outcome, getInt, setInt);
        }

        /// <summary>
        /// Returns the consented outcome, if one is pending. It also recovers
        /// the narrow crash window between the consent key and pending marker.
        /// </summary>
        public static bool TryReadPendingOutcome(
            Func<string, int> getInt, out RC01ChenYanOutcome? outcome,
            out bool chenYanConsentRecorded, out RC01FerryClues cluesFound,
            out RC01TalkOrder? talkOrder)
        {
            outcome = null;
            chenYanConsentRecorded = false;
            cluesFound = RC01FerryClues.None;
            talkOrder = null;
            if (getInt == null || getInt(ConfirmedKey) != 0 ||
                getInt(PendingSignatureKey) != 0 || getInt(ApprovalSignatureKey) != 0 ||
                getInt(CluesMaskKey) != 0 || getInt(TalkOrderKey) != 0 ||
                getInt(OutcomeKey) != 0 || getInt(LinSuNoteKey) != 0)
                return false;

            int pending = getInt(PendingOutcomeKey);
            if (pending != 0 && !Enum.IsDefined(typeof(RC01ChenYanOutcome), pending))
                return false;

            int agreedCount = 0;
            RC01ChenYanOutcome agreedOutcome = RC01ChenYanOutcome.KeepMarkedDead;
            foreach (RC01ChenYanOutcome candidate in Enum.GetValues(typeof(RC01ChenYanOutcome)))
            {
                int decision = getInt(ChenYanConsentKey(candidate));
                if (decision < 0 || decision > 2)
                    return false;
                if (decision == 1)
                {
                    agreedCount++;
                    agreedOutcome = candidate;
                }
            }

            if (agreedCount > 1)
                return false;
            if (pending == 0 && agreedCount == 0)
                return true;

            if (pending == 0)
            {
                outcome = agreedOutcome;
                chenYanConsentRecorded = true;
            }
            else
            {
                outcome = (RC01ChenYanOutcome)pending;
                int selectedDecision = getInt(ChenYanConsentKey(outcome.Value));
                if (selectedDecision == 2 ||
                    (agreedCount == 1 && agreedOutcome != outcome.Value))
                    return false;
                chenYanConsentRecorded = selectedDecision == 1;
            }

            int rawClues = getInt(PendingCluesMaskKey);
            int rawOrder = getInt(PendingTalkOrderKey);
            if (rawClues != (int)RC01FerryClues.All ||
                !Enum.IsDefined(typeof(RC01TalkOrder), rawOrder))
                return false;
            cluesFound = (RC01FerryClues)rawClues;
            talkOrder = (RC01TalkOrder)rawOrder;
            return true;
        }

        public static bool HasRequiredApprovals(
            RC01ChenYanOutcome outcome, Func<string, int> getInt)
        {
            if (getInt == null || !Enum.IsDefined(typeof(RC01ChenYanOutcome), outcome) ||
                getInt(PendingOutcomeKey) != (int)outcome ||
                getInt(ChenYanConsentKey(outcome)) != 1)
                return false;

            if (outcome == RC01ChenYanOutcome.KeepMarkedDead)
                return true;
            if (!IsIdentityRegistrationOutcome(outcome))
                return false;

            int registrar = getInt(AuthorityApprovalKey(outcome));
            return getInt(HouseholdConsentKey(RC01Household.LinSu, outcome)) == 1 &&
                getInt(HouseholdConsentKey(RC01Household.Qiuniang, outcome)) == 1 &&
                (registrar == (int)RC01Registrar.HanQiao ||
                 registrar == (int)RC01Registrar.YiLei);
        }

        /// <summary>
        /// Reads the next real approval still required for this exact pending
        /// identity change. The view asks each household separately, then
        /// presents the named registrars only after both say yes.
        /// </summary>
        public static bool TryReadRegistrationPrompt(
            RC01ChenYanOutcome outcome,
            Func<string, int> getInt,
            out RC01RegistrationPrompt prompt)
        {
            prompt = RC01RegistrationPrompt.Unavailable;
            if (!IsIdentityRegistrationOutcome(outcome) || getInt == null ||
                !TryReadPendingOutcome(getInt,
                    out RC01ChenYanOutcome? pendingOutcome,
                    out bool chenYanConsentRecorded,
                    out RC01FerryClues clues,
                    out RC01TalkOrder? talkOrder) ||
                !pendingOutcome.HasValue || pendingOutcome.Value != outcome ||
                !chenYanConsentRecorded || clues != RC01FerryClues.All ||
                !talkOrder.HasValue)
                return false;

            int linSu = getInt(HouseholdConsentKey(RC01Household.LinSu, outcome));
            int qiuniang = getInt(HouseholdConsentKey(RC01Household.Qiuniang, outcome));
            int authority = getInt(AuthorityApprovalKey(outcome));
            if (linSu < 0 || linSu > 2 || qiuniang < 0 || qiuniang > 2 ||
                authority < 0 || authority > 2)
                return false;

            if (linSu == 2 || qiuniang == 2)
            {
                if (authority != 0)
                    return false;
                prompt = RC01RegistrationPrompt.Refused;
                return true;
            }

            if (authority != 0 && (linSu != 1 || qiuniang != 1))
                return false;
            if (linSu == 0)
            {
                prompt = RC01RegistrationPrompt.LinSuConsent;
                return true;
            }
            if (qiuniang == 0)
            {
                prompt = RC01RegistrationPrompt.QiuniangConsent;
                return true;
            }
            if (authority == 0)
            {
                prompt = RC01RegistrationPrompt.AuthorityApproval;
                return true;
            }
            if (authority == (int)RC01Registrar.HanQiao ||
                authority == (int)RC01Registrar.YiLei)
            {
                prompt = RC01RegistrationPrompt.Approved;
                return true;
            }
            return false;
        }

        public static bool CanRecord(RC01ChenYanRecord record, Func<string, int> getInt)
        {
            if (getInt == null || getInt(ConfirmedKey) != 0 ||
                !IsValidRecord(record, getInt))
                return false;

            int intent = getInt(PendingSignatureKey);
            int approval = getInt(ApprovalSignatureKey);
            if (intent == 0 && approval == 0)
            {
                // No commit intent means a clean payload. Consent and approval
                // facts may already exist, but no roster result may be orphaned.
                return getInt(PendingOutcomeKey) == (int)record.Outcome &&
                    getInt(CluesMaskKey) == 0 &&
                    getInt(TalkOrderKey) == 0 &&
                    getInt(OutcomeKey) == 0 &&
                    getInt(LinSuNoteKey) == 0;
            }

            return (intent == 0 || intent == Signature(record)) &&
                (approval == 0 || approval == ApprovalSignature(record)) &&
                CompatiblePending(getInt, CluesMaskKey, (int)RC01FerryClues.All) &&
                CompatiblePending(getInt, TalkOrderKey, (int)record.TalkOrder) &&
                CompatiblePending(getInt, OutcomeKey, (int)record.Outcome) &&
                CompatiblePending(getInt, LinSuNoteKey, 1);
        }

        public static bool TryRecord(RC01ChenYanRecord record)
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRecord(
                record,
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value));
        }

        public static bool TryRecord(
            RC01ChenYanRecord record,
            Func<string, int> getInt,
            Action<string, int> setInt)
        {
            if (getInt == null || setInt == null || !CanRecord(record, getInt))
                return false;

            setInt(ApprovalSignatureKey, ApprovalSignature(record));
            setInt(PendingSignatureKey, Signature(record));
            setInt(CluesMaskKey, (int)record.CluesFound);
            setInt(TalkOrderKey, (int)record.TalkOrder);
            setInt(OutcomeKey, (int)record.Outcome);
            setInt(LinSuNoteKey, record.LinSuRegisterNoteRecorded ? 1 : 0);
            setInt(ConfirmedKey, 1);
            return true;
        }

        public static bool TryRead(out RC01ChenYanRecord? record)
        {
            record = null;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryRead(key => variables.GetInt(key), out record);
        }

        public static bool TryRead(Func<string, int> getInt, out RC01ChenYanRecord? record)
        {
            record = null;
            if (getInt == null)
                return false;
            int confirmed = getInt(ConfirmedKey);
            if (confirmed == 0)
            {
                // Torn records must be recovered by the exact prior choice,
                // never represented as a clean or completed roster case.
                return getInt(PendingSignatureKey) == 0 &&
                    getInt(ApprovalSignatureKey) == 0 &&
                    getInt(CluesMaskKey) == 0 &&
                    getInt(TalkOrderKey) == 0 &&
                    getInt(OutcomeKey) == 0 &&
                    getInt(LinSuNoteKey) == 0;
            }
            if (confirmed != 1)
                return false;

            int rawClues = getInt(CluesMaskKey);
            int rawOrder = getInt(TalkOrderKey);
            int rawOutcome = getInt(OutcomeKey);
            int rawNote = getInt(LinSuNoteKey);

            if (rawClues != (int)RC01FerryClues.All ||
                !Enum.IsDefined(typeof(RC01TalkOrder), rawOrder) ||
                !Enum.IsDefined(typeof(RC01ChenYanOutcome), rawOutcome) ||
                rawNote != 1)
                return true;

            var saved = new RC01ChenYanRecord(
                (RC01FerryClues)rawClues,
                (RC01TalkOrder)rawOrder,
                (RC01ChenYanOutcome)rawOutcome,
                linSuRegisterNoteRecorded: true);
            // The older intent was optional. When present it must agree
            // with the outcome and interview order, even in a signed save.
            if (!CompatiblePending(getInt, PendingSignatureKey, Signature(saved)))
                return true;

            int approval = getInt(ApprovalSignatureKey);
            bool valid = approval == 0
                ? !HasRegistrationMetadata(getInt) && IsLegacyValidRecord(saved, getInt)
                : approval == ApprovalSignature(saved) && IsValidRecord(saved, getInt);
            if (valid)
                record = saved;
            return true;
        }

        // A damaged new record must not fall back to the pre-consent format
        // just because its approval signature is missing.
        private static bool HasRegistrationMetadata(Func<string, int> read) =>
            read(PendingOutcomeKey) != 0 || read(PendingCluesMaskKey) != 0 ||
            read(PendingTalkOrderKey) != 0 || read(ChenYanRestoreConsentKey) != 0 ||
            read(ChenYanKeepDeadConsentKey) != 0 || read(ChenYanNewNameConsentKey) != 0 ||
            read(LinSuRestoreConsentKey) != 0 || read(LinSuNewNameConsentKey) != 0 ||
            read(QiuniangRestoreConsentKey) != 0 || read(QiuniangNewNameConsentKey) != 0 ||
            read(AuthorityRestoreApprovalKey) != 0 || read(AuthorityNewNameApprovalKey) != 0;

        public static bool TryResetForNewVoyage()
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return variables != null && TryResetForNewVoyage(
                (key, value) => variables.Set(key, value));
        }

        public static bool TryResetForNewVoyage(Action<string, int> setInt)
        {
            if (setInt == null)
                return false;
            setInt(ConfirmedKey, 0);
            setInt(PendingSignatureKey, 0);
            setInt(ApprovalSignatureKey, 0);
            setInt(PendingOutcomeKey, 0);
            setInt(PendingCluesMaskKey, 0);
            setInt(PendingTalkOrderKey, 0);
            setInt(ChenYanRestoreConsentKey, 0);
            setInt(ChenYanKeepDeadConsentKey, 0);
            setInt(ChenYanNewNameConsentKey, 0);
            setInt(LinSuRestoreConsentKey, 0);
            setInt(LinSuNewNameConsentKey, 0);
            setInt(QiuniangRestoreConsentKey, 0);
            setInt(QiuniangNewNameConsentKey, 0);
            setInt(AuthorityRestoreApprovalKey, 0);
            setInt(AuthorityNewNameApprovalKey, 0);
            setInt(CluesMaskKey, 0);
            setInt(TalkOrderKey, 0);
            setInt(OutcomeKey, 0);
            setInt(LinSuNoteKey, 0);
            return true;
        }
    }
}
