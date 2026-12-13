using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

namespace Rpg.Editor
{
    // Native Unity Localization tables, created in Editor and saved in the game
    // Resources folder. This first isolated UI slice does not create a second
    // ORK database or Addressables authority for RPG text.
    public static class RpgLocalizationSetup
    {
        private const string Folder = "Assets/Game/Resources/Localization";
        private const string SharedPath = Folder + "/RpgUI-Shared.asset";
        private const string EnPath = Folder + "/RpgUI-en.asset";
        private const string ZhPath = Folder + "/RpgUI-zh-Hans.asset";
        private const string CjkFontPath = "Assets/Game/Resources/Fonts/RpgCjk.ttf";
        private static readonly (string key, string en, string zh)[] Entries =
        {
            ("hud.title", "ECHO WELL  /  SIGNAL TRIAL", "声井 / 信号试炼"),
            ("hud.entrance", "Entrance and observation lane", "入口与观察通道"),
            ("hud.retreat", "RETREAT", "撤退点"),
            ("hud.copper_bell", "COPPER BELL", "铜铃"),
            ("hud.side_stand", "SIDE BELL STAND", "侧边铃架"),
            ("hud.controls", "[WASD / Arrows / Stick] Move    [Esc / Pad B] Back to entry", "[WASD / 方向键 / 摇杆] 移动    [Esc / B] 返回入口"),
            ("hud.focus", "TAB / START: FOCUS ACTIONS", "TAB / START：选择操作"),
            ("hud.focus_active", "ACTION FOCUS  /  MOVE: SELECT  /  ENTER OR A: USE  /  ESC OR B: RESUME", "操作选择 / 方向键：选择 / Enter 或 A：确认 / Esc 或 B：返回"),
            ("action.ring", "RING  [E / A]", "摇铃 [E / A]"),
            ("action.wrap", "WRAP  [Q / X]", "包裹 [Q / X]"),
            ("action.unwrap", "UNWRAP  [Q / X]", "解开 [Q / X]"),
            ("action.retry", "RESET  [R / Y]", "重试 [R / Y]"),
            ("action.back", "BACK  [Esc / B]", "返回 [Esc / B]"),
            ("action.retreat", "RETREAT  [Esc / B]", "撤离 [Esc / B]"),
            ("action.lift", "LIFT  [F / LB]", "拿起 [F / LB]"),
            ("action.drop", "DROP  [F / LB]", "放下 [F / LB]"),
            ("action.language", "中文 / EN", "EN / 中文"),
            ("battle.heading", "Echo Well encounter", "声井回合战"),
            ("battle.rescuer", "Rescuer", "救援队员"),
            ("battle.beast", "Beast", "野兽"),
            ("battle.hp", "HP", "生命"),
            ("battle.turn", "< TURN", "< 行动"),
            ("battle.menu_pending", "No attack available right now.", "当前没有可用的攻击指令。"),
            ("battle.guard", "Guard self", "自我防守"),
            ("battle.open_gate", "Open gate", "开启闸门"),
            ("battle.defending", "GUARDING", "防守中"),
            ("action.engage_beast", "ENGAGE BEAST [G / RB]", "迎战野兽 [G / RB]"),
            ("action.inspect_rope", "INSPECT ROPE [G / RB]", "检查绳索 [G / RB]"),
            ("action.recover_cord", "RECOVER CORD [G / RB]", "收回绳索 [G / RB]"),
            ("action.inspect_cart", "INSPECT CART [G / RB]", "检查货车 [G / RB]"),
            ("action.tell_cart", "TELL ABOUT CART [G / RB]", "告知货车位置 [G / RB]"),
            ("action.inspect_claws", "INSPECT CLAWS [G / RB]", "查看爪痕 [G / RB]"),
            ("action.tie_guide_line", "TIE GUIDE LINE [G / RB]", "系好引导绳 [G / RB]"),
            ("action.lead_surveyor", "LEAD SURVEYOR [G / RB]", "带测路人撤离 [G / RB]"),
            ("action.brace_plank", "BRACE PLANK [G / RB]", "加固木板 [G / RB]"),
            ("action.ask_surveyor", "ASK SURVEYOR [G / RB]", "询问测路人 [G / RB]"),
            ("action.open_gate_focus", "OPEN GATE [G / RB]", "开启闸门 [G / RB]"),
            ("action.gate_already_open", "GATE OPEN", "闸门已开"),
            // Surveyor feedback and earned post-rescue clues share the same saved UI tables.
            ("surveyor.route_posted", "SURVEYOR: My map kit is safe. The verified route is posted where the false sign stood.", "测路人：地图工具已找回。我在旧路标处竖起了核实过的返程指示。"),
            ("surveyor.kit_reclaimed", "SURVEYOR: My map kit is safe. I'll mark the correct route by my old sign.", "测路人：地图工具找回来了。我会回旧路标处标明正确路线。"),
            ("surveyor.cart_mentioned", "SURVEYOR: I've taken down that false trail sign. You found my cart; I'll get my map kit.", "测路人：错误路标已经拆下。你找到了我的骡车，我去取回地图工具。"),
            ("surveyor.sign_removed", "SURVEYOR: My marker was wrong. I've taken down that false trail sign.", "测路人：是我标错了方向。那块误导人的路牌已拆下。"),
            ("observed.cart", "OBSERVED: The abandoned cart was dragged to the gate; its tracks lead inside.", "观察：废弃的骡车曾被拖到闸门，车辙通向内室。"),
            ("observed.rope", "OBSERVED: The bell cord was cut. A rough knot remains.", "观察：铃绳被割断，断口还留着一个粗糙的绳结。"),
            ("observed.claws", "OBSERVED: Claw marks turn toward the bell stand, not RETREAT.", "观察：爪痕转向侧边铃架，而不是撤退点。"),
            ("hint.route_posted", "SAFE ROUTE POSTED: The surveyor replaced his false marker with a verified route.", "安全路线已标记：测路人用核实过的指示替换了错误路标。"),
            ("hint.kit_reclaimed", "MAP KIT RECOVERED: The surveyor is returning to post the safe route.", "地图工具已取回：测路人正返回旧路标处标记安全路线。"),
            ("hint.cart_tell_nearby", "ROUTE CORRECTED: [G / RB] Tell the surveyor about his cart, or leave it for now.", "路线已纠正：[G / RB] 告诉测路人骡车的位置，或暂时离开。"),
            ("hint.cart_tell_later", "ROUTE CORRECTED: You can tell the surveyor about his cart when nearby.", "路线已纠正：靠近测路人时，可以告诉他骡车的位置。"),
            ("hint.cart_fetching", "ROUTE CORRECTED: The surveyor is returning to the cart for his map kit.", "路线已纠正：测路人正返回骡车取回地图工具。"),
            ("hint.sign_removed", "ROUTE CORRECTED: The surveyor removed the false trail marker himself.", "路线已纠正：测路人亲手拆掉了错误的方向标记。"),
            // Contextual puzzle, plank and escort prompts stay aligned with the actual UI locale.
            ("hint.plank_tie", "[G / RB] Tie the recovered cord to guide the surveyor. Rescue not complete.", "[G / RB] 系好找回的绳索引导测路人。救援尚未完成。"),
            ("hint.plank_lead", "[G / RB] Lead the surveyor through the gate. Rescue not complete.", "[G / RB] 带测路人穿过闸门。救援尚未完成。"),
            ("hint.plank_braced", "Upper plank braced; surveyor can stand on it. Rescue not complete.", "上层踏板已加固，测路人可以踏上去。救援尚未完成。"),
            ("hint.plank_brace", "[G / RB] Brace the upper plank for the surveyor.", "[G / RB] 为测路人加固上层踏板。"),
            ("hint.plank_ask_first", "Ask the surveyor which plank is safe before bracing anything.", "先问测路人哪块踏板安全，再动手加固。"),
            ("hint.surveyor_marked", "Upper plank marked. The surveyor is still trapped; brace it before he can cross.", "上层踏板已经标明，但测路人仍被困住；先加固才能通过。"),
            ("hint.surveyor_ask", "[G / RB] Ask the surveyor which plank can carry someone.", "[G / RB] 问测路人哪块踏板能够承重。"),
            ("hint.gate_escort", "Escort the surveyor through the open gate to RETREAT.", "带测路人穿过已开启的闸门，前往撤退点。"),
            ("hint.gate_open", "Gate open. Find the surveyor inside the Echo Well.", "闸门已开。到内室寻找测路人。"),
            ("hint.gate_lure_open", "[G / RB] Open the gate while the beast follows the side bell.", "野兽追着侧铃时，[G / RB] 开启闸门。"),
            ("hint.gate_claw_route", "Move the bell to the SIDE STAND and draw the beast away to open this gate.", "将铜铃搬到侧边铃架，引开野兽后再开启闸门。"),
            ("hint.gate_search", "The beast guards this gate. Look for evidence of what draws its attention.", "野兽守着这道闸门。找找能引起它注意的线索。"),
            ("hint.bell_wrapped", "[E / Pad A] Try the wrapped bell   [Q / Pad X] Remove the cloth", "[E / 手柄 A] 试着摇包好的铜铃   [Q / 手柄 X] 解开布料"),
            ("hint.bell_ready", "[E / Pad A] Ring the bell   [Q / Pad X] Wrap with the wet cloth   [F / LB] Lift", "[E / 手柄 A] 摇铃   [Q / 手柄 X] 用湿布包铃   [F / LB] 拿起"),
            ("hint.reset_here", "[R / Pad Y] Reset the experiment", "[R / 手柄 Y] 重置试验"),
            ("hint.escort_to_retreat", "Lead the surveyor to RETREAT. Do not leave him behind.", "带测路人走到撤退点，别把他落在身后。"),
            ("hint.return_to_reset", "Return to RETREAT to reset the experiment.", "回到撤退点才能重置试验。"),
            ("hint.approach_bell", "Walk to the copper bell. Watch the beast beyond the grate.", "走近铜铃，观察铁栅另一侧的野兽。"),
            // Deliberately absent in Chinese for real EN fallback verification.
            ("diagnostic.fallback", "English table fallback", null),
            ("entry.sfx_mute", "Sound: on", "音效：开"),
            ("entry.sfx_unmute", "Sound: muted", "音效：已静音"),
            ("entry.whitewater_prologue", "Begin the story · Whitewater", "开始故事 · 白水渡"),
            // M04 fog crossing (FogListeningView / FogListeningCopy) and M06 mine-camp HUD.
            // Source of truth: tools/localization/strings/m04_fog_m06_hud.json.
            ("m04.fog.heading", "LISTENING TO THE FOG", "海峡听雾"),
            ("m04.fog.status.progress", "Leg step: {0}/{1}; listen focus: {2}/{3}; hull integrity: {4}", "航段进度：{0}/{1}；听雾专注：{2}/{3}；船体完好：{4}"),
            ("m04.fog.status.tally", "Hazards avoided: {0}; signals matched: {1}", "避开暗礁：{0}；接上信号：{1}"),
            ("m04.fog.cue.last_result", "Just now: {0}", "刚才：{0}"),
            ("m04.fog.cue.leg_cleared", "The echoes come back far and scattered again. Open water; everyone breathes out.", "回声重新变得又远又散。前面是开阔水面，船上的人长出了一口气。"),
            ("m04.fog.cue.leg_failed", "The hull grinds on rock again. Push on and she'll ship water; you have to back out of the fog.", "船底又一次重重擦过礁石，船体受损过重。再往前就要进水，只能先退出这片雾。"),
            ("m04.fog.cue.bearing", "Bearing: {0}; clarity: {1}%", "方位：{0}；清晰度：{1}%"),
            ("m04.fog.cue.faint", "Sound is faint in the fog. Call again and count, or slow and sound.", "雾把声音吞了。再叫一声，数着心跳听，或者减速测水深。"),
            ("m04.fog.cue.receiver_lamp", "They won't trust a voice in the fog; they're waiting for the agreed signal lamp.", "雾里的声音他们不信，他们在等约好的识别灯。"),
            ("m04.fog.bearing.indistinct", "indistinct", "难辨"),
            ("m04.fog.bearing.port", "Port", "左舷"),
            ("m04.fog.bearing.ahead", "Ahead", "正前"),
            ("m04.fog.bearing.starboard", "Starboard", "右舷"),
            ("m04.fog.cue_kind.clear_water", "The echo comes back late and scattered: open water.", "回声来得很晚，又轻又散，像落在开阔水面上。"),
            ("m04.fog.cue_kind.reef_surf", "Low reef surf; the echo snaps back fast, so check the bearing and steer clear or slow.", "低沉礁浪拍击声，回声撞回来得很快。避开它，或者减速。"),
            ("m04.fog.cue_kind.fog_bell", "Distinct fog bell, steady as a heartbeat. Answer it to fix its bearing.", "雾钟节律清晰，像心跳一样稳。回应它，就能定住方位。"),
            ("m04.fog.cue_kind.signal_response", "Far off, someone answers your call.", "远处有人回应了你的号子。"),
            ("m04.fog.cue_kind.false_echo", "The echo comes back twice and disagrees. Don't trust it; hold steady.", "回声回来了两次，前后对不上。别信它，稳住。"),
            ("m04.fog.result.safe_passage", "Slipped through clean", "平稳穿过"),
            ("m04.fog.result.hazard_avoided", "Cleared the rocks", "让开了礁石"),
            ("m04.fog.result.signal_matched", "The signal answered", "对上了暗号"),
            ("m04.fog.result.hull_scraped", "The hull scraped rock", "船底擦过礁石"),
            ("m04.fog.result.lost_bearing", "Lost bearing; listen again or slow and sound", "方向听错了；再听一次，或者减速测深"),
            ("m04.fog.helm.focus", "Call and listen", "叫一声，听回声"),
            ("m04.fog.helm.replay", "Replay sound", "重听声音"),
            ("m04.fog.helm.port", "Turn port", "向左舷避让"),
            ("m04.fog.helm.hold", "Hold course", "保持航向"),
            ("m04.fog.helm.starboard", "Turn starboard", "向右舷避让"),
            ("m04.fog.helm.slow", "Slow and sound", "减速测水深"),
            ("m04.fog.helm.signal", "Answer signal", "回应信号"),
            ("m04.fog.continue", "Continue voyage", "继续航程"),
            ("m04.fog.continue_failed", "Back out of the fog", "退出这片雾"),
            ("m06.hud.corridor", "Red Salt Mine Camp Corridor", "赤盐矿营连廊"),
            ("m06.hud.plan_settled", "Rescue Plan Settled", "营救方案已定"),
            ("m06.hud.recon", "Recon {0}/{1}", "侦察 {0}/{1}"),
            ("m06.hud.prompt.pump_reunion", "Meet Shen Li at the Main Pump", "走近主排水泵与沈砾会合"),
            ("m06.hud.prompt.escort_schedule", "Inspect Escort Schedule", "查探押运窗口与登岛核验"),
            ("m06.hud.prompt.guard_patrol", "Observe Guard Patrol", "观察看守与巡逻艇间隔"),
            ("m06.hud.prompt.supply_ledger", "Inspect Supply Ledger", "核对物资账与盐箱货单"),
            ("m06.hud.prompt.mine_tunnel_pump", "Inspect Mine Tunnels & Pump", "查勘矿道与主排水泵安全底线"),
            ("explore.prompt.inspect", "[Interact] Inspect", "[交互] 查看"),
            // S00 Whitewater prologue (WhitewaterPrelude, WhitewaterDefenseEncounter labels,
            // EchoWellRescueAftermath).
            // Source of truth: tools/localization/strings/s00_whitewater_prologue.json.
            ("s00.title", "Whitewater Crossing", "白水渡"),
            ("s00.subtitle", "Night roll call · the last bridge", "夜点名 · 最后的浮桥"),
            ("s00.speaker_plate", "Whitewater Crossing", "白水渡 · 序章"),
            ("s00.speaker.sergeant", "Sergeant", "军士"),
            ("s00.speaker.shen_li", "Shen Li", "沈砾"),
            ("s00.speaker.han_qiao", "Han Qiao", "韩峤"),
            ("s00.skip_replay", "Skip to Memorial Day", "跳到临潮纪念日"),
            ("s00.button.back_to_entry", "Back to entry", "返回入口"),
            ("s00.button.workshop", "Follow Shen Li to the cable", "跟沈砾去看主缆"),
            ("s00.button.last_boat", "Help at the last boat", "去最后一条船救人"),
            ("s00.button.help_cook", "Help the stranded cook", "扶起走不动的炊事兵"),
            ("s00.button.spare_rope", "Who has spare rope?", "谁带了多余的绳子？"),
            ("s00.button.watch_bank", "Watch the opposite bank", "观察对岸"),
            ("s00.rollcall.narration", "Night. The pontoon bridge. Water slaps under the boats, again and again, like someone knocking from below. A sergeant opens the roll by lantern light.\nSergeant: 'Third Brigade, roll call. Shen Li.'\nAt the cable post, someone kneels in the mud, a wrench locked on a rusted nut.\nShen Li: 'Here. Still fixing it.'\nThe sergeant marks her down. The lantern swings your way, and he reads your name.", "夜。浮桥。水拍在浮舟底下，一下一下，像有人在下面敲门。军士提着风灯，翻开名册。\n军士：“第三旅，点名。——沈砾。”\n缆桩边，一个人半跪在泥水里，扳手卡着一颗锈死的螺母。\n沈砾（头也不抬）：“在。修着呢。”\n军士在她名字旁划了一笔，风灯往你这边转过来。他念到了你的名字。"),
            ("s00.rollcall.prompt", "How do you answer?", "你怎么应声？"),
            ("s00.rollcall.choice.here", "Here.", "在。"),
            ("s00.rollcall.choice.nut", "Here. Has she fixed that nut?", "在。——她那个螺母，修好了吗？"),
            ("s00.rollcall.choice.second_call", "(Stay quiet) ...Here.", "（先沉默）……在。"),
            ("s00.rollcall.reply.here", "Sergeant: 'Right.'\n", "军士（划一笔）：“行。”\n"),
            ("s00.rollcall.reply.nut", "Shen Li: 'In a hurry? Come and look.'\nSergeant: 'Right. Two alive.'\n", "沈砾（扳手敲了一下铁桩）：“催命呢？自己来看。”\n军士（划一笔）：“行，俩活人。”\n"),
            ("s00.rollcall.reply.second_call", "You say nothing. The sergeant's pen stops; he looks up and reads your name a second time.\nYou: '...Here.'\nSergeant: 'Stay sharp. Keep close when we cross the bridge.'\n", "你没有出声。军士停住笔，抬头又念了一遍你的名字。\n你：“……在。”\n军士（划一笔）：“别走神，待会儿过桥紧着点。”\n"),
            ("s00.rollcall.ma_xiaoliu", "{0}Sergeant: 'Ma Xiaoliu.'\nNo answer. A few soldiers hauling crates stop and look over.\nSergeant: 'Ma Xiaoliu. ...Ma Xiaoliu.'\nHe raises the pen. The nib is on the paper when someone crashes out of the brush, pulling up his trousers, nearly tripping on his own belt.\nMa Xiaoliu: 'Here, here, here!'\nSergeant: 'Three unanswered calls and you're marked dead, understand?'\nMa Xiaoliu: 'I know, I know! Next time I have to run to the latrine, I'll answer first!'\nThe others laugh. Not loudly; the water soon drowns it out.\nThe column moves onto the bridge. Shen Li stands, shakes the mud off her hands and tosses you a wrench. The iron is cold, the grip worn shiny.\nShen Li: 'Catch. This one's called the Tax Collector.'", "{0}军士：“马小六。”\n没人答。几个搬箱子的兵停下手，往这边看。\n军士：“马小六。……马小六。”\n他举起笔，笔尖已经落到纸上——草丛里有人提着裤子冲出来，差点被自己的腰带绊倒。\n马小六：“在在在！”\n军士（抬头瞪他）：“三遍没人答，你就是死人了，知道吗？”\n马小六：“知道了知道了！下回拉肚子也先应一声！”\n周围有人笑。笑声不大，很快就被水声盖过去了。\n大队人马往桥上走。沈砾站起身，甩了甩手上的泥水，把一把扳手抛给你。铁柄冰凉，握的地方磨得发亮。\n沈砾：“接着。这把叫‘税务官’。”"),
            ("s00.wrench.prompt", "Ask Shen Li why she named it that, or whether her own wrench has a name.", "问沈砾为什么这样叫，或问她手里的扳手叫什么。"),
            ("s00.wrench.choice.why", "Why call it that?", "为什么叫这个？"),
            ("s00.wrench.choice.name", "Does your wrench have a name?", "你手里那把也有名字吗？"),
            ("s00.wrench.knock_twice", "Shen Li: 'Knock twice and it will listen. Try it.'", "沈砾：“敲两下才肯听话。试试。”"),
            ("s00.wrench.walk_prompt", "WASD / left stick: reach the red clamp. Press E / Pad A twice. Esc / Pad B: pause.", "WASD／左摇杆走近红色缆桩，按 E／手柄 A 敲两下。Esc／手柄 B 暂停。"),
            ("s00.clamp.first_knock", "You knock once with the Tax Collector. The rusted nut doesn't budge.", "你用“税务官”敲了第一下。生锈的螺母一动不动。"),
            ("s00.clamp.second_prompt", "Knock the clamp a second time: E / Pad A.", "在缆桩上再敲一下：E／手柄 A。"),
            ("s00.clamp.loosened", "On the second knock the nut gives, then turns down tight.\nShen Li: 'See? It understands. Mine's called the Inspector. Leaks oil, but it knows who's holding it.'\nShen Li: 'Now the chain has to pin the foot of the post. How do you want to do it?'", "第二下之后，螺母松了，随后稳稳拧紧。\n沈砾：“看，它懂。我手里这把叫‘监察员’，漏油，但认人。”\n沈砾：“铁链得压住桩脚。你打算怎么弄？”"),
            ("s00.clamp.choose_prompt", "Choose how to secure the chain.", "选一种办法压住铁链。"),
            ("s00.clamp.choice.plate", "Hold the plate", "扶住夹板"),
            ("s00.clamp.choice.wedge", "Set the wedge", "塞进木楔"),
            ("s00.clamp.choice.demo", "Ask her to show you", "请她先示范"),
            ("s00.clamp.result.plate", "You hold the plate steady while Shen Li draws the cable tight. The chain is heavier than it looks. The bridge sways a little less, and the first stretcher cart starts across.", "你扶稳夹板，沈砾收紧缆索。铁链比看上去沉得多。浮桥的晃动小了一点，第一辆担架车开始过桥。"),
            ("s00.clamp.result.wedge", "You drive the wooden wedge in at the foot of the post. The cable draws tight again. The bridge sways a little less, and the first stretcher cart starts across.", "你把木楔塞进桩脚，缆索重新绷紧。浮桥的晃动小了一点，第一辆担架车开始过桥。"),
            ("s00.clamp.result.demo", "Shen Li shows you one turn, then you brace the plate and tighten the cable together. The bridge sways a little less, and the first stretcher cart starts across.", "沈砾先示范了一圈，你扶住夹板，两人一起收紧缆索。浮桥的晃动小了一点，第一辆担架车开始过桥。"),
            ("s00.clamp.stretcher_prompt", "The stretcher cart rattles across. Shen Li is already eyeing the main cable.", "担架车压着桥板过去了。沈砾已经在看主缆。"),
            ("s00.workshop.plan", "She doesn't rest. A night against the post has frayed the main cable near the iron band. She draws a short knife from behind her belt, presses the frayed length to the post and cuts it clean.\nShen Li: 'With cable, you learn to read the ends. Worn through or burned through, the end's ragged. Every strand sticks out.'\nShe tosses you the offcut. In the firelight its end is flat and even, like a slice of bread.\nShen Li: 'Only a knife leaves it flat.'\nShe looks up and finally meets your eyes. There's a smudge of soot on her nose she doesn't know about.\nShen Li: 'When this war's over, I'm opening a shop. The quartermaster can stamp it or not. Anyone can come ask. I pick which jobs I take. You in?'", "她没歇，转身去看主缆。缆在桩上磨了一夜，靠近铁箍的地方起了毛。她从腰后摸出一把短刀，把起毛的那截压在桩头上，一刀切下去。\n沈砾：“缆这东西，你得会看口子。磨断的、烧断的，口子都是毛的，一根根翘着。”\n她把切下来的那截扔给你。借着火光看，断面齐得像一块饼。\n沈砾：“只有刀切的口子是平的。”\n她抬起头，终于看了你一眼。鼻尖上有一点黑灰，她自己不知道。\n沈砾：“等这仗打完，我要开间铺子。军需官爱批不批，谁都能来问。活儿接不接，我自己挑。你来不来？”"),
            ("s00.workshop.prompt", "She's waiting for an answer.", "她在等你回答。"),
            ("s00.workshop.choice.come", "I'll come.", "来。"),
            ("s00.workshop.choice.later", "Maybe later.", "再说吧。"),
            ("s00.workshop.choice.nut", "Fix that nut first.", "你先把那个螺母修好。"),
            ("s00.workshop.reply.come", "Shen Li: 'All right. I'll owe you the wages for now.'\nShe bends back to winding rope, as if that's settled.", "沈砾：“行。工钱先欠着。”\n她说完就低头去缠绳，像是这件事已经定了，不用再谈。"),
            ("s00.workshop.reply.later", "Shen Li: 'Fine if you don't come. I'll save you a chair. I'll charge for that, too.'", "沈砾：“不来也行，我给你留把椅子。椅子也收钱。”"),
            ("s00.workshop.reply.nut", "Shen Li: 'A smart mouth goes on the bill twice.'", "沈砾：“嘴贫的人，账上记两笔。”"),
            ("s00.workshop.river_cry", "Someone is shouting in the water, upstream of the bridge.", "水里有人在喊，声音从桥侧上游传来。"),
            ("s00.rescue.splash", "In the muddy current, a young staff officer clings to a length of driftwood. The rush is driving him at the bridge piers.\nShen Li: 'That's an officer! If he goes under the bridge, he's gone!'", "浑浊的河水里，一个年轻参军抓着一截浮木，被急流推着往桥墩冲，浮木在他怀里打转。\n沈砾（脸色一变）：“是参军！拉不住要卷进桥底下了！”"),
            ("s00.rescue.choose_prompt", "Who takes the line?", "谁去拉他？"),
            ("s00.rescue.choice.self", "Pull him myself", "我自己拉"),
            ("s00.rescue.choice.shen_li", "Ask Shen Li to throw rope", "请沈砾抛绳"),
            ("s00.rescue.choice.soldiers", "Call nearby soldiers", "喊旁边士兵搭手"),
            ("s00.rescue.plan.self", "You grab the wet line and run down the shallows. The river is cold as a blade and floods your boots.", "你抓起湿绳，冲下浅滩。河水冷得像刀子，一下子灌进靴子。"),
            ("s00.rescue.plan.shen_li", "Shen Li throws the rope. You run down the shallows to haul with her.", "沈砾把绳索抛了出去。你冲下浅滩，帮她一起拉。"),
            ("s00.rescue.plan.soldiers", "You shout, and a few soldiers come running. They make for the rail.", "你喊了一声，旁边几个兵跑了过来，奔向栏杆。"),
            ("s00.rescue.plan_prompt", "WASD / left stick to the gold station; E / Pad A to rescue. Esc / Pad B to leave.", "WASD／左摇杆到金色救援点，E／手柄 A 拉人，Esc／手柄 B 返回。"),
            ("s00.rescue.cue.at_station", "At the gold rescue station: press E / Pad A to haul Han Qiao. Esc / Pad B: change plan.", "已到金色救援点：按 E／手柄 A 拉起韩峤。Esc／手柄 B 更换方案。"),
            ("s00.rescue.cue.not_at_station", "Not at the gold rescue station: use WASD / left stick to reach it, then E / Pad A. Esc / Pad B: change plan.", "尚未到金色救援点：用 WASD／左摇杆走近，再按 E／手柄 A 拉人。Esc／手柄 B 更换方案。"),
            ("s00.rescue.done.self", "Your first throw falls short. On the second he catches it. You heave Han Qiao onto the mud; there's a deep gash in his left shoulder and his face is white.\nHan Qiao: '...The bridge. Are they across?'\nYou: 'Not yet.'\nHan Qiao: 'Before the third watch... they have to be...'\nHis fingers are still hooked in your sleeve when his head drops and he passes out.", "第一次抛绳落了空，第二次他抓住了。你把他拖上泥滩，他左肩有一道深口子，脸色惨白。\n韩峤（呛着水）：“……桥。桥过了没有？”\n你：“还没有。”\n韩峤：“三更前……得过完……”\n他的手指还扣在你袖子上，头一歪，晕了过去。"),
            ("s00.rescue.done.shen_li", "Shen Li's rope holds. Together you drag him onto the mud; there's a deep gash in his left shoulder.\nHan Qiao: '...The bridge. Are they across?'\nYou: 'Not yet.'\nHan Qiao: 'Before the third watch... they have to be...'\nHe grips your sleeve, and then his head drops and he passes out.", "沈砾的绳索绷住了。你们一起把他拖上泥滩，他左肩有一道深口子。\n韩峤（呛着水）：“……桥。桥过了没有？”\n你：“还没有。”\n韩峤：“三更前……得过完……”\n他死死攥着你的袖子，头一歪，晕了过去。"),
            ("s00.rescue.done.soldiers", "The soldiers lift him clear and lay him on the mud; there's a deep gash in his left shoulder.\nHan Qiao: '...The bridge. Are they across?'\nYou: 'Not yet.'\nHan Qiao: 'Before the third watch... they have to be...'\nHe grips your sleeve, and then his head drops and he passes out.", "几个兵一起发力，把他拖上泥滩。他左肩有一道深口子。\n韩峤（呛着水）：“……桥。桥过了没有？”\n你：“还没有。”\n韩峤：“三更前……得过完……”\n他死死攥着你的袖子，头一歪，晕了过去。"),
            ("s00.rescue.medics", "Two medics run up and carry him onto the last boat across.", "两名医官跑过来，一个托头一个抬脚，把他抬上最后一条过河的小船。"),
            ("s00.rescue.boarded", "The boat is loaded. By the bridge rail sits a cook with a pot on his back.", "小船装上了人。桥栏边，还坐着一个背着锅的炊事兵。"),
            ("s00.evac.cook_collapses", "The boat pulls away. His hand hangs over the side and draws a line across the water.\nOn the far slope, torches flare one by one. The fodder at the bridgehead catches. A cook with a cooking pot on his back sags against the rail; the pot hits stone with a clang.\nCook: 'I can't walk... my legs won't listen...'", "小船离岸。他的手从船帮上垂下来，在水面上划了一道。\n远处山坡上，火把一盏一盏亮起来，桥头的草料堆起了火。一个背锅的炊事兵腿一软，跌坐在栏杆旁，锅砸在石头上，当的一声。\n炊事兵：“我走不动了——腿不听使唤——”"),
            ("s00.evac.intro_prompt", "Reach the amber evacuee, press E / Pad A, then lead them west to the green safe line.", "走到金色伤者旁按 E／手柄 A，再带他向西走到绿色安全线。"),
            ("s00.evac.pickup.beside", "Beside the amber evacuee: press E / Pad A to help, then lead west.", "已到金色伤者身旁：按 E／手柄 A 搀扶，再向西带路。"),
            ("s00.evac.pickup.return_lane", "Return to the bridge lane beside the amber evacuee, then press E / Pad A.", "请回到金色伤者身旁的桥面通道，再按 E／手柄 A 搀扶。"),
            ("s00.evac.pickup.walk_beside", "Walk beside the amber evacuee, then press E / Pad A to help.", "请走到金色伤者身旁，再按 E／手柄 A 搀扶。"),
            ("s00.evac.pickup.return_lane_help", "Return to the bridge lane beside the amber evacuee, then press E / Pad A to help.", "请回到金色伤者身旁的桥面通道，再按 E／手柄 A 搀扶。"),
            ("s00.evac.pickup.too_far", "Too far from the amber evacuee. Walk beside them, then press E / Pad A to help.", "距离金色伤者还太远。先走到伤者身旁，再按 E／手柄 A 搀扶。"),
            ("s00.evac.lift.cook", "You pull the cook to his feet and take his arm. His pot keeps knocking against your elbow.\nYou: 'Stay close. We have to cross.'", "你把炊事兵架起来，他的锅还挂在背上，一路磕着你的胳膊。\n你：“跟紧我，咱们得过桥。”"),
            ("s00.evac.lift.wounded", "You turn back and lift the straggling wounded soldier onto your back. He's lighter than you expected.", "你回身背起掉队的伤兵。他比你想的轻。"),
            ("s00.evac.lift.shield", "You charge in behind your shield, grab his collar and haul him back from the edge.", "你顶着盾冲过去，一把拽住他的后领，把他从桥沿拉了回来。"),
            ("s00.evac.lead_prompt", "Lead west. Green: following; amber: stopped. Press E / Pad A at the safe line.", "向西带路：绿色表示跟随，橙色表示掉队；到安全线后按 E／手柄 A 确认撤离。"),
            ("s00.evac.follow.stopped", "Amber: the evacuee stopped. Return to the bridge lane.", "橙色：伤者停下了。回到桥面通道重新接应。"),
            ("s00.evac.follow.fell_behind", "Amber: the evacuee fell behind. Walk back toward them.", "橙色：伤者落在后方。请往回走，重新接应。"),
            ("s00.evac.follow.following", "Green: following. Stay close; press E / Pad A at the safe line.", "绿色：伤者正在跟随。保持靠近，到安全线按 E／手柄 A。"),
            ("s00.evac.status.wait", "WAIT", "等待"),
            ("s00.evac.status.follow", "FOLLOW", "跟随"),
            ("s00.evac.safe_line.ready", "At the green safe line: press E / Pad A to confirm the evacuee is safe.", "已到绿色安全线：按 E／手柄 A 确认伤者安全撤离。"),
            ("s00.evac.safe_line.return_lane", "Return to the bridge lane to meet the evacuee at the green safe line.", "回到桥面通道，在绿色安全线与伤者会合。"),
            ("s00.evac.deliver.return_lane", "Return to the bridge lane and meet the evacuee at the green safe line before confirming.", "回到桥面通道，在绿色安全线与伤者会合后再确认交接。"),
            ("s00.evac.deliver.not_at_line", "Not at the green safe line. Lead the evacuee west before confirming.", "尚未到绿色安全线。先带伤者向西撤离，再确认交接。"),
            ("s00.evac.deliver.wait", "Wait for the evacuee to reach the green safe line before confirming.", "请等伤者抵达绿色安全线，再确认交接。"),
            ("s00.evac.next.wounded", "Shen Li: 'Get them up! There are wounded falling behind!'\nA straggling wounded soldier staggers against the rail.", "沈砾（在后方解开牵引索）：“把人拉起来！后面还有伤兵掉队！”\n一名掉队的伤兵踉跄着靠在桥栏上。"),
            ("s00.evac.next.shield", "On the slick planks a young soldier's feet go out from under him. Half of him is already over the edge; only his shield, caught on the rail, holds him.", "湿滑的桥板上，一个年轻士兵脚下一滑，半个身子已经探出了桥边，只有盾牌还卡在栏杆上。"),
            ("s00.evac.next_prompt", "Reach the amber figure with WASD / left stick and press E / Pad A.", "用 WASD／左摇杆走到金色人影身边，按 E／手柄 A 拉住他。"),
            ("s00.evac.all_across", "All three are across: the cook, the wounded straggler, and the young shield-bearer who nearly went over.\nThe planks are still swaying. Shen Li turns back to the main cable. It's strung tight as a bowstring; she lays a hand on it like she's calming a spooked horse.", "炊事兵、掉队的伤兵、险些滑下桥沿的年轻士兵，三个人都安全过桥了。\n桥板还在晃。沈砾回头去看主缆。缆绷得像弓弦，她一只手按在上面，像在摸一头受惊的牲口。"),
            ("s00.rope.prompt", "The cable won't hold on its own.", "光靠这根缆撑不住。"),
            ("s00.rope.first_bell", "You: 'Who has spare rope?!'\nA coil passes back through the crowd, hand to hand, to Shen Li at the cable post. She loops it over the post to take some of the strain.\nShen Li: 'Pull! Tighter!'\nThe first bell sounds from the far bank. Without meaning to, you count: one.", "你：“谁带了多余的绳子？！”\n一卷绳从人堆里一只手一只手地往后传，传到沈砾守着的缆桩边。她接过来，绕上桩头，给主缆分一点力。\n沈砾：“拉紧！再紧！”\n第一声号钟从对岸传来。你下意识地数：一。"),
            ("s00.rope.post_prompt", "WASD / left stick: reach Shen Li's amber bridge post; press E / Pad A to take position.", "用 WASD／左摇杆走到沈砾附近金色桥头守位，按 E／手柄 A 就位。"),
            ("s00.post.taken", "You haul with her; the rope bites into your palms. The cook, wounded soldier and young shield-bearer are all clear. Only the two of you are left at the bridge post.", "你和她一起往后拽，绳子勒进掌心。炊事兵、伤兵和年轻士兵都已撤下，桥头守位只剩你们两个。"),
            ("s00.post.hold_prompt", "Hold the bridgehead. Choose 'Watch the opposite bank' when ready.", "守住桥头。准备好了就选“观察对岸”。"),
            ("s00.station.post.far", "Reach Shen Li's amber bridge post with WASD / left stick, then press E / Pad A.", "用 WASD／左摇杆走到沈砾身边的金色桥头守位，再按 E／手柄 A。"),
            ("s00.station.lookout.far", "Reach the amber lookout with WASD / left stick, then press E / Pad A to see what moved.", "用 WASD／左摇杆走到金色瞭望点，再按 E／手柄 A 查看对岸动静。"),
            ("s00.station.cable.far", "Return to Shen Li's amber cable post with WASD / left stick, then press E / Pad A.", "用 WASD／左摇杆回到沈砾身边的金色缆桩，再按 E／手柄 A。"),
            ("s00.station.post.near", "At Shen Li's amber bridge post: press E / Pad A to take position. WASD / left stick to reposition.", "已到沈砾身边金色桥头守位：按 E／手柄 A 站定，WASD／左摇杆可调整位置。"),
            ("s00.station.lookout.near", "At the amber lookout: press E / Pad A to see what moved. WASD / left stick to reposition.", "已到金色瞭望点：按 E／手柄 A 查看对岸动静，WASD／左摇杆可调整位置。"),
            ("s00.station.cable.near", "At Shen Li's amber cable post: press E / Pad A to brace it. WASD / left stick to reposition.", "已到沈砾身边金色缆桩：按 E／手柄 A 扶住缆索，WASD／左摇杆可调整位置。"),
            ("s00.bell2.narration", "The second bell rolls across the bridge. You count: two.\nOn the far bank the lamps go out one by one, from the bridgehead outward, like someone blowing out a row of candles.", "第二声号钟传过浮桥。你数：二。\n对岸的灯火一盏一盏熄下去，从桥头往远处熄，像有人吹灭了一排蜡烛。"),
            ("s00.bell2.prompt", "The lights are going out. WASD / left stick to the amber lookout, then E / Pad A to look across.", "灯火正一盏盏熄灭。用 WASD／左摇杆走到金色瞭望点，再按 E／手柄 A 看对岸。"),
            ("s00.warn.narration", "Shapes move in the fog. Three armed silhouettes, maybe more. You can't make out whose uniforms they wear.\nYou shout a warning and turn back to find Shen Li. The cable is still straining.", "雾里有人影在动，三个，也许不止。你看不清他们穿哪一边的军服。\n你喊了一声，回头去找沈砾。缆索仍绷得发紧。"),
            ("s00.warn.prompt", "WASD / left stick: back to Shen Li's amber cable post; press E / Pad A to hold the cable.", "用 WASD／左摇杆回到沈砾身边的金色缆桩，按 E／手柄 A 扶住缆索。"),
            ("s00.cable.held", "You put both hands on the cable she's gripping. It shudders in your hands, again and again. For a moment it holds. Something is still moving across the river.", "你两只手扶住她攥着的缆索。缆在你们手里一阵一阵地抖，暂时稳住了。河对岸还有动静。"),
            ("s00.cable.prompt", "Hold the cable. There are spears at the bridgehead. The fight is about to begin. Choose Attack or Guard when your turn appears.", "继续扶住缆索。桥头有人举矛逼近，战斗即将开始。轮到你时选择攻击或防御。"),
            ("s00.defense.unavailable", "The bridgehead fight is unavailable. Return to the entrance and try again.", "桥头战斗暂时无法开始。请返回入口后重试。"),
            ("s00.defense.not_started", "The bridgehead fight could not begin. Return to the entrance and try again.", "桥头战斗未能开始。请返回入口后重试。"),
            ("s00.defense.narration", "The spearmen reach the bridgehead, points glinting in the firelight. The far bank is too dark now to make anyone out.\nShen Li grips the cable. You turn to hold the crossing.", "持矛的人已经逼到桥头，矛尖在火光里一亮一亮。对岸已经看不清人影。\n沈砾攥紧缆索，你转身守桥。"),
            ("s00.defense.prompt", "On your turn, choose Attack or Guard. The enemy soldiers act on their own turns.", "轮到你行动时选择攻击或防御；敌方士兵也会在他们的回合行动。"),
            ("s00.bell3.narration", "The third bell. You count: three. The cable snaps in the firelight before the fire ever reaches it, a sharp crack like a thick bone breaking beside your ear.", "第三声钟。你数：三。缆在火光里崩开——火还没烧到绳上。那一声很脆，像有人在你耳边折断了一根很粗的骨头。"),
            ("s00.bell3.prompt", "The far span is going under.", "远端的桥身正在下沉。"),
            ("s00.bell3.collapse", "The far planks flip up and the water swallows them. Shen Li grabs your hand, hers all oil and mud: 'Don't look at the water. Look at me.' Torches flare on every side; the crowd tears you apart.", "远端的桥板一块接一块翻起来，被水吞了下去。沈砾一把抓住你的手，满手油和泥：“别看水，看我。”四面火把亮起，人潮把你们冲开。"),
            ("s00.epilogue.card", "TWELVE YEARS LATER", "十二年后"),
            ("s00.bridgehead.card.hero", "YOU", "你"),
            ("s00.bridgehead.card.enemy", "SPEARMEN", "持矛小队"),
            ("s00.bridgehead.readout.thrust", "The spear line thrusts.", "矛尖刺了过来。"),
            ("s00.bridgehead.readout.ready", "Hold the crossing. Strike or brace for the next thrust.", "守住渡口。出手攻击，或防住下一次突刺。"),
            ("s00.bridgehead.readout.cable", "Shen Li is working the cable.", "沈砾正在处理缆索。"),
            ("s00.bridgehead.command.attack", "Attack", "攻击"),
            ("s00.bridgehead.command.guard", "Guard", "防御"),
            ("s00.bridgehead.command.retry", "Retry", "重试"),
            ("s00.bridgehead.command.continue", "Continue", "继续"),
            ("s00.bridgehead.command.leave", "Leave", "离开"),
            // S00 bridgehead tutorial (tools/localization/strings/s00_battle_hud.json).
            ("s00.tutorial.hint.t1", "They can't reach you yet. Strike first.", "矛还够不着你，先出手。"),
            ("s00.tutorial.hint.t2", "A spear is aimed at you. Raise your shield!", "矛尖对准了你，举盾！"),
            ("s00.tutorial.hint.t3", "He's off balance. Drop him in one blow.", "他失了重心，你一击放倒他。"),
            ("s00.tutorial.hint.t4", "The bridge is swaying. Steady the cable!", "桥身在晃，你快稳住缆索！"),
            ("s00.tutorial.hint.t5", "Before you: one reeling, one winding up.", "你面前一人失衡，一人蓄力。"),
            ("s00.tutorial.hint.t6", "The wound-up thrust is coming for you.", "蓄满的重刺冲你来了。"),
            ("s00.tutorial.hint.t7", "The last one hasn't found his feet. Go.", "最后一人还没站稳，你上。"),
            ("s00.tutorial.hint.fallback.heavy", "The wound-up thrust is coming for you.", "蓄满的重刺冲你来了。"),
            ("s00.tutorial.hint.fallback.sway", "The bridge is swaying. Steady the cable!", "桥身在晃，你快稳住缆索！"),
            ("s00.tutorial.hint.fallback.open_and_thrust", "One is reeling, but a spear still comes.", "有人失衡，也有矛朝你来。"),
            ("s00.tutorial.hint.fallback.open", "Someone is off balance. Strike now.", "有人失衡了，你趁现在打。"),
            ("s00.tutorial.hint.fallback.thrust", "A spear is aimed at you. Raise your shield!", "矛尖对准了你，举盾！"),
            ("s00.tutorial.hint.fallback.quiet", "No one is striking. Get a hit in.", "没人出手，你先打一下。"),
            ("s00.tutorial.shout.shen_li_t4", "Shen Li: Hold the cable down. Don't let go!", "沈砾：按住缆，别松手！"),
            ("s00.tutorial.intent.advance", "Advance", "逼近"),
            ("s00.tutorial.intent.thrust", "Thrust {0}", "刺 {0}"),
            ("s00.tutorial.intent.brace", "Winding up", "蓄力"),
            ("s00.tutorial.intent.heavy", "Heavy {0}", "重刺 {0}"),
            ("s00.tutorial.intent.sway", "Sway {0}", "晃缆 {0}"),
            ("s00.tutorial.intent.off_balance", "Reeling", "失衡"),
            ("s00.tutorial.intent.down", "Down", "倒下"),
            ("s00.tutorial.command.attack_target", "< Attack {0} >", "< 攻击{0} >"),
            ("s00.tutorial.command.shield", "Shield", "举盾"),
            ("s00.tutorial.command.steady", "Steady", "稳缆"),
            ("s00.tutorial.card.enemy", "Spear {0}", "矛兵{0}"),
            ("s00.tutorial.help.attack", "Attack: deal {0}. Left / right picks the target.", "攻击：造成 {0} 点伤害。左右键换目标。"),
            ("s00.tutorial.help.shield", "Shield: thrusts hit for {0} less and leave him reeling.", "举盾：矛刺少伤 {0}，并让对方失衡。"),
            ("s00.tutorial.help.steady", "Steady: a sway does nothing and leaves him reeling.", "稳缆：晃缆无效，并让对方失衡。"),
            ("s00.tutorial.help.preview", "You take {0} this turn.", "本回合你受伤 {0}。"),
            ("s00.tutorial.help.retry", "Retry: start this turn again.", "重试：从本回合开头再来。"),
            ("s00.aftermath.prompt.seek", "{0}  Move · Someone is tapping on stone beside the drain to the east.", "{0} 移动　东边的排水沟旁，有人在敲石头。"),
            ("s00.aftermath.prompt.help", "{0}  Help the surveyor to his feet", "{0}　扶起测路人"),
            ("s00.aftermath.prompt.south", "“My leg won’t hold. Go back to the southwest gap, then down to the iron gate.”", "测路人：「腿使不上劲。回到西南缺口，走南边的铁闸暗廊。」"),
            ("s00.aftermath.prompt.east", "“East from here. That cable will lift the gate.”", "测路人：「往东。这条牵索能把铁闸吊起来。」"),
            ("s00.aftermath.prompt.lift", "{0}  Haul the cable to raise the gate", "{0}　收紧牵索，吊起铁闸"),
            ("s00.aftermath.prompt.hatch", "“I can see daylight.” Follow the corridor east and bring him to the ladder.", "测路人：「我能看见光了。」沿暗廊向东，带他到井梯旁。"),
            ("s00.aftermath.prompt.lift_patient", "{0}  Support his leg and take the ladder together", "{0}　托住伤腿，一起攀上井梯"),
            ("s00.aftermath.prompt.return", "The surveyor is safe above ground.  {0}  Return to port", "测路人已安全出井。　{0}　回港"),
            ("s00.aftermath.prompt.retreat", "{0}  Retreat", "{0}　撤退"),
            // M00 roll call (M00RollCallDialogue, M00RollCallView) and the Han Qiao meeting
            // (M00HanQiaoMeetingDialogue).
            // Source of truth: tools/localization/strings/m00_rollcall_meeting.json.
            ("m00.rollcall.closing.answered_third", "Heads turn. Han Qiao looks up and holds still for three seconds. His hand trembles as he slowly closes the page.\nHan Qiao: 'That is all for today. Please, go about your day.'", "人群回头。韩峤抬起头，停了三秒，什么也没说，手颤着慢慢合上那一页。\n韩峤：“今天的名单念到这里。各位请自便。”"),
            ("m00.rollcall.closing.answered", "Heads turn. Han Qiao looks up and holds still for three seconds, then slowly closes the page.\nHan Qiao: 'That is all for today. Please, go about your day.'", "人群回头。韩峤抬起头，停了三秒，什么也没说，慢慢合上那一页。\n韩峤：“今天的名单念到这里。各位请自便。”"),
            ("m00.rollcall.closing.left_crowd", "The third call goes unanswered. Han Qiao closes the list and looks toward where you left. He says something low to an attendant, who heads for the lane.", "第三遍念完，无人应声。韩峤合上名单，望着你离开的方向，低声对侍从说了一句。侍从往巷口去了。"),
            ("m00.rollcall.closing.silent", "The third call goes unanswered. Han Qiao closes the list. His eyes search the square and he finds you in the crowd. He says something low to an attendant.", "第三遍念完，无人应声。韩峤合上名单，目光在人群里找到你，侧过身，低声对侍从说了一句。"),
            ("m00.rollcall.guidance.closing", "An attendant finds you: Han Qiao asks you to the room behind the memorial.", "一名侍从找到你：韩峤请你去石碑后的小屋。"),
            ("m00.rollcall.call", "Han Qiao (call {0}): '(Your name.)'", "韩峤（第{0}遍）：“（你的名字。）”"),
            ("m00.rollcall.guidance.left_crowd", "You are already in the lane. Behind you, Han Qiao keeps reading your name.", "你已经走进巷口。身后，韩峤还在念你的名字。"),
            ("m00.rollcall.guidance.unanswered", "No one answers. Someone in front glances back, then turns away. Han Qiao waits a beat.", "没有人出声。前面有个人回头张望了一下，又转回去。韩峤停了一拍。"),
            ("m00.rollcall.guidance.respond", "The square goes quiet. He waits.", "广场静了下来。他在等。"),
            ("m00.rollcall.choice.answer", "Answer: Here.", "应声：“在。”"),
            ("m00.rollcall.choice.silent", "Remain silent", "继续沉默"),
            ("m00.rollcall.choice.leave", "Leave the crowd", "离开人群"),
            ("m00.rollcall.title", "THE TWELFTH-YEAR ROLL CALL", "第十二年的点名"),
            ("m00.rollcall.continue", "Continue", "继续"),
            ("m00.meeting.opening", "Hot fish soup, pickles and two bowls of rice steam on the little table. Through the window you can see the back of the memorial. Nothing is carved there.\nHan Qiao sets a pair of chopsticks in front of you, perfectly straight.\nHan Qiao: 'Sit down and have something warm. ...You're not dead.'", "小桌上一碗鱼汤，一碟咸菜，两碗米饭，冒着气。窗外是石碑的背面，光秃秃的，什么也没刻。\n韩峤把一副筷子摆到你面前，摆得很正。\n韩峤：“坐下吃口热饭吧。……你没死。”"),
            ("m00.meeting.choice.reported_dead", "The battle report says I died.", "战报上写我死了。"),
            ("m00.meeting.choice.recognized", "You recognized me.", "你认出我了。"),
            ("m00.meeting.choice.where_shen_li", "Where is Shen Li?", "沈砾呢？"),
            ("m00.meeting.ransom_count", "He doesn't answer that. He just pushes the soup bowl toward you.\nHan Qiao: 'I knew some people were still alive. I've brought a few back.'\nYou: 'How many?'\nHan Qiao: 'Forty-one. Since the ceasefire.'\nHe says it fast, like a grain tally he runs through every day. Your hand is curled around your bowl; you hadn't noticed. His chopsticks pause, then go on.", "他没有接这句话，只是把汤碗往你这边推了推。\n韩峤：“我知道还有人活着。我接回过一些。”\n你：“多少？”\n韩峤：“四十一个。从停战到现在。”\n他说得很快，像在算粮。你的手护着碗，自己都没察觉。韩峤看见了，筷子停了一下，又接着夹菜。"),
            ("m00.meeting.follow_up.among_them", "You set down your chopsticks.\nYou: 'Was she among those forty-one?'", "你把筷子放下。\n你：“那四十一个人里，有她吗？”"),
            ("m00.meeting.follow_up.where_shen_li", "You set down your chopsticks.\nYou: 'Where is Shen Li?'", "你把筷子放下。\n你：“沈砾呢？”"),
            ("m00.meeting.response", "Han Qiao: 'She isn't on the list I have.'\nHe is quiet a while, as if choosing where to begin.\nHan Qiao: 'Word came from Red Salt a few days ago. Before the Jingwan summit, the mine owner Rus is moving his laborers, splitting them up and shipping them out. Do you want me to look into it, or should we find you a ship first?'", "韩峤：“不在我手里的名单里。”\n他停了一会儿，像是在选从哪一句开始说。\n韩峤：“前些天赤盐传回消息，矿主鲁斯在镜湾会盟前调动劳力，要把人拆散转运。你想让我去查，还是先想办法弄一条船？”"),
            ("m00.meeting.choice.bridge_broke", "The report says the enemy burned the bridge. But I remember the bridge broke first.", "战报说桥被敌军烧了。可我记得，桥是先断的。"),
            ("m00.meeting.choice.find_ship", "Find a ship first. I want to go to Red Salt.", "先弄船。我要去赤盐。"),
            ("m00.meeting.closing", "Han Qiao is still for a beat.\nHan Qiao: 'We'll talk about the ship at the harbor office tomorrow. Tonight, go see Aunt Jiang in West Lane. You left her as your emergency contact twelve years ago; she's been receiving the death benefits in your name ever since.'\nHe gets up to pour tea and stands with his back to you, waiting on water that hasn't boiled.\nHis ransom ledger lies open on the table under an empty bowl. On the last page your name has been inked out, written back in, and inked out again.\nThe kettle boils. Han Qiao doesn't turn around.", "韩峤停了一拍。\n韩峤：“船的事，明天来港务署谈。你今晚先去西巷看一眼姜婶——十二年前你留的紧急联系人是她，抚恤一直发在她手里。”\n他起身去倒茶，背对着你。水还没开，他就站在炉子边等。\n桌上，他的赎俘账册摊开着，压在一只空碗底下。最后一页，你的名字被墨涂过，涂了又写，写了又涂。\n炉子上的水开了。韩峤没有回头。"),
            // Han Qiao meeting view heading and button (tools/localization/strings/m00_meeting_view.json).
            ("m00.meeting.heading", "BEHIND THE MEMORIAL", "石碑后的小屋"),
            ("m00.meeting.continue", "Continue", "继续"),
            // Pause-menu text speed captions (RpgTextSpeed.Caption).
            // Source of truth: tools/localization/strings/m00_memorial_square.json.
            ("m00.memorial.chapter.title", "Your Name Carved in Stone", "你的名字刻在石头上"),
            ("m00.memorial.chapter.subtitle", "Twelve years later · Linchao Harbor Memorial Day", "十二年后 · 临潮港纪念日"),
            ("m00.memorial.opening", "Daytime. Linchao Harbor. The sea wind carries a vendor’s call for “hero sugar figures.” Children line up to touch the memorial; one patch of stone has been polished bright.", "白天。临潮港。海风里有人叫卖“英雄糖人”。孩子们排着队，摸石碑上刻的字，那一块已经摸得发亮。"),
            ("m00.memorial.nameplate.square_day", "Linchao Harbor · Memorial Day", "临潮港 · 纪念日"),
            ("m00.memorial.roll_call.caption", "Go to the stone for the roll call", "到碑前听点名"),
            ("m00.memorial.stage.forgot_line", "Xiaodou: “...the bridge...”", "小豆：“……桥……”"),
            ("m00.memorial.stage.crowd_laughs", "Someone in the crowd laughs. The child reddens.", "台下有人笑，孩子红了脸。"),
            ("m00.memorial.controls.fallback.move", "move", "移动"),
            ("m00.memorial.controls.fallback.interact", "Interact", "互动"),
            ("m00.memorial.controls.fallback.confirm", "confirm", "确认"),
            ("m00.memorial.objective.statue_near", "At the statue: interact to read the inscription.", "已到雕像旁：按互动键阅读碑文。"),
            ("m00.memorial.objective.statue_far", "Approach the statue and read the name carved in stone.", "走近石碑，看看刻在石头上的名字。"),
            ("m00.memorial.objective.old_woman_near", "Observe the old woman wiping the name beside the stone.", "观察石碑旁擦拭名字的老妇人。"),
            ("m00.memorial.objective.old_woman_far", "Approach the old woman beside the memorial stone.", "走近纪念碑旁擦拭名字的老妇人。"),
            ("m00.memorial.objective.stage_near", "At the stage: press interact to respond to Xiaodou’s forgotten line.", "已到高台旁：按互动键回应小豆忘掉的台词。"),
            ("m00.memorial.objective.stage_wait", "Wait a moment. Xiaodou is in the middle of her lines.", "稍等，台上的小豆正背着词。"),
            ("m00.memorial.objective.stage_far", "Approach the stage. Xiaodou is performing for the crowd.", "走近高台，小豆正在为人群表演。"),
            ("m00.memorial.statue.inscription", "The stone is warm from the sun. It reads:\n“The enemy burned the pontoon bridge. The Third Brigade held the bridgehead; all perished.”\nName after name below. Yours is there, cut deep, its edges worn round by children’s fingers.", "石头被太阳晒得温热。上面刻着：\n“敌军火攻浮桥，第三旅死守桥头，全员殉国。”\n下面一行行是名字。你的名字也在其中，刻得很深，边上被孩子的手指磨圆了。"),
            ("m00.memorial.statue.narration", "Beside the Third Brigade’s stone stands a statue. The you in stone is taller than you, and cleaner: chin up, cloak carved as if into the wind.", "第三旅的石碑旁立着一尊雕像。石头上的你比你高，比你干净，下巴抬着，披风被雕成迎风的样子。"),
            ("m00.memorial.nameplate.epitaph", "The memorial · the epitaph", "纪念碑 · 碑文"),
            ("m00.memorial.stage.loud_line", "Xiaodou (loudly): “While the bridge stands, so do I!”", "小豆（背得很响）：“桥在我在！”"),
            ("m00.memorial.old_woman.narration", "She is wiping “3rd Brigade, 1st Battalion, 3rd Squad · Hao Lie,” stroke by stroke, as if the name could hurt. Someone shoves past; she gives half a step without a word, then goes back to it.", "她擦的名字是“第三旅一营三班·郝烈”，一笔一画地擦，像是怕把字擦疼了。有人挤过来，她不争，只往旁边让了半步，等那人走了又继续擦。"),
            ("m00.memorial.nameplate.old_woman", "The old woman at the stone", "碑旁的老妇人"),
            ("m00.memorial.stage.stuck", "Xiaodou stands with her mouth open, the wooden sword held up. Someone laughs; she flushes and looks to the wings for a grown-up. No one gives her the line.", "小豆张着嘴，木刀举在半空。台下有人笑，孩子红了脸，眼睛往台边找大人，台边没有人提她。"),
            ("m00.memorial.nameplate.xiaodou", "Xiaodou · on the stage", "小豆 · 高台上"),
            ("m00.memorial.nameplate.statue_reaction", "You, at the memorial", "你，站在碑前"),
            ("m00.memorial.xiaodou.outcome.prompt", "You push two steps closer and say it low, toward the stage: “Who has spare rope?”\nXiaodou blinks at you. She doesn’t repeat it, but the sword comes down and the red fades. She nods, and finds the rest on her own.", "你往前挤了两步，压低声音朝台上说：“谁带了多余的绳子。”\n小豆愣了一下。她没有照着念，可是刀放下来了，脸也没那么红了。她冲你点点头，自己想起了后半段。"),
            ("m00.memorial.xiaodou.outcome.find_someone", "You skirt the stage and push out through the crowd to find someone. Behind you, the laughter hasn’t stopped.", "你绕开高台，从人群里挤出去，去找人。身后，台下的笑声还没停。"),
            ("m00.memorial.xiaodou.outcome.stay", "You stay where you are. On the stage, the child still holds the wooden sword up, looking to the wings.", "你留在原地。台上，孩子还举着木刀，眼睛往台边找。"),
            ("m00.memorial.roll_call.instruction", "The play breaks up and the crowd drifts to the stone. Han Qiao is reading the last page of names.", "小戏散场，人群往碑前聚拢。韩峤在念最后一页名单。"),
            ("m00.memorial.nameplate.square", "The memorial square", "纪念广场"),
            ("m00.memorial.pause.heading.confirm", "Return to title?", "返回标题界面？"),
            ("m00.memorial.pause.heading", "Paused", "已暂停"),
            ("m00.memorial.pause.message.confirm", "Unsaved progress in this scene will be lost.", "本场景尚未保存的进度将丢失。"),
            ("m00.memorial.pause.message", "Continue whenever you’re ready.", "准备好后可以继续。"),
            ("m00.memorial.pause.cancel", "Cancel", "取消"),
            ("m00.memorial.pause.continue", "Continue", "继续游戏"),
            ("m00.memorial.pause.confirm_return", "Confirm return", "确认返回"),
            ("m00.memorial.pause.return", "Return to title…", "返回标题界面…"),
            ("m00.memorial.pause.sound_off", "Sound effects: off", "音效：关闭"),
            ("m00.memorial.pause.sound_on", "Sound effects: on", "音效：开启"),
            ("m00.memorial.controls", "Move {0} / left stick · Interact {1} / Pad {2}", "移动 {0}／左摇杆 · 互动 {1}／手柄 {2}"),
            ("m00.memorial.statue.reaction.nose", "The nose is too straight.", "鼻子雕得太直了。"),
            ("m00.memorial.statue.reaction.cloak", "Who picked the cloak? I didn’t even have a blanket back then.", "谁给挑的披风？我那会儿连被子都没有。"),
            ("m00.memorial.statue.reaction.take_down", "Take it down.", "拆了吧。"),
            ("m00.memorial.statue.reaction.who_paid", "Who paid for this?", "这钱是谁捐的？"),
            ("m00.memorial.statue.aftermath.nose", "You: “The nose is too straight.”\nA sugar-figure seller glances back, doesn’t follow, and goes back to calling his wares.", "你：“鼻子雕得太直了。”\n旁边一个卖糖人的听见了，回头看你一眼，没听懂，又转回去吆喝。"),
            ("m00.memorial.statue.aftermath.cloak", "You: “Who picked the cloak? I didn’t even have a blanket back then.”\nA child in the queue looks up at the statue, then at you.", "你：“谁给挑的披风？我那会儿连被子都没有。”\n排队的孩子抬头看看雕像，又看看你。"),
            ("m00.memorial.statue.aftermath.take_down", "You: “Take it down.”\nThe sea wind carries it off. The children keep queuing to touch the stone.", "你：“拆了吧。”\n话被海风吹散了。孩子们还在排队摸碑。"),
            ("m00.memorial.statue.aftermath.who_paid", "You: “Who paid for this?”\nNobody answers. The sugar-figure seller only calls louder.", "你：“这钱是谁捐的？”\n没人回答。卖糖人吆喝得更响了。"),
            ("m00.memorial.xiaodou.choice.prompt", "Step forward and prompt: “Who has spare rope?”", "上前提词：“谁带了多余的绳子。”"),
            ("m00.memorial.xiaodou.choice.find_someone", "Turn away and go look for someone.", "绕开，去找人"),
            ("m00.memorial.xiaodou.choice.stay", "Stay where you are.", "留在原地"),
            // Source of truth: tools/localization/strings/settings_text_speed.json.
            ("settings.text_speed.slow", "Text speed: slow", "文字速度：慢"),
            ("settings.text_speed.normal", "Text speed: normal", "文字速度：中"),
            ("settings.text_speed.fast", "Text speed: fast", "文字速度：快"),
            ("settings.text_speed.instant", "Text speed: instant", "文字速度：立即"),
            // Pause-menu choice-outcome captions (RpgChoiceConsequences.Caption).
            // Source of truth: tools/localization/strings/settings_choice_consequences.json.
            ("settings.choice_consequences.hidden", "Choice outcomes: hidden", "选项后果：不显示"),
            ("settings.choice_consequences.shown", "Choice outcomes: shown", "选项后果：显示"),
            // M01 Qi Que warehouse briefing (M01DockBriefing, M01DockBriefingView).
            // Source of truth: tools/localization/strings/m01_dock_briefing.json.
            ("m01.dock.lead.official_dock", "Qi Que: \"One: borrow Han Qiao's dock. Big ship, official papers. The dock only honors the harbor seal. A restored living registration will do, and so will a stamped missing-return petition.\"", "祁雀：“第一条，借韩峤的船坞。船大，有官凭。船坞只认港务署的印：你恢复了活人户籍，自然能借；想按‘失踪归还’办，也得等那份文书盖了印。”"),
            ("m01.dock.lead.old_guard", "Qi Que: \"Two: Lu Jun's old guard, out on the tidal flats. He has escorts, and contacts inside the mine camp. His price: your ship flies the old Third Brigade flag where the whole strait can see it.\"", "祁雀：“第二条，去海边滩涂找陆钧的旧部。他有护卫，矿营里还有线人。条件是船上得公开挂第三旅旧军旗，满海峡都看得见。”"),
            ("m01.dock.lead.merchant_route", "Qi Que: \"Three: my quiet merchant route. Nobody looks twice at it, but it's a small ship, a dozen or so people a trip. And the crew's wages and the repairs still have to come from somewhere.\"", "祁雀：“第三条，走我的隐蔽商路，最不惹眼。可我的船小，一次只装得下十几个人。船工的薪水、修船的钱，照样得有人出。”"),
            ("m01.dock.opening", "Night, in the warehouse south of the docks. Sacks and crates are stacked to the beams; the air smells of tung oil and salt fish. A lamp swings overhead and every shadow moves.\nQi Que sits on a crate, drinking tea from a crooked clay cup with a handle like an ear. She glances up at you and doesn't get up.\nQi Que: \"Your debt didn't die with you.\"", "夜里，码头南侧货栈。麻袋和木箱堆到梁下，一股桐油和咸鱼的味道。梁上一盏灯晃着，满屋的影子都在动。\n祁雀坐在木箱上，端着一只歪嘴的粗陶杯喝茶，把手像一只耳朵。她抬头看你一眼，没有站起来。\n祁雀：“你欠我的钱可没跟着阵亡。”"),
            ("m01.dock.cake", "Qi Que sets down her cup and stops joking. She lets you tell the whole story of Shen Li left behind at Red Salt without a word, except that when you say \"split up and shipped off\", one finger taps her knee.\nShe opens her pastry box, picks out an osmanthus cake and hands it to you first.\nQi Que: \"Try the cake, it's fresh. As for the voyage, I've done the sums.\"\nYou've known her too long. When it's about money, or she's about to lie, she feeds you first. The surer she sounds about the sums, the less likely she's finished them.\nQi Que: \"I'm in. But fair warning: my hull still owes the shipyard for repairs, my crew want their wages, and I'm saving for a proper trading-house sign of my own. Friendship's friendship. My ship doesn't sail for free.\"", "祁雀放下茶杯，没再开玩笑。你把沈砾留在赤盐的事讲完，她一句话也没插，只在你说到“拆散转运”的时候，手指在膝盖上敲了一下。\n她打开点心匣子，拈起一块桂花糕，先递给你。\n祁雀：“先尝块糕，刚买的。——出海的事，我算过了。”\n你认识她太久了：她说到钱，或者要撒谎，总会先递吃的。她越肯定说“我算过了”，越可能根本没算完。\n祁雀：“我愿意出力。不过丑话说前头：船底还欠着船坞一笔修船钱，船工们等着发薪水，我还在攒钱立一块自己的远航商号招牌。友谊归友谊，我的船不能白跑。”"),
            ("m01.dock.routes.headline", "She hops off the crate and spreads the strait chart on the table, pinning one corner with her cup.\nQi Que: \"There are three ways to Red Salt right now. None of them is settled yet, so ask me about each. Turn any one down and there's another way, but you pay for it in room, secrecy, money or favors.\"", "她跳下木箱，在桌上摊开海峡图，用茶杯压住一个角。\n祁雀：“眼下你想去赤盐，有三条路。哪条都还没谈下来，你挨个问。拒绝哪一条都有别的法子，只是代价要落在容量、隐蔽、钱和人情上。”"),
            ("m01.dock.opening.reply.old_debt", "You still remember that old debt?", "十二年了，你还留着那笔烂账？"),
            ("m01.dock.opening.reply.ugly_cup", "That cup is uglier than the last one.", "你这杯子比以前那个还难看。"),
            ("m01.dock.opening.reply.need_ship", "Shen Li is at Red Salt. I need a ship.", "沈砾还在赤盐矿，我需要一条船。"),
            ("m01.dock.routes.ask.official_dock", "What about Han Qiao's dock?", "韩峤的船坞怎么说？"),
            ("m01.dock.routes.ask.old_guard", "And Lu Jun's old guard?", "陆钧的旧部呢？"),
            ("m01.dock.routes.ask.merchant_route", "What about your own route?", "你自己的商路呢？"),
            ("m01.dock.heading", "HARBOR · QI QUE'S WAREHOUSE", "临潮 · 祁雀的货栈"),
            ("m01.dock.action.take_cake", "Take the osmanthus cake", "接过桂花糕"),
            ("m01.dock.action.leave", "Thank her and step outside", "道声谢，走出货栈"),
            // M10 third world notice (tools/localization/strings/m10_world_notice.json).
            ("m10.notice.heading", "LINCHAO FERRY · A NEW NOTICE", "临潮渡口 · 新告示"),
            ("m10.notice.body", "Dawn. A new notice on the ferry board, the ink still wet.\nA call to arms. Across the top: While the bridge stands, so do I. Signed, Lu Jun.\nSomeone reads it aloud, slowly, the way people read names off the memorial.\nTwelve years ago you shouted something else on that bridge: \"Who has spare rope?\"", "清晨。渡口的告示栏上贴出一张新告示，墨还没干透。\n最上面四个大字：桥在我在。下面是征召的条款，落款是陆钧。\n早起赶船的人停下来。有人把那四个字念了一遍，念得很慢，像在念一块碑。\n十二年前，你在桥上喊的不是这句。你喊的是：谁带了多余的绳子。"),
            ("m10.notice.acknowledge", "Remember the words; sail for Jingwan", "记下这四个字，去镜湾"),
            // M01 West Lane iron box scene (M01WestLaneView).
            // Source of truth: tools/localization/strings/m01_west_lane.json.
            ("m01.west_lane.heading", "WEST LANE · THE IRON BOX", "西巷 · 铁盒"),
            ("m01.west_lane.at_door", "Dusk in West Lane. The eaves almost touch overhead, leaving a thin strip of red sky.\nAunt Jiang's house is at the far end. Coarse laundry turns slowly on the line; noodle soup with scallion and a little lard drifts from inside.\nYou stand at the door. You raise your hand, then lower it.", "傍晚，西巷。两边的屋檐几乎碰在一起，头顶只剩一条发红的天。\n巷子最里头是姜婶家。院里晒着洗净的粗布衣裳，屋里飘出面汤的味道，有葱，有一点猪油。\n你站在门前。手抬起来，又放下。"),
            ("m01.west_lane.action.knock", "Knock on the door", "上前敲门"),
            ("m01.west_lane.iron_box", "You knock three times. The rolling pin inside goes quiet.\nThe door opens. Aunt Jiang stands there, rolling pin still in hand, staring at your face for a long time.\nSlowly she bends and lays the rolling pin on the ground, gently, then goes inside and comes back with an iron box. She sets it on the stone table in the yard.\nXiaodou peeks out from behind the door, still in that too-long uniform, sleeves rolled three times.\nXiaodou: \"{0}\"\nAunt Jiang doesn't answer her. She wipes the lid with her apron and pushes the box toward you.", "你敲了三下。屋里的擀面声停了。\n门开了。姜婶手里还拿着擀面杖，看着你的脸，愣了很久。\n她慢慢弯下腰，把擀面杖轻轻放在地上，转身进屋，抱出一只铁盒，搁在院里的石桌上。\n小豆从门后探出头，身上还是那件太长的军服，袖子挽了三道。\n小豆（小声）：“{0}”\n姜婶没答她。她用围裙擦了擦铁盒的盖子，往你面前推了推。"),
            ("m01.west_lane.action.open_box", "Open the iron box", "打开铁盒"),
            ("m01.west_lane.pension", "The lid is rusty and squeaks as it opens. Inside are twelve years of pension slips, one bundle per year, tied with hemp string. Beside them, a small cloth purse pinned under a note in crooked, careful handwriting: \"To pay back if the person comes home.\"\nYou count it. What's in the box is nowhere near twelve years of payments.\nAunt Jiang: \"Twelve years the pension came to me. I raised Xiaodou on it and sent her to school. I put a little aside every month... it's still far short.\"\nAunt Jiang: \"Even if you don't ask for it, the office clerks will. Come back to life on paper and the pension stops that month, and they'll want the twelve years back by law. Xiaodou's school fees stop next month.\"\nAunt Jiang: \"If you're in a hurry to sail and save someone, take the cash for passage. If you'd rather stay in Linchao with no name, I'll keep a bowl of noodles for you. Your call.\"", "盒盖有点锈，掀起来吱了一声。里面是十二年的抚恤单据，一年一沓，用麻绳捆着。旁边一个小布包，压着一张字条，字写得歪：“万一人回来要还。”\n你数了数。盒子里的数，远远不够十二年发下来的总数。\n姜婶：“十二年，抚恤一直发到我手里。我用这笔钱养大了小豆，让她上了学堂。每个月留出一点搁在盒子里……只是还差得远。”\n姜婶：“这钱你不来要，官府的账房也得算。你要是公开了活人身份，抚恤当月停发，前十二年的还得按律追缴。小豆下个月的学堂费，就断了。”\n姜婶：“你要是急着出海救人，盒子里这点现钱拿去买船票；要是想留在临潮做个没有名字的活人，婶子给你留碗饭。你定。”"),
            ("m01.west_lane.choice.register", "I'll register. The debt is mine.", "用真名登记，追缴的账我扛"),
            ("m01.west_lane.choice.keep_unregistered", "Stay off the books; keep her fees", "暂不登记，钱留给小豆交学费"),
            ("m01.west_lane.choice.missing_return", "Leave the box; ask Han Qiao first", "铁盒先别动，去问“失踪归还”"),
            ("m01.west_lane.choice.leave", "I can't decide tonight.", "今晚定不了，改天再来"),
            ("m01.west_lane.action.warehouse", "Go to the warehouse", "去码头货栈"),
            ("m01.west_lane.outcome.register", "You: \"I'll register under my real name. The repayment is mine to carry. You two shouldn't answer for hiding me.\"\nAunt Jiang sighs and presses the iron box into your arms.\nAunt Jiang: \"Take it. Coming home alive beats a name carved in stone.\"", "你：“我用自己的真名去登记。追缴的账我来扛，不能让你们祖孙俩替我担欺瞒官府的罪名。”\n姜婶叹了口气，把铁盒塞进你怀里。\n姜婶：“拿去吧。人活着回来，比刻在石头上强。”"),
            ("m01.west_lane.outcome.keep_unregistered", "You close the box and push it back.\nYou: \"The one on the memorial is dead. Keep this for Xiaodou's school fees.\"\nAunt Jiang stares at you, eyes reddening.\nAunt Jiang: \"Then keep your hat brim low in the street. If the office ever proves it, the debt comes due all the same. And if you never register, Lord Han won't lend you a ship.\"", "你把铁盒合上，推了回去。\n你：“碑上那个人已经死了。这盒子你收好，留给小豆交学堂费。”\n姜婶愣了愣，眼圈发红。\n姜婶：“那你往后在街上走，把帽檐压低些。官府要是查实，这笔账还得算。你一直不去官署登记，韩大人那边的船也借不成。”"),
            ("m01.west_lane.outcome.public_witness_warning", "Aunt Jiang glances toward the mouth of the lane.\nAunt Jiang: \"So many heads turned in the square today. Be careful.\"", "姜婶（往巷口看了一眼）：“今天那么多人回过头，你当心点。”"),
            ("m01.west_lane.outcome.missing_return", "You rest your hand on the lid. You don't open it, and you don't push it back.\nYou: \"Leave the box for now. Tomorrow I'll talk to Han Qiao about changing my record to 'missing, returned', and settle the pension slowly as back pay.\"\nAunt Jiang: \"Words on official paper don't change that easily. Go that way and you'll need something to bargain with Lord Han first.\"\nEven as she says it, she closes the lid gently and tucks the note further in so the wind won't take it.\nAunt Jiang: \"The noodles are going soggy. Eat before you go.\"\nYou eat a bowl in the yard. Xiaodou sits on the doorstep watching you eat, watching your left hand guard the rim of the bowl. She doesn't ask, and you don't explain.", "你把手按在铁盒的盖子上，没有打开，也没有推回去。\n你：“先别动铁盒。明天我去找韩峤谈，看能不能改登记成‘失踪归还’，这笔抚恤当成迟到的补偿，慢慢清算。”\n姜婶：“官面上的字哪那么容易改？你要走这条路，怕是得先拿到能跟韩大人讲条件的把柄。”\n她嘴上这么说，手却把盒盖轻轻合上，又把那张字条往里塞了塞，免得被风吹走。\n姜婶：“面要坨了。吃了再走。”\n你在院里吃了一碗面。小豆坐在门槛上，一直看你吃，看你左手护着碗沿。她没问，你也没解释。"),
            ("m01.west_lane.outcome.leave", "You stand up without touching the iron box.\nAunt Jiang: \"If you can't decide, go and sleep on it. The box isn't going anywhere.\"\nWhen you step out of the yard, Xiaodou is still holding the door frame, watching you.", "你站起身，没有碰那只铁盒。\n姜婶：“想不好，就先回去睡一觉。盒子在这儿，跑不了。”\n你走出院门的时候，小豆还扒着门框看你。"),
            // Xiaodou's greeting inside the West Lane iron-box page (M01HomecomingResponse).
            // Source of truth: tools/localization/strings/m01_xiaodou_greeting.json.
            ("m01.xiaodou_greeting.answered", "Grandma... is this the person who answered the roll call in the square today?", "奶奶……这就是今天在广场上应声的那个人？"),
            ("m01.xiaodou_greeting.prompted", "Grandma... is this the person who prompted my lines from below the stage today?", "奶奶……这就是今天在台下帮我提词的那个人？"),
            ("m01.xiaodou_greeting.unknown", "Grandma... is this person really here?", "奶奶……这人是真的吗？"),
            // M02 harbor office desk with Han Qiao (M02HarborDeskDialogue, M02HarborDeskView).
            // Source of truth: tools/localization/strings/m02_harbor_desk.json.
            ("m02.harbor_desk.opening", "Outside, a queue fills the corridor; thumbnail marks score the tide table on the wall.\nHan Qiao is at his abacus. Without getting up, he slides a ransom warrant from Jingwan across the desk.\nRus of the Red Salt mines is relabeling prisoners as bonded laborers, to split them up and ship them off before the inspection ship arrives.\nIn the margin, Yi Lei of Jingwan has noted that she can open a lawful landing window but cannot command private escorts.\nHan Qiao: \"Thirty people, four days of flour. That alone keeps me counting. There's one ship in the dock fit to sail, but the dock only takes papers this office has stamped.\"\nHan Qiao: \"I can't vouch for everyone. I can vouch for the first ship.\"", "长廊上排着办事的人：卖鱼的，领粮的，来问船期的。\n墙上贴着一张潮汐表，被人用指甲划出一道一道的记号。\n韩峤坐在桌后，一手压着粮册，一手拨算盘。见你进来，他没起身，从粮册底下抽出一份镜湾赎人文书，推到桌角，转过来让你看。\n纸角盖着两三个印。文书上说，赤盐矿主鲁斯正把部分战俘转记成“债工”，准备赶在监察船到达之前拆散转运。\n页边一行小字，是镜湾监察官伊蕾的批注：她能提供合法登岛的窗口，命令不了私人押运队。\n韩峤：“一船三十个人，单是备四天的面，就够我算一阵。船坞里有一条能用的船，可船坞只认港务署盖过印的身份文书。”\n韩峤：“我不能替所有人担保。我能替第一条船担保。”"),
            ("m02.harbor_desk.list_unmatched", "\nHan Qiao: \"Half the names on that list, I can't match.\"", "\n韩峤：“名单上的人，有一半我对不上。”"),
            ("m02.harbor_desk.intro.stamped", "\nThe seal on your registration petition is still wet.", "\n你那份恢复户籍的呈文上，印泥还没干透。"),
            ("m02.harbor_desk.intro.carrying_petition", "\nYour petition to restore your registration is still inside your coat, made out in your real name.", "\n恢复户籍的呈文还揣在你怀里，名字是用真名写的。"),
            ("m02.harbor_desk.intro.kept_unregistered", "\nYou tell him you promised Aunt Jiang to stay off the register for now.\nHan Qiao puts the dock papers back where they were.\nHan Qiao: \"Then I won't send word to the dock yet. You can still ask about a merchant ship, or an escort from the old brigade.\"", "\n你告诉他，你答应过姜婶，暂不登记。\n韩峤把船坞的文书放回原处。\n韩峤：“那我先不给船坞发话。商船和旧部的护卫，你都还可以问。”"),
            ("m02.harbor_desk.intro.undecided", "\n\"What if I'd rather not go public with a dead man's name just yet?\"\nHan Qiao pushes the abacus aside and studies you a moment.\nHan Qiao: \"You can file a missing-return petition with me now. To sign it I need grounds: something I can annotate, or you checking a transfer list for me. Once it bears my seal, the dock will take it.\"\nHan Qiao: \"Half the names on that list, I can't match. Check them for me, check them right, and your petition gets easier.\"", "\n“要是我现在不想公开战死者的真名呢？”\n韩峤把算盘推到一边，看了你一会儿。\n韩峤：“申请我可以先收。你得给我一个批注的凭据，或者替我核一份移交名册。等我盖了印，船坞也认这份文书。”\n韩峤：“名单上的人，有一半我对不上。你替我核，核得准，申请的事就好说。”"),
            ("m02.harbor_desk.result.present_registration", "You lay the petition on his desk. \"I'm registering under my real name. Aunt Jiang's pension account is mine to carry.\"\nHan Qiao looks at you a moment, then presses his seal onto the petition.\nHan Qiao: \"Good. The first ship at the official dock is yours to fit out. Where she sails is your call.\"", "你把呈文放到他桌上：“我决定用真名登记。姜婶那边的抚恤账，我来担。”\n韩峤看了你一眼，提起印，在呈文上按下去。\n韩峤：“好。官船坞的第一条船给你备着。船往哪儿开，你自己定。”"),
            ("m02.harbor_desk.result.qi_que_ship", "You tell him Qi Que has a ship, and she has already run the numbers.\nHan Qiao glances up and drums his fingers on the desk.\nHan Qiao: \"Qi Que's ship loan falls due on the fifth of next month. Her ship is still mortgaged to this office, and I keep that account. She didn't tell you?\"\nYou say nothing. She didn't.", "你说祁雀有条船，而且她已经算过了。\n韩峤抬头看了你一眼，手指在算盘边上敲了敲。\n韩峤：“祁雀的船贷，下个月初五到期。船还押在港务署，债权是我管的账。她没跟你说？”\n你没说话。她没告诉你。"),
            ("m02.harbor_desk.result.lu_jun_escort", "You mention that Lu Jun's people are looking for you too, offering an escort.\nHan Qiao: \"Lu Jun's old soldiers? They can fight, and they have contacts inside the mine camps.\"\nHan Qiao: \"But they'll want the Third Brigade flag flying, in the open. Once that flag goes up, it isn't only you and me who see it. Weigh that.\"", "你说陆钧的人也在找你，说能出护卫。\n韩峤：“陆钧的旧部？刀是真能使，矿营里也有他们的线人。”\n韩峤：“可他们要明着挂第三旅的旧军旗。旗子一升，看见的就不只是你我了。你自己掂量。”"),
            ("m02.harbor_desk.result.transfer_list", "You pick up the warrant, fold it, and tuck it inside your coat.\nHan Qiao: \"Yi Lei can open a landing window, but the private escorts don't answer to her. Get the names right and we can buy those people back.\"\nHan Qiao: \"Check it right, and the rest gets easier.\"", "你把那份赎人文书拿起来，折好，揣进怀里。\n韩峤：“伊蕾能开登岛的窗口，私人押运队可不听她的。名字核对了，人才赎得回来。”\n韩峤：“你替我核，核得准，别的事都好说。”"),
            ("m02.harbor_desk.title", "HARBOR OFFICE · SHIPS AND DEBTS", "临潮港务署 · 船坞与旧账"),
            ("m02.harbor_desk.action.present_petition", "Present your real-name petition", "递上恢复户籍的呈文"),
            ("m02.harbor_desk.action.qi_que_ship", "\"Qi Que says she has a ship.\"", "“祁雀说她有条船。”"),
            ("m02.harbor_desk.action.lu_jun_escort", "\"Lu Jun's men offer an escort.\"", "“陆钧的人说能出护卫。”"),
            ("m02.harbor_desk.action.transfer_list", "Agree to check the transfer list", "答应替他核移交名单"),
            ("m02.harbor_desk.action.discussed", " (discussed)", "（已谈）"),
            ("m02.harbor_desk.leave", "Leave the harbor office", "离开港务署"),
            ("m02.missing_return.declined", "The front hall has emptied; only Han Qiao's lamp is still lit.\nHe looks up from the grain ledger, sees it is you, and looks back down.\nHan Qiao: \"You've made up your own mind about your papers. I won't change that for you. It's dark. Go and get some rest.\"", "前厅的人散尽了，只有韩峤屋里还亮着灯。\n他从粮册上抬起眼，见是你，又低下头去。\n韩峤：“户籍的事，你自己拿了主意，我这儿不替你改。天黑了，早些回去歇着。”"),
            ("m02.missing_return.approved", "He writes a line on the petition and stamps it. The seal paste is red, and he presses down hard.\nHan Qiao: \"The sum stays on the harbor ledger for now. Aunt Jiang's twelve years of pension, we settle in full around the summit.\"\nHan Qiao: \"Show it at the official dock and they'll fit out a ship for you.\"", "他在申请上写了一行字，盖了印。印泥是红的，按得很重。\n韩峤：“这笔数先挂在港务署的账上。姜婶这十二年的抚恤，等会盟前后再一并清算。”\n韩峤：“拿给船坞看，他们就给你备船。”"),
            ("m02.missing_return.no_grounds", "You hand him the petition. \"Register me as missing-return. Aunt Jiang's twelve years of pension can be settled bit by bit.\"\nHan Qiao slides it under his paperweight and leaves the brush where it lies.\nHan Qiao: \"I'll keep it on file until the time is right. No grounds I can annotate, and you haven't agreed to check the list. What would I sign it on?\"", "你把申请递过去：“把我登记为失踪归还。姜婶那十二年的抚恤，慢慢清算。”\n韩峤把申请压在镇纸底下，没有提笔。\n韩峤：“申请我收着，等条件成熟再说。没有能批注的凭据，名单你也没答应替我核，我拿什么批？”"),
            ("m02.missing_return.report_draft", "You lay the copy of the battle report draft on his desk, open, the signature facing him. \"Register me as missing-return. Aunt Jiang's twelve years of pension can be settled bit by bit, as late compensation.\"\nHan Qiao looks down and sees his own name.\nHe doesn't pick the page up, and he doesn't push it away. The room is so quiet you can hear the tide climbing the stone steps outside, one step at a time.\nHe is silent a moment, longer than you expected.\nHan Qiao: \"...Very well.\"", "你把战报底稿的副本放在桌上，摊开，署名朝着他：“把我登记为失踪归还。姜婶那十二年的抚恤，作为迟到的补偿，慢慢清算。”\n韩峤低头，看见自己的署名。\n他没有去拿那张纸，也没有把它推开。屋里很静，能听见外面的潮水一层一层往石阶上爬。\n他沉默了片刻，片刻比你想的长。\n韩峤：“……可以。”"),
            ("m02.missing_return.list_check", "You hand him the petition. \"Register me as missing-return. Aunt Jiang's twelve years of pension can be settled bit by bit.\"\nHan Qiao opens the transfer list he showed you earlier and lays it beside the petition.\nHan Qiao: \"Then I'm counting on you to check that list.\"\nHe studies you a moment, then wets his brush.", "你把申请递过去：“把我登记为失踪归还。姜婶那十二年的抚恤，慢慢清算。”\n韩峤翻开先前给你看的那份移交名册，按在申请旁边。\n韩峤：“那份名单就托你核了。”\n他看了你一会儿，把笔蘸饱了墨。"),
            ("m02.missing_return.arrival", "It is dark now. The corridor has nearly emptied; only Han Qiao's room is still lit.", "天已经暗了。长廊上的人散得差不多，只有韩峤的屋里还亮着灯。"),
            ("m02.missing_return.carried.report_draft", "\nThe copy of the battle report draft is inside your coat; its corner presses against your chest.", "\n战报底稿的副本揣在你怀里，纸角硌着胸口。"),
            ("m02.missing_return.carried.warrant", "\nThe ransom warrant is still folded inside your coat.", "\n那份赎人文书还折在你怀里。"),
            ("m02.missing_return.carried.empty_handed", "\nYou come empty-handed, with only something to say.", "\n你两手空空，只带着一句话来。"),
            ("m02.missing_return.han_qiao_looks_up", "\nHan Qiao looks up from the grain ledger.\nHan Qiao: \"This late? What is it?\"", "\n韩峤从粮册上抬起头。\n韩峤：“这么晚了，还有事？”"),
            ("m02.missing_return.title", "HARBOR OFFICE · THE LIT WINDOW", "港务署前厅 · 亮着的灯"),
            ("m02.missing_return.request", "\"Register me as missing-return.\"", "“把我登记为失踪归还。”"),
            ("m02.missing_return.stamp", "Watch him sign and stamp", "看他批注、盖印"),
            ("m02.missing_return.leave", "Leave the harbor office", "离开港务署"),
            ("m02.bridge_inquiry.intro.ferry_warehouse", "The ferry warehouse sits right on the water, its timber walls black with damp.\nThe old bridge keeper sits on the step, a worn blanket over his knees, ropes soaking in an iron pail at his feet. That night he crossed the river with the retreat; when the water dropped he fished a length of the Whitewater cable out downstream, and he has kept it here ever since.\nOld keeper: \"It's all in there. Twelve years, and hardly anyone's come to look.\"\nThe hinge creaks. Dust turns slowly in the light. At the very back a thick cable lies coiled on a rack, like a sleeping snake.", "临潮渡口仓库挨着水，木墙被潮气泡得发黑。\n守桥老人坐在门口石阶上，膝上搭着一条旧毯子，脚边的铁桶里泡着几根缆绳。那一夜他随撤走的人过了河，水退后从下游捞起一截白水渡的断缆，一直留在这间仓库里。\n守桥老人（拿钥匙开门）：“都在里头了。十二年没几个人来翻过。”\n门轴吱呀一声。灰在光柱里慢慢转。最里面，一截粗缆盘在木架上，像一条睡着的蛇。"),
            ("m02.bridge_inquiry.intro.harbor_archive", "The old archive is a side room behind the office, its window half nailed shut.\nShelves climb to the rafters, files stacked by year. The old clerk hands you the lamp and settles by the door to doze.", "港务署旧档案室在署后的偏房，窗户钉死了一半。\n架子一直顶到房梁，卷宗按年份码着。管档案的老吏把灯交给你，自己坐到门口打起盹来。"),
            ("m02.bridge_inquiry.intro.finished", "The lamp wick has burned low. By the door the old clerk yawns, his ring of keys in hand, waiting for you.", "灯芯烧短了一截。门口的老吏打了个哈欠，攥着钥匙串等你出来。"),
            ("m02.bridge_inquiry.clue.clean_cable_cut", "You crouch and pull the cable end into the light. Hemp and wire are twisted together, the break facing you.\nThe cut is straight and unscorched; every strand ends at the same place. A heavy engineer's blade, by the look of it.\nYou remember someone crouched by a bollard, tossing you a cut-off end. Frayed or burned, a rope always breaks ragged. Only a blade leaves it flat.\nYour hand rests on the cable a while.", "你蹲下身，把缆头拉到光底下。麻和铁丝绞在一起，断口朝着你。\n切面平直，没有焦痕，每一股麻丝都齐齐断在同一个地方。像是重型工兵刀留下的。\n你想起一个人蹲在缆桩边，把切下来的那截扔给你看。磨断的、烧断的，口子都是毛的。只有刀切的口子是平的。\n你的手在缆头上停了一会儿。"),
            ("m02.bridge_inquiry.clue.ferryman_log", "The old man drags a wooden box from under the rack. Inside is a mildewed logbook, its cover stitched with twine.\nYou leaf back to that winter night twelve years ago. The page holds a single line, the ink darker than the rest:\n'Third watch. Engineers. Carrying the commander's order.'", "老人从架子底下拖出一只木匣，里面是一本发霉的记录册，封皮用麻绳缝过。\n你一页一页往前翻，翻到十二年前冬月的那一夜。那一页上只有一行旧字，墨色比别的页深：\n“三更，工兵队，持总帅令。”"),
            ("m02.bridge_inquiry.clue.third_bell_signal", "You ask him about the three bells that night.\nThe old man doesn't answer at once. He watches the water past the door, where an empty boat knocks softly against its post.\nOld keeper: \"Those bells weren't telling the hour. They were the engineers' signal. When the third bell fell, the blades came down at the bridgehead.\"\nOld keeper: \"That was no enemy fire. Somebody planned to cut that bridge.\"\nYou weren't counting. But your fingers tapped your knee three times.", "你问他，那天夜里的三声钟是怎么回事。\n老人没有马上回答。他看着门外的水面，一只空船在桩上轻轻地碰。\n守桥老人：“那夜的三声钟不是报时，是工兵队的信号。第三声钟一落，桥头那边刀就下去了。”\n守桥老人：“这不是敌军火攻，是有计划的断桥。”\n你没有数。可你的手指在膝盖上动了三下。"),
            ("m02.bridge_inquiry.clue.war_report_draft", "You work back through the years. The shelf for twelve years ago is the fullest, its pages curled from handling. Under a stack of pension rolls you find a copy of the Whitewater battle report draft.\n'Enemy fire took the pontoon bridge. The Third Brigade held the bridgehead and fell to the last man.' Word for word what is carved on the memorial. But the page has been scraped in places and written over.\nThe lower right corner bears Han Qiao's signature.\nYou fold the copy and tuck it inside your coat.", "你顺着年份往回找。十二年前那一格最满，纸被翻得起了卷。在一沓抚恤名册底下，你翻到了白水渡战报的底稿副本。\n“敌军火攻浮桥，第三旅死守桥头，全员殉国。”和石碑上一字不差。可这一页有几处刮过纸，又重新写上。\n右下角的署名是：韩峤。\n你把副本叠好，揣进怀里。"),
            ("m02.bridge_inquiry.title", "WHITEWATER · THE BROKEN BRIDGE", "白水渡 · 断桥旧证"),
            ("m02.bridge_inquiry.action.examine_cable", "Examine the severed cable", "检查那截断缆"),
            ("m02.bridge_inquiry.action.read_log", "Read the keeper's old log", "翻看老人的记录册"),
            ("m02.bridge_inquiry.action.ask_bells", "\"What did the bells mean?\"", "“那夜的三声钟是怎么回事？”"),
            ("m02.bridge_inquiry.action.seen", " (seen)", "（已查）"),
            ("m02.bridge_inquiry.action.read_draft", "Read the draft battle report", "调阅战报底稿"),
            ("m02.bridge_inquiry.continue.walk_to_archive", "Walk to the harbor archive", "去港务署旧档案室"),
            ("m02.bridge_inquiry.continue.to_archive", "Continue to the harbor archive", "继续到港务署旧档案室"),
            ("m02.bridge_inquiry.continue.leave_archive", "Leave the archive", "离开档案室"),
            ("m02.bridge_inquiry.continue.complete", "Inquiry complete", "调查结束"),
            ("m02.qi_que_night.at_warehouse", "Night at the dock warehouse. Crates are stacked to the rafters, and the air smells of tung oil.\nQi Que is about to offer another osmanthus cake; she is already lifting one from the box for you.", "夜里，码头货栈。木箱一直码到房梁，空气里有股桐油味。\n祁雀正从点心匣里拈出一块桂花糕，要再递给你。"),
            ("m02.qi_que_night.confronting_debt", "You don't take it. You bring up the loan on Han Qiao's books.\nHer hand stops in midair.\nQi Que: \"...Han Qiao and his big mouth. Yes. My ship is still mortgaged, and he keeps the account.\"\nQi Que: \"I didn't tell you because if you knew I hadn't even cleared the deed, you'd think I'd drag you down and go find someone else.\"", "你没接。你提起韩峤手里的船贷。\n祁雀（手停在半空）：“……韩峤那个嘴快的。是，船还押在他管的账下。”\n祁雀（叹了口气）：“我没告诉你，是怕你知道我连船契都没赎干净，嫌我拖后腿，去找别人。”"),
            ("m02.qi_que_night.offering_cake.after_debt", "She puts the cake back in the box, thinks about it, takes it out again and bites it herself.\nShe spreads a sea chart over a crate and pins two corners with a pair of ugly cups.\nQi Que: \"I said I'd help you get to Red Salt. I meant it.\"", "她把那块桂花糕放回匣子里，想了想，又拿出来，自己咬了一口。\n她把海图摊在木箱上，用两只丑杯子压住两角。\n祁雀：“我说过要帮你去赤盐，这话算数。”"),
            ("m02.qi_que_night.offering_cake", "Qi Que presses the cake into your hand and spreads a sea chart over a crate, pinning two corners with a pair of ugly cups.\nQi Que: \"I said I'd help you get to Red Salt. I meant it.\"", "祁雀把桂花糕塞进你手里，直接把海图摊在木箱上，用两只丑杯子压住两角。\n祁雀：“我说过要帮你去赤盐，这话算数。”"),
            ("m02.qi_que_night.reviewing_chart", "Her fingertip rests on Red Salt on the chart; she doesn't look up.\nQi Que: \"Go see Lu Jun on the coast, or take a turn around town. Once you've made up your mind which way we go, come find me at the dock.\"", "她的指尖按在海图上赤盐那个点，没抬头。\n祁雀：“你去海边见见陆钧，或者去镇上转转。等你想好走哪条渠道，随时来码头找我。”"),
            ("m02.qi_que_night.finished", "At the door you look back.\nShe is bent over the chart, a finger tracing back and forth over Red Salt, muttering, like someone working a sum that will never balance.", "你走到门口，回头看她。\n她正对着海图，手指在赤盐那个点上来回地划，嘴里念念有词，像是在算一笔怎么也算不平的账。"),
            ("m02.qi_que_night.title", "DOCK WAREHOUSE · QI QUE'S PROMISE", "码头货栈 · 祁雀的实话"),
            ("m02.qi_que_night.action.ask_about_loan", "Don't take it; ask about the loan", "不接，提起船贷"),
            ("m02.qi_que_night.action.go_over", "Go over to her", "走到她身边"),
            ("m02.qi_que_night.action.hear_her_out", "Hear her out", "听她说完"),
            ("m02.qi_que_night.action.look_at_chart", "Look at her chart", "看她摊开海图"),
            ("m02.qi_que_night.action.take_cake", "Take the cake and see the chart", "接下桂花糕，看海图"),
            ("m02.qi_que_night.action.say_goodnight", "Say goodnight; go see Lu Jun", "道声晚安，去海边见陆钧"),
            ("m02.harbor_visit.clue.clean_cable_cut", "Cut mooring cable", "断缆切口"),
            ("m02.harbor_visit.clue.ferryman_log", "Old bridge log", "守桥旧记录"),
            ("m02.harbor_visit.clue.third_bell_signal", "Third-bell signal", "三声钟信号"),
            ("m02.harbor_visit.clue.war_report_draft", "War report draft", "战报草稿"),
            ("m03.lu_jun.choice.opening.0", "I came to ask about the bridge.", "我来问桥。"),
            ("m03.lu_jun.choice.opening.1", "One of those names is mine.", "你念的那些名字，有我的。"),
            ("m03.lu_jun.choice.opening.2", "I need a ship.", "我需要一条船。"),
            ("m03.lu_jun.choice.confession.0", "You should have told them.", "你该说的。"),
            ("m03.lu_jun.choice.confession.1", "You chose for them.", "你替他们决定了。"),
            ("m03.lu_jun.choice.confession.2", "(Say nothing)", "（沉默）"),
            ("m03.lu_jun.choice.secrecy.0", "I won't tell them.", "我不会告诉他们。"),
            ("m03.lu_jun.choice.secrecy.1", "I haven't decided.", "我还没决定。"),
            ("m03.lu_jun.choice.secrecy.2", "I can't promise that.", "我不能答应你。"),
            ("m03.lu_jun.choice.voyage.0", "Fly his flag; take his escort", "挂旧军旗，接他的护卫"),
            ("m03.lu_jun.choice.voyage.1", "Decline; take Qi Que's small ship", "谢绝旗号，走祁雀的小船"),
            ("m03.lu_jun.choice.voyage.2", "Han Qiao's ship (requires stamp)", "坐韩峤的官船（须已盖印）"),
            ("m03.lu_jun.choice.voyage.3", "Charts + official ship (requires stamp)", "只拿潮道图，配官船（须已盖印）"),
            ("m03.lu_jun.choice.voyage.4", "Charts only; find a civilian boat", "只拿潮道图，另找民船"),
            ("m03.lu_jun.mine_informant", "In a ragged tent at the edge of camp, the mine informant spreads a hand-drawn tide chart. Charcoal marks the reefs, and a stony beach that only shows at low tide.\nInformant: \"Land there and even a civilian boat gets through. For that hour of low water, nobody guards the stones.\"\nYou copy the chart and write the guard-change times he gives you on the back.\nInformant: \"A chart's a chart, not a ship. The boat, the berths, the papers, you sort those out at the dock.\"", "营地边上一顶破帐篷里，矿区线人摊开一张手画的潮道图，用炭条标出几处暗礁，和一处退潮才露出的石滩。\n线人：“从这儿上岸，民船也走得通。退潮那一个时辰，石滩上没人守。”\n你把图抄了一份，又把他说的换班时辰记在背面。\n线人：“图归图，船归船。船、铺位、登记，你还得到码头上一样样落实。”"),
            ("m03.lu_jun.roll_call.0", "Dusk on the tidal flats. Under two hundred old soldiers stand in rank in fishermen's and porters' clothes, a faded strip of blue at every cuff.\nLu Jun pays a one-legged veteran's doctor's bill without reading the IOU, naming the man's family as he counts: wife, two sons, a granddaughter just walking.\nA veteran smelling of wood shavings leaves a purse on a crate. \"For the brothers. I won't wear the uniform again.\"\nLu Jun: \"Mind how you go.\"", "傍晚，滩涂。不到两百个旧兵列着队，穿的是渔夫的短褂、脚夫的坎肩，袖口都缝着同一条洗白的蓝布。\n木桌边，陆钧替缺腿的老兵付医费。他没看欠条，一边数钱，一边念出老兵全家的名字：老伴、两个儿子、刚会走路的孙女。\n一个身上带着刨花味的旧兵把钱袋放在木箱上，低声说：“给弟兄们的。军服……我不穿了。”\n陆钧：“路上慢点。”"),
            ("m03.lu_jun.roll_call.1", "Night comes down. Back at the front of the ranks, Lu Jun opens an old roll, its spine bound in cloth. He doesn't look down. He remembers.\nLu Jun: \"Third Brigade, First Battalion. Zhao Defu.\"\nA voice: \"Here.\"\nLu Jun: \"Qian Mancang.\"\nNo one answers. He waits a beat.", "天色暗下来。陆钧回到队前，翻开一本书脊缠着布条的旧册子。他没有低头看。他记得。\n陆钧：“第三旅，一营。赵得福。”\n有人：“在。”\n陆钧：“钱满仓。”\n没有人答。他停了一拍。"),
            ("m03.lu_jun.roll_call.2", "Lu Jun: \"Qian Mancang.\"\nStill no answer. Far out, a wave turns over.", "陆钧：“钱满仓。”\n还是没有人答。远处，海浪翻了一下。"),
            ("m03.lu_jun.roll_call.3", "Lu Jun: \"Qian Mancang.\"\nThree times. No answer. He touches the page lightly, doesn't strike the name, and reads the next.\nThe veteran beside you lowers his voice.\nVeteran: \"He reads thirty names a night, living or dead. The whole book takes thirty-seven nights. He's been through it more than once.\"", "陆钧：“钱满仓。”\n三遍。没有人答。他在册子上轻轻点了一下，没有划，接着念下一个。\n你旁边的老兵压低了声音。\n老兵：“每晚三十个，不论生死。念完一整本要三十七个晚上。他念了好几遍了。”"),
            ("m03.lu_jun.opening", "The roll call ends and the ranks break up, some to bring in the nets, some to light the fires. Lu Jun closes the book, winds the cloth back around it, and walks over to you.\nLu Jun: \"You came sooner than I expected.\"", "点名结束，队散了。有人去收网，有人去生火。陆钧把册子合上，用布条重新缠好，朝你走来。\n陆钧：“你来得比我预想的早。”"),
            ("m03.lu_jun.confession", "Lu Jun: \"Ask.\"\nYou: \"Who cut the bridge?\"\nLu Jun: \"The marshal's order. Third watch. The engineers.\"\nHe doesn't look away.\nLu Jun: \"That night my orders came. The Third Brigade was to hold its ground. The bridge would go at the third watch, and no one could be told. I commanded the brigade. I obeyed.\"\nLu Jun: \"Fourteen thousand on this side, eleven hundred on the other. If I'd told them, the line would have broken in the dark before dawn, and eleven hundred would have died in it. I kept quiet, and come dawn there were still men alive to line up and surrender.\"\nLu Jun: \"I traded their ignorance for their lives.\"\nThe sea wind lifts the blue cloth at his cuff.\nLu Jun: \"I haven't slept well in twelve years.\"", "陆钧：“你问。”\n你：“桥是谁断的？”\n陆钧：“总帅令。三更。工兵队。”\n他没有躲开你的眼睛。\n陆钧：“那天晚上我接到命令，第三旅不撤。三更断桥，不能告诉任何人。我是旅正，我接了。”\n陆钧：“桥这头一万四千，桥那头一千一百。我说了，防线天亮前就会散在黑里，一千一百人死在黑里。我没说，天亮以后，还有人排队投降。”\n陆钧：“我用他们的不知道，换了他们的命。”\n海风把他袖口的蓝布吹了起来。\n陆钧：“这个选择，我十二年没睡好。”"),
            ("m03.lu_jun.reaction.should_have_told", "Lu Jun: \"Yes. I think it every night. If I tell them now, they'll ask why I waited, and I have no answer.\"", "陆钧：“对。我每晚都在想这句话。你让我现在去说，他们会问我，为什么现在才说，我答不上来。”"),
            ("m03.lu_jun.reaction.chose_for_them", "Lu Jun: \"Yes.\"\nHe stops. Someone in the distance calls that supper's ready; he doesn't turn around.\nLu Jun: \"I'm still deciding for them. You saw that.\"", "陆钧：“是。”\n他停了一下。远处有人在喊开饭，他没有回头。\n陆钧：“我到现在还在替他们决定，你看出来了。”"),
            ("m03.lu_jun.reaction.silent", "You say nothing. He waits a long time without speaking, and without pressing you.", "你没有说话。他等了很久，没有开口，也没有催你。"),
            ("m03.lu_jun.secrecy_request", "\nA fire catches nearby; someone is boiling fish. Lu Jun stands with his back to the light, his face in shadow.\nLu Jun: \"I have something to ask of you. Their families believe their sons died heroes, holding the bridge. Take that away and they have nothing left.\"\nLu Jun: \"Please don't tell them.\"", "\n火堆在不远处烧起来了，有人在锅里煮鱼。陆钧背对着火光，脸在暗处。\n陆钧：“有件事，我想请你。他们的家人，以为自己的儿子是死守桥头的英雄。你拿走这个，他们什么都不剩。”\n陆钧：“别告诉他们。”"),
            ("m03.lu_jun.farewell.promise", "Lu Jun: \"Thank you.\"\nA pause.\nLu Jun: \"You owe me nothing.\"", "陆钧：“谢谢。”\n他停了一下。\n陆钧：“你什么也不欠我。”"),
            ("m03.lu_jun.farewell.undecided", "Lu Jun: \"All right. Tell me when you decide. I won't stop you.\"\nHe tucks the book under his arm, as if that matter is settled.", "陆钧：“好。决定了告诉我一声。我不拦你。”\n他把册子夹在胳膊底下，像是这件事已经谈完了。"),
            ("m03.lu_jun.farewell.refuse", "Lu Jun: \"Then I won't stop you either.\"\nHe holds the book out so you can see it.\nLu Jun: \"If you decide to tell them, think first how many people stand behind every name.\"", "陆钧：“那我也不拦你。”\n他把册子递过来，让你看了一眼。\n陆钧：“如果你决定说，先想想每一个名字后面站着几个人。”"),
            ("m03.lu_jun.preface.find_my_name", "Lu Jun opens the book to your name.\nLu Jun: \"I never struck it out. If you want it struck, you'll have to say so yourself.\"\nHe leaves the book open at that page.", "陆钧把册子翻到你的名字。\n陆钧：“我没划。你要我划，也得你自己说。”\n他让册子停在那一页。"),
            ("m03.lu_jun.preface.need_a_ship", "Lu Jun runs a fingertip along the tideway chart.\nLu Jun: \"I have people who know this channel. If you want my escorts, here are the terms up front. The old business can wait until you want to ask.\"", "陆钧用指尖在潮道图上划了一道。\n陆钧：“这条水道有人认路。要我出护卫，条件先说在前头。旧事等你愿意问，再来找我。”"),
            ("m03.lu_jun.preface.no_past", "Lu Jun says nothing more about the past.", "陆钧没有再提旧事。"),
            ("m03.lu_jun.flag_offer", "\nLu Jun sets a folded old flag on the table without opening it. A faded edge shows at one corner.\nLu Jun: \"Fly this flag and you have my escorts and contacts. Don't, and the tide charts are still yours, for Qi Que's boat or any other. Official ships go by the harbor seal. The ship is your choice.\"", "\n陆钧把一面叠好的旧军旗放在木桌上，没有打开。旗角露出一截褪了色的边。\n陆钧：“挂上这面旗，我出护卫和线人。不挂，潮道图你照样拿去，配祁雀的船或别的船都行。官船认港务署的印。船的事，你自己挑。”"),
            ("m03.lu_jun.parting.escort", "Lu Jun nods and pushes the flag across to you.", "陆钧点了点头，把旗推到你手边。"),
            ("m03.lu_jun.parting.qi_que", "Lu Jun nods, takes the flag back and tucks it under his arm with the book.\nLu Jun: \"When the fog's thick, listen to her.\"", "陆钧点了点头，把旗收回去，和册子一起夹在胳膊底下。\n陆钧：“雾大的时候，听她的。”"),
            ("m03.lu_jun.parting.other", "Lu Jun nods, takes the flag back and tucks it under his arm with the book.", "陆钧点了点头，把旗收回去，和册子一起夹在胳膊底下。"),
            ("m03.lu_jun.walk_back", "\nYou walk back. The mud is soft underfoot; the tide is coming in, and a thin sheet of water already covers where the ranks stood, holding the firelight.\nBehind you, someone at the fire calls for a man to fetch more wood. He answers \"Here!\" and everyone laughs.\nThe ship, the helmsman and the berths are still to be settled at the dock.", "\n你往回走。滩涂上的泥很软，潮水开始往回涨，刚才列队的地方漫上了一层薄薄的水，映着火光。\n身后火堆边有人喊谁去添柴，那人答了一声“在”，大家都笑了。\n船、掌舵的人和舱位，还得到码头边上一样样落实。"),
            ("m03.lu_jun.title.informant", "RAGGED TENT · MINE INFORMANT", "破帐篷 · 矿区线人"),
            ("m03.lu_jun.title.camp", "OLD GUARD CAMP · LU JUN'S ROLL", "海边旧营 · 陆钧的名册"),
            ("m03.lu_jun.action.return_to_roll", "Return to the roll call", "回到点名"),
            ("m03.lu_jun.action.next_name", "Listen to the next name", "继续听点名"),
            ("m03.lu_jun.action.approach_lu_jun", "After the roll, approach Lu Jun", "听完点名，向陆钧走去"),
            ("m03.lu_jun.action.ask_informant", "Ask the miner informant", "询问矿区线人"),
            ("m03.lu_jun.action.walk_to_informant", "Walk to the informant's tent", "去东边破帐篷找矿区线人"),
            ("m04.xiaodou_farewell.real_line.crouch", "You crouch down to her height.\n", "你蹲下来，和她一样高。\n"),
            ("m04.xiaodou_farewell.real_line.prompted", "Xiaodou: \"The line you whispered to me that day was what you really shouted? 'Who has spare rope?' That doesn't sound like a great general at all.\"", "小豆（低头看看糖人）：“你那天帮我提词，提的那一句原来是你自己喊的？‘谁带了多余的绳子’，那听着不像大将军说的话呀。”"),
            ("m04.xiaodou_farewell.real_line.unprompted", "Xiaodou: \"...'Who has spare rope?' That doesn't sound like a great general at all.\"", "小豆（愣了一下）：“……‘谁带了多余的绳子’？那听着不像大将军说的话呀。”"),
            ("m04.xiaodou_farewell.real_line.explain", "\nYou say: \"It doesn't. The last three stragglers were already across. The main cable was still taut. We needed spare rope to steady it and keep the bridge up a little longer.\"\nXiaodou thinks for a long time, then folds the oiled paper back over the sugar figure, very carefully.\nXiaodou: \"Then I'll remember it. When I'm a bit bigger, that's the line I'll do.\"", "\n你说：“是不像。那天最后三个掉队的人已经过了桥，主缆还绷着。我们得找根绳子稳住主缆，让桥再撑一会儿。”\n小豆想了很久，把糖人的油纸又包好，包得很仔细。\n小豆（点点头）：“那我记住了。等我长大一点，我就照这句演。”"),
            ("m04.xiaodou_farewell.greeting", "The night before departure. Fish stew steams by the jetty, and A Yuan sings to an old lute missing a string, a song nobody knows the words to.\nSomeone calls your name from the end of the street. Xiaodou comes running, skids on the jetty planks and catches herself. She holds up a packet wrapped in oiled paper.\nXiaodou: \"Grandma told me to bring you this. She says people going to sea get a bitter mouth, so eat something sweet.\"", "出发前夜，栈桥边飘着杂鱼汤的味道。阿鸢抱着少了一根弦的旧琴，唱着一首没人知道原词的歌。\n街口有人在喊你。小豆从街口跑来，在栈桥的木板上滑了一下，又站稳了。她双手捧着一个油纸包，举到你面前。\n小豆：“我奶奶让我给你送来。她说坐船的人嘴里苦，吃点甜的。”"),
            ("m04.xiaodou_farewell.choosing_true_line", "You peel back a corner of the paper. The sugar figure wears a cape and raises a sword on a stub of bridge, exactly like the ones sold in the square.\nXiaodou: \"'While the bridge stands, so do I!' I practised it twenty times today. I'll never forget it again!\"\nShe puffs out her chest and waits for you to praise her.", "你揭开油纸一角。糖人披着披风，举着一把刀，站在一截桥上，和广场上卖的一模一样。\n小豆（仰起脸）：“那句‘桥在我在’，我今天练了二十遍，再也不会忘词了！”\n她挺了挺胸，等你夸她。"),
            ("m04.xiaodou_farewell.well_recited", "You say: \"Well recited. Thank your grandma, Aunt Jiang, for me, and get to bed early.\"\nXiaodou nods hard, wishes you a safe voyage, and skips back toward West Lane with the sugar figure.", "你说：“背得好。替我谢谢姜婶，回去早点睡。”\n小豆用力点头，祝你一路顺风，抱着糖人蹦蹦跳跳地跑回了西巷。"),
            ("m04.xiaodou_farewell.complete", "At the corner she turns and waves. You tuck the sugar figure inside your coat.", "她跑到街口，又回头冲你挥了挥手。你把糖人收进怀里。"),
            ("m04.xiaodou_farewell.choice.real_line", "I actually shouted, 'Who has spare rope?'", "其实那天我喊的是“谁带了多余的绳子”。"),
            ("m04.xiaodou_farewell.choice.well_recited", "Nicely done. Thank your grandma.", "背得好。替我谢谢姜婶。"),
            ("m04.xiaodou_farewell.title", "BEFORE DEPARTURE · XIAODOU", "出航前 · 小豆的糖人"),
            ("m04.xiaodou_farewell.action.take_sweet", "Take the sweet and listen", "接过糖人，听小豆说"),
            ("m04.xiaodou_farewell.action.say_goodbye", "Say goodbye to Xiaodou", "向小豆道别"),
            ("m04.qi_que_cup.choice.tease_ugly_cup", "That cup will keep me awake.", "这杯子确实丑得让人睡不着。"),
            ("m04.qi_que_cup.choice.ask_for_replacement", "You owe me a nicer one after this.", "回来你得给我换个好看的。"),
            ("m04.qi_que_cup.choice.settle_debt", "We'll settle the loan when I'm back.", "船贷的事回来一起平。"),
            ("m04.qi_que_cup.offering_cup", "The dinner has broken up; only a few storm lanterns are left on the jetty. You and Qi Que sit side by side at the edge of the moored deck, feet over the water. The hull rubs softly against the piles.\nQi Que drags out a small crate and lifts the lid. Nested in straw are the cups she has collected from every port: crooked spouts, cracked rims, glazes the color of day-old porridge.\nShe picks through them and draws out the ugliest: a chipped black-clay cup with the potter's fingerprints still in it. She pushes it across to you.\nQi Que: \"Take it to sea. Ugly enough that you'll want to come back alive and swap it.\"", "聚餐散了，栈桥上只剩几盏风灯。你和祁雀并排坐在靠岸的甲板边，脚悬在水面上。船身贴着桩子轻轻地磨。\n祁雀搬出一只小木箱，掀开盖子。稻草里躺着她从各个港口收来的杯子：歪嘴的，裂口的，釉色像隔夜粥的。\n她挑来挑去，挑出最丑的一只：缺了个口子的黑泥杯，杯身上还留着指印。她把它推到你面前。\n祁雀：“出海带着。丑到你想活着回来换掉它。”"),
            ("m04.qi_que_cup.choosing_reply", "You pick the cup up and turn it once in your hand. The chip sits exactly where your lip would touch.\nQi Que hugs her knees and waits for you to say something.", "你把杯子拿起来，在手里转了一圈。缺口正好在你嘴唇要碰的地方。\n祁雀抱着膝盖，等你开口。"),
            ("m04.qi_que_cup.reply.tease_ugly_cup", "You say: \"This cup really is too ugly to sleep next to.\"", "你说：“这杯子确实丑得让人睡不着。”"),
            ("m04.qi_que_cup.reply.ask_for_replacement", "You say: \"When I bring Shen Li back, you owe me a prettier one.\"", "你说：“等我把沈砾带回来，你得给我换个好看的。”"),
            ("m04.qi_que_cup.reply.settle_debt", "You say: \"The ship loan. We'll settle it together when this run is done.\"", "你说：“船贷的事，等这趟回来一起平。”"),
            ("m04.qi_que_cup.qi_que_answers", "\nQi Que swirls the tea in her own cup.\nQi Que: \"Don't fuss over me. I've already picked the name for my trading house. After this run I'm getting a seal carved. You just don't lose your life halfway there, and that's money saved.\"\nYou pack the cup in your sea bag, next to the tide chart you copied. She shuts the crate and pats the lid, like patting a sleeping cat.", "\n祁雀（晃了晃自己手里的茶杯）：“少替我操心。我的商号招牌名字我都想好了，等跑完这一趟，我去刻个印章。你只要别在半道上把命丢了，就算帮我省钱了。”\n你把杯子装进随船的包里，和抄来的潮道图放在一起。她扣上木箱，拍了拍，像拍一只睡着的猫。"),
            ("m04.qi_que_cup.without_cup.refused", "You slide the cup gently back and thank Qi Que.\nQi Que tucks it back into the straw.\nQi Que: \"Fine, I'll keep it for you. In the fog we'll know each other by the ordinary signal lamp we agreed on.\"", "你把杯子轻轻推回去，谢过祁雀。\n祁雀（把杯子塞回稻草里）：“行，我替你留着。雾里认船，就用咱们约好的那盏普通信号灯。”"),
            ("m04.qi_que_cup.without_cup.no_show", "The dinner breaks up and Qi Que never shows. No crate, no cup.\nIn the fog, the ships will have to know each other by the ordinary signal lamp you agreed on.", "聚餐散了，祁雀一直没有露面。没有木箱，也没有杯子。\n雾里认船，只能靠事先约好的那盏普通信号灯了。"),
            ("m04.qi_que_cup.complete.taken", "The black-clay cup rides in your bag beside the tide chart. You get up to finish readying the ship.", "黑泥杯躺在包里，挨着潮道图。你起身，回去准备启航。"),
            ("m04.qi_que_cup.complete.refused", "The cup stays in Qi Que's crate. You get up to finish readying the ship.", "杯子留在祁雀的木箱里。你起身，回去准备启航。"),
            ("m04.qi_que_cup.complete.none", "One by one the dock lamps go dark. You get up to finish readying the ship.", "码头的灯一盏一盏暗下去。你起身，回去准备启航。"),
            ("m04.qi_que_cup.title", "BEFORE DEPARTURE · QI QUE'S CUP", "出航前 · 祁雀的丑杯子"),
            ("m04.qi_que_cup.choice.decline", "Thank you, but I will leave it with you.", "谢谢你，我还是不收了。"),
            ("m04.qi_que_cup.action.look_at_cup", "Look at the cup", "看看那只杯子"),
            ("m04.qi_que_cup.action.continue", "Continue preparations", "继续出航准备"),
            ("m04.dock.hud.heading", "Linchao wharf    Preparations {0}/2", "临潮码头　　启航准备 {0}/2"),
            ("m04.dock.hud.a_yuan_reply", "A Yuan: “I’ll take the helm. Two deckhands are aboard. The tender’s tied up east; go have a look.”", "阿鸢：“舵我来掌，船上还有两个船工。浅驳拴在东边，你去看一眼。”"),
            ("m04.dock.hud.tender_note", "The tender nudges the piles, riding high enough to skim the reefs. A letter tucked in the rail: someone will meet you at Red Salt.", "浅驳轻轻碰着桩子，吃水浅得能贴着礁过去。舷边夹着一封信：赤盐外港有人接应。"),
            ("m04.dock.hud.action.gangway", "Ask A Yuan about the hull and crew", "向阿鸢核实船况与船员"),
            ("m04.dock.hud.action.tender", "Check the shallow tender and landing note", "核实浅水驳船与接应书信"),
            ("m04.dock.hud.action.ledger", "Check the permit and rescue berths with the clerk", "与港吏核对许可与铺位"),
            ("m04.dock.hud.goal.gangway", "Meet A Yuan at the first jetty to the east", "沿码头向东，到西栈桥找阿鸢"),
            ("m04.dock.hud.goal.tender", "Follow the quay east to the shallow tender", "继续向东，下到浅驳栈桥"),
            ("m04.dock.hud.goal.ledger", "Check the berths with the clerk by the eastern lantern", "到东面灯柱下核对铺位"),
            ("m04.dock.preflight.action.finish_checklist", "Finish reviewing the checklist", "读完清单"),
            ("m04.dock.preflight.action.continue", "Continue checking", "继续核对"),
            ("m04.dock.preflight.title.dawn_supply", "LINCHAO · TWO OFFERS AT DAWN", "临潮港 · 黎明的两份善意"),
            ("m04.dock.preflight.title.verify_route", "LINCHAO · CHECK THE REAL VOYAGE", "临潮港 · 核对实际航路"),
            ("m04.dock.preflight.title.verify_readiness", "LINCHAO · BEFORE CAST-OFF", "临潮港 · 拔锚前的核验"),
            ("m04.dock.preflight.dawn_supply", "Dawn, before the anchor comes up. Fog rolls in off the sea, and the dock lamps blur one by one into smudges of light.\nHan Qiao's courier delivers supplies on a handcart: a few crates stamped with a genuine civilian-voyage seal, the red still fresh.\nCourier: \"The master says: at Whitewater Crossing, you were the one who dragged him out of the river.\"\nCrates are only crates, not a ship.\nLu Jun's contact waits on the shore until you reach the gangplank.\nLu Jun's contact: \"Bring people back, and they'll need somewhere to belong.\"\nThen he is gone, the blue cloth at his cuff flashing once in the fog.", "黎明拔锚前。雾从海上漫过来，码头的灯一盏一盏变成模糊的光团。\n韩峤的随从赶着一辆板车来了，车上几只补给箱，盖着真实的民用航次印记，红印很新。\n随从：“大人交代：当年在白水渡，是你把他从水里拖上来的。”\n箱子就是箱子，不是船。\n陆钧的联络人站在岸边，等你走到跳板口才开口。\n陆钧的联络人：“人带回来，总要有归属。”\n他说完就走了，袖口那条蓝布在雾里一闪。"),
            ("m04.dock.preflight.verify_readiness", "In the fog the capstan creaks. Before the anchor comes up you still have to walk the quay and see it all for yourself: the hull, the pilot, the crew already aboard, the draft, the shallow tender, the receivers promised at the outer harbor, the berths you can clear.\nReserve at least one berth for the people you are going to fetch.\nA full count is not a cast-off; until it's done, the lines stay on the piles. Whatever you haven't seen with your own eyes stays on the shore list.", "雾里，绞盘吱吱地转。拔锚前，还得沿着码头走一圈，亲眼看过：船体、领航的人、已经上船的船工、吃水、浅水接驳艇、外港约好的接应、能空出来的铺位。\n铺位先给要接的人留着，至少留出一个。\n没点清之前，缆就还拴在桩上。没亲眼见到的，只能记在岸上的单子里。"),
            ("m04.dock.preflight.route.lu_jun_escort", "Lu Jun promised guards and a public flag. Here on the quay, that promise has to become a ship you can see.\nYou walk the jetty looking: is the escort ship here, who is piloting, how many crew are aboard, and is it an accepted flag or only a promise?", "陆钧答应的护卫和公开旗号，到了码头上，得变成一条看得见的船。\n你沿着栈桥找过去：护航船在不在，领航的是谁，船上到了几个人，旗号是不是真批了下来。"),
            ("m04.dock.preflight.route.qi_que_merchant", "Qi Que waves to you from the gangplank. The lead ship is hers, the hull freshly patched; A Yuan crouches by the helm coiling line, and a shallow tender trails astern.\nQi Que: \"My route, sure. But that does not put me aboard. I cost extra.\"\nA Yuan doesn't look up. He just grins.", "祁雀在跳板上冲你招手。领航船是她的船，船底刚补过；阿鸢蹲在舵边理缆绳，船尾拖着一条浅水接驳艇。\n祁雀：“走我的商路，可不等于我本人也跟着上船。我另算钱。”\n阿鸢头也不抬，只是笑。"),
            ("m04.dock.preflight.route.han_qiao_official", "Han Qiao promised you the first ship. Whether she is truly yours depends on an effective registration, stamped at the harbor office, and a crew that actually turns up.\nHis supply crates sit stacked by the jetty, the red seals fresh. No number of crates adds up to a ship.", "韩峤答应过第一条船。官船算不算你的，要看官署的登记盖没盖章，船工到没到。\n那几只补给箱码在栈桥边，红印很新。箱子再多，也拼不成一条船。"),
            ("m04.dock.preflight.route.mixed_official", "This is a mixed route with an official ship in it: which hull carries the voyage and which ones escort her has to be written down ship by ship.\nYou need to see the harbor-office stamp yourself. A civilian ship is civilian, an official one is official; the ledger cannot fold them into one.", "这趟走的是含官船的混合航路：哪一条是底船，哪几条是护卫，得一条一条分开记。\n官署的章盖没盖，你要亲眼看。民船是民船，官船是官船，账上不能混成一条。"),
            ("m04.dock.preflight.route.mixed_civilian", "This is a mixed route on a civilian hull. First find the one ship actually carrying this voyage and her pilot, then count the escorts, the tender and the berths.\nA ship you were promised has to be seen tied up at the quay first.", "这趟走的是民船的混合航路。先找到真正扛这一趟的那条民船和她的领航人，再去点护卫、接驳艇和舱位。\n说好的船，得先看见它拴在码头上。"),
            ("m04.roster.title", "ROSTER RECONCILIATION · VERIFY RETURNEES", "名册对账 · 核对返乡人员"),
            ("m04.roster.action.previous", "Previous", "上一条"),
            ("m04.roster.action.next", "Next", "下一条"),
            ("m04.roster.action.confirm_dock", "Confirm at dock", "确认码头实到"),
            ("m04.roster.action.resolve_roll", "Resolve dead-roll entry", "更正阵亡名册"),
            ("m04.roster.action.book", "Book berth", "登记占铺位"),
            ("m04.roster.action.reconsider", "Reconsider voyage", "撤销放弃"),
            ("m04.roster.action.unbook", "Unbook berth", "取消占铺位"),
            ("m04.roster.action.decline", "Mark declined", "登记放弃本趟"),
            ("m04.roster.action.finish", "Complete reconciliation", "完成本轮对账"),
            ("m04.roster.action.back", "Return to preparations", "返回准备"),
            ("m04.roster.summary.counts", "Total entries: {0}; confirmed at dock: {1}; unbooked confirmed: {2}; booked berths: {3}/{4}", "名册总计：{0}；码头已核：{1}；尚未占铺位：{2}；已占铺位：{3}/{4}"),
            ("m04.roster.summary.pending", "Declined: {0}; pending dead-roll discrepancies: {1}", "放弃本趟：{0}；待更正阵亡差异：{1}"),
            ("m04.roster.summary.overbooked.one", "Overbooked: unbook {0} berth before finishing.", "铺位不足：请先取消 {0} 个占位，再完成对账。"),
            ("m04.roster.summary.overbooked.many", "Overbooked: unbook {0} berths before finishing.", "铺位不足：请先取消 {0} 个占位，再完成对账。"),
            ("m04.roster.entry.position", "Entry ({0}/{1}): {2}", "当前条目 ({0}/{1}): {2}"),
            ("m04.roster.entry.status", "Status: {0}", "状态：{0}"),
            ("m04.roster.entry.empty", "No roster entries to reconcile.", "当前名册暂无可核对条目。"),
            ("m04.roster.entry.discrepancy", "Discrepancy: this name is still on the dead roll, yet the person is standing on the dock. Correct the record before booking a berth or closing the ledger.", "差异：这个名字还记在阵亡名册上，人却站在码头。先更正名册，才能预约铺位或合上账本。"),
            ("m04.roster.status.listed_dead", "Listed dead", "原列阵亡名册"),
            ("m04.roster.status.ransomed_unconfirmed", "Ransomed (unconfirmed)", "赎回待核实"),
            ("m04.roster.status.confirmed_at_dock", "Confirmed at dock", "码头已核实"),
            ("m04.roster.status.declined_voyage", "Declined voyage", "放弃本趟出航"),
            ("m04.roster.status.booked_for_voyage", "Booked for voyage", "已登记铺位"),
        };

