using System.Collections.Generic;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// A live encounter that can report whether its battle is in progress.
    /// Implementers register while enabled so presentation code can ask
    /// "is any battle running?" without naming concrete encounter types.
    /// </summary>
    public interface IRpgBattleActivitySource
    {
        bool IsBattleInProgress { get; }
    }

    /// <summary>
    /// Registry of enabled battle sources. Read-only for presentation: it
    /// never owns battle state, it only asks each registered encounter.
    /// </summary>
    public static class RpgBattleActivity
    {
        private static readonly List<IRpgBattleActivitySource> Sources = new List<IRpgBattleActivitySource>();

        /// <summary>Read-only diagnostic: registered entries, including not-yet-pruned destroyed ones.</summary>
        public static int RegisteredCount => Sources.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            Sources.Clear();
        }

        public static void Register(IRpgBattleActivitySource source)
        {
            if (IsMissing(source) || Sources.Contains(source))
                return;
            Sources.Add(source);
        }

        public static void Unregister(IRpgBattleActivitySource source)
        {
            if (source == null)
                return;
            Sources.Remove(source);
        }

        public static bool IsRunning(IRpgBattleActivitySource source) =>
            !IsMissing(source) && source.IsBattleInProgress;

        public static IRpgBattleTurnSource CurrentTurnSource => FindPresentation(false);

        // An encounter can own effects and the curtain before its first ORK turn.
        public static bool HasResolvedActionPresenter => FindPresentation(true) != null;

        private static IRpgBattleTurnSource FindPresentation(bool requirePresenter)
        {
            IRpgBattleTurnSource fallback = null;
            for (int i = Sources.Count - 1; i >= 0; --i)
            {
                if (IsMissing(Sources[i]))
                {
                    Sources.RemoveAt(i);
                    continue;
                }
                if (!(Sources[i] is IRpgBattleTurnSource source)) continue;
                if (!requirePresenter && !source.IsBattleInProgress) continue;
                if (source.PresentsResolvedActions) return source;
                if (!requirePresenter && fallback == null) fallback = source;
            }
            return fallback;
        }

        public static bool AnyBattleInProgress()
        {
            for (int i = Sources.Count - 1; i >= 0; i--)
            {
                IRpgBattleActivitySource source = Sources[i];
                if (IsMissing(source))
                {
                    Sources.RemoveAt(i);
                    continue;
                }

                if (source.IsBattleInProgress)
                    return true;
            }

            return false;
        }

        private static bool IsMissing(IRpgBattleActivitySource source)
        {
            // A destroyed Unity object compares equal to null only through
            // UnityEngine.Object's overloaded operator, not via the interface.
            if (source is UnityEngine.Object unityObject)
                return unityObject == null;
            return source == null;
        }
    }
}
