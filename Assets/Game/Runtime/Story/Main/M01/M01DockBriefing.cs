using System;

namespace Rpg.Runtime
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
                    return M01DockBriefingDialogue.Copy("m01.dock.lead.official_dock", chinese);
                case M01VoyageLead.LuJunOldGuard:
                    return M01DockBriefingDialogue.Copy("m01.dock.lead.old_guard", chinese);
                case M01VoyageLead.QiQueMerchantRoute:
                    return M01DockBriefingDialogue.Copy("m01.dock.lead.merchant_route", chinese);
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
        // M9: copy lives in tools/localization/strings/m01_dock_briefing.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        internal static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        public static M01DockBeat Describe(M01DockBriefing briefing, bool chinese)
        {
            if (briefing == null)
                throw new ArgumentNullException(nameof(briefing));

            switch (briefing.Stage)
            {
                case M01DockStage.AwaitingOpeningReply:
                    return new M01DockBeat(briefing.Stage,
                        Copy("m01.dock.opening", chinese),
                        new[]
                        {
                            Copy("m01.dock.opening.reply.old_debt", chinese),
                            Copy("m01.dock.opening.reply.ugly_cup", chinese),
                            Copy("m01.dock.opening.reply.need_ship", chinese),
                        },
                        false, false);

                case M01DockStage.OfferingCake:
                    return new M01DockBeat(briefing.Stage,
                        Copy("m01.dock.cake", chinese),
                        Array.Empty<string>(), true, false);

                case M01DockStage.ReviewingRoutes:
                    string headline = Copy("m01.dock.routes.headline", chinese);
                    string detail = briefing.InspectedLead.HasValue
                        ? "\n" + M01DockBriefing.TermsFor(briefing.InspectedLead.Value).Describe(chinese)
                        : string.Empty;
                    return new M01DockBeat(briefing.Stage, headline + detail,
                        new[]
                        {
                            Copy("m01.dock.routes.ask.official_dock", chinese),
                            Copy("m01.dock.routes.ask.old_guard", chinese),
                            Copy("m01.dock.routes.ask.merchant_route", chinese),
                        },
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
