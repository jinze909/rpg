using System;
using GamingIsLove.Makinom;

namespace Rpg.Runtime
{
    public enum M03LuJunStage
    {
        NotStarted,
        VisitingVeterans,
        ChoosingOpening,
        RespondingToConfession,
        ReplyingToSecrecyRequest,
        ChoosingVoyage,
        Complete
    }

    public enum M03LuJunOpening
    {
        AskWhoCutBridge,
        FindMyName,
        NeedAShip
    }

    public enum M03LuConfession
    {
        NotAsked,
        EarlyQuestion,
        AskedWithEvidence
    }

    public enum M03SecrecyAnswer
    {
        NotTriggered,
        PromiseSecrecy,
        Undecided,
        RefuseSecrecy
    }

    public enum M03ConfessionResponse
    {
        YouShouldHaveToldThem,
        YouChoseForThem,
        RemainSilent
    }

    public enum M03VoyageChoice
    {
        LuJunEscort,
        QiQueMerchant,
        HanQiaoOfficial,
        MixedWithOfficial,
        MixedWithCivilian
    }

    /// <summary>
    /// Authored M03 Lu Jun camp encounter. The bridge confession only
    /// happens if the player chooses to ask. Silence or asking for a ship
    /// never implies a promise to hide something the player has not heard.
    /// The official dock requires an already stamped M02 registration.
    /// </summary>
    public sealed class M03LuJunEncounter
    {
        public M03LuJunEncounter(M02BridgeEvidence bridgeEvidence,
            bool officialRegistrationEffective)
        {
            const M02BridgeEvidence known = M02BridgeEvidence.CleanCableCut |
                M02BridgeEvidence.FerrymanLog | M02BridgeEvidence.ThirdBellSignal |
                M02BridgeEvidence.WarReportDraft;
            if ((bridgeEvidence & ~known) != M02BridgeEvidence.None)
                throw new ArgumentOutOfRangeException(nameof(bridgeEvidence));
            BridgeEvidence = bridgeEvidence;
            OfficialRegistrationEffective = officialRegistrationEffective;
        }

        public M02BridgeEvidence BridgeEvidence { get; }
        public bool OfficialRegistrationEffective { get; }
        public M03LuJunStage Stage { get; private set; }
        public M03LuJunOpening? Opening { get; private set; }
        public M03LuConfession Confession { get; private set; } = M03LuConfession.NotAsked;
        public M03ConfessionResponse? Reaction { get; private set; }
        public M03SecrecyAnswer Secrecy { get; private set; } = M03SecrecyAnswer.NotTriggered;
        public M03VoyageChoice? Voyage { get; private set; }

        public void Begin()
        {
            Require(M03LuJunStage.NotStarted);
            Stage = M03LuJunStage.VisitingVeterans;
        }

        public void ObserveRollCall()
        {
            Require(M03LuJunStage.VisitingVeterans);
            Stage = M03LuJunStage.ChoosingOpening;
        }

        public void Ask(M03LuJunOpening opening)
        {
            Require(M03LuJunStage.ChoosingOpening);
            if (!Enum.IsDefined(typeof(M03LuJunOpening), opening))
                throw new ArgumentOutOfRangeException(nameof(opening));
            Opening = opening;
            if (opening == M03LuJunOpening.AskWhoCutBridge)
            {
                Confession = BridgeEvidence == M02BridgeEvidence.None
                    ? M03LuConfession.EarlyQuestion
                    : M03LuConfession.AskedWithEvidence;
                Stage = M03LuJunStage.RespondingToConfession;
            }
            else
            {
                // No confession, no secrecy request, no forced revelation.
                Stage = M03LuJunStage.ChoosingVoyage;
            }
        }

        public void Respond(M03ConfessionResponse response)
        {
            Require(M03LuJunStage.RespondingToConfession);
            if (!Enum.IsDefined(typeof(M03ConfessionResponse), response))
                throw new ArgumentOutOfRangeException(nameof(response));
            Reaction = response;
            Stage = M03LuJunStage.ReplyingToSecrecyRequest;
        }

        public void AnswerSecrecy(M03SecrecyAnswer answer)
        {
            Require(M03LuJunStage.ReplyingToSecrecyRequest);
            if (answer != M03SecrecyAnswer.PromiseSecrecy &&
                answer != M03SecrecyAnswer.Undecided &&
                answer != M03SecrecyAnswer.RefuseSecrecy)
                throw new ArgumentOutOfRangeException(nameof(answer));
            Secrecy = answer;
            Stage = M03LuJunStage.ChoosingVoyage;
        }

