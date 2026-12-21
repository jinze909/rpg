using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 六·ST-03 and SCENE_SCRIPT_ST03 分岔·卖掉浴堂: when the
    /// old bathhouse was sold, the banquet hears that no new sign went up at
    /// the old site and that Wu Su grumbles at the care home about the new
    /// tubs. The line fits the guests card in both languages.
    /// </summary>
    public sealed class M15BanquetCareHomeTests
    {
        [Test]
        public void TheSoldBathhouseLineShowsOnTheGuestsCard()
        {
            var root = new GameObject("M15 banquet care home");
            string language = RpgUiLocalization.Language;
            RpgStoryChoiceCardView card = null;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    bool zh = lang == RpgUiLocalization.Chinese;
                    card = new RpgStoryChoiceCardView(root.transform, "m15.banquet.heading",
                        RpgStoryChoiceCardView.JoinBodyKeys(M15BanquetGuests.OpeningKey,
                            M15BanquetGuests.BathhouseCareHomeKey),
                        (M15BanquetGuests.SeatLabelKey, () => { }));
                    card.Tall = true;
                    card.LayoutForViewportAspect(16f / 9f);
                    Canvas.ForceUpdateCanvases();
                    StringAssert.Contains(zh ? "伍肃在疗养院里抱怨新浴桶太浅" : "the new tubs are too shallow",
                        card.Body.text.Replace("\n", ""));
                    Assert.That(card.Body.preferredHeight,
                        Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f));
                    RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas,
                        "m15-banquet-care-home-" + (zh ? "zh" : "en"), 960, 540);
                    card.Dispose();
                    card = null;
                }
            }
            finally
            {
                card?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }

        [Test]
        public void TheResumedBanquetKeepsTheSoldBathhouseLineAndNextChoiceReadableOnShortPortrait()
        {
            var root = new GameObject("M15 short portrait banquet care home");
            string priorLanguage = RpgUiLocalization.Language;
            M06MineCampSceneHost resumed = null;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    bool zh = lang == RpgUiLocalization.Chinese;
                    var facts = ReturnFinaleFlowHostTests.SeedThroughM14();
                    Func<string, int> read = ReturnFinaleFlowHostTests.Reader(facts);
                    Action<string, int> write = (key, value) => facts[key] = value;
                    Assert.That(ST03BathhouseFacts.TryRecord(new ST03BathhouseRecord(
                        ST03BathhouseChoice.SellAndRelocateToCareHome, true, true, true, true), read, write), Is.True);
                    ReturnFinaleFlowHostTests.RecordM15KeptStele(read, write);
                    var before = new Dictionary<string, int>(facts);

                    Assert.That(M06MineCampSceneHost.TryCreateResume(root.transform,
                        ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out resumed), Is.True);
                    var guests = resumed.ActiveBanquetCard;
                    Assert.That(guests, Is.Not.Null);
                    guests.LayoutForViewportAspect(320f / 568f);
                    Canvas.ForceUpdateCanvases();
                    string body = guests.Body.text.Replace("\n", "");
                    Assert.That(body, Does.Contain(zh ? "伍肃在疗养院里抱怨新浴桶太浅" : "the new tubs are too shallow"));
                    Assert.That(guests.Body.preferredHeight,
                        Is.LessThanOrEqualTo(guests.Body.rectTransform.rect.height + 0.5f));
                    Assert.That(guests.ChoiceCount, Is.EqualTo(1));
                    Assert.That(guests.Choice(0).interactable, Is.True);
                    RpgFrameCapture.CaptureOverlayCanvasAt(guests.Canvas,
                        "m15-banquet-care-home-short-" + (zh ? "zh" : "en"), 320, 568);
                    Assert.That(facts, Is.EquivalentTo(before), "Opening the guests card does not write story facts.");

                    guests.Choice(0).onClick.Invoke();
                    var question = resumed.ActiveBanquetCard;
                    Assert.That(question, Is.Not.Null.And.Not.SameAs(guests));
                    Assert.That(question.ChoiceCount, Is.EqualTo(3));
                    Assert.That(question.Body.text, Does.Not.Contain(zh ? "疗养院" : "care home"));
                    Assert.That(facts, Is.EquivalentTo(before), "Taking a seat alone does not save the answer.");
                    resumed.Dispose();
                    resumed = null;
                }
            }
            finally
            {
                resumed?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(priorLanguage);
            }
        }
    }
}
