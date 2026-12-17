using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgInteractPromptBubbleLocaleTests
    {
        [Test]
        public void ActivePromptBubbleFollowsLiveLocaleAcrossAllKindsAndUnsubscribesOnCleanup()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("InteractPromptBubbleLocaleTestHost");
            var uiCanvasGo = new GameObject("InteractPromptTargetCanvas", typeof(RectTransform), typeof(Canvas));
            var targetGo = new GameObject("InteractPromptTargetRect", typeof(RectTransform));
            RpgInteractPromptBubbleDirector director = null;
            try
            {
                var uiCanvas = uiCanvasGo.GetComponent<Canvas>();
                uiCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var targetRect = targetGo.GetComponent<RectTransform>();
                targetRect.SetParent(uiCanvasGo.transform, false);
                targetRect.sizeDelta = new Vector2(40f, 40f);
                targetRect.anchoredPosition = new Vector2(160f, 120f);

                director = host.AddComponent<RpgInteractPromptBubbleDirector>();

                // Talk: live ZH <-> EN switch without calling StepPrompt.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                director.ShowForUiTarget(targetRect, InteractPromptKind.Talk);
                Text labelText = director.PromptCanvas.GetComponentInChildren<Text>(true);
                Assert.That(labelText, Is.Not.Null);
                Assert.That(director.IsPromptVisible, Is.True);
                Assert.That(director.CurrentLabel, Is.EqualTo("对话"));
                Assert.That(labelText.text, Is.EqualTo("对话"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.IsPromptVisible, Is.True);
                Assert.That(director.CurrentLabel, Is.EqualTo("TALK"));
                Assert.That(labelText.text, Is.EqualTo("TALK"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.CurrentLabel, Is.EqualTo("对话"));
                Assert.That(labelText.text, Is.EqualTo("对话"));

                // Inspect
                director.ShowForUiTarget(targetRect, InteractPromptKind.Inspect);
                Assert.That(director.CurrentLabel, Is.EqualTo("调查"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.CurrentLabel, Is.EqualTo("INSPECT"));
                Assert.That(labelText.text, Is.EqualTo("INSPECT"));

                // Enter
                director.ShowForUiTarget(targetRect, InteractPromptKind.Enter);
                Assert.That(director.CurrentLabel, Is.EqualTo("ENTER"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.CurrentLabel, Is.EqualTo("进入"));
                Assert.That(labelText.text, Is.EqualTo("进入"));

                // Activate
                director.ShowForUiTarget(targetRect, InteractPromptKind.Activate);
                Assert.That(director.CurrentLabel, Is.EqualTo("启动"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.CurrentLabel, Is.EqualTo("ACTIVATE"));
                Assert.That(labelText.text, Is.EqualTo("ACTIVATE"));

                // RingBell
                director.ShowForUiTarget(targetRect, InteractPromptKind.RingBell);
                Assert.That(director.CurrentLabel, Is.EqualTo("RING BELL"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.CurrentLabel, Is.EqualTo("摇铃"));
                Assert.That(labelText.text, Is.EqualTo("摇铃"));

                // Custom label is preserved on locale switch.
                director.ShowForUiTarget(targetRect, InteractPromptKind.Enter, "OPEN GATE");
                Assert.That(director.CurrentLabel, Is.EqualTo("OPEN GATE"));
                Assert.That(labelText.text, Is.EqualTo("OPEN GATE"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.CurrentLabel, Is.EqualTo("OPEN GATE"));
                Assert.That(labelText.text, Is.EqualTo("OPEN GATE"));

                // Hidden prompt remains hidden with empty label on locale switch.
                director.HidePrompt();
                Assert.That(director.IsPromptVisible, Is.False);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.IsPromptVisible, Is.False);
                Assert.That(director.CurrentLabel, Is.EqualTo(string.Empty));

                // Cleanup unsubscribes safely.
                director.ShowForUiTarget(targetRect, InteractPromptKind.Talk);
                director.CleanupVisuals();
                Assert.That(director.IsPromptVisible, Is.False);
                Assert.That(director.PromptCanvas, Is.Null);
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
            }
            finally
            {
                if (director != null)
                {
                    director.CleanupVisuals();
                }

                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(targetGo);
                Object.DestroyImmediate(uiCanvasGo);
                Object.DestroyImmediate(host);
            }
        }
    }
}
