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
    public static class SoundwellLocalizationSetup
    {
        private const string Folder = "Assets/Game/Resources/Soundwell/Localization";
        private const string SharedPath = Folder + "/SoundwellUI-Shared.asset";
        private const string EnPath = Folder + "/SoundwellUI-en.asset";
        private const string ZhPath = Folder + "/SoundwellUI-zh-Hans.asset";
        private const string CjkFontPath = "Assets/Game/Resources/Soundwell/Fonts/SoundwellChinese.ttf";
        private static readonly (string key, string en, string zh)[] Entries =
        {
            ("hud.title", "SOUNDWELL  /  SIGNAL TRIAL", "声井 / 信号试炼"),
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
            ("battle.heading", "Soundwell encounter", "声井回合战"),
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
            ("hint.gate_open", "Gate open: cross into the soundwell inner room.", "闸门已开：进入声井内室。"),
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
            ("entry.sfx_mute", "SFX ON  /  MUTE", "音效开启 / 点击静音"),
            ("entry.sfx_unmute", "SFX MUTED  /  UNMUTE", "音效已静音 / 点击开启"),
            ("entry.whitewater_prologue", "Begin the story · Whitewater", "开始故事 · 白水渡"),
            // M04 fog crossing (FogListeningView / FogListeningCopy) and M06 mine-camp HUD.
            // Source of truth: tools/localization/strings/m04_fog_m06_hud.json.
            ("m04.fog.heading", "FOG LISTENING · LISTEN AND STEER", "航行听雾 · 辨声掌舵"),
            ("m04.fog.status.progress", "Leg step: {0}/{1}; listen focus: {2}/{3}; hull integrity: {4}", "航段进度：{0}/{1}；听雾专注：{2}/{3}；船体完好：{4}"),
            ("m04.fog.status.tally", "Hazards avoided: {0}; signals matched: {1}", "避开暗礁：{0}；接上信号：{1}"),
            ("m04.fog.cue.last_result", "Last result: {0}", "上一步结果：{0}"),
            ("m04.fog.cue.leg_cleared", "Cleared this fog leg safely. Continue the voyage.", "本段迷雾已安全通过，可继续航程。"),
            ("m04.fog.cue.leg_failed", "Hull integrity exhausted. This fog leg failed.", "船体受损过重，被迫中止本段雾航。"),
            ("m04.fog.cue.bearing", "Bearing: {0}; clarity: {1}%", "方位：{0}；清晰度：{1}%"),
            ("m04.fog.cue.faint", "Sound is faint in the fog; focus listen or slow and sound.", "雾中声响模糊难辨，可凝神听雾或减速测水深。"),
            ("m04.fog.cue.receiver_lamp", "Receiver awaits the pre-arranged signal lamp.", "对方等待约定识别灯回应。"),
            ("m04.fog.bearing.indistinct", "indistinct", "难辨"),
            ("m04.fog.bearing.port", "Port", "左舷"),
            ("m04.fog.bearing.ahead", "Ahead", "正前"),
            ("m04.fog.bearing.starboard", "Starboard", "右舷"),
            ("m04.fog.cue_kind.clear_water", "Steady water; path appears clear.", "水声平稳，前方暂无障碍。"),
            ("m04.fog.cue_kind.reef_surf", "Low reef surf; check the bearing and evade or slow down.", "低沉礁浪拍击声，需及时避让或减速。"),
            ("m04.fog.cue_kind.fog_bell", "Distinct fog bell; answer to confirm bearing.", "雾钟节律清晰，可回应确认方位。"),
            ("m04.fog.cue_kind.signal_response", "Distant signal response detected.", "远处有接应信号回应。"),
            ("m04.fog.cue_kind.false_echo", "Scattered false echo; hold steady.", "杂乱回声，谨防误判方位。"),
            ("m04.fog.result.safe_passage", "Safe passage", "平稳通过"),
            ("m04.fog.result.hazard_avoided", "Hazard avoided", "避开暗礁"),
            ("m04.fog.result.signal_matched", "Signal matched", "信号对接成功"),
            ("m04.fog.result.hull_scraped", "Hull scraped", "船体擦伤"),
            ("m04.fog.result.lost_bearing", "Lost bearing; listen again or slow and sound", "方位判断失准；请再听雾或减速测深"),
            ("m04.fog.helm.focus", "Focus listen", "凝神听雾"),
            ("m04.fog.helm.port", "Turn port", "向左舷避让"),
            ("m04.fog.helm.hold", "Hold course", "保持航向"),
            ("m04.fog.helm.starboard", "Turn starboard", "向右舷避让"),
            ("m04.fog.helm.slow", "Slow and sound", "减速测水深"),
            ("m04.fog.helm.signal", "Answer signal", "回应信号"),
            ("m04.fog.continue", "Continue voyage", "继续航程"),
            ("m04.fog.continue_failed", "Acknowledge failed leg", "确认本段雾航失败"),
            ("m06.hud.corridor", "Red Salt Mine Camp Corridor", "赤盐矿营连廊"),
            ("m06.hud.plan_settled", "Rescue Plan Settled", "营救方案已定"),
            ("m06.hud.recon", "Recon {0}/{1}", "侦察 {0}/{1}"),
            ("m06.hud.prompt.pump_reunion", "[Interact] Meet Shen Li at the Main Pump", "[交互] 走近主排水泵与沈砾会合"),
            ("m06.hud.prompt.escort_schedule", "[Interact] Inspect Escort Schedule", "[交互] 查探押运窗口与登岛核验"),
            ("m06.hud.prompt.guard_patrol", "[Interact] Observe Guard Patrol", "[交互] 观察看守与巡逻艇间隔"),
            ("m06.hud.prompt.supply_ledger", "[Interact] Inspect Supply Ledger", "[交互] 核对物资账与盐箱货单"),
            ("m06.hud.prompt.mine_tunnel_pump", "[Interact] Inspect Mine Tunnels & Pump", "[交互] 查勘矿道与主排水泵安全底线"),
            ("explore.prompt.inspect", "[Interact] Inspect", "[交互] 查看"),
            // S00 Whitewater prologue (WhitewaterPrelude, WhitewaterDefenseEncounter labels,
            // WhitewaterCrossingBattleHost, SoundwellRescueAftermath).
            // Source of truth: tools/localization/strings/s00_whitewater_prologue.json.
            ("s00.title", "Whitewater Crossing", "白水渡"),
            ("s00.subtitle", "Night roll call · the last bridge", "夜点名 · 最后的浮桥"),
            ("s00.speaker_plate", "Whitewater Crossing", "白水渡 · 序章"),
            ("s00.speaker.sergeant", "Sergeant", "军士"),
            ("s00.speaker.shen_li", "Shen Li", "沈砾"),
            ("s00.speaker.han_qiao", "Han Qiao", "韩峤"),
            ("s00.skip_replay", "Skip to Memorial Day", "跳到临潮纪念日"),
            ("s00.button.back_to_entry", "Back to entry", "返回入口"),
            ("s00.button.workshop", "Talk about the workshop", "聊聊战后的工坊"),
            ("s00.button.last_boat", "Help at the last boat", "去最后一条船救人"),
            ("s00.button.help_cook", "Help the stranded cook", "扶起走不动的炊事兵"),
            ("s00.button.spare_rope", "Who has spare rope?", "谁带了多余的绳子？"),
            ("s00.button.watch_bank", "Watch the opposite bank", "观察对岸"),
            ("s00.rollcall.narration", "Sergeant: 'Shen Li.'\nShen Li (without looking up): 'Here. Still fixing it.'\nThe sergeant reads out your name next.", "军士：“沈砾。”\n沈砾（头也不抬）：“在，修着呢。”\n军士接着念到了你的名字。"),
            ("s00.rollcall.prompt", "How do you answer?", "你怎么应声？"),
            ("s00.rollcall.choice.here", "Here.", "在。"),
            ("s00.rollcall.choice.nut", "Here. Has she fixed that nut?", "在。——她那个螺母，修好了吗？"),
            ("s00.rollcall.choice.second_call", "...Here. (Second call)", "……在。（第二遍应声）"),
            ("s00.rollcall.reply.here", "Sergeant: 'Right.' ", "军士划一笔：“行。”"),
            ("s00.rollcall.reply.nut", "Shen Li: 'In a hurry? Come see.' Sergeant: 'Two alive.' ", "沈砾：“催命呢？自己来看。”军士：“行，俩活人。”"),
            ("s00.rollcall.reply.second_call", "The sergeant calls your name a second time. You answer '...Here.' The sergeant marks the list: 'Stay alert. Keep close when we cross the bridge.' ", "军士又念了一遍你的名字。你：“……在。”军士划一笔：“别走神，待会儿过桥紧着点。”"),
            ("s00.rollcall.ma_xiaoliu", "{0}Ma Xiaoliu is called three times. As the sergeant raises his pen, a soldier rushes out of the brush, pulling up his trousers: 'Here, here, here!' The sergeant stops his pen beside the name: 'Three unanswered calls and you're marked dead, understand?' Ma Xiaoliu nods while tying his belt: 'I know, I know! Next time I have to run to the latrine, I'll answer first!' The others laugh. Shen Li hands you the 'Tax Collector' wrench.", "{0}军士连念“马小六”三遍，正要划名，草丛里有人提着裤子冲出来。马小六：“在在在！”军士收住笔：“三遍没人答，你就是死人了，知道吗？”马小六一边系腰带一边点头：“知道了知道了！下回拉肚子也先应一声！”周围有人笑。沈砾递给你“税务官”扳手。"),
            ("s00.wrench.prompt", "Ask Shen Li why she named it that, or whether her own wrench has a name.", "问沈砾为什么这样叫，或问她手里的扳手叫什么。"),
            ("s00.wrench.choice.why", "Why call it that?", "为什么叫这个？"),
            ("s00.wrench.choice.name", "Does your wrench have a name?", "你手里那把也有名字吗？"),
            ("s00.wrench.knock_twice", "Shen Li: 'Knock twice and it will listen. Try it.'", "沈砾：“敲两下，它才肯听话。试试。”"),
            ("s00.wrench.walk_prompt", "WASD / left stick: reach the red clamp. Press E / Pad A twice; the first knock does not repair the bridge. Esc / Pad B: pause.", "WASD／左摇杆走近红色缆桩，按 E／手柄 A 敲两下；第一下不会修好桥。Esc／手柄 B 暂停。"),
            ("s00.clamp.first_knock", "The 'Tax Collector' strikes the rusted nut once. It is still stuck.", "“税务官”敲了生锈的螺母第一下，还卡着。"),
            ("s00.clamp.second_prompt", "Strike the clamp a second time: E / Pad A. The bridge is not repaired yet.", "还要在缆桩敲第二下：E／手柄 A。桥还没有修好。"),
            ("s00.clamp.loosened", "Two knocks loosen the nut. Shen Li: 'See? It understands. My wrench is called Inspector—leaks oil, but recognizes people. How shall we secure the cable and chain?'", "敲过两下，螺母终于松了。沈砾：“看，它懂。我手里这把叫‘监察员’，漏油，但认人。缆索和铁链怎么固定？”"),
            ("s00.clamp.choose_prompt", "Choose how to secure the chain; the repair has not been recorded yet.", "选择怎样固定铁链；尚未记入修缆结果。"),
            ("s00.clamp.choice.plate", "Hold the plate", "扶住夹板"),
            ("s00.clamp.choice.wedge", "Set the wedge", "塞进木楔"),
            ("s00.clamp.choice.demo", "Ask her to show you", "请她先示范"),
            ("s00.clamp.result.plate", "You hold the plate while Shen Li tightens the cable. The stretcher rolls across.", "你扶稳夹板，沈砾收紧缆索。第一辆担架车开始过桥。"),
            ("s00.clamp.result.wedge", "You set the wooden wedge. The cable draws tight and the stretcher rolls across.", "你塞进木楔，缆索重新绷紧。第一辆担架车开始过桥。"),
            ("s00.clamp.result.demo", "Shen Li demonstrates one turn. You brace the plate together. The stretcher rolls across.", "沈砾先示范一圈。你扶住夹板，一起收紧缆索。第一辆担架车开始过桥。"),
            ("s00.clamp.stretcher_prompt", "The stretcher is crossing. Then ask Shen Li about life after the war.", "担架车正过桥。等它过去，再问沈砾战后的打算。"),
            ("s00.workshop.plan", "Shen Li: 'After this war I want to open a shop. Let the quartermaster keep his paperwork. Anyone can bring me a job. I'll choose which ones to take. Will you come?'", "沈砾：“等这仗打完，我要开间铺子。军需官爱批不批，谁都能来问。活儿接不接，我自己挑。你来不来？”"),
            ("s00.workshop.prompt", "Tell Shen Li what you think of her plan.", "告诉沈砾你的想法。"),
            ("s00.workshop.choice.come", "I'll come.", "来。"),
            ("s00.workshop.choice.later", "Maybe later.", "再说吧。"),
            ("s00.workshop.choice.nut", "Fix that nut first.", "你先把那个螺母修好。"),
            ("s00.workshop.reply.come", "Shen Li: 'All right. I'll owe you the wages for now.'", "沈砾：“行。工钱先欠着。”"),
            ("s00.workshop.reply.later", "Shen Li: 'Fine if you don't come. I'll save you a chair. I'll charge for that, too.'", "沈砾：“不来也行，我给你留把椅子。椅子也收钱。”"),
            ("s00.workshop.reply.nut", "Shen Li: 'A smart mouth goes on the bill twice.'", "沈砾：“嘴贫的人，账上记两笔。”"),
            ("s00.workshop.river_cry", "Someone cries out from the river. Go see who needs help near the last boat.", "河水里传来呼救声。去最后一条船附近看看是谁需要帮忙。"),
            ("s00.rescue.splash", "A splash. Han Qiao clings to broken timber; his soaked uniform pulls him down. He shouts only: 'Rope!'", "一声落水。韩峤扒着断木，浸水的军服把他往下拖。他没有喊官衔，只喊：“绳子！”"),
            ("s00.rescue.choose_prompt", "Choose who takes the line. You still have to pull him out.", "决定谁来搭手。选完还得亲自完成救援。"),
            ("s00.rescue.choice.self", "Pull him myself", "我自己拉"),
            ("s00.rescue.choice.shen_li", "Ask Shen Li to throw rope", "请沈砾抛绳"),
            ("s00.rescue.choice.soldiers", "Call nearby soldiers", "喊旁边士兵搭手"),
            ("s00.rescue.plan.self", "Grab the wet line and haul Han Qiao yourself.", "你抓住湿绳，准备亲手拉韩峤上岸。"),
            ("s00.rescue.plan.shen_li", "Shen Li throws the rope. Help her draw Han Qiao out.", "沈砾抛出绳索。你得帮她一起把韩峤拉出来。"),
            ("s00.rescue.plan.soldiers", "The soldiers take your call. Join their lift at the rail.", "旁边的士兵听见你叫人。到栏杆边一起拉。"),
            ("s00.rescue.plan_prompt", "WASD / left stick to the gold station; E / Pad A to rescue. Esc / Pad B to leave.", "WASD／左摇杆到金色救援点，E／手柄 A 拉人，Esc／手柄 B 返回。"),
            ("s00.rescue.cue.at_station", "At the gold rescue station: press E / Pad A to haul Han Qiao. Esc / Pad B: change plan.", "已到金色救援点：按 E／手柄 A 拉起韩峤。Esc／手柄 B 更换方案。"),
            ("s00.rescue.cue.not_at_station", "Not at the gold rescue station: use WASD / left stick to reach it, then E / Pad A. Esc / Pad B: change plan.", "尚未到金色救援点：用 WASD／左摇杆走近，再按 E／手柄 A 拉人。Esc／手柄 B 更换方案。"),
            ("s00.rescue.done.self", "You heave Han Qiao ashore. He clutches your sleeve: 'The bridge?' 'Not yet.' 'Before the third watch...' He faints.", "你把韩峤拖上岸。他攥住你袖子：“……桥。桥过了没有？”你：“还没有。”“三更前……得过完……”他昏了过去。"),
            ("s00.rescue.done.shen_li", "Shen Li's rope holds. You haul Han Qiao ashore. 'The bridge?' 'Not yet.' 'Before the third watch...' He faints.", "沈砾的绳索绷住，你们拉韩峤上岸。他问：“桥过了没有？”你：“还没有。”“三更前……得过完……”他昏了过去。"),
            ("s00.rescue.done.soldiers", "The soldiers lift Han Qiao free. He grips your sleeve: 'The bridge?' 'Not yet.' 'Before the third watch...' He faints.", "士兵帮你把韩峤拖上岸。他问：“桥过了没有？”你：“还没有。”“三更前……得过完……”他昏了过去。"),
            ("s00.rescue.medics", "The medics carry Han Qiao onto the last boat across.", "医官把昏过去的韩峤抬上最后一条过河的小船。"),
            ("s00.rescue.boarded", "Han Qiao is aboard. A cook with a pot on his back is stranded by the bridge railing.", "韩峤已经上船。桥栏边还有一个背着锅、走不动的炊事兵。"),
            ("s00.evac.cook_collapses", "The last boat pulls away as enemy torches approach. A cook with a cooking pot on his back collapses by the railing: 'My legs won't move!'", "最后一条船离岸，敌军火把正在逼近。一个背锅的炊事兵腿软，跌坐在栏杆旁：“我走不动了——腿不听使唤——”"),
            ("s00.evac.intro_prompt", "Reach the amber evacuee, press E / Pad A, then lead them west to the green safe line.", "走到金色伤者旁按 E／手柄 A，再带他向西走到绿色安全线。"),
            ("s00.evac.pickup.beside", "Beside the amber evacuee: press E / Pad A to help, then lead west.", "已到金色伤者身旁：按 E／手柄 A 搀扶，再向西带路。"),
            ("s00.evac.pickup.return_lane", "Return to the bridge lane beside the amber evacuee, then press E / Pad A.", "请回到金色伤者身旁的桥面通道，再按 E／手柄 A 搀扶。"),
            ("s00.evac.pickup.walk_beside", "Walk beside the amber evacuee, then press E / Pad A to help.", "请走到金色伤者身旁，再按 E／手柄 A 搀扶。"),
            ("s00.evac.pickup.return_lane_help", "Return to the bridge lane beside the amber evacuee, then press E / Pad A to help.", "请回到金色伤者身旁的桥面通道，再按 E／手柄 A 搀扶。"),
            ("s00.evac.pickup.too_far", "Too far from the amber evacuee. Walk beside them, then press E / Pad A to help.", "距离金色伤者还太远。先走到伤者身旁，再按 E／手柄 A 搀扶。"),
            ("s00.evac.lift.cook", "You pull the cook to his feet and take his arm. 'Stay close. We have to cross.'", "你架起腿软的炊事兵：“跟紧我，咱们得过桥。”"),
            ("s00.evac.lift.wounded", "You lift the straggling wounded soldier onto your back. The bridge is still under fire.", "你背起掉队的伤兵。敌军还在朝浮桥逼近。"),
            ("s00.evac.lift.shield", "You brace the young soldier's shield and haul him back from the edge.", "你顶住年轻士兵的盾，把快滑下桥沿的他拉了回来。"),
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
            ("s00.evac.next.wounded", "Shen Li: 'Get him up! More wounded are falling behind!' A wounded soldier staggers beside the railing.", "沈砾：“把人拉起来！后面还有伤兵掉队！”一名掉队的伤兵踉跄着靠在桥栏旁。"),
            ("s00.evac.next.shield", "A young soldier slips toward the bridge edge. His shield catches the rail; reach him before he falls.", "一个年轻士兵在湿滑的桥板上朝桥沿滑去，盾牌卡在栏杆上。快过去拉住他。"),
            ("s00.evac.next_prompt", "Reach the amber figure with WASD / left stick and press E / Pad A. The next rescue has not been earned.", "用 WASD／左摇杆走到金色人影身边，按 E／手柄 A 救援。下一次救援尚未完成。"),
            ("s00.evac.all_across", "All three are across: the cook, the wounded soldier, and the young shield-bearer. Enemy troops close in; Shen Li still watches the bridge cable.", "三次拉人都完成了：炊事兵、掉队的伤兵和险些滑落桥沿的年轻士兵已安全过桥。敌军越逼越近，沈砾仍在留意桥上的缆索。"),
            ("s00.rope.prompt", "Call for spare rope to help the bridge crew.", "呼喊多余的绳索，提醒桥头同伴。"),
            ("s00.rope.first_bell", "You shout, 'Who has spare rope?' A coil reaches Shen Li at the clamp. The first bell sounds; she turns toward the strained cable.", "你喊：“谁带了多余的绳子？”一卷绳索送到缆桩边的沈砾手里。第一声号钟响起，她转头望向吃紧的缆索。"),
            ("s00.rope.post_prompt", "WASD / left stick: reach Shen Li's amber bridge post; press E / Pad A to take position.", "用 WASD／左摇杆走到沈砾附近金色桥头守位，按 E／手柄 A 就位。"),
            ("s00.post.taken", "You take the bridge post beside Shen Li. The cook, wounded soldier and young shield-bearer are all safe; you face the approaching troops together.", "你在沈砾身旁站定桥头守位。炊事兵、伤兵和年轻士兵都已撤离，你们一起望向逼近的敌军。"),
            ("s00.post.hold_prompt", "Hold the post. Choose 'Watch the opposite bank' when ready; the third bell is still ahead.", "守住桥头。准备好后选择“观察对岸”，第三声号钟尚未响起。"),
            ("s00.station.post.far", "Reach Shen Li's amber bridge post with WASD / left stick, then press E / Pad A.", "用 WASD／左摇杆走到沈砾身边的金色桥头守位，再按 E／手柄 A。"),
            ("s00.station.lookout.far", "Reach the amber lookout with WASD / left stick, then press E / Pad A to see what moved.", "用 WASD／左摇杆走到金色瞭望点，再按 E／手柄 A 查看对岸动静。"),
            ("s00.station.cable.far", "Return to Shen Li's amber cable post with WASD / left stick, then press E / Pad A.", "用 WASD／左摇杆回到沈砾身边的金色缆桩，再按 E／手柄 A。"),
            ("s00.station.post.near", "At Shen Li's amber bridge post: press E / Pad A to take position. WASD / left stick to reposition.", "已到沈砾身边金色桥头守位：按 E／手柄 A 站定，WASD／左摇杆可调整位置。"),
            ("s00.station.lookout.near", "At the amber lookout: press E / Pad A to see what moved. WASD / left stick to reposition.", "已到金色瞭望点：按 E／手柄 A 查看对岸动静，WASD／左摇杆可调整位置。"),
            ("s00.station.cable.near", "At Shen Li's amber cable post: press E / Pad A to brace it. WASD / left stick to reposition.", "已到沈砾身边金色缆桩：按 E／手柄 A 扶住缆索，WASD／左摇杆可调整位置。"),
            ("s00.bell2.narration", "The second bell rolls across the bridge. On the far bank, the lamps withdraw one by one. Shen Li grips the cable and looks across the span.", "第二声号钟传过浮桥。对岸的灯火一盏接一盏收起。沈砾攥住缆索，望向桥的另一端。"),
            ("s00.bell2.prompt", "The lights are going dark. Use WASD / left stick to reach the amber lookout, then E / Pad A to identify the movement.", "灯火正一盏盏熄灭。用 WASD／左摇杆走到桥上金色瞭望点，再按 E／手柄 A 辨认动静。"),
            ("s00.warn.narration", "Three armed silhouettes appear where the far-bank lamps vanished. You cannot make out their uniforms. You warn Shen Li and the bridge crew. The cable is still under strain.", "对岸熄灯的地方出现三道人影。你看不清他们穿哪一边的军服，便朝沈砾和桥头同伴示警。缆索仍绷得发紧。"),
            ("s00.warn.prompt", "WASD / left stick: return to Shen Li's amber cable post; press E / Pad A to hold the cable. The bridgehead is still exposed.", "用 WASD／左摇杆返回沈砾身边金色缆桩，按 E／手柄 A 一起扶住缆索。桥头仍无遮拦。"),
            ("s00.cable.held", "You brace the strained cable beside Shen Li, hauling the spare coil onto the clamp. For a moment it holds. There is still movement across the river.", "你在沈砾身边扶住缆索，把送来的绳卷拉上缆桩。缆索暂时稳住。河对岸还有动静。"),
            ("s00.cable.prompt", "Hold the cable. There are spears at the bridgehead. The fight is about to begin. Choose Attack or Guard when your turn appears.", "继续扶住缆索。桥头有人举矛逼近，战斗即将开始。轮到你时选择攻击或防御。"),
            ("s00.defense.unavailable", "The bridgehead fight is unavailable. Return to the entrance and try again.", "桥头战斗暂时无法开始。请返回入口后重试。"),
            ("s00.defense.not_started", "The bridgehead fight could not begin. Return to the entrance and try again.", "桥头战斗未能开始。请返回入口后重试。"),
            ("s00.defense.narration", "Spear points reach the bridgehead. On the dark far bank, you can no longer make out the figures. Shen Li grips the cable as you turn to hold the crossing.", "持矛的人逼到桥头。对岸已经看不清人影。沈砾攥紧缆索，你转身守桥。"),
            ("s00.defense.prompt", "On your turn, choose Attack or Guard. The enemy soldiers act on their own turns.", "轮到你行动时选择攻击或防御；敌方士兵也会在他们的回合行动。"),
            ("s00.bell3.narration", "A third bell strikes. The bridgehead is held, but the far-side cable breaks in the firelight.", "第三声钟响了。桥头虽守住，对岸的缆索却在火光里崩断。"),
            ("s00.bell3.prompt", "The far span is sinking. The cable gave way before the fire reached it.", "远端桥身正在下沉。火还没烧到缆索，缆索就断了。"),
            ("s00.bell3.collapse", "The far span disappears under the water. Shen Li catches your hand: 'Don't look at the water. Look at me.' Torches close in; the crowd tears you apart.", "远端桥身沉入水下。沈砾抓住你的手：“别看水，看我。”四面火把亮起，人潮把你们冲开。"),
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
            ("s00.crossing.title", "S00 Whitewater Crossing · West Bridgehead Hold", "S00 白水渡浮桥 · 西桥头独守"),
            ("s00.crossing.status.hold", "Hold the west bridgehead alone — cover Shen Li across 3 bells.", "单人独守西桥头 — 掩护沈砾完成三声钟断缆。"),
            ("s00.crossing.status.third_bell", "Third bell tolls! Shen Li severs the main cable — bridge collapse ready!", "第三声钟响！沈砾斩断主缆，浮桥即将倾覆！"),
            ("s00.crossing.status.parry", "Shield parry absorbed the spear thrust (+1 Momentum) — Shen Li cuts on.", "举盾稳接长矛重刺，稳势 +1，沈砾继续砍缆。"),
            ("s00.crossing.status.repel", "Blade repel drove off the cable sapper (+1 Momentum) — cut preserved!", "挥刀逼退扑缆工兵，稳势 +1，本拍断缆保住！"),
            ("s00.crossing.status.stalled", "Sapper was not repelled — Shen Li's cable cut stalled this bell!", "未能逼退工兵，沈砾被迫暂避，本拍断缆进度受阻！"),
            ("s00.crossing.status.braced", "Braced through the spear lunge — Shen Li pushes the cut forward.", "硬扛长矛冲击，沈砾趁隙推进一拍断缆。"),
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
            ("m00.rollcall.closing.answered_third", "Han Qiao stops at your answer, looks up for three seconds, and closes the list with a trembling hand: 'That is all for today.'", "韩峤立即停下呼名，抬头三秒，手颤着合上名单：“今天的名单念到这里。”"),
            ("m00.rollcall.closing.answered", "Han Qiao stops at your answer, looks up for three seconds, and closes the list: 'That is all for today.'", "韩峤立即停下呼名，抬头三秒，合上名单：“今天的名单念到这里。”"),
            ("m00.rollcall.closing.left_crowd", "After three unanswered calls, Han Qiao closes the list and looks where you left. He sends someone to invite you behind the memorial.", "三遍无人应声。韩峤合上名单，看向你离开的方向，让人去巷口请你到碑后。"),
            ("m00.rollcall.closing.silent", "After three unanswered calls, Han Qiao closes the list and finds you in the crowd. He asks someone to invite you behind the memorial.", "三遍无人应声。韩峤合上名单，目光在人群里找到你，让人请你去碑后。"),
            ("m00.rollcall.guidance.closing", "The ceremony ends. Continue to the room behind the memorial.", "仪式散场；去石碑后的小屋。"),
            ("m00.rollcall.call", "Han Qiao (call {0}): '(Your name.)'", "韩峤（第{0}遍）：“（你的名字。）”"),
            ("m00.rollcall.guidance.left_crowd", "You have left the crowd. Han Qiao still completes all three calls; there is no response window.", "你已经离开人群。韩峤仍须念完三遍，没有新的应声选项。"),
            ("m00.rollcall.guidance.unanswered", "No answer this time. Han Qiao pauses before the next call.", "这一遍无人应声；韩峤停一拍，准备下一遍。"),
            ("m00.rollcall.guidance.respond", "Answer now, remain silent, or leave the crowd.", "你可以现在应声、保持沉默，或离开人群。"),
            ("m00.rollcall.choice.answer", "Answer: Here.", "应声：“在。”"),
            ("m00.rollcall.choice.silent", "Remain silent", "继续沉默"),
            ("m00.rollcall.choice.leave", "Leave the crowd", "离开人群"),
            ("m00.rollcall.title", "THE TWELFTH-YEAR ROLL CALL", "第十二年的点名"),
            ("m00.rollcall.continue", "Continue", "继续"),
            ("m00.meeting.opening", "Han Qiao points to the seat across the table: 'Sit down and have something warm. ...You're not dead.'", "韩峤（指了指桌对面的座位）：坐下吃口热饭吧。……你没死。"),
            ("m00.meeting.choice.reported_dead", "The battle report says I died.", "战报上写我死了。"),
            ("m00.meeting.choice.recognized", "You recognized me.", "你认出我了。"),
            ("m00.meeting.choice.where_shen_li", "Where is Shen Li?", "沈砾呢？"),
            ("m00.meeting.ransom_count", "Han Qiao: 'I knew some people were still alive. I've brought a few back.'\nYou: 'How many?'\nHan Qiao: 'Forty-one, since the ceasefire.'", "韩峤：我知道还有人活着。我接回过一些。\n你：多少？\n韩峤：四十一个。从停战到现在。"),
            ("m00.meeting.follow_up.among_them", "You: 'Was she among those forty-one?'", "你：那四十一个人里，有她吗？"),
            ("m00.meeting.follow_up.where_shen_li", "You: 'Where is Shen Li?'", "你：沈砾呢？"),
            ("m00.meeting.response", "Han Qiao: 'She isn't on the list I have.' (A pause.) Word came from Red Salt a few days ago: before the Mirror Bay summit, mine owner Russ is moving laborers to split them up and transport them. Do you want me to investigate, or should we find a ship first?", "韩峤：不在我手里的名单里。（停）前些天赤盐传回消息，矿主鲁斯在镜湾会盟前调动劳力，要把人拆散转运。你想让我去查，还是先想办法弄一条船？"),
            ("m00.meeting.choice.bridge_broke", "The report says the enemy burned the bridge. But I remember the bridge broke first.", "战报说桥被敌军烧了。可我记得，桥是先断的。"),
            ("m00.meeting.choice.find_ship", "Find a ship first. I want to go to Red Salt.", "先弄船。我要去赤盐。"),
            ("m00.meeting.closing", "Han Qiao pauses. 'We'll discuss the ship at the harbor office tomorrow. Tonight, go see Auntie Jiang in West Lane. You left her as your emergency contact twelve years ago; she's been receiving the death benefits in your name ever since.'\n\n(Han Qiao gets up to pour tea. His ransom ledger lies open on the table. On the last page, your name has been inked out, written back in, and inked out again.)\n\nThe camera holds on that page.", "韩峤（停了一拍）：船的事，明天来港务署谈。你今晚先去西巷看一眼姜婶——十二年前你留的紧急联系人是她，抚恤一直发在她手里。\n\n（韩峤起身去倒茶。桌上，他的赎俘账册摊开着。最后一页，你的名字被墨涂过，涂了又写，写了又涂。）\n\n镜头停在那一页。"),
            // Pause-menu text speed captions (SoundwellTextSpeed.Caption).
            // Source of truth: tools/localization/strings/settings_text_speed.json.
            ("settings.text_speed.slow", "Text speed: slow", "文字速度：慢"),
            ("settings.text_speed.normal", "Text speed: normal", "文字速度：中"),
            ("settings.text_speed.fast", "Text speed: fast", "文字速度：快"),
            ("settings.text_speed.instant", "Text speed: instant", "文字速度：立即"),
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
            if (!AssetDatabase.IsValidFolder("Assets/Game/Resources/Soundwell"))
                throw new InvalidOperationException("Saved game-owned Soundwell resources are missing.");
            AssetDatabase.CreateFolder("Assets/Game/Resources/Soundwell", "Localization");
            var shared = ScriptableObject.CreateInstance<SharedTableData>();
            shared.TableCollectionName = "Soundwell UI";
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
                    throw new InvalidOperationException("Incorrect saved Soundwell UI key: " + item.key);
            Debug.Log("RPG_SOUNDWELL_LOCALIZATION_VALIDATED");
        }
    }
}
