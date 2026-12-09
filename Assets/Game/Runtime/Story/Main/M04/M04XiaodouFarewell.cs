using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    public enum M04FarewellStage
    {
        NotStarted,
        Greeting,
        ChoosingTrueLine,
        HearingResponse,
        Complete
    }

    public enum M04XiaodouAnswer
    {
        TeachRealLine,
        KeepStageLine
    }

    // One independent pre-departure encounter; it never grants a ship,
    // invents a passenger, or advances the voyage without the M04 host.
    public sealed class M04XiaodouFarewell
    {
        public M04XiaodouFarewell(bool promptedOnStage)
        {
            PromptedOnStage = promptedOnStage;
        }

        public bool PromptedOnStage { get; }
        public M04FarewellStage Stage { get; private set; }
        public M04XiaodouAnswer? Answer { get; private set; }
        public bool TaughtRealLine => Answer == M04XiaodouAnswer.TeachRealLine;

        public void Begin()
        {
            Require(M04FarewellStage.NotStarted);
            Stage = M04FarewellStage.Greeting;
        }

        public void ReceiveCandy()
        {
            Require(M04FarewellStage.Greeting);
            Stage = M04FarewellStage.ChoosingTrueLine;
        }

        public void AnswerChild(M04XiaodouAnswer answer)
        {
            Require(M04FarewellStage.ChoosingTrueLine);
            if (!Enum.IsDefined(typeof(M04XiaodouAnswer), answer))
                throw new ArgumentOutOfRangeException(nameof(answer));
            Answer = answer;
            Stage = M04FarewellStage.HearingResponse;
        }

        public void SayGoodbye()
        {
            Require(M04FarewellStage.HearingResponse);
            Stage = M04FarewellStage.Complete;
        }

        // Keep the player's actual answer if the host fails to persist it.
        // Only a successful host callback makes this farewell final.
        public void SayGoodbye(Action<M04XiaodouFarewell> recordWithHost)
        {
            if (recordWithHost == null)
                throw new ArgumentNullException(nameof(recordWithHost));
            SayGoodbye();
            try
            {
                recordWithHost(this);
            }
            catch
            {
                Stage = M04FarewellStage.HearingResponse;
                throw;
            }
        }

        private void Require(M04FarewellStage expected)
        {
            if (Stage != expected)
                throw new InvalidOperationException("M04 farewell is not at " + expected + ".");
        }
    }

    public static class M04XiaodouFarewellFacts
    {
        public const string RealLineKey = "rpg.story.m04.xiaodou-true-line";

        internal static bool TryResetForNewVisit()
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
            // A replay cannot inherit last voyage's taught/untaught answer.
            setInt(RealLineKey, 0);
            return true;
        }

        public static bool TryRecord(M04XiaodouFarewell farewell)
        {
            if (farewell == null) throw new ArgumentNullException(nameof(farewell));
            if (farewell.Stage != M04FarewellStage.Complete || !farewell.Answer.HasValue)
                throw new InvalidOperationException("Do not record unfinished M04 dialogue.");
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return false;
            return TryRecord(farewell,
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value));
        }

        public static bool TryRecord(M04XiaodouFarewell farewell,
            Func<string, int> getInt, Action<string, int> setInt)
        {
            if (farewell == null) throw new ArgumentNullException(nameof(farewell));
            if (farewell.Stage != M04FarewellStage.Complete || !farewell.Answer.HasValue)
                throw new InvalidOperationException("Do not record unfinished M04 dialogue.");
            if (getInt == null || setInt == null ||
                M06RescuePlanFacts.HasOrphanedDownstreamFacts(getInt))
                return false;
            // 1 = actually taught; 2 = explicitly kept the stage line.
            int expected = farewell.TaughtRealLine ? 1 : 2;
            setInt(RealLineKey, expected);
            // The continuation must not advance until the chosen answer
            // is actually readable from the authoritative story store.
            return getInt(RealLineKey) == expected;
        }

        public static bool TryRead(out bool taught)
        {
            taught = false;
            if (!Maki.Initialized || Maki.Game?.Variables == null)
                return false;
            return TryRead(key => Maki.Game.Variables.GetInt(key), out taught);
        }

        // 0/unset is not an answer. A replay or interrupted farewell must
        // never masquerade as the player's deliberate "keep the stage line"
        // choice (2). Reject malformed saved values for the same reason.
        public static bool TryRead(Func<string, int> getInt, out bool taught)
        {
            taught = false;
            if (getInt == null)
                return false;
            int recorded = getInt(RealLineKey);
            if (recorded != 1 && recorded != 2)
                return false;
            taught = recorded == 1;
            return true;
        }
    }

    public static class M04XiaodouFarewellCopy
    {
        public static string Describe(M04XiaodouFarewell farewell, bool chinese)
        {
            if (farewell == null) throw new ArgumentNullException(nameof(farewell));
            switch (farewell.Stage)
            {
                case M04FarewellStage.Greeting:
                    return chinese
                        ? "出发前夜，栈桥边飘着杂鱼汤的味道。阿鸢抱着少了一根弦的旧琴，唱着一首没人知道原词的歌。\n街口有人在喊你。小豆从街口跑来，在栈桥的木板上滑了一下，又站稳了。她双手捧着一个油纸包，举到你面前。\n小豆：“我奶奶让我给你送来。她说坐船的人嘴里苦，吃点甜的。”"
                        : "The night before departure. Fish stew steams by the jetty, and A Yuan sings to an old lute missing a string, a song nobody knows the words to.\nSomeone calls your name from the end of the street. Xiaodou comes running, skids on the jetty planks and catches herself. She holds up a packet wrapped in oiled paper.\nXiaodou: \"Grandma told me to bring you this. She says people going to sea get a bitter mouth, so eat something sweet.\"";
                case M04FarewellStage.ChoosingTrueLine:
                    return chinese
                        ? "你揭开油纸一角。糖人披着披风，举着一把刀，站在一截桥上，和广场上卖的一模一样。\n小豆（仰起脸）：“那句‘桥在我在’，我今天练了二十遍，再也不会忘词了！”\n她挺了挺胸，等你夸她。"
                        : "You peel back a corner of the paper. The sugar figure wears a cape and raises a sword on a stub of bridge, exactly like the ones sold in the square.\nXiaodou: \"'While the bridge stands, so do I!' I practised it twenty times today. I'll never forget it again!\"\nShe puffs out her chest and waits for you to praise her.";
                case M04FarewellStage.HearingResponse:
                    if (farewell.TaughtRealLine)
                    {
                        if (chinese)
                        {
                            string reply = farewell.PromptedOnStage
                                ? "小豆（低头看看糖人）：“你那天帮我提词，提的那一句原来是你自己喊的？‘谁带了多余的绳子’，那听着不像大将军说的话呀。”"
                                : "小豆（愣了一下）：“……‘谁带了多余的绳子’？那听着不像大将军说的话呀。”";
                            return "你蹲下来，和她一样高。\n" + reply +
                                "\n你说：“是不像。那天最后三个掉队的人已经过了桥，主缆还绷着。我们得找根绳子稳住主缆，让桥再撑一会儿。”" +
                                "\n小豆想了很久，把糖人的油纸又包好，包得很仔细。\n小豆（点点头）：“那我记住了。等我长大一点，我就照这句演。”";
                        }

                        string response = farewell.PromptedOnStage
                            ? "Xiaodou: \"The line you whispered to me that day was what you really shouted? 'Who has spare rope?' That doesn't sound like a great general at all.\""
                            : "Xiaodou: \"...'Who has spare rope?' That doesn't sound like a great general at all.\"";
                        return "You crouch down to her height.\n" + response +
                            "\nYou say: \"It doesn't. The last three stragglers were already across. The main cable was still taut. We needed spare rope to steady it and keep the bridge up a little longer.\"" +
                            "\nXiaodou thinks for a long time, then folds the oiled paper back over the sugar figure, very carefully.\nXiaodou: \"Then I'll remember it. When I'm a bit bigger, that's the line I'll do.\"";
                    }
                    return chinese
                        ? "你说：“背得好。替我谢谢姜婶，回去早点睡。”\n小豆用力点头，祝你一路顺风，抱着糖人蹦蹦跳跳地跑回了西巷。"
                        : "You say: \"Well recited. Thank your grandma, Aunt Jiang, for me, and get to bed early.\"\nXiaodou nods hard, wishes you a safe voyage, and skips back toward West Lane with the sugar figure.";
                case M04FarewellStage.Complete:
                    return chinese ? "她跑到街口，又回头冲你挥了挥手。你把糖人收进怀里。" :
                        "At the corner she turns and waves. You tuck the sugar figure inside your coat.";
                default:
                    throw new InvalidOperationException("Begin M04 before describing it.");
            }
        }

        public static string[] Choices(M04XiaodouFarewell farewell, bool chinese)
        {
            if (farewell == null) throw new ArgumentNullException(nameof(farewell));
            if (farewell.Stage != M04FarewellStage.ChoosingTrueLine)
                return Array.Empty<string>();
            return chinese
                ? new[] { "其实那天我喊的是“谁带了多余的绳子”。", "背得好。替我谢谢姜婶。" }
                : new[] { "I actually shouted, 'Who has spare rope?'", "Nicely done. Thank your grandma." };
        }
    }
}
