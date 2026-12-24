using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// ROSTER_CASES RC-05 回响 and SCENE_SCRIPT_M15 新增细节: Hao Lie's mother
    /// wipes the stele every month; only when all twelve of the third squad
    /// came down do they count off "all present" at the roll call, with Zheng
    /// Yuan among them once verified; those who stayed are noted as still on
    /// the mountain.
    /// </summary>
    public sealed class M15ThirdSquadTests
    {
        [Test]
        public void NoClosedCaseLeavesTheSquadAndMotherOut()
        {
            Assert.That(M15FinalRollCallSession.ReadThirdSquad(_ => 0).HasValue, Is.False);
            var session = new M15FinalRollCallSession(false, 2, null, 0, null, false, false, null, true);
            Assert.That(session.KnowsHaoLiesMother, Is.False);
            Assert.That(session.ThirdSquadPresent, Is.False);
            Assert.That(session.ZhengYuanVerified, Is.False);
            AssertScene(null, false, rollCall: new string[0], absent: new[] { "第三班", "仍在山中" },
                stele: null, capture: null);
        }

        [Test]
        public void PardonedSquadCountsOffAllPresent()
        {
            AssertScene(RC05Resolution.CivilianPardon, true,
                rollCall: new[] { "郝烈：“第三班，报数！”", "郝烈：“到齐。”",
                    "她没有站起来，她把手按在膝盖上，按了很久。", "报数的人里有一个是郑沅，他用的是自己的本名。" },
                absent: new[] { "仍在山中", "拄着拐的老妇人，一个字也没有说" },
                stele: "郝烈蹲在她旁边", capture: "m15-third-squad");
            AssertScene(RC05Resolution.CivilianPardon, false,
                rollCall: new[] { "郝烈：“到齐。”", "按了很久" },
                absent: new[] { "郑沅", "仍在山中" },
                stele: "郝烈蹲在她旁边", capture: null);
        }

        [Test]
        public void ZhengYuanLooksAtShiLengAndTheOldWomanWhenRc02AdoptedHim()
        {
            AssertScene(RC05Resolution.CivilianPardon, true,
                rollCall: new[] { "报数的人里有一个是郑沅，他用的是自己的本名。",
                    "他转头去看人群里的另一个年轻人，又看看那位拄着拐的老妇人，一个字也没有说。",
                    "石棱：“在。”" },
                absent: new[] { "仍在山中" },
                stele: "郝烈蹲在她旁边", capture: null, shiLeng: RC02Resolution.AdoptAsShiLeng);
            AssertScene(RC05Resolution.CivilianPardon, false,
                rollCall: new[] { "石棱：“在。”" },
                absent: new[] { "郑沅" },
                stele: "郝烈蹲在她旁边", capture: null, shiLeng: RC02Resolution.AdoptAsShiLeng);
        }

        [Test]
        public void SquadOnTheMountainIsNotedNotAnswered()
        {
            AssertScene(RC05Resolution.ContinueSmuggling, true,
                rollCall: new[] { "仍在山中" },
                absent: new[] { "到齐", "报数", "郑沅", "按了很久" },
                stele: "每个月都来擦一次", capture: null);
            AssertScene(RC05Resolution.EnlistUnderLuJun, false,
                rollCall: new string[0],
                absent: new[] { "第三班", "仍在山中" },
                stele: "每个月都来擦一次", capture: null);
        }

        private static void AssertScene(RC05Resolution? resolution, bool zhengYuan, string[] rollCall,
            string[] absent, string stele, string capture, RC02Resolution? shiLeng = null)
        {
            var root = new GameObject("M15 third squad");
            string language = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M15FinalRollCallSession(
                    false, 2, null, 0, null, false, false, resolution, zhengYuan,
                    shiLengResolution: shiLeng);
                view = new M15FinalRollCallView(root.transform, session, (r, i, s) => { });
                view.HanQiaoReaderButton.onClick.Invoke();
                string zh = view.Pager.FullText;
                foreach (string line in rollCall)
                    Assert.That(zh, Does.Contain(line), resolution?.ToString());
                foreach (string line in absent)
                    Assert.That(zh, Does.Not.Contain(line), resolution?.ToString());
                // Script order: all present, then his mother, then Zheng Yuan.
                for (int i = 1; i < rollCall.Length; i++)
                    Assert.That(zh.IndexOf(rollCall[i - 1], StringComparison.Ordinal),
                        Is.LessThan(zh.IndexOf(rollCall[i], StringComparison.Ordinal)), rollCall[i]);
                if (resolution == RC05Resolution.CivilianPardon)
                    Assert.That(zh.IndexOf("到齐", StringComparison.Ordinal),
                        Is.LessThan(zh.IndexOf("下次", StringComparison.Ordinal)));

                var canvas = view.Panel.GetComponentInParent<Canvas>();
                if (capture != null)
                {
                    while (view.Pager.HasMorePages && !view.Pager.CurrentPage.Contains("到齐"))
                    {
                        view.Pager.RevealPage();
                        view.Pager.Continue();
                    }
                    view.Pager.RevealPage();
                    RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-zh");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(view.Pager.FullText, Does.Contain("Hao Lie: \"All present.\""));
                    Assert.That(view.Pager.FullText, Does.Contain("answering to his own name"));
                    while (view.Pager.HasMorePages && !view.Pager.CurrentPage.Contains("All present"))
                    {
                        view.Pager.RevealPage();
                        view.Pager.Continue();
                    }
                    view.Pager.RevealPage();
                    RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-en");
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                }

                view.PublicTrueNameButton.onClick.Invoke();
                Assert.That(view.Step, Is.EqualTo(M15RollCallViewStep.SelectSteleInscription));
                string steleText = view.Pager.FullText;
                if (stele == null)
                    Assert.That(steleText, Does.Not.Contain("郝烈的母亲"));
                else
                {
                    Assert.That(steleText, Does.Contain("她是郝烈的母亲，每个月都来擦一次。"));
                    Assert.That(steleText, Does.Contain(stele));
                    Assert.That(steleText.IndexOf("郝烈的母亲", StringComparison.Ordinal),
                        Is.LessThan(steleText.IndexOf("全员殉国", StringComparison.Ordinal)));
                }
                if (resolution != RC05Resolution.CivilianPardon)
                    Assert.That(steleText, Does.Not.Contain("郝烈蹲在她旁边"));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
