using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    public enum M02HarborDeskStage
    {
        NotStarted,
        Discussing,
        Finished
    }

    public enum M02HarborDeskAction
    {
        PresentLivingRegistration,
        AskAboutQiQueShip,
        AskAboutLuJunEscort,
        AssistTransferList
    }

    /// <summary>
    /// M02's first harbor-office visit. The M01 pension choice is only intent:
    /// registration is effective after papers are actually stamped here.
    /// Discussing Qi Que's boat can reveal its debt without changing voyage_path.
    /// Makinom owns persisted facts; the scene host commits an accepted outcome.
    /// </summary>
    public sealed class M02HarborDesk
    {
        public M02HarborDesk(M01PensionChoice priorPensionChoice)
        {
            M01HomecomingResponse.PensionPathFor(priorPensionChoice);
            PriorPensionChoice = priorPensionChoice;
        }

        public M01PensionChoice PriorPensionChoice { get; }
        public M02HarborDeskStage Stage { get; private set; }
        public bool LivingRegistryStamped { get; private set; }
        public bool QiQueDebtDiscovered { get; private set; }
        public bool LuJunEscortDiscussed { get; private set; }
        public bool TransferAssistanceAccepted { get; private set; }
        public M02HarborDeskAction? LastAction { get; private set; }

        public bool CanPresentLivingPapers =>
            PriorPensionChoice == M01PensionChoice.RegisterLivingIdentity &&
            !LivingRegistryStamped;

        public void Begin()
        {
            Require(M02HarborDeskStage.NotStarted);
            Stage = M02HarborDeskStage.Discussing;
        }

        public bool Act(M02HarborDeskAction action)
        {
            Require(M02HarborDeskStage.Discussing);
            bool changed;
            switch (action)
            {
                case M02HarborDeskAction.PresentLivingRegistration:
                    if (!CanPresentLivingPapers)
                        throw new InvalidOperationException(
                            "M02 cannot stamp living papers without the M01 public-registration decision.");
                    LivingRegistryStamped = true;
                    changed = true;
                    break;
                case M02HarborDeskAction.AskAboutQiQueShip:
                    changed = !QiQueDebtDiscovered;
                    QiQueDebtDiscovered = true;
                    break;
                case M02HarborDeskAction.AskAboutLuJunEscort:
                    changed = !LuJunEscortDiscussed;
                    LuJunEscortDiscussed = true;
                    break;
                case M02HarborDeskAction.AssistTransferList:
                    changed = !TransferAssistanceAccepted;
                    TransferAssistanceAccepted = true;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(action), action, null);
            }

            LastAction = action;
            return changed;
        }

        public M02HarborDeskOutcome Finish()
        {
            Require(M02HarborDeskStage.Discussing);
            Stage = M02HarborDeskStage.Finished;
            return new M02HarborDeskOutcome(LivingRegistryStamped,
                QiQueDebtDiscovered, TransferAssistanceAccepted);
        }

        // Makinom persists observed harbor-desk facts only when leaving the desk.
        // When that host write fails, restore Discussing while keeping stamped
        // registration, debt discovery, and assistance state so retry stays safe.
        public void Finish(Action<M02HarborDeskOutcome> recordWithHost)
        {
            if (recordWithHost == null)
                throw new ArgumentNullException(nameof(recordWithHost));
            M02HarborDeskStage before = Stage;
            M02HarborDeskOutcome outcome = Finish();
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

        private void Require(M02HarborDeskStage expected)
        {
            if (Stage != expected)
                throw new InvalidOperationException(
                    "M02 harbor office is not at " + expected + ".");
        }
    }

    /// <summary>
    /// Immutable observed outcome. The office offers a first official ship
    /// after a stamped registration, but does NOT choose/complete voyage_path.
    /// Accepting transfer assistance may later support a missing-return
    /// application; it does NOT itself approve one or change pension_path.
    /// </summary>
    public sealed class M02HarborDeskOutcome
    {
        internal M02HarborDeskOutcome(bool stamped, bool qiDebt, bool assisted)
        {
            LivingRegistryStamped = stamped;
            QiQueDebtDiscovered = qiDebt;
            TransferAssistanceAccepted = assisted;
        }

        public bool LivingRegistryStamped { get; }
        public bool QiQueDebtDiscovered { get; }
        public bool TransferAssistanceAccepted { get; }
        public bool OfficialShipOffered => LivingRegistryStamped;
    }

    /// <summary>
    /// The official dock requires a real M02 stamp: either living papers
    /// accepted at this desk or the separate missing-return approval.
    /// M01's stated intention and an unapproved M02 request cannot book it.
    /// Makinom owns these facts; ORK owns the save lifecycle.
    /// </summary>
    public static class M02OfficialDockFacts
    {
        public const string LivingRegistrationStampedKey =
            "rpg.story.m02.living-registration-stamped";

        public static bool IsEffective(bool livingRegistrationStamped,
            bool missingReturnApproved) =>
            livingRegistrationStamped || missingReturnApproved;

        public static bool TryRecordLivingRegistration(M02HarborDeskOutcome outcome)
        {
            if (outcome == null)
                throw new ArgumentNullException(nameof(outcome));
            if (!outcome.LivingRegistryStamped)
                throw new InvalidOperationException(
                    "Only the observed M02 living-registration stamp can unlock official passage.");
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return false;
            return TryRecordLivingRegistration(outcome,
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value));
        }

        public static bool TryRecordLivingRegistration(M02HarborDeskOutcome outcome,
            Func<string, int> getInt, Action<string, int> setInt)
        {
            if (outcome == null)
                throw new ArgumentNullException(nameof(outcome));
            if (!outcome.LivingRegistryStamped)
                throw new InvalidOperationException(
                    "Only the observed M02 living-registration stamp can unlock official passage.");
            if (getInt == null || setInt == null ||
                M06RescuePlanFacts.HasOrphanedDownstreamFacts(getInt))
                return false;
            setInt(LivingRegistrationStampedKey, 1);
            return true;
        }

        public static bool TryReadEffective(out bool officialRegistrationEffective)
        {
            officialRegistrationEffective = false;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return false;

            return TryReadEffective(key => variables.GetInt(key),
                out officialRegistrationEffective);
        }

        public static bool TryReadEffective(Func<string, int> getInt,
            out bool officialRegistrationEffective)
        {
            officialRegistrationEffective = false;
            if (getInt == null)
                return false;

            officialRegistrationEffective = IsEffective(
                getInt(LivingRegistrationStampedKey) == 1,
                getInt(M02MissingReturnFacts.ApprovalKey) == 1);
            return true;
        }
    }

    public static class M02HarborDeskDialogue
    {
        // M9: copy lives in tools/localization/strings/m02_harbor_desk.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        // Han Qiao's desk, by day. The opening narration carries the Jingwan
        // warrant so it is the first page read on location; Han Qiao then
        // speaks, the M01 choice shows through what the player carries or
        // says, and he ends on the list he cannot match.
        public static string Introduction(M02HarborDesk desk, bool chinese)
        {
            if (desk == null)
                throw new ArgumentNullException(nameof(desk));
            if (desk.Stage == M02HarborDeskStage.NotStarted)
                throw new InvalidOperationException("Begin the M02 office before rendering dialogue.");

            string opening = Copy("m02.harbor_desk.opening", chinese);

            string list = Copy("m02.harbor_desk.list_unmatched", chinese);

            if (desk.LivingRegistryStamped)
                return opening + Copy("m02.harbor_desk.intro.stamped", chinese) + list;
            if (desk.PriorPensionChoice == M01PensionChoice.RegisterLivingIdentity)
                return opening + Copy("m02.harbor_desk.intro.carrying_petition", chinese) + list;
            if (desk.PriorPensionChoice == M01PensionChoice.KeepIdentityUnregistered)
                return opening + Copy("m02.harbor_desk.intro.kept_unregistered", chinese) + list;
            return opening + Copy("m02.harbor_desk.intro.undecided", chinese);
        }

        public static string Result(M02HarborDeskAction action, bool chinese)
        {
            switch (action)
            {
                case M02HarborDeskAction.PresentLivingRegistration:
                    return Copy("m02.harbor_desk.result.present_registration", chinese);
                case M02HarborDeskAction.AskAboutQiQueShip:
                    return Copy("m02.harbor_desk.result.qi_que_ship", chinese);
                case M02HarborDeskAction.AskAboutLuJunEscort:
                    return Copy("m02.harbor_desk.result.lu_jun_escort", chinese);
                case M02HarborDeskAction.AssistTransferList:
                    return Copy("m02.harbor_desk.result.transfer_list", chinese);
                default:
                    throw new ArgumentOutOfRangeException(nameof(action), action, null);
            }
        }
    }
}
