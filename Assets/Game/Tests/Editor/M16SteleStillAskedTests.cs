using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M16 石碑: once M12 published the bridge truth, people at
    /// the old stele still ask about the "all perished" line; otherwise the
    /// evening at the stele is unchanged.
    /// </summary>
    public sealed class M16SteleStillAskedTests
    {
        [Test]
        public void PublishedBridgeTruthKeepsPeopleAskingAtTheStele()
        {
            AssertEvening(M16HarborOfficeTests.PublishBridgeTruth, true, "m16-stele-still-asked");
            AssertEvening(null, false, null);
        }

        private static void AssertEvening(Action<Func<string, int>, Action<string, int>> record,
            bool expected, string capture)
        {
            var root = new GameObject("M16 stele still asked");
            string language = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values,
                    inscription: M15SteleInscription.AddReturnedAliveLine, moreCases: record);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                    () => M16RespectAgencyTone.RespectedOthersChoices,
                    key => values.TryGetValue(key, out int value) ? value : 0,
                    (key, value) => values[key] = value))
                {
                    Assert.That(host.TryOpen(), Is.True);
                    Assert.That(host.Session.BridgeTruthPublished, Is.EqualTo(expected));
                    var view = host.ActiveView;
                    view.ProceedToDeskButton.onClick.Invoke();
                    view.StepOutsideButton.onClick.Invoke();
                    Assert.That(view.Session.Phase, Is.EqualTo(M16Phase.FinalStandingAndFadeOut));
                    string zh = view.Pager.FullText.Replace("\n", "");
                    Assert.That(zh.Contains("指着“全员殉国”那一行，问身边的人当年到底是怎么回事"),
                        Is.EqualTo(expected));
                    StringAssert.Contains("他们活着回来了", zh);
                    if (expected)
                        Assert.That(zh.IndexOf("当年到底是怎么回事", StringComparison.Ordinal),
                            Is.GreaterThan(zh.IndexOf("他们活着回来了", StringComparison.Ordinal)));
                    var canvas = view.Body.GetComponentInParent<Canvas>();
                    if (capture != null)
                    {
                        RevealLine(view.Pager, "全员殉国”那一行");
                        RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-zh");
                    }
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    string en = view.Pager.FullText.Replace("\n", " ");
                    Assert.That(en.Contains("ask whoever is beside them what really happened"), Is.EqualTo(expected));
                    if (capture != null)
                    {
                        RevealLine(view.Pager, "what really happened");
                        RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-en");
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void RevealLine(RpgDialoguePager pager, string target)
        {
            pager.Sync();
            pager.RevealPage();
            while (!pager.PageText.text.Replace("\n", "").Contains(target) && pager.HasMorePages)
            {
                pager.NextButton.onClick.Invoke();
                pager.RevealPage();
            }
            Assert.That(pager.PageText.text.Replace("\n", "").Contains(target), Is.True,
                "The captured page must actually show: " + target);
        }
    }
}
