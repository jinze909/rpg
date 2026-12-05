using System;
using GamingIsLove.Makinom;

namespace Rpg.Soundwell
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
        public const string ConfessionKey = "rpg.return.m03.lu-confession";
        public const string SecrecyKey = "rpg.return.m03.lu-secrecy-promise";
        public const string VoyageKey = "rpg.return.m03.voyage-path";

        internal static bool TryResetForNewVisit()
        {
            var variables = Maki.Initialized ? Maki.Game?.Variables : null;
            if (variables == null)
                return false;

            variables.Set(ConfessionKey, 0);
            variables.Set(SecrecyKey, 0);
            variables.Set(VoyageKey, 0);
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
        // M03's three unanswered names are three actual playable beats,
        // not a one-line summary that lets the player skip the silence.
        // No ORK/Makinom fact is awarded during the roll call.
        // Optional M03 camp contact from the scene script. This is a clue,
        // not proof that a vessel, berth or official registration exists.
        public static string MineInformantReport(bool chinese)
        {
            return chinese
                ? "营地边上一顶破帐篷里，矿区线人摊开一张手画的潮道图，用炭条标出几处暗礁，和一处退潮才露出的石滩。\n" +
                  "线人：“从这儿上岸，民船也走得通。退潮那一个时辰，石滩上没人守。”\n" +
                  "你把图抄了一份，又把他说的换班时辰记在背面。\n" +
                  "线人：“图归图，船归船。船、铺位、登记，你还得到码头上一样样落实。”"
                : "In a ragged tent at the edge of camp, the mine informant spreads a hand-drawn tide chart. Charcoal marks the reefs, and a stony beach that only shows at low tide.\n" +
                  "Informant: \"Land there and even a civilian boat gets through. For that hour of low water, nobody guards the stones.\"\n" +
                  "You copy the chart and write the guard-change times he gives you on the back.\n" +
                  "Informant: \"A chart's a chart, not a ship. The boat, the berths, the papers, you sort those out at the dock.\"";
        }

        public static string RollCallMoment(int beat, bool chinese)
        {
            switch (beat)
            {
                case 0:
                    return chinese
                        ? "傍晚，滩涂。不到两百个旧兵列着队，穿的是渔夫的短褂、脚夫的坎肩，袖口都缝着同一条洗白的蓝布。\n" +
                          "木桌边，陆钧替缺腿的老兵付医费。他没看欠条，一边数钱，一边念出老兵全家的名字：老伴、两个儿子、刚会走路的孙女。\n" +
                          "一个身上带着刨花味的旧兵把钱袋放在木箱上，低声说：“给弟兄们的。军服……我不穿了。”\n" +
                          "陆钧：“路上慢点。”"
                        : "Dusk on the tidal flats. Under two hundred old soldiers stand in rank in fishermen's and porters' clothes, a faded strip of blue at every cuff.\n" +
                          "Lu Jun pays a one-legged veteran's doctor's bill without reading the IOU, naming the man's family as he counts: wife, two sons, a granddaughter just walking.\n" +
                          "A veteran smelling of wood shavings leaves a purse on a crate. \"For the brothers. I won't wear the uniform again.\"\n" +
                          "Lu Jun: \"Mind how you go.\"";
                case 1:
                    return chinese
                        ? "天色暗下来。陆钧回到队前，翻开一本书脊缠着布条的旧册子。他没有低头看。他记得。\n" +
                          "陆钧：“第三旅，一营。赵得福。”\n" +
                          "有人：“在。”\n" +
                          "陆钧：“钱满仓。”\n" +
                          "没有人答。他停了一拍。"
                        : "Night comes down. Back at the front of the ranks, Lu Jun opens an old roll, its spine bound in cloth. He doesn't look down. He remembers.\n" +
                          "Lu Jun: \"Third Brigade, First Battalion. Zhao Defu.\"\n" +
                          "A voice: \"Here.\"\n" +
                          "Lu Jun: \"Qian Mancang.\"\n" +
                          "No one answers. He waits a beat.";
                case 2:
                    return chinese
                        ? "陆钧：“钱满仓。”\n" +
                          "还是没有人答。远处，海浪翻了一下。"
                        : "Lu Jun: \"Qian Mancang.\"\n" +
                          "Still no answer. Far out, a wave turns over.";
                case 3:
                    return chinese
                        ? "陆钧：“钱满仓。”\n" +
                          "三遍。没有人答。他在册子上轻轻点了一下，没有划，接着念下一个。\n" +
                          "你旁边的老兵压低了声音。\n" +
                          "老兵：“每晚三十个，不论生死。念完一整本要三十七个晚上。他念了好几遍了。”"
                        : "Lu Jun: \"Qian Mancang.\"\n" +
                          "Three times. No answer. He touches the page lightly, doesn't strike the name, and reads the next.\n" +
                          "The veteran beside you lowers his voice.\n" +
                          "Veteran: \"He reads thirty names a night, living or dead. The whole book takes thirty-seven nights. He's been through it more than once.\"";
                default:
                    throw new ArgumentOutOfRangeException(nameof(beat));
            }
        }

        public static string Narration(M03LuJunEncounter e, bool chinese)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));
            switch (e.Stage)
            {
                case M03LuJunStage.VisitingVeterans:
                    return RollCallMoment(0, chinese);
                case M03LuJunStage.ChoosingOpening:
                    return chinese
                        ? "点名结束，队散了。有人去收网，有人去生火。陆钧把册子合上，用布条重新缠好，朝你走来。\n" +
                          "陆钧：“你来得比我预想的早。”"
                        : "The roll call ends and the ranks break up, some to bring in the nets, some to light the fires. Lu Jun closes the book, winds the cloth back around it, and walks over to you.\n" +
                          "Lu Jun: \"You came sooner than I expected.\"";
                case M03LuJunStage.RespondingToConfession:
                    return chinese
                        ? "陆钧：“你问。”\n" +
                          "你：“桥是谁断的？”\n" +
                          "陆钧：“总帅令。三更。工兵队。”\n" +
                          "他没有躲开你的眼睛。\n" +
                          "陆钧：“那天晚上我接到命令，第三旅不撤。三更断桥，不能告诉任何人。我是旅正，我接了。”\n" +
                          "陆钧：“桥这头一万四千，桥那头一千一百。我说了，防线天亮前就会散在黑里，一千一百人死在黑里。我没说，天亮以后，还有人排队投降。”\n" +
                          "陆钧：“我用他们的不知道，换了他们的命。”\n" +
                          "海风把他袖口的蓝布吹了起来。\n" +
                          "陆钧：“这个选择，我十二年没睡好。”"
                        : "Lu Jun: \"Ask.\"\n" +
                          "You: \"Who cut the bridge?\"\n" +
                          "Lu Jun: \"The marshal's order. Third watch. The engineers.\"\n" +
                          "He doesn't look away.\n" +
                          "Lu Jun: \"That night my orders came. The Third Brigade was to hold its ground. The bridge would go at the third watch, and no one could be told. I commanded the brigade. I obeyed.\"\n" +
                          "Lu Jun: \"Fourteen thousand on this side, eleven hundred on the other. If I'd told them, the line would have broken in the dark before dawn, and eleven hundred would have died in it. I kept quiet, and come dawn there were still men alive to line up and surrender.\"\n" +
                          "Lu Jun: \"I traded their ignorance for their lives.\"\n" +
                          "The sea wind lifts the blue cloth at his cuff.\n" +
                          "Lu Jun: \"I haven't slept well in twelve years.\"";
                case M03LuJunStage.ReplyingToSecrecyRequest:
                    // React to the player's actual accusation before requesting secrecy.
                    string reaction;
                    switch (e.Reaction)
                    {
                        case M03ConfessionResponse.YouShouldHaveToldThem:
                            reaction = chinese
                                ? "陆钧：“对。我每晚都在想这句话。你让我现在去说，他们会问我，为什么现在才说，我答不上来。”"
                                : "Lu Jun: \"Yes. I think it every night. If I tell them now, they'll ask why I waited, and I have no answer.\"";
                            break;
                        case M03ConfessionResponse.YouChoseForThem:
                            reaction = chinese
                                ? "陆钧：“是。”\n" +
                                  "他停了一下。远处有人在喊开饭，他没有回头。\n" +
                                  "陆钧：“我到现在还在替他们决定，你看出来了。”"
                                : "Lu Jun: \"Yes.\"\n" +
                                  "He stops. Someone in the distance calls that supper's ready; he doesn't turn around.\n" +
                                  "Lu Jun: \"I'm still deciding for them. You saw that.\"";
                            break;
                        case M03ConfessionResponse.RemainSilent:
                            reaction = chinese
                                ? "你没有说话。他等了很久，没有开口，也没有催你。"
                                : "You say nothing. He waits a long time without speaking, and without pressing you.";
                            break;
                        default:
                            throw new InvalidOperationException("The confession needs a response before secrecy.");
                    }
                    return reaction + (chinese
                        ? "\n火堆在不远处烧起来了，有人在锅里煮鱼。陆钧背对着火光，脸在暗处。\n" +
                          "陆钧：“有件事，我想请你。他们的家人，以为自己的儿子是死守桥头的英雄。你拿走这个，他们什么都不剩。”\n" +
                          "陆钧：“别告诉他们。”"
                        : "\nA fire catches nearby; someone is boiling fish. Lu Jun stands with his back to the light, his face in shadow.\n" +
                          "Lu Jun: \"I have something to ask of you. Their families believe their sons died heroes, holding the bridge. Take that away and they have nothing left.\"\n" +
                          "Lu Jun: \"Please don't tell them.\"");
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
                                preface = chinese
                                    ? "陆钧：“谢谢。”\n" +
                                      "他停了一下。\n" +
                                      "陆钧：“你什么也不欠我。”"
                                    : "Lu Jun: \"Thank you.\"\n" +
                                      "A pause.\n" +
                                      "Lu Jun: \"You owe me nothing.\"";
                                break;
                            case M03SecrecyAnswer.Undecided:
                                preface = chinese
                                    ? "陆钧：“好。决定了告诉我一声。我不拦你。”\n" +
                                      "他把册子夹在胳膊底下，像是这件事已经谈完了。"
                                    : "Lu Jun: \"All right. Tell me when you decide. I won't stop you.\"\n" +
                                      "He tucks the book under his arm, as if that matter is settled.";
                                break;
                            case M03SecrecyAnswer.RefuseSecrecy:
                                preface = chinese
                                    ? "陆钧：“那我也不拦你。”\n" +
                                      "他把册子递过来，让你看了一眼。\n" +
                                      "陆钧：“如果你决定说，先想想每一个名字后面站着几个人。”"
                                    : "Lu Jun: \"Then I won't stop you either.\"\n" +
                                      "He holds the book out so you can see it.\n" +
                                      "Lu Jun: \"If you decide to tell them, think first how many people stand behind every name.\"";
                                break;
                            default:
                                throw new InvalidOperationException("A heard confession needs an explicit secrecy answer.");
                        }
                    }
                    else if (e.Opening == M03LuJunOpening.FindMyName)
                        preface = chinese
                            ? "陆钧把册子翻到你的名字。\n" +
                              "陆钧：“我没划。你要我划，也得你自己说。”\n" +
                              "他让册子停在那一页。"
                            : "Lu Jun opens the book to your name.\n" +
                              "Lu Jun: \"I never struck it out. If you want it struck, you'll have to say so yourself.\"\n" +
                              "He leaves the book open at that page.";
                    else if (e.Opening == M03LuJunOpening.NeedAShip)
                        preface = chinese
                            ? "陆钧用指尖在潮道图上划了一道。\n" +
                              "陆钧：“这条水道有人认路。要我出护卫，条件先说在前头。旧事等你愿意问，再来找我。”"
                            : "Lu Jun runs a fingertip along the tideway chart.\n" +
                              "Lu Jun: \"I have people who know this channel. If you want my escorts, here are the terms up front. The old business can wait until you want to ask.\"";
                    else
                        preface = chinese ? "陆钧没有再提旧事。" :
                            "Lu Jun says nothing more about the past.";
                    return preface + (chinese
                        ? "\n陆钧把一面叠好的旧军旗放在木桌上，没有打开。旗角露出一截褪了色的边。\n" +
                          "陆钧：“挂上这面旗，我出护卫和线人。不挂，潮道图你照样拿去，配祁雀的船或别的船都行。官船认港务署的印。船的事，你自己挑。”"
                        : "\nLu Jun sets a folded old flag on the table without opening it. A faded edge shows at one corner.\n" +
                          "Lu Jun: \"Fly this flag and you have my escorts and contacts. Don't, and the tide charts are still yours, for Qi Que's boat or any other. Official ships go by the harbor seal. The ship is your choice.\"");
                case M03LuJunStage.Complete:
                    string parting;
                    if (e.Voyage == M03VoyageChoice.LuJunEscort)
                        parting = chinese
                            ? "陆钧点了点头，把旗推到你手边。"
                            : "Lu Jun nods and pushes the flag across to you.";
                    else if (e.Voyage == M03VoyageChoice.QiQueMerchant)
                        parting = chinese
                            ? "陆钧点了点头，把旗收回去，和册子一起夹在胳膊底下。\n" +
                              "陆钧：“雾大的时候，听她的。”"
                            : "Lu Jun nods, takes the flag back and tucks it under his arm with the book.\n" +
                              "Lu Jun: \"When the fog's thick, listen to her.\"";
                    else
                        parting = chinese
                            ? "陆钧点了点头，把旗收回去，和册子一起夹在胳膊底下。"
                            : "Lu Jun nods, takes the flag back and tucks it under his arm with the book.";
                    return parting + (chinese
                        ? "\n你往回走。滩涂上的泥很软，潮水开始往回涨，刚才列队的地方漫上了一层薄薄的水，映着火光。\n" +
                          "身后火堆边有人喊谁去添柴，那人答了一声“在”，大家都笑了。\n" +
                          "船、掌舵的人和舱位，还得到码头边上一样样落实。"
                        : "\nYou walk back. The mud is soft underfoot; the tide is coming in, and a thin sheet of water already covers where the ranks stood, holding the firelight.\n" +
                          "Behind you, someone at the fire calls for a man to fetch more wood. He answers \"Here!\" and everyone laughs.\n" +
                          "The ship, the helmsman and the berths are still to be settled at the dock.");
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
                    return chinese
                        ? new[] { "我来问桥。", "你念的那些名字，有我的。", "我需要一条船。" }
                        : new[] { "I came to ask about the bridge.", "One of those names is mine.", "I need a ship." };
                case M03LuJunStage.RespondingToConfession:
                    return chinese
                        ? new[] { "你该说的。", "你替他们决定了。", "（沉默）" }
                        : new[] { "You should have told them.", "You chose for them.", "(Say nothing)" };
                case M03LuJunStage.ReplyingToSecrecyRequest:
                    return chinese
                        ? new[] { "我不会告诉他们。", "我还没决定。", "我不能答应你。" }
                        : new[] { "I won't tell them.", "I haven't decided.", "I can't promise that." };
                case M03LuJunStage.ChoosingVoyage:
                    return chinese
                        ? new[] { "挂旧军旗，接他的护卫", "谢绝旗号，走祁雀的小船", "坐韩峤的官船（须已盖印）",
                            "只拿潮道图，配官船（须已盖印）", "只拿潮道图，另找民船" }
                        : new[] { "Fly his flag; take his escort", "Decline; take Qi Que's small ship",
                            "Han Qiao's ship (requires stamp)",
                            "Charts + official ship (requires stamp)", "Charts only; find a civilian boat" };
                default:
                    return Array.Empty<string>();
            }
        }
    }
}
