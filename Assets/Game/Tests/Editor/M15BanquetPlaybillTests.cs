using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_ST01 三·M15: after the public boycott broke things off,
    /// Liu Ling sends no ticket; the banquet only sees from a public playbill
    /// that she still performs. The line fits the guests card in both languages.
    /// </summary>
    public sealed class M15BanquetPlaybillTests
    {
        [Test]
        public void ThePlaybillLineShowsOnTheGuestsCard()
        {
            var root = new GameObject("M15 banquet playbill");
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
                            M15BanquetGuests.PlaybillKey),
                        (M15BanquetGuests.SeatLabelKey, () => { }));
                    card.Tall = true;
                    card.LayoutForViewportAspect(16f / 9f);
                    Canvas.ForceUpdateCanvases();
                    StringAssert.Contains(zh ? "柳翎的名字还在上面" : "Liu Ling's name is still on it",
                        card.Body.text.Replace("\n", ""));
                    Assert.That(card.Body.preferredHeight,
                        Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f));
                    RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas,
                        "m15-banquet-playbill-" + (zh ? "zh" : "en"), 960, 540);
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
    }
}
