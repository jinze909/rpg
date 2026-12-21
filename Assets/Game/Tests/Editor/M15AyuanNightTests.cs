using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M15 二 (crew_ayuan): the night after the landing follows
    /// what happened to A Yuan. Safe keeps the celebration; lost means nobody
    /// sings and Qi Que speaks of his rudder; badly hurt means the crew sit
    /// with him in the medical tent and no all-unhurt celebration is shown.
    /// </summary>
    public sealed class M15AyuanNightTests
    {
        [Test]
        public void SessionReadsTheSavedOutcome()
        {
            Assert.That(M15FinalRollCallSession.ReadAyuanOutcome(_ => 0).HasValue, Is.False);
            Assert.That(M15FinalRollCallSession.ReadAyuanOutcome(null).HasValue, Is.False);
        }

        [Test]
        public void NoRecordKeepsTheSummaryNight()
        {
            string zh = Harbor(null, oulin: true, shenLi: true, capture: null);
            Assert.That(zh, Does.Contain("有人举碗，也有人背过身"));
            Assert.That(zh, Does.Not.Contain("没有人唱歌"));
            Assert.That(zh, Does.Not.Contain("阿鸢坐在缆桩上"));
            Assert.That(zh, Does.Not.Contain("阿鸢躺在医棚里"));
        }

        [Test]
        public void SafeNightSingsAndScoresTheSoup()
        {
            string zh = Harbor(M14AyuanOutcome.Safe, oulin: true, shenLi: true, capture: "m15-ayuan-night-safe");
            Assert.That(zh, Does.Contain("欧林煮了一锅很难吃的汤：咸鱼头，冷饭"));
            Assert.That(zh, Does.Contain("阿鸢坐在缆桩上，拨了拨弦，又唱起那首没人知道原词的歌。"));
            Assert.That(zh, Does.Contain("她靠着箱子，闭着眼睛听。"));
            Assert.That(zh, Does.Contain("小七喝了一口汤，皱着脸问：“这是几分？”"));
            Assert.That(zh, Does.Contain("欧林：“三分。”"));
            Assert.That(zh, Does.Contain("欧林没有理他。"));
            Assert.That(zh, Does.Not.Contain("没有人唱歌"));
            Assert.That(zh, Does.Not.Contain("有人举碗，也有人背过身"));
            Assert.That(zh.IndexOf("阿鸢坐在缆桩上", StringComparison.Ordinal),
                Is.LessThan(zh.IndexOf("这是几分", StringComparison.Ordinal)));
            AssertShenAfterNight(zh);
            CaptureShortPortraitSafeNight();

            string noOulin = Harbor(M14AyuanOutcome.Safe, oulin: false, shenLi: false, capture: null);
            Assert.That(noOulin, Does.Not.Contain("欧林"));
            Assert.That(noOulin, Does.Not.Contain("这是几分"));
            Assert.That(noOulin, Does.Contain("阿鸢坐在缆桩上"));
            Assert.That(noOulin, Does.Contain("有人举碗，有人碰杯。"));
            Assert.That(noOulin, Does.Contain("你没有看他们。"));
        }

        [Test]
        public void LostNightHasNoSongAndQiQueSpeaks()
        {
            string zh = Harbor(M14AyuanOutcome.Lost, oulin: true, shenLi: true, capture: "m15-ayuan-night-lost");
            Assert.That(zh, Does.Contain("跟阿鸢同船的船工们坐在码头上。有人点了一堆火，没有人唱歌。"));
            Assert.That(zh, Does.Contain("欧林煮了一锅很难吃的汤"));
            Assert.That(zh, Does.Contain("祁雀：“他校的舵偏左半格。我现在也没改。”"));
            Assert.That(zh, Does.Not.Contain("有人举碗"));
            AssertShenAfterNight(zh);

            string noOulin = Harbor(M14AyuanOutcome.Lost, oulin: false, shenLi: false, capture: null);
            Assert.That(noOulin, Does.Not.Contain("欧林"));
            Assert.That(noOulin, Does.Contain("有人端来一锅饭和咸鱼"));
        }

        [Test]
        public void InjuredNightStaysWithHimInTheTent()
        {
            string zh = Harbor(M14AyuanOutcome.SeverelyInjuredRetired, oulin: true, shenLi: true,
                capture: "m15-ayuan-night-injured");
            Assert.That(zh, Does.Contain("阿鸢躺在医棚里"));
            Assert.That(zh, Does.Contain("祁雀把舵手的班次表摊在膝盖上"));
            Assert.That(zh, Does.Contain("有人低声说，活下来就好；也有人在夜里哭。"));
            Assert.That(zh, Does.Not.Contain("有人举碗"));
            Assert.That(zh, Does.Not.Contain("所有人都喝完了"));
            AssertShenAfterNight(zh);
        }

        private static void CaptureShortPortraitSafeNight()
        {
            const int width = 320;
            const int height = 568;
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M15 A Yuan night, short portrait");
            try
            {
                foreach (bool chinese in new[] { true, false })
                {
                    RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                    string locale = chinese ? "zh" : "en";
                    foreach (bool oulin in new[] { true, false })
                    {
                        int finishes = 0;
                        using (var view = new M15FinalRollCallView(root.transform,
                            Session(M14AyuanOutcome.Safe, oulin, shenLi: false), (r, i, s) => finishes++))
                        {
                            view.LayoutForViewportAspect((float)width / height);
                            string answer = chinese ? "欧林：“三分。”" : "Oulin: \"Three.\"";
                            string alternate = chinese ? "有人端来一锅饭和咸鱼" : "Someone brings over a pot of rice and fish";
                            Assert.That(view.Pager.FullText, Does.Contain(oulin ? answer : alternate));
                            Assert.That(view.Pager.FullText, Does.Not.Contain(oulin ? alternate : answer));
                            // Speaker pages put the name in the heading, not in the body.
                            string speaker = chinese ? "欧林" : "Oulin";
                            string displayedScore = chinese ? "“三分。”" : "\"Three.\"";
                            string target = oulin ? displayedScore : alternate;
                            RevealLine(view.Pager, target);
                            if (oulin)
                            {
                                Assert.That(view.Pager.CurrentSpeaker, Is.EqualTo(speaker));
                                Assert.That(view.Heading.text, Is.EqualTo(speaker));
                            }
                            var page = view.Pager.PageText;
                            Canvas.ForceUpdateCanvases();
                            Assert.That(page.preferredHeight, Is.LessThanOrEqualTo(page.rectTransform.rect.height + 1f));
                            Assert.That(page.text, Does.Contain(target));
                            Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
                            Assert.That(canvas, Is.Not.Null);
                            string frame = oulin ? "safe-score" : "safe-no-oulin";
                            RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                "m15-ayuan-night-" + frame + "-" + locale + "-320x568", width, height);
                            TapShortPortraitNext(canvas, view.Pager, width, height);
                            Assert.That(finishes, Is.Zero, "Reading the harbor scene must not settle the final roll call.");
                        }
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TapShortPortraitNext(Canvas canvas, RpgDialoguePager pager, int width, int height)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            Assert.That(scaler, Is.Not.Null);
            Assert.That(raycaster, Is.Not.Null);
            Assert.That(pager.HasMorePages, Is.True, "The harbor passage must still have a next page.");
            int before = pager.PageIndex;
            var previousMode = canvas.renderMode;
            var previousCamera = canvas.worldCamera;
            float previousDistance = canvas.planeDistance;
            float previousScale = canvas.scaleFactor;
            bool previousScaler = scaler.enabled;
            var previousTarget = RenderTexture.active;
            var cameraObject = new GameObject("M15 short portrait pager hit", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(width, height, 24);
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x,
                    height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var button = pager.NextButton;
                var corners = new Vector3[4];
                ((RectTransform)button.transform).GetWorldCorners(corners);
                Vector2 lower = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                Vector2 upper = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                Assert.That(lower.x >= 0 && upper.x <= width && lower.y >= 0 && upper.y <= height, Is.True);
                var pointer = new PointerEventData(EventSystem.current)
                {
                    position = new Vector2((lower.x + upper.x) * 0.5f, lower.y + 1f),
                    button = PointerEventData.InputButton.Left
                };
                var results = new List<RaycastResult>();
                raycaster.Raycast(pointer, results);
                Assert.That(results, Is.Not.Empty);
                var receiver = ExecuteEvents.GetEventHandler<IPointerClickHandler>(results[0].gameObject);
                Assert.That(receiver, Is.SameAs(button.gameObject), "The lower Next pixel must reach the pager.");
                Assert.That(ExecuteEvents.Execute(receiver, pointer, ExecuteEvents.pointerClickHandler), Is.True);
                Assert.That(pager.PageIndex, Is.EqualTo(before + 1), "One pointer click advances one page.");
            }
            finally
            {
                RenderTexture.active = previousTarget;
                canvas.renderMode = previousMode;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = previousDistance;
                canvas.scaleFactor = previousScale;
                scaler.enabled = previousScaler;
                camera.targetTexture = null;
                if (target != null)
                    RenderTexture.ReleaseTemporary(target);
                Canvas.ForceUpdateCanvases();
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        private static void AssertShenAfterNight(string zh)
        {
            int registration = zh.IndexOf("登记桌前", StringComparison.Ordinal);
            int night = zh.IndexOf("那天夜里", StringComparison.Ordinal);
            int look = zh.IndexOf("你没有看他们", StringComparison.Ordinal);
            int shen = zh.IndexOf("今天没有人划名字", StringComparison.Ordinal);
            int year = zh.IndexOf("又是一年纪念日", StringComparison.Ordinal);
            Assert.That(night, Is.GreaterThan(registration));
            Assert.That(look, Is.GreaterThan(night));
            Assert.That(shen, Is.GreaterThan(look));
            Assert.That(year, Is.GreaterThan(shen));
            Assert.That(zh, Does.Not.Contain("\n\n"));
        }

        private static string Harbor(M14AyuanOutcome? outcome, bool oulin, bool shenLi, string capture)
        {
            var root = new GameObject("M15 A Yuan night");
            string language = RpgUiLocalization.Language;
            M15FinalRollCallView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view = new M15FinalRollCallView(root.transform, Session(outcome, oulin, shenLi), (r, i, s) => { });
                string zh = view.Pager.FullText;
                if (capture != null)
                {
                    RevealLine(view.Pager, outcome == M14AyuanOutcome.Lost ? "偏左半格"
                        : outcome == M14AyuanOutcome.Safe ? "这是几分" : "阿鸢躺在医棚里");
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture + "-zh");
                }
                view.Dispose();
                view = null;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new M15FinalRollCallView(root.transform, Session(outcome, oulin, shenLi), (r, i, s) => { });
                string en = view.Pager.FullText;
                if (outcome == M14AyuanOutcome.Lost)
                    Assert.That(en, Does.Contain("Qi Que: \"He set the rudder half a notch to the left."));
                if (outcome == M14AyuanOutcome.Safe && oulin)
                    Assert.That(en, Does.Contain("Oulin: \"Three.\""));
                if (outcome == M14AyuanOutcome.SeverelyInjuredRetired)
                    Assert.That(en, Does.Contain("That night A Yuan lies in the medical tent."));
                if (capture != null)
                {
                    RevealLine(view.Pager, outcome == M14AyuanOutcome.Lost ? "half a notch"
                        : outcome == M14AyuanOutcome.Safe ? "What score is this?" : "medical tent.");
                    RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(), capture + "-en");
                }
                return zh;
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static M15FinalRollCallSession Session(M14AyuanOutcome? outcome, bool oulin, bool shenLi) =>
            new M15FinalRollCallSession(false, 2, null, 0, null, shenLi, false, null, false, outcome, oulin);

        private static void RevealLine(RpgDialoguePager pager, string target)
        {
            pager.Sync();
            for (int turn = 0; turn < pager.PageCount; turn++)
            {
                pager.RevealPage();
                if (pager.PageText.text.Contains(target))
                {
                    Canvas.ForceUpdateCanvases();
                    Assert.That(pager.PageText.preferredHeight,
                        Is.LessThanOrEqualTo(pager.PageText.rectTransform.rect.height + 1f),
                        "The target line must fit on the actual captured page.");
                    return;
                }
                if (!pager.HasMorePages)
                    break;
                pager.NextButton.onClick.Invoke();
            }
            Assert.Fail("The captured page must actually show: " + target);
        }
    }
}
