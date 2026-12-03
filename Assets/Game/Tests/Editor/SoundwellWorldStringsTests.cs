using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Rpg.Tests.Editor
{
    // M9: copy added with the world overhaul (walk objectives, door
    // prompts, the interact fallback) lives in the saved Soundwell
    // StringTables, authored in both languages, not inline in code.
    public sealed class SoundwellWorldStringsTests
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
        };

        [Test]
        public void WorldWalkCopyIsAuthoredInBothSavedTables()
        {
            var english = Resources.Load<StringTable>("Soundwell/Localization/SoundwellUI-en");
            var chinese = Resources.Load<StringTable>("Soundwell/Localization/SoundwellUI-zh-Hans");
            Assert.That(english, Is.Not.Null);
            Assert.That(chinese, Is.Not.Null);
            foreach (string key in Keys)
            {
                string en = english.GetEntry(key)?.LocalizedValue;
                string zh = chinese.GetEntry(key)?.LocalizedValue;
                Assert.That(en, Is.Not.Null.And.Not.Empty, key + " (en)");
                Assert.That(zh, Is.Not.Null.And.Not.Empty, key + " (zh)");
                Assert.That(zh, Is.Not.EqualTo(en), key + " must be translated.");
                Assert.That(SoundwellUiLocalization.Get(key, SoundwellUiLocalization.English), Is.EqualTo(en));
                Assert.That(SoundwellUiLocalization.Get(key, SoundwellUiLocalization.Chinese), Is.EqualTo(zh));
                if (key.EndsWith(".arrive"))
                {
                    Assert.That(en, Does.Contain("{0}"), key + " names the interact key (en).");
                    Assert.That(zh, Does.Contain("{0}"), key + " names the interact key (zh).");
                }
            }
        }
    }
}
