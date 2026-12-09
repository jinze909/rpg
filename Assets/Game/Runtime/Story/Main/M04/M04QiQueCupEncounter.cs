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
        public static string Narration(M04QiQueCupEncounter cup, bool chinese)
        {
            if (cup == null) throw new ArgumentNullException(nameof(cup));
            switch (cup.Stage)
            {
                case M04QiQueCupStage.OfferingCup:
                    return chinese
                        ? "聚餐散了，栈桥上只剩几盏风灯。你和祁雀并排坐在靠岸的甲板边，脚悬在水面上。船身贴着桩子轻轻地磨。\n祁雀搬出一只小木箱，掀开盖子。稻草里躺着她从各个港口收来的杯子：歪嘴的，裂口的，釉色像隔夜粥的。\n她挑来挑去，挑出最丑的一只：缺了个口子的黑泥杯，杯身上还留着指印。她把它推到你面前。\n祁雀：“出海带着。丑到你想活着回来换掉它。”"
                        : "The dinner has broken up; only a few storm lanterns are left on the jetty. You and Qi Que sit side by side at the edge of the moored deck, feet over the water. The hull rubs softly against the piles.\nQi Que drags out a small crate and lifts the lid. Nested in straw are the cups she has collected from every port: crooked spouts, cracked rims, glazes the color of day-old porridge.\nShe picks through them and draws out the ugliest: a chipped black-clay cup with the potter's fingerprints still in it. She pushes it across to you.\nQi Que: \"Take it to sea. Ugly enough that you'll want to come back alive and swap it.\"";
                case M04QiQueCupStage.ChoosingReply:
                    return chinese
                        ? "你把杯子拿起来，在手里转了一圈。缺口正好在你嘴唇要碰的地方。\n祁雀抱着膝盖，等你开口。"
                        : "You pick the cup up and turn it once in your hand. The chip sits exactly where your lip would touch.\nQi Que hugs her knees and waits for you to say something.";
                case M04QiQueCupStage.Responding:
                    string response;
                    switch (cup.Reply)
                    {
                        case M04QiQueCupReply.TeaseUglyCup:
                            response = chinese ? "你说：“这杯子确实丑得让人睡不着。”" :
                                "You say: \"This cup really is too ugly to sleep next to.\"";
                            break;
                        case M04QiQueCupReply.AskForReplacement:
                            response = chinese ? "你说：“等我把沈砾带回来，你得给我换个好看的。”" :
                                "You say: \"When I bring Shen Li back, you owe me a prettier one.\"";
                            break;
                        case M04QiQueCupReply.PromiseToSettleDebt:
                            response = chinese ? "你说：“船贷的事，等这趟回来一起平。”" :
                                "You say: \"The ship loan. We'll settle it together when this run is done.\"";
                            break;
                        default:
                            throw new InvalidOperationException("A cup answer must be selected.");
                    }
                    return response + (chinese
                        ? "\n祁雀（晃了晃自己手里的茶杯）：“少替我操心。我的商号招牌名字我都想好了，等跑完这一趟，我去刻个印章。你只要别在半道上把命丢了，就算帮我省钱了。”\n你把杯子装进随船的包里，和抄来的潮道图放在一起。她扣上木箱，拍了拍，像拍一只睡着的猫。"
                        : "\nQi Que swirls the tea in her own cup.\nQi Que: \"Don't fuss over me. I've already picked the name for my trading house. After this run I'm getting a seal carved. You just don't lose your life halfway there, and that's money saved.\"\nYou pack the cup in your sea bag, next to the tide chart you copied. She shuts the crate and pats the lid, like patting a sleeping cat.");
                case M04QiQueCupStage.WithoutCup:
                    if (cup.CupRefused)
                        return chinese
                            ? "你把杯子轻轻推回去，谢过祁雀。\n祁雀（把杯子塞回稻草里）：“行，我替你留着。雾里认船，就用咱们约好的那盏普通信号灯。”"
                            : "You slide the cup gently back and thank Qi Que.\nQi Que tucks it back into the straw.\nQi Que: \"Fine, I'll keep it for you. In the fog we'll know each other by the ordinary signal lamp we agreed on.\"";
                    return chinese
                        ? "聚餐散了，祁雀一直没有露面。没有木箱，也没有杯子。\n雾里认船，只能靠事先约好的那盏普通信号灯了。"
                        : "The dinner breaks up and Qi Que never shows. No crate, no cup.\nIn the fog, the ships will have to know each other by the ordinary signal lamp you agreed on.";
                case M04QiQueCupStage.Complete:
                    return cup.CupTaken
                        ? chinese ? "黑泥杯躺在包里，挨着潮道图。你起身，回去准备启航。" :
                            "The black-clay cup rides in your bag beside the tide chart. You get up to finish readying the ship."
                        : cup.CupRefused
                            ? (chinese ? "杯子留在祁雀的木箱里。你起身，回去准备启航。" : "The cup stays in Qi Que's crate. You get up to finish readying the ship.")
                            : (chinese ? "码头的灯一盏一盏暗下去。你起身，回去准备启航。" : "One by one the dock lamps go dark. You get up to finish readying the ship.");
                default:
                    throw new InvalidOperationException("Begin M04 before showing the farewell.");
            }
        }

        public static string[] Choices(M04QiQueCupEncounter cup, bool chinese)
        {
            if (cup == null) throw new ArgumentNullException(nameof(cup));
            if (cup.Stage != M04QiQueCupStage.ChoosingReply)
                return Array.Empty<string>();
            if (chinese)
                return cup.DebtKnown
                    ? new[] { "这杯子确实丑得让人睡不着。", "回来你得给我换个好看的。", "船贷的事回来一起平。" }
                    : new[] { "这杯子确实丑得让人睡不着。", "回来你得给我换个好看的。" };
            return cup.DebtKnown
                ? new[] { "That cup will keep me awake.", "You owe me a nicer one after this.", "We'll settle the loan when I'm back." }
                : new[] { "That cup will keep me awake.", "You owe me a nicer one after this." };
        }
    }
}
