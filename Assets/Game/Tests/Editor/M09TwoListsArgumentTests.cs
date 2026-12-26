using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M09 一: after Olin and Shen Li's exchange, the berth table
    /// opening plays the argument the chapter turns on (the old company have
    /// waited longest; Ruiya's family was promised to Olin; "我这不是在说吗"),
    /// then Qi Que takes the pencil ("我的船只有十八张床") and Shen Li's eight
    /// decks. Each page fits its box; the table follows the last one.
    /// </summary>
    public sealed class M09TwoListsArgumentTests
    {
        [Test]
        public void TheOpeningReadsFourPagesThenTheTable()
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    bool zh = language == RpgUiLocalization.Chinese;
                    foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                    {
                        var root = new GameObject("M09 two lists " + language + " " + aspect);
                        M09BerthTableView view = null;
                        int reads = 0;
                        try
                        {
                            view = new M09BerthTableView(root.transform,
                                new M09BerthTableSession(shenLiPresent: true), _ => { },
                                showOpeningExchange: true, onOpeningExchangeRead: () => reads++);
                            view.LayoutForViewportAspect(aspect);
                            string context = language + " " + aspect;

                            Assert.That(view.OpeningPage, Is.EqualTo(0), context);
                            Assert.That(view.Summary.text, Does.Contain(zh ? "欧林：你又替谁答应了什么？" : "Olin:"), context);
                            AssertFits(view, context + " page 0");

                            view.OpeningContinueButton.onClick.Invoke();
                            Assert.That(view.OpeningExchangePending, Is.True, context);
                            Assert.That(view.OpeningPage, Is.EqualTo(1), context);
                            Assert.That(view.Summary.text, Does.Contain(zh ? "你：那批旧部等得最久。" : "The old company have waited longest"));
                            Assert.That(view.Summary.text, Does.Contain(zh ? "沈砾：我这不是在说吗？" : "Aren't I telling you now?"));
                            Assert.That(view.HanQiaoButton.gameObject.activeSelf, Is.False, context);
                            Assert.That(reads, Is.Zero, context);
                            AssertFits(view, context + " page 1");

                            view.OpeningContinueButton.onClick.Invoke();
                            Assert.That(view.OpeningPage, Is.EqualTo(2), context);
                            Assert.That(view.Summary.text, Does.Contain(zh ? "我的船只有十八张床。" : "My ship has eighteen beds."));
                            Assert.That(view.Summary.text, Does.Contain(zh ? "升降机的钱" : "charging you for the lift"));
                            Assert.That(view.OpeningContinueButton.GetComponentInChildren<UnityEngine.UI.Text>(true).text,
                                Is.EqualTo(RpgUiLocalization.Get("m09.berth_table.opening_next")), context);
                            AssertFits(view, context + " page 2");

                            // The twenty-three names, a page at a time.
                            for (int list = 0; list < M09BerthTableView.ListPageCount; list++)
                            {
                                view.OpeningContinueButton.onClick.Invoke();
                                Assert.That(view.OpeningPage, Is.EqualTo(M09BerthTableView.FirstListPage + list), context);
                                AssertFits(view, context + " list page " + (list + 1));
                                RpgFrameCapture.CaptureOverlayCanvasAt(view.Panel.GetComponentInParent<Canvas>(),
                                    "m09-waiting-list-p" + (list + 1) + "-" + LayoutName(aspect) + "-" + (zh ? "zh" : "en"),
                                    aspect > 1f ? 960 : 320, aspect > 1f ? 540 : aspect > 0.5f ? 568 : 800);
                            }

                            // 二: the names sorted into the beds, five short of 23.
                            view.OpeningContinueButton.onClick.Invoke();
                            Assert.That(view.OpeningPage, Is.EqualTo(M09BerthTableView.SortingPage), context);
                            Assert.That(view.Summary.text, Does.Contain(zh ? "伤重的不能睡上铺" : "can't take a top bunk"));
                            Assert.That(view.Summary.text, Does.Contain(zh ? "排到最后，还是差五张床。" : "still 5 beds short"));
                            Assert.That(view.OpeningContinueButton.GetComponentInChildren<UnityEngine.UI.Text>(true).text,
                                Is.EqualTo(RpgUiLocalization.Get("m09.berth_table.opening_continue")), context);
                            AssertFits(view, context + " sorting page");

                            view.OpeningContinueButton.onClick.Invoke();
                            Assert.That(view.OpeningExchangePending, Is.False, context);
                            Assert.That(reads, Is.EqualTo(1), context);
                            Assert.That(view.HanQiaoButton.gameObject.activeSelf, Is.True, context);
                        }
                        finally
                        {
                            view?.Dispose();
                            Object.DestroyImmediate(root);
                        }
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
            }
        }

        [Test]
        public void QiQueNamesEighteenBedsOnlyWhenTheBoatHasEighteen()
        {
            Assert.That(M09BerthTableView.OpeningPageText(2, M09BerthTableFacts.DefaultBaseBerths, true),
                Does.Contain("祁雀：吵完了？船上就这些床。我的船只有十八张床。"));
            string other = M09BerthTableView.OpeningPageText(2, 16, true);
            Assert.That(other, Does.Contain("祁雀：吵完了？船上就这些床。\n").And.Not.Contain("十八张床"));
            Assert.That(M09BerthTableView.OpeningPageText(2, 16, false), Does.Not.Contain("eighteen"));
        }

        [Test]
        public void TheSortingPageCountsTheBedsStillShort()
        {
            Assert.That(M09BerthTableView.OpeningPageText(M09BerthTableView.SortingPage, 18, 6, true), Does.EndWith("排到最后，还是差六张床。"));
            Assert.That(M09BerthTableView.OpeningPageText(M09BerthTableView.SortingPage, 18, 12, true), Does.EndWith("还是差十二张床。"));
            Assert.That(M09BerthTableView.OpeningPageText(M09BerthTableView.SortingPage, 18, 6, false), Does.EndWith("still 6 beds short."));
            Assert.That(M09BerthTableView.OpeningPageText(M09BerthTableView.SortingPage, 30, 0, true), Does.Not.Contain("还是差"));
        }

        [Test]
        public void TheListHasTwentyThreeLinesThatMatchTheSorting()
        {
            int people = 0;
            string all = string.Empty;
            for (int list = 0; list < M09BerthTableView.ListPageCount; list++)
            {
                string page = M09BerthTableView.ListPageText(list, M09WaitingList.AuthoredBaseRows, true);
                all += page + "\n";
                string[] lines = page.Split('\n');
                for (int i = 1; i < lines.Length; i++)
                    people += lines[i].StartsWith("秦大宝、秦二宝") ? 2 : 1;
                // Page five starts straight on a name, with no heading line.
                if (list == M09BerthTableView.ListPageCount - 1) people += 1;
            }
            Assert.That(people, Is.EqualTo(M09WaitingList.AuthoredBaseRows), "One small line per name, twenty-three in all.");
            StringAssert.Contains("不跟孟铁同舱", all);
            StringAssert.Contains("不跟苗大川同舱", all);
            StringAssert.Contains("蕊亚，欧林的妹妹", all);
            StringAssert.Contains("挨着母亲", all);
            StringAssert.Contains("不能睡上铺", all);
            StringAssert.DoesNotContain("蓝箬", all);

            string withLanRuo = M09BerthTableView.ListPageText(M09BerthTableView.ListPageCount - 1,
                M09WaitingList.AuthoredBaseRows + M09WaitingList.LanRuoRows, true);
            StringAssert.EndsWith("写着“父亲下落待查”。", withLanRuo);
            StringAssert.Contains("Lan Ruo", M09BerthTableView.ListPageText(M09BerthTableView.ListPageCount - 1,
                M09WaitingList.AuthoredBaseRows + M09WaitingList.LanRuoRows, false));
        }

        private static string LayoutName(float aspect) =>
            aspect > 1f ? "16x9" : aspect > 0.5f ? "short-portrait" : "portrait";

        private static void AssertFits(M09BerthTableView view, string context)
        {
            Canvas.ForceUpdateCanvases();
            var summary = view.Summary;
            Rect bounds = summary.rectTransform.rect;
            var settings = summary.GetGenerationSettings(bounds.size);
            float needed = summary.cachedTextGeneratorForLayout.GetPreferredHeight(summary.text, settings) /
                summary.pixelsPerUnit;
            Assert.That(needed, Is.GreaterThan(0f).And.LessThanOrEqualTo(bounds.height + 1f), context);
            var next = (RectTransform)view.OpeningContinueButton.transform;
            Assert.That(summary.rectTransform.anchoredPosition.y + bounds.yMin,
                Is.GreaterThan(next.anchoredPosition.y + next.rect.yMax), "Continue stays clear: " + context);
        }
    }
}
