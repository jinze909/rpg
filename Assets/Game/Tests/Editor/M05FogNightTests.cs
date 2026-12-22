using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M05 一·海峡听雾 around the listening: with the story's
    /// ShowFogNightDialogue, cast-off opens the first night's talk before
    /// the fog, and a cleared reef plays the night's last words before the
    /// outer harbor. Qi Que's lines need her boat; otherwise the pilot
    /// teaches. A failed crossing gets no ending.
    /// </summary>
    public sealed class M05FogNightTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        private static void Seed(Dictionary<string, int> values, M03VoyageChoice route)
        {
            Action<string, int> write = (k, v) => values[k] = v;
            var encounter = new M03LuJunEncounter(M02BridgeEvidence.None, true);
            encounter.Begin();
            encounter.ObserveRollCall();
            encounter.Ask(M03LuJunOpening.NeedAShip);
            encounter.ChooseVoyage(route);
            Assert.That(M03LuJunFacts.TryRecord(encounter, write), Is.True);
            var manifest = new M04DepartureManifest(
                route, "Verified hull", "A Yuan", 4,
                "Shallow tender", true, 16, 8, "Named receiver",
                false, route == M03VoyageChoice.LuJunEscort);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
        }

        private static FogListeningSession ClearLeg() =>
            new FogListeningSession(new[]
            {
                new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80)
            }, maxListenFocus: 1, maxHullIntegrity: 2);

        private static FogListeningSession FailingLeg() =>
            new FogListeningSession(new[]
            {
                new FogListeningCue(FogBearing.Ahead, FogCueKind.ReefSurf, 40)
            }, maxListenFocus: 1, maxHullIntegrity: 1);

        [Test]
        public void ChineseFirstNightOnQiQuesBoat() =>
            AssertFirstNight(RpgUiLocalization.Chinese, M03VoyageChoice.QiQueMerchant,
                "祁雀", "我的名字贵", "引水钱", "m05-fog-night");

        [Test]
        public void EnglishFirstNightOnQiQuesBoat() =>
            AssertFirstNight(RpgUiLocalization.English, M03VoyageChoice.QiQueMerchant,
                "Qi Que", "My name is expensive", "pilot's fee", "m05-fog-night");

        [Test]
        public void WithoutQiQueThePilotTeaches() =>
            AssertFirstNight(RpgUiLocalization.Chinese, M03VoyageChoice.LuJunEscort,
                "教你的人", "不收钱的本事", "船上的人才直起腰", null);

        private static void AssertFirstNight(string language, M03VoyageChoice route,
            string teacher, string preludeLine, string epilogueLine, string capture)
        {
            var root = new GameObject("M05 first night at sea");
            var values = new Dictionary<string, int>();
            Seed(values, route);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string previous = RpgUiLocalization.Language;
            M04ToM05SeaCrossingHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                int completions = 0;
                Assert.That(M04ToM05SeaCrossingHost.TryOpen(
                    root.transform, ClearLeg, new M05LandingReport(3, 10, true, true), read, write,
                    _ => completions++, _ => Assert.Fail("The fog was cleared."), out host), Is.True);
                host.ShowFogNightDialogue = true;

                host.CastOffView.CastOffButton.onClick.Invoke();
                Assert.That(values[M04DepartureFacts.SailedKey], Is.EqualTo(1));
                Assert.That(host.Stage, Is.EqualTo(M04ToM05SeaCrossingStage.FogPrelude));
                Assert.That(host.CastOffView, Is.Null);
                Assert.That(host.FogHost, Is.Null, "The listening waits for the night's talk.");
                M05FogNightCard prelude = host.FogNightCard;
                Assert.That(prelude, Is.Not.Null);
                string text = prelude.Pager.FullText;
                Assert.That(text, Does.Contain(preludeLine));
                bool qiQue = route == M03VoyageChoice.QiQueMerchant;
                Assert.That(text.Contains("潮") || text.Contains("'tide'"), Is.EqualTo(qiQue),
                    "Ayuan and Qi Que talk about the song only when both are aboard.");
                Assert.That(prelude.Pager.ChoiceAlpha, Is.Zero, "The call waits for the last page.");
                for (int i = 0; i < prelude.Pager.PageCount * 2 && prelude.Pager.CurrentSpeaker != teacher; i++)
                    prelude.Pager.Continue();
                Assert.That(prelude.Pager.CurrentSpeaker, Is.EqualTo(teacher));
                prelude.Pager.FinishAll();
                if (capture != null)
                    RpgFrameCapture.CaptureStoryCanvas(prelude.Panel.GetComponentInParent<Canvas>(),
                        capture + "-prelude-" + language);
                prelude.ContinueButton.onClick.Invoke();
                Assert.That(host.Stage, Is.EqualTo(M04ToM05SeaCrossingStage.FogPassage));
                Assert.That(host.FogNightCard, Is.Null);
                Assert.That(host.FogHost, Is.Not.Null);

                host.FogHost.View.HoldButton.onClick.Invoke();
                host.FogHost.View.ContinueButton.onClick.Invoke();
                Assert.That(values[FogListeningFacts.SucceededKey], Is.EqualTo(1));
                Assert.That(host.Stage, Is.EqualTo(M04ToM05SeaCrossingStage.FogEpilogue));
                Assert.That(host.OuterHarborHost, Is.Null, "The outer harbor waits for the night's last words.");
                M05FogNightCard epilogue = host.FogNightCard;
                Assert.That(epilogue, Is.Not.Null);
                Assert.That(epilogue.Pager.FullText, Does.Contain(epilogueLine));
                // The script's standard path: Qi Que's boat slips round the
                // waiting boat before she straightens up (SCENE_SCRIPT_M05 一).
                bool slipsPast = epilogue.Pager.FullText.Contains("对面有人在打哈欠") ||
                    epilogue.Pager.FullText.Contains("someone on the other boat yawning");
                Assert.That(slipsPast, Is.EqualTo(qiQue));
                if (qiQue && capture != null)
                {
                    const int width = 320;
                    const int height = 568;
                    float originalAspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
                    bool zh = language == RpgUiLocalization.Chinese;
                    string expected = zh ? "对面有人在打哈欠" : "someone on the other boat yawning";

                    epilogue.LayoutForViewportAspect((float)width / height);
                    string Shown() => epilogue.Body.text.Replace("\r", "").Replace("\n", zh ? "" : " ");
                    epilogue.Pager.RevealPage();
                    int pageLimit = epilogue.Pager.PageCount;
                    for (int i = 0; i < pageLimit && epilogue.Pager.HasMorePages && !Shown().Contains(expected); i++)
                    {
                        Assert.That(epilogue.Pager.NextButton.interactable, Is.True);
                        epilogue.Pager.NextButton.onClick.Invoke();
                        epilogue.Pager.RevealPage();
                    }
                    Assert.That(Shown(), Does.Contain(expected), "The captured page must show the actual crossing.");
                    Assert.That(host.Stage, Is.EqualTo(M04ToM05SeaCrossingStage.FogEpilogue));
                    Assert.That(host.OuterHarborHost, Is.Null, "Paging does not enter the harbor.");
                    Canvas.ForceUpdateCanvases();
                    RpgFrameCapture.CaptureOverlayCanvasAt(epilogue.Panel.GetComponentInParent<Canvas>(),
                        capture + "-slip-past-320x568-" + (zh ? "zh" : "en"), width, height);
                    epilogue.LayoutForViewportAspect(originalAspect);
                }
                epilogue.Pager.FinishAll();
                if (capture != null)
                    RpgFrameCapture.CaptureStoryCanvas(epilogue.Panel.GetComponentInParent<Canvas>(),
                        capture + "-epilogue-" + language);
                epilogue.ContinueButton.onClick.Invoke();
                Assert.That(host.Stage, Is.EqualTo(M04ToM05SeaCrossingStage.OuterHarbor));
                Assert.That(host.FogNightCard, Is.Null);
                Assert.That(host.FogHost, Is.Null);
                Assert.That(host.OuterHarborHost, Is.Not.Null);
                Assert.That(completions, Is.Zero);
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AFailedCrossingHasNoEnding()
        {
            var root = new GameObject("M05 first night failed");
            var values = new Dictionary<string, int>();
            Seed(values, M03VoyageChoice.QiQueMerchant);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M04ToM05SeaCrossingHost host = null;
            try
            {
                int failures = 0;
                Assert.That(M04ToM05SeaCrossingHost.TryOpen(
                    root.transform, FailingLeg, new M05LandingReport(3, 10, true, true), read, write,
                    _ => Assert.Fail("No harbor after a failed crossing."), _ => failures++, out host), Is.True);
                host.ShowFogNightDialogue = true;
                host.CastOffView.CastOffButton.onClick.Invoke();
                host.FogNightCard.Pager.FinishAll();
                host.FogNightCard.ContinueButton.onClick.Invoke();
                host.FogHost.View.HoldButton.onClick.Invoke();
                host.FogHost.View.ContinueButton.onClick.Invoke();
                Assert.That(failures, Is.EqualTo(1));
                Assert.That(host.Stage, Is.EqualTo(M04ToM05SeaCrossingStage.FogFailed));
                Assert.That(host.FogNightCard, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WithoutTheStorysFlagTheCrossingIsUnchanged()
        {
            var root = new GameObject("M05 first night off");
            var values = new Dictionary<string, int>();
            Seed(values, M03VoyageChoice.QiQueMerchant);
            M04ToM05SeaCrossingHost host = null;
            try
            {
                Assert.That(M04ToM05SeaCrossingHost.TryOpen(
                    root.transform, ClearLeg, new M05LandingReport(3, 10, true, true),
                    Reader(values), (k, v) => values[k] = v, _ => { }, _ => { }, out host), Is.True);
                host.CastOffView.CastOffButton.onClick.Invoke();
                Assert.That(host.Stage, Is.EqualTo(M04ToM05SeaCrossingStage.FogPassage));
                Assert.That(host.FogNightCard, Is.Null);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
