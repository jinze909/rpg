using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// The S00 bridgehead tutorial copy that ships in the saved StringTables:
    /// each hint the rules can show fits the one-line banner, and no
    /// tutorial string gives the cable cut away before the third bell.
    /// </summary>
    public sealed class S00BridgeheadTutorialCopyTests
    {
        private const string TutorialPrefix = "s00.tutorial.";
        // The banner holds one line; the simulator's copy budget.
        private const int MaxChineseHintLength = 16;
        // Cutting words: the cable cut is the S00 third-bell reveal.
        private static readonly char[] SpoilerCharacters = { '切', '砍', '割', '断' };

        private static S00BridgeheadTutorialRules LoadRules() =>
            new S00BridgeheadTutorialRules(S00BridgeheadTutorialTuning.Load());

        private static IEnumerable<string> BannerKeys(S00BridgeheadTutorialRules rules)
        {
            foreach (S00TutorialHint hint in Enum.GetValues(typeof(S00TutorialHint)))
                yield return rules.HintKey(hint);
            yield return rules.ShenLiTurn4ShoutKey;
        }

        [Test]
        public void EveryTutorialHintIsAuthoredInBothLanguagesAndFitsTheBanner()
        {
            S00BridgeheadTutorialRules rules = LoadRules();
            var english = Resources.Load<StringTable>("Localization/RpgUI-en");
            var chinese = Resources.Load<StringTable>("Localization/RpgUI-zh-Hans");
            Assert.That(english, Is.Not.Null);
            Assert.That(chinese, Is.Not.Null);
            foreach (string key in BannerKeys(rules))
            {
                Assert.That(key, Does.StartWith(TutorialPrefix), "Tutorial banner copy uses the tutorial keys.");
                string en = english.GetEntry(key)?.LocalizedValue;
                string zh = chinese.GetEntry(key)?.LocalizedValue;
                Assert.That(en, Is.Not.Null.And.Not.Empty, key + " (en)");
                Assert.That(zh, Is.Not.Null.And.Not.Empty, key + " (zh)");
                Assert.That(zh, Is.Not.EqualTo(en), key + " must be translated.");
                Assert.That(zh.Length, Is.LessThanOrEqualTo(MaxChineseHintLength),
                    key + " must fit the one-line hint banner: " + zh);
            }
        }

        [Test]
        public void NoTutorialStringNamesTheCableCut()
        {
            var english = Resources.Load<StringTable>("Localization/RpgUI-en");
            var chinese = Resources.Load<StringTable>("Localization/RpgUI-zh-Hans");
            Assert.That(english, Is.Not.Null);
            Assert.That(chinese, Is.Not.Null);
            int checkedKeys = 0;
            foreach (var shared in english.SharedData.Entries)
            {
                if (shared.Key == null || !shared.Key.StartsWith(TutorialPrefix, StringComparison.Ordinal))
                    continue;
                checkedKeys++;
                foreach (StringTable table in new[] { english, chinese })
                {
                    string text = table.GetEntry(shared.Key)?.LocalizedValue ?? string.Empty;
                    Assert.That(text.IndexOfAny(SpoilerCharacters), Is.EqualTo(-1),
                        $"{shared.Key} ({table.LocaleIdentifier.Code}) gives the cable cut away: {text}");
                    StringAssert.DoesNotContain("cut", text.ToLowerInvariant(),
                        $"{shared.Key} ({table.LocaleIdentifier.Code}) gives the cable cut away.");
                }
            }
            Assert.That(checkedKeys, Is.GreaterThanOrEqualTo(14),
                "The tutorial hints, fallbacks and the Shen Li shout are in the saved tables.");
        }

        [Test]
        public void TheRetiredParryLineIsGone()
        {
            // It said Shen Li "cuts on" during the bridgehead fight.
            var english = Resources.Load<StringTable>("Localization/RpgUI-en");
            Assert.That(english, Is.Not.Null);
            Assert.That(english.SharedData.Contains("s00.crossing.status.parry"), Is.False);
        }
    }
}
