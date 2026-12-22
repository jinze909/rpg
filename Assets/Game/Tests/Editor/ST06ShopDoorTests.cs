using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_ST06 一 end and 二·旧铺: after the filled-in well, the
    /// walk over the two new bridges, the two signs on the old shop door and
    /// Xiaoman opening it with her measuring rule come before the chair she
    /// fixed wrong.
    /// </summary>
    public sealed class ST06ShopDoorTests
    {
        [Test]
        public void ChineseShopDoorComesBeforeTheChair() =>
            AssertShopDoor(RpgUiLocalization.Chinese,
                new[] { "并排的两座", "两块招牌", "量尺", "陶小满", "依法归了小满", "姑姑？", "你好像在量我", "职业病" },
                "收铺的时候", "小满", "职业病");

        [Test]
        public void EnglishShopDoorComesBeforeTheChair() =>
            AssertShopDoor(RpgUiLocalization.English,
                new[] { "two, side by side", "Two signs", "measuring rule", "Tao Xiaoman", "the deed", "Auntie?", "measuring me", "Habit of the trade" },
                "Closing up the shop", "Xiaoman", "Habit of the trade");

        private static void AssertShopDoor(
            string language, string[] doorCopy, string chairOpening, string speaker, string speakerLine)
        {
            var root = new GameObject("ST06 shop door");
            var values = new Dictionary<string, int>();
            ST06TaoJiHomecomingViewTests.SeedM07TaoJiRescued(values);
            Func<string, int> read = key => values.TryGetValue(key, out int value) ? value : 0;
            string previousLanguage = RpgUiLocalization.Language;
            ST06TaoJiHomecomingView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new ST06TaoJiHomecomingView(root.transform, session,
                    _ => Assert.Fail("Reading the arrival must not settle the case."));

                Assert.That(view.Step, Is.EqualTo(ST06HomecomingViewStep.ResolveChair));
                string full = view.Pager.FullText;
                int chairAt = full.IndexOf(chairOpening, StringComparison.Ordinal);
                Assert.That(chairAt, Is.GreaterThan(0), "The chair still follows.");
                int last = -1;
                foreach (string line in doorCopy)
                {
                    int at = full.IndexOf(line, StringComparison.Ordinal);
                    Assert.That(at, Is.GreaterThan(last), "In script order: " + line);
                    Assert.That(at, Is.LessThan(chairAt), "Before the chair: " + line);
                    last = at;
                }

                for (int i = 0; i < view.Pager.PageCount * 2 &&
                        (view.Pager.CurrentSpeaker != speaker || !view.Pager.PageText.text.Contains(speakerLine)); i++)
                    view.Pager.Continue();
                Assert.That(view.Pager.CurrentSpeaker, Is.EqualTo(speaker));
                Assert.That(view.Pager.PageText.text, Does.Contain(speakerLine));
                Assert.That(view.Pager.HasMorePages, Is.True, "The chair comes after the door.");
                Assert.That(session.ChairResolution.HasValue, Is.False);
                RpgFrameCapture.CaptureStoryCanvas(
                    view.Panel.GetComponentInParent<Canvas>(), "st06-shop-door-" + language);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