        public static void Prepare()
        {
            if (AssetDatabase.LoadAssetAtPath<StringTable>(EnPath) != null)
            {
                // Only prepare may append newly authored game-owned UI keys.
                // Verify must never silently repair or overwrite translations.
                var existingEn = AssetDatabase.LoadAssetAtPath<StringTable>(EnPath);
                var existingZh = AssetDatabase.LoadAssetAtPath<StringTable>(ZhPath);
                var existingShared = AssetDatabase.LoadAssetAtPath<SharedTableData>(SharedPath);
                if (existingShared == null || existingZh == null ||
                    existingEn.SharedData != existingShared ||
                    existingZh.SharedData != existingShared)
                    throw new InvalidOperationException("Incomplete M9 StringTable assets; refusing to repair.");
                bool changed = false;
                foreach (var item in Entries)
                {
                    var english = existingEn.GetEntry(item.key);
                    if (english == null)
                    {
                        existingEn.AddEntry(item.key, item.en);
                        changed = true;
                    }
                    else if (english.LocalizedValue != item.en)
                        throw new InvalidOperationException("Existing M9 English translation differs: " + item.key);

                    var chinese = existingZh.GetEntry(item.key);
                    if (item.zh == null)
                    {
                        if (chinese != null)
                            throw new InvalidOperationException("EN fallback key acquired a Chinese override: " + item.key);
                    }
                    else if (chinese == null)
                    {
                        existingZh.AddEntry(item.key, item.zh);
                        changed = true;
                    }
                    else if (chinese.LocalizedValue != item.zh)
                        throw new InvalidOperationException("Existing M9 Chinese translation differs: " + item.key);
                }
                if (changed)
                {
                    EditorUtility.SetDirty(existingShared);
                    EditorUtility.SetDirty(existingEn);
                    EditorUtility.SetDirty(existingZh);
                    AssetDatabase.SaveAssets();
                    AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                }
                Validate();
                return;
            }
            if (AssetDatabase.IsValidFolder(Folder))
                throw new InvalidOperationException("Partial M9 localization data found; refusing to overwrite.");
            if (!AssetDatabase.IsValidFolder("Assets/Game/Resources"))
                throw new InvalidOperationException("Saved game-owned EchoWell resources are missing.");
            AssetDatabase.CreateFolder("Assets/Game/Resources", "Localization");
            var shared = ScriptableObject.CreateInstance<SharedTableData>();
            shared.TableCollectionName = "Rpg UI";
            AssetDatabase.CreateAsset(shared, SharedPath);
            var en = ScriptableObject.CreateInstance<StringTable>();
            en.SharedData = shared;
            en.LocaleIdentifier = new LocaleIdentifier("en");
            var zh = ScriptableObject.CreateInstance<StringTable>();
            zh.SharedData = shared;
            zh.LocaleIdentifier = new LocaleIdentifier("zh-Hans");
            foreach (var item in Entries)
            {
                en.AddEntry(item.key, item.en);
                if (item.zh != null)
                    zh.AddEntry(item.key, item.zh);
            }
            AssetDatabase.CreateAsset(en, EnPath);
            AssetDatabase.CreateAsset(zh, ZhPath);
            EditorUtility.SetDirty(shared);
            EditorUtility.SetDirty(en);
            EditorUtility.SetDirty(zh);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            Validate();
        }

