using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GamingIsLove.Makinom;
using GamingIsLove.ORKFramework;
using GamingIsLove.ORKFramework.Components;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using Unity.Cinemachine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.Tilemaps;
using UnityEngine.Audio;
using UnityEngine.TestTools;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Exercises the live EchoWell scene's ORK party setup, then starts one
    /// real Turn Based battle with its three rescuers and the borrowed-voice beast.
    /// </summary>
    public sealed class EchoWellOrkBattleTests
    {
        [Test]
        public void TranslatedEchoWellCameraSnapsWorldPixelsWithoutCroppingRoomEdges()
        {
            // A translated trial origin is not guaranteed to lie on a 16-PPU
            // grid. The physical camera target must, while both exits remain
            // inside the same authored lens/pan bounds.
            var method = typeof(RpgCameraRig).GetMethod("PixelSafeWorldPan",
                System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            foreach (float origin in new[] { -2.19f, -0.03125f, 0f, 0.18f, 3.117f })
            {
                foreach (float limit in new[] { 0.125f, 0.28f, 0.85f })
                {
                    foreach (float delta in new[] { -9f, -0.19f, -0.015f,
                        0f, 0.015f, 0.19f, 9f })
                    {
                        float worldPan = (float)method.Invoke(null,
                            new object[] { origin, delta, limit });
                        Assert.That(worldPan * RpgCameraRig.PixelsPerUnit,
                            Is.EqualTo(Mathf.Round(worldPan *
                                RpgCameraRig.PixelsPerUnit)).Within(0.0001f),
                            "A translated room must not leave its final camera target on a subpixel.");
                        Assert.That(Mathf.Abs(worldPan - origin),
                            Is.LessThanOrEqualTo(limit + 0.0001f),
                            "Snapping world pixels must not hide a visible exit.");
                    }
                }
            }

            // At the original grid-aligned room origin the historic camera
            // framing stays identical, including its conservative edge clamp.
            foreach (float delta in new[] { -2f, -0.18f, 0f, 0.18f, 2f })
            {
                const float limit = 0.28f;
                int safePixels = Mathf.FloorToInt(limit *
                    RpgCameraRig.PixelsPerUnit);
                float historic = (float)Mathf.Clamp(Mathf.RoundToInt(delta *
                    RpgCameraRig.PixelsPerUnit), -safePixels, safePixels) /
                    RpgCameraRig.PixelsPerUnit;
                float actual = (float)method.Invoke(null,
                    new object[] { 0f, delta, limit });
                Assert.That(actual, Is.EqualTo(historic),
                    "Untranslated camera behavior and lens framing must not change.");
            }

            // If no whole pixel is physically inside the allowed pan range,
            // preserving the room is more important than forcing a crop.
            float noRoomToPan = (float)method.Invoke(null,
                new object[] { 0.013f, 0.02f, 0.003f });
            Assert.That(noRoomToPan, Is.EqualTo(0.013f));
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
                float[] aspects = { 16f / 9f, 4f / 3f, 21f / 9f, 32f / 9f, 9f / 16f };
                Rect Box(string name)
                {
                    var rect = (RectTransform)hud.transform.Find(name);
                    Assert.That(rect, Is.Not.Null, name);
                    return new Rect(rect.anchoredPosition - rect.sizeDelta * 0.5f, rect.sizeDelta);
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
                    // The help column lives inside the backed command panel.
                    Rect panel = Box("S00 battle command bar");
                    Rect help = Box("S00 battle command hint");
                    Assert.That(help.xMin >= panel.xMin && help.xMax <= panel.xMax &&
                                help.yMin >= panel.yMin && help.yMax <= panel.yMax, Is.True,
                        $"The command help must sit on the command panel at aspect {aspect:0.00} ({help} in {panel}).");
                    foreach (string command in new[] { "S00 ORK attack", "S00 ORK retreat" })
                        Assert.That(Box(command).Overlaps(help), Is.False,
                            $"The command help must not run under {command} at aspect {aspect:0.00}.");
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

        private static Color[] ReadAuthoredSpritePixels(Sprite sprite)
        {
            string path = AssetDatabase.GetAssetPath(sprite);
            Assert.That(path, Does.StartWith("Assets/Game/Art/"));
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(ImageConversion.LoadImage(source, System.IO.File.ReadAllBytes(path)), Is.True);
                Rect slice = sprite.rect;
                return source.GetPixels((int)slice.x, (int)slice.y, (int)slice.width, (int)slice.height);
            }
            finally
            {
                Object.DestroyImmediate(source);
            }
        }

        [Test]
        public void BattleReadoutRemainsEligibleForPartialOrExtendedOrkRosters()
        {
            Assert.That(OrkPartyBridge.HasReadoutRoster(0), Is.False);
            Assert.That(OrkPartyBridge.HasReadoutRoster(1), Is.True);
            Assert.That(OrkPartyBridge.HasReadoutRoster(2), Is.True);
            Assert.That(OrkPartyBridge.HasReadoutRoster(3), Is.True);
            Assert.That(OrkPartyBridge.HasReadoutRoster(4), Is.True);
        }

        [Test]
        public void OrkControllerGuardCachesKnownMotorsBetweenFullSceneScans()
        {
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic;
            var bridge = typeof(OrkPartyBridge);
            Assert.That(bridge.GetField("known3DControllers", flags), Is.Not.Null);
            Assert.That(bridge.GetField("registrationWatch", flags), Is.Not.Null);
            Assert.That(bridge.GetMethod("WatchLateControllerRegistrations", flags),
                Is.Not.Null, "New ORK controllers must be observed during registration.");
            Assert.That(bridge.GetField("ControllerRegistrationChecks", flags), Is.Not.Null);
            Assert.That(bridge.GetMethod("DisableConflicting3DPlayerControllers", flags),
                Is.Not.Null);
        }

        [Test, Order(8)]
        public void BattleStepRespectsArenaBoundsAfterMovingAndRotatingTrial()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("moved rotated ORK battle arena");
            var actor = new GameObject("translated rescuer");
            try
            {
                root.transform.position = new Vector3(20f, -13f, 0f);
                root.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                var movement = root.AddComponent<PartyMovement2D>();
                actor.AddComponent<CircleCollider2D>().radius = 0.3f;
                var actors = new List<GameObject> { actor };
                // At 90 degrees world-up is the arena's local-east.
                actor.transform.position = root.transform.TransformPoint(
                    new Vector3(5.75f, 0f, 0f));
                Physics2D.SyncTransforms();
                Assert.That(movement.TryStepDestination(actor, Vector2.up,
                    actors, null, 0.5f, out Vector2 permitted), Is.True,
                    "A valid step may not be rejected by the old world-origin bounds.");
                Vector2 expected = root.transform.TransformPoint(new Vector3(6.25f, 0f, 0f));
                Assert.That(Vector2.Distance(permitted, expected),
                    Is.LessThan(0.0001f));

                actor.transform.position = root.transform.TransformPoint(
                    new Vector3(6.20f, 0f, 0f));
                Physics2D.SyncTransforms();
                Assert.That(movement.TryStepDestination(actor, Vector2.up,
                    actors, null, 0.5f, out _), Is.False,
                    "An ORK movement footprint must still remain inside the relocated arena.");
            }
            finally
            {
                Object.DestroyImmediate(actor);
                Object.DestroyImmediate(root);
            }
        }

        // A trigger-only ORK actor still occupies the wide physical space of
        // its box. A successful step preview must never pass through it even
        // though Physics2D.CircleCast intentionally ignores triggers.
        [Test, Order(9)]
        public void TriggerOnlyBoxActorBlocksTheFullBattleStepFootprint()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Isolated battle-step geometry");
            var actor = new GameObject("Active rescuer");
            var blocker = new GameObject("Trigger-only large actor");
            try
            {
                var movement = root.AddComponent<PartyMovement2D>();
                actor.AddComponent<CircleCollider2D>().radius = 0.3f;
                blocker.transform.position = new Vector3(1f, 0.7f, 0f);
                var trigger = blocker.AddComponent<BoxCollider2D>();
                trigger.size = new Vector2(1.2f, 1.2f);
                trigger.isTrigger = true;
                var actors = new List<GameObject> { actor, blocker };
                Physics2D.SyncTransforms();
                Assert.That(movement.TryStepDestination(actor, Vector2.right,
                    actors, null, 1f, out _), Is.False,
                    "The trigger box reaches into the rescuer's real movement lane.");

                blocker.transform.position = new Vector3(1f, 2f, 0f);
                Physics2D.SyncTransforms();
                Assert.That(movement.TryStepDestination(actor, Vector2.right,
                    actors, null, 1f, out Vector2 destination), Is.True,
                    "A distant box cannot reserve an unrelated movement lane.");
                Assert.That(destination, Is.EqualTo(Vector2.right));
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(actor);
                Object.DestroyImmediate(blocker);
            }
        }

        // Run the full combat path before the separate retreat test. Returning
        // through Bootstrap can leave a pending async scene transition while
        // the next test's fresh Play Mode domain is being initialized.
        [UnityTest, Order(10)]
        public IEnumerator ThreePlayerCombatantsEnterOneOrkTurnBasedBattle()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworkInitialization();

            // The real attack integration is long-lived and must not be
            // instantiated as one UnityTest iterator before a Play Mode
            // domain reload. Construct its independent state machine only
            // after the framework and saved Bootstrap are live.
            yield return RunLiveBattleAndRescueAfterInitialization();
        }

        private static IEnumerator RunLiveBattleAndRescueAfterInitialization()
        {
            // Enter through the real Bootstrap UI owner, matching the proven
            // EchoWell player path instead of issuing an unrelated scene load.
            // The previous candidate completed LoadSceneAsync but found no live
            // trial root at the next statement (CI run 43016048935).
            RpgTitleEntrance entrance = Object.FindFirstObjectByType<RpgTitleEntrance>();
            Assert.That(entrance, Is.Not.Null,
                "Bootstrap must have its saved EchoWell entry component.");
            // Fixed vs mobile formation is a code-level developer setting
            // (OrkPartyBridge.SetPreferredFixedFormation), never a title
            // control. After the developer entry commits the scene load, an
            // extra Pad A / pointer hit cannot change any remaining title
            // setting; both branches of the ORK comparison depend on this.
            var titleButtons = entrance.GetComponentsInChildren<Button>(true);
            Assert.That(titleButtons.Any(button =>
                button.gameObject.name == "EchoWell formation toggle"), Is.False,
                "The title must not offer the formation A/B toggle.");
            var titleSettings = titleButtons.Where(button =>
                button.gameObject.name == "EchoWell SFX toggle" ||
                button.gameObject.name == "EchoWell entry Language button" ||
                button.gameObject.name == "S00 Whitewater prologue button").ToArray();
            Assert.That(titleSettings, Has.Length.EqualTo(3));
            Assert.That(titleSettings.All(button => button.interactable), Is.True,
                "Title settings must be available before committing the dev entry.");
            AsyncOperation load = entrance.OpenTrial();
            Assert.That(load, Is.Not.Null,
                "The real Bootstrap developer entry must begin loading EchoWell.");
            Assert.That(titleSettings.Any(button => button.interactable), Is.False,
                "Every title setting must be locked when trial loading begins.");
            float loadDeadline = Time.realtimeSinceStartup + 12f;
            while (!load.isDone && Time.realtimeSinceStartup < loadDeadline)
                yield return null;
            Assert.That(load.isDone, Is.True, "EchoWell entry scene loading timed out.");

            // Resolve scene root and both required components synchronously,
            // within the same player-loop iteration. Earlier CI attempts
            // retained a GameObject local across a UnityTest yield and then
            // failed on GetComponent before any attack assertion could run.
            GameObject root = null;
            EchoWellOrkParty party = null;
            EchoWellTrial trial = null;
            float sceneDeadline = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < sceneDeadline)
            {
                if (TryFindLiveTrialOwners(out root, out party, out trial))
                    break;
                yield return null;
            }
            if (root == null || party == null || trial == null)
            {
                Scene activeScene = SceneManager.GetActiveScene();
                string names = activeScene.IsValid() && activeScene.isLoaded
                    ? string.Join(", ", activeScene.GetRootGameObjects()
                        .Where(item => item != null).Select(item => item.name))
                    : "(unloaded)";
                Assert.Fail("No active EchoWell trial with its two real owner components; " +
                    "scene=" + activeScene.name + ", roots=" + names +
                    ", trial=" + (trial != null) + ", party=" + (party != null));
                yield break;
            }

            float partyDeadline = Time.realtimeSinceStartup + 12f;
            while (!party.IsReady && string.IsNullOrEmpty(party.InitializationError) &&
                   Time.realtimeSinceStartup < partyDeadline)
                yield return null;

            Assert.That(party.IsReady, Is.True,
                "The live EchoWell scene must register its ORK party. " + party.InitializationError);
            // Scene retirement may precede ORK's next action-choice update.
            // The chooser and readout must refuse both disabled actors and
            // children under a deactivated parent without touching ORK turns.
            var retiredParent = new GameObject("Temporary ORK retired parent");
            var retiredChild = new GameObject("Temporary ORK retired scene actor");
            retiredChild.transform.SetParent(retiredParent.transform);
            Assert.That(OrkPartyBridge.IsActiveBattleSceneActor(retiredChild), Is.True);
            retiredParent.SetActive(false);
            Assert.That(retiredChild.activeSelf, Is.True,
                "The nested actor should still carry its own active flag.");
            Assert.That(OrkPartyBridge.IsActiveBattleSceneActor(retiredChild), Is.False,
                "An actor under an inactive parent is not a valid ORK battle choice.");
            retiredParent.SetActive(true);
            retiredChild.SetActive(false);
            Assert.That(OrkPartyBridge.IsActiveBattleSceneActor(retiredChild), Is.False,
                "A directly disabled actor must not remain visible or actionable.");
            Object.Destroy(retiredParent);
            float trialDeadline = Time.realtimeSinceStartup + 8f;
            while (!trial.IsReady && Time.realtimeSinceStartup < trialDeadline)
                yield return null;
            Assert.That(trial.IsReady, Is.True, "The live rescue trial must initialize its Makinom state.");
            EchoWellTrialTests.RecordRescueRouteStart("COMBAT", trial, party);
            // M5: the saved scene, rather than transient Wall() objects, owns
            // the static stone boundary. No duplicate BoxCollider2D may exist
            // for a wall already blocked by the TilemapCollider2D.
            var tilemaps = Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None);
            Assert.That(tilemaps.Length, Is.EqualTo(1), "EchoWell needs one saved wall Tilemap.");
            Tilemap wallMap = tilemaps[0];
            var wallCollider = wallMap.GetComponent<TilemapCollider2D>();
            Assert.That(wallCollider, Is.Not.Null);
            Assert.That(wallMap.GetComponent<TilemapRenderer>()?.sortingLayerName,
                Is.EqualTo("Default"));
            Assert.That(wallMap.GetTile(new Vector3Int(-35, 0, 0)), Is.TypeOf<RuleTile>(),
                "The west enclosure must be a persisted Rule Tile, not a runtime BoxCollider.");
            Assert.That(wallMap.GetTile(new Vector3Int(1, 9, 0)), Is.TypeOf<RuleTile>(),
                "The safety grating upper rail must physically seal the beast lane.");
            Assert.That(wallMap.GetTile(new Vector3Int(1, -10, 0)), Is.TypeOf<RuleTile>(),
                "The lower rail must remain a solid boundary.");
            Assert.That(wallMap.GetTile(new Vector3Int(1, 0, 0)), Is.Null,
                "The only central opening must be controlled by the Makinom gate.");
            Assert.That(GameObject.Find("West wall"), Is.Null);
            Assert.That(GameObject.Find("Safety grating upper"), Is.Null);
            var gateCollider = GameObject.Find("EchoWell echoWell gate")
                ?.GetComponent<BoxCollider2D>();
            Assert.That(gateCollider, Is.Not.Null);
            Physics2D.SyncTransforms();
            var westRay = Physics2D.Raycast(new Vector2(-6.3f, 0f), Vector2.left, 1.4f);
            Assert.That(westRay.collider, Is.SameAs(wallCollider),
                "The player's west retreat boundary must now be physically solid Tilemap cells.");
            Assert.That(Physics2D.OverlapPoint(new Vector2(0.25f, 0f)), Is.SameAs(gateCollider),
                "A closed physical gate must remain the sole central obstacle.");
            // M6: the actual copper bell routes to one persistent mixer bus,
            // and its SFX attenuation can mute and restore without replacing
            // the AudioSource, changing ORK state or inventing fake audio.
            var bellSource = GameObject.Find("Copper bell and wet cloth")?.GetComponent<AudioSource>();
            Assert.That(bellSource, Is.Not.Null);
            Assert.That(bellSource.playOnAwake, Is.False);
            Assert.That(bellSource.outputAudioMixerGroup, Is.Not.Null,
                "The bell must not bypass the mixer and route straight to AudioListener.");
            Assert.That(bellSource.outputAudioMixerGroup.name, Is.EqualTo("SFX"));
            AudioMixer echoWellMixer = bellSource.outputAudioMixerGroup.audioMixer;
            Assert.That(echoWellMixer, Is.Not.Null);
            Assert.That(echoWellMixer.FindMatchingGroups("").Select(g => g.name),
                Is.EquivalentTo(new[] { "Master", "Music", "Ambient", "SFX" }));
            Assert.That(echoWellMixer.FindSnapshot("Snapshot"), Is.Not.Null);
            bool startedMuted = RpgAudioBus.IsMuted;
            Assert.That(RpgAudioBus.TryGetVolume(echoWellMixer, out float initialDb), Is.True);
            Assert.That(initialDb, Is.EqualTo(startedMuted ? -80f : 0f).Within(0.1f),
                "Scene entry must apply the persisted mute preference, not assume an empty PlayerPrefs store.");
            try
            {
                Assert.That(RpgAudioBus.SetMuted(echoWellMixer, false), Is.True);
                Assert.That(RpgAudioBus.TryGetVolume(echoWellMixer, out float normalDb), Is.True);
                Assert.That(normalDb, Is.EqualTo(0f).Within(0.1f));
                Assert.That(RpgAudioBus.SetMuted(echoWellMixer, true), Is.True);
                Assert.That(RpgAudioBus.TryGetVolume(echoWellMixer, out float mutedDb), Is.True);
                Assert.That(mutedDb, Is.LessThanOrEqualTo(-79f));
                Assert.That(RpgAudioBus.SetMuted(echoWellMixer, false), Is.True);
                Assert.That(RpgAudioBus.TryGetVolume(echoWellMixer, out float restoredDb), Is.True);
                Assert.That(restoredDb, Is.EqualTo(0f).Within(0.1f));
            }
            finally
            {
                RpgAudioBus.SetMuted(echoWellMixer, startedMuted);
            }
            // Saved StringTables drive a live UGUI button, not duplicate data.
            var title = root.GetComponentsInChildren<Text>(true)
                .SingleOrDefault(label => label.text == "ECHO WELL  /  SIGNAL TRIAL");
            Assert.That(title, Is.Not.Null);
            var localeButton = root.GetComponentsInChildren<Button>(true)
                .SingleOrDefault(button => button.gameObject.name == "EchoWell Language button");
            Assert.That(localeButton, Is.Not.Null);
            Assert.That(RpgUiLocalization.Language, Is.EqualTo(RpgUiLocalization.English));
            localeButton.onClick.Invoke();
            Assert.That(RpgUiLocalization.Language, Is.EqualTo(RpgUiLocalization.Chinese));
            Assert.That(title.text, Is.EqualTo("声井 / 信号试炼"));
            Assert.That(title.font, Is.Not.Null);
            Assert.That(title.font.HasCharacter('声') && title.font.HasCharacter('中'),
                Is.True, "Chinese StringTable text must use a real font with CJK glyphs.");
            Assert.That(localeButton.GetComponentInChildren<Text>().font.HasCharacter('中'), Is.True,
                "The locale toggle must not render only '/ EN' with invisible Chinese glyphs.");
            Assert.That(RpgUiLocalization.Get("diagnostic.fallback"),
                Is.EqualTo("English table fallback"));
            Assert.That(RpgUiLocalization.Get("diagnostic.unknown"),
                Is.EqualTo("diagnostic.unknown"));
            localeButton.onClick.Invoke();
            Assert.That(title.text, Is.EqualTo("ECHO WELL  /  SIGNAL TRIAL"));
            LogAssert.Expect(UnityEngine.LogType.Log, "RPG_LOCALIZATION_PLAY_VALIDATED");
            Debug.Log("RPG_LOCALIZATION_PLAY_VALIDATED");
            trial.ReadInput = false;
            Assert.That(party.Members.Count, Is.EqualTo(3));
            Assert.That(party.Actors.Count, Is.EqualTo(3));
            Assert.That(party.PlayerGroup.GetGroup().Count, Is.EqualTo(3));
            Assert.That(party.EnemyGroup.GetGroup().Count, Is.EqualTo(1));
            Assert.That(party.Members[0].GameObject.transform, Is.SameAs(party.Leader));
            Assert.That(party.Actors[1].GetComponent<SpriteRenderer>().enabled, Is.True);
            Assert.That(party.Actors[2].GetComponent<SpriteRenderer>().enabled, Is.True);
            // Followers must be visible pixel characters, not the old
            // 1x1 whiteTexture sprite scaled to a nearly invisible size.
            for (int i = 1; i < party.Actors.Count; i++)
            {
                var follower = party.Actors[i].GetComponent<SpriteRenderer>();
                Assert.That(follower.sprite, Is.Not.Null);
                Assert.That(follower.sprite.pixelsPerUnit, Is.EqualTo(16f));
                Assert.That(follower.sprite.rect.size, Is.EqualTo(new Vector2(16f, 24f)));
                Assert.That(follower.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(follower.sprite.texture.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
                Assert.That(follower.transform.localScale, Is.EqualTo(Vector3.one));
                var pixels = ReadAuthoredSpritePixels(follower.sprite);
                Assert.That(pixels.Count(pixel => pixel.a > 0), Is.GreaterThan(70),
                    "A rescuer needs a readable humanoid silhouette, not a single solid pixel.");
                Assert.That(pixels.Count(pixel => pixel.a == 0), Is.GreaterThan(70),
                    "A rescuer silhouette needs transparent outline pixels.");
            }
            Assert.That(party.PlayerGroup.BattleSystem, Is.SameAs(party.TurnBasedAsset.Settings));
            Assert.That(party.EnemyGroup.BattleSystem, Is.SameAs(party.TurnBasedAsset.Settings));

            Group playerGroup = party.PlayerGroup;
            Group enemyGroup = party.EnemyGroup;
            Rigidbody2D leaderBody = party.Leader.GetComponent<Rigidbody2D>();
            Assert.That(leaderBody, Is.Not.Null, "The ORK leader must share the live exploration body.");
            Vector2 originalSafePoint = leaderBody.position;
            leaderBody.position = new Vector2(-0.55f, 0f);
            Physics2D.SyncTransforms();
            Assert.That(trial.CanEngageBeast, Is.True,
                "The undecided route must offer direct engagement at the real gate panel.");

            // M3: the real Unity orthographic camera is driven only by one
            // Cinemachine 3 Brain, with one scene-local follow camera. The
            // aspect-responsive lens is owned by that virtual camera.
            var rig = trial.TrialCamera.GetComponent<RpgCameraRig>();
            Assert.That(rig, Is.Not.Null, "The EchoWell camera needs a Cinemachine rig.");
            Assert.That(Object.FindObjectsByType<CinemachineBrain>(FindObjectsSortMode.None).Length,
                Is.EqualTo(1), "Exactly one Brain may drive the scene's camera.");
            Assert.That(Object.FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None).Length,
                Is.EqualTo(1), "Exactly one virtual camera should control EchoWell.");
            Assert.That(rig.VirtualCamera.Follow, Is.SameAs(rig.FramingTarget));
            Assert.That(rig.VirtualCamera.GetComponent<CinemachineFollow>(), Is.Not.Null);
            Assert.That(trial.TrialCamera.orthographic, Is.True);
            var pixelCamera = trial.TrialCamera.GetComponent<PixelPerfectCamera>();
            Assert.That(pixelCamera, Is.Not.Null, "The real camera must use URP Pixel Perfect.");
            Assert.That(trial.TrialCamera.GetComponents<PixelPerfectCamera>().Length, Is.EqualTo(1));
            Assert.That(pixelCamera.assetsPPU, Is.EqualTo(16));
            Assert.That(pixelCamera.refResolutionX, Is.EqualTo(320));
            Assert.That(pixelCamera.refResolutionY, Is.EqualTo(180));
            Assert.That(pixelCamera.cropFrame, Is.EqualTo(PixelPerfectCamera.CropFrame.Windowbox));
            Assert.That(pixelCamera.gridSnapping, Is.EqualTo(PixelPerfectCamera.GridSnapping.PixelSnapping));
            Assert.That(typeof(CinemachineExtension).IsAssignableFrom(typeof(CinemachinePixelPerfect)), Is.True,
                "CM3 must load its URP extension, not a fallback dummy MonoBehaviour.");
            Assert.That(rig.VirtualCamera.GetComponent<CinemachinePixelPerfect>(), Is.Not.Null);
            var gameplayHud = trial.GetComponentsInChildren<Canvas>(true)
                .Single(c => c.gameObject.name == "EchoWell actions HUD");
            Assert.That(gameplayHud.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay),
                "High-resolution UGUI must not be rendered at 320x180.");
            Assert.That(gameplayHud.GetComponent<CanvasScaler>().referenceResolution,
                Is.EqualTo(new Vector2(960f, 540f)));
            float savedAspect = trial.TrialCamera.aspect;
            try
            {
                trial.TrialCamera.aspect = 1f;
                rig.RefreshFraming();
                Assert.That(rig.VirtualCamera.Lens.OrthographicSize, Is.EqualTo(8.5f).Within(0.01f),
                    "Square viewports must show both EchoWell exits.");
                // M8: portrait displays expand the world lens rather than cutting
                // off the two exits. Check both extreme follow directions, not
                // just a centered camera with no meaningful pan.
                Vector2 savedPanProbe = leaderBody.position;
                try
                {
                    trial.TrialCamera.aspect = 480f / 800f;
                    foreach (float probeX in new[] { -7f, 7f })
                    {
                        leaderBody.position = new Vector2(probeX, savedPanProbe.y);
                        Physics2D.SyncTransforms();
                        rig.RefreshFraming();
                        float visibleHalfWidth = rig.VirtualCamera.Lens.OrthographicSize *
                            trial.TrialCamera.aspect;
                        float pan = rig.FramingTarget.position.x;
                        Assert.That(visibleHalfWidth - Mathf.Abs(pan),
                            Is.GreaterThanOrEqualTo(8.22f - 0.001f),
                            "Portrait follow must keep both EchoWell exits and their safety margin visible.");
                        Assert.That(pan * 16f, Is.EqualTo(Mathf.Round(pan * 16f)).Within(0.001f),
                            "Portrait follow must preserve the strict 16-PPU pixel grid.");
                    }
                }
                finally
                {
                    leaderBody.position = savedPanProbe;
                    Physics2D.SyncTransforms();
                }
                trial.TrialCamera.aspect = 16f / 9f;
                rig.RefreshFraming();
                Assert.That(rig.VirtualCamera.Lens.OrthographicSize, Is.EqualTo(5.625f).Within(0.01f),
                    "Widescreen lens must match 320x180 at 16 PPU.");
                // Physics can relocate the leader to a safe tile between
                // camera renders. This view must follow its actual body,
                // never pan toward a stale pre-checkpoint Transform.
                Vector2 savedPhysicsPan = leaderBody.position;
                try
                {
                    foreach (float newX in new[] { 7f, -7f })
                    {
                        leaderBody.position = new Vector2(newX, savedPhysicsPan.y);
                        rig.RefreshFraming();
                        Assert.That(rig.FramingTarget.position.x * Mathf.Sign(newX),
                            Is.GreaterThan(0.75f),
                            "The Cinemachine target must follow immediate Rigidbody2D relocation.");
                        Assert.That(rig.FramingTarget.position.x * 16f,
                            Is.EqualTo(Mathf.Round(rig.FramingTarget.position.x * 16f)).Within(0.001f),
                            "Checkpoint camera movement must remain snapped to whole world pixels.");
                    }
                }
                finally
                {
                    leaderBody.position = savedPhysicsPan;
                    Physics2D.SyncTransforms();
                    rig.RefreshFraming();
                }
            }
            finally
            {
                trial.TrialCamera.aspect = savedAspect;
                rig.RefreshFraming();
            }
            Assert.That(Mathf.Abs(rig.FramingTarget.position.x), Is.LessThanOrEqualTo(0.851f),
                "The follow target must remain inside the horizontal trial framing bounds.");
            Assert.That(Mathf.Abs(rig.FramingTarget.position.y), Is.LessThanOrEqualTo(0.501f),
                "The follow target must remain inside the vertical trial framing bounds.");
            Assert.That(rig.FramingTarget.position.x * 16f,
                Is.EqualTo(Mathf.Round(rig.FramingTarget.position.x * 16f)).Within(0.001f));
            Assert.That(rig.FramingTarget.position.y * 16f,
                Is.EqualTo(Mathf.Round(rig.FramingTarget.position.y * 16f)).Within(0.001f));
            LogAssert.Expect(UnityEngine.LogType.Log, "RPG_PIXEL_PERFECT_VALIDATED");
            Debug.Log("RPG_PIXEL_PERFECT_VALIDATED");

            // M4: actual saved Unity Animator clips animate the entire placeholder
            // visual without writing to the leader Rigidbody2D or ORK combatant.
            var visual = GameObject.Find("EchoWell animated player")
                ?.GetComponent<RpgPlayerVisualAnimation>();
            Assert.That(visual, Is.Not.Null);
            Assert.That(visual.Controller, Is.Not.Null);
            Assert.That(visual.Controller.applyRootMotion, Is.False);
            // Leader and beast must be distinct, point-filtered 16px sprites,
            // not white rectangles; the ORK scene actors remain untouched.
            var pixelLeader = GameObject.Find("EchoWell player silhouette")
                ?.GetComponent<SpriteRenderer>();
            var pixelBeast = GameObject.Find("EchoWell beast")
                ?.GetComponent<SpriteRenderer>();
            Assert.That(pixelLeader, Is.Not.Null);
            Assert.That(pixelBeast, Is.Not.Null);
            foreach (var actor in new[] { pixelLeader, pixelBeast })
            {
                Assert.That(actor.sprite.rect.size, Is.EqualTo(new Vector2(16f, 24f)));
                Assert.That(actor.sprite.pixelsPerUnit, Is.EqualTo(16f));
                Assert.That(actor.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(actor.sprite.texture.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
                Assert.That(actor.transform.localScale, Is.EqualTo(Vector3.one));
                var colorPixels = ReadAuthoredSpritePixels(actor.sprite);
                Assert.That(colorPixels.Count(pixel => pixel.a > 0), Is.GreaterThan(65));
                Assert.That(colorPixels.Count(pixel => pixel.a == 0), Is.GreaterThan(40));
            }
            Assert.That(pixelLeader.transform.parent, Is.SameAs(visual.transform));
            Assert.That(pixelBeast.transform.parent, Is.SameAs(party.Beast.GameObject.transform));
            // Story 003's person to rescue must use the same authored 16px
            // character grammar, not whiteTexture rectangles and a floating face.
            var surveyorFigure = GameObject.Find("Surveyor figure");
            var pixelSurveyor = GameObject.Find("EchoWell trapped surveyor")
                ?.GetComponent<SpriteRenderer>();
            Assert.That(surveyorFigure, Is.Not.Null);
            Assert.That(pixelSurveyor, Is.Not.Null);
            Assert.That(pixelSurveyor.transform.parent, Is.SameAs(surveyorFigure.transform));
            Assert.That(pixelSurveyor.sprite, Is.Not.Null);
            Assert.That(pixelSurveyor.sprite.rect.size, Is.EqualTo(new Vector2(16f, 24f)));
            Assert.That(pixelSurveyor.sprite.pixelsPerUnit, Is.EqualTo(16f));
            Assert.That(pixelSurveyor.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(pixelSurveyor.sprite.texture.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
            Assert.That(pixelSurveyor.transform.localScale, Is.EqualTo(Vector3.one));
            var surveyorPixels = ReadAuthoredSpritePixels(pixelSurveyor.sprite);
            Assert.That(surveyorPixels.Count(pixel => pixel.a > 0), Is.GreaterThan(65));
            Assert.That(surveyorPixels.Count(pixel => pixel.a == 0), Is.GreaterThan(40));
            Assert.That(GameObject.Find("Surveyor face"), Is.Null,
                "The surveyor's face is embedded in his one strict pixel silhouette.");
            // Point-filtered pixels must not spin diagonally when the real
            // beast actor aims toward its sound target. Verify both world
            // headings in the running saved scene; no second AI transform.
            var beastActor = party.Beast.GameObject.transform;
            var initialBeastRotation = beastActor.rotation;
            beastActor.rotation = Quaternion.Euler(0f, 0f, 180f);
            yield return null;
            Assert.That(Quaternion.Angle(pixelBeast.transform.rotation,
                    Quaternion.identity), Is.LessThan(0.01f),
                "Left-facing pixel art must remain upright even when its ORK actor rotates.");
            Assert.That(pixelBeast.flipX, Is.True);
            beastActor.rotation = Quaternion.Euler(0f, 0f, 0f);
            yield return null;
            Assert.That(Quaternion.Angle(pixelBeast.transform.rotation,
                    Quaternion.identity), Is.LessThan(0.01f));
            Assert.That(pixelBeast.flipX, Is.False,
                "Facing right should flip the same visible sprite, not alter ORK AI.");
            beastActor.rotation = initialBeastRotation;
            yield return null;


            Assert.That(visual.Controller.runtimeAnimatorController.animationClips.Select(c => c.name),
                Is.EquivalentTo(new[] { "Idle", "Move", "Action", "Hit" }));
            foreach (var state in new[] { "Idle", "Move", "Action", "Hit" })
                Assert.That(visual.Controller.HasState(0, Animator.StringToHash(state)), Is.True);
            Assert.That(visual.CurrentState, Is.EqualTo("Idle"));
            var idleLeaderSprite = pixelLeader.sprite;
            trial.ApplyInput(Vector2.right, false, false, false);
            yield return null;
            Assert.That(visual.CurrentState, Is.EqualTo("Move"));
            // A second authored 16px frame must really appear during locomotion,
            // while retaining one Animator and never altering the ORK character.
            float walkFrameDeadline = Time.realtimeSinceStartup + 0.6f;
            while (pixelLeader.sprite == idleLeaderSprite &&
                   Time.realtimeSinceStartup < walkFrameDeadline)
                yield return null;
            Assert.That(pixelLeader.sprite, Is.Not.SameAs(idleLeaderSprite),
                "Moving leader needs a second visible pixel pose.");
            Assert.That(pixelLeader.sprite.pixelsPerUnit, Is.EqualTo(16f));
            Assert.That(pixelLeader.sprite.rect.size, Is.EqualTo(new Vector2(16f, 24f)));
            Assert.That(pixelLeader.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            trial.ApplyInput(Vector2.zero, false, false, false);
            yield return null;
            Assert.That(visual.CurrentState, Is.EqualTo("Idle"));
            Assert.That(pixelLeader.sprite, Is.SameAs(idleLeaderSprite),
                "Idle must restore the same original pixel pose.");
            leaderBody.position = new Vector2(-0.55f, 0f);
            Physics2D.SyncTransforms();

            // M2: Test the *live* UGUI action canvas and its shared New Input
            // EventSystem before the same gate starts ORK combat. This catches
            // stale focus after a world action becomes unavailable.
            yield return null; // Let the scene recompute button interactability.
            var ringButton = GameObject.Find("EchoWell Ring button")?.GetComponent<Button>();
            var gateButton = GameObject.Find("EchoWell Gate button")?.GetComponent<Button>();
            Assert.That(ringButton, Is.Not.Null);
            Assert.That(gateButton, Is.Not.Null);
            Assert.That(gateButton.interactable, Is.True,
                "The real gate action must be enabled at the battle gate.");

            // The ring and gate interaction radii can legitimately overlap.
            // Query live availability rather than assuming the ring is disabled.
            // The view's documented focus priority is ring, wrap, carry, gate,
            // retry, back. At least one other action must be unavailable.
            var priorityButtons = new[] { "Ring", "Wrap", "Carry", "Gate", "Retry", "Back" }
                .Select(name => GameObject.Find("EchoWell " + name + " button")?.GetComponent<Button>())
                .ToArray();
            Assert.That(priorityButtons.All(button => button != null), Is.True,
                "All six real action buttons must be present in the UGUI canvas.");
            var firstAvailable = priorityButtons.First(button => button.interactable);
            var disabledButton = priorityButtons.FirstOrDefault(button => !button.interactable);
            Assert.That(disabledButton, Is.Not.Null,
                "At least one world-dependent action must be disabled at the gate.");
            trial.SetActionMenuOpen(true);
            Assert.That(trial.ActionMenuOpen, Is.True);
            Assert.That(RpgInputAdapter.IsUiContextActive, Is.True,
                "Focused UGUI must disable the gameplay action map.");
            var eventSystem = EventSystem.current;
            Assert.That(eventSystem, Is.Not.Null);
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length,
                Is.EqualTo(1), "There must be only one live UI EventSystem.");
            Assert.That(eventSystem.GetComponents<UnityEngine.EventSystems.BaseInputModule>()
                .Count(module => module.enabled), Is.EqualTo(1),
                "Only one active UI input module may dispatch Submit.");
            Assert.That(eventSystem.GetComponent<InputSystemUIInputModule>(), Is.Not.Null);
            Assert.That(eventSystem.sendNavigationEvents, Is.True);
            Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(firstAvailable.gameObject),
                "Focus must begin on the first available action, not a stale disabled target.");

            // Simulate a pointer or controller holding focus on an action whose
            // world preconditions no longer hold. Refresh must repair focus,
            // without opening the gate or starting a duplicate ORK battle.
            eventSystem.SetSelectedGameObject(disabledButton.gameObject);
            yield return null;
            Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(firstAvailable.gameObject),
                "Refreshing world availability must replace stale disabled-button focus.");
            Assert.That(trial.DirectCombatStarted, Is.False);
            Assert.That(trial.GateOpen, Is.False);
            trial.SetActionMenuOpen(false);
            Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True,
                "Exiting the UI must restore the single gameplay action map.");
            Assert.That(eventSystem.sendNavigationEvents, Is.False);
            Assert.That(eventSystem.currentSelectedGameObject, Is.Null,
                "Closing focus must not leave a gamepad Submit target selected.");

            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            Assert.That(trial.DirectCombatStarted, Is.True,
                "The existing gate interaction must start the direct ORK rescue route.");
            Assert.That(EchoWellBattlePresentationScope.IsRegisteredFor(party), Is.True,
                "The trial's own accepted gate encounter explicitly opts in to Echo Well presentation.");
            Assert.That(ORK.Game.PlayerHandler.ActiveGroup, Is.SameAs(playerGroup));
            Assert.That(ORK.Game.ActiveGroup.Leader, Is.SameAs(party.Members[0]));

            float battleDeadline = Time.realtimeSinceStartup + 8f;
            while (ORK.Game.Combatants.GetInBattle().Count < 4 &&
                   Time.realtimeSinceStartup < battleDeadline)
                yield return null;

            List<Combatant> participants = ORK.Game.Combatants.GetInBattle();
            Assert.That(participants.Count, Is.EqualTo(4),
                "ORK must register all three scene rescuers and the beast in one battle.");
            // ORK may register/re-enable its default 3D movement controller
            // after the initial scene transition and well beyond 16 frames.
            // Keep the real rescue scene running across that window: a
            // conflicting CharacterController must never reach Update.
            for (int controllerWindowFrame = 0; controllerWindowFrame < 24; controllerWindowFrame++)
                yield return null;
            Assert.That(party.Leader.GetComponent<CharacterController>(), Is.Null,
                "The 2D rescue leader cannot acquire ORK's 3D CharacterController.");
            Assert.That(Object.FindObjectsByType<ButtonPlayerController>(
                    FindObjectsSortMode.None).Any(controller => controller.isActiveAndEnabled),
                Is.False,
                "ORK must not run its 3D Button controller on the 2D Rigidbody2D rescue leader.");
            var battleRetreat = GameObject.Find("EchoWell Back button")?.GetComponent<Button>();
            Assert.That(battleRetreat, Is.Not.Null);
            Assert.That(battleRetreat.gameObject.activeInHierarchy, Is.True,
                "A focused UGUI exit must remain visible during ORK combat.");
            Assert.That(battleRetreat.interactable, Is.True);
            Assert.That(ringButton.gameObject.activeInHierarchy, Is.False,
                "Exploration ring/interaction must remain suspended during combat.");
            var battleAttackButton = GameObject.Find("EchoWell Attack button")?.GetComponent<Button>();
            Assert.That(battleAttackButton, Is.Not.Null);
            Assert.That(new[] { battleRetreat.gameObject, battleAttackButton.gameObject },
                Does.Contain(EventSystem.current.currentSelectedGameObject),
                "Combat setup must focus a visible battle action, not a hidden world button.");
            foreach (Combatant member in party.Members)
            {
                Assert.That(participants, Does.Contain(member));
                Assert.That(member.GameObject, Is.Not.Null);
            }
            Assert.That(participants, Does.Contain(party.Beast));
            Assert.That(playerGroup.GetBattle().Count, Is.EqualTo(3));
            Assert.That(enemyGroup.GetBattle().Count, Is.EqualTo(1));

            float turnDeadline = Time.realtimeSinceStartup + 6f;
            while (!party.Members.Any(member => member.Actions.IsChoosing) &&
                   Time.realtimeSinceStartup < turnDeadline)
                yield return null;
            Assert.That(party.Members.Any(member => member.Actions.IsChoosing), Is.True,
                "The direct route must enter a real ORK player turn, not only register battle participants.");

            // Attack must be an actual ORK ability from the active combatant,
            // targeted at the saved beast. Do not treat manual status subtraction
            // or a mocked battle-end event as proof of a usable player action.
            var attackButton = battleAttackButton;
            Assert.That(attackButton, Is.Not.Null);
            Assert.That(attackButton.gameObject.activeInHierarchy, Is.True);
            float attackReadyDeadline = Time.realtimeSinceStartup + 6f;
            while (!attackButton.interactable && Time.realtimeSinceStartup < attackReadyDeadline)
                yield return null;
            Assert.That(attackButton.interactable, Is.True,
                "ORK must expose a legal player attack before testing default focus.");
            // The world-space cue identifies the actual current ORK beast
            // target, but has no collider, input or alternative combat authority.
            var targetCue = GameObject.Find("EchoWell ORK selected beast target")
                ?.GetComponent<SpriteRenderer>();
            Assert.That(targetCue, Is.Not.Null);
            Assert.That(targetCue.enabled, Is.True,
                "Only a legal ORK attack should reveal the target cue.");
            Assert.That(targetCue.sprite.rect.width, Is.EqualTo(16));
            Assert.That(targetCue.sprite.rect.height, Is.EqualTo(16));
            Assert.That(targetCue.sprite.pixelsPerUnit, Is.EqualTo(16f));
            Assert.That(targetCue.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(targetCue.transform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(targetCue.GetComponent<Collider2D>(), Is.Null);
            Assert.That(targetCue.transform.position.x,
                Is.EqualTo(party.Beast.GameObject.transform.position.x).Within(0.01f));
            Assert.That(targetCue.transform.position.y,
                Is.EqualTo(party.Beast.GameObject.transform.position.y + 1.12f).Within(0.01f));
            // The paired visual cue must sit over ORK's currently legal
            // attacker's real GameObject, not a duplicate turn queue.
            var turnCue = GameObject.Find("EchoWell ORK current rescuer")
                ?.GetComponent<SpriteRenderer>();
            Assert.That(turnCue, Is.Not.Null);
            Assert.That(turnCue.enabled, Is.True);
            Assert.That(turnCue.sprite.rect.width, Is.EqualTo(16));
            Assert.That(turnCue.sprite.rect.height, Is.EqualTo(16));
            Assert.That(turnCue.sprite.pixelsPerUnit, Is.EqualTo(16f));
            Assert.That(turnCue.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(turnCue.transform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(turnCue.GetComponent<Collider2D>(), Is.Null);
            int actualAttacker = party.ReadyBaseAttackerIndex;
            Assert.That(actualAttacker, Is.InRange(0, party.Actors.Count - 1));
            Assert.That(turnCue.transform.position.x,
                Is.EqualTo(party.Actors[actualAttacker].transform.position.x).Within(0.01f));
            Assert.That(turnCue.transform.position.y,
                Is.EqualTo(party.Actors[actualAttacker].transform.position.y + 1.12f).Within(0.01f));
            Assert.That(EventSystem.current.currentSelectedGameObject,
                Is.SameAs(attackButton.gameObject),
                "First legal attack must take default Submit focus instead of retreating.");
            // UI-only availability matrix on the ACTUAL battle canvas and
            // EventSystem. Do not manufacture ORK turns or hit points: this
            // tests which action Gamepad Submit would activate on startup.
            var viewField = typeof(EchoWellTrial).GetField(
                "view", System.Reflection.BindingFlags.Instance |
                        System.Reflection.BindingFlags.NonPublic);
            Assert.That(viewField, Is.Not.Null);
            object liveView = viewField.GetValue(trial);
            Assert.That(liveView, Is.Not.Null);
            // The old bell/search countdown is NOT a turn timer. Even if a
            // previous Makinom Searching or Ringing flag remains visible on
            // the same update, the ORK battle must not advertise its patrol
            // target or a second clock on top of the real combat chooser.
            var searchPresentation = liveView.GetType().GetMethod(
                "RefreshBeastSearchPresentation",
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic);
            Assert.That(searchPresentation, Is.Not.Null);
            foreach (string fieldName in new[]
            {
                "beastIntentMarker", "searchTimerTrack", "searchTimerFill"
            })
            {
                var field = liveView.GetType().GetField(fieldName,
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic);
                Assert.That(field, Is.Not.Null);
            }
            searchPresentation.Invoke(liveView, new object[]
            {
                true, true, 0.6f, new Vector2(2f, 1f)
            });
            foreach (string fieldName in new[]
            {
                "beastIntentMarker", "searchTimerTrack", "searchTimerFill"
            })
            {
                var field = liveView.GetType().GetField(fieldName,
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic);
                var marker = (SpriteRenderer)field.GetValue(liveView);
                Assert.That(marker, Is.Not.Null);
                Assert.That(marker.enabled, Is.False,
                    "Exploration bell/search art cannot claim a second timer during the ORK battle: " +
                    fieldName);
            }
            var setBattleMode = liveView.GetType().GetMethod("SetBattleMode");
            var setBattleChoices = liveView.GetType().GetMethod("SetBattleChoices");
            Assert.That(setBattleMode, Is.Not.Null);
            Assert.That(setBattleChoices, Is.Not.Null);
            var focusGuardButton = GameObject.Find("EchoWell Guard button")?.GetComponent<Button>();
            var focusGateButton = GameObject.Find("EchoWell Battle Gate button")?.GetComponent<Button>();
            Assert.That(focusGuardButton, Is.Not.Null);
            Assert.That(focusGateButton, Is.Not.Null);
            System.Action<bool, bool, bool> presentLegalChoices = (legalAttack, legalGuard, legalGate) =>
            {
                setBattleMode.Invoke(liveView, new object[] { false });
                setBattleMode.Invoke(liveView, new object[] { true });
                setBattleChoices.Invoke(liveView, new object[]
                {
                    actualAttacker, party.Actors[actualAttacker].transform,
                    legalAttack, legalGuard, legalGate, false
                });
            };
            presentLegalChoices(false, true, false);
            Assert.That(EventSystem.current.currentSelectedGameObject,
                Is.SameAs(focusGuardButton.gameObject),
                "Guard-only ORK choice must not default gamepad Submit to Retreat.");
            var disabledAttackCaption = attackButton.GetComponentInChildren<Text>();
            Assert.That(disabledAttackCaption, Is.Not.Null);
            Assert.That(attackButton.interactable, Is.False);
            Assert.That(disabledAttackCaption.text,
                Does.Not.Contain(RpgUiLocalization.Get("battle.menu_pending")),
                "A real Guard-only ORK turn must not advertise the whole chooser as pending.");
            Assert.That(disabledAttackCaption.text,
                Does.Contain(RpgUiLocalization.Get("battle.rescuer")),
                "The disabled Attack should still identify ORK's live rescuer.");
            Assert.That(disabledAttackCaption.text,
                Does.Not.Contain(RpgUiLocalization.Get("battle.beast")),
                "A disabled ORK attack cannot advertise the beast as an actionable target.");
            EventSystem.current.SetSelectedGameObject(battleRetreat.gameObject);
            setBattleChoices.Invoke(liveView, new object[]
            {
                actualAttacker, party.Actors[actualAttacker].transform,
                false, true, false, false
            });
            Assert.That(EventSystem.current.currentSelectedGameObject,
                Is.SameAs(battleRetreat.gameObject),
                "After initial focus handoff, a deliberately selected Retreat must remain selected.");
            presentLegalChoices(false, false, true);
            Assert.That(EventSystem.current.currentSelectedGameObject,
                Is.SameAs(focusGateButton.gameObject),
                "Gate-only ORK choice must not default Submit to Retreat.");
            // UI-only legality matrix on the actual UGUI/EventSystem. This
            // cannot spend ORK movement or invent a legal combatant turn.
            var setBattleMoveChoices = liveView.GetType().GetMethod("SetBattleMoveChoices");
            var focusMoveButton = GameObject.Find("EchoWell Move button")?.GetComponent<Button>();
            Assert.That(setBattleMoveChoices, Is.Not.Null);
            Assert.That(focusMoveButton, Is.Not.Null);
            presentLegalChoices(false, false, false);
            setBattleMoveChoices.Invoke(liveView, new object[]
            {
                actualAttacker, party.Actors[actualAttacker].transform, true, false, false, false
            });
            Assert.That(focusMoveButton.interactable, Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject,
                Is.SameAs(focusMoveButton.gameObject),
                "A move-only chooser must focus enabled Move instead of disabled Attack.");
            Vector3 beforePreview = party.Actors[actualAttacker].transform.position;
            ExecuteEvents.Execute(focusMoveButton.gameObject,
                new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
            var cancelPreview = GameObject.Find("EchoWell Cancel Move button")?.GetComponent<Button>();
            Assert.That(cancelPreview, Is.Not.Null,
                "Controller Submit on Move should open a reversible destination preview.");
            Assert.That(cancelPreview.gameObject.activeInHierarchy, Is.True);
            Assert.That(party.Actors[actualAttacker].transform.position,
                Is.EqualTo(beforePreview),
                "Preview must not move the ORK actor before Confirm.");
            cancelPreview.onClick.Invoke();
            Assert.That(EventSystem.current.currentSelectedGameObject,
                Is.SameAs(focusMoveButton.gameObject),
                "Cancel must return to Move without unintentionally retreating.");

            // The real chooser's Move menu must paint the same physics
            // landing as PartyMovement2D after an instant Rigidbody move.
            // This temporary actor exists only for the display assertion:
            // no ORK turn, step allowance or combat position is modified.
            var displacedPreviewActor = new GameObject("Physics-position step preview regression");
            try
            {
                displacedPreviewActor.transform.position = new Vector3(3f, 3f, 0f);
                Rigidbody2D previewBody = displacedPreviewActor.AddComponent<Rigidbody2D>();
                previewBody.bodyType = RigidbodyType2D.Kinematic;
                previewBody.gravityScale = 0f;
                previewBody.position = new Vector2(-3f, -2f);
                // The current ORK rescuer marker and the reversible Move
                // preview must agree on the same physical position even
                // before Transform catches up after a queued movement.
                setBattleChoices.Invoke(liveView, new object[]
                {
                    actualAttacker, displacedPreviewActor.transform,
                    false, false, false, false
                });
                Assert.That(turnCue.enabled, Is.True);
                Assert.That((Vector2)turnCue.transform.position,
                    Is.EqualTo(previewBody.position + new Vector2(0f, 1.12f)),
                    "The active ORK rescuer marker cannot lag an accepted Rigidbody2D move.");
                Assert.That(previewBody.position, Is.EqualTo(new Vector2(-3f, -2f)),
                    "Repositioning a turn marker cannot teleport the physical combatant.");
                setBattleMoveChoices.Invoke(liveView, new object[]
                {
                    actualAttacker, displacedPreviewActor.transform, true, false, false, false
                });
                focusMoveButton.onClick.Invoke();
                var physicsPreview = GameObject.Find("EchoWell ORK step destination")
                    ?.GetComponent<SpriteRenderer>();
                Assert.That(physicsPreview, Is.Not.Null);
                Assert.That(physicsPreview.enabled, Is.True);
                Assert.That((Vector2)physicsPreview.transform.position,
                    Is.EqualTo(previewBody.position +
                        Vector2.up * EchoWellOrkParty.BattleStepDistance),
                    "Move preview must originate at the accepted Rigidbody2D position, not the earlier sprite Transform.");
                Assert.That(previewBody.position, Is.EqualTo(new Vector2(-3f, -2f)),
                    "Merely displaying the ORK step must not move its physics actor.");
                // Corrupted/empty step distances may never be accepted as
                // a real move and spend the actor's once-per-turn allowance.
                var stepGeometry = displacedPreviewActor.AddComponent<PartyMovement2D>();
                foreach (float invalidDistance in new[]
                {
                    0f, -1f, float.NaN, float.PositiveInfinity
                })
                    Assert.That(stepGeometry.TryStepDestination(displacedPreviewActor,
                        Vector2.up, new[] { displacedPreviewActor }, null,
                        invalidDistance, out _), Is.False,
                        "Invalid battle stride must not be previewed or submitted.");
            }
            finally
            {
                if (cancelPreview.gameObject.activeInHierarchy)
                    cancelPreview.onClick.Invoke();
                Object.Destroy(displacedPreviewActor);
            }
            EventSystem.current.SetSelectedGameObject(battleRetreat.gameObject);
            setBattleChoices.Invoke(liveView, new object[]
            {
                actualAttacker, party.Actors[actualAttacker].transform,
                false, false, false, false
            });
            setBattleMoveChoices.Invoke(liveView, new object[]
            {
                actualAttacker, party.Actors[actualAttacker].transform, true, false, false, false
            });
            Assert.That(EventSystem.current.currentSelectedGameObject,
                Is.SameAs(battleRetreat.gameObject),
                "Deliberate Retreat focus must survive a move-only chooser refresh.");
            setBattleMoveChoices.Invoke(liveView, new object[]
            {
                actualAttacker, party.Actors[actualAttacker].transform, false, false, false, false
            });
            presentLegalChoices(false, false, true);
            setBattleChoices.Invoke(liveView, new object[] { -1, null, false, false, false, false });
            Assert.That(disabledAttackCaption.text,
                Is.EqualTo(RpgUiLocalization.Get("battle.menu_pending")),
                "Only a missing live ORK chooser may show the waiting caption.");
            EventSystem battleEvents = EventSystem.current;
            Assert.That(battleEvents.currentSelectedGameObject, Is.SameAs(attackButton.gameObject),
                "Losing the selected choice during resolution must leave a safe Submit target.");
            Assert.That(attackButton.interactable, Is.False);
            Assert.That(battleRetreat.interactable, Is.True);
            ExecuteEvents.Execute(battleEvents.currentSelectedGameObject,
                new BaseEventData(battleEvents), ExecuteEvents.submitHandler);
            Assert.That(trial.DirectCombatStarted, Is.True,
                "Submit while ORK has no legal choice must leave the encounter running.");
            setBattleChoices.Invoke(liveView, new object[]
            {
                actualAttacker, party.Actors[actualAttacker].transform, false, true, false, false
            });
            Assert.That(battleEvents.currentSelectedGameObject, Is.SameAs(focusGuardButton.gameObject),
                "A new legal choice must take focus after resolution.");
            presentLegalChoices(true, true, true);
            Assert.That(EventSystem.current.currentSelectedGameObject,
                Is.SameAs(attackButton.gameObject),
                "When an attack is legal it remains the default choice.");
            Assert.That(attackButton.interactable, Is.True);
            Assert.That(disabledAttackCaption.text,
                Does.Contain(RpgUiLocalization.Get("battle.beast")),
                "Once ORK enables Attack the real beast target must reappear.");
            // The subsequent frame restores the live ORK-computed choice matrix.
            yield return null;

            var attackRect = (RectTransform)attackButton.transform;
            var retreatRect = (RectTransform)battleRetreat.transform;
            Assert.That(attackRect.anchorMin, Is.EqualTo(new Vector2(0.5f, 0f)));
            Assert.That(retreatRect.anchorMin, Is.EqualTo(attackRect.anchorMin));
            Assert.That(retreatRect.anchoredPosition.y, Is.EqualTo(attackRect.anchoredPosition.y));
            Assert.That(retreatRect.anchoredPosition.x - attackRect.anchoredPosition.x,
                Is.GreaterThan((attackRect.rect.width + retreatRect.rect.width) / 2f),
                "Battle controls must share a clear bottom row without overlapping.");
            Bounds battleFraming = turnCue.bounds;
            battleFraming.Encapsulate(targetCue.bounds);
            battleFraming.Encapsulate(pixelBeast.bounds);
            EchoWellSmokeHost.Capture(trial, "15-ork-current-rescuer",
                visiblePoints: new[] { battleFraming.min, battleFraming.max });
            EventSystem.current.SetSelectedGameObject(battleRetreat.gameObject);
            yield return null;
            Assert.That(EventSystem.current.currentSelectedGameObject,
                Is.SameAs(battleRetreat.gameObject),
                "A deliberate Retreat selection must keep focus during the same ORK turn.");
            EventSystem.current.SetSelectedGameObject(attackButton.gameObject);
            // Diagnose ORK's SAVED, real combatant ability state when the
            // configured base attack is missing or unselectable. Keep the
            // failure strict: no synthetic combat damage or action bypass.
            string attackAvailability = string.Join("; ", party.Members.Select((member, index) =>
            {
                var baseAttack = member.Abilities.GetCurrentBaseAttack();
                // Diagnostic probes must never replace a strict NUnit failure
                // with an unrelated NullReference from an unusable ORK ability.
                string canChoose, canUse, noCost, canTarget;
                try
                {
                    bool choose = baseAttack != null && baseAttack.CanChoose(member, true, true);
                    canChoose = choose.ToString();
                    canUse = (baseAttack != null && baseAttack.CanUse(member, true, true)).ToString();
                    noCost = (baseAttack != null && baseAttack.CanChoose(member, false, false)).ToString();
                    canTarget = !choose ? "not evaluated (cannot choose)" :
                        baseAttack.CanTarget(member, party.Beast).ToString();
                }
                catch (System.Exception error)
                {
                    return "member " + index + " ability probe threw " +
                        error.GetType().Name + ": " + error.Message;
                }
                return "member " + index +
                    " choosing=" + member.Actions.IsChoosing +
                    " dead=" + member.Status.IsDead +
                    " blockers=" + DescribeRuntimeActionBlockers(member, baseAttack) +
                    " baseAttack=" + (baseAttack != null) +
                    " canChoose=" + canChoose +
                    " canUse=" + canUse +
                    " canChooseNoCost=" + noCost +
                    " canTargetBeast=" + canTarget;
            }));
            string baseAttackApi = string.Join("; ", party.Members[0].Abilities.GetType()
                .GetMethods(System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.Instance)
                .Where(method => method.Name.Contains("BaseAttack") ||
                    method.Name.Contains("Ability"))
                .Select(method => method.ToString())
                .Distinct().Take(24));
            Assert.That(party.ReadyBaseAttackerIndex, Is.GreaterThanOrEqualTo(0),
                "A saved ORK player combatant must have a selectable base attack on its turn. " +
                attackAvailability + " | public ORK API: " + baseAttackApi +
                " | current base attack: " +
                DescribeBaseAttackState(party.Members[0].Abilities.GetCurrentBaseAttack()));
            Assert.That(attackButton.interactable, Is.True,
                "The real UGUI action must enable only for the current ORK attack chooser.");
            // Read the actual live HUD *before* the queued team attacks resolve.
            // A turn indicator correctly disappears once the beast is defeated.
            yield return null;
            var battleHud = GameObject.Find("EchoWell ORK battle HUD");
            Assert.That(battleHud, Is.Not.Null,
                "The battle should have a player-visible status HUD.");
            var battleReadout = GameObject.Find("EchoWell ORK battle readout")?.GetComponent<Text>();
            Assert.That(battleReadout, Is.Not.Null);
            Assert.That(battleReadout.text, Does.Contain("Rescuer 1  HP " +
                party.Members[0].Status[1].GetValue()));
            Assert.That(battleReadout.text, Does.Contain("Beast  HP " +
                party.Beast.Status[1].GetValue()));
            Assert.That(battleReadout.text, Does.Contain("< TURN"),
                "The active ORK chooser must be visible before attacks execute.");
            Assert.That(battleReadout.raycastTarget, Is.False);
            Assert.That(battleReadout.enabled, Is.False,
                "The multi-line readout is not drawn; compact cards show the roster.");
            var cards = battleHud.GetComponentsInChildren<Outline>(false)
                .Where(outline => outline.gameObject.name.StartsWith("EchoWell ORK status card"))
                .Select(outline => (RectTransform)outline.transform).ToArray();
            Assert.That(cards.Length, Is.GreaterThanOrEqualTo(2),
                "Every live rescuer and the beast get a status card.");
            Assert.That(cards.Any(card => card.GetComponentsInChildren<Text>()
                    .Any(label => label.text == RpgUiLocalization.Get("battle.rescuer") + " 1")), Is.True);
            Assert.That(cards.Any(card => card.pivot.x == 1f && card.GetComponentsInChildren<Text>()
                    .Any(label => label.text == RpgUiLocalization.Get("battle.beast"))), Is.True,
                "The beast's card sits in the top-right corner.");
            Assert.That(cards.Any(card => card.GetComponentsInChildren<Text>()
                    .Any(label => label.text.Length > 0 && RpgUiLocalization.Get("battle.turn").Contains(label.text))),
                Is.True, "The current ORK chooser's card is tagged.");
            Assert.That(battleHud.GetComponent<GraphicRaycaster>(), Is.Null,
                "A status-only overlay cannot intercept ORK input.");
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            yield return null;
            Assert.That(battleReadout.text, Does.Contain("救援队员 1  生命 " +
                party.Members[0].Status[1].GetValue()));
            Assert.That(battleReadout.text, Does.Contain("野兽  生命 " +
                party.Beast.Status[1].GetValue()));
            Assert.That(battleReadout.text, Does.Not.Contain(
                RpgUiLocalization.Get("battle.menu_pending")),
                "A ready ORK base attack must not display the unavailable-attack message.");
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            yield return null;
            Assert.That(battleReadout.text, Does.Contain("Rescuer 1  HP " +
                party.Members[0].Status[1].GetValue()));
            float beastHpBeforeAttack = party.Beast.Status[1].GetValue();
            var attackUser = party.Members[party.ReadyBaseAttackerIndex];
            var attackSetting = attackUser.Abilities.GetCurrentBaseAttack().Setting;
            var prototypeDefault = ORK.Abilities.Get(0);
            Assert.That(attackSetting, Is.Not.SameAs(prototypeDefault));
            Assert.That(prototypeDefault.GetLevel(1).active, Is.Null,
                "Entering EchoWell must leave the original placeholder ability untouched.");
            Assert.That(ORK.Abilities.Get(attackSetting.GUID), Is.SameAs(attackSetting));
            Assert.That(ORK.Combatants.Get(attackUser.Setting.GUID), Is.SameAs(attackUser.Setting));
            var configuredAttack = attackSetting.GetLevel(1).active;
            var configuredTarget = configuredAttack.targetChange[0];
            var configuredStatusChange = configuredTarget.change[0].settings;
            string damagePipelineSnapshot =
                "targetChangeEligible=" + configuredTarget.CanUse(attackUser, party.Beast) +
                " activeHitChance=" + DescribeConfigObject(configuredAttack.hitChance) +
                " statusChange=" + DescribeConfigObject(configuredStatusChange) +
                " targetChange=" + DescribeConfigObject(configuredTarget) +
                " battleAnimation=" + DescribeConfigObject(configuredAttack.battleAnimation) +
                " systemSchematics=" + DescribeConfigObject(configuredAttack.systemActionSchematics);
            var gateAction = GameObject.Find("EchoWell Battle Gate button")?.GetComponent<Button>();
            var guardAction = GameObject.Find("EchoWell Guard button")?.GetComponent<Button>();
            Assert.That(gateAction, Is.Not.Null);
            Assert.That(guardAction, Is.Not.Null);
            Assert.That(trial.GateOpen, Is.False);
            Assert.That(party.ChoosingRescuerIndex, Is.EqualTo(0));
            Assert.That(gateAction.interactable, Is.True,
                "The rescuer next to the latch can spend the turn opening it.");
            // Probe real 2D plank physics while the ORK encounter owns
            // placement, BEFORE committing the gate action. ORK resolves
            // queued actions only after the rest of the party chooses;
            // requiring GateOpen before Guard/Attack deadlocks the test.
            // Moving the leader after queueing Gate also invalidates the
            // recorded ORK action's physical reach at calculation time.
            Assert.That(trial.DirectCombatStarted, Is.True);
            Assert.That(EchoWellTrial.ShouldRecoverFromLowerPlank(
                true, true, EchoWellTrial.LowerBoardPosition), Is.False,
                "Even an opened gate cannot make exploration physics teleport an ORK combatant.");
            Assert.That(EchoWellTrial.ShouldRecoverFromLowerPlank(
                false, true, EchoWellTrial.LowerBoardPosition), Is.True,
                "The original weak-plank consequence must remain active outside ORK battle.");
            Assert.That(EchoWellTrial.ShouldRecoverFromLowerPlank(
                false, false, EchoWellTrial.LowerBoardPosition), Is.False,
                "The locked gate must still protect the unopened lower route.");
            Assert.That(trial.LowerPlankBroken, Is.False);
            Vector2 battleLeaderPosition = leaderBody.position;
            leaderBody.position = EchoWellTrial.LowerBoardPosition;
            Physics2D.SyncTransforms();
            yield return null;
            Assert.That(Vector2.Distance(trial.PlayerPosition,
                EchoWellTrial.LowerBoardPosition), Is.LessThan(0.03f),
                "Exploration plank recovery must not override ORK-owned combatant positioning.");
            Assert.That(trial.LowerPlankBroken, Is.False,
                "Combat movement must not silently trigger a second exploration plank outcome.");
            leaderBody.position = battleLeaderPosition;
            Physics2D.SyncTransforms();
            yield return null;
            Assert.That(trial.AtGatePanel, Is.True,
                "Restore the real rescuer to the latch before committing ORK's gate action.");
            // Physics.SyncTransforms updates the 2D body immediately, but the
            // ORK chooser and the battle HUD refresh on their own frame. Do not
            // assume the Gate button has republished its ORK eligibility in
            // the same frame as restoring the rigidbody from the plank probe.
            float restoredGateDeadline = Time.realtimeSinceStartup + 2f;
            while (!gateAction.interactable && Time.realtimeSinceStartup < restoredGateDeadline)
                yield return null;
            Assert.That(gateAction.interactable, Is.True,
                "The restored latch action must become a legal ORK turn choice after refresh.");
            gateAction.onClick.Invoke();

            float choiceDeadline = Time.realtimeSinceStartup + 6f;
            while (party.ChoosingRescuerIndex <= 0 && Time.realtimeSinceStartup < choiceDeadline)
                yield return null;
            int guardIndex = party.ChoosingRescuerIndex;
            Assert.That(guardIndex, Is.InRange(1, 2));

            // After the real ORK gate interaction spends the leader's turn,
            // the visible world marker must follow the *new* chooser rather
            // than continuing to identify the prior leader at the latch.
            yield return null;
            Assert.That(turnCue.enabled, Is.True,
                "A guard-only turn still needs a visible active-rescuer marker.");
            Assert.That(turnCue.transform.position.x,
                Is.EqualTo(party.Actors[guardIndex].transform.position.x).Within(0.01f));
            Assert.That(turnCue.transform.position.y,
                Is.EqualTo(party.Actors[guardIndex].transform.position.y + 1.12f).Within(0.01f),
                "The marker must follow the actual ORK guard chooser.");
            Assert.That(guardAction.interactable, Is.True);
            Assert.That(gateAction.interactable, Is.False,
                "The latch is already queued or open and cannot consume a second turn.");
            var defenderVisual = party.Actors[guardIndex].GetComponent<SpriteRenderer>();
            Assert.That(defenderVisual, Is.Not.Null);
            Sprite idleBeforeGuard = defenderVisual.sprite;
            guardAction.onClick.Invoke();
            // The UGUI click must be accepted by the real ORK shortcut before
            // presentation changes. Capture immediately; ORK may advance the
            // next turn and clear Defending before any later yield.
            Sprite guardPose = defenderVisual.sprite;
            Assert.That(guardPose, Is.Not.Null);
            Assert.That(guardPose, Is.Not.SameAs(idleBeforeGuard));
            var art = RpgPixelArtManifest.LoadDefault();
            Assert.That(guardPose, Is.SameAs(guardIndex == 1 ? art.RescueRiggerSideBrace : art.S00PlayerHold));
            // The authored guard poses face right before mirroring.
            // During the REAL accepted ORK guard action it must face the
            // living beast, regardless of the follower's last walk heading.
            Assert.That(party.Beast.GameObject, Is.Not.Null);
            float guardThreatX = party.Beast.GameObject.transform.position.x -
                party.Actors[guardIndex].transform.position.x;
            Assert.That(Mathf.Abs(guardThreatX), Is.GreaterThan(0.01f),
                "Guard facing requires a non-overlapping live threat and defender.");
            Assert.That(defenderVisual.flipX, Is.EqualTo(guardThreatX < 0f),
                "The guard shield must face the real ORK enemy, not an earlier walk direction.");

            choiceDeadline = Time.realtimeSinceStartup + 6f;
            while ((party.ReadyBaseAttackerIndex < 0 ||
                    party.ReadyBaseAttackerIndex == guardIndex ||
                    party.ReadyBaseAttackerIndex == 0) && Time.realtimeSinceStartup < choiceDeadline)
                yield return null;
            Assert.That(party.ReadyBaseAttackerIndex, Is.EqualTo(3 - guardIndex),
                "Opening, guarding and attacking must spend three distinct ORK turns.");
            // A completed Guard must also transfer the HUD/world cue to the
            // remaining live ORK attacker, not leave it above the defender.
            yield return null;
            int finishingAttacker = party.ReadyBaseAttackerIndex;
            Assert.That(finishingAttacker, Is.EqualTo(3 - guardIndex));
            Assert.That(turnCue.enabled, Is.True);
            Assert.That(turnCue.transform.position.x,
                Is.EqualTo(party.Actors[finishingAttacker].transform.position.x).Within(0.01f));
            Assert.That(turnCue.transform.position.y,
                Is.EqualTo(party.Actors[finishingAttacker].transform.position.y + 1.12f).Within(0.01f),
                "The turn marker must switch after an ORK-accepted Guard.");
            // Turn progression above demonstrates ORK accepted the command;
            // the shield captured on click does not invent a gameplay status.
            Assert.That(guardPose.rect.size, Is.EqualTo(new Vector2(guardIndex == 1 ? 16f : 24f, 24f)));
            Assert.That(guardPose.pixelsPerUnit, Is.EqualTo(16f));
            Assert.That(guardPose.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(attackButton.interactable, Is.True);
            attackButton.onClick.Invoke();
            float attackResolutionDeadline = Time.realtimeSinceStartup + 8f;
            while (party.Beast.Status[1].GetValue() >= beastHpBeforeAttack &&
                   !party.Beast.Status.IsDead &&
                   Time.realtimeSinceStartup < attackResolutionDeadline)
                yield return null;
            Assert.That(party.Beast.Status[1].GetValue(), Is.LessThan(beastHpBeforeAttack),
                "A player UGUI click must resolve its target and HP through a real ORK base attack. " +
                "ActiveAbility=" + DescribeActiveAttackSetup(
                    party.Members[0].Abilities.GetCurrentBaseAttack()) +
                " turn=" + party.Members[0].Actions.IsChoosing +
                " battle=" + party.BattleInProgress +
                " pipeline=" + damagePipelineSnapshot);

            var recoilViewField = typeof(EchoWellTrial).GetField("view",
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic);
            Assert.That(recoilViewField, Is.Not.Null);
            object recoilView = recoilViewField.GetValue(trial);
            var recoilBinderField = recoilView.GetType().GetField("beastVisualBinder",
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic);
            Assert.That(recoilBinderField, Is.Not.Null);
            var recoilBinder = recoilBinderField.GetValue(recoilView) as RpgMapActorVisualBinder;
            Assert.That(recoilBinder, Is.Not.Null);
            float recoilDeadline = Time.realtimeSinceStartup + 0.25f;
            while (recoilBinder.CurrentState != RpgActorVisualState.Hit &&
                   Time.realtimeSinceStartup < recoilDeadline)
                yield return null;
            Assert.That(recoilBinder.CurrentState, Is.EqualTo(RpgActorVisualState.Hit),
                "Only the live ORK HP decrease may trigger the beast's recoil pose.");
            RpgPixelArtManifest beastManifest = RpgPixelArtManifest.LoadDefault();
            Assert.That(recoilBinder.SpriteRenderer.sprite, Is.SameAs(beastManifest.EchoWellBeastRecoil));
            EchoWellSmokeHost.Capture(trial, "echo-well-beast-recoil");

            // The queued, player-selected ORK attack has already reduced
            // the beast's real HP. Its configured death check and battle end
            // must now complete naturally; no test-side HP mutation or
            // manual Combatants.EndBattle() may manufacture victory.
            float victoryDeadline = Time.realtimeSinceStartup + 12f;
            while ((!party.Beast.Status.IsDead || !trial.DirectCombatComplete) &&
                   Time.realtimeSinceStartup < victoryDeadline)
                yield return null;
            Assert.That(party.Beast.Status.IsDead, Is.True,
                "The actual ORK attack must resolve the beast's OnMinimum death.");
            Assert.That(trial.DirectCombatComplete, Is.True,
                "The actual ORK battle must end and unlock the route without a test-side EndBattle.");
            Assert.That(party.BattleInProgress, Is.False,
                "The natural ORK attack must release all battle participants.");
            var celebration = RpgLiveCombatVictoryAndLevelUpBannerOverhaul.Instance;
            Assert.That(celebration, Is.Not.Null);
            Assert.That(celebration.IsCelebrationActive, Is.True,
                "The real win transition must start the celebration before the controller yields.");
            float effectDeadline = Time.realtimeSinceStartup + 1.5f;
            while (celebration.CelebrationElapsed < 0.16f && Time.realtimeSinceStartup < effectDeadline)
                yield return null;
            var crown = celebration.transform.Find("VictoryCrownCrest")?.GetComponent<SpriteRenderer>();
            Assert.That(crown, Is.Not.Null);
            Assert.That(crown.enabled && crown.color.a > 0.2f, Is.True,
                "An actual ORK victory must produce a visible crown, without a synthetic trigger.");
            Assert.That(Mathf.Abs(crown.transform.position.x - trial.PlayerActor.position.x), Is.LessThan(0.1f));
            EchoWellSmokeHost.Capture(trial, "echo-well-natural-ork-victory-crown");
            yield return null;
            Assert.That(battleHud.activeInHierarchy, Is.False,
                "The battle-only HUD must disappear after ORK ends the encounter.");
            // The real attack was submitted through a focused UGUI button.
            // When that button is hidden on victory, no stale battle-only
            // selection may capture the next gamepad/keyboard Submit.
            GameObject victoryFocus = EventSystem.current.currentSelectedGameObject;
            Assert.That(victoryFocus == null || victoryFocus.activeInHierarchy, Is.True,
                "ORK victory must not leave EventSystem focused on a hidden button.");
            Assert.That(victoryFocus, Is.Not.SameAs(attackButton.gameObject));
            Assert.That(victoryFocus, Is.Not.SameAs(guardAction.gameObject));
            Assert.That(victoryFocus, Is.Not.SameAs(gateAction.gameObject));
            Assert.That(targetCue.enabled, Is.False,
                "The target cue must vanish on real ORK victory, not linger over the rescue route.");
            Assert.That(turnCue.enabled, Is.False,
                "The active rescuer cue must also disappear on ORK victory.");
            var explorationBackLabel = GameObject.Find("EchoWell Back button")?.GetComponentInChildren<Text>();
            Assert.That(explorationBackLabel, Is.Not.Null);
            Assert.That(explorationBackLabel.text,
                Is.EqualTo(RpgUiLocalization.Get("action.back")),
                "After ORK victory, the same UGUI action must return to its exploration label.");
            // Exploration and battle share the bottom row; the exploration
            // command bar has six 40px slots, the battle bar five 44px ones.
            Assert.That(retreatRect.sizeDelta.y, Is.EqualTo(40f),
                "The reused Retreat button must return to the exploration command bar.");
            Assert.That(retreatRect.anchoredPosition.x,
                Is.Not.EqualTo(attackRect.anchoredPosition.x + 4f * (attackRect.sizeDelta.x + 8f)).Within(0.5f),
                "The reused Retreat button must leave its battle slot.");
            leaderBody.position = new Vector2(-0.55f, 0f);
            Physics2D.SyncTransforms();
            Assert.That(trial.GateOpen, Is.True,
                "The queued battle interaction must open the real gate and survive victory.");

            // Story 003: ORK victory unlocks a physical route, not the rescue
            // outcome. Reuse this already-verified live scene/ORK party rather
            // than starting a duplicate Play Mode fixture for the same fight.
            Assert.That(trial.DirectCombatComplete && !trial.RescueComplete &&
                !trial.SurveyorEscorting, Is.True,
                "Defeating the beast alone must not rescue the surveyor.");
            Assert.That(EchoWellOrkParty.RescueSettled, Is.False);
            Assert.That(party.Members.All(member =>
                member.Status[EchoWellOrkParty.ExperienceStatus].GetValue() == 0), Is.True);
            leaderBody.position = EchoWellTrial.SurveyorPosition;
            Physics2D.SyncTransforms();
            Assert.That(trial.AtSurveyor, Is.True);
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            Assert.That(trial.HasSurveyorClue && !trial.RescueComplete, Is.True,
                "The surveyor's route clue must still be requested by the player.");
            leaderBody.position = EchoWellTrial.UpperBoardPosition;
            Physics2D.SyncTransforms();
            Assert.That(trial.CanSecurePlank, Is.True);
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            Assert.That(trial.PlankSecured && !trial.SurveyorEscorting, Is.True,
                "Bracing the plank alone must not initiate or finish rescue.");
            float escortDeadline = Time.realtimeSinceStartup + 10f;
            while (!trial.CanEscortSurveyor && Time.realtimeSinceStartup < escortDeadline)
                yield return null;
            Assert.That(trial.CanEscortSurveyor, Is.True,
                "The survivor must physically reach the braced upper board.");
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            Assert.That(trial.SurveyorEscorting && !trial.RescueComplete, Is.True,
                "Player action must start escort without rewarding early victory.");

            // Guide the same live surveyor through the actual doorway. No
            // forced NPC teleport, duplicate quest flag or simulated rescue.
            leaderBody.position = new Vector2(0.45f, 0f);
            Physics2D.SyncTransforms();
            escortDeadline = Time.realtimeSinceStartup + 10f;
            while (trial.SurveyorWorldPosition.x > 0.85f &&
                   Time.realtimeSinceStartup < escortDeadline)
                yield return null;
            Assert.That(trial.SurveyorWorldPosition.x, Is.LessThanOrEqualTo(0.85f),
                "The survivor must enter the open gate on his own.");
            leaderBody.position = new Vector2(-0.85f, 0f);
            Physics2D.SyncTransforms();
            escortDeadline = Time.realtimeSinceStartup + 10f;
            while (trial.SurveyorWorldPosition.x > -0.65f &&
                   Time.realtimeSinceStartup < escortDeadline)
                yield return null;
            Assert.That(trial.SurveyorWorldPosition.x, Is.LessThanOrEqualTo(-0.65f),
                "The survivor must cross to the western side of the gate.");
            Assert.That(trial.RescueComplete, Is.False,
                "Crossing the gate cannot substitute for reaching RETREAT.");

            // Keep each leader step close enough for the real distance-based
            // follow AI; a sprint far ahead deliberately causes an escort pause.
            for (float x = -1.55f; x > originalSafePoint.x + 0.5f; x -= 1.25f)
            {
                leaderBody.position = new Vector2(x, originalSafePoint.y);
                Physics2D.SyncTransforms();
                float expectedFollowerX = x + 0.75f;
                escortDeadline = Time.realtimeSinceStartup + 10f;
                while (trial.SurveyorWorldPosition.x > expectedFollowerX &&
                       Time.realtimeSinceStartup < escortDeadline)
                    yield return null;
                Assert.That(trial.SurveyorWorldPosition.x, Is.LessThanOrEqualTo(expectedFollowerX),
                    "The surveyor must follow each real guide position toward safety.");
                // A guide step near RETREAT can already count as arrival
                // when both actors are physically within the safe radius.
                if (Vector2.Distance(leaderBody.position, originalSafePoint) > 1.1f)
                    Assert.That(trial.RescueComplete, Is.False,
                        "A remote escort checkpoint cannot complete the rescue.");
            }
            leaderBody.position = originalSafePoint;
            Physics2D.SyncTransforms();
            escortDeadline = Time.realtimeSinceStartup + 15f;
            while (!trial.RescueComplete && Time.realtimeSinceStartup < escortDeadline)
                yield return null;
            Assert.That(trial.RescueComplete, Is.True,
                "The player and actual survivor must both reach RETREAT.");
            EchoWellTrialTests.AssertRescueReward(party);
            Assert.That(Vector2.Distance(trial.SurveyorWorldPosition, originalSafePoint),
                Is.LessThanOrEqualTo(0.98f));
            Assert.That(trial.DirectCombatComplete, Is.True,
                "Rescue must retain the real ORK combat route's victory.");
            Assert.That(EchoWellBattlePresentationScope.IsRegistered, Is.False,
                "Winning the trial battle must release its Echo Well presentation registration.");
            escortDeadline = Time.realtimeSinceStartup + 10f;
            while (!trial.FalseMarkerCleared && Time.realtimeSinceStartup < escortDeadline)
                yield return null;
            Assert.That(trial.FalseMarkerCleared, Is.True,
                "The saved surveyor must physically remove his misleading marker.");
            LogAssert.Expect(UnityEngine.LogType.Log, "RPG_ROUTE_COST:COMBAT:world=1:turn=3:escort=3");
            Debug.Log("RPG_ROUTE_COST:COMBAT:world=1:turn=3:escort=3");
            LogAssert.Expect(UnityEngine.LogType.Log, "RPG_DIRECT_RESCUE_VALIDATED");
            Debug.Log("RPG_DIRECT_RESCUE_VALIDATED");

            // A defeated ORK battle owns retired combatants. A real Retry
            // reloads the saved EchoWell scene, recreating one fresh group
            // rather than attempting StartGroup on the retired BattleComponent.
            leaderBody.position = originalSafePoint;
            Physics2D.SyncTransforms();
            trial.ApplyInput(Vector2.zero, false, false, true);
            float reloadDeadline = Time.realtimeSinceStartup + 15f;
            while (GameObject.Find("EchoWell signal trial") == root &&
                   Time.realtimeSinceStartup < reloadDeadline)
                yield return null;
            GameObject replayRoot = GameObject.Find("EchoWell signal trial");
            Assert.That(replayRoot, Is.Not.Null, "Retry must load a new saved EchoWell scene.");
            Assert.That(replayRoot, Is.Not.SameAs(root),
                "A completed ORK battle must recreate its scene and combatants before replay.");
            trial = replayRoot.GetComponent<EchoWellTrial>();
            party = replayRoot.GetComponent<EchoWellOrkParty>();
            Assert.That(trial, Is.Not.Null);
            Assert.That(party, Is.Not.Null);
            float replayReadyDeadline = Time.realtimeSinceStartup + 15f;
            while ((!trial.IsReady || !party.IsReady) &&
                   string.IsNullOrEmpty(party.InitializationError) &&
                   Time.realtimeSinceStartup < replayReadyDeadline)
                yield return null;
            Assert.That(trial.IsReady && party.IsReady, Is.True,
                "Replay needs fresh Makinom and ORK registrations: " + party.InitializationError);
            Assert.That(trial.GateOpen, Is.False, "Retry must restore the saved gate state.");
            Assert.That(trial.DirectCombatComplete, Is.False);
            Assert.That(party.Beast.Status.IsDead, Is.False);
            Assert.That(ORK.Control.InBattle, Is.False,
                "The previous ORK battle must release its global control state before retry.");
            leaderBody = party.Leader.GetComponent<Rigidbody2D>();
            Assert.That(leaderBody, Is.Not.Null);
            leaderBody.position = new Vector2(-0.55f, 0f);
            Physics2D.SyncTransforms();
            Assert.That(trial.CanEngageBeast, Is.True);
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            Assert.That(trial.DirectCombatStarted, Is.True);
            float secondBattleDeadline = Time.realtimeSinceStartup + 8f;
            while (ORK.Game.Combatants.GetInBattle().Count < 4 &&
                   Time.realtimeSinceStartup < secondBattleDeadline)
                yield return null;
            Assert.That(ORK.Game.Combatants.GetInBattle().Count, Is.EqualTo(4));
            var retreat = GameObject.Find("EchoWell Back button")?.GetComponent<Button>();
            Assert.That(retreat, Is.Not.Null);
            Assert.That(retreat.gameObject.activeInHierarchy, Is.True);
            Assert.That(EchoWellBattlePresentationScope.IsRegisteredFor(party), Is.True,
                "A replayed trial battle opts in to Echo Well presentation again.");
            retreat.onClick.Invoke(); // The actual player's UGUI action.
            Assert.That(trial.DirectCombatStarted, Is.False,
                "Scene withdrawal must clear Makinom's in-progress combat flag.");
            Assert.That(EchoWellBattlePresentationScope.IsRegistered, Is.False,
                "Withdrawing from the trial battle must end its Echo Well presentation opt-in.");
            float returnDeadline = Time.realtimeSinceStartup + 8f;
            while (SceneManager.GetActiveScene().name != RpgTitleEntrance.BootstrapSceneName &&
                   Time.realtimeSinceStartup < returnDeadline)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name,
                Is.EqualTo(RpgTitleEntrance.BootstrapSceneName));
            Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty,
                "Leaving during a live fight must not strand any ORK battle participants.");
            Assert.That(EchoWellBattlePresentationScope.IsRegistered, Is.False,
                "The Echo Well opt-in must not leak into the next scene.");

            // Next-stage progress handoff: the rescue reward must survive a
            // scene retry, a second ORK battle and an actual Bootstrap return.
            // The entry report may read only the live ORK group/quest: never
            // count the scene replay as another earned reward.
            var progressEntry = Object.FindFirstObjectByType<RpgTitleEntrance>();
            Assert.That(progressEntry, Is.Not.Null);
            progressEntry.RefreshReturnOutcome(true);
            Assert.That(EchoWellOrkParty.RescueSettled, Is.True);
            var returningGroup = ORK.Game.PlayerHandler.GetGroup(0);
            Assert.That(returningGroup, Is.Not.Null);
            var returningMembers = returningGroup.GetGroup();
            Assert.That(returningMembers.Count, Is.EqualTo(3));
            foreach (var member in returningMembers)
                Assert.That(member.Status[EchoWellOrkParty.ExperienceStatus].GetValue(),
                    Is.EqualTo(EchoWellOrkParty.RescueExperience),
                    "Revisiting the rescue must not lose or duplicate ORK experience.");
            string progressLine = RpgUiLocalization.Get("battle.rescuer") +
                " 1-3: 10 / 10 / 10";
            Assert.That(progressEntry.ReturnSummaryText, Does.Contain(progressLine),
                "The Bootstrap must show the actual ORK banked experience for all three rescuers.");
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            progressEntry.RefreshReturnOutcome(true);
            Assert.That(progressEntry.ReturnSummaryText, Does.Contain(
                RpgUiLocalization.Get("battle.rescuer") + " 1-3: 10 / 10 / 10"),
                "A language change must not lose the persistent ORK progress report.");
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);

            LogAssert.Expect(UnityEngine.LogType.Log, "RPG_ORK_BATTLE_VALIDATED");
            Debug.Log("RPG_ORK_BATTLE_VALIDATED");
            LogAssert.NoUnexpectedReceived();
        }

        // Inspect only PUBLIC runtime data of the saved ORK ability on
        // failure. This keeps licensed ORK source out of CI logs and allows
        // configuration/eligibility faults to be distinguished before edits.
        // Inspect the saved ORK combatant state at the actual failing turn.
        // Reflection is read-only and never modifies an ORK action blocker.
        // Read-only ORK configuration snapshot. A selectable attack is not
        // sufficient: a real attack must define ORK target status changes.
        // This helps identify the missing public setting without copying
        // proprietary framework method bodies into CI logs.
        private static string DescribeConfigObject(object value)
        {
            if (value == null) return "null";
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.Instance;
            var parts = value.GetType().GetFields(flags).Take(32).Select(field =>
            {
                object current = field.GetValue(value);
                if (current == null) return field.Name + "=null";
                if (current is System.Collections.ICollection items)
                    return field.Name + "=count:" + items.Count;
                if (current is string || current.GetType().IsPrimitive ||
                    current.GetType().IsEnum)
                    return field.Name + "=" + current;
                return field.Name + "=configured";
            });
            return value.GetType().Name + " {" + string.Join(", ", parts) + "}";
        }

        private static string DescribeActiveAttackSetup(object shortcut)
        {
            if (shortcut == null)
                return "no shortcut";
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance;
            var get = shortcut.GetType().GetMethod("GetActiveLevel", flags);
            object active = null;
            try { active = get?.Invoke(shortcut, null); }
            catch (System.Exception error) { return "GetActiveLevel failed: " + error.GetType().Name; }
            if (active == null)
                return "no active level";
            var members = active.GetType().GetFields(flags)
                .Where(field => !field.IsStatic)
                .Select(field =>
                {
                    string kind = "unreadable";
                    try
                    {
                        object value = field.GetValue(active);
                        kind = value == null ? "null" :
                            value is System.Collections.ICollection collection
                                ? "count=" + collection.Count : "set";
                    }
                    catch (System.Exception error) { kind = error.GetType().Name; }
                    return field.Name + ":" + field.FieldType.Name + "=" + kind;
                }).Take(50);
            return active.GetType().Name + " {" + string.Join(", ", members) + "}";
        }

        private static string DescribeRuntimeActionBlockers(Combatant member, object attack)
        {
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance;
            string ReadFlag(object owner, string name)
            {
                if (owner == null)
                    return "owner missing";
                var type = owner.GetType();
                try
                {
                    var property = type.GetProperty(name, flags);
                    if (property != null && property.GetIndexParameters().Length == 0)
                        return System.Convert.ToString(property.GetValue(owner));
                    var field = type.GetField(name, flags);
                    return field != null ? System.Convert.ToString(field.GetValue(owner))
                        : "not exposed";
                }
                catch (System.Exception error)
                {
                    return error.GetType().Name;
                }
            }
            string activeLevel = "not exposed";
            if (attack != null)
            {
                var method = attack.GetType().GetMethod("GetActiveLevel", flags);
                if (method != null && method.GetParameters().Length == 0)
                {
                    try { activeLevel = (method.Invoke(attack, null) != null).ToString(); }
                    catch (System.Exception error) { activeLevel = error.GetType().Name; }
                }
            }
            return "{BlockActionUse=" + ReadFlag(member.Actions, "BlockActionUse") +
                ", IsChoosing=" + ReadFlag(member.Actions, "IsChoosing") +
                ", InBattle=" + ReadFlag(member.Battle, "InBattle") +
                ", ActiveLevelExists=" + activeLevel + "}";
        }

        private static string DescribeBaseAttackState(object attack)
        {
            if (attack == null)
                return "null";
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public;
            var type = attack.GetType();
            var properties = type.GetProperties(flags)
                .Where(property => property.GetIndexParameters().Length == 0 &&
                    (property.PropertyType.IsPrimitive || property.PropertyType.IsEnum ||
                     property.PropertyType == typeof(string)))
                .Take(32)
                .Select(property =>
                {
                    try { return property.Name + "=" + property.GetValue(attack); }
                    catch (System.Exception) { return property.Name + "=<unreadable>"; }
                });
            var fields = type.GetFields(flags)
                .Where(field => field.FieldType.IsPrimitive || field.FieldType.IsEnum ||
                    field.FieldType == typeof(string))
                .Take(32)
                .Select(field =>
                {
                    try { return field.Name + "=" + field.GetValue(attack); }
                    catch (System.Exception) { return field.Name + "=<unreadable>"; }
                });
            var usefulMethods = type.GetMethods(flags)
                .Where(method => method.Name.Contains("Can") || method.Name.Contains("Use") ||
                    method.Name.Contains("Ability") || method.Name.Contains("Attack"))
                .Select(method => method.ToString()).Distinct().Take(36);
            var useableMethod = type.GetMethods(flags).FirstOrDefault(method =>
                method.Name == "IsUseable" && method.GetParameters().Length == 1 &&
                method.GetParameters()[0].ParameterType.IsEnum);
            var useableStates = useableMethod == null ? "unavailable" :
                string.Join(", ", System.Enum.GetValues(useableMethod.GetParameters()[0].ParameterType)
                    .Cast<object>().Select(option =>
                    {
                        try { return option + "=" + useableMethod.Invoke(attack, new[] { option }); }
                        catch (System.Exception) { return option + "=<unreadable>"; }
                    }));
            return "type=" + type.FullName +
                " useableIn={" + useableStates + "}" +
                " scalarProperties={" + string.Join(", ", properties) +
                "} scalarFields={" + string.Join(", ", fields) +
                "} publicMethods={" + string.Join(", ", usefulMethods) + "}";
        }

        // Keep Unity component lookup outside the large UnityTest iterator.
        // No Unity Object reference is carried across the wait's yield before
        // its components are resolved. This also prevents a stale Bootstrap
        // object from masquerading as the live persisted EchoWell scene.
        private static bool TryFindLiveTrialOwners(
            out GameObject root, out EchoWellOrkParty party, out EchoWellTrial trial)
        {
            root = null;
            party = null;
            trial = null;
            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || !active.isLoaded ||
                active.name != RpgTitleEntrance.SceneName)
                return false;
            foreach (GameObject candidate in active.GetRootGameObjects())
            {
                if (candidate == null || candidate.name != "EchoWell signal trial")
                    continue;
                EchoWellOrkParty liveParty = candidate.GetComponent<EchoWellOrkParty>();
                EchoWellTrial liveTrial = candidate.GetComponent<EchoWellTrial>();
                if (liveParty == null || liveTrial == null)
                    continue;
                root = candidate;
                party = liveParty;
                trial = liveTrial;
                return true;
            }
            return false;
        }

        [UnityTest, Order(20)]
        public IEnumerator BattleBackCancelEventRetreatsAndReleasesOrkParticipants()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworkInitialization();

            var entrance = Object.FindFirstObjectByType<RpgTitleEntrance>();
            Assert.That(entrance != null, Is.True,
                "Battle retreat must enter through Bootstrap's single scene loader.");
            AsyncOperation load = entrance.OpenTrial();
            Assert.That(load, Is.Not.Null);
            while (!load.isDone)
                yield return null;

            GameObject root = null;
            float sceneDeadline = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < sceneDeadline)
            {
                if (SceneManager.GetActiveScene().name == RpgTitleEntrance.SceneName)
                    root = GameObject.Find("EchoWell signal trial");
                if (root != null)
                    break;
                yield return null;
            }
            Assert.That(root != null, Is.True,
                "Battle retreat must enter the saved trial scene before reading its ORK party.");
            var party = root.GetComponent<EchoWellOrkParty>();
            var trial = root.GetComponent<EchoWellTrial>();
            Assert.That(party, Is.Not.Null);
            Assert.That(trial, Is.Not.Null);

            float deadline = Time.realtimeSinceStartup + 12f;
            while ((!party.IsReady || !trial.IsReady) &&
                   string.IsNullOrEmpty(party.InitializationError) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(party.IsReady && trial.IsReady, Is.True,
                "The saved ORK/Makinom rescue scene must initialize: " + party.InitializationError);

            trial.ReadInput = false;
            Rigidbody2D leaderBody = party.Leader.GetComponent<Rigidbody2D>();
            Assert.That(leaderBody, Is.Not.Null);
            leaderBody.position = new Vector2(-0.55f, 0f);
            Physics2D.SyncTransforms();
            Assert.That(trial.CanEngageBeast, Is.True);
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);

            deadline = Time.realtimeSinceStartup + 8f;
            while (ORK.Game.Combatants.GetInBattle().Count < 4 &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(ORK.Game.Combatants.GetInBattle().Count, Is.EqualTo(4));
            Assert.That(trial.DirectCombatStarted, Is.True);
            yield return null; // LateUpdate enters the battle-only action UI.

            var back = GameObject.Find("EchoWell Back button")?.GetComponent<Button>();
            var attack = GameObject.Find("EchoWell Attack button")?.GetComponent<Button>();
            Assert.That(back, Is.Not.Null);
            Assert.That(attack, Is.Not.Null);
            Assert.That(back.gameObject.activeInHierarchy, Is.True);
            Assert.That(back.interactable, Is.True,
                "Retreat must remain a reachable, legal battle action.");
            Assert.That(back.GetComponentInChildren<Text>().text,
                Is.EqualTo(RpgUiLocalization.Get("action.retreat")),
                "Battle Cancel is an explicit ORK encounter withdrawal, not an ambiguous Back.");
            // A newly legal attack becomes the default Submit action, so this
            // regression must not expect Retreat to hold focus forever.
            // Cancel must also work while the legal Attack button is focused.
            float chooseDeadline = Time.realtimeSinceStartup + 6f;
            while (!attack.interactable && Time.realtimeSinceStartup < chooseDeadline)
                yield return null;
            Assert.That(attack.interactable, Is.True,
                "The battle must expose a real ORK attack before testing Cancel.");
            EventSystem events = EventSystem.current;
            Assert.That(events, Is.Not.Null);
            Assert.That(events.currentSelectedGameObject, Is.SameAs(attack.gameObject),
                "A legal attack should be the default Submit focus, not an accidental retreat.");

            // The lead rescuer must show a distinct shield on a REAL ORK
            // guard submission, just as the two companions already do. This
            // tests the shipped battle button, not a manufactured defense flag.
            var guard = GameObject.Find("EchoWell Guard button")?.GetComponent<Button>();
            var leadPixel = GameObject.Find("EchoWell player silhouette")
                ?.GetComponent<SpriteRenderer>();
            Assert.That(guard, Is.Not.Null);
            Assert.That(leadPixel, Is.Not.Null);
            Assert.That(party.ChoosingRescuerIndex, Is.EqualTo(0));
            Assert.That(guard.interactable, Is.True,
                "The first ORK rescuer must have a legal Guard choice.");
            Sprite idleLeader = leadPixel.sprite;
            // Check the 16px leader step pose without spending an ORK turn
            // or modifying the formation used by this guard regression.
            var leaderViewField = typeof(EchoWellTrial).GetField("view",
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic);
            Assert.That(leaderViewField, Is.Not.Null);
            object leaderView = leaderViewField.GetValue(trial);
            Assert.That(leaderView, Is.Not.Null);
            // EchoWellView is intentionally internal to the runtime asmdef:
            // exercise its live presentation through reflection from tests.
            var showLeaderStep = leaderView.GetType().GetMethod("AnimatePlayerBattleStep",
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public);
            Assert.That(showLeaderStep, Is.Not.Null);
            Vector2 originalLeaderPosition = leaderBody.position;
            showLeaderStep.Invoke(leaderView, new object[] { Vector2.left });
            Assert.That(leadPixel.sprite.name, Does.Contain("ferry_guide_walk_"));
            Assert.That(leadPixel.sprite.rect.size, Is.EqualTo(new Vector2(16f, 24f)));
            Assert.That(leadPixel.sprite.pixelsPerUnit, Is.EqualTo(16f));
            Assert.That(leadPixel.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(leadPixel.flipX, Is.True);
            yield return null;
            Assert.That(leadPixel.sprite.name, Does.Contain("ferry_guide_walk_"),
                "Battle LateUpdate must not erase the accepted-step visual immediately.");
            Assert.That((Vector2)leaderBody.position, Is.EqualTo(originalLeaderPosition),
                "The presentation-only step pose must never move an ORK combatant.");
            yield return new WaitForSecondsRealtime(0.50f);
            Assert.That(leadPixel.sprite.name, Does.Not.Contain("ferry_guide_walk_"),
                "The leader battle step pose must expire on unscaled time.");
            guard.onClick.Invoke();
            Assert.That(leadPixel.sprite, Is.Not.SameAs(idleLeader),
                "An ORK-accepted leader Guard must change the actual actor silhouette.");
            Assert.That(leadPixel.sprite.name, Is.EqualTo("s00_player_hold"));
            Assert.That(leadPixel.sprite.rect.size, Is.EqualTo(new Vector2(24f, 24f)));
            Assert.That(leadPixel.sprite.pixelsPerUnit, Is.EqualTo(16f));
            Assert.That(leadPixel.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(leadPixel.transform.localScale, Is.EqualTo(Vector3.one));
            yield return null;
            Assert.That(leadPixel.sprite.name, Is.EqualTo("s00_player_hold"),
                "LateUpdate must not overwrite the accepted shield pose immediately.");
            // ORK can pause the scaled clock while other turns resolve. Guard
            // feedback is only a short pose: the leader cannot remain frozen
            // behind a shield after the accepted ORK turn has moved on.
            yield return new WaitForSecondsRealtime(0.95f);
            Assert.That(leadPixel.sprite, Is.Not.Null);
            Assert.That(leadPixel.sprite.name, Is.Not.EqualTo("s00_player_hold"),
                "The accepted leader Guard pose must expire on unscaled time without " +
                "holding the character in a permanent shield animation.");
            deadline = Time.realtimeSinceStartup + 8f;
            while ((party.ChoosingRescuerIndex == 0 || !attack.interactable) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(party.ChoosingRescuerIndex, Is.InRange(1, 2),
                "Leader Guard must actually consume one ORK turn, not just draw a shield.");
            Assert.That(attack.interactable, Is.True);
            Assert.That(events.currentSelectedGameObject, Is.SameAs(attack.gameObject),
                "The next ORK chooser must keep a legal Submit target.");

            // A second rescuer can preview an eight-pixel step and cancel
            // without spending the movement allowance or primary action.
            int movingRescuer = party.ChoosingRescuerIndex;
            string stepLabel = RpgUiLocalization.Get("battle.move");
            Assert.That(party.BuildBattleReadout(), Does.Contain(stepLabel + " 1/1"),
                "The live chooser should see its one unspent ORK step in the HUD.");
            Vector2 beforeStep = party.Actors[movingRescuer].transform.position;
            Assert.That(party.CanStep(movingRescuer, Vector2.left), Is.True,
                "The westward step from the live guard follow-up must be reachable.");
            Assert.That(party.CanStep(movingRescuer, Vector2.one), Is.False,
                "A diagonal command cannot bypass the one-cardinal-step limit.");
            var moveButton = GameObject.Find("EchoWell Move button")?.GetComponent<Button>();
            // GameObject.Find omits inactive UGUI preview controls. They
            // exist in the same HUD before Move opens; resolve them through
            // their parent Transform so this assertion tests the real UI.
            var westButton = moveButton?.transform.parent
                .Find("EchoWell Move West button")?.GetComponent<Button>();
            var commitMove = moveButton?.transform.parent
                .Find("EchoWell Confirm Move button")?.GetComponent<Button>();
            var cancelMove = moveButton?.transform.parent
                .Find("EchoWell Cancel Move button")?.GetComponent<Button>();
            var stepPreview = GameObject.Find("EchoWell ORK step destination")
                ?.GetComponent<SpriteRenderer>();
            Assert.That(moveButton, Is.Not.Null);
            Assert.That(westButton, Is.Not.Null);
            Assert.That(commitMove, Is.Not.Null);
            Assert.That(cancelMove, Is.Not.Null);
            Assert.That(stepPreview, Is.Not.Null);
            Assert.That(moveButton.interactable, Is.True);
            Assert.That(stepPreview.enabled, Is.False);
            moveButton.onClick.Invoke();
            Assert.That(westButton.gameObject.activeInHierarchy, Is.True);
            Assert.That(commitMove.gameObject.activeInHierarchy, Is.True);
            Assert.That(cancelMove.gameObject.activeInHierarchy, Is.True);
            Assert.That(attack.gameObject.activeInHierarchy, Is.False,
                "Choosing a destination must hide the clickable ORK primary action.");
            Assert.That(guard.gameObject.activeInHierarchy, Is.False);
            Assert.That(back.gameObject.activeInHierarchy, Is.False,
                "Retreat is reached by Cancel after the destination preview closes.");
            Assert.That(moveButton.gameObject.activeInHierarchy, Is.False);
            // Focus navigation alone previews a different legal destination.
            // The first direction is preselected by the modal, but the
            // player must see the westward landing point before pressing Submit.
            events.SetSelectedGameObject(westButton.gameObject);
            yield return null;
            Assert.That(events.currentSelectedGameObject, Is.SameAs(westButton.gameObject));
            Assert.That(stepPreview.enabled, Is.True);
            SpriteRenderer selectedRescuer = party.Actors[movingRescuer]
                .GetComponent<SpriteRenderer>();
            Assert.That(selectedRescuer, Is.Not.Null);
            Assert.That(stepPreview.sprite, Is.SameAs(selectedRescuer.sprite),
                "The uncommitted landing preview must depict the actual ORK rescuer, " +
                "including the third rescuer's distinct hood, not a generic target arrow.");
            Assert.That(stepPreview.sprite.rect.size, Is.EqualTo(new Vector2(16f, 24f)));
            Assert.That(stepPreview.sprite.pixelsPerUnit, Is.EqualTo(16f));
            Assert.That(stepPreview.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(stepPreview.flipX, Is.True,
                "A westward landing preview must face west before the ORK step commits.");
            Assert.That((Vector2)stepPreview.transform.position,
                Is.EqualTo(beforeStep + Vector2.left * EchoWellOrkParty.BattleStepDistance),
                "Gamepad focus must preview a valid step without a first Submit.");
            Assert.That((Vector2)party.Actors[movingRescuer].transform.position, Is.EqualTo(beforeStep),
                "Inspecting a direction cannot move the live ORK combatant.");
            Assert.That(party.BuildBattleReadout(), Does.Contain(stepLabel + " 1/1"),
                "Focus-only movement preview cannot consume the ORK movement budget.");
            westButton.onClick.Invoke();
            Assert.That(stepPreview.enabled, Is.True);
            Assert.That((Vector2)stepPreview.transform.position,
                Is.EqualTo(beforeStep + Vector2.left * EchoWellOrkParty.BattleStepDistance));
            // The actual gamepad Cancel path must exit move preview only,
            // without retreating from ORK combat or spending this actor's step.
            // This guards focus on the hidden-confirmation UGUI overlay; a
            // direct button invocation would bypass the InputSystemUIInputModule.
            Gamepad previewCancelPad = InputSystem.AddDevice<Gamepad>();
            try
            {
                InputSystem.QueueStateEvent(previewCancelPad,
                    new GamepadState().WithButton(GamepadButton.East));
                deadline = Time.realtimeSinceStartup + 2f;
                while (stepPreview.enabled && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(stepPreview.enabled, Is.False,
                    "Gamepad B must close the focused move preview.");
                Assert.That(trial.DirectCombatStarted, Is.True,
                    "Cancel during move preview must not retreat from the ORK encounter.");
            }
            finally
            {
                InputSystem.RemoveDevice(previewCancelPad);
            }
            Assert.That(party.ChoosingRescuerIndex, Is.EqualTo(movingRescuer));
            Assert.That(attack.gameObject.activeInHierarchy, Is.True);
            Assert.That(guard.gameObject.activeInHierarchy, Is.True);
            Assert.That(back.gameObject.activeInHierarchy, Is.True);
            Assert.That(moveButton.gameObject.activeInHierarchy, Is.True);
            Assert.That(events.currentSelectedGameObject, Is.SameAs(moveButton.gameObject),
                "Cancel returns Submit to a live Move target without spending the step.");
            Assert.That((Vector2)party.Actors[movingRescuer].transform.position,
                Is.EqualTo(beforeStep),
                "Cancel cannot secretly move the ORK actor or spend its turn.");
            Assert.That(party.BuildBattleReadout(), Does.Contain(stepLabel + " 1/1"),
                "Cancelling the preview must leave the visible movement budget untouched.");

            // A collider appearing along the sweep must invalidate the step
            // without moving the chooser or spending its allowance.
            var obstruction = new GameObject("Step sweep regression obstruction");
            // The destination was valid when UGUI presented it. A physical
            // blocker appearing between preview and Confirm must be rejected
            // immediately, before LateUpdate refreshes the legal directions.
            moveButton.onClick.Invoke();
            westButton.onClick.Invoke();
            Assert.That(stepPreview.enabled, Is.True);
            obstruction.transform.position = beforeStep + Vector2.left * 0.30f;
            obstruction.AddComponent<BoxCollider2D>().size = Vector2.one * 0.10f;
            Physics2D.SyncTransforms();
            Assert.That(party.CanStep(movingRescuer, Vector2.left), Is.False);
            Assert.That(commitMove.interactable, Is.True,
                "The stale preview is deliberately tested before its next UI refresh.");
            commitMove.onClick.Invoke();
            Assert.That(stepPreview.enabled, Is.False,
                "Rejected movement must immediately remove its now-unsafe world marker.");
            Assert.That(commitMove.gameObject.activeInHierarchy, Is.False,
                "Rejected movement must close the stale Confirm overlay.");
            Assert.That((Vector2)party.Actors[movingRescuer].transform.position, Is.EqualTo(beforeStep));
            Assert.That(party.ChoosingRescuerIndex, Is.EqualTo(movingRescuer));
            Assert.That(attack.interactable, Is.True,
                "Rejected step cannot spend the current ORK primary action.");
            // Both the ORK action adapter and the actual UGUI direction
            // must reject a new collider across the swept step. A failed
            // confirmation cannot spend a turn or consume the movement budget.
            yield return null; // Publish the physics change to the live HUD.
            Assert.That(party.CanStep(movingRescuer, Vector2.left), Is.False);
            Assert.That(party.TryStep(movingRescuer, Vector2.left), Is.False,
                "A blocked move must fail even if gameplay calls TryStep directly.");
            Assert.That((Vector2)party.Actors[movingRescuer].transform.position,
                Is.EqualTo(beforeStep), "A blocked step cannot teleport the ORK actor.");
            Assert.That(party.BuildBattleReadout(), Does.Contain(stepLabel + " 1/1"),
                "Physics-rejected movement must not silently consume the displayed allowance.");
            moveButton.onClick.Invoke();
            Assert.That(westButton.interactable, Is.False,
                "The live movement menu must disable directions blocked by geometry.");
            cancelMove.onClick.Invoke();
            Object.Destroy(obstruction);
            yield return null;
            Assert.That(party.CanStep(movingRescuer, Vector2.left), Is.True,
                "Removing the obstruction must restore the unspent step.");

            moveButton.onClick.Invoke();
            westButton.onClick.Invoke();
            Assert.That(commitMove.interactable, Is.True);
            commitMove.onClick.Invoke();
            Assert.That(attack.gameObject.activeInHierarchy, Is.True);
            Assert.That(moveButton.gameObject.activeInHierarchy, Is.True);
            Assert.That(moveButton.interactable, Is.False);
            Assert.That(events.currentSelectedGameObject, Is.SameAs(attack.gameObject),
                "A confirmed step must immediately restore the still-legal ORK primary action.");
            yield return null;
            Assert.That(party.ChoosingRescuerIndex, Is.EqualTo(movingRescuer),
                "The confirmed step preserves the same rescuer's primary action.");
            Assert.That((Vector2)party.Actors[movingRescuer].transform.position,
                Is.EqualTo(beforeStep + Vector2.left * EchoWellOrkParty.BattleStepDistance),
                "The real actor must arrive at the previewed position.");
            var stepActorSprite = party.Actors[movingRescuer].GetComponent<SpriteRenderer>();
            Assert.That(stepActorSprite, Is.Not.Null);
            var stepArt = RpgPixelArtManifest.LoadDefault();
            Sprite stepPose = movingRescuer == 1 ? stepArt.RescueRiggerWalk1 : stepArt.FerryGuideSideWalk1;
            Assert.That(stepActorSprite.sprite, Is.SameAs(stepPose),
                "A legal companion ORK step must show the existing 16px walk pose, not teleport in idle.");
            Assert.That(stepActorSprite.sprite.rect.size, Is.EqualTo(new Vector2(16f, 24f)));
            Assert.That(stepActorSprite.sprite.pixelsPerUnit, Is.EqualTo(16f));
            Assert.That(stepActorSprite.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(stepActorSprite.flipX, Is.True,
                "The visual step must face west with the actual ORK movement.");
            yield return new WaitForSecondsRealtime(0.46f);
            Assert.That(stepActorSprite.sprite, Is.Not.SameAs(stepPose),
                "Movement feedback must expire without freezing the actor in the walk frame.");
            Assert.That(party.ChoosingRescuerIndex, Is.EqualTo(movingRescuer));
            Assert.That(party.CanStep(movingRescuer, Vector2.left), Is.False,
                "The same ORK turn cannot spend a second step.");
            Assert.That(party.BuildBattleReadout(), Does.Contain(stepLabel + " 0/1"),
                "After an accepted ORK step the HUD must immediately show no movement left.");
            Assert.That(moveButton.interactable, Is.False);
            Assert.That(attack.interactable, Is.True);
            Assert.That(trial.GateOpen, Is.False);
            Assert.That(events.currentSelectedGameObject, Is.SameAs(attack.gameObject));

            // Feed Gamepad B through the live input module. The selected
            // Attack button must receive Cancel without a hierarchy dispatch.
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            try
            {
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.East));
                deadline = Time.realtimeSinceStartup + 2f;
                while (trial != null && trial.DirectCombatStarted && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(trial == null || !trial.DirectCombatStarted, Is.True,
                    "Gamepad B on the focused Attack must start a real ORK retreat.");
            }
            finally
            {
                InputSystem.RemoveDevice(gamepad);
            }

            deadline = Time.realtimeSinceStartup + 8f;
            while (SceneManager.GetActiveScene().name != RpgTitleEntrance.BootstrapSceneName &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name,
                Is.EqualTo(RpgTitleEntrance.BootstrapSceneName));
            Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty,
                "Cancel retreat must release the ORK global battle registry.");
        }

        [UnityTest, Order(30)]
        public IEnumerator BattleStepChangesGateAssignmentFromSameOpening()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return WaitForFrameworkInitialization();

            bool hadFormationPreference = PlayerPrefs.HasKey(OrkPartyBridge.FixedFormationPreferenceKey);
            int previousFormation = PlayerPrefs.GetInt(OrkPartyBridge.FixedFormationPreferenceKey, 0);
            Random.State previousRandomState = Random.state;
            try
            {
                var opening = new Vector2[5];
                var openingHealth = new float[4];
                var fixedPartyHealth = new float[3];
                var mobilePartyHealth = new float[3];

                OrkPartyBridge.SetPreferredFixedFormation(true);
                // Reset Unity's encounter RNG before each replay so the
                // comparison isolates formation choice, not a different
                // random combat sequence.
                Random.InitState(31003);
                yield return CompareGateAssignment(false, opening, openingHealth,
                    resolvedPartyHealth: fixedPartyHealth);

                OrkPartyBridge.SetPreferredFixedFormation(false);
                Random.InitState(31003);
                yield return CompareGateAssignment(true, opening, openingHealth,
                    resolvedPartyHealth: mobilePartyHealth);

                string outcome = "RPG_MODE_HEALTH:" +
                    "fixed_remaining=" + FormatHealth(fixedPartyHealth) +
                    ":step_remaining=" + FormatHealth(mobilePartyHealth) +
                    ":fixed_damage=" + FormatDamage(openingHealth, fixedPartyHealth) +
                    ":step_damage=" + FormatDamage(openingHealth, mobilePartyHealth);
                LogAssert.Expect(UnityEngine.LogType.Log, outcome);
                Debug.Log(outcome);
            }
            finally
            {
                Random.state = previousRandomState;
                if (hadFormationPreference)
                    PlayerPrefs.SetInt(OrkPartyBridge.FixedFormationPreferenceKey, previousFormation);
                else
                    PlayerPrefs.DeleteKey(OrkPartyBridge.FixedFormationPreferenceKey);
                PlayerPrefs.Save();
            }
        }

        // Story 003's fixed-position variant must finish the SAME physical
        // rescue, not stop counting at the ORK battle-victory flag. Keep the
        // historical fixed/mobile gate-assignment comparison unchanged; this
        // separate run starts with a fresh saved Bootstrap and earns its own
        // ORK quest reward after escorting the real survivor to safety.
        [UnityTest, Order(31)]
        public IEnumerator FixedFormationCanFinishRescueAfterThreeOrkActions()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);

            InputTestFixture input = null;
            bool inputReady = false;
            bool hadPreference = PlayerPrefs.HasKey(OrkPartyBridge.FixedFormationPreferenceKey);
            int previousPreference = PlayerPrefs.GetInt(OrkPartyBridge.FixedFormationPreferenceKey, 0);
            try
            {
                // Install the test input runtime before Bootstrap creates its
                // production InputActions and EventSystem UI module.
                input = new InputTestFixture();
                input.Setup();
                inputReady = true;
                Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
                EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/Game/Scenes/Bootstrap.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                yield return WaitForFrameworkInitialization();

                OrkPartyBridge.SetPreferredFixedFormation(true);
                yield return CompareGateAssignment(false, new Vector2[5], new float[4],
                    completeRescue: true, input: input, gamepad: gamepad);
            }
            finally
            {
                if (inputReady && input != null)
                    input.TearDown();
                if (hadPreference)
                    PlayerPrefs.SetInt(OrkPartyBridge.FixedFormationPreferenceKey, previousPreference);
                else
                    PlayerPrefs.DeleteKey(OrkPartyBridge.FixedFormationPreferenceKey);
                PlayerPrefs.Save();
            }
        }

        private static IEnumerator CompareGateAssignment(bool useStep, Vector2[] opening,
            float[] openingHealth, bool completeRescue = false,
            InputTestFixture input = null, Gamepad gamepad = null,
            float[] resolvedPartyHealth = null)
        {
            var entrance = Object.FindFirstObjectByType<RpgTitleEntrance>();
            Assert.That(entrance, Is.Not.Null);
            AsyncOperation load = entrance.OpenTrial();
            Assert.That(load, Is.Not.Null);
            float deadline = Time.realtimeSinceStartup + 12f;
            while (!load.isDone && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(load.isDone, Is.True, "The comparison must enter a fresh EchoWell scene.");

            EchoWellOrkParty party = null;
            EchoWellTrial trial = null;
            deadline = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (TryFindLiveTrialOwners(out _, out party, out trial) && party.IsReady && trial.IsReady)
                    break;
                yield return null;
            }
            Assert.That(party != null && party.IsReady && trial != null && trial.IsReady, Is.True,
                "Both variants must initialize the same live rescue scene.");
            trial.ReadInput = false;

            // Approach the gate at the same point in each run. Followers settle
            // through the normal exploration formation before ORK starts.
            var start = new Vector2(-0.90f, 0f);
            var leaderBody = party.Leader.GetComponent<Rigidbody2D>();
            Vector2 actualSafeStart = leaderBody.position;
            leaderBody.position = start;
            Physics2D.SyncTransforms();
            deadline = Time.realtimeSinceStartup + 6f;
            while (party.Actors.Skip(1).Any(actor => actor.transform.position.x < -1.36f) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            // Allow LateUpdate to finish the last fraction of the formation move.
            yield return null;
            Assert.That(trial.CanEngageBeast, Is.True);
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            Assert.That(trial.DirectCombatStarted, Is.True,
                "Both visits must start a new ORK encounter through the gate.");

            deadline = Time.realtimeSinceStartup + 8f;
            while (party.ChoosingRescuerIndex < 0 && Time.realtimeSinceStartup < deadline)
                yield return null;
            yield return null;
            Assert.That(party.ChoosingRescuerIndex, Is.EqualTo(0));
            Assert.That(trial.GateOpen, Is.False);
            Assert.That(trial.RescueComplete, Is.False);
            Assert.That(party.FixedFormationInBattle, Is.EqualTo(!useStep),
                "The actual ORK fight must latch the selected fixed/mobile rule.");
            Assert.That(party.BuildBattleReadout(), Does.Contain(
                RpgUiLocalization.Get(useStep
                    ? "battle.formation_mobile" : "battle.formation_fixed")));

            if (useStep)
            {
                // A saved or modified physical footprint may be offset from the
                // ORK actor pivot. An apparently legal actor-centre destination
                // must not carry the collider beyond the real arena boundary.
                var offsetProbeCollider = party.Leader.GetComponent<CircleCollider2D>();
                Assert.That(offsetProbeCollider, Is.Not.Null);
                Assert.That(party.CanStep(0, Vector2.right), Is.True,
                    "The baseline eastward step must be physically legal before the offset probe.");
                // The preferred rule belongs to the NEXT encounter, never the
                // current ORK turn. Editing it during battle cannot consume
                // or disable a movement choice already earned in mobile mode.
                try
                {
                    OrkPartyBridge.SetPreferredFixedFormation(true);
                    Assert.That(party.FixedFormationInBattle, Is.False,
                        "A future fixed preference must not switch this live mobile fight.");
                    Assert.That(party.CanStep(0, Vector2.right), Is.True);
                    Assert.That(party.BuildBattleReadout(), Does.Contain(
                        RpgUiLocalization.Get("battle.formation_mobile")));
                }
                finally
                {
                    OrkPartyBridge.SetPreferredFixedFormation(false);
                }
                Vector2 originalColliderOffset = offsetProbeCollider.offset;
                try
                {
                    offsetProbeCollider.offset = new Vector2(8f, 0f);
                    Physics2D.SyncTransforms();
                    Assert.That(party.CanStep(0, Vector2.right), Is.False,
                        "An offset circle beyond the arena must invalidate the real ORK step.");
                    Assert.That(party.TryStep(0, Vector2.right), Is.False,
                        "An illegal offset footprint cannot consume the move allowance.");
                }
                finally
                {
                    offsetProbeCollider.offset = originalColliderOffset;
                    Physics2D.SyncTransforms();
                }
                Assert.That(party.ChoosingRescuerIndex, Is.EqualTo(0));
                Assert.That(party.BuildBattleReadout(),
                    Does.Contain(RpgUiLocalization.Get("battle.move") + " 1/1"),
                    "A rejected offset-collider step must leave the same ORK turn unspent.");
    
            }
            else
            {
                Vector2 beforeFixedStep = party.Actors[0].transform.position;
                // Changing the saved next-encounter preference while the
                // ORK chooser is open must not inject a free step into a
                // fixed-position rescue. Keep this comparison uncontaminated.
                try
                {
                    OrkPartyBridge.SetPreferredFixedFormation(false);
                    Assert.That(party.FixedFormationInBattle, Is.True,
                        "A future mobile preference must not change this fixed ORK fight.");
                    Assert.That(party.CanStep(0, Vector2.right), Is.False);
                    Assert.That(party.BuildBattleReadout(), Does.Contain(
                        RpgUiLocalization.Get("battle.formation_fixed")));
                }
                finally
                {
                    OrkPartyBridge.SetPreferredFixedFormation(true);
                }
                Assert.That(party.CanStep(0, Vector2.right), Is.False,
                    "The true fixed-formation encounter cannot advertise a move.");
                Assert.That(party.TryStep(0, Vector2.right), Is.False,
                    "Even a direct caller cannot move an ORK actor in fixed formation.");
                Assert.That((Vector2)party.Actors[0].transform.position,
                    Is.EqualTo(beforeFixedStep));
                var moveInFixedMode = GameObject.Find("EchoWell Move button")?.GetComponent<Button>();
                Assert.That(moveInFixedMode, Is.Not.Null);
                Assert.That(moveInFixedMode.interactable, Is.False,
                    "The in-battle UGUI Move command must reflect the fixed rule.");
                Assert.That(party.BuildBattleReadout(),
                    Does.Not.Contain(RpgUiLocalization.Get("battle.move") + " 1/1"));
            }

            Vector2[] positions = party.Actors.Select(actor => (Vector2)actor.transform.position)
                .Concat(new[] { trial.BeastPosition, trial.BellPosition }).ToArray();
            float[] health = party.Members.Select(member => (float)member.Status[1].GetValue())
                .Append((float)party.Beast.Status[1].GetValue()).ToArray();
            if (useStep)
            {
                for (int i = 0; i < positions.Length; i++)
                    Assert.That(Vector2.Distance(positions[i], opening[i]), Is.LessThan(0.015f),
                        "The formation, beast and bell must start in the same places.");
                Assert.That(health, Is.EqualTo(openingHealth));
            }
            else
            {
                positions.CopyTo(opening, 0);
                health.CopyTo(openingHealth, 0);
            }

            var gate = GameObject.Find("EchoWell Battle Gate button").GetComponent<Button>();
            var guard = GameObject.Find("EchoWell Guard button").GetComponent<Button>();
            var attack = GameObject.Find("EchoWell Attack button").GetComponent<Button>();
            var gateCue = GameObject.Find("EchoWell ORK legal gate target")
                ?.GetComponent<SpriteRenderer>();
            var gateControl = GameObject.Find("EchoWell gate control");
            Assert.That(gateCue, Is.Not.Null);
            Assert.That(gateControl, Is.Not.Null);
            Assert.That(gateCue.transform.IsChildOf(gateControl.transform), Is.True,
                "The legal-interaction cue must remain attached to the physical gate control.");
            Assert.That(gateCue.sprite.rect.size, Is.EqualTo(new Vector2(16f, 16f)));
            Assert.That(gateCue.sprite.pixelsPerUnit, Is.EqualTo(16f));
            Assert.That(gateCue.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(gateCue.transform.lossyScale.x, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(gateCue.transform.lossyScale.y, Is.EqualTo(1f).Within(0.0001f),
                "The physical gate's nonuniform scale must not distort a 16px icon.");
            Assert.That(Vector2.Distance(gateCue.transform.position,
                gateControl.transform.position + Vector3.up * 0.875f),
                Is.LessThan(0.0001f),
                "The pixel-safe target must still track the real gate control.");
            Assert.That(gate.interactable && guard.interactable, Is.True);
            Assert.That(gateCue.enabled, Is.True,
                "A live ORK chooser in reach must visibly mark the real gate.");
            Button firstAction = useStep ? guard : gate;
            if (gamepad != null)
                yield return SubmitGamepadButton(input, gamepad, firstAction);
            else
                firstAction.onClick.Invoke();

            yield return WaitForNextGateComparisonTurn(party, 0);
            int companion = party.ChoosingRescuerIndex;
            Assert.That(companion, Is.InRange(1, 2));
            if (useStep)
            {
                Assert.That(trial.GateOpen, Is.False);
                Assert.That(party.TryStep(0, Vector2.right), Is.False,
                    "A confirmation from the previous chooser cannot move the current one.");
                Assert.That(gate.interactable, Is.False,
                    "The companion's fixed position cannot reach the closed gate.");
                Assert.That(gateCue.enabled, Is.False,
                    "The gate marker must disappear when the current ORK actor is out of reach.");
                Assert.That(party.CanStep(companion, Vector2.right), Is.True);
                var move = GameObject.Find("EchoWell Move button").GetComponent<Button>();
                Assert.That(move.interactable, Is.True);
                move.onClick.Invoke();
                var east = move.transform.parent.Find("EchoWell Move East button").GetComponent<Button>();
                var confirm = move.transform.parent.Find("EchoWell Confirm Move button").GetComponent<Button>();
                Assert.That(east.interactable, Is.True);
                east.onClick.Invoke();
                Assert.That(confirm.interactable, Is.True);
                EchoWellSmokeHost.Capture(trial, "17-ork-step-gate-preview");
                confirm.onClick.Invoke();
                yield return null;
                Assert.That(party.ChoosingRescuerIndex, Is.EqualTo(companion));
                Assert.That(gate.interactable, Is.True,
                    "The same companion can now use its primary action on the gate.");
                Assert.That(gateCue.enabled, Is.True,
                    "After the accepted ORK step, the physical gate must be marked as usable.");
                EchoWellSmokeHost.Capture(trial, "18-ork-step-companion-gate");
                gate.onClick.Invoke();
            }
            else
            {
                AssertFixedFormationCannotStep(party, companion, "second");
                Assert.That(guard.interactable, Is.True);
                if (gamepad != null)
                    yield return SubmitGamepadButton(input, gamepad, guard);
                else
                    guard.onClick.Invoke();
            }

            yield return WaitForNextGateComparisonTurn(party, companion);
            yield return null; // Publish the resolved gate and live ORK menu.
            Assert.That(gateCue.enabled, Is.False,
                "A resolved gate action or an out-of-range chooser must clear its target cue.");
            Assert.That(party.ChoosingRescuerIndex, Is.EqualTo(3 - companion));
            if (!useStep)
                AssertFixedFormationCannotStep(party, 3 - companion, "third");
            Assert.That(attack.interactable, Is.True);
            if (gamepad != null)
                yield return SubmitGamepadButton(input, gamepad, attack);
            else
                attack.onClick.Invoke();
            deadline = Time.realtimeSinceStartup + 8f;
            while (!trial.DirectCombatComplete && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(trial.DirectCombatComplete, Is.True,
                "Both assignments must win after the same three primary actions.");
            if (resolvedPartyHealth != null)
            {
                Assert.That(resolvedPartyHealth.Length, Is.EqualTo(party.Members.Count));
                for (int i = 0; i < party.Members.Count; i++)
                    resolvedPartyHealth[i] = (float)party.Members[i].Status[1].GetValue();
            }
            // ORK can present the next choice while an earlier action is queued.
            // Inspect the latch after real action resolution, not during selection.
            Assert.That(trial.GateOpen, Is.True,
                "The assigned rescuer's queued action must open the actual gate.");
            Assert.That(trial.RescueComplete, Is.False,
                "The survivor still needs an escort after either gate assignment.");

            string result = useStep
                ? $"RPG_GATE_COMPARISON:STEP:gate={companion + 1}:guard=1:attack={4 - companion}:primary=3:steps=1"
                : $"RPG_GATE_COMPARISON:FIXED:gate=1:guard={companion + 1}:attack={4 - companion}:primary=3:steps=0";
            LogAssert.Expect(UnityEngine.LogType.Log, result);
            Debug.Log(result);
            if (completeRescue)
            {
                Assert.That(useStep, Is.False,
                    "The dedicated full rescue must validate fixed formation.");
                yield return FinishFixedFormationRescue(trial, party, leaderBody, actualSafeStart);
            }

            AsyncOperation returnLoad = trial.ReturnToBootstrap();
            Assert.That(returnLoad, Is.Not.Null);
            deadline = Time.realtimeSinceStartup + 12f;
            while ((!returnLoad.isDone ||
                    SceneManager.GetActiveScene().name != RpgTitleEntrance.BootstrapSceneName) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(returnLoad.isDone, Is.True, "The first route must finish loading Bootstrap before replay.");
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(RpgTitleEntrance.BootstrapSceneName));
            Assert.That(ORK.Game.Combatants.GetInBattle(), Is.Empty);
            Assert.That(ORK.Control.InBattle, Is.False,
                "Returning after victory must release ORK's battle control before replay.");
            yield return null; // Let the new Bootstrap entry initialize before opening the next trial.
        }

        private static string FormatHealth(float[] values) =>
            string.Join("/", values.Select(value =>
                value.ToString("0.##", CultureInfo.InvariantCulture)));

        private static string FormatDamage(float[] opening, float[] ending) =>
            string.Join("/", ending.Select((value, index) =>
                (opening[index] - value).ToString("0.##", CultureInfo.InvariantCulture)));

        private static void AssertFixedFormationCannotStep(OrkPartyBridge party,
            int actorIndex, string turn)
        {
            Assert.That(party.ChoosingRescuerIndex, Is.EqualTo(actorIndex),
                $"The {turn} fixed-formation turn must belong to rescuer {actorIndex + 1}.");
            Vector2 before = party.Actors[actorIndex].transform.position;
            Assert.That(party.CanStep(actorIndex, Vector2.right), Is.False,
                $"Fixed formation must not offer a step to rescuer {actorIndex + 1} on the {turn} turn.");
            Assert.That(party.TryStep(actorIndex, Vector2.right), Is.False,
                $"Fixed formation must reject direct step requests for rescuer {actorIndex + 1} on the {turn} turn.");
            Assert.That((Vector2)party.Actors[actorIndex].transform.position, Is.EqualTo(before),
                $"Rejecting the {turn} step must leave rescuer {actorIndex + 1} in place.");
            var move = GameObject.Find("EchoWell Move button")?.GetComponent<Button>();
            Assert.That(move, Is.Not.Null,
                "The in-battle Move command must remain present in fixed formation.");
            Assert.That(move.interactable, Is.False,
                $"The in-battle Move command must stay disabled on the {turn} turn.");
        }

        private static IEnumerator SubmitGamepadButton(InputTestFixture input,
            Gamepad gamepad, Button button)
        {
            Assert.That(input, Is.Not.Null);
            Assert.That(gamepad, Is.Not.Null);
            Assert.That(gamepad.added, Is.True);
            Assert.That(button, Is.Not.Null);
            Assert.That(button.interactable, Is.True);

            EventSystem events = EventSystem.current;
            Assert.That(events, Is.Not.Null);
            Assert.That(events.GetComponent<InputSystemUIInputModule>(), Is.Not.Null,
                "Fixed formation combat must use the project's New Input System UI module.");
            Assert.That(events.sendNavigationEvents, Is.True,
                "The live battle menu must accept gamepad Submit.");
            events.SetSelectedGameObject(button.gameObject);
            Assert.That(events.currentSelectedGameObject, Is.SameAs(button.gameObject));

            input.Press(gamepad.buttonSouth);
            yield return null;
            input.Release(gamepad.buttonSouth);
            yield return null;
        }

        private static IEnumerator FinishFixedFormationRescue(EchoWellTrial trial,
            EchoWellOrkParty party, Rigidbody2D leaderBody, Vector2 safePoint)
        {
            Assert.That(trial.GateOpen, Is.True);
            Assert.That(trial.DirectCombatComplete, Is.True);
            Assert.That(trial.RescueComplete, Is.False,
                "ORK victory cannot complete the physical escort.");
            Assert.That(EchoWellOrkParty.RescueSettled, Is.False,
                "The separate fixed-formation run must not inherit an already-earned reward.");

            leaderBody.position = EchoWellTrial.SurveyorPosition;
            Physics2D.SyncTransforms();
            Assert.That(trial.AtSurveyor, Is.True);
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            Assert.That(trial.HasSurveyorClue, Is.True);
            leaderBody.position = EchoWellTrial.UpperBoardPosition;
            Physics2D.SyncTransforms();
            Assert.That(trial.CanSecurePlank, Is.True);
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            Assert.That(trial.PlankSecured, Is.True);
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!trial.CanEscortSurveyor && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(trial.CanEscortSurveyor, Is.True,
                "The fixed battle must leave a walkable route for the injured surveyor.");
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            Assert.That(trial.SurveyorEscorting, Is.True);
            Assert.That(trial.RescueComplete, Is.False,
                "Starting escort is not the ORK quest reward.");

            // Reuse the real NPC-following and gate-collision route used by
            // the mobile battle regression: only the battle stance differs.
            leaderBody.position = new Vector2(0.45f, 0f);
            Physics2D.SyncTransforms();
            deadline = Time.realtimeSinceStartup + 10f;
            while (trial.SurveyorWorldPosition.x > 0.85f &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(trial.SurveyorWorldPosition.x, Is.LessThanOrEqualTo(0.85f));
            leaderBody.position = new Vector2(-0.85f, 0f);
            Physics2D.SyncTransforms();
            deadline = Time.realtimeSinceStartup + 10f;
            while (trial.SurveyorWorldPosition.x > -0.65f &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(trial.SurveyorWorldPosition.x, Is.LessThanOrEqualTo(-0.65f));
            Assert.That(trial.RescueComplete, Is.False,
                "Crossing the gate cannot award the rescue before RETREAT.");

            for (float x = -1.55f; x > safePoint.x + 0.5f; x -= 1.25f)
            {
                leaderBody.position = new Vector2(x, safePoint.y);
                Physics2D.SyncTransforms();
                deadline = Time.realtimeSinceStartup + 10f;
                while (trial.SurveyorWorldPosition.x > x + 0.75f &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(trial.SurveyorWorldPosition.x, Is.LessThanOrEqualTo(x + 0.75f),
                    "The survivor must actually follow the fixed party leader.");
            }

            leaderBody.position = safePoint;
            Physics2D.SyncTransforms();
            deadline = Time.realtimeSinceStartup + 15f;
            while (!trial.RescueComplete && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(trial.RescueComplete, Is.True,
                "The live ORK fixed formation must enable a completed rescue.");
            Assert.That(Vector2.Distance(trial.SurveyorWorldPosition, safePoint),
                Is.LessThanOrEqualTo(0.98f));
            Assert.That(trial.DirectCombatComplete, Is.True);
            EchoWellTrialTests.AssertRescueReward(party);
            EchoWellSmokeHost.Capture(trial, "19-fixed-formation-physical-rescue");
            LogAssert.Expect(UnityEngine.LogType.Log, "RPG_FIXED_FORMATION_FULL_RESCUE_VALIDATED");
            Debug.Log("RPG_FIXED_FORMATION_FULL_RESCUE_VALIDATED");
        }

        private static IEnumerator WaitForNextGateComparisonTurn(EchoWellOrkParty party, int previous)
        {
            float deadline = Time.realtimeSinceStartup + 8f;
            while ((party.ChoosingRescuerIndex < 0 || party.ChoosingRescuerIndex == previous) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            yield return null;
        }

        [UnityTest, Order(32)]
        public IEnumerator GamepadSubmitOnTitleDoesNotEnterTrialOrChangeFormation()
        {
            bool hadPreference = PlayerPrefs.HasKey(OrkPartyBridge.FixedFormationPreferenceKey);
            int previousPreference = PlayerPrefs.GetInt(OrkPartyBridge.FixedFormationPreferenceKey, 0);
            InputTestFixture input = null;
            bool inputReady = false;
            Gamepad gamepad = null;
            try
            {
                // The formation preference is a code-level developer setting.
                // A Pad A press is both UI Submit and the Entry/Interact input;
                // on the title it must never enter the trial or flip the mode.
                OrkPartyBridge.SetPreferredFixedFormation(false);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                yield return new EnterPlayMode(expectDomainReload: true);

                // Bootstrap initializes the production InputActions in Awake.
                // Isolate the test input runtime first so queued Pad A state is
                // deterministically delivered to both UGUI Submit and gameplay.
                input = new InputTestFixture();
                input.Setup();
                inputReady = true;
                gamepad = InputSystem.AddDevice<Gamepad>();
                EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/Game/Scenes/Bootstrap.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                yield return WaitForFrameworkInitialization();
                // Let the live Entry owner reconcile any EventSystem that ORK
                // creates after the scene component Awake methods have run.
                yield return null;

                var entrance = Object.FindFirstObjectByType<RpgTitleEntrance>();
                Assert.That(entrance, Is.Not.Null);
                var events = EventSystem.current;
                Assert.That(events, Is.Not.Null);
                Assert.That(events.GetComponent<InputSystemUIInputModule>(), Is.Not.Null,
                    "Entry must use the project-owned New Input System UGUI module after ORK initializes.");
                Assert.That(events.sendNavigationEvents, Is.True,
                    "Visible Entry must accept UGUI navigation and Submit.");
                // The title has no formation toggle and no trial shortcut.
                Assert.That(entrance.GetComponentsInChildren<Button>(true).Any(item =>
                    item.gameObject.name == "EchoWell formation toggle" ||
                    item.gameObject.name == "Enter EchoWell button"), Is.False,
                    "The title must offer neither the formation A/B toggle nor the trial.");

                // Fixed formation stays settable in code for developer runs.
                OrkPartyBridge.SetPreferredFixedFormation(true);
                Assert.That(OrkPartyBridge.PreferredFixedFormation, Is.True,
                    "Code must still be able to choose the fixed formation.");
                Assert.That(entrance.TrialLoadRequested, Is.False,
                    "Choosing a formation must not commit a trial entry.");

                // Pad A with no focused button is only Entry/Interact. It used
                // to load the trial from the title; it must now do nothing.
                events.SetSelectedGameObject(null);
                input.Press(gamepad.buttonSouth);
                float deadline = Time.realtimeSinceStartup + 0.5f;
                while (Time.realtimeSinceStartup < deadline)
                    yield return null;
                input.Release(gamepad.buttonSouth);
                yield return null;
                Assert.That(entrance.TrialLoadRequested, Is.False,
                    "Pad A on the title must not enter the trial.");
                Assert.That(RpgTitleEntrance.RoleEncounterRequested, Is.False);
                Assert.That(SceneManager.GetActiveScene().name,
                    Is.EqualTo(RpgTitleEntrance.BootstrapSceneName));
                Assert.That(OrkPartyBridge.PreferredFixedFormation, Is.True,
                    "Pad A must not change the code-selected formation.");

                OrkPartyBridge.SetPreferredFixedFormation(false);
                Assert.That(OrkPartyBridge.PreferredFixedFormation, Is.False,
                    "Code must still be able to restore the mobile-step preference.");
                Assert.That(SceneManager.GetActiveScene().name,
                    Is.EqualTo(RpgTitleEntrance.BootstrapSceneName));
                Assert.That(entrance.TrialLoadRequested, Is.False);
            }
            finally
            {
                if (inputReady && input != null)
                    input.TearDown();
                if (hadPreference)
                    PlayerPrefs.SetInt(OrkPartyBridge.FixedFormationPreferenceKey, previousPreference);
                else
                    PlayerPrefs.DeleteKey(OrkPartyBridge.FixedFormationPreferenceKey);
                PlayerPrefs.Save();
            }
        }

        private static IEnumerator WaitForFrameworkInitialization()
        {
            double deadline = EditorApplication.timeSinceStartup + 30;
            while ((!Maki.Initialized || !ORK.Initialized) && EditorApplication.timeSinceStartup < deadline)
                yield return null;

            Assert.That(Maki.Initialized, Is.True, "Makinom did not finish loading the saved project.");
            Assert.That(ORK.Initialized, Is.True, "ORK did not initialize from the saved Bootstrap scene.");
        }

        [UnityTearDown]
        public IEnumerator RestoreEditMode()
        {
            if (EditorApplication.isPlaying && ORK.Initialized &&
                ORK.Game.Combatants.GetInBattle().Count > 0)
            {
                ORK.Game.Combatants.EndBattle();
                yield return null;
            }

            if (EditorApplication.isPlaying)
                yield return new ExitPlayMode();
        }
    }
}