        public bool CanChoose(M03VoyageChoice choice)
        {
            if (!Enum.IsDefined(typeof(M03VoyageChoice), choice))
                return false;
            if (choice == M03VoyageChoice.HanQiaoOfficial ||
                choice == M03VoyageChoice.MixedWithOfficial)
                return OfficialRegistrationEffective;
            return true;
        }

        public void ChooseVoyage(M03VoyageChoice choice)
        {
            Require(M03LuJunStage.ChoosingVoyage);
            if (!CanChoose(choice))
                throw new InvalidOperationException(
                    "An unstamped registration cannot grant access to the official dock.");
            Voyage = choice;
            Stage = M03LuJunStage.Complete;
        }

        // Publish the completed route through Makinom before treating the
        // choice as final. On an interrupted host write keep the same spoken
        // confession/secrecy answer and return to the actual route choice.
        public void ChooseVoyage(
            M03VoyageChoice choice, Action<M03LuJunEncounter> recordWithHost)
        {
            if (recordWithHost == null)
                throw new ArgumentNullException(nameof(recordWithHost));
            ChooseVoyage(choice);
            try
            {
                recordWithHost(this);
            }
            catch
            {
                Voyage = null;
                Stage = M03LuJunStage.ChoosingVoyage;
                throw;
            }
        }

        public string VoyagePathValue
        {
            get
            {
                if (!Voyage.HasValue)
                    return null;
                switch (Voyage.Value)
                {
                    case M03VoyageChoice.LuJunEscort: return "陆钧护航";
                    case M03VoyageChoice.QiQueMerchant: return "祁雀商路";
                    case M03VoyageChoice.HanQiaoOfficial: return "韩峤船坞";
                    case M03VoyageChoice.MixedWithOfficial:
                    case M03VoyageChoice.MixedWithCivilian: return "混合";
                    default: throw new InvalidOperationException("Unknown voyage choice.");
                }
            }
        }

        private void Require(M03LuJunStage expected)
        {
            if (Stage != expected)
                throw new InvalidOperationException("M03 Lu Jun encounter is not at " + expected + ".");
        }
    }

    /// <summary>
    /// The scene host records facts only once all M03 choices are settled.
    /// Missing Makinom does not claim a successful delivery. ORK owns saves.
    /// </summary>
    public static class M03LuJunFacts
    {
        public const string ConfessionKey = "rpg.story.m03.lu-confession";
        public const string SecrecyKey = "rpg.story.m03.lu-secrecy-promise";
        public const string VoyageKey = "rpg.story.m03.voyage-path";

        internal static bool TryResetForNewVisit()
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return false;
            return TryResetForNewVisit((key, value) => variables.Set(key, value));
        }

        // The route goes first, so an interrupted reset can never leave a
        // readable route with a cleared confession/secrecy pair or the reverse.
        public static bool TryResetForNewVisit(Action<string, int> setInt)
        {
            if (setInt == null)
                return false;
            setInt(VoyageKey, 0);
            setInt(ConfessionKey, 0);
            setInt(SecrecyKey, 0);
            return true;
        }

        public static bool TryRecord(M03LuJunEncounter encounter)
        {
            ValidateCompleted(encounter);
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return false;
            return TryRecord(encounter, (key, value) => variables.Set(key, value));
        }

        public static bool TryRecord(M03LuJunEncounter encounter, Action<string, int> setInt)
        {
            ValidateCompleted(encounter);
            if (setInt == null)
                return false;

            // Invalidate any previously saved route before writing this visit's
            // answers. The route is committed last, after the dependent facts,
            // so an interrupted write cannot reactivate a previous voyage.
            setInt(VoyageKey, 0);
            setInt(ConfessionKey, (int)encounter.Confession + 1);
            setInt(SecrecyKey, (int)encounter.Secrecy + 1);
            setInt(VoyageKey, (int)encounter.Voyage.Value + 1);
            return true;
        }

