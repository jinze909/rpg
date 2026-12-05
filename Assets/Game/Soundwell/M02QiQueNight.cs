using System;
using GamingIsLove.Makinom;

namespace Rpg.Soundwell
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
        public const string DebtKnownKey = "rpg.return.m02.qi-debt-known";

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
        public static string Describe(M02QiQueNight night, bool chinese)
        {
            if (night == null)
                throw new ArgumentNullException(nameof(night));

            switch (night.Stage)
            {
                case M02QiQueNightStage.AtWarehouse:
                    return chinese
                        ? "夜里，码头货栈。木箱一直码到房梁，空气里有股桐油味。\n祁雀正从点心匣里拈出一块桂花糕，要再递给你。"
                        : "Night at the dock warehouse. Crates are stacked to the rafters, and the air smells of tung oil.\nQi Que is about to offer another osmanthus cake; she is already lifting one from the box for you.";
                case M02QiQueNightStage.ConfrontingDebt:
                    return chinese
                        ? "你没接。你提起韩峤手里的船贷。\n祁雀（手停在半空）：“……韩峤那个嘴快的。是，船还押在他管的账下。”\n祁雀（叹了口气）：“我没告诉你，是怕你知道我连船契都没赎干净，嫌我拖后腿，去找别人。”"
                        : "You don't take it. You bring up the loan on Han Qiao's books.\nHer hand stops in midair.\nQi Que: \"...Han Qiao and his big mouth. Yes. My ship is still mortgaged, and he keeps the account.\"\nQi Que: \"I didn't tell you because if you knew I hadn't even cleared the deed, you'd think I'd drag you down and go find someone else.\"";
                case M02QiQueNightStage.OfferingCake:
                    if (night.DebtConfronted)
                        return chinese
                            ? "她把那块桂花糕放回匣子里，想了想，又拿出来，自己咬了一口。\n她把海图摊在木箱上，用两只丑杯子压住两角。\n祁雀：“我说过要帮你去赤盐，这话算数。”"
                            : "She puts the cake back in the box, thinks about it, takes it out again and bites it herself.\nShe spreads a sea chart over a crate and pins two corners with a pair of ugly cups.\nQi Que: \"I said I'd help you get to Red Salt. I meant it.\"";
                    return chinese
                        ? "祁雀把桂花糕塞进你手里，直接把海图摊在木箱上，用两只丑杯子压住两角。\n祁雀：“我说过要帮你去赤盐，这话算数。”"
                        : "Qi Que presses the cake into your hand and spreads a sea chart over a crate, pinning two corners with a pair of ugly cups.\nQi Que: \"I said I'd help you get to Red Salt. I meant it.\"";
                case M02QiQueNightStage.ReviewingChart:
                    return chinese
                        ? "她的指尖按在海图上赤盐那个点，没抬头。\n祁雀：“你去海边见见陆钧，或者去镇上转转。等你想好走哪条渠道，随时来码头找我。”"
                        : "Her fingertip rests on Red Salt on the chart; she doesn't look up.\nQi Que: \"Go see Lu Jun on the coast, or take a turn around town. Once you've made up your mind which way we go, come find me at the dock.\"";
                case M02QiQueNightStage.Finished:
                    return chinese
                        ? "你走到门口，回头看她。\n她正对着海图，手指在赤盐那个点上来回地划，嘴里念念有词，像是在算一笔怎么也算不平的账。"
                        : "At the door you look back.\nShe is bent over the chart, a finger tracing back and forth over Red Salt, muttering, like someone working a sum that will never balance.";
                default:
                    throw new InvalidOperationException("Begin the M02 night scene first.");
            }
        }
    }
}
