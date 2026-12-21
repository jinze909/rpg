using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    public enum M04QiQueCupStage
    {
        NotStarted,
        OfferingCup,
        ChoosingReply,
        Responding,
        WithoutCup,
        Complete
    }

    public enum M04QiQueCupReply
    {
        TeaseUglyCup,
        AskForReplacement,
        PromiseToSettleDebt
    }

    /// <summary>
    /// The odd chipped cup is a physical gift only if Qi Que is there and
    /// actually hands it over. No ship choice, companion recruitment, or
    /// official passage is implied by this optional dockside farewell.
    /// </summary>
    public sealed class M04QiQueCupEncounter
    {
        public M04QiQueCupEncounter(bool qiQuePresent, bool debtKnown)
        {
            QiQuePresent = qiQuePresent;
            DebtKnown = debtKnown;
        }

        public bool QiQuePresent { get; }
        public bool DebtKnown { get; }
        public bool CupTaken { get; private set; }
        public bool CupRefused { get; private set; }
        public M04QiQueCupReply? Reply { get; private set; }
        public M04QiQueCupStage Stage { get; private set; }

        public void Begin()
        {
            Require(M04QiQueCupStage.NotStarted);
            Stage = QiQuePresent ? M04QiQueCupStage.OfferingCup :
                M04QiQueCupStage.WithoutCup;
        }

        public void ExamineGift()
        {
            Require(M04QiQueCupStage.OfferingCup);
            Stage = M04QiQueCupStage.ChoosingReply;
        }

        public void DeclineGift()
        {
            Require(M04QiQueCupStage.ChoosingReply);
            CupRefused = true;
            Stage = M04QiQueCupStage.WithoutCup;
        }

        public bool CanChoose(M04QiQueCupReply reply)
        {
            return Enum.IsDefined(typeof(M04QiQueCupReply), reply) &&
                (reply != M04QiQueCupReply.PromiseToSettleDebt || DebtKnown);
        }

        public void Choose(M04QiQueCupReply reply)
        {
            Require(M04QiQueCupStage.ChoosingReply);
            if (!CanChoose(reply))
                throw new InvalidOperationException("Cannot mention an undiscovered ship debt.");
            Reply = reply;
            // Only choosing a response to Qi Que's offered gift accepts it.
            CupTaken = true;
            Stage = M04QiQueCupStage.Responding;
        }

        public void Finish()
        {
            if (Stage != M04QiQueCupStage.Responding &&
                Stage != M04QiQueCupStage.WithoutCup)
                throw new InvalidOperationException("The cup farewell is not settled.");
            Stage = M04QiQueCupStage.Complete;
        }

        // Makinom records this encounter only after the player finishes.
        // When that host write fails, keep the exact selected reply and
        // physical gift state so the same farewell can be retried safely.
        public void Finish(Action<M04QiQueCupEncounter> recordWithHost)
        {
            if (recordWithHost == null)
                throw new ArgumentNullException(nameof(recordWithHost));
            M04QiQueCupStage before = Stage;
            Finish();
            try
            {
                recordWithHost(this);
            }
            catch
            {
                Stage = before;
                throw;
            }
        }

        private void Require(M04QiQueCupStage stage)
        {
            if (Stage != stage)
                throw new InvalidOperationException("M04 cup dialogue is not at " + stage + ".");
        }
    }

    public static class M04QiQueCupFacts
    {
        public const string CupCarriedKey = "rpg.story.m04.qi-cup-carried";

        // A replay of the dockside encounter must not reuse the last voyage's
        // physical gift. The M04 host calls this before opening the farewell.
        public static bool TryResetForNewVisit()
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return false;
            return TryResetForNewVisit((key, value) => variables.Set(key, value));
        }

        public static bool TryResetForNewVisit(Action<string, int> setInt)
        {
            if (setInt == null)
                return false;
            setInt(CupCarriedKey, 0);
            return true;
        }

        // Missing data is never evidence that a cup teleported aboard.
        // Makinom records the physical gift; ORK remains save authority.
        public static bool TryRecord(M04QiQueCupEncounter cup)
        {
            if (cup == null) throw new ArgumentNullException(nameof(cup));
            if (cup.Stage != M04QiQueCupStage.Complete)
                throw new InvalidOperationException("Incomplete M04 farewells cannot be recorded.");
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return false;
            return TryRecord(cup,
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value));
        }

        public static bool TryRecord(M04QiQueCupEncounter cup,
            Func<string, int> getInt, Action<string, int> setInt)
        {
            if (cup == null) throw new ArgumentNullException(nameof(cup));
            if (cup.Stage != M04QiQueCupStage.Complete)
                throw new InvalidOperationException("Incomplete M04 farewells cannot be recorded.");
            if (getInt == null || setInt == null ||
                M06RescuePlanFacts.HasOrphanedDownstreamFacts(getInt))
                return false;
            int expected = cup.CupTaken ? 1 : cup.CupRefused ? 3 : 2;
            setInt(CupCarriedKey, expected);
            // Distinguish absence (2) from refusal (3), even though both
            // use the ordinary lamp later. Require exact persisted evidence.
            return getInt(CupCarriedKey) == expected;
        }

        public static bool TryRead(out bool carrying)
        {
            carrying = false;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return false;
            return TryRead(key => variables.GetInt(key), out carrying);
        }

        public static bool TryRead(Func<string, int> getInt, out bool carrying)
        {
            carrying = false;
            if (getInt == null)
                return false;
            // 0/unknown means the encounter has not happened; 2 means no gift
            // was received, 3 means explicitly refused. Both use the ordinary lamp.
            // Existing 1/2 saves remain valid.
            int recorded = getInt(CupCarriedKey);
            if (recorded != 1 && recorded != 2 && recorded != 3)
                return false;
            carrying = recorded == 1;
            return true;
        }
    }

    public static class M04QiQueCupCopy
    {
        // M9: copy lives in tools/localization/strings/m04_qi_que_cup.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        public static string Narration(M04QiQueCupEncounter cup, bool chinese)
        {
            if (cup == null) throw new ArgumentNullException(nameof(cup));
            switch (cup.Stage)
            {
                case M04QiQueCupStage.OfferingCup:
                    return Copy("m04.qi_que_cup.offering_cup", chinese);
                case M04QiQueCupStage.ChoosingReply:
                    return Copy("m04.qi_que_cup.choosing_reply", chinese);
                case M04QiQueCupStage.Responding:
                    string response;
                    switch (cup.Reply)
                    {
                        case M04QiQueCupReply.TeaseUglyCup:
                            response = Copy("m04.qi_que_cup.reply.tease_ugly_cup", chinese);
                            break;
                        case M04QiQueCupReply.AskForReplacement:
                            response = Copy("m04.qi_que_cup.reply.ask_for_replacement", chinese);
                            break;
                        case M04QiQueCupReply.PromiseToSettleDebt:
                            response = Copy("m04.qi_que_cup.reply.settle_debt", chinese);
                            break;
                        default:
                            throw new InvalidOperationException("A cup answer must be selected.");
                    }
                    return response + Copy("m04.qi_que_cup.qi_que_answers", chinese) +
                        Copy("m04.qi_que_cup.half_pastry", chinese);
                case M04QiQueCupStage.WithoutCup:
                    // SCENE_SCRIPT_M04 section 3: she stays and shares half a
                    // pastry whether or not you took the cup; only a no-show
                    // leaves you alone on the jetty.
                    if (cup.CupRefused)
                        return Copy("m04.qi_que_cup.without_cup.refused", chinese) +
                            Copy("m04.qi_que_cup.half_pastry", chinese);
                    return Copy("m04.qi_que_cup.without_cup.no_show", chinese);
                case M04QiQueCupStage.Complete:
                    return cup.CupTaken
                        ? Copy("m04.qi_que_cup.complete.taken", chinese)
                        : cup.CupRefused
                            ? Copy("m04.qi_que_cup.complete.refused", chinese)
                            : Copy("m04.qi_que_cup.complete.none", chinese);
                default:
                    throw new InvalidOperationException("Begin M04 before showing the farewell.");
            }
        }

        public static string[] Choices(M04QiQueCupEncounter cup, bool chinese)
        {
            if (cup == null) throw new ArgumentNullException(nameof(cup));
            if (cup.Stage != M04QiQueCupStage.ChoosingReply)
                return Array.Empty<string>();
            return cup.DebtKnown
                ? new[]
                {
                    Copy("m04.qi_que_cup.choice.tease_ugly_cup", chinese),
                    Copy("m04.qi_que_cup.choice.ask_for_replacement", chinese),
                    Copy("m04.qi_que_cup.choice.settle_debt", chinese),
                }
                : new[]
                {
                    Copy("m04.qi_que_cup.choice.tease_ugly_cup", chinese),
                    Copy("m04.qi_que_cup.choice.ask_for_replacement", chinese),
                };
        }
    }
}
