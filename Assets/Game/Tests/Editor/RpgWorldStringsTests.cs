using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Rpg.Tests.Editor
{
    // M9: copy added with the world overhaul (walk objectives, door
    // prompts, the interact fallback) lives in the saved EchoWell
    // StringTables, authored in both languages, not inline in code.
    public sealed class RpgWorldStringsTests
    {
        private static readonly string[] Keys =
        {
            "walk.interact",
            "walk.m01.west_lane.goal", "walk.m01.west_lane.arrive",
            "walk.m01.warehouse.goal", "walk.m01.warehouse.arrive",
            "walk.m03.camp.goal", "walk.m03.camp.arrive",
            "walk.m03.informant.goal", "walk.m03.informant.arrive",
            "walk.m02.harbor_office.goal", "walk.m02.harbor_office.arrive",
            "walk.m02.ferry_warehouse.goal", "walk.m02.ferry_warehouse.arrive",
            "walk.m02.harbor_archive.goal", "walk.m02.harbor_archive.arrive",
            "walk.m02.front_hall.goal", "walk.m02.front_hall.arrive",
            "walk.m02.qi_que_warehouse.goal", "walk.m02.qi_que_warehouse.arrive",
            "battle.s00.hint.attack", "battle.s00.hint.guard", "battle.s00.hint.leave",
            "battle.s00.hint.retry", "battle.s00.hint.continue", "battle.s00.braced",
            // M04 fog crossing and M06 mine-camp HUD (tools/localization/strings/m04_fog_m06_hud.json).
            "m04.fog.heading", "m04.fog.status.progress", "m04.fog.status.tally",
            "m04.fog.cue.last_result", "m04.fog.cue.leg_cleared", "m04.fog.cue.leg_failed",
            "m04.fog.cue.bearing", "m04.fog.cue.faint", "m04.fog.cue.receiver_lamp",
            "m04.fog.bearing.indistinct", "m04.fog.bearing.port",
            "m04.fog.bearing.ahead", "m04.fog.bearing.starboard",
            "m04.fog.cue_kind.clear_water", "m04.fog.cue_kind.reef_surf", "m04.fog.cue_kind.fog_bell",
            "m04.fog.cue_kind.signal_response", "m04.fog.cue_kind.false_echo",
            "m04.fog.result.safe_passage", "m04.fog.result.hazard_avoided",
            "m04.fog.result.signal_matched", "m04.fog.result.hull_scraped", "m04.fog.result.lost_bearing",
            "m04.fog.helm.focus", "m04.fog.helm.port", "m04.fog.helm.hold",
            "m04.fog.helm.starboard", "m04.fog.helm.slow", "m04.fog.helm.signal",
            "m04.fog.continue", "m04.fog.continue_failed",
            "m06.hud.corridor", "m06.hud.plan_settled", "m06.hud.recon",
            "m06.hud.prompt.pump_reunion", "m06.hud.prompt.escort_schedule",
            "m06.hud.prompt.guard_patrol", "m06.hud.prompt.supply_ledger",
            "m06.hud.prompt.mine_tunnel_pump", "explore.prompt.inspect",
            // tools/localization/strings/s00_whitewater_prologue.json
            "s00.title", "s00.subtitle", "s00.speaker_plate", "s00.speaker.sergeant",
            "s00.speaker.shen_li", "s00.speaker.han_qiao", "s00.skip_replay",
            "s00.button.back_to_entry", "s00.button.workshop", "s00.button.last_boat",
            "s00.button.help_cook", "s00.button.spare_rope", "s00.button.watch_bank",
            "s00.rollcall.narration", "s00.rollcall.prompt", "s00.rollcall.choice.here",
            "s00.rollcall.choice.nut", "s00.rollcall.choice.second_call", "s00.rollcall.reply.here",
            "s00.rollcall.reply.nut", "s00.rollcall.reply.second_call", "s00.rollcall.ma_xiaoliu",
            "s00.wrench.prompt", "s00.wrench.choice.why", "s00.wrench.choice.name",
            "s00.wrench.knock_twice", "s00.wrench.walk_prompt", "s00.clamp.first_knock",
            "s00.clamp.second_prompt", "s00.clamp.loosened", "s00.clamp.choose_prompt",
            "s00.clamp.choice.plate", "s00.clamp.choice.wedge", "s00.clamp.choice.demo",
            "s00.clamp.result.plate", "s00.clamp.result.wedge", "s00.clamp.result.demo",
            "s00.clamp.stretcher_prompt", "s00.workshop.plan", "s00.workshop.prompt",
            "s00.workshop.choice.come", "s00.workshop.choice.later", "s00.workshop.choice.nut",
            "s00.workshop.reply.come", "s00.workshop.reply.later", "s00.workshop.reply.nut",
            "s00.workshop.river_cry", "s00.rescue.splash", "s00.rescue.choose_prompt",
            "s00.rescue.choice.self", "s00.rescue.choice.shen_li", "s00.rescue.choice.soldiers",
            "s00.rescue.plan.self", "s00.rescue.plan.shen_li", "s00.rescue.plan.soldiers",
            "s00.rescue.plan_prompt", "s00.rescue.cue.at_station", "s00.rescue.cue.not_at_station",
            "s00.rescue.done.self", "s00.rescue.done.shen_li", "s00.rescue.done.soldiers",
            "s00.rescue.medics", "s00.rescue.boarded", "s00.evac.cook_collapses",
            "s00.evac.intro_prompt", "s00.evac.pickup.beside", "s00.evac.pickup.return_lane",
            "s00.evac.pickup.walk_beside", "s00.evac.pickup.return_lane_help",
            "s00.evac.pickup.too_far", "s00.evac.lift.cook", "s00.evac.lift.wounded",
            "s00.evac.lift.shield", "s00.evac.lead_prompt", "s00.evac.follow.stopped",
            "s00.evac.follow.fell_behind", "s00.evac.follow.following", "s00.evac.status.wait",
            "s00.evac.status.follow", "s00.evac.safe_line.ready", "s00.evac.safe_line.return_lane",
            "s00.evac.deliver.return_lane", "s00.evac.deliver.not_at_line", "s00.evac.deliver.wait",
            "s00.evac.next.wounded", "s00.evac.next.shield", "s00.evac.next_prompt",
            "s00.evac.all_across", "s00.rope.prompt", "s00.rope.first_bell", "s00.rope.post_prompt",
            "s00.post.taken", "s00.post.hold_prompt", "s00.station.post.far",
            "s00.station.lookout.far", "s00.station.cable.far", "s00.station.post.near",
            "s00.station.lookout.near", "s00.station.cable.near", "s00.bell2.narration",
            "s00.bell2.prompt", "s00.warn.narration", "s00.warn.prompt", "s00.cable.held",
            "s00.cable.prompt", "s00.defense.unavailable", "s00.defense.not_started",
            "s00.defense.narration", "s00.defense.prompt", "s00.bell3.narration",
            "s00.bell3.prompt", "s00.bell3.collapse", "s00.epilogue.card",
            "s00.bridgehead.card.hero", "s00.bridgehead.card.enemy",
            "s00.bridgehead.readout.thrust", "s00.bridgehead.readout.ready",
            "s00.bridgehead.readout.cable", "s00.bridgehead.command.attack",
            "s00.bridgehead.command.guard", "s00.bridgehead.command.retry",
            "s00.bridgehead.command.continue", "s00.bridgehead.command.leave",
            "s00.aftermath.prompt.seek", "s00.aftermath.prompt.help",
            "s00.aftermath.prompt.south", "s00.aftermath.prompt.east", "s00.aftermath.prompt.lift",
            "s00.aftermath.prompt.hatch", "s00.aftermath.prompt.lift_patient",
            "s00.aftermath.prompt.return", "s00.aftermath.prompt.retreat",
            // S00 bridgehead tutorial (tools/localization/strings/s00_battle_hud.json).
            "s00.tutorial.hint.t1", "s00.tutorial.hint.t2", "s00.tutorial.hint.t3",
            "s00.tutorial.hint.t4", "s00.tutorial.hint.t5", "s00.tutorial.hint.t6",
            "s00.tutorial.hint.t7", "s00.tutorial.hint.fallback.heavy",
            "s00.tutorial.hint.fallback.sway", "s00.tutorial.hint.fallback.open_and_thrust",
            "s00.tutorial.hint.fallback.open", "s00.tutorial.hint.fallback.thrust",
            "s00.tutorial.hint.fallback.quiet", "s00.tutorial.shout.shen_li_t4",
            "s00.tutorial.intent.advance", "s00.tutorial.intent.thrust", "s00.tutorial.intent.brace",
            "s00.tutorial.intent.heavy", "s00.tutorial.intent.sway", "s00.tutorial.intent.off_balance",
            "s00.tutorial.intent.down", "s00.tutorial.command.attack_target",
            "s00.tutorial.command.shield", "s00.tutorial.command.steady", "s00.tutorial.card.enemy",
            "s00.tutorial.help.attack", "s00.tutorial.help.shield", "s00.tutorial.help.steady",
            "s00.tutorial.help.preview", "s00.tutorial.help.retry",
            // tools/localization/strings/m00_rollcall_meeting.json
            "m00.rollcall.closing.answered_third", "m00.rollcall.closing.answered",
            "m00.rollcall.closing.left_crowd", "m00.rollcall.closing.silent",
            "m00.rollcall.guidance.closing", "m00.rollcall.call",
            "m00.rollcall.guidance.left_crowd", "m00.rollcall.guidance.unanswered",
            "m00.rollcall.guidance.respond", "m00.rollcall.choice.answer",
            "m00.rollcall.choice.silent", "m00.rollcall.choice.leave", "m00.rollcall.title",
            "m00.rollcall.continue", "m00.meeting.opening", "m00.meeting.choice.reported_dead",
            "m00.meeting.choice.recognized", "m00.meeting.choice.where_shen_li",
            "m00.meeting.ransom_count", "m00.meeting.follow_up.among_them",
            "m00.meeting.follow_up.where_shen_li", "m00.meeting.response",
            "m00.meeting.choice.bridge_broke", "m00.meeting.choice.find_ship",
            "m00.meeting.closing",
            // tools/localization/strings/m00_meeting_view.json
            "m00.meeting.heading", "m00.meeting.continue",
            // tools/localization/strings/m00_memorial_square.json
            "m00.memorial.chapter.title", "m00.memorial.chapter.subtitle", "m00.memorial.opening",
            "m00.memorial.nameplate.square_day", "m00.memorial.roll_call.caption",
            "m00.memorial.stage.forgot_line", "m00.memorial.stage.crowd_laughs",
            "m00.memorial.controls.fallback.move", "m00.memorial.controls.fallback.interact",
            "m00.memorial.controls.fallback.confirm", "m00.memorial.objective.statue_near",
            "m00.memorial.objective.statue_far", "m00.memorial.objective.old_woman_near",
            "m00.memorial.objective.old_woman_far", "m00.memorial.objective.stage_near",
            "m00.memorial.objective.stage_wait", "m00.memorial.objective.stage_far",
            "m00.memorial.statue.inscription", "m00.memorial.statue.narration",
            "m00.memorial.nameplate.epitaph", "m00.memorial.stage.loud_line",
            "m00.memorial.old_woman.narration", "m00.memorial.nameplate.old_woman",
            "m00.memorial.stage.stuck", "m00.memorial.nameplate.xiaodou",
            "m00.memorial.nameplate.statue_reaction", "m00.memorial.xiaodou.outcome.prompt",
            "m00.memorial.xiaodou.outcome.find_someone", "m00.memorial.xiaodou.outcome.stay",
            "m00.memorial.roll_call.instruction", "m00.memorial.nameplate.square",
            "m00.memorial.pause.heading.confirm", "m00.memorial.pause.heading",
            "m00.memorial.pause.message.confirm", "m00.memorial.pause.message",
            "m00.memorial.pause.cancel", "m00.memorial.pause.continue",
            "m00.memorial.pause.confirm_return", "m00.memorial.pause.return",
            "m00.memorial.pause.sound_off", "m00.memorial.pause.sound_on", "m00.memorial.controls",
            "m00.memorial.statue.reaction.nose", "m00.memorial.statue.reaction.cloak",
            "m00.memorial.statue.reaction.take_down", "m00.memorial.statue.reaction.who_paid",
            "m00.memorial.statue.aftermath.nose", "m00.memorial.statue.aftermath.cloak",
            "m00.memorial.statue.aftermath.take_down", "m00.memorial.statue.aftermath.who_paid",
            "m00.memorial.xiaodou.choice.prompt", "m00.memorial.xiaodou.choice.find_someone",
            "m00.memorial.xiaodou.choice.stay",
            // tools/localization/strings/settings_text_speed.json
            "settings.text_speed.slow", "settings.text_speed.normal", "settings.text_speed.fast",
            "settings.text_speed.instant",
            // tools/localization/strings/m01_dock_briefing.json
            "m01.dock.lead.official_dock", "m01.dock.lead.old_guard",
            "m01.dock.lead.merchant_route", "m01.dock.opening",
            "m01.dock.cake", "m01.dock.routes.headline",
            "m01.dock.opening.reply.old_debt", "m01.dock.opening.reply.ugly_cup",
            "m01.dock.opening.reply.need_ship", "m01.dock.routes.ask.official_dock",
            "m01.dock.routes.ask.old_guard", "m01.dock.routes.ask.merchant_route",
            "m01.dock.heading", "m01.dock.action.take_cake",
            "m01.dock.action.leave",
            // tools/localization/strings/m10_world_notice.json
            "m10.notice.heading", "m10.notice.body", "m10.notice.acknowledge",
            // tools/localization/strings/m08_night_town.json
            "walk.m08.night.goal", "walk.m08.rest.arrive", "walk.m08.quay.goal",
            "walk.m08.quay.arrive", "walk.m08.board.goal", "walk.m08.board.arrive",
            "walk.m08.rest.title", "walk.m08.rest.body", "walk.m08.refusal.body",
            "walk.m08.card.continue", "walk.m08.qi_que.goal", "walk.m08.qi_que.arrive",
            "walk.m08.ledger.arrive",
            "walk.m09.shipwright_fee.goal",
            "walk.m09.shipwright_fee.arrive",
            "m09.shipwright_fee.heading",
            "m09.shipwright_fee.body",
            // tools/localization/strings/m01_west_lane.json
            "m01.west_lane.heading", "m01.west_lane.at_door",
            "m01.west_lane.action.knock", "m01.west_lane.iron_box",
            "m01.west_lane.action.open_box", "m01.west_lane.pension",
            "m01.west_lane.choice.register", "m01.west_lane.choice.keep_unregistered",
            "m01.west_lane.choice.missing_return", "m01.west_lane.choice.leave",
            "m01.west_lane.action.warehouse", "m01.west_lane.outcome.register",
            "m01.west_lane.outcome.keep_unregistered", "m01.west_lane.outcome.public_witness_warning",
            "m01.west_lane.outcome.missing_return", "m01.west_lane.outcome.leave",
            // tools/localization/strings/m01_xiaodou_greeting.json
            "m01.xiaodou_greeting.answered", "m01.xiaodou_greeting.prompted",
            "m01.xiaodou_greeting.unknown",
            // tools/localization/strings/m02_harbor_desk.json
            "m02.harbor_desk.opening", "m02.harbor_desk.list_unmatched",
            "m02.harbor_desk.intro.stamped", "m02.harbor_desk.intro.carrying_petition",
            "m02.harbor_desk.intro.kept_unregistered", "m02.harbor_desk.intro.undecided",
            "m02.harbor_desk.result.present_registration", "m02.harbor_desk.result.qi_que_ship",
            "m02.harbor_desk.result.lu_jun_escort", "m02.harbor_desk.result.transfer_list",
            "m02.harbor_desk.title", "m02.harbor_desk.action.present_petition",
            "m02.harbor_desk.action.qi_que_ship", "m02.harbor_desk.action.lu_jun_escort",
            "m02.harbor_desk.action.transfer_list", "m02.harbor_desk.action.discussed",
            "m02.harbor_desk.leave",
            "m02.missing_return.declined",
            "m02.missing_return.approved",
            "m02.missing_return.no_grounds",
            "m02.missing_return.report_draft",
            "m02.missing_return.list_check",
            "m02.missing_return.arrival",
            "m02.missing_return.carried.report_draft",
            "m02.missing_return.carried.warrant",
            "m02.missing_return.carried.empty_handed",
            "m02.missing_return.han_qiao_looks_up",
            "m02.missing_return.title",
            "m02.missing_return.request",
            "m02.missing_return.stamp",
            "m02.missing_return.leave",
            "m02.bridge_inquiry.intro.ferry_warehouse",
            "m02.bridge_inquiry.intro.harbor_archive",
            "m02.bridge_inquiry.intro.finished",
            "m02.bridge_inquiry.clue.clean_cable_cut",
            "m02.bridge_inquiry.clue.ferryman_log",
            "m02.bridge_inquiry.clue.third_bell_signal",
            "m02.bridge_inquiry.clue.war_report_draft",
            "m02.bridge_inquiry.title",
            "m02.bridge_inquiry.action.examine_cable",
            "m02.bridge_inquiry.action.read_log",
            "m02.bridge_inquiry.action.ask_bells",
            "m02.bridge_inquiry.action.seen",
            "m02.bridge_inquiry.action.read_draft",
            "m02.bridge_inquiry.continue.walk_to_archive",
            "m02.bridge_inquiry.continue.to_archive",
            "m02.bridge_inquiry.continue.leave_archive",
            "m02.bridge_inquiry.continue.complete",
            "m02.qi_que_night.at_warehouse",
            "m02.qi_que_night.confronting_debt",
            "m02.qi_que_night.offering_cake.after_debt",
            "m02.qi_que_night.offering_cake",
            "m02.qi_que_night.reviewing_chart",
            "m02.qi_que_night.finished",
            "m02.qi_que_night.title",
            "m02.qi_que_night.action.ask_about_loan",
            "m02.qi_que_night.action.go_over",
            "m02.qi_que_night.action.hear_her_out",
            "m02.qi_que_night.action.look_at_chart",
            "m02.qi_que_night.action.take_cake",
            "m02.qi_que_night.action.say_goodnight",
            "m02.harbor_visit.clue.clean_cable_cut",
            "m02.harbor_visit.clue.ferryman_log",
            "m02.harbor_visit.clue.third_bell_signal",
            "m02.harbor_visit.clue.war_report_draft",
        };

        [Test]
        public void WorldWalkCopyIsAuthoredInBothSavedTables()
        {
            var english = Resources.Load<StringTable>("Localization/RpgUI-en");
            var chinese = Resources.Load<StringTable>("Localization/RpgUI-zh-Hans");
            Assert.That(english, Is.Not.Null);
            Assert.That(chinese, Is.Not.Null);
            foreach (string key in Keys)
            {
                string en = english.GetEntry(key)?.LocalizedValue;
                string zh = chinese.GetEntry(key)?.LocalizedValue;
                Assert.That(en, Is.Not.Null.And.Not.Empty, key + " (en)");
                Assert.That(zh, Is.Not.Null.And.Not.Empty, key + " (zh)");
                Assert.That(zh, Is.Not.EqualTo(en), key + " must be translated.");
                Assert.That(RpgUiLocalization.Get(key, RpgUiLocalization.English), Is.EqualTo(en));
                Assert.That(RpgUiLocalization.Get(key, RpgUiLocalization.Chinese), Is.EqualTo(zh));
                if (key.EndsWith(".arrive"))
                {
                    Assert.That(en, Does.Contain("{0}"), key + " names the interact key (en).");
                    Assert.That(zh, Does.Contain("{0}"), key + " names the interact key (zh).");
                }
            }
        }
    }
}
