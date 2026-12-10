using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization.Tables;

namespace Rpg.Tests.Editor
{
    // Story 003 presents its choices, danger cues, surveyor replies and
    // earned reward in both supported languages. A newly authored StringTable
    // key may never silently fall back to an English/raw key in the trial.
    public sealed class EchoWellLocalizedRescueCopyTests
    {
        [Test]
        public void AdaptiveLocalizedTitleSamplingClipsToActualCaptureRect()
        {
            var pixels = new Color32[120 * 80];
            var bright = new Color32(235, 235, 235, 255);
            pixels[62 * 120 + 20] = bright;
            pixels[62 * 120 + 28] = bright;
            pixels[62 * 120 + 60] = bright; // outside title
            var title = new RectInt(10, 50, 30, 25);
            int count = EchoWellSmokeHost.CountLocalizedGlyphPixels(
                pixels, 120, 80, title);
            Assert.That(count, Is.EqualTo(2));
            Assert.That(EchoWellSmokeHost.CountLocalizedGlyphPixels(
                pixels, 120, 80, new RectInt(130, 100, 15, 20)), Is.Zero);
            Assert.That(EchoWellSmokeHost.CountLocalizedGlyphPixels(
                pixels, 120, 80, new RectInt(0, 0, 0, 20)), Is.Zero);
        }

        // A formation choice changes an actual ORK battle rule. Players must
        // see the stepping tradeoff before committing to the encounter in
        // either shipped language, rather than only a mode name.
        [Test]
        public void FormationToggleExplainsSteppingInBothLanguages()
        {
            var en = Resources.Load<StringTable>("Localization/RpgUI-en");
            var zh = Resources.Load<StringTable>("Localization/RpgUI-zh-Hans");
            Assert.That(en, Is.Not.Null);
            Assert.That(zh, Is.Not.Null);
            Assert.That(en.GetEntry("entry.formation_fixed")?.LocalizedValue,
                Does.Contain("no steps"));
            Assert.That(en.GetEntry("entry.formation_mobile")?.LocalizedValue,
                Does.Contain("step + act"));
            Assert.That(zh.GetEntry("entry.formation_fixed")?.LocalizedValue,
                Does.Contain("不走位"));
            Assert.That(zh.GetEntry("entry.formation_mobile")?.LocalizedValue,
                Does.Contain("走位＋行动"));
        }

    }
}
