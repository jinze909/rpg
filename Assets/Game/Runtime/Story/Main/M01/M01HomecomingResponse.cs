using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    public enum M01PensionChoice
    {
        RegisterLivingIdentity = 0,
        KeepIdentityUnregistered = 1,
        RequestMissingReturnReview = 2,
        LeaveWithoutDecision = 3
    }

    /// <summary>
    /// The first M01 homecoming consequences from the v1.2 scene script.
    /// M00 remains the identity-fact writer. Makinom owns the M01 decision,
    /// from which later chapters can distinguish a review request from leaving.
    /// </summary>
    public static class M01HomecomingResponse
    {
        public const string PensionChoiceKey = "rpg.story.m01.pension-choice";

        internal static bool TryRecordPensionChoice(M01PensionChoice choice)
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return false;

            return TryRecordPensionChoice(choice,
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value));
        }

        public static bool TryRecordPensionChoice(M01PensionChoice choice,
            Func<string, int> getInt, Action<string, int> setInt)
        {
            if (!Enum.IsDefined(typeof(M01PensionChoice), choice) ||
                getInt == null || setInt == null ||
                M06RescuePlanFacts.HasOrphanedDownstreamFacts(getInt))
                return false;

            // Stored values 1-4 represent the four decisions; 0 means no choice was recorded.
            setInt(PensionChoiceKey, (int)choice + 1);
            return true;
        }
        public static bool AnsweredAtMemorial(M00RollCallOutcome outcome)
        {
            switch (outcome)
            {
                case M00RollCallOutcome.AnsweredFirst:
                case M00RollCallOutcome.AnsweredSecond:
                case M00RollCallOutcome.AnsweredThird:
                    return true;

                case M00RollCallOutcome.Pending:
                case M00RollCallOutcome.Silent:
                case M00RollCallOutcome.LeftCrowd:
                    return false;

                default:
                    throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null);
            }
        }

        /// <summary>
        /// Answering the roll call takes precedence over helping Xiaodou with
        /// her stage line. Prompting alone never fabricates a public answer.
        /// Pending/missing identity follows the authored silent default.
        /// </summary>
        public static string XiaodouGreeting(
            M00RollCallOutcome identity, bool xiaodouPrompted, bool chinese)
        {
            if (AnsweredAtMemorial(identity))
                return Greeting("m01.xiaodou_greeting.answered", chinese);

            if (xiaodouPrompted)
                return Greeting("m01.xiaodou_greeting.prompted", chinese);

            return Greeting("m01.xiaodou_greeting.unknown", chinese);
        }

        // M9: copy lives in tools/localization/strings/m01_xiaodou_greeting.json and the
        // saved "Rpg UI" tables. Callers pass the language, so tests read either one.
        private static string Greeting(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        /// <summary>
        /// Asking about missing-return registration in M01 is not approval.
        /// Only M02 can change the historical path after formal adjudication.
        /// </summary>
        public static string PensionPathFor(M01PensionChoice choice)
        {
            switch (choice)
            {
                case M01PensionChoice.RegisterLivingIdentity:
                    return "公开";
                case M01PensionChoice.KeepIdentityUnregistered:
                    return "隐瞒";
                case M01PensionChoice.RequestMissingReturnReview:
                case M01PensionChoice.LeaveWithoutDecision:
                    return "未处理";
                default:
                    throw new ArgumentOutOfRangeException(nameof(choice), choice, null);
            }
        }

        public static bool ConcealmentHasPublicWitnesses(
            M00RollCallOutcome identity, M01PensionChoice choice)
        {
            // A later decision to hide the registry entry cannot erase
            // witnesses to an earlier public memorial response.
            PensionPathFor(choice);
            return choice == M01PensionChoice.KeepIdentityUnregistered &&
                AnsweredAtMemorial(identity);
        }
    }
}
