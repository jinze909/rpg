using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// RC-04 ("盐雾里的应声") by sea: on the M09 day in Linchao Qi Que's boat
    /// waits at the west end of the quay while the case is open. The player
    /// boards, sails into the fog, listens three times for the slow human
    /// voice, lands on the reef, decides Ding Yue's outcome there and reads
    /// its ending before sailing back to the same quay. Only the case's own
    /// facts are written.
    /// </summary>
    public sealed class RC04DingYueVoyageTests
    {
        private static Dictionary<string, int> SeedM09Day()
        {
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true);
            Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, (k, v) => values[k] = v), Is.True);
            return values;
        }

        [Test]
        public void TheBoatIsOfferedOnlyWhileTheCaseIsOpen()
        {
            Assert.That(RC04DingYueVoyage.Offered(M08LinchaoNightTownTests.Reader(
                M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true))), Is.False,
                "Before the notice lists the cases there is no boat.");
            Dictionary<string, int> values = SeedM09Day();
            Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
            Assert.That(RC04DingYueVoyage.Offered(read), Is.True);
            values[RC04DingYueReefFacts.RoundsCompletedKey] = 3;
            Assert.That(RC04DingYueVoyage.Offered(read), Is.False, "A half-saved case has no boat.");
            values[RC04DingYueReefFacts.RoundsCompletedKey] = 0;
            Assert.That(RC04DingYueReefFacts.TryRecord(
                new RC04ReefRecord(3, false, RC04Resolution.LeaveWithSignalBeacon), read,
                (k, v) => values[k] = v), Is.True);
            Assert.That(RC04DingYueVoyage.Offered(read), Is.False, "A settled case has no boat.");
        }

        [UnityTest]
        public IEnumerator QiQuesBoatFromTheQuayTakesDingYueAshore()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            // Lambdas' closures created before the reload would be lost:
            // the voyage runs in its own iterator.
            yield return RunVoyage();
            yield return new ExitPlayMode();
        }

        private static IEnumerator RunVoyage()
        {
            float typing = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 0f;
            var input = new InputTestFixture();
            var owner = new GameObject("RC04 reef voyage");
            string language = RpgUiLocalization.Language;
            M06MineCampSceneHost host = null;
            input.Setup();
            try
            {
                InputSystem.AddDevice<Gamepad>();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Dictionary<string, int> facts = SeedM09Day();
                Func<string, int> read = M08LinchaoNightTownTests.Reader(facts);
                var written = new List<string>();
                bool recording = false;
                Action<string, int> write = (key, value) =>
                {
                    if (recording) written.Add(key);
                    facts[key] = value;
                };
                Assert.That(M06MineCampSceneHost.TryCreateResume(owner.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out host), Is.True);
                yield return Frames(host, 2);

                M08LinchaoNightTown town = host.ActiveNightTown;
                Assert.That(town, Is.Not.Null);
                Assert.That(town.IsAfterNotice, Is.True);
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.ReefBoatSpot), Is.True,
                    "Qi Que's boat waits at the west end of the quay on the M09 day.");
                recording = true;
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.ReefBoatSpot), Is.True);
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                yield return Frames(host, 2);

                RC04DingYueVoyage voyage = host.ActiveReefVoyage;
                Assert.That(voyage, Is.Not.Null, "Going to the boat offers it.");
                RpgStoryChoiceCardView boat = voyage.ActiveCard;
                Assert.That(boat, Is.Not.Null);
                Assert.That(boat.Body.text.Replace("\n", ""), Does.Contain("潮窗"));
                boat.LayoutForViewportAspect(16f / 9f);
                RpgFrameCapture.CaptureOverlayCanvasAt(boat.Canvas, "rc04-reef-boat-card-zh-960x540", 960, 540);
                AssertBodyFits(boat, "the boat card (zh)");
                AssertShortPortraitChoices(voyage, boat, "rc04-reef-boat-card", 2);

                // Not yet: back to the walk, the boat still there.
                boat.Choice(1).onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(host.ActiveReefVoyage, Is.Null);
                Assert.That(host.ActiveNightTown, Is.SameAs(town));
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.ReefBoatSpot), Is.True);

                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.ReefBoatSpot), Is.True);
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                yield return Frames(host, 2);
                voyage = host.ActiveReefVoyage;
                Assert.That(voyage, Is.Not.Null);
                voyage.ActiveCard.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);

                Assert.That(voyage.Boarded, Is.True);
                Assert.That(host.ActiveNightTown, Is.Null, "Boarding lets the town go.");
                RpgStoryChoiceCardView crossing = voyage.ActiveCard;
                Assert.That(crossing, Is.Not.Null);
                Assert.That(voyage.CardSea, Is.Not.Null, "The crossing is read on the sea.");
                crossing.LayoutForViewportAspect(16f / 9f);
                RpgFrameCapture.CaptureOverlayCanvasAt(crossing.Canvas, "rc04-reef-crossing-zh-960x540", 960, 540);
                AssertShortPortraitChoices(voyage, crossing, "rc04-reef-crossing", 1);
                Assert.That(written, Is.Empty, "The boat and the crossing write nothing.");
                crossing.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);

                Assert.That(voyage.AtSea, Is.True);
                RC04ReefListeningView listening = voyage.ActiveListening;
                Assert.That(listening, Is.Not.Null, "Into the fog: the listening opens.");
                Assert.That(voyage.FogSea, Is.Not.Null, "It is heard over the fogbound sea.");
                listening.LayoutForViewportAspect(16f / 9f);
                voyage.LayoutForViewportAspect(16f / 9f);
                Canvas listeningCanvas = listening.Panel.GetComponentInParent<Canvas>();
                RpgFrameCapture.CaptureOverlayCanvasAt(listeningCanvas, "rc04-reef-listening-zh-960x540", 960, 540);

                // Following the fast reply first does not count; then three
                // rounds of the slow voice find the tide window.
                yield return ClickWhenReady(host, listening.Pager, () => listening.FastEchoButton);
                Assert.That(listening.Session.CompletedListeningRounds, Is.EqualTo(0));
                for (int round = 0; round < RC04DingYueReefFacts.RequiredListeningRounds; round++)
                    yield return ClickWhenReady(host, listening.Pager, () => listening.SlowEchoButton);
                Assert.That(listening.Session.TidalWindowLocated, Is.True);
                Assert.That(written, Is.Empty, "Listening writes nothing.");
                yield return ClickWhenReady(host, listening.Pager, () => listening.ApproachButton);
                yield return Frames(host, 2);

                RC04ReefResolutionView reef = voyage.ActiveReef;
                Assert.That(reef, Is.Not.Null, "The slow voice leads to the reef.");
                Assert.That(voyage.FogSea, Is.Not.Null);
                reef.LayoutForViewportAspect(16f / 9f);
                voyage.LayoutForViewportAspect(16f / 9f);
                Canvas reefCanvas = reef.Panel.GetComponentInParent<Canvas>();
                Assert.That(voyage.FogSea.Backing.GetComponentInParent<Canvas>(), Is.SameAs(reefCanvas),
                    "The fog goes under the reef panel.");
                RpgFrameCapture.CaptureOverlayCanvasAt(reefCanvas, "rc04-reef-ding-yue-zh-960x540", 960, 540);
                // SCENE_SCRIPT_RC04 三·揭: one of two questions to Ding Yue
                // before the three ways open; the boat is Qi Que's own.
                Assert.That(reef.AwaitingQuestion, Is.True);
                Assert.That(reef.CanChoose(RC04Resolution.LeaveWithSignalBeacon), Is.False,
                    "Nothing is decided before Ding Yue is asked.");
                Assert.That(reef.BringDingYueButton.gameObject.activeSelf, Is.False);
                Assert.That(reef.Story.text.Replace("\n", ""), Does.Contain("却不敢承认"));
                // At 320x568, the full sailing path must expose both questions on screen
                // after the arrival dialogue, without prematurely exposing a resolution.
                foreach (var locale in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    voyage.LayoutForViewportAspect(320f / 568f);
                    reef.LayoutForViewportAspect(320f / 568f);
                    reef.Pager.FinishAll();
                    Canvas.ForceUpdateCanvases();
                    var beast = reef.AskAboutTheBeastButton;
                    var names = reef.AskAboutTheNamesButton;
                    Assert.That(beast.gameObject.activeInHierarchy && beast.IsInteractable());
                    Assert.That(names.gameObject.activeInHierarchy && names.IsInteractable());
                    Assert.That(reef.BringDingYueButton.gameObject.activeSelf, Is.False);
                    Vector2 size = RpgUiTheme.LogicalCanvasSize(320f / 568f);
                    Rect bounds = new Rect(-size * 0.5f, size);
                    foreach (var button in new[] { beast, names })
                    {
                        var corners = new Vector3[4];
                        ((RectTransform)button.transform).GetWorldCorners(corners);
                        foreach (var corner in corners)
                            Assert.That(bounds.Contains((Vector2)reefCanvas.transform.InverseTransformPoint(corner)),
                                Is.True, "The whole question target must be in the short portrait.");
                        var text = button.GetComponentInChildren<UnityEngine.UI.Text>();
                        Assert.That(text.preferredHeight,
                            Is.LessThanOrEqualTo(text.rectTransform.rect.height + 1f));
                    }
                    string suffix = locale == RpgUiLocalization.Chinese ? "zh" : "en";
                    RpgFrameCapture.CaptureOverlayCanvasAt(reefCanvas,
                        "rc04-reef-question-" + suffix + "-320x568", 320, 568);
                    Assert.That(written, Is.Empty, "Reading the questions writes nothing.");
                }
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                voyage.LayoutForViewportAspect(16f / 9f);
                reef.LayoutForViewportAspect(16f / 9f);
                yield return ClickWhenReady(host, reef.Pager, () => reef.AskAboutTheNamesButton);
                Assert.That(reef.AwaitingQuestion, Is.False);
                Assert.That(reef.AskAboutTheBeastButton.gameObject.activeSelf, Is.False);
                string answered = reef.Story.text.Replace("\n", "");
                Assert.That(answered, Does.Contain("你为什么每晚都要对着雾叫名字"));
                Assert.That(answered, Does.Contain("祁雀：“这只兽留着"),
                    "Qi Que does the sums on her own boat.");
                Assert.That(written, Is.Empty, "The question writes nothing.");
                reef.Pager.FinishAll();
                RpgFrameCapture.CaptureOverlayCanvasAt(reefCanvas, "rc04-reef-ding-yue-answer-zh-960x540", 960, 540);
                Assert.That(reef.CanChoose(RC04Resolution.KillMimicBeastWithAyuanSong), Is.False,
                    "Nothing is killed before A Yuan sings and the crew win the fight (RC04BeastBranchesTests).");
                Assert.That(reef.CanPrepare(RC04Resolution.KillMimicBeastWithAyuanSong), Is.True,
                    "A Yuan sailed on Qi Que's route: he can be asked to sing.");
                Assert.That(reef.CanChoose(RC04Resolution.KillMimicBeastWithPreparedDecoy), Is.False,
                    "No ambush was prepared.");
                Assert.That(reef.CanChoose(RC04Resolution.LeaveWithSignalBeacon), Is.True);

                // The prior short-screen evidence covered the two questions, not the
                // four resolution hitboxes. Reach them through the same sailing route.
                var outcomes = new[] { reef.SongKillButton, reef.DecoyKillButton,
                    reef.BringDingYueButton, reef.BeaconButton };
                voyage.LayoutForViewportAspect(320f / 800f);
                Assert.That(((RectTransform)outcomes[0].transform).sizeDelta.y, Is.EqualTo(72f),
                    "The taller portrait keeps its existing layout.");
                foreach (var locale in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    voyage.LayoutForViewportAspect(320f / 568f);
                    reef.Pager.FinishAll();
                    Canvas.ForceUpdateCanvases();
                    Assert.That(reef.AwaitingQuestion, Is.False);
                    Assert.That(reef.AskAboutTheNamesButton.gameObject.activeSelf, Is.False);
                    Assert.That(written, Is.Empty, "No fact may be written by changing screen or language.");
                    var canvasSize = RpgUiTheme.LogicalCanvasSize(320f / 568f);
                    var bounds = new Rect(-canvasSize * 0.5f, canvasSize);
                    float previousBottom = float.PositiveInfinity;
                    foreach (var choice in outcomes)
                    {
                        Assert.That(choice.gameObject.activeInHierarchy, Is.True);
                        var rect = (RectTransform)choice.transform;
                        var corners = new Vector3[4];
                        rect.GetWorldCorners(corners);
                        Vector2 bottom = reefCanvas.transform.InverseTransformPoint(corners[0]);
                        Vector2 top = reefCanvas.transform.InverseTransformPoint(corners[2]);
                        Assert.That(bounds.Contains(bottom) && bounds.Contains(top), Is.True,
                            choice.name + " lies outside the actual short viewport.");
                        Assert.That((top.y - bottom.y) * 568f / canvasSize.y,
                            Is.GreaterThanOrEqualTo(43.9f), choice.name);
                        Assert.That(top.y, Is.LessThan(previousBottom), "Touch targets must not overlap.");
                        previousBottom = bottom.y;
                        var label = choice.GetComponentInChildren<UnityEngine.UI.Text>();
                        Assert.That(label.preferredHeight, Is.LessThanOrEqualTo(label.rectTransform.rect.height + 1f),
                            choice.name + " text cannot be clipped.");
                    }
                    Assert.That(reef.BringDingYueButton.IsInteractable(), Is.True);
                    Assert.That(reef.DecoyKillButton.IsInteractable(), Is.False,
                        "A bigger button must not unlock an unprepared option.");
                    string suffix = locale == RpgUiLocalization.Chinese ? "zh" : "en";
                    RpgFrameCapture.CaptureOverlayCanvasAt(reefCanvas,
                        "rc04-reef-outcomes-" + suffix + "-320x568", 320, 568);
                }

                yield return ClickWhenReady(host, reef.Pager, () => reef.BringDingYueButton);
                yield return Frames(host, 2);

                Assert.That(voyage.IsSettled, Is.True);
                Assert.That(voyage.ActiveReef, Is.Null);
                RpgStoryChoiceCardView ending = voyage.ActiveCard;
                Assert.That(ending, Is.Not.Null, "The ending is read before sailing home.");
                Assert.That(ending.Body.text.Replace("\n", ""), Does.Contain("渔婆的笔迹"));
                ending.LayoutForViewportAspect(16f / 9f);
                RpgFrameCapture.CaptureOverlayCanvasAt(ending.Canvas, "rc04-reef-ending-zh-960x540", 960, 540);
                AssertBodyFits(ending, "the ending (zh)");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                ending.LayoutForViewportAspect(16f / 9f);
                RpgFrameCapture.CaptureOverlayCanvasAt(ending.Canvas, "rc04-reef-ending-en-960x540", 960, 540);
                AssertBodyFits(ending, "the ending (en)");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                AssertShortPortraitChoices(voyage, ending, "rc04-reef-ending", 1);

                Assert.That(RC04DingYueReefFacts.TryRead(read, out RC04ReefRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(RC04Resolution.BringDingYueBack));
                Assert.That(saved.Value.ListeningRoundsCompleted, Is.EqualTo(3));
                Assert.That(written, Is.Not.Empty);
                foreach (string key in written)
                    Assert.That(key, Does.StartWith("rpg.story.rc04."), "Only RC-04's own facts are written.");

                ending.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);

                Assert.That(host.ActiveReefVoyage, Is.Null);
                M08LinchaoNightTown back = host.ActiveNightTown;
                Assert.That(back, Is.Not.Null, "The boat comes back to the Linchao quay.");
                Assert.That(back.IsWalking, Is.True);
                Assert.That(back.Walk.HasSpot(M08LinchaoNightTown.ReefBoatSpot), Is.False,
                    "The case is settled: no boat waits any more.");
                Assert.That(back.Walk.HasSpot(M08LinchaoNightTown.QiQueSpot), Is.True,
                    "The day goes on to Qi Que's table.");
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.Destroy(owner);
                RpgUiLocalization.SetLanguage(language);
                RpgDialoguePager.CharactersPerSecond = typing;
                input.TearDown();
            }
        }

        private static void AssertBodyFits(RpgStoryChoiceCardView card, string what)
        {
            Canvas.ForceUpdateCanvases();
            Assert.That(card.Body.preferredHeight,
                Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f),
                what + " shows its last line.");
        }

        private static void AssertShortPortraitChoices(RC04DingYueVoyage voyage,
            RpgStoryChoiceCardView card, string stage, int choiceCount)
        {
            const float portraitAspect = 320f / 568f;
            float pixelsPerUnit = 568f / RpgUiTheme.LogicalCanvasSize(portraitAspect).y;
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    voyage.LayoutForViewportAspect(portraitAspect);
                    Canvas.ForceUpdateCanvases();
                    AssertBodyFits(card, $"{stage} ({lang}) portrait");
                    float previousBottom = float.PositiveInfinity;
                    for (int i = 0; i < choiceCount; i++)
                    {
                        UnityEngine.UI.Button choice = card.Choice(i);
                        Assert.That(choice.gameObject.activeInHierarchy && choice.IsInteractable(), Is.True,
                            $"{stage} ({lang}) choice {i} must be active and interactable.");
                        var rect = (RectTransform)choice.transform;
                        Assert.That(rect.rect.height * pixelsPerUnit, Is.GreaterThanOrEqualTo(44f - 0.01f),
                            $"{stage} ({lang}) choice {i} must meet the 44px portrait target floor.");
                        float top = rect.anchoredPosition.y + rect.rect.height * 0.5f;
                        Assert.That(top, Is.LessThan(previousBottom),
                            $"{stage} ({lang}) choice targets must not overlap.");
                        previousBottom = rect.anchoredPosition.y - rect.rect.height * 0.5f;
                        UnityEngine.UI.Text label = choice.GetComponentInChildren<UnityEngine.UI.Text>();
                        Assert.That(label, Is.Not.Null);
                        Assert.That(label.text, Is.Not.Empty);
                        Assert.That(label.preferredHeight,
                            Is.LessThanOrEqualTo(label.rectTransform.rect.height + 0.5f),
                            $"{stage} ({lang}) choice {i} label must fit inside its button.");
                    }
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, $"{stage}-{suffix}-320x568", 320, 568);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                voyage.LayoutForViewportAspect(16f / 9f);
            }
        }

        private static IEnumerator Frames(M06MineCampSceneHost host, int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
                if (host != null && !host.IsDisposed)
                    host.Tick(Time.unscaledDeltaTime);
            }
        }

        // Read the pager to its last page, wait for the held choice to fade
        // in, then press it: the clicks a player makes, without timing guesses.
        private static IEnumerator ClickWhenReady(M06MineCampSceneHost host, RpgDialoguePager pager,
            Func<UnityEngine.UI.Button> button)
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < deadline)
            {
                UnityEngine.UI.Button target = button();
                if (pager != null)
                {
                    pager.RevealPage();
                    if (pager.HasMorePages)
                    {
                        pager.NextButton.onClick.Invoke();
                        yield return Frames(host, 1);
                        continue;
                    }
                }
                if (target != null && target.IsActive() && target.IsInteractable())
                    break;
                yield return Frames(host, 1);
            }
            UnityEngine.UI.Button ready = button();
            Assert.That(ready != null && ready.IsActive() && ready.IsInteractable(), Is.True,
                "The choice " + (ready != null ? ready.name : "(none)") + " never became pressable.");
            ready.onClick.Invoke();
            yield return Frames(host, 1);
        }
    }
}
