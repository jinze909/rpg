using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GamingIsLove.Makinom;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// ST-01's first encounter in its scripted window (STORY_OUTLINE.md M02
    /// "独立窗口"): the playbill the day after Qi Que's night, the western road
    /// to the White Reed troupe, and on to Lu Jun's camp. The troupe plays one
    /// night; the post-M08 road has no troupe (CampaignMapTests).
    /// </summary>
    public sealed class ST01PlaybillDetourTests
    {
        private const int PortraitWidth = 960;
        private const int PortraitHeight = 2400;

        private GameObject root;

        [SetUp]
        public void SetUp() => root = new GameObject("ST01 playbill tests");

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        private static Func<string, int> Read(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        private sealed class Writes
        {
            public readonly List<string> Keys = new List<string>();
            public readonly Dictionary<string, int> Values;
            public Writes(Dictionary<string, int> values) => Values = values;
            public void Write(string key, int value)
            {
                Keys.Add(key);
                Values[key] = value;
            }
        }

        [Test]
        public void SkippingThePlaybillGoesOnOnceAndWritesNothing()
        {
            var values = new Dictionary<string, int>();
            var writes = new Writes(values);
            int goneOn = 0;
            var detour = ReturnWhiteReedDetour.TryOffer(root.transform, Read(values), writes.Write, () => goneOn++);
            Assert.That(detour, Is.Not.Null, "A fresh save can still meet the troupe.");
            RpgStoryChoiceCardView card = detour.Card;
            Assert.That(card, Is.Not.Null);
            Assert.That(detour.IsActive, Is.True);
            Assert.That(detour.Map, Is.Null, "The road is only built when the player walks west.");
            Assert.That(card.Choice(ReturnWhiteReedDetour.GoChoice).isActiveAndEnabled && card.Choice(ReturnWhiteReedDetour.SkipChoice).isActiveAndEnabled, Is.True);

            card.Choice(ReturnWhiteReedDetour.SkipChoice).onClick.Invoke();
            card.Choice(ReturnWhiteReedDetour.SkipChoice).onClick.Invoke();
            Assert.That(goneOn, Is.EqualTo(1), "Missing the show goes on to Lu Jun exactly once.");
            Assert.That(writes.Keys, Is.Empty, "Missing the show is not a saved fact.");
            Assert.That(detour.IsActive, Is.False);
            Assert.That(card.IsDisposed, Is.True);
        }

        [Test]
        public void PlaybillCopyNamesTheOneNightAndTheCostOfSkipping()
        {
            string language = RpgUiLocalization.Language;
            try
            {
                var values = new Dictionary<string, int>();
                var detour = ReturnWhiteReedDetour.TryOffer(root.transform, Read(values), (k, v) => values[k] = v, () => { });
                RpgStoryChoiceCardView card = detour.Card;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(card.Heading.text, Is.EqualTo("第二天傍晚 · 一张戏单"));
                Assert.That(card.Body.text.Replace("\n", ""), Does.Contain("柳翎主演").And.Contain("只演这一晚"));
                Assert.That(card.Choice(ReturnWhiteReedDetour.SkipChoice).GetComponentInChildren<Text>().text, Does.Contain("错过今晚的戏"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(card.Body.text, Does.Contain("this one night"));
                Assert.That(card.Choice(ReturnWhiteReedDetour.SkipChoice).GetComponentInChildren<Text>().text, Does.Contain("Miss Tonight's Show"));
                detour.Dispose();
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
            }
        }

        [Test]
        public void PlaybillCardKeeps44PxTargetsInShortPortrait()
        {
            const float portraitAspect = 320f / 568f;
            float pixelsPerUnit = 568f / RpgUiTheme.LogicalCanvasSize(portraitAspect).y;
            string previous = RpgUiLocalization.Language;
            var values = new Dictionary<string, int>();
            using (ReturnWhiteReedDetour detour = ReturnWhiteReedDetour.TryOffer(
                root.transform, Read(values), (k, v) => values[k] = v, () => { }))
            {
                Assert.That(detour, Is.Not.Null);
                RpgStoryChoiceCardView card = detour.Card;
                Assert.That(card, Is.Not.Null);
                try
                {
                    foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                    {
                        RpgUiLocalization.SetLanguage(lang);
                        detour.LayoutForViewportAspect(portraitAspect);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(card.Body.preferredHeight,
                            Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f),
                            $"st01-playbill ({lang}) portrait body must fit.");
                        float previousBottom = float.PositiveInfinity;
                        for (int i = 0; i < 2; i++)
                        {
                            Button choice = card.Choice(i);
                            Assert.That(choice.gameObject.activeInHierarchy && choice.IsInteractable(), Is.True,
                                $"st01-playbill ({lang}) choice {i} must be active and interactable.");
                            var rect = (RectTransform)choice.transform;
                            Assert.That(rect.rect.height * pixelsPerUnit, Is.GreaterThanOrEqualTo(44f - 0.01f),
                                $"st01-playbill ({lang}) choice {i} must meet the 44px portrait target floor.");
                            float top = rect.anchoredPosition.y + rect.rect.height * 0.5f;
                            Assert.That(top, Is.LessThan(previousBottom),
                                $"st01-playbill ({lang}) choice targets must not overlap.");
                            previousBottom = rect.anchoredPosition.y - rect.rect.height * 0.5f;
                            Text label = choice.GetComponentInChildren<Text>();
                            Assert.That(label, Is.Not.Null);
                            Assert.That(label.text, Is.Not.Empty);
                            Assert.That(label.preferredHeight,
                                Is.LessThanOrEqualTo(label.rectTransform.rect.height + 0.5f),
                                $"st01-playbill ({lang}) choice {i} label must fit inside its button.");
                        }
                        string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                        RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, $"st01-playbill-{suffix}-320x568", 320, 568);
                    }
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(previous);
                    detour.LayoutForViewportAspect(16f / 9f);
                }
            }
        }

        [Test]
        public void ASettledDepartureShowsNoPlaybill()
        {
            var values = new Dictionary<string, int>();
            Assert.That(ST01RegionalStoryFacts.TryRecordDeparture(ST01DepartureChoice.TalkTogether,
                Read(values), (k, v) => values[k] = v), Is.True);
            Assert.That(ReturnWhiteReedDetour.TryOffer(root.transform, Read(values), (k, v) => values[k] = v,
                () => Assert.Fail("No offer, nothing to finish.")), Is.Null);
            Assert.That(root.GetComponentsInChildren<Canvas>(true), Is.Empty);
        }

        [Test]
        public void ALaterJingwanFactShowsNoPlaybill()
        {
            var values = new Dictionary<string, int> { [ST01RegionalStoryFacts.TheaterChoiceKey] = 1 };
            Assert.That(ReturnWhiteReedDetour.TryOffer(root.transform, Read(values), (k, v) => values[k] = v,
                () => { }), Is.Null);
            Assert.That(root.GetComponentsInChildren<Canvas>(true), Is.Empty);
        }

        [Test]
        public void FinaleFactsShowNoPlaybill()
        {
            var values = new Dictionary<string, int> { [M15FinalRollCallFacts.ConfirmedKey] = 1 };
            Assert.That(ReturnWhiteReedDetour.TryOffer(root.transform, Read(values), (k, v) => values[k] = v,
                () => { }), Is.Null);
            Assert.That(root.GetComponentsInChildren<Canvas>(true), Is.Empty);
        }

        [Test]
        public void ANewOutboundVoyageKeepsTheWhiteReedDeparture()
        {
            var values = new Dictionary<string, int>();
            Assert.That(ST01RegionalStoryFacts.TryRecordDeparture(ST01DepartureChoice.StagedAbduction,
                Read(values), (k, v) => values[k] = v), Is.True);
            var before = new Dictionary<string, int>(values);
            // The reset M03 runs before Lu Jun's camp (ReturnOpeningContinuation.OpenLuJunWhenReady).
            Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts((k, v) => values[k] = v), Is.True);
            Assert.That(values[ST01RegionalStoryFacts.DepartureChoiceKey],
                Is.EqualTo(before[ST01RegionalStoryFacts.DepartureChoiceKey]));
            Assert.That(values[ST01RegionalStoryFacts.DepartureConfirmedKey], Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator WhiteReedBackstageOpensBetweenM02AndM03AndWritesOnlyTheDeparture()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            yield return WalkWestAfterReload();
            yield return new ExitPlayMode();
        }

        private static readonly string[] UntouchedKeys =
        {
            ST01RegionalStoryFacts.TheaterChoiceKey, ST01RegionalStoryFacts.TheaterConfirmedKey,
            ST01RegionalStoryFacts.TicketStatusKey, "rpg.story.map.white-reed.footing",
            RC01ChenYanFacts.ConfirmedKey, RC01ChenYanFacts.PendingOutcomeKey
        };

        private static IEnumerator WalkWestAfterReload()
        {
            var input = new InputTestFixture();
            input.Setup();
            GameObject owner = null;
            string language = RpgUiLocalization.Language;
            try
            {
                InputSystem.AddDevice<Keyboard>();
                EditorSceneManager.LoadSceneInPlayMode("Assets/Game/Scenes/Bootstrap.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                float deadline = Time.realtimeSinceStartup + 8f;
                while ((!Maki.Initialized || Maki.Game?.Variables == null) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(Maki.Initialized && Maki.Game?.Variables != null, Is.True);
                var variables = Maki.Game.Variables;
                variables.Set(M02BridgeEvidenceFacts.EvidenceKey, (int)M02BridgeEvidence.WarReportDraft);
                variables.Set(M02OfficialDockFacts.LivingRegistrationStampedKey, 0);
                variables.Set(M02MissingReturnFacts.ApprovalKey, 0);
                variables.Set(M02QiQueDebtFacts.DebtKnownKey, 1);
                Assert.That(ST01RegionalStoryFacts.TryResetForNewGame((k, v) => variables.Set(k, v)), Is.True);
                foreach (string key in UntouchedKeys)
                    variables.Set(key, 0);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                owner = new GameObject("M02 to White Reed owner");
                var opening = owner.AddComponent<ReturnOpeningContinuation>();
                typeof(ReturnOpeningContinuation).GetField("onFinished", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(opening, new Action(() => { }));
                typeof(ReturnOpeningContinuation).GetMethod("QueueQiQueNight", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(opening, null);
                yield return M03LiveCoastHandoffTests.WalkToQiQuesWarehouseAtNight(opening);
                Button night = owner.GetComponentsInChildren<Button>(true).Single(b => b.gameObject.name == "M02 Qi Que continue");
                for (int i = 0; i < 4; i++)
                    night.onClick.Invoke();

                // The next day at dusk, by the warehouse door.
                ReturnWhiteReedDetour detour = opening.ActiveWhiteReedDetour;
                Assert.That(detour, Is.Not.Null, "The playbill follows Qi Que's night.");
                RpgStoryChoiceCardView card = detour.Card;
                Assert.That(card, Is.Not.Null);
                LinchaoTownWalk town = opening.ActiveSceneBackdrop;
                Assert.That(town, Is.Not.Null, "The town stays behind the playbill.");
                Assert.That(town.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Dusk));
                Assert.That(opening.ActiveCampWalk, Is.Null, "Lu Jun waits until the player chooses.");
                CaptureFrames(town.World, card.Canvas, "st01-playbill-card", card.LayoutForViewportAspect);
                Assert.That(opening.OpenStoryPause(), Is.True, "Esc / B pauses over the playbill.");
                yield return null;
                ContinueFromPause(opening);
                Assert.That(opening.IsStoryPaused, Is.False);

                var events = EventSystem.current;
                Assert.That(events, Is.Not.Null, "Use the EventSystem in the actual story scene.");
                AssertPlaybillNavigation(card, events, true);
                AssertPlaybillNavigation(card, events, false);
                ExecuteEvents.Execute(card.Choice(ReturnWhiteReedDetour.GoChoice).gameObject, new BaseEventData(events),
                    ExecuteEvents.submitHandler);
                Assert.That(opening.ActiveSceneBackdrop, Is.Null, "The road replaces the town.");
                RpgMapPlayModeController map = detour.Map;
                Assert.That(map, Is.Not.Null);
                RpgCampaignRoute route = map.CampaignRoute;
                RpgCampaignMapHud hud = route.Hud;
                Assert.That(route.HasTroupe, Is.True);
                Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.True);
                var stopLabel = hud.InvestigateButton.GetComponentInChildren<Text>(true);

                // Pausing on the road hands the road back on Continue.
                Assert.That(opening.OpenStoryPause(), Is.True, "Esc / B pauses on the road.");
                yield return null;
                ContinueFromPause(opening);
                Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.True);
                Assert.That(detour.Map, Is.SameAs(map), "Pausing does not leave the road.");
                map.ProcessInputFrame(new RpgMapInputFrame { InteractPressed = true }, 0.016f);
                Assert.That(opening.ActiveWhiteReedDetour, Is.SameAs(detour),
                    "A stray Interact off the stage door does not miss the show; only Return leaves.");
                Assert.That(detour.Map, Is.SameAs(map));

                // The south bridge, west past the ferry's side, then up into the alcove.
                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.down }, () => route.Position.y <= 15.6f, 2f);
                var west = new RpgMapInputFrame { Move = Vector2.left };
                WalkUntil(map, west, () => route.Position.x <= 22f, 8f);
                Assert.That(hud.InvestigateButton.gameObject.activeSelf, Is.False);
                WalkUntil(map, new RpgMapInputFrame { Move = Vector2.up }, () => route.AtWhiteReedTroupe, 3f);
                Assert.That(hud.InvestigateButton.isActiveAndEnabled, Is.True);
                Assert.That(stopLabel.text, Does.StartWith("溜进戏班后台"));
                Vector2 door = route.Position;
                hud.LayoutForViewportAspect(16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(hud.Canvas, "campaign-st01-backstage-door-zh", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(hud.Canvas, "campaign-st01-backstage-door-en", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                map.ProcessInputFrame(new RpgMapInputFrame { InteractPressed = true }, 0.016f);
                var regional = detour.Regional;
                var view = regional.ActiveST01WhiteReedHost.ActiveView;
                Assert.That(view, Is.Not.Null);
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                Assert.That(hud.Canvas.gameObject.activeInHierarchy, Is.False);
                Assert.That(view.Body.text, Does.Contain("诸位看官"));
                var storyCanvas = view.Panel.GetComponentInParent<Canvas>();
                hud.LayoutCaseForViewportAspect(view, 16f / 9f);
                hud.WorldCamera.Render();

                ReadThenChoose(view, view.WastebasketButton);
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-st01-drafts-zh", 960, 540);
                ReadThenChoose(view, view.RehearsalBookButton);
                ReadThenChoose(view, view.LedgerButton);
                ReadThenChoose(view, view.AskLiuManButton);
                ReadThenChoose(view, view.AskLiuLingButton);
                Assert.That(view.Session.Phase, Is.EqualTo(ST01WhiteReedPhase.DecideDeparture));
                Assert.That(variables.GetInt(ST01RegionalStoryFacts.DepartureConfirmedKey), Is.Zero,
                    "Looking and listening is not a decision.");
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-st01-departure-zh", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-st01-departure-en", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                ReadThenChoose(view, view.TalkItOutButton);
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-st01-curtain-zh", 960, 540);
                ReadThenChoose(view, view.PassPropButton);
                ReadThenChoose(view, view.WhisperLineButton);
                Assert.That(variables.GetInt(ST01RegionalStoryFacts.DepartureConfirmedKey), Is.Zero,
                    "Nothing is saved before Liu Ling steps in.");
                ReadThenChoose(view, view.SettleRefundButton);
                Assert.That(view.Session.Phase, Is.EqualTo(ST01WhiteReedPhase.Completed));
                Assert.That(ST01RegionalStoryFacts.TryRead(key => variables.GetInt(key), out ST01RegionalOutcome saved), Is.True);
                Assert.That(saved.Departure, Is.EqualTo(ST01DepartureChoice.TalkTogether));
                Assert.That(saved.Theater.HasValue, Is.False);
                view.Pager.FinishAll();
                Assert.That(view.Body.text, Does.Contain("去镜湾的船天亮前开"));
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-st01-farewell-zh", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.Pager.FinishAll();
                RpgFrameCapture.CaptureOverlayCanvasAt(storyCanvas, "campaign-st01-farewell-en", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                ReadThenChoose(view, view.BackToPlainButton);
                yield return null;
                Assert.That(RpgInputAdapter.IsWorldMapContextActive, Is.True);
                Assert.That(route.Position, Is.EqualTo(door));
                Assert.That(hud.InvestigateButton.gameObject.activeSelf, Is.False, "The encounter is settled.");

                // Back to the main line: the walk into Lu Jun's camp.
                hud.ReturnButton.onClick.Invoke();
                Assert.That(opening.ActiveWhiteReedDetour, Is.Null);
                M03LiveCoastHandoffTests.SkipTheLanternWord(opening);
                yield return M03LiveCoastHandoffTests.WalkToLuJunsTable(opening);
                Assert.That(ST01RegionalStoryFacts.TryRead(key => variables.GetInt(key), out saved), Is.True);
                Assert.That(saved.Departure, Is.EqualTo(ST01DepartureChoice.TalkTogether),
                    "M03's new-voyage reset keeps the White Reed departure.");
                foreach (string key in UntouchedKeys)
                    Assert.That(variables.GetInt(key), Is.Zero, key);
            }
            finally
            {
                if (owner != null) Object.Destroy(owner);
                RpgUiLocalization.SetLanguage(language);
                input.TearDown();
            }
        }

        private static void AssertPlaybillNavigation(RpgStoryChoiceCardView card, EventSystem events, bool portrait)
        {
            card.LayoutForViewportAspect(portrait ? 320f / 800f : 16f / 9f);
            var go = card.Choice(ReturnWhiteReedDetour.GoChoice);
            var skip = card.Choice(ReturnWhiteReedDetour.SkipChoice);
            Assert.That(go.navigation.mode, Is.EqualTo(Navigation.Mode.Explicit));
            Assert.That(skip.navigation.mode, Is.EqualTo(Navigation.Mode.Explicit));
            events.SetSelectedGameObject(go.gameObject);
            Move(go, portrait ? MoveDirection.Down : MoveDirection.Right, skip);
            Move(skip, portrait ? MoveDirection.Down : MoveDirection.Right, skip);
            Move(skip, portrait ? MoveDirection.Up : MoveDirection.Left, go);
            Move(go, portrait ? MoveDirection.Right : MoveDirection.Down, go);

            void Move(Button from, MoveDirection direction, Button expected)
            {
                ExecuteEvents.Execute(from.gameObject, new AxisEventData(events) { moveDir = direction },
                    ExecuteEvents.moveHandler);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(expected.gameObject),
                    $"The playbill keeps directional focus inside in {(portrait ? "portrait" : "landscape")}.");
            }
        }

        private static void ContinueFromPause(ReturnOpeningContinuation opening)
        {
            object pause = typeof(ReturnOpeningContinuation)
                .GetField("storyPause", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(opening);
            Assert.That(pause, Is.Not.Null);
            pause.GetType().GetMethod("Continue", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pause, null);
        }

        private static void WalkUntil(RpgMapPlayModeController map, RpgMapInputFrame frame,
            Func<bool> done, float maxSeconds, float dt = 1f / 30f)
        {
            int steps = Mathf.CeilToInt(maxSeconds / dt);
            for (int i = 0; i < steps && !done(); i++)
                map.ProcessInputFrame(frame, dt);
            Assert.That(done(), Is.True,
                $"Walking {frame.Move} for up to {maxSeconds}s stopped at {map.CampaignRoute.Position}.");
        }

        private static void ReadThenChoose(ST01WhiteReedBackstageView view, Button choice)
        {
            view.Pager.FinishAll();
            Assert.That(choice.isActiveAndEnabled && choice.IsInteractable(), Is.True, choice.name);
            choice.onClick.Invoke();
        }

        private static void CaptureFrames(RpgStageWorld world, Canvas canvas, string stage, Action<float> layout)
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "zh" : "en";
                    RpgFrameCapture.CaptureWorldWithCanvas(world, canvas, stage + "-" + suffix + "-16x9", 960, 540,
                        (width, height) => layout((float)width / height));
                    RpgFrameCapture.CaptureWorldWithCanvas(world, canvas, stage + "-" + suffix + "-portrait",
                        PortraitWidth, PortraitHeight, (width, height) => layout((float)width / height));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                layout((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
                Canvas.ForceUpdateCanvases();
            }
        }
    }
}
