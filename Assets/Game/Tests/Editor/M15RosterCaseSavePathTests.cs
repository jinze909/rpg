using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Save path for the roster cases in the M15 roll call: the host reads
    /// RC-01 (kept marked dead), RC-02 (Shi Leng adopted) and RC-04 (Ding Yue
    /// brought ashore) from the save, so the names are read the way the
    /// session-level tests expect. Without the cases none of them is read.
    /// </summary>
    public sealed class M15RosterCaseSavePathTests
    {
        [Test]
        public void TheHostReadsTheSettledCasesFromTheSave()
        {
            string zh = OpenAndRead(values =>
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values,
                    borrowedName: RC02Resolution.AdoptAsShiLeng,
                    chenYanOutcome: RC01ChenYanOutcome.KeepMarkedDead,
                    moreCases: (read, write) => Assert.That(RC04DingYueReefFacts.TryRecord(
                        new RC04ReefRecord(RC04DingYueReefFacts.RequiredListeningRounds, false,
                            RC04Resolution.BringDingYueBack), read, write), Is.True),
                    recordM15: false));
            StringAssert.Contains("下一个名字是陈砚。念了三遍，没有人答。那个名字没有划去。", zh);
            StringAssert.Contains("丁岳：“在。”", zh);
            StringAssert.Contains("石棱：“在。”", zh);
        }

        [Test]
        public void WithoutTheCasesNoneOfTheirNamesIsRead()
        {
            string zh = OpenAndRead(values => { });
            Assert.That(zh, Does.Not.Contain("陈砚"));
            Assert.That(zh, Does.Not.Contain("丁岳"));
            Assert.That(zh, Does.Not.Contain("石棱"));
        }

        private static string OpenAndRead(Action<Dictionary<string, int>> seed)
        {
            var root = new GameObject("M15 roster case save path");
            string language = RpgUiLocalization.Language;
            var values = new Dictionary<string, int>();
            M15FinalRollCallHost host = null;
            try
            {
                seed(values);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                host = new M15FinalRollCallHost(root.transform, () => true, () => false, () => 0, null,
                    key => values.TryGetValue(key, out int value) ? value : 0,
                    (key, value) => values[key] = value);
                Assert.That(host.TryOpen(), Is.True);
                host.ActiveView.AuntJiangReaderButton.onClick.Invoke();
                return host.ActiveView.Pager.FullText;
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
