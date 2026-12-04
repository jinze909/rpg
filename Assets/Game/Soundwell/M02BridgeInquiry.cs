using System;

namespace Rpg.Soundwell
{
    [Flags]
    public enum M02BridgeEvidence
    {
        None = 0,
        CleanCableCut = 1,
        FerrymanLog = 2,
        ThirdBellSignal = 4,
        WarReportDraft = 8
    }

    public enum M02EvidenceLocation
    {
        NotStarted,
        FerryWarehouse,
        HarborArchive,
        Finished
    }

    /// <summary>
    /// An optional M02 investigation. Each clue is distinct, can be missed,
    /// and can only be acquired at its authored location. Makinom remains
    /// responsible for persisting the actual facts when the host confirms them.
    /// These clues do not identify who ordered the bridge cut.
    /// </summary>
    public sealed class M02BridgeInquiry
    {
        public M02EvidenceLocation Location { get; private set; }
        public M02BridgeEvidence Found { get; private set; }
        public M02BridgeEvidence? LastExamined { get; private set; }

        public bool Has(M02BridgeEvidence clue)
        {
            ValidateSingleClue(clue);
            return (Found & clue) == clue;
        }

        public void Begin()
        {
            Require(M02EvidenceLocation.NotStarted);
            Location = M02EvidenceLocation.FerryWarehouse;
        }

        public bool Examine(M02BridgeEvidence clue)
        {
            ValidateSingleClue(clue);
            bool archive = clue == M02BridgeEvidence.WarReportDraft;
            Require(archive ? M02EvidenceLocation.HarborArchive : M02EvidenceLocation.FerryWarehouse);
            bool fresh = !Has(clue);
            Found |= clue;
            LastExamined = clue;
            return fresh;
        }

        public void LeaveWarehouse()
        {
            Require(M02EvidenceLocation.FerryWarehouse);
            LastExamined = null;
            Location = M02EvidenceLocation.HarborArchive;
        }

        public void LeaveArchive()
        {
            Require(M02EvidenceLocation.HarborArchive);
            LastExamined = null;
            Location = M02EvidenceLocation.Finished;
        }

        // Host persists/hands off observed evidence only when leaving the
        // archive. When that callback fails, restore HarborArchive and the
        // last examined clue so the player can safely retry finishing.
        public void LeaveArchive(Action<M02BridgeEvidence> recordWithHost)
        {
            if (recordWithHost == null)
                throw new ArgumentNullException(nameof(recordWithHost));
            M02EvidenceLocation beforeLocation = Location;
            M02BridgeEvidence? beforeExamined = LastExamined;
            LeaveArchive();
            try
            {
                recordWithHost(Found);
            }
            catch
            {
                Location = beforeLocation;
                LastExamined = beforeExamined;
                throw;
            }
        }

        public static void ValidateSingleClue(M02BridgeEvidence clue)
        {
            if (clue != M02BridgeEvidence.CleanCableCut &&
                clue != M02BridgeEvidence.FerrymanLog &&
                clue != M02BridgeEvidence.ThirdBellSignal &&
                clue != M02BridgeEvidence.WarReportDraft)
                throw new ArgumentOutOfRangeException(nameof(clue), clue,
                    "Each recorded bridge evidence item must be one authored clue.");
        }

        private void Require(M02EvidenceLocation expected)
        {
            if (Location != expected)
                throw new InvalidOperationException("M02 investigation is not at " + expected + ".");
        }
    }

    public static class M02BridgeInquiryCopy
    {
        public static string Intro(M02EvidenceLocation location, bool chinese)
        {
            switch (location)
            {
                case M02EvidenceLocation.FerryWarehouse:
                    return chinese
                        ? "临潮渡口仓库挨着水，木墙被潮气泡得发黑。\n守桥老人坐在门口石阶上，膝上搭着一条旧毯子，脚边的铁桶里泡着几根缆绳。那一夜他随撤走的人过了河，水退后从下游捞起一截白水渡的断缆，一直留在这间仓库里。\n守桥老人（拿钥匙开门）：“都在里头了。十二年没几个人来翻过。”\n门轴吱呀一声。灰在光柱里慢慢转。最里面，一截粗缆盘在木架上，像一条睡着的蛇。"
                        : "The ferry warehouse sits right on the water, its timber walls black with damp.\nThe old bridge keeper sits on the step, a worn blanket over his knees, ropes soaking in an iron pail at his feet. That night he crossed the river with the retreat; when the water dropped he fished a length of the Whitewater cable out downstream, and he has kept it here ever since.\nOld keeper: \"It's all in there. Twelve years, and hardly anyone's come to look.\"\nThe hinge creaks. Dust turns slowly in the light. At the very back a thick cable lies coiled on a rack, like a sleeping snake.";
                case M02EvidenceLocation.HarborArchive:
                    return chinese
                        ? "港务署旧档案室在署后的偏房，窗户钉死了一半。\n架子一直顶到房梁，卷宗按年份码着。管档案的老吏把灯交给你，自己坐到门口打起盹来。"
                        : "The old archive is a side room behind the office, its window half nailed shut.\nShelves climb to the rafters, files stacked by year. The old clerk hands you the lamp and settles by the door to doze.";
                case M02EvidenceLocation.Finished:
                    return chinese
                        ? "灯芯烧短了一截。门口的老吏打了个哈欠，攥着钥匙串等你出来。"
                        : "The lamp wick has burned low. By the door the old clerk yawns, his ring of keys in hand, waiting for you.";
                default:
                    throw new InvalidOperationException("Begin the M02 bridge inquiry first.");
            }
        }