        public static bool TryRead(out M03LuConfession confession,
            out M03SecrecyAnswer secrecy, out M03VoyageChoice? voyage)
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            return TryRead(variables == null ? null : (Func<string, int>)(key =>
                variables.GetInt(key)), out confession, out secrecy, out voyage);
        }

        public static bool TryRead(Func<string, int> getInt,
            out M03LuConfession confession, out M03SecrecyAnswer secrecy,
            out M03VoyageChoice? voyage)
        {
            confession = M03LuConfession.NotAsked;
            secrecy = M03SecrecyAnswer.NotTriggered;
            voyage = null;
            if (getInt == null)
                return false;

            int v = getInt(VoyageKey) - 1;
            if (!Enum.IsDefined(typeof(M03VoyageChoice), v))
                return true;

            // Only a fully committed route makes confession and secrecy facts
            // visible; interrupted writes must not expose a partial dialogue.
            int c = getInt(ConfessionKey) - 1;
            int s = getInt(SecrecyKey) - 1;
            if (!Enum.IsDefined(typeof(M03LuConfession), c) ||
                !Enum.IsDefined(typeof(M03SecrecyAnswer), s))
                return true;
            // A player who never heard the confession cannot have answered
            // its secrecy request. Conversely, every heard confession
            // requires an explicit answer before a voyage can be chosen.
            if ((c == (int)M03LuConfession.NotAsked) !=
                (s == (int)M03SecrecyAnswer.NotTriggered))
                return true;

            confession = (M03LuConfession)c;
            secrecy = (M03SecrecyAnswer)s;
            voyage = (M03VoyageChoice)v;
            return true;
        }

        private static void ValidateCompleted(M03LuJunEncounter encounter)
        {
            if (encounter == null)
                throw new ArgumentNullException(nameof(encounter));
            if (encounter.Stage != M03LuJunStage.Complete ||
                !encounter.Voyage.HasValue)
                throw new InvalidOperationException("Incomplete M03 choices cannot be saved.");
        }
    }

    public static class M03LuJunCopy
    {
        // M9: copy lives in tools/localization/strings/m03_lu_jun.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        // M03's three unanswered names are three actual playable beats,
        // not a one-line summary that lets the player skip the silence.
        // No ORK/Makinom fact is awarded during the roll call.
        // Optional M03 camp contact from the scene script. This is a clue,
        // not proof that a vessel, berth or official registration exists.
        public static string MineInformantReport(bool chinese)
        {
            return Copy("m03.lu_jun.mine_informant", chinese);
        }

        public static string RollCallMoment(int beat, bool chinese)
        {
            switch (beat)
            {
                case 0:
                    return Copy("m03.lu_jun.roll_call.0", chinese);
                case 1:
                    return Copy("m03.lu_jun.roll_call.1", chinese);
                case 2:
                    return Copy("m03.lu_jun.roll_call.2", chinese);
                case 3:
                    return Copy("m03.lu_jun.roll_call.3", chinese);
                default:
                    throw new ArgumentOutOfRangeException(nameof(beat));
            }
        }

        /// <summary>
        /// What the player found at the M02 crossing comes back as the
        /// question forms (FUN-001): one line for the strongest clue, the
        /// ferryman's log first, as in the scene script. Nothing found, no line.
        /// </summary>
        public static string EvidenceInHand(M02BridgeEvidence evidence, bool chinese)
        {
            string key = (evidence & M02BridgeEvidence.FerrymanLog) != 0 ? "m03.lu_jun.evidence.ferryman_log"
                : (evidence & M02BridgeEvidence.CleanCableCut) != 0 ? "m03.lu_jun.evidence.clean_cut"
                : (evidence & M02BridgeEvidence.ThirdBellSignal) != 0 ? "m03.lu_jun.evidence.third_bell"
                : (evidence & M02BridgeEvidence.WarReportDraft) != 0 ? "m03.lu_jun.evidence.war_report"
                : null;
            return key == null ? string.Empty : "\n" + Copy(key, chinese);
        }

        public static string Narration(M03LuJunEncounter e, bool chinese)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));
            switch (e.Stage)
            {
                case M03LuJunStage.VisitingVeterans:
                    return RollCallMoment(0, chinese);
                case M03LuJunStage.ChoosingOpening:
                    return Copy("m03.lu_jun.opening", chinese) + EvidenceInHand(e.BridgeEvidence, chinese);
                case M03LuJunStage.RespondingToConfession:
                    return Copy("m03.lu_jun.confession", chinese);
                case M03LuJunStage.ReplyingToSecrecyRequest:
                    // React to the player's actual accusation before requesting secrecy.
                    string reaction;
                    switch (e.Reaction)
                    {
                        case M03ConfessionResponse.YouShouldHaveToldThem:
                            reaction = Copy("m03.lu_jun.reaction.should_have_told", chinese);
                            break;
                        case M03ConfessionResponse.YouChoseForThem:
                            reaction = Copy("m03.lu_jun.reaction.chose_for_them", chinese);
                            break;
                        case M03ConfessionResponse.RemainSilent:
                            reaction = Copy("m03.lu_jun.reaction.silent", chinese);
                            break;
                        default:
                            throw new InvalidOperationException("The confession needs a response before secrecy.");
                    }
                    return reaction + Copy("m03.lu_jun.secrecy_request", chinese);
                case M03LuJunStage.ChoosingVoyage:
                    // The two non-bridge openings are distinct authored
                    // conversations, not a generic "didn't ask" placeholder.
                    // Neither discloses the bridge order nor triggers secrecy.
                    string preface;
                    if (e.Confession != M03LuConfession.NotAsked)
                    {
                        // The farewell belongs to the player's explicit secrecy answer.
                        switch (e.Secrecy)
                        {
                            case M03SecrecyAnswer.PromiseSecrecy:
                                preface = Copy("m03.lu_jun.farewell.promise", chinese);
                                break;
                            case M03SecrecyAnswer.Undecided:
                                preface = Copy("m03.lu_jun.farewell.undecided", chinese);
                                break;
                            case M03SecrecyAnswer.RefuseSecrecy:
                                preface = Copy("m03.lu_jun.farewell.refuse", chinese);
                                break;
                            default:
                                throw new InvalidOperationException("A heard confession needs an explicit secrecy answer.");
                        }
                    }
                    else if (e.Opening == M03LuJunOpening.FindMyName)
                        preface = Copy("m03.lu_jun.preface.find_my_name", chinese);
                    else if (e.Opening == M03LuJunOpening.NeedAShip)
                        preface = Copy("m03.lu_jun.preface.need_a_ship", chinese);
                    else
                        preface = Copy("m03.lu_jun.preface.no_past", chinese);
                    return preface + Copy("m03.lu_jun.flag_offer", chinese);
                case M03LuJunStage.Complete:
                    string parting;
                    if (e.Voyage == M03VoyageChoice.LuJunEscort)
                        parting = Copy("m03.lu_jun.parting.escort", chinese);
                    else if (e.Voyage == M03VoyageChoice.QiQueMerchant)
                        parting = Copy("m03.lu_jun.parting.qi_que", chinese);
                    else
                        parting = Copy("m03.lu_jun.parting.other", chinese);
                    return parting + Copy("m03.lu_jun.walk_back", chinese);
                default:
                    throw new InvalidOperationException("Begin M03 before rendering.");
            }
        }

        public static string[] Choices(M03LuJunEncounter e, bool chinese)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));
            switch (e.Stage)
            {
                case M03LuJunStage.ChoosingOpening:
                    return new[]
                        {
                            Copy("m03.lu_jun.choice.opening.0", chinese),
                            Copy("m03.lu_jun.choice.opening.1", chinese),
                            Copy("m03.lu_jun.choice.opening.2", chinese),
                        };
                case M03LuJunStage.RespondingToConfession:
                    return new[]
                        {
                            Copy("m03.lu_jun.choice.confession.0", chinese),
                            Copy("m03.lu_jun.choice.confession.1", chinese),
                            Copy("m03.lu_jun.choice.confession.2", chinese),
                        };
                case M03LuJunStage.ReplyingToSecrecyRequest:
                    return new[]
                        {
                            Copy("m03.lu_jun.choice.secrecy.0", chinese),
                            Copy("m03.lu_jun.choice.secrecy.1", chinese),
                            Copy("m03.lu_jun.choice.secrecy.2", chinese),
                        };
                case M03LuJunStage.ChoosingVoyage:
                    return new[]
                        {
                            Copy("m03.lu_jun.choice.voyage.0", chinese),
                            Copy("m03.lu_jun.choice.voyage.1", chinese),
                            Copy("m03.lu_jun.choice.voyage.2", chinese),
                            Copy("m03.lu_jun.choice.voyage.3", chinese),
                            Copy("m03.lu_jun.choice.voyage.4", chinese),
                        };
                default:
                    return Array.Empty<string>();
            }
        }
    }
}
