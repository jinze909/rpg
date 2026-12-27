using System;
using System.Collections;
using System.Collections.Generic;
using GamingIsLove.Makinom;
using GamingIsLove.ORKFramework;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.TestTools;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// RC-05's mountain-trail skirmish (docs/gameplay/STORY_ENCOUNTERS.md):
    /// the morning standoff, the avoidable ORK fight, and the one fact it
    /// may write. The winning path submits UGUI controls and picks targets.
    /// The loss fixture still drives its deliberately passive line directly.
    /// These fixtures do not establish a map entrance or hardware navigation.
    /// </summary>
    public sealed class RC05MountainSkirmishTests
    {
        private const int You = RC05MountainSkirmish.You;
        private const int Hao = RC05MountainSkirmish.HaoLie;
        private const int Zheng = RC05MountainSkirmish.ZhengYuan;
        private const int Lead = RC05MountainSkirmish.LeadBailiff;
        private const int A = RC05MountainSkirmish.BailiffA;
        private const int B = RC05MountainSkirmish.BailiffB;

        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        // In Play Mode the case panel types its text and holds its choices
        // until the page is read; a player reads it before choosing.
        private static void Press(RC05ThirdSquadView view, UnityEngine.UI.Button button)
        {
            view.Pager.FinishAll();
            view.Pager.Sync();
            button.onClick.Invoke();
        }

        private static RC05ThirdSquadHost OpenAtStandoff(Transform parent, Dictionary<string, int> values)
        {
            RC05ThirdSquadViewHostTests.SeedM08RosterCasesAvailable(values);
            var host = new RC05ThirdSquadHost(parent, () => true, () => false, () => true,
                () => true, () => true, () => false, Reader(values), (k, v) => values[k] = v);
            Assert.That(host.TryOpen(), Is.True);
            var view = host.ActiveView;
            Press(view, view.ObserveRollCallButton);
            Press(view, view.DeliverSaltGrainButton);
            Press(view, view.ProceedTalksButton);
            Assert.That(host.Session.Stage, Is.EqualTo(RC05Stage.MillMeeting));
            Assert.That(view.AtStandoff, Is.True);
            Assert.That(view.GuardSaltButton.gameObject.activeSelf, Is.True);
            Assert.That(view.ProceedTalksButton.gameObject.activeSelf, Is.True);
            return host;
        }

        [Test]
        public void HearingThemOutSkipsTheFightAndRecordsNoSkirmish()
        {
            var root = new GameObject("RC05 standoff talk");
            var values = new Dictionary<string, int>();
            RC05ThirdSquadHost host = null;
            try
            {
                host = OpenAtStandoff(root.transform, values);
                Press(host.ActiveView, host.ActiveView.ProceedTalksButton);
                Assert.That(host.ActiveSkirmish, Is.Null);
                Assert.That(host.Session.Stage, Is.EqualTo(RC05Stage.ThreePartyDecision));
                Assert.That(host.Session.SkirmishOccurred, Is.False);
                Press(host.ActiveView, host.ActiveView.CivilianPardonButton);
                Assert.That(host.IsResolved, Is.True);
                Assert.That(values[RC05ThirdSquadFacts.SkirmishKey], Is.EqualTo(0));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WithoutAnOrkSceneTheFightIsUnavailableAndBackingOffRecordsNoSkirmish()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("RC05 standoff without ORK");
            var values = new Dictionary<string, int>();
            RC05ThirdSquadHost host = null;
            try
            {
                host = OpenAtStandoff(root.transform, values);
                var caseView = host.ActiveView;
                LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("Story skirmish unavailable"));
                Press(caseView, caseView.GuardSaltButton);
                RC05MountainSkirmish skirmish = host.ActiveSkirmish;
                Assert.That(skirmish, Is.Not.Null);
                Assert.That(caseView.SkirmishActive, Is.True);
                Assert.That(caseView.Panel.gameObject.activeInHierarchy, Is.False, "The fight panel replaces the case panel.");
                Assert.That(skirmish.Runner.Phase, Is.EqualTo(RpgSkirmishPhase.Unavailable));
                Assert.That(skirmish.View.Commands[0].gameObject.activeSelf, Is.True);
                Assert.That(skirmish.View.Commands[1].gameObject.activeSelf, Is.False);

                skirmish.View.Commands[0].onClick.Invoke(); // step back and hear them out
                Assert.That(skirmish.IsDisposed, Is.True);
                Assert.That(host.ActiveSkirmish, Is.Null);
                Assert.That(caseView.Panel.gameObject.activeInHierarchy, Is.True);
                Assert.That(host.Session.Stage, Is.EqualTo(RC05Stage.ThreePartyDecision));
                Assert.That(host.Session.SkirmishOccurred, Is.False);
                Press(caseView, caseView.ContinueSmugglingButton);
                Assert.That(values[RC05ThirdSquadFacts.SkirmishKey], Is.EqualTo(0));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // ---- Real ORK -------------------------------------------------------

        private static IEnumerator WaitForFrameworks()
        {
            Assert.That(EditorApplication.isPlaying, Is.True, "Enter Play Mode from the test method itself.");
            // The domain reload reset the suite's instant typing.
            RpgDialoguePager.CharactersPerSecond = 0f;
            double deadline = EditorApplication.timeSinceStartup + 30;
            while ((!Maki.Initialized || !ORK.Initialized) && EditorApplication.timeSinceStartup < deadline)
                yield return null;
            Assert.That(Maki.Initialized && ORK.Initialized, Is.True);
        }

        internal static IEnumerator WaitFor(Func<bool> done, double seconds, string what,
            RpgSkirmishRunner runner = null)
        {
            double deadline = EditorApplication.timeSinceStartup + seconds;
            while (!done() && EditorApplication.timeSinceStartup < deadline)
                yield return null;
            Assert.That(done(), Is.True, "Timed out waiting for " + what +
                (runner != null ? " (" + runner.Describe() + ")" : ""));
        }

        internal static RpgSkirmishCommand WinningLine(RpgSkirmishRules rules, RpgSkirmishState state, int ally)
        {
            RpgSkirmishCommand[] plan;
            if (state.Round == 0)
                plan = new[] { RpgSkirmishCommand.Strike(A), RpgSkirmishCommand.Strike(A), RpgSkirmishCommand.Strike(B) };
            else if (state.Round == 1)
                plan = new[] { RpgSkirmishCommand.Strike(B), RpgSkirmishCommand.Strike(Lead), RpgSkirmishCommand.Special(Lead) };
            else
                plan = new[] { RpgSkirmishCommand.Strike(Lead), RpgSkirmishCommand.Strike(Lead), RpgSkirmishCommand.Strike(Lead) };
            return plan[ally];
        }

        internal static void SubmitBattleButton(Button button)
        {
            Assert.That(EventSystem.current, Is.Not.Null, "The Bootstrap scene must own the UI event system.");
            Assert.That(button.IsActive() && button.IsInteractable(), Is.True, button.name);
            Canvas.ForceUpdateCanvases();
            Assert.That(ExecuteEvents.Execute(button.gameObject,
                new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler), Is.True, button.name);
        }

        private static void SubmitBattleCommand(RpgSkirmishView view, RpgSkirmishOrkDirector director,
            int ally, RpgSkirmishCommand command)
        {
            var state = director.State;
            var rules = director.Rules;
            bool strike = command.Kind == RpgSkirmishCommandKind.Strike;
            var special = rules.Allies[ally].Special;
            Assert.That(director.CommittedCommand(ally), Is.Null);
            SubmitBattleButton(view.Commands[strike ? 0 : 1]);
            if (strike || special != RpgSkirmishSpecial.CountOff)
            {
                // Downed targets are omitted, and Cover excludes the current ally.
                bool otherAlly = !strike && special == RpgSkirmishSpecial.Cover;
                // Opponents are offered left to right as they stand (the
                // leader last); allies in rules order.
                int targetIndex = 0;
                if (otherAlly)
                {
                    for (int i = 0; i < command.Target; i++)
                        if (i != ally && state.IsAllyUp(i))
                            targetIndex++;
                }
                else
                {
                    for (int place = 0; place < view.EnemyCount; place++)
                    {
                        int e = view.EnemyAtSlot(place);
                        if (e == command.Target) break;
                        if (state.IsEnemyUp(e)) targetIndex++;
                    }
                }
                if (otherAlly)
                    Assert.That(command.Target != ally && state.IsAllyUp(command.Target), Is.True);
                else
                    Assert.That(state.IsEnemyUp(command.Target), Is.True);
                SubmitBattleButton(view.Commands[targetIndex]);
            }
            Assert.That(director.State.Round != state.Round ||
                director.CommittedCommand(ally).Equals(command), Is.True,
                $"The UI submitted a different command than {command} for ally {ally}.");
        }

        /// <summary>Commits each standing ally's command as ORK asks for it, until ORK ends the fight.</summary>
        internal static IEnumerator Fight(RpgSkirmishRunner runner,
            Func<RpgSkirmishRules, RpgSkirmishState, int, RpgSkirmishCommand> line,
            int maxRounds, RpgSkirmishView viaUi = null)
        {
            RpgSkirmishOrkDirector director = runner.Director;
            int startRound = director.State.Round;
            while (runner.Phase == RpgSkirmishPhase.Fighting && director.State.Round - startRound < maxRounds)
            {
                double deadline = EditorApplication.timeSinceStartup + 30;
                bool TryReadReadyCommand(out int nextAlly, out RpgSkirmishCommand nextCommand, out string details)
                {
                    nextAlly = director.ChoosingAlly;
                    nextCommand = default;
                    if (nextAlly < 0)
                    {
                        details = "ORK has not asked an ally for a command";
                        return false;
                    }

                    nextCommand = line(director.Rules, director.State, nextAlly);
                    details = $"ally {nextAlly}, expected {nextCommand}";
                    if (viaUi == null)
                        return true;

                    int slot = nextCommand.Kind == RpgSkirmishCommandKind.Strike ? 0 : 1;
                    Button button = viaUi.Commands[slot];
                    bool active = button.IsActive();
                    bool interactable = button.IsInteractable();
                    details += $", {button.name}: active={active}, interactable={interactable}";
                    return active && interactable;
                }

                while (runner.Phase == RpgSkirmishPhase.Fighting &&
                       EditorApplication.timeSinceStartup < deadline &&
                       !TryReadReadyCommand(out _, out _, out _))
                    yield return null;
                if (runner.Phase != RpgSkirmishPhase.Fighting) break;
                Assert.That(TryReadReadyCommand(out int ally, out RpgSkirmishCommand command, out string context),
                    Is.True, $"Timed out waiting for the live command ({context}) in {director.State}.");
                if (viaUi == null)
                    Assert.That(director.TryCommit(ally, command), Is.True, $"ORK refused {command} for ally {ally}");
                else
                    SubmitBattleCommand(viaUi, director, ally, command);
                yield return null;
            }
            Assert.That(director.DesyncCount, Is.Zero, "ORK HP must equal the rules after every round.");
            Assert.That(director.FallbackCount, Is.Zero, "No native enemy action may replace a telegraphed beat.");
        }

        private static void AssertOrkHolds(RpgSkirmishOrkDirector director, RpgSkirmishState state)
        {
            for (int i = 0; i < state.AllyCount; i++)
                Assert.That(RpgSkirmishOrkDirector.Hp(director.Ally(i)), Is.EqualTo(state.AllyHp(i)), "ally " + i);
            for (int i = 0; i < state.EnemyCount; i++)
                Assert.That(RpgSkirmishOrkDirector.Hp(director.Enemy(i)), Is.EqualTo(state.EnemyHp(i)), "enemy " + i);
        }

        private static void Capture(RpgSkirmishView view, string stage)
        {
            Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
            string originalLanguage = RpgUiLocalization.Language;
            float originalAspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "zh" : "en";
                    view.LayoutForViewportAspect(16f / 9f);
                    view.Refresh();
                    Canvas.ForceUpdateCanvases();
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, $"rc05-skirmish-{stage}-{suffix}-16x9", 960, 540);
                    view.LayoutForViewportAspect(450f / 1000f);
                    view.Refresh();
                    Canvas.ForceUpdateCanvases();
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, $"rc05-skirmish-{stage}-{suffix}-portrait", 450, 1000);
                    // Same live ORK stage and locale, without ticking or simulating
                    // input; the shorter artifact exposes bottom-control clipping.
                    view.LayoutForViewportAspect(320f / 568f);
                    view.Refresh();
                    Canvas.ForceUpdateCanvases();
                    string shortFrame = $"rc05-skirmish-{stage}-{suffix}-short";
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, shortFrame, 320, 568);
                    foreach (var command in view.Commands)
                    {
                        if (!command.IsActive()) continue;
                        var rect = (RectTransform)command.transform;
                        float pxHeight = rect.rect.height * view.Panel.localScale.y / 3f;
                        Assert.That(pxHeight, Is.GreaterThanOrEqualTo(44f - 0.5f),
                            $"{stage}/{suffix}: {command.name} must meet the 44px touch target floor at 320x568.");
                        var corners = new Vector3[4];
                        rect.GetWorldCorners(corners);
                        foreach (Vector3 corner in corners)
                        {
                            Vector3 local = view.Panel.InverseTransformPoint(corner);
                            Rect panel = view.Panel.rect;
                            Assert.That(local.x, Is.InRange(panel.xMin - 0.5f, panel.xMax + 0.5f),
                                $"{stage}/{suffix}: {command.name} goes beyond the panel width.");
                            Assert.That(local.y, Is.InRange(panel.yMin - 0.5f, panel.yMax + 0.5f),
                                $"{stage}/{suffix}: {command.name} goes beyond the panel height.");
                        }
                    }
                    if (language == RpgUiLocalization.Chinese && (stage == "won" || stage == "lost"))
                    {
                        Assert.That(view.Log.text, Does.Contain("。"), "Preserve the actual punctuation.");
                        AssertShortTerminalLogHasNoIsolatedGlyph(shortFrame);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
                view.LayoutForViewportAspect(originalAspect);
                view.Refresh();
            }
        }

        private static void AssertShortTerminalLogHasNoIsolatedGlyph(string frame)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            try
            {
                Assert.That(texture.LoadImage(System.IO.File.ReadAllBytes(
                    System.IO.Path.Combine("artifacts", "p0", "story", frame + ".png"))), Is.True);
                Assert.That(texture.width, Is.EqualTo(320));
                Assert.That(texture.height, Is.EqualTo(568));
                Color32[] pixels = texture.GetPixels32();
                const int x0 = 15, x1 = 305, y0 = 364, y1 = 430;
                int Measure(int x, int y)
                {
                    var pixel = pixels[(567 - y) * 320 + x];
                    return Mathf.Min(pixel.r, Mathf.Min(pixel.g, pixel.b));
                }
                var counts = new int[256];
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++) counts[Measure(x, y)]++;
                int Percentile(float quantile)
                {
                    int goal = Mathf.FloorToInt((x1 - x0) * (y1 - y0) * quantile), sum = 0;
                    for (int i = 0; i < counts.Length; i++)
                    {
                        sum += counts[i];
                        if (sum > goal) return i;
                    }
                    return 255;
                }
                int background = Percentile(.50f), ink = Percentile(.94f);
                Assert.That(ink - background, Is.GreaterThanOrEqualTo(15), "Log is too faint or the crop is wrong.");
                int votes = 0;
                foreach (float fraction in new[] { .34f, .40f, .46f })
                {
                    float cutoff = background + (ink - background) * fraction;
                    var bands = new List<(int left, int top, int right, int bottom, int pixels)>();
                    int start = -1, left = x1, right = x0, count = 0;
                    for (int y = y0; y <= y1; y++)
                    {
                        int lineCount = 0;
                        if (y < y1)
                            for (int x = x0; x < x1; x++)
                            {
                                if (Measure(x, y) < cutoff) continue;
                                lineCount++;
                                left = Mathf.Min(left, x);
                                right = Mathf.Max(right, x + 1);
                            }
                        if (lineCount > 0)
                        {
                            if (start < 0) start = y;
                            count += lineCount;
                        }
                        else if (start >= 0)
                        {
                            bands.Add((left, start, right, y, count));
                            start = -1; left = x1; right = x0; count = 0;
                        }
                    }
                    var significant = bands.FindAll(box => box.right - box.left > 100 && box.pixels > 130);
                    Assert.That(significant.Count, Is.GreaterThanOrEqualTo(2), "Require the round log and result, not an empty crop.");
                    var heights = significant.ConvertAll(box => box.bottom - box.top);
                    heights.Sort();
                    float height = (heights[(heights.Count - 1) / 2] + heights[heights.Count / 2]) * .5f;
                    if (bands.Exists(box => box.left <= 24 && box.top > significant[0].top &&
                        box.right - box.left <= .65f * height && box.bottom - box.top <= .65f * height &&
                        box.pixels <= .45f * height * height)) votes++;
                }
                Assert.That(votes, Is.LessThan(2),
                    frame + ": a standalone punctuation-sized band remains at the start of a visual line.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static List<int> PartyExperience(Group group)
        {
            var result = new List<int>();
            if (group == null) return result;
            foreach (Combatant member in group.GetGroup())
                result.Add(member == null ? -1 : member.Status[OrkPartyBridge.ExperienceStatus].GetValue());
            return result;
        }

        [UnityTest]
        public IEnumerator GuardingTheSaltIsAnOrkFightThatOnlyRecordsTheSkirmish()
        {
            // Enter Play Mode from the test method itself: a domain reload
            // does not resume an EnterPlayMode yielded from a nested iterator.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            var root = new GameObject("RC05 skirmish ORK");
            var values = new Dictionary<string, int>();
            string language = RpgUiLocalization.Language;
            Group previous = ORK.Game.PlayerHandler.GetGroup(0);
            List<int> experience = PartyExperience(previous);
            RC05ThirdSquadHost host = null;
            try
            {
                host = OpenAtStandoff(root.transform, values);
                var caseView = host.ActiveView;
                Press(caseView, caseView.GuardSaltButton);
                RC05MountainSkirmish skirmish = host.ActiveSkirmish;
                Assert.That(skirmish, Is.Not.Null);
                RpgSkirmishRunner runner = skirmish.Runner;
                yield return WaitFor(() => runner.Phase != RpgSkirmishPhase.Loading, 45, "the ORK party", runner);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Fighting), runner.Error + " / " + runner.Describe());
                yield return WaitFor(() => runner.Director.ChoosingAlly >= 0, 30, "the first chooser");
                AssertOrkHolds(runner.Director, runner.Rules.Initial());
                // The view follows the runner's change signal on its next update.
                yield return WaitFor(() => skirmish.View.Commands[0].gameObject.activeSelf, 5,
                    "the first commands", runner);
                Assert.That(skirmish.View.EnemyLine(A), Does.Contain("3"));
                // Check new-battle focus before the capture helper refreshes the view.
                // A forced refresh in the fixture must not be able to seed the focus.
                yield return WaitFor(() => EventSystem.current != null &&
                    EventSystem.current.currentSelectedGameObject == skirmish.View.Commands[0].gameObject,
                    5, "Strike receives focus from the new skirmish", runner);
                var focusedStrike = EventSystem.current.currentSelectedGameObject.GetComponent<Button>();
                int chooser = runner.Director.ChoosingAlly;
                Capture(skirmish.View, "opening");
                Assert.That(EventSystem.current?.currentSelectedGameObject, Is.SameAs(focusedStrike.gameObject),
                    "Evidence capture must not hand focus to another control.");
                SubmitBattleButton(focusedStrike); // choose Strike
                SubmitBattleButton(skirmish.View.Commands[3]); // cancel choosing a target
                Assert.That(runner.Director.ChoosingAlly, Is.EqualTo(chooser));
                Assert.That(runner.Director.CommittedCommand(chooser), Is.Null);
                yield return Fight(runner, WinningLine, 6, skirmish.View);
                yield return WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20, "ORK to end the fight");
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Won));
                Assert.That(runner.Director.History.Count, Is.EqualTo(4));
                AssertOrkHolds(runner.Director, runner.Director.State);
                Assert.That(runner.Director.State.AllyHp(Hao), Is.EqualTo(12), "The heavy swing was called out.");
                Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
                Assert.That(ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(previous), "ORK saves the story's own party.");
                CollectionAssert.AreEqual(experience, PartyExperience(previous), "The skirmish grants no experience.");
                Capture(skirmish.View, "won");

                SubmitBattleButton(skirmish.View.Commands[0]); // go on
                Assert.That(skirmish.IsDisposed, Is.True);
                Assert.That(host.Session.Stage, Is.EqualTo(RC05Stage.ThreePartyDecision));
                Assert.That(host.Session.SkirmishOccurred, Is.True);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(caseView.Body.text, Does.Contain("山路上那一仗打完"));
                Press(caseView, caseView.CivilianPardonButton);
                Assert.That(host.IsResolved, Is.True);
                Assert.That(values[RC05ThirdSquadFacts.SkirmishKey], Is.EqualTo(1));
                Assert.That(values.ContainsKey(RC02ZhengYuanFacts.RealZhengYuanFoundKey) &&
                    values[RC02ZhengYuanFacts.RealZhengYuanFoundKey] != 0, Is.False,
                    "Winning the fight verifies nobody.");
                yield return null;
                Assert.That(UnityEngine.Object.FindAnyObjectByType<RpgStoryBattleBridge>(), Is.Null);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                host?.Dispose();
                UnityEngine.Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator ALostFightRetriesFromItsOpeningAndLeavingRestoresTheParty()
        {
            // Enter Play Mode from the test method itself: a domain reload
            // does not resume an EnterPlayMode yielded from a nested iterator.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            var root = new GameObject("RC05 skirmish ORK retry");
            var values = new Dictionary<string, int>();
            string language = RpgUiLocalization.Language;
            Group previous = ORK.Game.PlayerHandler.GetGroup(0);
            RC05ThirdSquadHost host = null;
            try
            {
                host = OpenAtStandoff(root.transform, values);
                Press(host.ActiveView, host.ActiveView.GuardSaltButton);
                RC05MountainSkirmish skirmish = host.ActiveSkirmish;
                RpgSkirmishRunner runner = skirmish.Runner;
                yield return WaitFor(() => runner.Phase != RpgSkirmishPhase.Loading, 45, "the ORK party", runner);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Fighting), runner.Error + " / " + runner.Describe());

                yield return Fight(runner, (rules, state, ally) =>
                    RpgSkirmishRulesTests.PassiveCommands(rules, state)[ally], 30);
                yield return WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20, "ORK to end the fight");
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Lost));
                Assert.That(ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(previous));
                Assert.That(skirmish.View.Commands[0].gameObject.activeSelf, Is.True, "Try again");
                Assert.That(skirmish.View.Commands[1].gameObject.activeSelf, Is.True, "Step back");
                Capture(skirmish.View, "lost");

                SubmitBattleButton(skirmish.View.Commands[0]); // try again
                yield return WaitFor(() => runner.Phase == RpgSkirmishPhase.Fighting, 30, "the retry");
                Assert.That(runner.Attempts, Is.EqualTo(2));
                Assert.That(runner.Director.State, Is.EqualTo(runner.Rules.Initial()));
                Assert.That(runner.Director.LastStep, Is.Null);
                yield return WaitFor(() => runner.Director.ChoosingAlly >= 0, 30, "the first chooser of the retry");
                AssertOrkHolds(runner.Director, runner.Rules.Initial());

                // Leaving mid-fight ends the ORK battle and hands the party back.
                host.Dispose();
                host = null;
                Assert.That(skirmish.IsDisposed, Is.True);
                yield return null;
                Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
                Assert.That(ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(previous));
                Assert.That(values.ContainsKey(RC05ThirdSquadFacts.SkirmishKey) &&
                    values[RC05ThirdSquadFacts.SkirmishKey] != 0, Is.False);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                host?.Dispose();
                UnityEngine.Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator LeavingTheSkirmishMakesTheStorysOwnOrkGroupActiveAgain()
        {
            // The bridge fights from ORK group slot 0 and makes slot 0 active.
            // A story that was playing from another slot gets that slot back.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            var root = new GameObject("RC05 skirmish active group");
            var values = new Dictionary<string, int>();
            string language = RpgUiLocalization.Language;
            const int StoryGroup = 1;
            Group previous = ORK.Game.PlayerHandler.GetGroup(0);
            GameObject controlled = ORK.Control.ControlledPlayer;
            ORK.Game.PlayerHandler.AddGroup(StoryGroup);
            ORK.Game.PlayerHandler.SetActiveGroup(StoryGroup, false, false);
            RC05ThirdSquadHost host = null;
            try
            {
                host = OpenAtStandoff(root.transform, values);
                Press(host.ActiveView, host.ActiveView.GuardSaltButton);
                RpgSkirmishRunner runner = host.ActiveSkirmish.Runner;
                yield return WaitFor(() => runner.Phase != RpgSkirmishPhase.Loading, 45, "the ORK party", runner);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Fighting), runner.Error + " / " + runner.Describe());
                Assert.That(ORK.Game.PlayerHandler.IsActiveGroup(0), Is.True, "The fight runs from slot 0.");

                host.Dispose();
                host = null;
                yield return null;
                Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
                Assert.That(ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(previous));
                Assert.That(ORK.Game.PlayerHandler.IsActiveGroup(StoryGroup), Is.True,
                    "The story's own group is active again after the skirmish.");
                Assert.That(ORK.Control.ControlledPlayer, Is.SameAs(controlled));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                host?.Dispose();
                if (ORK.Initialized)
                    ORK.Game.PlayerHandler.SetActiveGroup(0, false, false);
                UnityEngine.Object.Destroy(root);
            }
        }

        [UnityTearDown]
        public IEnumerator ExitPlay()
        {
            if (EditorApplication.isPlaying)
                yield return new ExitPlayMode();
        }
    }
}
