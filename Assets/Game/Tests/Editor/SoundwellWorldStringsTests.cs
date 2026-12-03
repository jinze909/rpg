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
