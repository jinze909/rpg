using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M16 来信: settled RC-03 (Baiji), RC-04 (Ding Yue) and
    /// ST-03 (Zhongling) cases each leave one letter on the desk, worded by
    /// the outcome actually saved; unsettled ones leave none.
    /// </summary>
    public sealed class M16RegionalLettersTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void RecordBaiji(RC03Resolution resolution, Func<string, int> read, Action<string, int> write)
        {
            bool stay = resolution == RC03Resolution.StayOneYearByConsent;
            Assert.That(RC03BaijiMineFacts.TryRecord(new RC03BaijiMineRecord(
                RC03IslandVisits.All, resolution, true, true, stay, true), read, write), Is.True);
        }

        private static void RecordReef(RC04Resolution resolution, Func<string, int> read, Action<string, int> write)
        {
            bool song = resolution == RC04Resolution.KillMimicBeastWithAyuanSong;
            bool decoy = resolution == RC04Resolution.KillMimicBeastWithPreparedDecoy;
            Assert.That(RC04DingYueReefFacts.TryRecord(new RC04ReefRecord(
                RC04DingYueReefFacts.RequiredListeningRounds, song, resolution, decoy), read, write), Is.True);
        }

        private static void RecordBathhouse(ST03BathhouseChoice choice, Func<string, int> read, Action<string, int> write)
        {
            Assert.That(ST03BathhouseFacts.TryRecord(new ST03BathhouseRecord(
                choice, true, true, true, true), read, write), Is.True);
        }

        [Test]
        public void OnlySettledCasesPutALetterOnTheDesk()
        {
            var none = new Dictionary<string, int>();
            M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(none);
            M16DeliveredLettersFlags plain = M16EpilogueFacts.EvaluateEligibleLetters(Reader(none));
            Assert.That(plain & (M16DeliveredLettersFlags.RC03Baiji | M16DeliveredLettersFlags.RC04DingYue |
                M16DeliveredLettersFlags.ST03Bathhouse), Is.EqualTo(M16DeliveredLettersFlags.None));

            var all = new Dictionary<string, int>();
            M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(all, moreCases: (read, write) =>
            {
                RecordBaiji(RC03Resolution.AmendCharterWithSuccessors, read, write);
                RecordReef(RC04Resolution.BringDingYueBack, read, write);
                RecordBathhouse(ST03BathhouseChoice.ReopenWithSubsidizedHours, read, write);
            });
            M16DeliveredLettersFlags eligible = M16EpilogueFacts.EvaluateEligibleLetters(Reader(all));
            Assert.That(eligible & M16DeliveredLettersFlags.RC03Baiji, Is.Not.EqualTo(M16DeliveredLettersFlags.None));
            Assert.That(eligible & M16DeliveredLettersFlags.RC04DingYue, Is.Not.EqualTo(M16DeliveredLettersFlags.None));
            Assert.That(eligible & M16DeliveredLettersFlags.ST03Bathhouse, Is.Not.EqualTo(M16DeliveredLettersFlags.None));
            Assert.That(eligible & ~M16DeliveredLettersFlags.AllTracked, Is.EqualTo(M16DeliveredLettersFlags.None));
        }

        [Test]
        public void BaijiLettersFollowTheSavedResolution()
        {
            AssertLetter(M16DeliveredLettersFlags.RC03Baiji,
                (r, w) => RecordBaiji(RC03Resolution.AmendCharterWithSuccessors, r, w),
                "白矶岛来信", "罗会长和蓝箬一起署的名", "signed by Chairman Luo and Lan Ruo together", "m16-letter-baiji");
            AssertLetter(M16DeliveredLettersFlags.RC03Baiji,
                (r, w) => RecordBaiji(RC03Resolution.SecretlyEvacuateLanRuo, r, w),
                "回执", "没有一个字提蓝箬", "not one word about Lan Ruo", null);
            AssertLetter(M16DeliveredLettersFlags.RC03Baiji,
                (r, w) => RecordBaiji(RC03Resolution.StayOneYearByConsent, r, w),
                "白矶岛来信", "约好的一年已经满了", "The year you agreed on is up", null);
        }

        [Test]
        public void DingYueLettersFollowTheSavedResolution()
        {
            AssertLetter(M16DeliveredLettersFlags.RC04DingYue,
                (r, w) => RecordReef(RC04Resolution.BringDingYueBack, r, w),
                "丁岳来信", "赔偿还在谈", "compensation is still being talked over", "m16-letter-ding-yue");
            AssertLetter(M16DeliveredLettersFlags.RC04DingYue,
                (r, w) => RecordReef(RC04Resolution.LeaveWithSignalBeacon, r, w),
                "丁岳礁的消息", "礁上没人值守", "no one is out on the reef", null);
            AssertLetter(M16DeliveredLettersFlags.RC04DingYue,
                (r, w) => RecordReef(RC04Resolution.KillMimicBeastWithPreparedDecoy, r, w),
                "丁岳来信", "再没有借声兽应答", "Nothing answers in the night", null);
        }

        [Test]
        public void ZhonglingLettersFollowTheSavedChoice()
        {
            AssertLetter(M16DeliveredLettersFlags.ST03Bathhouse,
                (r, w) => RecordBathhouse(ST03BathhouseChoice.ReopenWithSubsidizedHours, r, w),
                "钟岭来信", "伍肃守着柜台", "Wu Su keeps the counter", "m16-letter-zhongling");
            AssertLetter(M16DeliveredLettersFlags.ST03Bathhouse,
                (r, w) => RecordBathhouse(ST03BathhouseChoice.ElderRunLaundryBackroom, r, w),
                "钟岭来信", "洗衣铺后间", "laundry's back room", null);
            AssertLetter(M16DeliveredLettersFlags.ST03Bathhouse,
                (r, w) => RecordBathhouse(ST03BathhouseChoice.SellAndRelocateToCareHome, r, w),
                "钟岭来信", "原址没有再挂新牌", "no new sign went up", null);
        }

        // Reads the desk in order until the wanted letter opens, checking its
        // button label first and its text in both languages.
        private static void AssertLetter(M16DeliveredLettersFlags letter,
            Action<Func<string, int>, Action<string, int>> record,
            string buttonZh, string bodyZh, string bodyEn, string capture)
        {
            var root = new GameObject("M16 regional letter");
            string language = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values, moreCases: record);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                    (key, value) => values[key] = value))
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(host.TryOpen(), Is.True);
                    Assert.That(host.Session.EligibleLetters & letter, Is.EqualTo(letter));
                    var view = host.ActiveView;
                    view.ProceedToDeskButton.onClick.Invoke();
                    bool opened = false;
                    for (int i = 0; i < 8 && !opened; i++)
                    {
                        string label = view.ReadNextLetterButton.GetComponentInChildren<Text>().text;
                        view.ReadNextLetterButton.onClick.Invoke();
                        if (view.LastReadLetter == letter)
                        {
                            opened = true;
                            StringAssert.Contains(buttonZh, label);
                        }
                    }
                    Assert.That(opened, Is.True, "the letter is on the desk");
                    StringAssert.Contains(bodyZh, view.Pager.FullText.Replace("\n", ""));
                    view.Pager.FinishAll();
                    if (capture != null)
                        RpgFrameCapture.CaptureStoryCanvas(view.Body.GetComponentInParent<Canvas>(), capture + "-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains(bodyEn, view.Pager.FullText.Replace("\n", " "));
                    view.Pager.FinishAll();
                    if (capture != null)
                        RpgFrameCapture.CaptureStoryCanvas(view.Body.GetComponentInParent<Canvas>(), capture + "-en");
                    Assert.That(host.Session.LettersRead & letter, Is.EqualTo(letter));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
