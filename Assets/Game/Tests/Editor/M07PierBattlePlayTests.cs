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
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// M07 「强行突围」 pier battle in the Bootstrap scene with real ORK: the
    /// fight to a win and to a loss through the shared skirmish panel, Regroup,
    /// the handover after a loss, leaving mid-fight, the HUD over the pier
    /// band, and the zh/en frames at 960x540 and 320x800 (QA criteria 3-6, 8,
    /// 9 and 11). Every test enters Play Mode from its own method.
    /// </summary>
    public sealed class M07PierBattlePlayTests
    {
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

        private static IEnumerator StartFight(M07PierBattleTests.Night night, Action<M07PierBattle> started)
        {
            M07ExtractionNightView view = night.View;
            Assert.That(view.OffersPierBattle, Is.True);
            M07PierBattleTests.Press(view, view.ExecutePlanButton);
            M07PierBattle battle = night.Host.ActivePierBattle;
            Assert.That(battle, Is.Not.Null);
            Assert.That(view.PierBattleActive, Is.True);
            RpgSkirmishRunner runner = battle.Runner;
            yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Loading, 45,
                "the ORK party", runner);
            Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Fighting), runner.Error + " / " + runner.Describe());
            yield return RC05MountainSkirmishTests.WaitFor(() => runner.Director.ChoosingAlly >= 0, 30,
                "the first chooser", runner);
            yield return RC05MountainSkirmishTests.WaitFor(() => battle.View.Commands[0].gameObject.activeSelf, 5,
                "the first commands", runner);
            started(battle);
        }

        private static void AssertOrkHolds(RpgSkirmishOrkDirector director, RpgSkirmishState state)
        {
            for (int i = 0; i < state.AllyCount; i++)
                Assert.That(RpgSkirmishOrkDirector.Hp(director.Ally(i)), Is.EqualTo(state.AllyHp(i)), "ally " + i);
            for (int i = 0; i < state.EnemyCount; i++)
                Assert.That(RpgSkirmishOrkDirector.Hp(director.Enemy(i)), Is.EqualTo(state.EnemyHp(i)), "enemy " + i);
        }

        private readonly struct OrkSnapshot : IEquatable<OrkSnapshot>
        {
            public OrkSnapshot(Combatant unit)
            {
                Hp = RpgSkirmishOrkDirector.Hp(unit);
                MaxHp = unit.Status[OrkPartyBridge.HealthStatusIndex].GetMaxValue();
                Dead = unit.Status.IsDead;
            }

            public int Hp { get; }
            public float MaxHp { get; }
            public bool Dead { get; }
            public bool Equals(OrkSnapshot other) => Hp == other.Hp && Mathf.Approximately(MaxHp, other.MaxHp) && Dead == other.Dead;
            public override bool Equals(object obj) => obj is OrkSnapshot other && Equals(other);
            public override int GetHashCode() => Hp;
            public override string ToString() => $"hp {Hp}/{MaxHp} dead {Dead}";
        }

        private static List<OrkSnapshot> Snapshot(RpgSkirmishOrkDirector director)
        {
            var result = new List<OrkSnapshot>();
            for (int i = 0; i < director.Rules.Allies.Count; i++)
                result.Add(new OrkSnapshot(director.Ally(i)));
            for (int i = 0; i < director.Rules.Enemies.Count; i++)
                result.Add(new OrkSnapshot(director.Enemy(i)));
            return result;
        }

        private static List<int> PartyHp(Group group)
        {
            var result = new List<int>();
            if (group == null) return result;
            foreach (Combatant member in group.GetGroup())
                result.Add(member == null ? -1 : RpgSkirmishOrkDirector.Hp(member));
            return result;
        }

        private static List<int> PartyExperience(Group group)
        {
            var result = new List<int>();
            if (group == null) return result;
            foreach (Combatant member in group.GetGroup())
                result.Add(member == null ? -1 : member.Status[OrkPartyBridge.ExperienceStatus].GetValue());
            return result;
        }

        private static readonly (float aspect, int width, int height, string size)[] Sizes =
        {
            (16f / 9f, 960, 540, "960x540"),
            (320f / 800f, 320, 800, "320x800"),
            (320f / 568f, 320, 568, "320x568")
        };

        private static readonly (float aspect, int width, int height, string size)[] FightSizes =
        {
            Sizes[0],
            Sizes[1],
            Sizes[2],
            (360f / 600f, 360, 600, "360x600")
        };

        private static void AssertNotSqueezed(Text label, float share, string context)
        {
            if (string.IsNullOrEmpty(label.text)) return;
            TextGenerationSettings settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            var generated = new TextGenerator();
            generated.Populate(label.text, settings);
            float used = label.resizeTextForBestFit && generated.fontSizeUsedForBestFit > 0
                ? generated.fontSizeUsedForBestFit / Mathf.Max(0.0001f, settings.scaleFactor)
                : label.fontSize;
            Assert.That(used, Is.GreaterThanOrEqualTo(label.fontSize * share),
                $"'{label.text}' is not squeezed by best fit ({context})");
        }

        /// <summary>The fight panel at each named size and both languages: m07-pier-battle-&lt;stage&gt;-&lt;lang&gt;-&lt;size&gt;.</summary>
        private static void CaptureFight(RpgSkirmishView view, string stage, Action<string> check = null)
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
                    foreach (var size in FightSizes)
                    {
                        view.LayoutForViewportAspect(size.aspect);
                        view.Refresh();
                        Canvas.ForceUpdateCanvases();
                        check?.Invoke(language);
                        M07PierBattleTests.AssertHudClearsArena(view, $"{stage} {suffix} {size.size}");
                        Assert.That(view.Panel.rect.height * view.Panel.localScale.y,
                            Is.LessThanOrEqualTo(RpgUiTheme.LogicalCanvasSize(size.aspect).y),
                            $"the battle frame must not clip at {size.size}");
                        // The shown swing is what the round is played around: it
                        // reads near its set size on every card, at every size.
                        for (int i = 0; i < view.EnemyCount; i++)
                            AssertNotSqueezed(view.EnemyLineLabel(i), 0.7f, $"intent: {stage} {suffix} {size.size}");
                        if (size.aspect <= 0.60f && !string.IsNullOrWhiteSpace(view.Log.text))
                        {
                            Assert.That(view.Log.fontSize, Is.EqualTo(32),
                                $"M07 portrait log type: {stage} {suffix}");
                            Assert.That(view.Log.preferredHeight,
                                Is.LessThanOrEqualTo(view.Log.rectTransform.rect.height + 0.5f),
                                $"M07 portrait log must remain entirely visible: {stage} {suffix}");
                        }
                        if (size.aspect <= 0.60f)
                        {
                            // Every card name reads at (nearly) its portrait size: none
                            // is squeezed by best fit into a few pixels on a phone.
                            for (int i = 0; i < view.EnemyCount + view.AllyCount; i++)
                            {
                                Text name = i < view.EnemyCount
                                    ? view.EnemyNameLabel(i) : view.AllyNameLabel(i - view.EnemyCount);
                                AssertNotSqueezed(name, 0.75f, $"card name: {stage} {suffix} {size.size}");
                            }
                            float pixelsPerUnit = size.width /
                                RpgUiTheme.LogicalCanvasSize(size.aspect).x * view.Panel.localScale.y;
                            for (int i = 0; i < view.Commands.Count; i++)
                            {
                                var button = (RectTransform)view.Commands[i].transform;
                                Assert.That(button.rect.height * pixelsPerUnit, Is.GreaterThanOrEqualTo(43.99f),
                                    $"M07 portrait command {i}: {stage} {suffix} {size.size}");
                                Assert.That(button.anchoredPosition.y + button.rect.yMin,
                                    Is.GreaterThan(view.Panel.rect.yMin),
                                    $"Command {i} must stay inside the portrait panel.");
                                if (i < 2) continue;
                                var above = (RectTransform)view.Commands[i - 2].transform;
                                Assert.That(button.anchoredPosition.y + button.rect.yMax,
                                    Is.LessThan(above.anchoredPosition.y + above.rect.yMin),
                                    "Target selection's two rows must not overlap.");
                            }
                        }
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                            $"m07-pier-battle-{stage}-{suffix}-{size.size}", size.width, size.height);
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

        /// <summary>The night panel before and after the fight, the same way.</summary>
        private static void CaptureNight(M07ExtractionNightView view, string stage, bool readToChoices,
            Action<string> check = null)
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
                    foreach (var size in Sizes)
                    {
                        view.LayoutForViewportAspect(size.aspect);
                        view.Refresh();
                        if (readToChoices)
                            view.Pager.FinishAll();
                        Canvas.ForceUpdateCanvases();
                        check?.Invoke(language);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                            $"m07-pier-battle-{stage}-{suffix}-{size.size}", size.width, size.height);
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

        private static string Zh(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);
        private static string En(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.English);
        private static string Lang(string language, string zh, string en) =>
            language == RpgUiLocalization.Chinese ? zh : en;

        // ---- 9 (win) and 3 in ORK, with the pre-fight, mid, victory frames ----

        [UnityTest]
        public IEnumerator PierBattleDamageOnlyThroughOrk()
        {
            // Enter Play Mode from the test method itself: a domain reload
            // does not resume an EnterPlayMode yielded from a nested iterator.
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            string language = RpgUiLocalization.Language;
            Group previous = ORK.Game.PlayerHandler.GetGroup(0);
            List<int> experience = PartyExperience(previous);
            M07PierBattleTests.Night night = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                night = new M07PierBattleTests.Night(M06RescuePlan.ForceBreakout, offerPierBattle: true, fakeBattle: false);
                M07ExtractionNightView view = night.View;
                CaptureNight(view, "pre-fight", readToChoices: true, check: lang =>
                {
                    Assert.That(view.Pager.FullText, Does.Contain(Lang(lang, M07PierBattleTests.Line1Zh, M07PierBattleTests.Line1En)));
                    Assert.That(view.ExecutePlanButton.IsActive() && view.PivotFallbackButton.IsActive(), Is.True,
                        "受阻 stays on the pre-fight screen.");
                });

                M07PierBattle battle = null;
                yield return StartFight(night, started => battle = started);
                RpgSkirmishRunner runner = battle.Runner;
                RpgSkirmishOrkDirector director = runner.Director;
                Assert.That(view.Panel.gameObject.activeInHierarchy, Is.False);
                AssertOrkHolds(director, runner.Rules.Initial());
                Assert.That(battle.View.Heading.text, Does.StartWith(Zh("m07.pier_battle.title")));

                yield return RC05MountainSkirmishTests.Fight(runner, M07PierBattleTests.WinningLine, 1, battle.View);
                Assert.That(director.History.Count, Is.EqualTo(1));
                AssertOrkHolds(director, director.State);
                yield return RC05MountainSkirmishTests.WaitFor(() => battle.View.Commands[0].gameObject.activeSelf, 10,
                    "the second round's commands", runner);
                CaptureFight(battle.View, "mid");

                yield return RC05MountainSkirmishTests.Fight(runner, M07PierBattleTests.WinningLine, 6, battle.View);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20,
                    "ORK to end the fight", runner);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Won), "The outcome is ORK's EncounterWon.");
                Assert.That(director.History.Count, Is.EqualTo(4));
                AssertOrkHolds(director, director.State);
                Assert.That(director.DesyncCount, Is.Zero);
                Assert.That(director.FallbackCount, Is.Zero);
                Assert.That(director.State.AllyHp(M07PierBattle.VolunteerB), Is.EqualTo(6), "The gangway side took the cost.");
                Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
                Assert.That(ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(previous), "ORK saves the story's own party.");
                CollectionAssert.AreEqual(experience, PartyExperience(previous), "The fight grants no experience.");
                Assert.That(night.Session.Stage, Is.EqualTo(M07ExtractionStage.RouteExecution),
                    "Nothing is committed before the player reads line 5.");
                Assert.That(night.Writes, Is.Empty);
                CaptureFight(battle.View, "victory", lang =>
                {
                    Assert.That(battle.View.Log.text, Does.Contain(Lang(lang, M07PierBattleTests.Line5Zh, M07PierBattleTests.Line5En)));
                    Assert.That(battle.View.Commands[0].gameObject.activeSelf, Is.True);
                    Assert.That(battle.View.Commands[1].gameObject.activeSelf, Is.False);
                });

                RC05MountainSkirmishTests.SubmitBattleButton(battle.View.Commands[0]); // go on
                Assert.That(battle.IsDisposed, Is.True);
                Assert.That(view.Panel.gameObject.activeInHierarchy, Is.True);
                Assert.That(view.PierTaken, Is.True);
                Assert.That(night.Session.Stage, Is.EqualTo(M07ExtractionStage.OulinLockAndYidaGate));
                Assert.That(night.Session.ExecutedRoute, Is.EqualTo(M07ExecutedRoute.ForceBreakout));
                Assert.That(night.Session.RouteCosts, Is.EqualTo(M07RouteCostFlags.PierRepairAndInjuryCost));
                CaptureNight(view, "after-victory", readToChoices: false, check: lang =>
                    Assert.That(view.Pager.FullText, Does.StartWith(Lang(lang, M07PierBattleTests.Line6Zh, M07PierBattleTests.Line6En))));
                M07PierBattleTests.RunToRollCall(view);
                Assert.That(night.Host.IsCompleted, Is.True);
                yield return null;
                Assert.That(UnityEngine.Object.FindAnyObjectByType<RpgStoryBattleBridge>(), Is.Null);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                night?.Dispose();
            }
        }

        // ---- 4 and 6 in ORK, with the defeat frames ---------------------------

        [UnityTest]
        public IEnumerator LossOffersRegroupAndHandoverOnly()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            string language = RpgUiLocalization.Language;
            Group previous = ORK.Game.PlayerHandler.GetGroup(0);
            M07PierBattleTests.Night night = null;
            M07PierBattleTests.Night baseline = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                night = new M07PierBattleTests.Night(M06RescuePlan.ForceBreakout, offerPierBattle: true, fakeBattle: false);
                M07PierBattle battle = null;
                yield return StartFight(night, started => battle = started);
                RpgSkirmishRunner runner = battle.Runner;
                yield return RC05MountainSkirmishTests.Fight(runner, M07PierBattleTests.PassiveLine, 30, battle.View);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20,
                    "ORK to end the fight", runner);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Lost), "The outcome is ORK's EncounterFailed.");
                Assert.That(ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(previous));
                Assert.That(night.Session.Stage, Is.EqualTo(M07ExtractionStage.RouteExecution), "A loss never picks 受阻.");
                Assert.That(night.Session.ExecutedRoute, Is.Null);
                Assert.That(night.Writes, Is.Empty);
                Assert.That(night.Host.ActivePierBattle, Is.SameAs(battle));
                CaptureFight(battle.View, "defeat", lang =>
                {
                    Assert.That(battle.View.Log.text, Does.Contain(Lang(lang, M07PierBattleTests.Line3Zh, M07PierBattleTests.Line3En)));
                    Assert.That(M07PierBattleTests.Label(battle.View.Commands[0]),
                        Is.EqualTo(Lang(lang, M07PierBattleTests.Line4Zh, M07PierBattleTests.Line4En)));
                    Assert.That(M07PierBattleTests.Label(battle.View.Commands[1]),
                        Is.EqualTo(Lang(lang, M07PierBattleTests.HandoverZh, En("m07.pier_battle.handover"))));
                    Assert.That(battle.View.Commands[0].gameObject.activeSelf, Is.True);
                    Assert.That(battle.View.Commands[1].gameObject.activeSelf, Is.True);
                    Assert.That(battle.View.Commands[2].gameObject.activeSelf, Is.False);
                    Assert.That(battle.View.Commands[3].gameObject.activeSelf, Is.False);
                });

                RC05MountainSkirmishTests.SubmitBattleButton(battle.View.Commands[1]); // the handover
                Assert.That(battle.IsDisposed, Is.True);
                Assert.That(night.Session.ExecutedRoute, Is.EqualTo(M07ExecutedRoute.FallbackOfficialHandover));
                Assert.That(night.Session.RouteCosts, Is.EqualTo(
                    M07RouteCostFlags.PierRepairAndInjuryCost | M07RouteCostFlags.FallbackTransferCost));
                Assert.That(night.Session.BoardedFirstBatchCount, Is.EqualTo(180));
                Assert.That(night.View.PierTaken, Is.False);
                Assert.That(night.View.Pager.FullText, Does.Not.Contain(M07PierBattleTests.Line6Zh));

                baseline = new M07PierBattleTests.Night(M06RescuePlan.ForceBreakout, offerPierBattle: false, fakeBattle: false);
                M07PierBattleTests.Press(baseline.View, baseline.View.PivotFallbackButton);
                Assert.That(night.View.Pager.FullText, Is.EqualTo(baseline.View.Pager.FullText));
                M07PierBattleTests.RunToRollCall(baseline.View);
                M07PierBattleTests.RunToRollCall(night.View);
                CollectionAssert.AreEquivalent(baseline.Values, night.Values,
                    "Handover after a loss saves exactly what 受阻 before the fight saves.");
                yield return null;
                Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                baseline?.Dispose();
                night?.Dispose();
            }
        }

        // ---- 5. Regroup -----------------------------------------------------------

        [UnityTest]
        public IEnumerator RegroupRestoresPreBattleOrkStateWritesNothing()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            M07PierBattleTests.Night night = null;
            try
            {
                night = new M07PierBattleTests.Night(M06RescuePlan.ForceBreakout, offerPierBattle: true, fakeBattle: false);
                M07PierBattle battle = null;
                yield return StartFight(night, started => battle = started);
                RpgSkirmishRunner runner = battle.Runner;
                RpgSkirmishOrkDirector director = runner.Director;
                List<OrkSnapshot> before = Snapshot(director);
                Assert.That(before.TrueForAll(unit => !unit.Dead && unit.Hp > 0), Is.True);

                yield return RC05MountainSkirmishTests.Fight(runner, M07PierBattleTests.PassiveLine, 30, battle.View);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20,
                    "ORK to end the fight", runner);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Lost));
                CollectionAssert.AreNotEqual(before, Snapshot(director), "The loss changed ORK's numbers.");

                RC05MountainSkirmishTests.SubmitBattleButton(battle.View.Commands[0]); // regroup
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase == RpgSkirmishPhase.Fighting, 30,
                    "the regroup", runner);
                yield return RC05MountainSkirmishTests.WaitFor(() => director.ChoosingAlly >= 0, 30,
                    "the first chooser after regrouping", runner);
                Assert.That(runner.Attempts, Is.EqualTo(2));
                Assert.That(director.State, Is.EqualTo(runner.Rules.Initial()));
                Assert.That(director.LastStep, Is.Null);
                CollectionAssert.AreEqual(before, Snapshot(director),
                    "Every combatant's ORK HP, max HP and alive/dead state is back to the opening.");
                Assert.That(night.Writes, Is.Empty, "Regroup costs nothing and writes no fact.");
                Assert.That(night.Session.Stage, Is.EqualTo(M07ExtractionStage.RouteExecution));
                Assert.That(night.View.PierBattleActive, Is.True);
            }
            finally
            {
                night?.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator RegroupAcceptsATapBelowTheOldShortPortraitButton()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            M07PierBattleTests.Night night = null;
            try
            {
                night = new M07PierBattleTests.Night(M06RescuePlan.ForceBreakout, offerPierBattle: true, fakeBattle: false);
                M07PierBattle battle = null;
                yield return StartFight(night, started => battle = started);
                RpgSkirmishRunner runner = battle.Runner;
                List<OrkSnapshot> opening = Snapshot(runner.Director);
                yield return RC05MountainSkirmishTests.Fight(runner, M07PierBattleTests.PassiveLine, 30, battle.View);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase != RpgSkirmishPhase.Fighting, 20,
                    "ORK to end the fight", runner);
                Assert.That(runner.Phase, Is.EqualTo(RpgSkirmishPhase.Lost));

                battle.View.LayoutForViewportAspect(320f / 568f);
                Canvas.ForceUpdateCanvases();
                ClickRegroupInShortPortrait(battle.View.Commands[0]);

                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Phase == RpgSkirmishPhase.Fighting, 30,
                    "the regroup after a short-portrait pointer click", runner);
                yield return RC05MountainSkirmishTests.WaitFor(() => runner.Director.ChoosingAlly >= 0, 30,
                    "the first chooser after regrouping", runner);
                Assert.That(runner.Attempts, Is.EqualTo(2));
                CollectionAssert.AreEqual(opening, Snapshot(runner.Director));
                Assert.That(night.Writes, Is.Empty, "Tapping Regroup must not commit the route.");
            }
            finally
            {
                night?.Dispose();
            }
        }

        private static void ClickRegroupInShortPortrait(Button retry)
        {
            const int width = 320;
            const int height = 568;
            var canvas = retry.GetComponentInParent<Canvas>();
            Assert.That(canvas, Is.Not.Null);
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var eventSystem = EventSystem.current;
            Assert.That(scaler, Is.Not.Null);
            Assert.That(raycaster, Is.Not.Null);
            Assert.That(eventSystem, Is.Not.Null);
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));

            // LayoutForViewportAspect changes the dimensions of the authored view, not
            // the runner's real Screen. Raycast through an actual 320x568 camera target.
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldPlaneDistance = canvas.planeDistance;
            float oldScaleFactor = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            var oldTarget = RenderTexture.active;
            var probe = new GameObject("M07 Regroup short portrait raycast", typeof(Camera));
            var camera = probe.GetComponent<Camera>();
            RenderTexture texture = null;
            try
            {
                texture = RenderTexture.GetTemporary(width, height, 24);
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = texture;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x,
                    height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var rect = (RectTransform)retry.transform;
                var point = new Vector2(rect.rect.center.x, rect.rect.yMin + 12f);
                Assert.That(point.y, Is.LessThan(rect.rect.yMax - 96f),
                    "The simulated tap must fall below the original retry button.");
                Vector2 pixel = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(point));
                Assert.That(pixel.x, Is.InRange(0f, width - 1f));
                Assert.That(pixel.y, Is.InRange(0f, height - 1f));

                var pointer = new PointerEventData(eventSystem)
                {
                    button = PointerEventData.InputButton.Left,
                    position = pixel
                };
                var hits = new List<RaycastResult>();
                raycaster.Raycast(pointer, hits);
                Assert.That(hits, Is.Not.Empty, "No battle-canvas graphic received the portrait pixel.");
                GameObject target = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                Assert.That(target, Is.SameAs(retry.gameObject),
                    "The enlarged lower area must hit Regroup, not Handover or a covering panel.");
                Assert.That(ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerClickHandler), Is.True);
            }
            finally
            {
                RenderTexture.active = oldTarget;
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldPlaneDistance;
                canvas.scaleFactor = oldScaleFactor;
                scaler.enabled = oldScaler;
                camera.targetTexture = null;
                if (texture != null) RenderTexture.ReleaseTemporary(texture);
                Canvas.ForceUpdateCanvases();
                UnityEngine.Object.DestroyImmediate(probe);
            }
        }

        // ---- 8. Quit mid-fight, Continue ----------------------------------------

        [UnityTest]
        public IEnumerator QuitMidBattleContinueResumesPreFight()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            Group previous = ORK.Game.PlayerHandler.GetGroup(0);
            List<int> partyHp = PartyHp(previous);
            M07PierBattleTests.Night night = null;
            try
            {
                night = new M07PierBattleTests.Night(M06RescuePlan.ForceBreakout, offerPierBattle: true, fakeBattle: false);
                ReturnStoryProgress progress = ReturnStoryProgress.Read(M07PierBattleTests.Reader(night.Values));
                Assert.That(progress.HasResumePoint, Is.True);
                M07PierBattle battle = null;
                yield return StartFight(night, started => battle = started);
                RpgSkirmishRunner runner = battle.Runner;
                yield return RC05MountainSkirmishTests.Fight(runner, M07PierBattleTests.WinningLine, 1, battle.View);
                Assert.That(ORK.Control.InBattle, Is.True, "ORK reports the fight, so the story autosave waits.");
                Assert.That(ReturnStoryAutosave.Decide(progress, ReturnStoryProgress.None,
                        ReturnStorySavedFile.Missing(ReturnStoryAutosave.Slot), false, false,
                        inBattle: ORK.Control.InBattle, loading: false, sceneLoading: false),
                    Is.EqualTo(ReturnStoryAutosaveDecision.Defer));

                night.Host.Dispose(); // quit to the title mid-fight
                Assert.That(battle.IsDisposed, Is.True);
                yield return RC05MountainSkirmishTests.WaitFor(() => !ORK.Control.InBattle, 10,
                    "ORK to leave the battle");
                Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
                Assert.That(ORK.Game.PlayerHandler.GetGroup(0), Is.SameAs(previous));
                CollectionAssert.AreEqual(partyHp, PartyHp(previous), "The story party's ORK HP is the pre-battle HP.");
                Assert.That(night.Writes, Is.Empty);
                Assert.That(UnityEngine.Object.FindAnyObjectByType<RpgStoryBattleBridge>(), Is.Null);

                night.Open(offerPierBattle: true); // Continue
                Assert.That(night.Session.Stage, Is.EqualTo(M07ExtractionStage.RouteExecution));
                Assert.That(night.View.OffersPierBattle, Is.True);
                Assert.That(night.Host.ActivePierBattle, Is.Null);
                Assert.That(night.View.Panel.gameObject.activeInHierarchy, Is.True);
            }
            finally
            {
                night?.Dispose();
            }
        }

        // ---- 11. The HUD clears the fighters, the miners and the gangway --------

        [UnityTest]
        public IEnumerator PierBattleHudClearsFightersMinersGangway()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworks();
            string language = RpgUiLocalization.Language;
            M07PierBattleTests.Night night = null;
            try
            {
                night = new M07PierBattleTests.Night(M06RescuePlan.ForceBreakout, offerPierBattle: true, fakeBattle: false);
                M07PierBattle battle = null;
                yield return StartFight(night, started => battle = started);
                RpgSkirmishView view = battle.View;
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    foreach (var size in Sizes)
                    {
                        // Through the night view, as the scene host relays a resize.
                        night.View.LayoutForViewportAspect(size.aspect);
                        view.Refresh();
                        M07PierBattleTests.AssertHudClearsArena(view, $"{lang} {size.size} commands");
                    }
                }
                // Choosing a target shows the most buttons at once.
                RC05MountainSkirmishTests.SubmitBattleButton(view.Commands[0]);
                foreach (var size in Sizes)
                {
                    night.View.LayoutForViewportAspect(size.aspect);
                    view.Refresh();
                    M07PierBattleTests.AssertHudClearsArena(view, $"{size.size} targets");
                }
                for (int i = 0; i < view.ArenaFighters.Count; i++)
                    Assert.That(view.ArenaFighters[i].GetComponent<Image>().sprite, Is.Not.Null,
                        view.ArenaFighters[i].name + " has a (placeholder) sprite");
                Assert.That(view.ArenaGoal.GetComponent<Image>().sprite, Is.Not.Null);
                foreach (RectTransform sheltered in view.ArenaSheltered)
                    Assert.That(sheltered.GetComponent<Image>().sprite, Is.Not.Null, sheltered.name);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                night?.Dispose();
            }
        }
    }
}
