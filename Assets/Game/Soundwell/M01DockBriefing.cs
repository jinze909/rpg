using System;

namespace Rpg.Soundwell
{
    public enum M01DockStage
    {
        NotStarted,
        AwaitingOpeningReply,
        OfferingCake,
        ReviewingRoutes,
        Complete
    }

    public enum M01DockReply
    {
        AskAboutOldDebt,
        TeaseTheUglyCup,
        AskForShipToRedSalt
    }

    public enum M01VoyageLead
    {
        HanQiaoOfficialDock,
        LuJunOldGuard,
        QiQueMerchantRoute
    }

    /// <summary>
    /// A lead, not a booked ship or a promised M02 outcome. M01 only learns
    /// what each contact would ask; the player has not secured passage yet.
    /// </summary>
    public sealed class M01VoyageLeadTerms
    {
        internal M01VoyageLeadTerms(M01VoyageLead lead, bool needsLivingRegistration,
            bool requiresPublicBrigadeFlag, bool hasSmallCapacity)
        {
            Lead = lead;
            NeedsLivingRegistration = needsLivingRegistration;
            RequiresPublicBrigadeFlag = requiresPublicBrigadeFlag;
            HasSmallCapacity = hasSmallCapacity;
        }

        public M01VoyageLead Lead { get; }
        // Either kind of stamped identity paper satisfies the official dock.
        public bool NeedsLivingRegistration { get; }
        public bool RequiresPublicBrigadeFlag { get; }
        public bool HasSmallCapacity { get; }

        public string Describe(bool chinese)
        {
            switch (Lead)
            {
                case M01VoyageLead.HanQiaoOfficialDock:
                    return chinese
                        ? "祁雀：“第一条，借韩峤的船坞。船大，有官凭。船坞只认港务署的印：你恢复了活人户籍，自然能借；想按‘失踪归还’办，也得等那份文书盖了印。”"
                        : "Qi Que: \"One: borrow Han Qiao's dock. Big ship, official papers. The dock only honors the harbor seal. A restored living registration will do, and so will a stamped missing-return petition.\"";
                case M01VoyageLead.LuJunOldGuard:
                    return chinese
                        ? "祁雀：“第二条，去海边滩涂找陆钧的旧部。他有护卫，矿营里还有线人。条件是船上得公开挂第三旅旧军旗，满海峡都看得见。”"
                        : "Qi Que: \"Two: Lu Jun's old guard, out on the tidal flats. He has escorts, and contacts inside the mine camp. His price: your ship flies the old Third Brigade flag where the whole strait can see it.\"";
                case M01VoyageLead.QiQueMerchantRoute:
                    return chinese
                        ? "祁雀：“第三条，走我的隐蔽商路，最不惹眼。可我的船小，一次只装得下十几个人。船工的薪水、修船的钱，照样得有人出。”"
                        : "Qi Que: \"Three: my quiet merchant route. Nobody looks twice at it, but it's a small ship, a dozen or so people a trip. And the crew's wages and the repairs still have to come from somewhere.\"";
                default:
                    throw new ArgumentOutOfRangeException(nameof(Lead), Lead, null);
            }
        }
    }

    /// <summary>
    /// The authored M01 dock conversation, independent of West Lane and M00.
    /// Previewing a lead never books a ship, changes a pension fact, or writes
    /// ORK/Makinom saves. Later port gameplay owns those consequences.
    /// </summary>
    public sealed class M01DockBriefing
    {
        public M01DockStage Stage { get; private set; }
        public M01DockReply? OpeningReply { get; private set; }
        public M01VoyageLead? InspectedLead { get; private set; }
        public bool Finished => Stage == M01DockStage.Complete;

        public void Begin()
        {
            Require(M01DockStage.NotStarted);
            Stage = M01DockStage.AwaitingOpeningReply;
        }

        public void Reply(M01DockReply reply)
        {
            Require(M01DockStage.AwaitingOpeningReply);
            if (!Enum.IsDefined(typeof(M01DockReply), reply))
                throw new ArgumentOutOfRangeException(nameof(reply), reply, null);
            OpeningReply = reply;
            Stage = M01DockStage.OfferingCake;
        }

        public void ContinueAfterCake()
        {
            Require(M01DockStage.OfferingCake);
            Stage = M01DockStage.ReviewingRoutes;
        }

        public M01VoyageLeadTerms Inspect(M01VoyageLead lead)
        {
            Require(M01DockStage.ReviewingRoutes);
            M01VoyageLeadTerms terms = TermsFor(lead);
            InspectedLead = lead;
            return terms;
        }

        public void EndConversation()
        {
            Require(M01DockStage.ReviewingRoutes);
            Stage = M01DockStage.Complete;
        }

        // Host transitions out of M01's warehouse briefing only after
        // EndConversation succeeds. When that callback fails, restore
        // ReviewingRoutes while keeping the player's inspected lead.
        public void EndConversation(Action recordWithHost)
        {
            if (recordWithHost == null)
                throw new ArgumentNullException(nameof(recordWithHost));
            M01DockStage before = Stage;
            EndConversation();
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

        public static M01VoyageLeadTerms TermsFor(M01VoyageLead lead)
        {
            switch (lead)
            {
                case M01VoyageLead.HanQiaoOfficialDock:
                    return new M01VoyageLeadTerms(lead, true, false, false);
                case M01VoyageLead.LuJunOldGuard:
                    return new M01VoyageLeadTerms(lead, false, true, false);
                case M01VoyageLead.QiQueMerchantRoute:
                    return new M01VoyageLeadTerms(lead, false, false, true);
                default:
                    throw new ArgumentOutOfRangeException(nameof(lead), lead, null);
            }
        }

        private void Require(M01DockStage expected)
        {
            if (Stage != expected)
                throw new InvalidOperationException(
                    "The M01 dock briefing is not at " + expected + ".");
        }
    }

