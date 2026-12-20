using System;

namespace Rpg.Runtime
{
    /// <summary>
    /// SCENE_SCRIPT_M08 一·起名: what you said when Xiaoqi asked, at the
    /// courtyard supper, whether he could have a name too. He does not
    /// choose one tonight (`survivor_xiaoqi` stays unnamed); only your
    /// answer is kept.
    /// </summary>
    public enum M08XiaoqiNameAdvice
    {
        None = 0,
        OfferedSomeNames = 1,
        NoRush = 2
    }

    /// <summary>
    /// The M08 courtyard supper (SCENE_SCRIPT_M08 一·小院饭桌) has been had
    /// on this voyage, and what you told Xiaoqi about a name. Written once.
    /// </summary>
    public static class M08CourtyardDinnerFacts
    {
        public const string NameAdviceKey = "rpg.story.m08.xiaoqi-name-advice";

        public static bool IsPending(Func<string, int> getInt) =>
            getInt != null && getInt(NameAdviceKey) == 0;

        public static bool TryRead(Func<string, int> getInt, out M08XiaoqiNameAdvice advice)
        {
            advice = M08XiaoqiNameAdvice.None;
            if (getInt == null)
                return false;
            int raw = getInt(NameAdviceKey);
            if (!Enum.IsDefined(typeof(M08XiaoqiNameAdvice), raw))
                return false;
            advice = (M08XiaoqiNameAdvice)raw;
            return true;
        }

        public static bool TryRecord(
            M08XiaoqiNameAdvice advice, Func<string, int> getInt, Action<string, int> setInt)
        {
            if (getInt == null || setInt == null || advice == M08XiaoqiNameAdvice.None ||
                !Enum.IsDefined(typeof(M08XiaoqiNameAdvice), advice))
                return false;
            int existing = getInt(NameAdviceKey);
            if (existing == (int)advice)
                return true;
            if (existing != 0)
                return false;
            setInt(NameAdviceKey, (int)advice);
            return getInt(NameAdviceKey) == (int)advice;
        }

        public static bool TryResetForNewVoyage(Action<string, int> setInt)
        {
            if (setInt == null)
                return false;
            setInt(NameAdviceKey, 0);
            return true;
        }
    }
}
