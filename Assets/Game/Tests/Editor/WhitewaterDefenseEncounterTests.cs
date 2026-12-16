using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    // S00 Whitewater bridgehead defence (WhitewaterDefenseEncounter): player
    // copy, HUD layout, focus and lifecycle. Moved out of the Echo Well trial
    // fixtures because none of these cases needs the trial scene or its types.
    public sealed class WhitewaterDefenseEncounterTests
    {
        [Test]
        public void EnglishBridgeheadReadoutShowsActualEnemyActionBeforeReturningToPlayerHint() =>
            AssertBridgeheadActionReadout(RpgUiLocalization.English, "Spear 2: Thrust 2", "Spear 1: Advance",
                "They can't reach you yet. Strike first.");

        [Test]
        public void ChineseBridgeheadReadoutShowsActualEnemyActionBeforeReturningToPlayerHint() =>
            AssertBridgeheadActionReadout(RpgUiLocalization.Chinese, "矛兵2：刺 2", "矛兵1：逼近",
                "矛还够不着你，先出手。");

        private static void AssertBridgeheadActionReadout(
            string language, string thrustText, string advanceText, string openingHint)
        {
            const string key = "s00.tutorial.hint.t1";
            var thrust = new S00TutorialEnemyResolution(1, S00TutorialIntent.Thrust, 2, false, false);
            var advance = new S00TutorialEnemyResolution(0, S00TutorialIntent.Advance, 0, false, false);

            var readout = typeof(WhitewaterDefenseEncounter).GetMethod("TurnReadout",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.That(readout, Is.Not.Null);
            string Render(S00TutorialEnemyResolution? action) =>
                (string)readout.Invoke(null, new object[] { key, action, language });

            Assert.That(Render(thrust), Is.EqualTo(thrustText),
                "An acting spearman shows his identity and resolved damage, not the old player instruction.");
            Assert.That(Render(advance), Is.EqualTo(advanceText),
                "Moving into reach must not imply damage or leave the previous actor's label.");
            Assert.That(Render(null), Is.EqualTo(openingHint),
                "With no active exchange the authored player coaching is preserved.");
        }

        [Test]
        public void S00BridgeheadPlayerCopyNeverShowsPrototypeOrEngineNames()
        {
            // A v1.2 character must not suddenly speak about ORK or an S00
            // prototype in the battle title, waiting cue, retry or outcome.
            // Both languages use these actual runtime constants; framework
            // faults remain available in logs but not player-facing dialogue.
            var fields = typeof(WhitewaterDefenseEncounter)
                .GetFields(System.Reflection.BindingFlags.NonPublic |
                           System.Reflection.BindingFlags.Static)
                .Where(field => field.Name.StartsWith("PlayerCopy",
                    StringComparison.Ordinal)).ToArray();
            Assert.That(fields.Length, Is.EqualTo(16),
                "Test all eight authored English/Chinese readout and title pairs.");
            foreach (var field in fields)
            {
                string value = field.GetRawConstantValue() as string;
                Assert.That(value, Is.Not.Null.And.Not.Empty, field.Name);
                Assert.That(Regex.IsMatch(value,
                    @"\b(?:ORK|Makinom|S00)\b|原型|调试", RegexOptions.IgnoreCase),
                    Is.False, field.Name + " exposes engine/prototype copy.");
            }
        }

        [Test]
        public void S00BridgeheadPartyInitializationErrorEndsWaitImmediately()
        {
            // Verify the real coroutine's gate. An initialized or failed ORK
            // bridge is not simulated as a successful battle or quest.
            var gate = typeof(WhitewaterDefenseEncounter).GetMethod(
                "ShouldWaitForPartyInitialization",
                System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic);
            Assert.That(gate, Is.Not.Null);
            bool Wait(bool active, bool ready, string error, float now, float deadline) =>
                (bool)gate.Invoke(null, new object[] { active, ready, error, now, deadline });

            Assert.That(Wait(true, false, null, 5f, 35f), Is.True,
                "An ORK bridge that is still initializing should keep its normal deadline.");
            Assert.That(Wait(true, false, "", 34.9f, 35f), Is.True);
            Assert.That(Wait(true, false, "Missing saved ORK project.", 5f, 35f), Is.False,
                "A definitive framework error must immediately reveal the existing Leave action.");
            Assert.That(Wait(true, true, null, 5f, 35f), Is.False,
                "A ready ORK party may continue to the real encounter.");
            Assert.That(Wait(false, false, null, 5f, 35f), Is.False,
                "Leaving the prologue must cancel the pending wait.");
            Assert.That(Wait(true, false, null, 35f, 35f), Is.False,
                "A genuinely stuck party must still time out normally.");
        }

        [Test]
        public void DisabledS00BridgeheadReleasesTheEncounterWithoutReportingVictory()
        {
            // A deactivated Bootstrap root stops Unity coroutines, but
            // previously kept the S00 active latch set. The next entry
            // could not start again even though no ORK victory occurred.
            var root = new GameObject("S00 interrupted defence");
            try
            {
                var defence = root.AddComponent<WhitewaterDefenseEncounter>();
                var flags = System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic;
                var owner = typeof(WhitewaterDefenseEncounter);
                var active = owner.GetField("active", flags);
                var callback = owner.GetField("onCompleted", flags);
                var onDisable = owner.GetMethod("OnDisable", flags);
                Assert.That(active, Is.Not.Null);
                Assert.That(callback, Is.Not.Null);
                Assert.That(onDisable, Is.Not.Null);

                int completed = 0;
                callback.SetValue(defence, new System.Action<bool>(_ => completed++));
                active.SetValue(defence, true);
                onDisable.Invoke(defence, null);
                Assert.That(defence.IsActive, Is.False,
                    "Disabling a running scene must cancel the orphaned ORK chooser latch.");
                Assert.That(callback.GetValue(defence), Is.Null,
                    "The old completion callback must not survive a scene handoff.");
                Assert.That(completed, Is.Zero,
                    "Interrupting the scene is not a genuine ORK victory or retreat.");

                // Repeated OnDisable from destruction must be safe.
                onDisable.Invoke(defence, null);
                Assert.That(defence.IsActive, Is.False);
                Assert.That(completed, Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void S00BridgeheadHudSwitchesBothLanguagesWithoutChangingOrkState()
        {
            // Test the live Changed event with a real UGUI Text and selectable
            // controls. No fabricated ORK turn, victory or additional input owner.
            string previous = RpgUiLocalization.Language;
            var root = new GameObject("S00 language change test");
            var defence = root.AddComponent<WhitewaterDefenseEncounter>();
            var flags = System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance;
            var owner = typeof(WhitewaterDefenseEncounter);
            Text MakeLabel(Transform parent, string name)
            {
                var obj = new GameObject(name, typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Text));
                obj.transform.SetParent(parent, false);
                return obj.GetComponent<Text>();
            }
            Button MakeButton(Transform parent, string name)
            {
                var obj = new GameObject(name, typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image), typeof(Button));
                obj.transform.SetParent(parent, false);
                MakeLabel(obj.transform, name + " caption");
                return obj.GetComponent<Button>();
            }
            try
            {
                // EditMode NUnit does not run the normal Play Mode OnEnable
                // lifecycle for plain MonoBehaviours. Subscribe through the
                // real callback so the language Changed event is exercised.
                owner.GetMethod("OnEnable", flags).Invoke(defence, null);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var hud = new GameObject("S00 localized HUD", typeof(Canvas))
                    .GetComponent<Canvas>();
                hud.transform.SetParent(root.transform, false);
                Text heading = MakeLabel(hud.transform, "S00 title");
                Text readout = MakeLabel(hud.transform, "S00 ORK status");
                var attack = MakeButton(hud.transform, "attack");
                var retry = MakeButton(hud.transform, "retry");
                owner.GetField("hud", flags).SetValue(defence, hud);
                owner.GetField("heading", flags).SetValue(defence, heading);
                owner.GetField("readout", flags).SetValue(defence, readout);
                owner.GetField("attackButton", flags).SetValue(defence, attack);
                owner.GetField("retryButton", flags).SetValue(defence, retry);
                var setReadout = owner.GetMethod("SetReadout",
                    System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance);
                Assert.That(setReadout, Is.Not.Null);
                setReadout.Invoke(defence, new object[] { "The party is preparing", "队伍正在准备" });

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(heading.text, Is.EqualTo("白水渡桥头"));
                Assert.That(attack.GetComponentInChildren<Text>().text, Is.EqualTo("攻击"));
                Assert.That(retry.GetComponentInChildren<Text>().text, Is.EqualTo("重试"));
                Assert.That(readout.text, Is.EqualTo("队伍正在准备"));
                Assert.That(readout.font.HasCharacter('中'), Is.True,
                    "Live S00 CJK copy must use the pinned real glyph font.");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(heading.text, Is.EqualTo("WHITEWATER BRIDGEHEAD"));
                Assert.That(attack.GetComponentInChildren<Text>().text, Is.EqualTo("Attack"));
                Assert.That(readout.text, Is.EqualTo("The party is preparing"));
                owner.GetField("hud", flags).SetValue(defence, null);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                owner.GetMethod("OnDisable", flags).Invoke(defence, null);
                owner.GetField("hud", flags).SetValue(defence, null);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void S00BridgeheadKeepsLegalActionsAndRetreatInsidePortraitViewport()
        {
            var root = new GameObject("S00 portrait defence HUD layout");
            var defence = root.AddComponent<WhitewaterDefenseEncounter>();
            var flags = System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance;
            var owner = typeof(WhitewaterDefenseEncounter);
            Button MakeButton(string name)
            {
                var obj = new GameObject(name, typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image), typeof(Button));
                obj.transform.SetParent(root.transform, false);
                return obj.GetComponent<Button>();
            }
            Text MakeLabel(string name)
            {
                var obj = new GameObject(name, typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Text));
                obj.transform.SetParent(root.transform, false);
                return obj.GetComponent<Text>();
            }

            try
            {
                var hud = new GameObject("S00 narrow HUD", typeof(RectTransform),
                    typeof(Canvas)).GetComponent<Canvas>();
                hud.transform.SetParent(root.transform, false);
                var attack = MakeButton("Attack");
                var guard = MakeButton("Guard");
                var retry = MakeButton("Retry");
                var advance = MakeButton("Continue");
                var leave = MakeButton("Leave");
                var heading = MakeLabel("Bridgehead title");
                var readout = MakeLabel("ORK status");
                owner.GetField("hud", flags).SetValue(defence, hud);
                owner.GetField("heading", flags).SetValue(defence, heading);
                owner.GetField("readout", flags).SetValue(defence, readout);
                owner.GetField("attackButton", flags).SetValue(defence, attack);
                owner.GetField("guardButton", flags).SetValue(defence, guard);
                owner.GetField("retryButton", flags).SetValue(defence, retry);
                owner.GetField("continueButton", flags).SetValue(defence, advance);
                owner.GetField("retreatButton", flags).SetValue(defence, leave);

                var layout = owner.GetMethod("LayoutForViewportAspect", flags);
                Assert.That(layout, Is.Not.Null);
                layout.Invoke(defence, new object[] { 9f / 16f });
                // The shared screen fit gives a 9:16 window the full 960
                // logical px across (RpgUiTheme.LogicalCanvasSize).
                float portraitHalfWidth = 0.5f * RpgUiTheme.LogicalCanvasSize(9f / 16f).x;
                float portraitHalfHeight = 0.5f * RpgUiTheme.LogicalCanvasSize(9f / 16f).y;
                foreach (Button button in new[] { attack, guard, retry, advance, leave })
                {
                    Vector2 at = ((RectTransform)button.transform).anchoredPosition;
                    Assert.That(Mathf.Abs(at.x) + 74f, Is.LessThan(portraitHalfWidth),
                        button.name + " must remain visible in portrait.");
                    Assert.That(Mathf.Abs(at.y) + 20f, Is.LessThan(portraitHalfHeight),
                        button.name + " must remain visible in portrait.");
                }
                Assert.That(((RectTransform)leave.transform).anchoredPosition.y,
                    Is.LessThan(((RectTransform)attack.transform).anchoredPosition.y - 52f),
                    "Leave must remain separately visible below the live command row.");
                Assert.That(readout.rectTransform.rect.width, Is.LessThan(2f * portraitHalfWidth));
                Assert.That(heading.rectTransform.rect.width, Is.LessThan(2f * portraitHalfWidth));

                layout.Invoke(defence, new object[] { 16f / 9f });
                // Landscape: the commands are one list in the bottom-right
                // corner, Leave last, clear of the middle of the bridge.
                var attackRect = (RectTransform)attack.transform;
                var leaveRect = (RectTransform)leave.transform;
                Assert.That(attackRect.anchoredPosition.x - attackRect.sizeDelta.x * 0.5f,
                    Is.GreaterThan(200f), "Commands sit in the right-hand corner.");
                Assert.That(leaveRect.anchoredPosition.x, Is.EqualTo(attackRect.anchoredPosition.x));
                Assert.That(leaveRect.anchoredPosition.y, Is.LessThan(attackRect.anchoredPosition.y - 52f));
                Assert.That(attackRect.anchoredPosition.y, Is.LessThan(-90f),
                    "Commands stay below the bridge deck.");
                Assert.That(readout.rectTransform.rect.width, Is.LessThan(480f),
                    "The status line is a compact corner plate, not a full-width banner.");
            }
            finally
            {
                // These test controls are independent of a live ORK battle;
                // OnDestroy must not schedule a runtime HUD destruction.
                owner.GetField("hud", flags).SetValue(defence, null);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void S00BridgeheadFocusRecoversGuardWithoutStealingAnIntentionalSelection()
        {
            // Unit-test the same focus decision used each live ORK HUD frame.
            // This does not create a pretend chooser or grant any ORK action.
            var root = new GameObject("S00 temporary focus parent");
            Button MakeButton(string name)
            {
                var obj = new GameObject(name, typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image), typeof(Button));
                obj.transform.SetParent(root.transform, false);
                return obj.GetComponent<Button>();
            }

            try
            {
                var attack = MakeButton("ORK attack");
                var guard = MakeButton("ORK guard");
                var retreat = MakeButton("Player selected Leave");
                var stale = MakeButton("Old disabled chooser");
                var method = typeof(WhitewaterDefenseEncounter).GetMethod(
                    "ChooseAvailableActionFocus",
                    System.Reflection.BindingFlags.Static |
                    System.Reflection.BindingFlags.NonPublic);
                Assert.That(method, Is.Not.Null);
                Button Pick(GameObject selected) =>
                    (Button)method.Invoke(null, new object[] { selected, attack, guard, retreat });

                // Preparing/retrying ORK must never expose a phantom command.
                // A gamepad can still select Leave while the chooser is absent.
                var suspend = typeof(WhitewaterDefenseEncounter).GetMethod(
                    "DisableActionsUntilOrkReady",
                    System.Reflection.BindingFlags.Static |
                    System.Reflection.BindingFlags.NonPublic);
                Assert.That(suspend, Is.Not.Null);
                suspend.Invoke(null, new object[] { attack, guard });
                Assert.That(attack.interactable, Is.False);
                Assert.That(guard.interactable, Is.False);
                Assert.That(Pick(attack.gameObject), Is.SameAs(retreat),
                    "Preparing the bridgehead must not select a nonexistent ORK command.");

                attack.interactable = false;
                guard.interactable = true;
                stale.interactable = false;
                Assert.That(Pick(attack.gameObject), Is.SameAs(guard),
                    "A disabled Attack must not trap a gamepad when Guard is legal.");
                Assert.That(Pick(stale.gameObject), Is.SameAs(guard));
                Assert.That(Pick(guard.gameObject), Is.Null,
                    "Already focused legal Guard must not be reset every frame.");
                Assert.That(Pick(retreat.gameObject), Is.Null,
                    "An intentional focused Leave must never be stolen.");
                attack.interactable = true;
                Assert.That(Pick(stale.gameObject), Is.SameAs(attack),
                    "Prefer the legal ORK Attack after a fresh chooser arrives.");
                attack.interactable = false;
                guard.interactable = false;
                Assert.That(Pick(stale.gameObject), Is.SameAs(retreat),
                    "Between ORK turns, gamepad focus must fall back to a real Leave action.");
                Assert.That(Pick(retreat.gameObject), Is.Null,
                    "An existing valid Leave selection must not be stolen.");
                guard.interactable = true;
                guard.gameObject.SetActive(false);
                Assert.That(Pick(stale.gameObject), Is.SameAs(retreat),
                    "A disabled ORK command may not trap focus when Leave is available.");
                retreat.interactable = false;
                Assert.That(Pick(stale.gameObject), Is.Null,
                    "Never select a disabled Leave or fabricate a legal ORK turn.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void S00BridgeheadHudKeepsTheBridgeOpenOnEveryScreenShape()
        {
            // The duel plays on the crossing: title, cards, command help and
            // commands sit in reserved bands, inside the viewport, never over
            // the middle of the bridge where the hero and the spear line
            // meet. The cards, the help and the command panel also keep off
            // the whole bridge deck, and every label holds its longest copy
            // in both languages without running past its rect.
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("S00 battle HUD layout probe");
            try
            {
                var defence = root.AddComponent<WhitewaterDefenseEncounter>();
                var flags = System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic;
                var build = typeof(WhitewaterDefenseEncounter).GetMethod("BuildHud", flags);
                var layout = typeof(WhitewaterDefenseEncounter).GetMethod("LayoutForViewportAspect", flags);
                var refresh = typeof(WhitewaterDefenseEncounter).GetMethod("RefreshLocalizedPresentation", flags);
                Assert.That(build, Is.Not.Null);
                Assert.That(layout, Is.Not.Null);
                Assert.That(refresh, Is.Not.Null);
                build.Invoke(defence, null);
                var hud = root.GetComponentsInChildren<Canvas>(true)
                    .Single(canvas => canvas.name == "S00 ORK bridgehead defence HUD");
                string[] parts =
                {
                    "S00 bridgehead objective", "S00 bridge defence readout", "S00 tutorial shout",
                    "S00 hero health", "S00 enemy card 0", "S00 enemy card 1", "S00 enemy card 2",
                    "S00 battle command bar", "S00 battle command hint",
                    "S00 ORK attack", "S00 ORK shield", "S00 ORK steady", "S00 ORK retry",
                    "S00 ORK continue", "S00 ORK retreat",
                };
                // Everything except the title plate, which keeps its place
                // over the far railing and is checked against the middle only.
                string[] offDeck =
                {
                    "S00 hero health", "S00 enemy card 0", "S00 enemy card 1", "S00 enemy card 2",
                    "S00 battle command bar", "S00 battle command hint",
                    "S00 ORK attack", "S00 ORK shield", "S00 ORK steady", "S00 ORK retry",
                    "S00 ORK continue", "S00 ORK retreat",
                };
                // 320x800 is the upright phone the captures use.
                float[] aspects = { 16f / 9f, 4f / 3f, 21f / 9f, 32f / 9f, 9f / 16f, 320f / 800f };
                Rect Box(string name)
                {
                    var rect = (RectTransform)hud.transform.Find(name);
                    Assert.That(rect, Is.Not.Null, name);
                    // Portrait screens draw the HUD scaled up about each part's centre.
                    Vector2 size = Vector2.Scale(rect.sizeDelta, rect.localScale);
                    return new Rect(rect.anchoredPosition - size * 0.5f, size);
                }
                foreach (float aspect in aspects)
                {
                    layout.Invoke(defence, new object[] { aspect });
                    float halfWidth = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect).x;
                    float halfHeight = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect).y;
                    var viewport = new Rect(-halfWidth, -halfHeight, 2f * halfWidth, 2f * halfHeight);
                    float clearX = Mathf.Min(160f, 0.4f * halfWidth);
                    var bridge = new Rect(-clearX, -90f, 2f * clearX, 180f);
                    // The deck in the 960x540 capture runs the full width from
                    // its top railing (72 px down, canvas y +198) to its lower
                    // edge (359 px down, canvas y -89). The world camera keeps
                    // a fixed vertical extent and its Pixel Perfect windowbox
                    // can only shrink the picture, so on a taller canvas the
                    // deck grows at most by canvas height / 540 about the centre.
                    float worldScale = Mathf.Max(1f, 2f * halfHeight / 540f);
                    var deck = Rect.MinMaxRect(-halfWidth, -89f * worldScale, halfWidth, 198f * worldScale);
                    foreach (string name in parts)
                    {
                        Rect box = Box(name);
                        Assert.That(box.xMin >= viewport.xMin - 1f && box.xMax <= viewport.xMax + 1f &&
                                    box.yMin >= viewport.yMin - 1f && box.yMax <= viewport.yMax + 1f,
                            Is.True, $"{name} must stay on screen at aspect {aspect:0.00} ({box}).");
                        Assert.That(box.Overlaps(bridge), Is.False,
                            $"{name} must not cover the middle of the bridge at aspect {aspect:0.00} ({box}).");
                    }
                    foreach (string name in offDeck)
                    {
                        Rect box = Box(name);
                        Assert.That(box.Overlaps(deck), Is.False,
                            $"{name} must not cover the bridge deck at aspect {aspect:0.00} ({box}, deck {deck}).");
                    }
                    // The title plate ends above the far railing, which the
                    // 960x540 frame draws 72-80 px down (canvas y 198..190):
                    // three rows, even with Shen Li's shout, never touch it.
                    Rect title = Box("S00 bridgehead objective");
                    if (aspect >= 1f)
                        Assert.That(title.yMin, Is.GreaterThanOrEqualTo(halfHeight - 70f - 0.01f),
                            $"The title plate must end 70 px down at most at aspect {aspect:0.00} ({title}).");
                    // A phone held upright gets a HUD big enough to read.
                    if (aspect < 0.9f)
                        Assert.That(((RectTransform)hud.transform.Find("S00 battle command bar")).localScale.x,
                            Is.GreaterThanOrEqualTo(1.75f), $"Portrait HUD scale at aspect {aspect:0.00}.");
                    // The reserved bands: edge to edge, opaque, off the whole
                    // deck, and every card, plate and command sits on one.
                    Rect topBand = Box("S00 battle top band");
                    Rect bottomBand = Box("S00 battle bottom band");
                    foreach ((string Name, Rect Band) band in new[] { ("top", topBand), ("bottom", bottomBand) })
                    {
                        Assert.That(band.Band.xMin, Is.LessThanOrEqualTo(viewport.xMin + 0.01f),
                            $"The {band.Name} band reaches the left edge at aspect {aspect:0.00}.");
                        Assert.That(band.Band.xMax, Is.GreaterThanOrEqualTo(viewport.xMax - 0.01f),
                            $"The {band.Name} band reaches the right edge at aspect {aspect:0.00}.");
                        Assert.That(band.Band.Overlaps(deck), Is.False,
                            $"The {band.Name} band must not cover the bridge deck at aspect {aspect:0.00} ({band.Band}, deck {deck}).");
                        Assert.That(band.Band.Overlaps(bridge), Is.False);
                    }
                    Assert.That(topBand.yMax, Is.EqualTo(viewport.yMax).Within(0.01f), "The top band starts at the top edge.");
                    Assert.That(bottomBand.yMin, Is.EqualTo(viewport.yMin).Within(0.01f), "The bottom band starts at the bottom edge.");
                    foreach (string band in new[] { "S00 battle top band", "S00 battle bottom band" })
                    {
                        var image = hud.transform.Find(band).GetComponent<Image>();
                        Assert.That(image.color.a, Is.EqualTo(1f), $"{band} is opaque: no world shows through it.");
                        Assert.That(image.raycastTarget, Is.False, $"{band} never takes clicks.");
                        Assert.That(hud.transform.Find(band).GetSiblingIndex(), Is.LessThan(
                            hud.transform.Find("S00 bridgehead objective").GetSiblingIndex()), $"{band} draws under the panels.");
                    }
                    bool Within(Rect inner, Rect outer) => inner.xMin >= outer.xMin - 0.5f && inner.xMax <= outer.xMax + 0.5f &&
                        inner.yMin >= outer.yMin - 0.5f && inner.yMax <= outer.yMax + 0.5f;
                    foreach (string name in parts)
                    {
                        Rect box = Box(name);
                        Assert.That(Within(box, topBand) || Within(box, bottomBand), Is.True,
                            $"{name} must sit on a reserved band at aspect {aspect:0.00} ({box}; top {topBand}, bottom {bottomBand}).");
                    }

                    // The help column lives inside the backed command panel.
                    Rect panel = Box("S00 battle command bar");
                    Rect help = Box("S00 battle command hint");
                    Assert.That(help.xMin >= panel.xMin && help.xMax <= panel.xMax &&
                                help.yMin >= panel.yMin && help.yMax <= panel.yMax, Is.True,
                        $"The command help must sit on the command panel at aspect {aspect:0.00} ({help} in {panel}).");
                    foreach (string command in new[] { "S00 ORK attack", "S00 ORK retreat" })
                        Assert.That(Box(command).Overlaps(help), Is.False,
                            $"The command help must not run under {command} at aspect {aspect:0.00}.");
                    // On landscape the hero card stands beside the command
                    // panel at its full height: no empty patch above it.
                    if (aspect >= 1f)
                    {
                        Rect hero = Box("S00 hero health");
                        Assert.That(hero.xMax, Is.LessThanOrEqualTo(panel.xMin),
                            $"The hero card sits left of the command panel at aspect {aspect:0.00}.");
                        Assert.That(hero.yMin, Is.EqualTo(panel.yMin).Within(0.01f),
                            $"The hero card starts level with the command panel at aspect {aspect:0.00} ({hero}, {panel}).");
                        Assert.That(hero.yMax, Is.EqualTo(panel.yMax).Within(0.01f),
                            $"The hero card is as tall as the command panel at aspect {aspect:0.00} ({hero}, {panel}).");
                    }
                    // The three cards form one row, in order, without overlapping.
                    for (int i = 1; i < 3; i++)
                    {
                        Rect previous = Box("S00 enemy card " + (i - 1));
                        Rect card = Box("S00 enemy card " + i);
                        Assert.That(previous.xMax <= card.xMin && Mathf.Approximately(previous.y, card.y), Is.True,
                            $"Spear cards must sit side by side at aspect {aspect:0.00} ({previous}, {card}).");
                    }
                }

                // The longest copy every label can show, in both languages.
                foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(language);
                    refresh.Invoke(defence, null);
                    System.Func<string, string> get = RpgUiLocalization.Get;
                    string preview = "\n" + string.Format(get("s00.tutorial.help.preview"), 10);
                    var copy = new List<(Text Label, string Copy, bool Wraps)>();
                    for (int i = 0; i < 3; i++)
                    {
                        string card = "S00 enemy card " + i;
                        hud.transform.Find(card).gameObject.SetActive(true);
                        Text name = hud.transform.Find(card + "/" + card + " name").GetComponent<Text>();
                        Text intent = hud.transform.Find(card + "/" + card + " intent").GetComponent<Text>();
                        copy.Add((name, string.Format(get("s00.tutorial.card.enemy"), i + 1) + "  10/10", false));
                        foreach (string line in new[]
                        {
                            get("s00.tutorial.intent.advance"), get("s00.tutorial.intent.brace"),
                            get("s00.tutorial.intent.off_balance"), get("s00.tutorial.intent.down"),
                            string.Format(get("s00.tutorial.intent.thrust"), 10),
                            string.Format(get("s00.tutorial.intent.heavy"), 10),
                            string.Format(get("s00.tutorial.intent.sway"), 10),
                        })
                            copy.Add((intent, line, false));
                    }
                    Text hint = hud.transform.Find("S00 battle command hint").GetComponent<Text>();
                    foreach (string line in new[]
                    {
                        string.Format(get("s00.tutorial.help.attack"), 10) + preview,
                        string.Format(get("s00.tutorial.help.shield"), 10) + preview,
                        get("s00.tutorial.help.steady") + preview,
                        get("battle.s00.hint.leave"), get("s00.tutorial.help.retry"),
                        get("battle.s00.hint.continue"),
                    })
                        copy.Add((hint, WhitewaterDefenseEncounter.BreakAfterCjkClauses(line), true));
                    Text Caption(string button) =>
                        hud.transform.Find(button).GetComponentInChildren<Text>(true);
                    copy.Add((Caption("S00 ORK attack"), string.Format(get("s00.tutorial.command.attack_target"),
                        string.Format(get("s00.tutorial.card.enemy"), 3)), false));
                    copy.Add((Caption("S00 ORK shield"), get("s00.tutorial.command.shield"), false));
                    copy.Add((Caption("S00 ORK steady"), get("s00.tutorial.command.steady"), false));
                    copy.Add((Caption("S00 ORK retry"), get("s00.bridgehead.command.retry"), false));
                    copy.Add((Caption("S00 ORK continue"), get("s00.bridgehead.command.continue"), false));
                    copy.Add((Caption("S00 ORK retreat"), get("s00.bridgehead.command.leave"), false));
                    copy.Add((hud.transform.Find("S00 hero health").GetComponentInChildren<Text>(true),
                        get("s00.bridgehead.card.hero") + "  10/10", false));

                    foreach (float aspect in aspects)
                    {
                        layout.Invoke(defence, new object[] { aspect });
                        foreach (var (label, text, wraps) in copy)
                        {
                            label.text = text;
                            Vector2 size = label.rectTransform.rect.size;
                            string at = $"'{text}' in {label.name} ({language}, aspect {aspect:0.00}, {size})";
                            if (!wraps)
                                Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(size.x + 1f),
                                    "One-line copy must fit its width: " + at);
                            Assert.That(label.preferredHeight, Is.LessThanOrEqualTo(size.y + 1f),
                                "Copy must fit its height: " + at);
                        }
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void S00EnemyDamageCueRisesBesideTheHpBarClearOfNameBarAndPortrait()
        {
            foreach (int damage in new[] { 4, 10, 99 })
                AssertEnemyDamageCueForValue(damage);
        }

        // The rendered ink of a label (glyph quads, card-local), without its
        // outline. TextGenerator verts sit around the rect's pivot in pixels.
        private static Rect InkBounds(Text label, TextGenerator rendered, float pixelsPerUnit)
        {
            float xMin = float.PositiveInfinity, yMin = float.PositiveInfinity;
            float xMax = float.NegativeInfinity, yMax = float.NegativeInfinity;
            IList<UIVertex> verts = rendered.verts;
            for (int quad = 0; quad + 3 < verts.Count; quad += 4)
            {
                float qxMin = float.PositiveInfinity, qxMax = float.NegativeInfinity;
                float qyMin = float.PositiveInfinity, qyMax = float.NegativeInfinity;
                for (int v = quad; v < quad + 4; v++)
                {
                    Vector3 p = verts[v].position / pixelsPerUnit;
                    qxMin = Mathf.Min(qxMin, p.x);
                    qxMax = Mathf.Max(qxMax, p.x);
                    qyMin = Mathf.Min(qyMin, p.y);
                    qyMax = Mathf.Max(qyMax, p.y);
                }
                if (qxMax - qxMin < 0.01f || qyMax - qyMin < 0.01f)
                    continue;
                xMin = Mathf.Min(xMin, qxMin);
                xMax = Mathf.Max(xMax, qxMax);
                yMin = Mathf.Min(yMin, qyMin);
                yMax = Mathf.Max(yMax, qyMax);
            }
            Assert.That(xMax, Is.GreaterThan(xMin), $"'{label.text}' must render some ink.");
            Vector2 at = label.rectTransform.anchoredPosition;
            return Rect.MinMaxRect(at.x + xMin, at.y + yMin, at.x + xMax, at.y + yMax);
        }

        private static Rect LocalBox(RectTransform rect) => new Rect(
            rect.anchoredPosition - Vector2.Scale(rect.rect.size, rect.pivot), rect.rect.size);

        private static void AssertEnemyDamageCueForValue(int damage)
        {
            string originalLanguage = RpgUiLocalization.Language;
            var root = new GameObject("S00 damage cue layout probe");
            try
            {
                var defence = root.AddComponent<WhitewaterDefenseEncounter>();
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var type = typeof(WhitewaterDefenseEncounter);
                var layout = type.GetMethod("LayoutForViewportAspect", flags);
                var position = type.GetMethod("PositionDamagePopup", flags);
                type.GetMethod("BuildHud", flags).Invoke(defence, null);
                var cards = (Array)type.GetField("enemyCards", flags).GetValue(defence);
                var popupList = (System.Collections.IList)type.GetField("popups", flags).GetValue(defence);
                var hud = root.GetComponentsInChildren<Canvas>(true)
                    .Single(canvas => canvas.name == "S00 ORK bridgehead defence HUD");
                Transform enemy = hud.transform.Find("S00 enemy card 1");
                enemy.gameObject.SetActive(true);
                type.GetMethod("ShowHit", flags).Invoke(defence, new object[] { cards.GetValue(1), damage, false, false });
                Text number = hud.GetComponentsInChildren<Text>(true)
                    .Single(label => label.name == "S00 damage popup");
                Assert.That(number.transform.parent, Is.SameAs(enemy), "Feedback must follow the enemy that was hit.");
                Assert.That(number.raycastTarget, Is.False, "Feedback must never intercept target selection.");
                Text name = enemy.Find("S00 enemy card 1 name").GetComponent<Text>();
                Text intent = enemy.Find("S00 enemy card 1 intent").GetComponent<Text>();
                var track = (RectTransform)enemy.Find("S00 enemy card 1 track");
                var portrait = (RectTransform)enemy.Find("S00 enemy card 1 portrait");
                var border = number.GetComponent<Outline>();
                float outline = Mathf.Max(Mathf.Abs(border.effectDistance.x), Mathf.Abs(border.effectDistance.y));
                object popup = popupList[0];
                float born = (float)popup.GetType().GetField("BornAt").GetValue(popup);
                foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(language);
                    type.GetMethod("RefreshLocalizedPresentation", flags).Invoke(defence, null);
                    foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 9f / 16f, 4f / 3f, 21f / 9f, 32f / 9f, 16f / 9f })
                    {
                        layout.Invoke(defence, new object[] { aspect });
                        name.text = string.Format(RpgUiLocalization.Get("s00.tutorial.card.enemy"), 2) + "  10/10";
                        intent.text = RpgUiLocalization.Get("s00.tutorial.intent.brace");
                        Assert.That(name.preferredWidth, Is.LessThanOrEqualTo(name.rectTransform.rect.width + 1f));
                        Assert.That(intent.preferredWidth, Is.LessThanOrEqualTo(intent.rectTransform.rect.width + 1f));
                        Assert.That(number.text, Is.EqualTo("-" + damage));
                        var card = (RectTransform)enemy;
                        Rect cardBox = new Rect(-0.5f * card.rect.size, card.rect.size);
                        Rect nameBox = LocalBox(name.rectTransform);
                        Rect intentBox = LocalBox(intent.rectTransform);
                        Rect barBox = LocalBox(track);
                        Rect portraitBox = LocalBox(portrait);
                        float k = card.localScale.y;
                        float screenTop = RpgUiTheme.LogicalCanvasSize(aspect).y * 0.5f;
                        string at = $"-{damage} ({language}, aspect {aspect:0.00})";
                        float lastY = float.NegativeInfinity;
                        foreach (float elapsed in new[] { 0f, 0.2f, 0.45f, 0.89f })
                        {
                            position.Invoke(defence, new[] { popup, (object)(born + elapsed) });
                            RectTransform rect = number.rectTransform;
                            var settings = number.GetGenerationSettings(rect.rect.size);
                            var rendered = new TextGenerator();
                            Assert.That(rendered.Populate(number.text, settings), Is.True);
                            Assert.That(rendered.characterCountVisible, Is.EqualTo(number.text.Length),
                                "The minus and every digit must remain visible: " + at);
                            Assert.That(rendered.lineCount, Is.EqualTo(1), "Damage must not wrap: " + at);
                            float ppu = settings.scaleFactor > 0f ? settings.scaleFactor : 1f;
                            Rect ink = InkBounds(number, rendered, ppu);
                            Rect box = LocalBox(rect);
                            string when = $"{at} at {elapsed:0.00}s: ink {ink}, rect {box}";
                            // Beside the bar: right of the intent line, the
                            // bar and the portrait; inside the card's right edge.
                            float clearLeft = Mathf.Max(intentBox.xMax, barBox.xMax, portraitBox.xMax);
                            Assert.That(box.xMin, Is.GreaterThanOrEqualTo(clearLeft),
                                $"The cue's rect must start right of the intent and the HP bar: {when}");
                            Assert.That(ink.xMin - outline, Is.GreaterThan(clearLeft),
                                $"The outlined digits must not touch the intent or the HP bar: {when}");
                            Assert.That(ink.xMax + outline, Is.LessThan(cardBox.xMax),
                                $"The outlined digits must stay inside the card: {when}");
                            // Under the name line, above the card's lower edge.
                            Assert.That(box.yMax, Is.LessThanOrEqualTo(nameBox.yMin + 0.01f),
                                $"The cue's rect must stay under the name line: {when}");
                            Assert.That(ink.yMax + outline, Is.LessThan(nameBox.yMin),
                                $"The outlined digits must not reach the name line: {when}");
                            Assert.That(box.yMin, Is.GreaterThanOrEqualTo(cardBox.yMin - 0.01f),
                                $"The cue's rect must stay inside the card: {when}");
                            Assert.That(ink.yMin - outline, Is.GreaterThan(cardBox.yMin),
                                $"The outlined digits must stay above the card's lower edge: {when}");
                            Assert.That(card.anchoredPosition.y + k * (ink.yMax + outline), Is.LessThan(screenTop),
                                "The rising cue must stay inside the viewport: " + when);
                            Assert.That(rect.anchoredPosition.y, Is.GreaterThan(lastY), "The cue should still rise: " + when);
                            lastY = rect.anchoredPosition.y;
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(originalLanguage);
            }
        }

        [Test]
        public void S00BridgeheadHpBarsStayInsideTheirTrackAcrossReflows()
        {
            // A card resized by a new layout (16:9 -> portrait -> 16:9) keeps
            // its HP fill and pale trail at the same fraction, inside its
            // track, before any HP refresh: full, partial and down.
            var root = new GameObject("S00 battle HUD bar reflow probe");
            try
            {
                var defence = root.AddComponent<WhitewaterDefenseEncounter>();
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var staticFlags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
                var type = typeof(WhitewaterDefenseEncounter);
                type.GetMethod("BuildHud", flags).Invoke(defence, null);
                var layout = type.GetMethod("LayoutForViewportAspect", flags);
                var setBar = type.GetMethod("SetBar", staticFlags);
                Assert.That(setBar, Is.Not.Null);
                var hud = root.GetComponentsInChildren<Canvas>(true)
                    .Single(canvas => canvas.name == "S00 ORK bridgehead defence HUD");
                var enemyCards = (System.Array)type.GetField("enemyCards", flags).GetValue(defence);
                object heroCard = type.GetField("heroCard", flags).GetValue(defence);

                layout.Invoke(defence, new object[] { 16f / 9f });
                var cases = new (object card, string name, int hp, int max, bool down, float fraction)[]
                {
                    (enemyCards.GetValue(0), "S00 enemy card 0", 5, 5, false, 1f),
                    (enemyCards.GetValue(1), "S00 enemy card 1", 2, 5, false, 0.4f),
                    (enemyCards.GetValue(2), "S00 enemy card 2", 0, 5, true, 0f),
                    (heroCard, "S00 hero health", 6, 10, false, 0.6f),
                };
                foreach (var c in cases)
                    setBar.Invoke(null, new object[] { c.card, c.hp, c.max, c.down });

                foreach (float aspect in new[] { 0.4f, 9f / 16f, 16f / 9f, 21f / 9f, 0.4f })
                {
                    layout.Invoke(defence, new object[] { aspect });
                    foreach (var c in cases)
                    {
                        var track = (RectTransform)hud.transform.Find(c.name).Find(c.name + " track");
                        var fill = (RectTransform)track.Find(c.name + " fill");
                        var lag = (RectTransform)track.Find(c.name + " lag");
                        string at = $"{c.name} at aspect {aspect:0.00}";
                        float width = track.sizeDelta.x;
                        Assert.That(width, Is.GreaterThan(0f), at);
                        Assert.That(fill.sizeDelta.x, Is.EqualTo(width * c.fraction).Within(0.01f),
                            "The fill keeps its HP fraction: " + at);
                        Assert.That(fill.anchoredPosition.x, Is.EqualTo(0f), at);
                        Assert.That(fill.sizeDelta.x, Is.LessThanOrEqualTo(width + 0.01f), "Fill inside track: " + at);
                        Assert.That(lag.sizeDelta.x, Is.LessThanOrEqualTo(width + 0.01f), "Trail inside track: " + at);
                        Assert.That(lag.sizeDelta.x, Is.GreaterThanOrEqualTo(fill.sizeDelta.x - 0.01f), at);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RetiredS00OrkHudFocusClearsOnlyItsOwnButtons()
        {
            var hud = new GameObject("S00 retiring defense HUD");
            var action = new GameObject("Retired ORK Guard");
            var unrelated = new GameObject("Other active menu button");
            try
            {
                action.transform.SetParent(hud.transform, false);
                var predicate = typeof(WhitewaterDefenseEncounter).GetMethod(
                    "ShouldClearRetiredHudFocus",
                    System.Reflection.BindingFlags.Static |
                    System.Reflection.BindingFlags.NonPublic);
                Assert.That(predicate, Is.Not.Null);
                Assert.That(predicate.Invoke(null, new object[] { action, hud.transform }),
                    Is.EqualTo(true), "A discarded ORK command must release gamepad focus.");
                Assert.That(predicate.Invoke(null, new object[] { unrelated, hud.transform }),
                    Is.EqualTo(false), "Closing defense must not steal another menu's focus.");
                Assert.That(predicate.Invoke(null, new object[] { null, hud.transform }),
                    Is.EqualTo(false));
            }
            finally
            {
                Object.DestroyImmediate(hud);
                Object.DestroyImmediate(unrelated);
            }
        }
    }
}