    public sealed class M01DockBeat
    {
        internal M01DockBeat(M01DockStage stage, string text, string[] choices,
            bool canContinue, bool finished)
        {
            Stage = stage;
            Text = text;
            Choices = choices;
            CanContinue = canContinue;
            Finished = finished;
        }

        public M01DockStage Stage { get; }
        public string Text { get; }
        public string[] Choices { get; }
        public bool CanContinue { get; }
        public bool Finished { get; }
    }

    public static class M01DockBriefingDialogue
    {
        public static M01DockBeat Describe(M01DockBriefing briefing, bool chinese)
        {
            if (briefing == null)
                throw new ArgumentNullException(nameof(briefing));

            switch (briefing.Stage)
            {
                case M01DockStage.AwaitingOpeningReply:
                    return new M01DockBeat(briefing.Stage,
                        chinese
                            ? "夜里，码头南侧货栈。麻袋和木箱堆到梁下，一股桐油和咸鱼的味道。梁上一盏灯晃着，满屋的影子都在动。\n" +
                              "祁雀坐在木箱上，端着一只歪嘴的粗陶杯喝茶，把手像一只耳朵。她抬头看你一眼，没有站起来。\n" +
                              "祁雀：“你欠我的钱可没跟着阵亡。”"
                            : "Night, in the warehouse south of the docks. Sacks and crates are stacked to the beams; the air smells of tung oil and salt fish. A lamp swings overhead and every shadow moves.\n" +
                              "Qi Que sits on a crate, drinking tea from a crooked clay cup with a handle like an ear. She glances up at you and doesn't get up.\n" +
                              "Qi Que: \"Your debt didn't die with you.\"",
                        chinese
                            ? new[] { "十二年了，你还留着那笔烂账？", "你这杯子比以前那个还难看。", "沈砾还在赤盐矿，我需要一条船。" }
                            : new[] { "You still remember that old debt?", "That cup is uglier than the last one.", "Shen Li is at Red Salt. I need a ship." },
                        false, false);

                case M01DockStage.OfferingCake:
                    return new M01DockBeat(briefing.Stage,
                        chinese
                            ? "祁雀放下茶杯，没再开玩笑。你把沈砾留在赤盐的事讲完，她一句话也没插，只在你说到“拆散转运”的时候，手指在膝盖上敲了一下。\n" +
                              "她打开点心匣子，拈起一块桂花糕，先递给你。\n" +
                              "祁雀：“先尝块糕，刚买的。——出海的事，我算过了。”\n" +
                              "你认识她太久了：她说到钱，或者要撒谎，总会先递吃的。她越肯定说“我算过了”，越可能根本没算完。\n" +
                              "祁雀：“我愿意出力。不过丑话说前头：船底还欠着船坞一笔修船钱，船工们等着发薪水，我还在攒钱立一块自己的远航商号招牌。友谊归友谊，我的船不能白跑。”"
                            : "Qi Que sets down her cup and stops joking. She lets you tell the whole story of Shen Li left behind at Red Salt without a word, except that when you say \"split up and shipped off\", one finger taps her knee.\n" +
                              "She opens her pastry box, picks out an osmanthus cake and hands it to you first.\n" +
                              "Qi Que: \"Try the cake, it's fresh. As for the voyage, I've done the sums.\"\n" +
                              "You've known her too long. When it's about money, or she's about to lie, she feeds you first. The surer she sounds about the sums, the less likely she's finished them.\n" +
                              "Qi Que: \"I'm in. But fair warning: my hull still owes the shipyard for repairs, my crew want their wages, and I'm saving for a proper trading-house sign of my own. Friendship's friendship. My ship doesn't sail for free.\"",
                        Array.Empty<string>(), true, false);

                case M01DockStage.ReviewingRoutes:
                    string headline = chinese
                        ? "她跳下木箱，在桌上摊开海峡图，用茶杯压住一个角。\n" +
                          "祁雀：“眼下你想去赤盐，有三条路。哪条都还没谈下来，你挨个问。拒绝哪一条都有别的法子，只是代价要落在容量、隐蔽、钱和人情上。”"
                        : "She hops off the crate and spreads the strait chart on the table, pinning one corner with her cup.\n" +
                          "Qi Que: \"There are three ways to Red Salt right now. None of them is settled yet, so ask me about each. Turn any one down and there's another way, but you pay for it in room, secrecy, money or favors.\"";
                    string detail = briefing.InspectedLead.HasValue
                        ? "\n" + M01DockBriefing.TermsFor(briefing.InspectedLead.Value).Describe(chinese)
                        : string.Empty;
                    return new M01DockBeat(briefing.Stage, headline + detail,
                        chinese
                            ? new[] { "韩峤的船坞怎么说？", "陆钧的旧部呢？", "你自己的商路呢？" }
                            : new[] { "What about Han Qiao's dock?", "And Lu Jun's old guard?", "What about your own route?" },
                        true, false);

                case M01DockStage.Complete:
                    return new M01DockBeat(briefing.Stage, string.Empty,
                        Array.Empty<string>(), false, true);

                default:
                    throw new InvalidOperationException(
                        "Begin the M01 dock briefing before rendering it.");
            }
        }
    }
}
