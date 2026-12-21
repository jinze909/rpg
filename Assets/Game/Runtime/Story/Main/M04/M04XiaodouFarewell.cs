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
        // M9: copy lives in tools/localization/strings/m04_xiaodou_farewell.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        public static string Describe(M04XiaodouFarewell farewell, bool chinese)
        {
            if (farewell == null) throw new ArgumentNullException(nameof(farewell));
            switch (farewell.Stage)
            {
                case M04FarewellStage.Greeting:
                    // SCENE_SCRIPT_M04 一·船工聚餐与阿鸢的歌, then Xiaodou
                    // runs up with the sugar figure.
                    return Copy("m04.xiaodou_farewell.crew_supper", chinese) +
                        Copy("m04.xiaodou_farewell.greeting", chinese);
                case M04FarewellStage.ChoosingTrueLine:
                    return Copy("m04.xiaodou_farewell.choosing_true_line", chinese);
                case M04FarewellStage.HearingResponse:
                    if (farewell.TaughtRealLine)
                    {
                        string reply = Copy(farewell.PromptedOnStage
                            ? "m04.xiaodou_farewell.real_line.prompted"
                            : "m04.xiaodou_farewell.real_line.unprompted", chinese);
                        return Copy("m04.xiaodou_farewell.real_line.crouch", chinese) + reply +
                            Copy("m04.xiaodou_farewell.real_line.explain", chinese);
                    }
                    return Copy("m04.xiaodou_farewell.well_recited", chinese);
                case M04FarewellStage.Complete:
                    return Copy("m04.xiaodou_farewell.complete", chinese);
                default:
                    throw new InvalidOperationException("Begin M04 before describing it.");
            }
        }

        public static string[] Choices(M04XiaodouFarewell farewell, bool chinese)
        {
            if (farewell == null) throw new ArgumentNullException(nameof(farewell));
            if (farewell.Stage != M04FarewellStage.ChoosingTrueLine)
                return Array.Empty<string>();
            return new[]
            {
                Copy("m04.xiaodou_farewell.choice.real_line", chinese),
                Copy("m04.xiaodou_farewell.choice.well_recited", chinese),
            };
        }
    }
}
