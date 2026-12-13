using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    public enum M02QiQueNightStage
    {
        NotStarted,
        AtWarehouse,
        ConfrontingDebt,
        OfferingCake,
        ReviewingChart,
        Finished
    }

    /// <summary>
    /// Night-time M02 reunion with Qi Que. The debt is never learned here
    /// retroactively: only M02 harbor's prior discovery makes confrontation
    /// possible. Listening to her offer is not voyage_path commitment.
    /// </summary>
    public sealed class M02QiQueNight
    {
        public M02QiQueNight(bool debtAlreadyKnown)
        {
            DebtAlreadyKnown = debtAlreadyKnown;
        }

        public bool DebtAlreadyKnown { get; }
        public M02QiQueNightStage Stage { get; private set; }
        public bool DebtConfronted { get; private set; }
        public bool ChartStudied { get; private set; }

        public void Begin()
        {
            Require(M02QiQueNightStage.NotStarted);
            Stage = M02QiQueNightStage.AtWarehouse;
        }

        public void Greet()
        {
            Require(M02QiQueNightStage.AtWarehouse);
            Stage = DebtAlreadyKnown ? M02QiQueNightStage.ConfrontingDebt :
                M02QiQueNightStage.OfferingCake;
        }

        public void DiscussDebt()
        {
            Require(M02QiQueNightStage.ConfrontingDebt);
            if (!DebtAlreadyKnown)
                throw new InvalidOperationException("A debt cannot be confronted before discovery.");
            DebtConfronted = true;
            Stage = M02QiQueNightStage.OfferingCake;
        }

        public void AcceptCake()
        {
            Require(M02QiQueNightStage.OfferingCake);
            Stage = M02QiQueNightStage.ReviewingChart;
            ChartStudied = true;
        }

        public void Leave()
        {
            Require(M02QiQueNightStage.ReviewingChart);
            Stage = M02QiQueNightStage.Finished;
        }

        // Host transitions away from the warehouse only after Leave succeeds.
        // When that callback fails, restore ReviewingChart while keeping the
        // player's debt-confrontation and chart state so retry stays safe.
        public void Leave(Action recordWithHost)
        {
            if (recordWithHost == null)
                throw new ArgumentNullException(nameof(recordWithHost));
            M02QiQueNightStage before = Stage;
            Leave();
            try
            {
                recordWithHost();
            }
            catch
            {
                Stage = before;
                throw;
            }
        }

        private void Require(M02QiQueNightStage expected)
        {
            if (Stage != expected)
                throw new InvalidOperationException(
                    "Qi Que's night conversation is not at " + expected + ".");
        }
    }

    /// <summary>
    /// M02 discovery flag read by the night scene; Makinom owns story facts.
    /// The office host calls TryRecordDiscovered only on the explicit
    /// player question about Qi Que's collateral.
    /// </summary>
    public static class M02QiQueDebtFacts
    {
        public const string DebtKnownKey = "rpg.story.m02.qi-debt-known";

        public static bool TryRecordDiscovered()
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return false;
            return TryRecordDiscovered(
                key => variables.GetInt(key),
                (key, value) => variables.Set(key, value));
        }

        public static bool TryRecordDiscovered(
            Func<string, int> getInt, Action<string, int> setInt)
        {
            if (getInt == null || setInt == null ||
                M06RescuePlanFacts.HasOrphanedDownstreamFacts(getInt))
                return false;
            setInt(DebtKnownKey, 1);
            return true;
        }

        public static bool TryRead(out bool debtKnown)
        {
            debtKnown = false;
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return false;
            return TryRead(key => variables.GetInt(key), out debtKnown);
        }

        public static bool TryRead(Func<string, int> getInt, out bool debtKnown)
        {
            debtKnown = false;
            if (getInt == null)
                return false;
            debtKnown = getInt(DebtKnownKey) == 1;
            return true;
        }
    }

    public static class M02QiQueNightDialogue
    {
        // M9: copy lives in tools/localization/strings/m02_qi_que_night.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        public static string Describe(M02QiQueNight night, bool chinese)
        {
            if (night == null)
                throw new ArgumentNullException(nameof(night));

            switch (night.Stage)
            {
                case M02QiQueNightStage.AtWarehouse:
                    return Copy("m02.qi_que_night.at_warehouse", chinese);
                case M02QiQueNightStage.ConfrontingDebt:
                    return Copy("m02.qi_que_night.confronting_debt", chinese);
                case M02QiQueNightStage.OfferingCake:
                    if (night.DebtConfronted)
                        return Copy("m02.qi_que_night.offering_cake.after_debt", chinese);
                    return Copy("m02.qi_que_night.offering_cake", chinese);
                case M02QiQueNightStage.ReviewingChart:
                    return Copy("m02.qi_que_night.reviewing_chart", chinese);
                case M02QiQueNightStage.Finished:
                    return Copy("m02.qi_que_night.finished", chinese);
                default:
                    throw new InvalidOperationException("Begin the M02 night scene first.");
            }
        }
    }
}