        public static void Validate()
        {
            // The imported OFL font must be a real game asset, not a system
            // font that happens to be installed in one CI container.
            var font = AssetDatabase.LoadAssetAtPath<Font>(CjkFontPath);
            if (font == null || !font.HasCharacter('中') ||
                !font.HasCharacter('声') || !font.HasCharacter('铃'))
                throw new InvalidOperationException("M9 requires the saved game-owned CJK font with real glyphs.");
            var shared = AssetDatabase.LoadAssetAtPath<SharedTableData>(SharedPath);
            var en = AssetDatabase.LoadAssetAtPath<StringTable>(EnPath);
            var zh = AssetDatabase.LoadAssetAtPath<StringTable>(ZhPath);
            if (shared == null || en == null || zh == null ||
                en.SharedData != shared || zh.SharedData != shared ||
                en.LocaleIdentifier.Code != "en" || zh.LocaleIdentifier.Code != "zh-Hans")
                throw new InvalidOperationException("M9 requires two saved StringTables with one shared key source.");
            foreach (var item in Entries)
                if (en.GetEntry(item.key)?.LocalizedValue != item.en ||
                    (item.zh != null && zh.GetEntry(item.key)?.LocalizedValue != item.zh) ||
                    (item.zh == null && zh.GetEntry(item.key) != null))
                    throw new InvalidOperationException("Incorrect saved Rpg UI key: " + item.key);
            Debug.Log("RPG_LOCALIZATION_VALIDATED");
        }
    }
}
