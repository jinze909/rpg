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
                Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(language);
            }
        }
    }
}
