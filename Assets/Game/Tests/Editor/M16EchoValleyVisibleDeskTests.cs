using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M16EchoValleyVisibleDeskTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void RecordLongRoad(Func<string, int> read, Action<string, int> write)
        {
            Assert.That(ST04EchoValleyFacts.TryRecord(new ST04EchoValleyRecord(
                ST04ValleyEntry.EnterQuietly, ST04ChamberEntry.ClearGuardBeast, ST04BeastHandling.LedBackToOldHabitat,
                ST04RoadResolution.ReturnBeastsAndUseCostlyLongRoad,
                rescuedSurveyors: 2, echoRulesVerified: true, companionsMarked: true, drainOpened: true,
                longRoadFunded: true, alternativeWorksiteReady: false), read, write), Is.True);
        }

        [Test]
        public void EchoValleyDeskEvidenceShowsTheWholeLetterAtBothSizes()
        {
            foreach (string locale in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
            foreach (var size in new[] { new Vector2Int(960, 540), new Vector2Int(320, 568) })
            {
                var root = new GameObject("M16 visible Echo Valley letter");
                string previous = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(locale);
                    var values = new Dictionary<string, int>();
                    M16EpilogueLettersViewTests.SeedM15WithCompletedRC01AndST02(values, moreCases:
                        RecordLongRoad);
                    using (var host = new M16EpilogueHost(root.transform, () => true, () => true,
                        () => M16RespectAgencyTone.RespectedOthersChoices, Reader(values),
                        (key, value) => values[key] = value))
                    {
                        Assert.That(host.TryOpen(), Is.True);
                        var view = host.ActiveView;
                        view.LayoutForViewportAspect((float)size.x / size.y);
                        ReadToEnd(view.Pager);
                        ClickVisible(view.ProceedToDeskButton);
                        for (int i = 0; i < 12 && view.LastReadLetter != M16DeliveredLettersFlags.ST04EchoValley; i++)
                        {
                            ReadToEnd(view.Pager);
                            ClickVisible(view.ReadNextLetterButton);
                        }
                        Assert.That(view.LastReadLetter, Is.EqualTo(M16DeliveredLettersFlags.ST04EchoValley));
                        var pager = view.Pager;
                        pager.Sync();
                        Assert.That(pager.PageIndex, Is.Zero, "Opening a fresh letter starts at its first page.");
                        var canvas = view.Body.GetComponentInParent<Canvas>();
                        string suffix = locale == RpgUiLocalization.Chinese ? "zh" : "en";
                        var visiblePages = new List<string>();
                        int total = pager.PageCount;
                        Assert.That(total, Is.Positive);
                        for (int i = 0; i < total; i++)
                        {
                            Assert.That(pager.PageIndex, Is.EqualTo(i));
                            pager.RevealPage();
                            string visible = pager.PageText.text;
                            Assert.That(visible, Is.Not.Empty);
                            Assert.That(visible, Does.Not.Contain("<color=#00000000>"));
                            Assert.That(pager.PageText.preferredHeight,
                                Is.LessThanOrEqualTo(pager.PageText.rectTransform.rect.height + 1f));
                            visiblePages.Add(visible);
                            RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                $"m16-letter-echo-valley-visible-{suffix}-{size.x}x{size.y}-p{i + 1:D2}",
                                size.x, size.y);
                            if (i + 1 < total)
                            {
                                if (size.x == 320)
                                {
                                    var nextTarget = (RectTransform)pager.NextButton.transform;
                                    var hit = nextTarget.Find("M16 portrait desk page tap area").GetComponent<Image>();
                                    Assert.That(hit.isActiveAndEnabled && hit.raycastTarget, Is.True);
                                    Assert.That(hit.rectTransform.rect.size * (size.x / 960f),
                                        Is.EqualTo(new Vector2(44f, 44f)));
                                    Assert.That(hit.color.a, Is.Zero, "The larger target cannot cover letter text.");
                                    var body = pager.PageText.rectTransform;
                                    var panel = (RectTransform)nextTarget.parent;
                                    var corners = new Vector3[4];
                                    hit.rectTransform.GetWorldCorners(corners);
                                    foreach (Vector3 corner in corners)
                                        Assert.That(panel.rect.Contains((Vector2)panel.InverseTransformPoint(corner)), Is.True);
                                    hit.rectTransform.GetWorldCorners(corners);
                                    var highestTap = (Vector2)panel.InverseTransformPoint(corners[1]);
                                    body.GetWorldCorners(corners);
                                    var lowestInk = (Vector2)panel.InverseTransformPoint(corners[0]);
                                    Assert.That(highestTap.y, Is.LessThanOrEqualTo(lowestInk.y + 0.1f),
                                        "The enlarged hit area must stay below the reading area.");
                                    Canvas.ForceUpdateCanvases();
                                    Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(null,
                                        hit.rectTransform.TransformPoint((Vector3)hit.rectTransform.rect.center));
                                    Assert.That(RectTransformUtility.RectangleContainsScreenPoint(nextTarget, screenPoint), Is.False,
                                        "The test must tap outside the original visual button.");
                                    var pointer = new PointerEventData(EventSystem.current)
                                    {
                                        button = PointerEventData.InputButton.Left,
                                        position = screenPoint
                                    };
                                    var rayHits = new List<RaycastResult>();
                                    canvas.GetComponent<GraphicRaycaster>().Raycast(pointer, rayHits);
                                    Assert.That(rayHits.Count, Is.Positive, "The added area must be picked by the real UGUI raycaster.");
                                    Assert.That(rayHits[0].gameObject, Is.SameAs(hit.gameObject));
                                    var btn = ExecuteEvents.ExecuteHierarchy(rayHits[0].gameObject, pointer,
                                        ExecuteEvents.pointerClickHandler);
                                    Assert.That(btn, Is.SameAs(pager.NextButton.gameObject));
                                    Assert.That(pager.PageIndex, Is.EqualTo(i + 1), "The expanded target must turn one page.");
                                }
                                else
                                {
                                    Assert.That(pager.NextButton.transform.Find("M16 portrait desk page tap area") == null ||
                                        !pager.NextButton.transform.Find("M16 portrait desk page tap area").gameObject.activeSelf, Is.True);
                                    ClickVisible(pager.NextButton);
                                }
                            }
                        }
                        if (size.x == 320 && total > 1)
                        {
                            var hit = pager.NextButton.transform.Find("M16 portrait desk page tap area");
                            Assert.That(hit, Is.Not.Null);
                            Assert.That(hit.gameObject.activeInHierarchy, Is.False,
                                "Once the last page is fully revealed, the extended target must not block the choices.");
                            int finalPage = pager.PageIndex;
                            view.LayoutForViewportAspect(960f / 540f);
                            Assert.That(hit.gameObject.activeSelf, Is.False,
                                "Rotating back to landscape releases the portrait-only hit area.");
                            Assert.That(pager.PageIndex, Is.EqualTo(pager.PageCount - 1),
                                "After reflow, keep the letter on its last page.");
                            view.LayoutForViewportAspect(320f / 568f);
                            Assert.That(pager.PageIndex, Is.EqualTo(finalPage),
                                "Returning to portrait must not reopen a letter already read.");
                            Assert.That(hit.gameObject.activeInHierarchy, Is.False);
                        }
                        string visibleLetter = System.Text.RegularExpressions.Regex.Replace(
                            string.Concat(visiblePages), @"\s+", string.Empty);
                        string expected = System.Text.RegularExpressions.Regex.Replace(
                            pager.FullText, @"\s+", string.Empty);
                        Assert.That(visibleLetter, Is.EqualTo(expected), "No letter page or words may disappear from the capture.");
                        Assert.That(visibleLetter, Does.Contain(suffix == "zh"
                            ? "孟茴和桑荆从钟岭来信" : "signedbyMengHuiandSangJingtogether"),
                            "Capture the letter's opening, not just its last page.");
                        Assert.That(visibleLetter, Does.Contain(suffix == "zh"
                            ? "山背的长路修好了" : "Thelongroadovertheridgeisfinished"),
                            "The visible pages must include the saved route, not just any letter.");
                    }
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(previous);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        private static void ClickVisible(Button button)
        {
            Assert.That(button.IsActive() && button.IsInteractable(), Is.True, "The control must accept player input.");
            button.OnPointerClick(new PointerEventData(null) { button = PointerEventData.InputButton.Left });
        }

        private static void ReadToEnd(RpgDialoguePager pager)
        {
            pager.RevealPage();
            int pageLimit = pager.PageCount;
            for (int i = 0; i < pageLimit && pager.PageIndex + 1 < pager.PageCount; i++)
            {
                int previous = pager.PageIndex;
                ClickVisible(pager.NextButton);
                Assert.That(pager.PageIndex, Is.EqualTo(previous + 1));
                pager.RevealPage();
            }
            Assert.That(pager.PageIndex, Is.EqualTo(pager.PageCount - 1));
        }

    }
}