        public static string ClueText(M02BridgeEvidence clue, bool chinese)
        {
            M02BridgeInquiry.ValidateSingleClue(clue);
            switch (clue)
            {
                case M02BridgeEvidence.CleanCableCut:
                    return chinese
                        ? "你蹲下身，把缆头拉到光底下。麻和铁丝绞在一起，断口朝着你。\n切面平直，没有焦痕，每一股麻丝都齐齐断在同一个地方。像是重型工兵刀留下的。\n你想起一个人蹲在缆桩边，把切下来的那截扔给你看。磨断的、烧断的，口子都是毛的。只有刀切的口子是平的。\n你的手在缆头上停了一会儿。"
                        : "You crouch and pull the cable end into the light. Hemp and wire are twisted together, the break facing you.\nThe cut is straight and unscorched; every strand ends at the same place. A heavy engineer's blade, by the look of it.\nYou remember someone crouched by a bollard, tossing you a cut-off end. Frayed or burned, a rope always breaks ragged. Only a blade leaves it flat.\nYour hand rests on the cable a while.";
                case M02BridgeEvidence.FerrymanLog:
                    return chinese
                        ? "老人从架子底下拖出一只木匣，里面是一本发霉的记录册，封皮用麻绳缝过。\n你一页一页往前翻，翻到十二年前冬月的那一夜。那一页上只有一行旧字，墨色比别的页深：\n“三更，工兵队，持总帅令。”"
                        : "The old man drags a wooden box from under the rack. Inside is a mildewed logbook, its cover stitched with twine.\nYou leaf back to that winter night twelve years ago. The page holds a single line, the ink darker than the rest:\n'Third watch. Engineers. Carrying the commander's order.'";
                case M02BridgeEvidence.ThirdBellSignal:
                    return chinese
                        ? "你问他，那天夜里的三声钟是怎么回事。\n老人没有马上回答。他看着门外的水面，一只空船在桩上轻轻地碰。\n守桥老人：“那夜的三声钟不是报时，是工兵队的信号。第三声钟一落，桥头那边刀就下去了。”\n守桥老人：“这不是敌军火攻，是有计划的断桥。”\n你没有数。可你的手指在膝盖上动了三下。"
                        : "You ask him about the three bells that night.\nThe old man doesn't answer at once. He watches the water past the door, where an empty boat knocks softly against its post.\nOld keeper: \"Those bells weren't telling the hour. They were the engineers' signal. When the third bell fell, the blades came down at the bridgehead.\"\nOld keeper: \"That was no enemy fire. Somebody planned to cut that bridge.\"\nYou weren't counting. But your fingers tapped your knee three times.";
                case M02BridgeEvidence.WarReportDraft:
                    return chinese
                        ? "你顺着年份往回找。十二年前那一格最满，纸被翻得起了卷。在一沓抚恤名册底下，你翻到了白水渡战报的底稿副本。\n“敌军火攻浮桥，第三旅死守桥头，全员殉国。”和石碑上一字不差。可这一页有几处刮过纸，又重新写上。\n右下角的署名是：韩峤。\n你把副本叠好，揣进怀里。"
                        : "You work back through the years. The shelf for twelve years ago is the fullest, its pages curled from handling. Under a stack of pension rolls you find a copy of the Whitewater battle report draft.\n'Enemy fire took the pontoon bridge. The Third Brigade held the bridgehead and fell to the last man.' Word for word what is carved on the memorial. But the page has been scraped in places and written over.\nThe lower right corner bears Han Qiao's signature.\nYou fold the copy and tuck it inside your coat.";
                default:
                    throw new ArgumentOutOfRangeException(nameof(clue), clue, null);
            }
        }
    }
}
