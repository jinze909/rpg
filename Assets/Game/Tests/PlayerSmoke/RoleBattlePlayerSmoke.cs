#if RPG_TEST_PROFILE && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GamingIsLove.Makinom;
using GamingIsLove.ORKFramework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    internal sealed class RoleBattlePlayerSmoke : MonoBehaviour
    {
        private OrkRoleEncounter encounter;
        private Mouse mouse;
        private string prefix;
        private int width, height;
        private float deadline;
        private string stage = "bootstrap";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-rpg-role-battle");
            if (index < 0) return;
            if (index + 1 >= args.Length ||
                !TryReadDimension(args, "-screen-width", out int width) ||
                !TryReadDimension(args, "-screen-height", out int height))
            {
                Fail("Expected an artifact prefix and valid window dimensions.");
                return;
            }
            var root = new GameObject("Role battle Player regression");
            DontDestroyOnLoad(root);
            var smoke = root.AddComponent<RoleBattlePlayerSmoke>();
            smoke.prefix = args[index + 1];
            smoke.width = width;
            smoke.height = height;
            Application.runInBackground = true;
            // Xvfb need not grant foreground focus to the smoke window.
            // Drive its own virtual device in explicit Input System updates.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            Screen.SetResolution(smoke.width, smoke.height, FullScreenMode.Windowed);
            smoke.deadline = Time.realtimeSinceStartup + 75f;
        }

        private static bool TryReadDimension(string[] args, string name, out int dimension)
        {
            dimension = 0;
            int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length &&
                int.TryParse(args[index + 1], out dimension) && dimension > 0;
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup >= deadline)
            {
                enabled = false;
                Fail($"Timed out during {stage}. Threat={encounter?.PendingThreat}, " +
                    $"actor={encounter?.Party?.ChoosingRescuerIndex}, busy={encounter?.IsPresenting}.");
            }
        }

        private IEnumerator Start()
        {
            while (Screen.width != width || Screen.height != height || !Maki.Initialized || !ORK.Initialized)
                yield return null;
            mouse = InputSystem.AddDevice<Mouse>();
            while (EventSystem.current?.currentInputModule == null)
                yield return null;
            // The title offers no trial button; this developer run uses the
            // explicit dev entry (the launcher passes -rpg-dev-trial).
            Require(GameObject.Find("Enter EchoWell button") == null &&
                    GameObject.Find("EchoWell formation toggle") == null,
                "The title must not show the developer trial or formation controls.");
            RequireDevTrialEntry();

            stage = "visible battle entry";
            while ((encounter = FindAnyObjectByType<OrkRoleEncounter>()) == null ||
                !encounter.IsActive || encounter.View == null)
                yield return null;
            Require(encounter.Party.Members.Count == 3 && AllyHealth().All(hp => hp == 16) && EnemyHealth() == 36,
                "The visible entry must start a fresh three-rescuer battle.");
            while (encounter.PendingThreat == OrkRoleEncounter.Threat.Gather)
                yield return UseTurn();

            stage = "unanswered lunge";
            Require(encounter.PendingThreat == OrkRoleEncounter.Threat.Lunge, "Missing first lunge.");
            while (encounter.IsPresenting || encounter.Party.ChoosingRescuerIndex < 0)
                yield return null;
            int threatened = encounter.TargetIndex;
            int[] before = AllyHealth();
            // Allow one complete Update/LateUpdate cycle after the chooser becomes
            // available; the captured frame must still show the same unanswered threat.
            yield return null;
            Require(encounter.PendingThreat == OrkRoleEncounter.Threat.Lunge &&
                    encounter.TargetIndex == threatened && !encounter.IsPresenting,
                "The unanswered lunge changed before the threat frame.");
            if (width <= 360 && height > width)
                AssertPortraitCommandsReadable();
            yield return Frame("threat", validateThreat: threatened);
            stage = "visible player phase after the opening stinger";
            var indicator = RpgBattleTurnIndicatorDirector.Instance;
            Require(indicator != null, "No phase ribbon is registered in the player.");
            while (!indicator.IsIndicatorVisible || indicator.CurrentPhase != BattleTurnPhase.PlayerPhase)
                yield return null;
            AssertPhaseBelowIntent(indicator);
            yield return Frame("player-phase");

            stage = "visible enemy phase while the lunge plays";
            while (encounter.PendingThreat == OrkRoleEncounter.Threat.Lunge)
                yield return UseTurn();
            Require(encounter.PendingThreat == OrkRoleEncounter.Threat.Howl, "Lunge never resolved into a howl.");
            int[] wounded = AllyHealth();
            Require((uint)threatened < (uint)wounded.Length, "Lunge had no live allied target.");
            for (int i = 0; i < wounded.Length; i++)
                Require(wounded[i] == before[i] - (i == threatened ? 8 : 0),
                    $"Lunge on slot {threatened}, slot {i} HP {before[i]} -> {wounded[i]}.");
            Debug.Log($"Role battle lunge: slot {threatened} HP {before[threatened]} -> {wounded[threatened]}.");
            yield return Frame("wounded");
            var sparks = RpgCombatHitSparkDirector.Instance;
            Require(sparks != null && sparks.IsOverlayActive && sparks.ActiveSparkCount > 0,
                "An actual lunge hit did not emit a visible spark burst.");
            while (!indicator.IsIndicatorVisible || indicator.CurrentPhase != BattleTurnPhase.EnemyPhase)
                yield return null;
            AssertPhaseBelowIntent(indicator);
            yield return Frame("enemy-phase");

            stage = "muffled howl";
            bool sawInterruption = false;
            while (encounter.PendingThreat == OrkRoleEncounter.Threat.Howl)
            {
                yield return UseTurn();
                if (encounter.IsInterrupted && !sawInterruption)
                {
                    yield return Frame("interrupted");
                    sawInterruption = true;
                }
            }
            Require(sawInterruption && encounter.IsExposed && wounded.SequenceEqual(AllyHealth()),
                "Muffling the howl must preserve each ally's ORK HP and open a counterattack.");

            stage = "breaker counterattack";
            while (encounter.Party.ChoosingRescuerIndex != 1 || encounter.IsPresenting ||
                !encounter.View.PrimaryButton.IsInteractable())
                yield return UseTurn();
            int previous = EnemyHealth();
            Require(encounter.IsExposed && previous >= 10, "Missing full punish window.");
            string commandCaption = encounter.View.PrimaryButton.GetComponentInChildren<Text>().text;
            yield return Click(encounter.View.PrimaryButton);
            var callout = RpgBattleActionBannerDirector.Instance;
            Require(callout != null && callout.IsBannerVisible && callout.CurrentLabelText == commandCaption,
                "The accepted heavy strike must show its actual localized button name.");
            Require(!encounter.Choose(0), "A repeated command during the same exchange must be rejected.");
            while (callout.IsBannerVisible && callout.CurrentAlpha < 0.85f)
                yield return null;
            AssertCalloutBelowCombatHud(callout, indicator);
            yield return Frame("accepted-heavy-strike");
            Debug.Log($"RPG_ROLE_ACTION_CALLOUT_VALIDATED {width}x{height} {commandCaption}");
            // In ORK classic turn mode, the role bonus lands immediately while
            // the queued base attack resolves once the remaining non-damaging
            // rescuer (support, slot 2) submits their turn to finish the round.
            while (previous - EnemyHealth() < 10)
            {
                if (encounter.Party.ChoosingRescuerIndex == 2 && !encounter.IsPresenting)
                    yield return UseTurn();
                else
                    yield return null;
            }
            int damage = previous - EnemyHealth();
            Require(!encounter.IsExposed && damage >= 10,
                $"Breaker's single heavy dealt {damage} HP or left the opening unspent.");
            yield return Frame("punish");
            stage = "retreat to the visible entry";
            while (!encounter.View.RetreatButton.IsInteractable()) yield return null;
            yield return Click(encounter.View.RetreatButton);
            Require(!callout.IsBannerVisible, "A retreat must clear the encounter callout.");
            while (SceneManager.GetActiveScene().name != RpgTitleEntrance.BootstrapSceneName)
                yield return null;
            Debug.Log($"RPG_ROLE_BATTLE_VALIDATED {width}x{height} lungeDamage={before[threatened] - wounded[threatened]} " +
                $"cancelledHowlDamage=0 singleHeavyDamage={damage}");
            if (width == 320 && height == 800)
            {
                // Separate fresh encounter: preserve the full original test
                // and reach critical HP using only player-visible commands.
                deadline = Time.realtimeSinceStartup + 60f;
                yield return VerifyCriticalHpWarning();
            }
            Application.Quit(0);
        }

        private IEnumerator VerifyCriticalHpWarning()
        {
            stage = "critical HP battle entry";
            Button entry = null;
            string blocker = "the entry scene has not rendered";
            float entryDeadline = Time.realtimeSinceStartup + 12f;
            // Scene load and Button.interactable do not establish that the
            // title can receive a pointer. Wait for the story button's actual
            // top raycast before using the dev entry again; do not enter
            // through a blocking overlay.
            while (Time.realtimeSinceStartup < entryDeadline)
            {
                entry = GameObject.Find("S00 Whitewater prologue button")?.GetComponent<Button>();
                if (CanRaycastEntryButton(entry, out blocker))
                    break;
                yield return null;
            }
            if (!CanRaycastEntryButton(entry, out blocker))
            {
                yield return Frame("critical-hp-entry-blocked");
                Fail("The returned title never became clickable: " + blocker);
                yield break;
            }
            RequireDevTrialEntry();
            while ((encounter = FindAnyObjectByType<OrkRoleEncounter>()) == null ||
                !encounter.IsActive || encounter.View == null)
                yield return null;

            var warning = FindAnyObjectByType<RpgLiveLowHpEdgePulseWarningOverhaul>();
            Require(warning != null && !warning.IsWarningActive && AllyHealth().All(hp => hp == 16),
                "A fresh role battle must not start with a stale critical-HP warning.");

            var healEffects = FindAnyObjectByType<RpgLiveCombatHealAndBuffAuraOverhaul>();
            Require(healEffects != null && healEffects.ActiveBurstCount == 0,
                "A fresh role battle must not show a leftover support aura.");
            bool observedRecoveryAura = false;
            stage = "critical HP natural attack sequence";
            int lungesResolved = 0;
            while (lungesResolved < 2)
            {
                if (!encounter.IsActive)
                {
                    Fail("Battle ended before the real critical-HP route.");
                    yield break;
                }
                var previousThreat = encounter.PendingThreat;
                if (encounter.IsPresenting || encounter.Party.ChoosingRescuerIndex < 0)
                    yield return null;
                else
                {
                    int slot = encounter.Party.ChoosingRescuerIndex;
                    // Let the howl land, and leave both lunges uncovered.
                    // Support uses the real Bandage button (Muffle is not
                    // selectable during a lunge). It heals the weakest
                    // member, not the different target of the second lunge.
                    bool secondary = slot == 2;
                    Button action = secondary ? encounter.View.SecondaryButton : encounter.View.PrimaryButton;
                    if (action.IsInteractable())
                    {
                        int[] beforeRecovery = secondary ? AllyHealth() : null;
                        yield return Click(action);
                        if (beforeRecovery != null && !observedRecoveryAura)
                        {
                            int[] afterRecovery = AllyHealth();
                            for (int i = 0; i < beforeRecovery.Length; i++)
                            {
                                if (afterRecovery[i] <= beforeRecovery[i])
                                    continue;

                                var recoveredActor = encounter.Party.Members[i].GameObject;
                                Require(recoveredActor != null && healEffects.ActiveBurstCount > 0,
                                    "Committed Bandage restored ORK health without an active support aura.");
                                Vector3 recipient = recoveredActor.transform.position;
                                var auraRenderers = healEffects.GetComponentsInChildren<SpriteRenderer>(true);
                                var rings = auraRenderers.Where(sr => sr.gameObject.name == "SanctuaryRing").ToArray();
                                bool RingAtRecipientIsVisible() => rings.Any(sr =>
                                    sr != null && sr.gameObject.activeInHierarchy && sr.enabled &&
                                    sr.color.a >= 0.20f &&
                                    Mathf.Abs(sr.transform.position.x - recipient.x) < 0.12f &&
                                    Mathf.Abs(sr.transform.position.y - recipient.y) < 0.8f);
                                // A real burst starts with zero opacity and fades in.
                                // Require a visible frame before half its lifetime.
                                float fadeDeadline = Time.realtimeSinceStartup + 0.35f;
                                while (!RingAtRecipientIsVisible() && Time.realtimeSinceStartup < fadeDeadline &&
                                    encounter.IsActive && healEffects.ActiveBurstCount > 0)
                                    yield return null;
                                bool matched = RingAtRecipientIsVisible();
                                if (!matched)
                                {
                                    // Keep the failing frame and actual renderer state; don't bless
                                    // a green health popup or an aura at a different party member.
                                    yield return Frame("bandage-aura-recipient-mismatch");
                                    string state = string.Join("; ", auraRenderers.Select(sr =>
                                        $"{sr.gameObject.name} world={sr.transform.position:F3} alpha={sr.color.a:F3} " +
                                        $"enabled={sr.enabled} active={sr.gameObject.activeInHierarchy} " +
                                        $"sorting={sr.sortingLayerID}/{sr.sortingOrder}"));
                                    Fail($"The active Bandage aura must be rendered at recovered member {i} " +
                                        $"world={recipient:F3} HP {beforeRecovery[i]}->{afterRecovery[i]}; renderers: {state}");
                                    yield break;
                                }
                                yield return Frame("bandage-aura");
                                observedRecoveryAura = true;
                                Debug.Log($"RPG_ROLE_BANDAGE_AURA_VALIDATED {width}x{height} {beforeRecovery[i]}->{afterRecovery[i]}");
                                break;
                            }
                        }
                    }
                    else
                        yield return null;
                }
                if (previousThreat == OrkRoleEncounter.Threat.Lunge &&
                    encounter.PendingThreat == OrkRoleEncounter.Threat.Howl)
                    lungesResolved++;
            }

            yield return null;
            Require(observedRecoveryAura, "The player-driven route never verified the aura of a committed Bandage.");
            Require(AllyHealth().Min() == 4 && warning.IsWarningActive &&
                    Mathf.Abs(warning.CurrentHpRatio - 0.25f) < 0.001f,
                $"Two uncovered lunges with an uncancelled howl must reach 4/16; actual allied HP: {string.Join(",", AllyHealth())}.");
            yield return Frame("critical-hp");
            while (!encounter.View.RetreatButton.IsInteractable())
                yield return null;
            yield return Click(encounter.View.RetreatButton);
            while (SceneManager.GetActiveScene().name != RpgTitleEntrance.BootstrapSceneName)
                yield return null;
            Require(!warning.IsWarningActive, "The critical warning must clear on retreat.");
            Require(healEffects.ActiveBurstCount == 0, "A support aura must not survive retreat.");
            Debug.Log("RPG_ROLE_CRITICAL_HP_PRESENTATION_VALIDATED 320x800 4/16");
        }

        private void RequireDevTrialEntry()
        {
            var entrance = FindAnyObjectByType<RpgTitleEntrance>();
            Require(entrance != null && RpgDevTrialEntry.DevTrialEntryEnabled,
                "The Player regression must enable the explicit dev trial entry.");
            Require(entrance.OpenDevTrial() != null && RpgDevTrialEntry.RoleEncounterRequested,
                "The dev entry must request the role encounter at " + stage);
        }

        private static bool CanRaycastEntryButton(Button button, out string blocker)
        {
            blocker = "missing button or live input module";
            var system = EventSystem.current;
            if (button == null || !button.IsInteractable() ||
                !(system?.currentInputModule is InputSystemUIInputModule))
                return false;
            Canvas.ForceUpdateCanvases();
            if (!FitScreen((RectTransform)button.transform, out var rect))
            {
                blocker = "the entry control is outside the viewport";
                return false;
            }
            var hits = new List<RaycastResult>();
            system.RaycastAll(new PointerEventData(system) { position = rect.center }, hits);
            if (hits.Count == 0)
            {
                blocker = "no raycast target at the visible entry center";
                return false;
            }
            blocker = hits[0].gameObject.name;
            return hits[0].gameObject.GetComponentInParent<Button>() == button;
        }

        // Vanguard and breaker attack; support muffles the howl or bandages
        // before it. The test leaves the first lunge uncovered and unopposed.
        private IEnumerator UseTurn()
        {
            if (!encounter.IsActive)
                Fail("Battle ended while waiting for " + stage);
            if (encounter.IsPresenting || encounter.Party.ChoosingRescuerIndex < 0)
            {
                yield return null;
                yield break;
            }
            Button command = encounter.CanChoose(0) ? encounter.View.PrimaryButton : encounter.View.SecondaryButton;
            if (command.IsInteractable())
                yield return Click(command);
            else
                yield return null;
        }

        private void AssertPhaseBelowIntent(RpgBattleTurnIndicatorDirector indicator)
        {
            var badge = indicator.IndicatorCanvas.transform.Find("BattleTurnIndicatorPanel") as RectTransform;
            var intent = encounter.View.Canvas.transform.Find("Enemy intent") as RectTransform;
            Require(badge != null && intent != null, "Missing phase badge or enemy-intent bar.");
            var corners = new Vector3[4];
            intent.GetWorldCorners(corners);
            float intentBottom = RectTransformUtility.WorldToScreenPoint(null, corners[0]).y;
            badge.GetWorldCorners(corners);
            Vector2 lowerLeft = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
            Vector2 upperRight = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            Require(lowerLeft.x >= 0f && lowerLeft.y >= 0f &&
                    upperRight.x <= Screen.width && upperRight.y < intentBottom,
                "The phase badge must be fully visible below, not inside, enemy intent.");
        }

        private void AssertPortraitCommandsReadable()
        {
            Canvas.ForceUpdateCanvases();
            foreach (Button button in new[] { encounter.View.PrimaryButton, encounter.View.SecondaryButton,
                encounter.View.RetreatButton })
            {
                Require(FitScreen((RectTransform)button.transform, out Rect bounds) && bounds.height >= 24f,
                    "Portrait battle commands need at least 24 visible pixels of pointer target height.");
                Text label = button.GetComponentInChildren<Text>();
                Require(label != null && label.fontSize * encounter.View.Canvas.scaleFactor >= 10f,
                    "Portrait battle commands require a readable physical font size.");
            }
            var intent = encounter.View.Canvas.transform.Find("Enemy intent");
            Require(intent != null, "Missing the actual portrait enemy header.");
            var enemyReadouts = intent.GetComponentsInChildren<Text>();
            Require(enemyReadouts.Length >= 2, "The enemy heading and health readout must be present.");
            foreach (Text label in enemyReadouts)
                AssertPortraitBestFitUsesScaledSize(label);
            AssertPortraitBestFitUsesScaledSize(encounter.View.ExchangeLabel);
            Debug.Log("RPG_ROLE_PORTRAIT_COMMANDS_READABLE");
            Debug.Log("RPG_ROLE_PORTRAIT_READOUTS_READABLE");
        }

        private void AssertPortraitBestFitUsesScaledSize(Text label)
        {
            Require(label != null && label.resizeTextForBestFit && label.resizeTextMaxSize == label.fontSize &&
                    label.resizeTextMaxSize * encounter.View.Canvas.scaleFactor >= 9.9f,
                "The real portrait readout must not remain capped at its landscape font size.");
        }

        private void AssertRenderedPortraitExchange(string frame)
        {
            Text label = encounter.View.ExchangeLabel;
            Require(label != null && !string.IsNullOrWhiteSpace(label.text),
                $"Missing the live combat feedback at {frame}.");
            if (label == null) return;
            var actual = label.cachedTextGenerator;
            int size = actual.fontSizeUsedForBestFit;
            int visible = actual.characterCountVisible;
            Require(size >= 12 && visible > 0,
                $"Combat feedback at {frame} rendered at {size}px with {visible} visible characters, expected 12px or more.");
            Require(actual.lineCount >= 1 && actual.lineCount <= 2,
                $"Combat feedback at {frame} used {actual.lineCount} lines, expected at most two.");
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            Require(settings.scaleFactor > 0f && size > 0, $"Invalid text scale for combat feedback at {frame}.");
            if (settings.scaleFactor <= 0f || size <= 0) return;
            settings.resizeTextForBestFit = false;
            settings.fontSize = Mathf.RoundToInt(size / settings.scaleFactor);
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            using (var full = new TextGenerator())
            {
                Require(full.Populate(RpgCjkText.DrawnTextOf(label), settings) && full.characterCountVisible == visible,
                    $"Combat feedback at {frame} was clipped: {visible}/{full.characterCountVisible} characters.");
            }
            Require(FitScreen(label.rectTransform, out Rect labelBounds), $"Combat feedback left the viewport at {frame}.");
            var bottom = (RectTransform)label.transform.parent;
            Require(FitScreen(bottom, out Rect panelBounds) && labelBounds.yMax <= panelBounds.yMax + 1f &&
                    panelBounds.yMax <= Camera.main.pixelRect.yMin + 1f,
                $"Combat feedback or its panel crossed the real arena boundary at {frame}.");
            Debug.Log($"RPG_ROLE_PORTRAIT_EXCHANGE_RENDERED {frame} size={size} lines={actual.lineCount} chars={visible}");
        }

        private void AssertCalloutBelowCombatHud(RpgBattleActionBannerDirector callout,
            RpgBattleTurnIndicatorDirector indicator)
        {
            var intent = encounter.View.Canvas.transform.Find("Enemy intent") as RectTransform;
            Require(intent != null && callout.IsBannerVisible,
                "The accepted action callout expired before its captured frame.");
            var corners = new Vector3[4];
            intent.GetWorldCorners(corners);
            float intentBottom = RectTransformUtility.WorldToScreenPoint(null, corners[0]).y;
            callout.BannerRect.GetWorldCorners(corners);
            Vector2 lowerLeft = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
            Vector2 upperRight = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            Require(lowerLeft.x >= 0f && lowerLeft.y >= 0f && upperRight.x <= Screen.width &&
                    upperRight.y <= intentBottom - 34f,
                "The action callout must remain fully visible below the enemy intent and phase strip.");
            if (indicator.IsIndicatorVisible)
            {
                var badge = indicator.IndicatorCanvas.transform.Find("BattleTurnIndicatorPanel") as RectTransform;
                Require(badge != null, "The visible phase indicator must have a panel.");
                badge.GetWorldCorners(corners);
                Require(upperRight.y < RectTransformUtility.WorldToScreenPoint(null, corners[0]).y,
                    "The action callout must not overlap the visible phase badge.");
            }
        }

        private void AssertThreatInViewport(int threatened)
        {
            Camera camera = Camera.main;
            Require(camera != null && !string.IsNullOrWhiteSpace(encounter.View.ThreatLabel.text),
                "The battle needs a camera and a readable threat label.");
            var world = camera.pixelRect;
            var top = (RectTransform)encounter.View.ThreatLabel.transform.parent;
            var bottom = (RectTransform)encounter.View.PrimaryButton.transform.parent;
            Require(FitScreen(top, out var topRect) && topRect.yMin >= world.yMax - 1f &&
                    FitScreen(bottom, out var bottomRect) && bottomRect.yMax <= world.yMin + 1f,
                $"The {width}x{height} HUD must leave the battle area unobstructed.");
            var actors = encounter.Party.Members.Append(encounter.Party.Beast);
            int index = 0;
            foreach (var actor in actors)
            {
                var sprite = actor.GameObject.GetComponentsInChildren<SpriteRenderer>()
                    .SingleOrDefault(renderer => renderer.name == $"Rescue actor visual {index}");
                Require(sprite != null && sprite.enabled && sprite.sprite != null &&
                        ProjectsIntoWorld(camera, sprite.bounds.min) &&
                        ProjectsIntoWorld(camera, sprite.bounds.max),
                    $"Battle actor {index} is missing or clipped at {width}x{height}.");
                index++;
            }
            var line = encounter.GetComponentsInChildren<LineRenderer>()
                .SingleOrDefault(renderer => renderer.enabled && renderer.positionCount > 1 &&
                    renderer.name == $"Queued beast target {threatened}");
            Require(line != null,
                $"The queued lunge target line for slot {threatened} must be enabled at {width}x{height}.");
            Require(ProjectsIntoWorld(camera, line.GetPosition(0)) &&
                    ProjectsIntoWorld(camera, line.GetPosition(1)),
                $"The lunge target line must stay visible at {width}x{height}: " +
                $"{line.GetPosition(0)} -> {line.GetPosition(1)}, camera {camera.pixelRect}.");
        }

        private static bool ProjectsIntoWorld(Camera camera, Vector3 position)
        {
            Vector3 screen = camera.WorldToScreenPoint(position);
            return screen.z >= camera.nearClipPlane && screen.z <= camera.farClipPlane &&
                camera.pixelRect.Contains(screen);
        }

        private static bool FitScreen(RectTransform rect, out Rect screenRect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            screenRect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return min.x >= -1f && min.y >= -1f &&
                max.x <= Screen.width + 1f && max.y <= Screen.height + 1f;
        }

        private IEnumerator Click(Button expected)
        {
            var system = EventSystem.current;
            Require(expected != null && expected.IsInteractable() && system != null &&
                system.currentInputModule is InputSystemUIInputModule, "Expected a live Input System button at " + stage);
            Canvas.ForceUpdateCanvases();
            Require(FitScreen((RectTransform)expected.transform, out var rect),
                expected.name + " is clipped in " + stage);
            Vector2 point = rect.center;
            var hits = new List<RaycastResult>();
            system.RaycastAll(new PointerEventData(system) { position = point }, hits);
            Require(hits.Count > 0 &&
                hits[0].gameObject.GetComponentInParent<Button>() == expected,
                expected.name + " is blocked in " + stage);
            // WithButton mutates its MouseState receiver. Keep press and
            // release as distinct states so UGUI receives a real pointer-up.
            var released = new MouseState { position = point };
            MouseState pressed = released;
            pressed.WithButton(MouseButton.Left);
            bool clicked = false;
            UnityAction recordClick = () => clicked = true;
            expected.onClick.AddListener(recordClick);
            try
            {
                InputSystem.QueueStateEvent(mouse, released);
                InputSystem.Update();
                yield return null;
                InputSystem.QueueStateEvent(mouse, pressed);
                InputSystem.Update();
                Require(mouse.leftButton.isPressed, "Input System did not receive the press in " + stage);
                yield return null;
                InputSystem.QueueStateEvent(mouse, released);
                InputSystem.Update();
                Require(!mouse.leftButton.isPressed, "Input System did not receive the release in " + stage);
                yield return null;
                Require(clicked, "UGUI did not dispatch the click in " + stage);
            }
            finally
            {
                if (expected != null)
                    expected.onClick.RemoveListener(recordClick);
            }
        }

        private int[] AllyHealth() => encounter.Party.Members
            .Select(actor => actor.Status[OrkPartyBridge.HealthStatusIndex].GetValue()).ToArray();

        private int EnemyHealth() => encounter.Party.Beast.Status[OrkPartyBridge.HealthStatusIndex].GetValue();

        private IEnumerator Frame(string name, int validateThreat = -1)
        {
            yield return new WaitForEndOfFrame();
            Require(Screen.width == width && Screen.height == height, "Window size changed during " + name);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply(false);
                File.WriteAllBytes(prefix + "-" + name + ".png", image.EncodeToPNG());
            }
            finally
            {
                Destroy(image);
            }
            // Check the rendered glyphs (not just the configured Best Fit cap)
            // in the actual 320x800 Player, across real combat transitions.
            if (width == 320 && height == 800 &&
                (name == "threat" || name == "wounded" || name == "interrupted"))
                AssertRenderedPortraitExchange(name);
            // Check framing after rendering. Pixel Perfect can modify the
            // camera viewport when it prepares the actual rendered frame.
            if (validateThreat >= 0)
                AssertThreatInViewport(validateThreat);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) Fail(message);
        }

        private static void Fail(string message)
        {
            Debug.LogError("Role battle Player regression failed. " + message);
            Application.Quit(2);
            throw new InvalidOperationException(message);
        }

        private void OnDestroy()
        {
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
        }
    }
}
#endif
