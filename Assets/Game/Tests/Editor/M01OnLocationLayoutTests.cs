using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    // After a walk through Linchao the M01 door scenes play on location:
    // the town stays visible behind a transparent scene canvas, the text
    // sits in a dark dialogue box along the bottom and choices sit in a
    // column on the right, never over the player framed above the box.
    public sealed class M01OnLocationLayoutTests
    {
        // Where the held walk frames the player in the authored 960x540 view
        // (camera centre SceneFocusDrop units below the player), with margin.
        private static readonly Bounds PlayerBand =
            new Bounds(new Vector3(0f, 50f, 0f), new Vector3(160f, 180f, 1f));

        private GameObject root;
        private string previousLanguage;
        // LinchaoTownWalk.Begin switches the shared EchoWell action maps
        // (gameplay, then UI on arrival) and may create an EventSystem; the
        // tests put both back so later edit-mode suites see what they left.
        private InputActionAsset echoWellControls;
        private readonly List<InputAction> previouslyEnabledActions = new List<InputAction>();
        private readonly HashSet<EventSystem> previousEventSystems = new HashSet<EventSystem>();

        [SetUp]
        public void SetUp()
        {
            previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            echoWellControls = Resources.Load<InputActionAsset>("Input/RpgControls");
            previouslyEnabledActions.Clear();
            if (echoWellControls != null)
                previouslyEnabledActions.AddRange(echoWellControls.Where(action => action.enabled));
            previousEventSystems.Clear();
            previousEventSystems.UnionWith(
                Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include));
            root = new GameObject("M01 on-location layout root");
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null)
                Object.DestroyImmediate(root);
            foreach (EventSystem system in Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include))
                if (system != null && !previousEventSystems.Contains(system))
                    Object.DestroyImmediate(system.gameObject);
            previousEventSystems.Clear();
            if (echoWellControls != null)
            {
                echoWellControls.Disable();
                foreach (InputAction action in previouslyEnabledActions)
                    action.Enable();
            }
            previouslyEnabledActions.Clear();
            RpgUiLocalization.SetLanguage(previousLanguage);
        }

        [Test]
        public void WestLaneOnLocationShowsTheTownAndKeepsChoicesBesideThePlayer()
        {
            var view = new M01WestLaneView(root.transform, M00RollCallOutcome.Silent, false,
                _ => { }, onLocation: true);
            try
            {
                Assert.That(view.OnLocation, Is.True);
                const string canvasName = "M01 West Lane canvas";
                RectTransform authored = AssertTransparentCanvas(canvasName);
                Bounds box = AssertDialogueBox(authored, "M01 West Lane dialogue box");
                view.Pager.FinishAll();
                AssertDialogueContent(authored, box, view.DialogueText, view.HeadingText,
                    view.StageIcon, view.ProgressButton);

                RectTransform choicePanel = (RectTransform)authored.Find("M01 West Lane choice panel");
                Assert.That(choicePanel, Is.Not.Null);
                Assert.That(choicePanel.gameObject.activeSelf, Is.False,
                    "No empty choice panel before the iron box is opened.");

                view.ProgressButton.onClick.Invoke();
                view.ProgressButton.onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.ChoosingPension));
                Assert.That(view.Pager.HasMorePages, Is.True);
                Assert.That(choicePanel.gameObject.activeSelf, Is.False,
                    "No empty choice panel while unread pages remain.");
                view.Pager.FinishAll();
                Assert.That(choicePanel.gameObject.activeSelf, Is.True);
                AssertChoicesInRightColumn(authored, box, choicePanel,
                    Enumerable.Range(0, 4).Select(view.GetChoiceButton).ToArray());
                AssertDialogueContent(authored, box, view.DialogueText, view.HeadingText,
                    view.StageIcon, null);

                view.GetChoiceButton(3).onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.Concluded));
                Assert.That(choicePanel.gameObject.activeSelf, Is.False);
                AssertInside(authored, box, view.ProgressButton.transform, "continue");
            }
            finally
            {
                view.Dispose();
            }
        }

        [Test]
        public void DockOnLocationShowsTheTownAndKeepsRepliesBesideThePlayer()
        {
            var view = new M01DockBriefingView(root.transform, () => { }, onLocation: true);
            try
            {
                Assert.That(view.OnLocation, Is.True);
                const string canvasName = "M01 dock briefing canvas";
                RectTransform authored = AssertTransparentCanvas(canvasName);
                Bounds box = AssertDialogueBox(authored, "M01 dock dialogue box");
                Text heading = authored.GetComponentsInChildren<Text>(true)
                    .First(label => label.text == "HARBOR · QI QUE'S WAREHOUSE");
                RectTransform choicePanel = (RectTransform)authored.Find("M01 dock choice panel");
                Assert.That(choicePanel, Is.Not.Null);

                // The opening reads against the unobscured warehouse.
                Assert.That(view.Stage, Is.EqualTo(M01DockStage.AwaitingOpeningReply));
                Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.False);
                Assert.That(view.Pager.HasMorePages, Is.True);
                Assert.That(choicePanel.gameObject.activeSelf, Is.False);
                view.Pager.FinishAll();
                Assert.That(choicePanel.gameObject.activeSelf, Is.True);
                AssertDialogueContent(authored, box, view.Dialogue, heading, view.StageIcon, null);
                AssertChoicesInRightColumn(authored, box, choicePanel,
                    Enumerable.Range(0, 3).Select(view.GetChoiceButton).ToArray());

                view.GetChoiceButton(2).onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M01DockStage.OfferingCake));
                Assert.That(choicePanel.gameObject.activeSelf, Is.False);
                view.Pager.FinishAll();
                AssertDialogueContent(authored, box, view.Dialogue, heading, view.StageIcon,
                    view.AdvanceButton);

                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M01DockStage.ReviewingRoutes));
                view.Pager.FinishAll();
                Assert.That(choicePanel.gameObject.activeSelf, Is.True);
                AssertChoicesInRightColumn(authored, box, choicePanel,
                    Enumerable.Range(0, 3).Select(view.GetChoiceButton).ToArray());
                AssertDialogueContent(authored, box, view.Dialogue, heading, view.StageIcon,
                    view.AdvanceButton);
            }
            finally
            {
                view.Dispose();
            }
        }

        [Test]
        public void DefaultLayoutKeepsItsOpaquePaperCard()
        {
            var lane = new M01WestLaneView(root.transform, M00RollCallOutcome.Silent, false, _ => { });
            var dock = new M01DockBriefingView(root.transform, () => { });
            try
            {
                Assert.That(lane.OnLocation, Is.False);
                Assert.That(dock.OnLocation, Is.False);
                foreach (string canvasName in new[] { "M01 West Lane canvas", "M01 dock briefing canvas" })
                {
                    Transform canvas = root.transform.Find(canvasName);
                    Assert.That(canvas.Find(canvasName + " backdrop").GetComponent<Image>().color.a,
                        Is.GreaterThan(0.9f), canvasName);
                    Transform authored = canvas.Find(canvasName + " panel");
                    Assert.That(authored.Find(canvasName + " paper").GetComponent<Image>().color.a,
                        Is.GreaterThan(0.9f), canvasName);
                }
                Assert.That(root.GetComponentsInChildren<Transform>(true)
                    .Any(t => t.name.EndsWith(" dialogue box")), Is.False);
            }
            finally
            {
                lane.Dispose();
                dock.Dispose();
            }
        }

        [Test]
        public void HeldTownWalkKeepsTheTownForTheDoorSceneUntilReleased()
        {
            const string walkName = "M01 hold probe walk";
            LinchaoTownWalk walk = null;
            LinchaoSquareWorld world = null;
            int arrivals = 0;
            try
            {
                walk = LinchaoTownWalk.Begin(root.transform, walkName,
                    "han_qiao_house_door", "jiang_house_door", "Walk to the door.", "走到门口。",
                    () => arrivals++, holdWorldOnArrival: true);
                Assert.That(walk, Is.Not.Null, "The Linchao town must build for the walk.");
                world = walk.World;
                Assert.That(world, Is.Not.Null);
                Assert.That(world.HostsScene, Is.False, "A walk in progress keeps its own framing.");

                walk.PlaceAtTarget();
                Assert.That(walk.CanArrive, Is.True);
                Assert.That(walk.TryArrive(), Is.True);
                Assert.That(arrivals, Is.EqualTo(1));
                Assert.That(walk == null, Is.False, "A held walk stays alive behind the door scene.");
                Assert.That(walk.IsHolding, Is.True);
                Assert.That(walk.enabled, Is.False, "A held walk no longer reads movement input.");
                Assert.That(world.IsDisposed, Is.False);
                Assert.That(world.HostsScene, Is.True);

                Image objective = root.GetComponentsInChildren<Image>(true)
                    .Single(image => image.gameObject.name == walkName + " objective");
                Assert.That(objective.gameObject.activeSelf, Is.False,
                    "The walk objective gives way to the scene's dialogue box.");
                Image player = root.GetComponentsInChildren<Image>(true)
                    .Single(image => image.gameObject.name == "M00 player");
                Assert.That(player.gameObject.activeInHierarchy, Is.True,
                    "The player keeps standing at the door in the town.");

                SpriteRenderer playerSprite = world.WorldRoot.GetComponentsInChildren<SpriteRenderer>(true)
                    .Single(renderer => renderer.gameObject.name == "M00 world M00 player");
                Assert.That(playerSprite.gameObject.activeSelf, Is.True);
                Assert.That(playerSprite.transform.localPosition.y - world.CameraFocus.localPosition.y,
                    Is.EqualTo(LinchaoTownWalk.SceneFocusDrop).Within(0.001f),
                    "The camera frames the player above the dialogue box.");

                Assert.That(walk.TryArrive(), Is.False, "Knocking happens once.");
                Assert.That(arrivals, Is.EqualTo(1));

                walk.Release();
                Assert.That(world.IsDisposed, Is.True);
                Assert.That(world.HostsScene, Is.False);
                Assert.That(walk == null, Is.True, "Releasing removes the walk.");
                Assert.DoesNotThrow(() => walk.Release(), "Release is idempotent.");
            }
            finally
            {
                if (walk != null)
                    walk.Release();
                if (world != null)
                    world.Dispose();
            }
        }

        [Test]
        public void WestLaneKeepsTheCurrentDialogueWhenItsHeldTownUnloads()
        {
            var continuation = root.AddComponent<ReturnOpeningContinuation>();
            const System.Reflection.BindingFlags nonPublicInstance =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            M01WestLaneView view = null;
            try
            {
                System.Action<LinchaoTownWalk> showWestLane = backdrop =>
                {
                    Assert.That(backdrop, Is.Not.Null, "Open over the actual arrived town.");
                    view = new M01WestLaneView(root.transform, M00RollCallOutcome.Silent, false,
                        _ => Assert.Fail("A presentation loss must not choose a pension outcome."), onLocation: true);
                    typeof(ReturnOpeningContinuation).GetField("westLane", nonPublicInstance)
                        .SetValue(continuation, view);
                };

                typeof(ReturnOpeningContinuation).GetMethod("WalkThroughTown", nonPublicInstance)
                    .Invoke(continuation, new object[] { "M01 West Lane recovery walk",
                        "han_qiao_house_door", "jiang_house_door", "Walk to the door.", "走到门口。",
                        showWestLane, "Knock", "敲门", LinchaoTimeOfDay.Day });
                LinchaoTownWalk walk = continuation.ActiveTownWalk;
                Assert.That(walk, Is.Not.Null);
                walk.PlaceAtTarget();
                Assert.That(walk.TryArrive(), Is.True);
                Assert.That(continuation.ActiveSceneBackdrop, Is.SameAs(walk));
                Assert.That(view, Is.Not.Null);

                const string canvasName = "M01 West Lane canvas";
                var canvas = root.transform.Find(canvasName).GetComponent<Canvas>();
                var backdrop = canvas.transform.Find(canvasName + " backdrop").GetComponent<Image>();
                Assert.That(backdrop.color.a, Is.Zero);
                view.ProgressButton.onClick.Invoke();
                view.ProgressButton.onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.ChoosingPension));
                view.Pager.FinishAll();
                Button pendingChoice = view.GetChoiceButton(3);
                Assert.That(pendingChoice.gameObject.activeInHierarchy && pendingChoice.IsInteractable(), Is.True);
                int page = view.Pager.PageIndex;
                string copy = view.DialogueText.text;
                var stage = view.Stage;
                bool progress = view.ProgressButton.IsInteractable();
                walk.World.Dispose();
                Assert.That(walk != null, Is.True);
                typeof(ReturnOpeningContinuation).GetMethod("RecoverLostHarborWalk", nonPublicInstance)
                    .Invoke(continuation, null);

                Assert.That(walk == null, Is.True, "The abandoned town controller is released.");
                Assert.That(continuation.ActiveSceneBackdrop, Is.Null);
                Assert.That(backdrop.color, Is.EqualTo(RpgUiTheme.DefaultBackdropColor));
                Assert.That(backdrop.raycastTarget, Is.False);
                Assert.That(view.Pager.PageIndex, Is.EqualTo(page));
                Assert.That(view.DialogueText.text, Is.EqualTo(copy));
                Assert.That(view.Stage, Is.EqualTo(stage));
                Assert.That(view.ProgressButton.IsInteractable(), Is.EqualTo(progress));
                Assert.That(view.Decision, Is.Null);
                Assert.That(pendingChoice.gameObject.activeInHierarchy && pendingChoice.IsInteractable(), Is.True);
                RpgFrameCapture.CaptureStoryCanvas(canvas, "m01-west-lane-after-town-loss");
                pendingChoice.onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M01WestLaneStage.Concluded));
                Assert.That(view.Decision, Is.EqualTo(M01PensionChoice.LeaveWithoutDecision));
            }
            finally
            {
                view?.Dispose();
            }
        }

        [Test]
        public void DockKeepsTheInspectedRouteWhenItsHeldTownUnloads()
        {
            var continuation = root.AddComponent<ReturnOpeningContinuation>();
            const System.Reflection.BindingFlags privateInstance =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            M01DockBriefingView view = null;
            try
            {
                System.Action<LinchaoTownWalk> openDock = backdrop =>
                {
                    Assert.That(backdrop, Is.Not.Null);
                    view = new M01DockBriefingView(root.transform,
                        () => Assert.Fail("Backdrop loss must not advance to the harbor."), onLocation: true);
                    typeof(ReturnOpeningContinuation).GetField("dock", privateInstance).SetValue(continuation, view);
                };
                typeof(ReturnOpeningContinuation).GetMethod("WalkThroughTown", privateInstance)
                    .Invoke(continuation, new object[] { "M01 dock recovery walk",
                        "jiang_house_door", "warehouse_door", "Walk to the warehouse.", "走到货栈。",
                        openDock, "Enter", "进入", LinchaoTimeOfDay.Day });
                LinchaoTownWalk walk = continuation.ActiveTownWalk;
                Assert.That(walk, Is.Not.Null);
                walk.PlaceAtTarget();
                Assert.That(walk.TryArrive(), Is.True);
                Assert.That(continuation.ActiveSceneBackdrop, Is.SameAs(walk));

                view.GetChoiceButton(2).onClick.Invoke();
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Stage, Is.EqualTo(M01DockStage.ReviewingRoutes));
                view.GetChoiceButton(1).onClick.Invoke();
                M01VoyageLead? lead = view.InspectedLead;
                Assert.That(lead.HasValue, Is.True);
                string copy = view.Dialogue.text;
                int page = view.Pager.PageIndex;

                const string canvasName = "M01 dock briefing canvas";
                var canvas = root.transform.Find(canvasName).GetComponent<Canvas>();
                var backdrop = canvas.transform.Find(canvasName + " backdrop").GetComponent<Image>();
                Assert.That(backdrop.color.a, Is.Zero);
                walk.World.Dispose();
                typeof(ReturnOpeningContinuation).GetMethod("RecoverLostHarborWalk", privateInstance)
                    .Invoke(continuation, null);
                Assert.That(walk == null, Is.True);
                Assert.That(continuation.ActiveSceneBackdrop, Is.Null);
                Assert.That(backdrop.color, Is.EqualTo(RpgUiTheme.DefaultBackdropColor));
                Assert.That(backdrop.raycastTarget, Is.False);
                Assert.That(view.Stage, Is.EqualTo(M01DockStage.ReviewingRoutes));
                Assert.That(view.InspectedLead, Is.EqualTo(lead));
                Assert.That(view.Dialogue.text, Is.EqualTo(copy));
                Assert.That(view.Pager.PageIndex, Is.EqualTo(page));
                RpgFrameCapture.CaptureStoryCanvas(canvas, "m01-dock-route-after-town-loss");
                view.GetChoiceButton(0).onClick.Invoke();
                Assert.That(view.InspectedLead, Is.Not.EqualTo(lead));
            }
            finally
            {
                view?.Dispose();
            }
        }

        // ------------------------------------------------------------ helpers

        private RectTransform AssertTransparentCanvas(string canvasName)
        {
            Transform canvas = root.transform.Find(canvasName);
            Assert.That(canvas, Is.Not.Null, canvasName);
            AssertTransparent(canvas.Find(canvasName + " backdrop"), canvasName + " backdrop");
            var authored = canvas.Find(canvasName + " panel") as RectTransform;
            Assert.That(authored, Is.Not.Null);
            AssertTransparent(authored.Find(canvasName + " paper"), canvasName + " paper");
            return authored;
        }

        private static void AssertTransparent(Transform panel, string name)
        {
            Assert.That(panel, Is.Not.Null, name);
            Image image = panel.GetComponent<Image>();
            Assert.That(image.color.a, Is.EqualTo(0f), name + " must let the town show through.");
            Assert.That(image.raycastTarget, Is.False, name);
        }

        private static Bounds AssertDialogueBox(RectTransform authored, string boxName)
        {
            Transform box = authored.Find(boxName);
            Assert.That(box, Is.Not.Null, boxName);
            Assert.That(box.gameObject.activeSelf, Is.True);
            Image fill = box.Find(boxName + " fill").GetComponent<Image>();
            Assert.That(fill.color.grayscale, Is.LessThan(0.15f), "The dialogue box is dark.");
            Assert.That(fill.color.a, Is.GreaterThan(0.8f));
            Bounds bounds = Relative(authored, box);
            Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(-270f), "The box stays on screen.");
            Assert.That(bounds.max.y, Is.LessThanOrEqualTo(-60f), "The box stays in the bottom band.");
            Assert.That(bounds.size.x, Is.GreaterThan(800f));
            Assert.That(bounds.Intersects(PlayerBand), Is.False, "The box must not cover the player.");
            return bounds;
        }

        private static void AssertDialogueContent(RectTransform authored, Bounds box, Text dialogue,
            Text heading, Image icon, Button advance)
        {
            Assert.That(dialogue.text, Is.Not.Empty);
            Assert.That(dialogue.color.grayscale, Is.GreaterThan(0.7f), "Dialogue text is light on the dark box.");
            AssertInside(authored, box, dialogue.transform, "dialogue");
            Assert.That(heading.color.grayscale, Is.GreaterThan(0.6f), "The nameplate text is light.");
            Assert.That(Relative(authored, heading.transform).Intersects(PlayerBand), Is.False);
            if (icon != null && icon.gameObject.activeSelf)
                AssertInside(authored, box, icon.transform, "portrait");
            // The dark portrait frame shows only with a portrait in it, never
            // as an empty box when the stage has no sprite.
            Transform frame = authored.GetComponentsInChildren<Transform>(true)
                .SingleOrDefault(t => t.name.EndsWith(" portrait frame"));
            Assert.That(frame, Is.Not.Null, "The on-location view has a portrait frame.");
            Assert.That(frame.gameObject.activeSelf,
                Is.EqualTo(icon != null && icon.gameObject.activeSelf),
                "The portrait frame is shown exactly when the portrait is.");
            if (advance != null)
            {
                Assert.That(advance.gameObject.activeSelf, Is.True);
                AssertInside(authored, box, advance.transform, "continue");
            }
        }

        private static void AssertChoicesInRightColumn(RectTransform authored, Bounds box,
            RectTransform panel, Button[] choices)
        {
            Bounds panelBounds = Relative(authored, panel);
            Assert.That(panelBounds.min.x, Is.GreaterThan(PlayerBand.max.x),
                "The choice column sits right of the player.");
            Assert.That(panelBounds.max.x, Is.LessThanOrEqualTo(480f));
            Assert.That(panelBounds.min.y, Is.GreaterThanOrEqualTo(box.max.y),
                "The choice column sits above the dialogue box.");
            Assert.That(panelBounds.max.y, Is.LessThanOrEqualTo(270f));
            foreach (Button choice in choices)
            {
                Assert.That(choice.gameObject.activeSelf, Is.True, choice.name);
                Bounds bounds = Relative(authored, choice.transform);
                Assert.That(bounds.Intersects(PlayerBand), Is.False, choice.name + " covers the player.");
                Assert.That(Encloses(panelBounds, bounds), Is.True, choice.name + " stays in its column.");
                Text label = choice.GetComponentInChildren<Text>(true);
                Assert.That(label.text, Is.Not.Empty, choice.name);
                Assert.That(label.resizeTextForBestFit, Is.True, choice.name + " must shrink to fit.");
            }
        }

        private static void AssertInside(RectTransform authored, Bounds box, Transform item, string name)
        {
            Assert.That(Encloses(box, Relative(authored, item)), Is.True,
                name + " stays inside the dialogue box.");
        }

        private static bool Encloses(Bounds outer, Bounds inner) =>
            inner.min.x >= outer.min.x - 0.01f && inner.max.x <= outer.max.x + 0.01f &&
            inner.min.y >= outer.min.y - 0.01f && inner.max.y <= outer.max.y + 0.01f;

        private static Bounds Relative(RectTransform authored, Transform item) =>
            RectTransformUtility.CalculateRelativeRectTransformBounds(authored, item);
    }
}
