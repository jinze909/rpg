using System;
using GamingIsLove.Makinom;

namespace Rpg.Soundwell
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
            "rpg.return.m02.living-registration-stamped";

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
        // Han Qiao's desk, by day. The opening narration carries the Mirror
        // Bay warrant so it is the first page read on location; Han Qiao then
        // speaks, the M01 choice shows through what the player carries or
        // says, and he ends on the list he cannot match.
        public static string Introduction(M02HarborDesk desk, bool chinese)
        {
            if (desk == null)
                throw new ArgumentNullException(nameof(desk));
            if (desk.Stage == M02HarborDeskStage.NotStarted)
                throw new InvalidOperationException("Begin the M02 office before rendering dialogue.");

            string opening = chinese
                ? "长廊上排着办事的人：卖鱼的，领粮的，来问船期的。\n墙上贴着一张潮汐表，被人用指甲划出一道一道的记号。\n韩峤坐在桌后，一手压着粮册，一手拨算盘。见你进来，他没起身，从粮册底下抽出一份镜湾赎人文书，推到桌角，转过来让你看。\n纸角盖着两三个印。文书上说，赤盐矿主鲁斯正把部分战俘转记成“债工”，准备赶在监察船到达之前拆散转运。\n页边一行小字，是镜湾监察官伊蕾的批注：她能提供合法登岛的窗口，命令不了私人押运队。\n韩峤：“一船三十个人，单是备四天的面，就够我算一阵。船坞里有一条能用的船，可船坞只认港务署盖过印的身份文书。”\n韩峤：“我不能替所有人担保。我能替第一条船担保。”"
                : "Outside, a queue fills the corridor; thumbnail marks score the tide table on the wall.\nHan Qiao is at his abacus. Without getting up, he slides a ransom warrant from Mirror Bay across the desk.\nRus of the Red Salt mines is relabeling prisoners as bonded laborers, to split them up and ship them off before the inspection ship arrives.\nIn the margin, Ilei of Mirror Bay has noted that she can open a lawful landing window but cannot command private escorts.\nHan Qiao: \"Thirty people, four days of flour. That alone keeps me counting. There's one ship in the dock fit to sail, but the dock only takes papers this office has stamped.\"\nHan Qiao: \"I can't vouch for everyone. I can vouch for the first ship.\"";

            string list = chinese
                ? "\n韩峤：“名单上的人，有一半我对不上。”"
                : "\nHan Qiao: \"Half the names on that list, I can't match.\"";

            if (desk.LivingRegistryStamped)
                return opening + (chinese
                    ? "\n你那份恢复户籍的呈文上，印泥还没干透。"
                    : "\nThe seal on your registration petition is still wet.") + list;
            if (desk.PriorPensionChoice == M01PensionChoice.RegisterLivingIdentity)
                return opening + (chinese
                    ? "\n恢复户籍的呈文还揣在你怀里，名字是用真名写的。"
                    : "\nYour petition to restore your registration is still inside your coat, made out in your real name.") + list;
            if (desk.PriorPensionChoice == M01PensionChoice.KeepIdentityUnregistered)
                return opening + (chinese
                    ? "\n你告诉他，你答应过姜婶，暂不登记。\n韩峤把船坞的文书放回原处。\n韩峤：“那我先不给船坞发话。商船和旧部的护卫，你都还可以问。”"
                    : "\nYou tell him you promised Aunt Jiang to stay off the register for now.\nHan Qiao puts the dock papers back where they were.\nHan Qiao: \"Then I won't send word to the dock yet. You can still ask about a merchant ship, or an escort from the old brigade.\"") + list;
            return opening + (chinese
                ? "\n“要是我现在不想公开战死者的真名呢？”\n韩峤把算盘推到一边，看了你一会儿。\n韩峤：“申请我可以先收。你得给我一个批注的凭据，或者替我核一份移交名册。等我盖了印，船坞也认这份文书。”\n韩峤：“名单上的人，有一半我对不上。你替我核，核得准，申请的事就好说。”"
                : "\n\"What if I'd rather not go public with a dead man's name just yet?\"\nHan Qiao pushes the abacus aside and studies you a moment.\nHan Qiao: \"You can file a missing-return petition with me now. To sign it I need grounds: something I can annotate, or you checking a transfer list for me. Once it bears my seal, the dock will take it.\"\nHan Qiao: \"Half the names on that list, I can't match. Check them for me, check them right, and your petition gets easier.\"");
        }

        public static string Result(M02HarborDeskAction action, bool chinese)
        {
            switch (action)
            {
                case M02HarborDeskAction.PresentLivingRegistration:
                    return chinese
                        ? "你把呈文放到他桌上：“我决定用真名登记。姜婶那边的抚恤账，我来担。”\n韩峤看了你一眼，提起印，在呈文上按下去。\n韩峤：“好。官船坞的第一条船给你备着。船往哪儿开，你自己定。”"
                        : "You lay the petition on his desk. \"I'm registering under my real name. Aunt Jiang's pension account is mine to carry.\"\nHan Qiao looks at you a moment, then presses his seal onto the petition.\nHan Qiao: \"Good. The first ship at the official dock is yours to fit out. Where she sails is your call.\"";
                case M02HarborDeskAction.AskAboutQiQueShip:
                    return chinese
                        ? "你说祁雀有条船，而且她已经算过了。\n韩峤抬头看了你一眼，手指在算盘边上敲了敲。\n韩峤：“祁雀的船贷，下个月初五到期。船还押在港务署，债权是我管的账。她没跟你说？”\n你没说话。她没告诉你。"
                        : "You tell him Qi Que has a ship, and she has already run the numbers.\nHan Qiao glances up and drums his fingers on the desk.\nHan Qiao: \"Qi Que's ship loan falls due on the fifth of next month. Her ship is still mortgaged to this office, and I keep that account. She didn't tell you?\"\nYou say nothing. She didn't.";
                case M02HarborDeskAction.AskAboutLuJunEscort:
                    return chinese
                        ? "你说陆钧的人也在找你，说能出护卫。\n韩峤：“陆钧的旧部？刀是真能使，矿营里也有他们的线人。”\n韩峤：“可他们要明着挂第三旅的旧军旗。旗子一升，看见的就不只是你我了。你自己掂量。”"
                        : "You mention that Lu Jun's people are looking for you too, offering an escort.\nHan Qiao: \"Lu Jun's old soldiers? They can fight, and they have contacts inside the mine camps.\"\nHan Qiao: \"But they'll want the Third Brigade flag flying, in the open. Once that flag goes up, it isn't only you and me who see it. Weigh that.\"";
                case M02HarborDeskAction.AssistTransferList:
                    return chinese
                        ? "你把那份赎人文书拿起来，折好，揣进怀里。\n韩峤：“伊蕾能开登岛的窗口，私人押运队可不听她的。名字核对了，人才赎得回来。”\n韩峤：“你替我核，核得准，别的事都好说。”"
                        : "You pick up the warrant, fold it, and tuck it inside your coat.\nHan Qiao: \"Ilei can open a landing window, but the private escorts don't answer to her. Get the names right and we can buy those people back.\"\nHan Qiao: \"Check it right, and the rest gets easier.\"";
                default:
                    throw new ArgumentOutOfRangeException(nameof(action), action, null);
            }
        }
    }
}
