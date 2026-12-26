using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// The real campaign host, resumed after the passage: the anniversary
    /// roster reads the name Xiaoqi chose as the boats left the M13 yard
    /// (provisional 晴 / Qing) when he sailed with Shen Li, and his number
    /// when Shen Li parted ways at the M08 notice and he was not on deck.
    /// </summary>
    public sealed class XiaoqiNameThroughCampaignHostTests
    {
        [Test]
        public void TheRosterAtTheSteleReadsHisOwnNameOnlyWhenHeToldYouIt()
        {
            foreach (bool shenCame in new[] { true, false })
            {
                var root = new GameObject("M15 roster, Shen Li " + (shenCame ? "aboard" : "parted"));
                Dictionary<string, int> facts = ReturnFinaleFlowHostTests.SeedThroughM14(shenCame);
                Func<string, int> read = ReturnFinaleFlowHostTests.Reader(facts);
                Action<string, int> write = (key, value) => facts[key] = value;
                string previous = RpgUiLocalization.Language;
                M06MineCampSceneHost host = null;
                try
                {
                    Assert.That(M13CompanionPresence.Read(read).XiaoqiPresent, Is.EqualTo(shenCame),
                        "Xiaoqi is on deck only beside Shen Li.");
                    Assert.That(M14StraitArrival.ChosenXiaoqiName(read), shenCame ? Is.EqualTo("晴") : Is.Null);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                        ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out host), Is.True);
                    var card = host.ActiveHomecomingCard;
                    Assert.That(card, Is.Not.Null, "After the passage the story goes home to Linchao.");
                    ReturnFinaleFlowHostTests.ComeAshoreWithoutAsking(host);
                    var view = host.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM15Host?.ActiveView;
                    Assert.That(view, Is.Not.Null);

                    string zh = view.Body.text.Replace("\n", "");
                    if (shenCame)
                    {
                        StringAssert.Contains("名册上，小七那一行写的是他自己起的名字：晴。", zh);
                        StringAssert.DoesNotContain("七十二", zh);
                    }
                    else
                    {
                        StringAssert.Contains("名册上，小七那一行写的还是编号：七十二。", zh);
                        StringAssert.DoesNotContain("晴。", zh);
                        StringAssert.DoesNotContain("沈砾：", zh, "Shen Li is not at the fire after parting ways.");
                    }

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    string en = view.Body.text.Replace("\n", " ");
                    if (shenCame)
                    {
                        StringAssert.Contains("the name he chose himself: Qing.", en);
                        StringAssert.DoesNotContain("晴", en);
                    }
                    else
                    {
                        StringAssert.Contains("still gives his number: Seventy-two.", en);
                    }
                }
                finally
                {
                    host?.Dispose();
                    RpgUiLocalization.SetLanguage(previous);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }
    }
}
