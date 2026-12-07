using System;
using System.Collections;
using System.IO;
using System.Linq;
using GamingIsLove.Makinom;
using GamingIsLove.ORKFramework;
using NUnit.Framework;
using Rpg.Soundwell;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Rpg.Tests.Editor
{
    public sealed class PlayableRoleBattleTests
    {
        [UnityTest, Timeout(240000)]
        public IEnumerator VisibleEntryPlaysRealInterruptAndPunishExchange()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return RunWithKeyboard();
            yield return new ExitPlayMode();
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator VisibleEntryShowsAndResolvesUninterruptedLunge()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            yield return new EnterPlayMode();
            yield return RunUninterruptedLunge();
            yield return new ExitPlayMode();
        }

        private static IEnumerator OpenVisibleRoleEncounter(Action<OrkRoleEncounter> receive)
        {
            yield return Wait(() => Maki.Initialized && ORK.Initialized, "framework startup");
            var entry = UnityEngine.Object.FindFirstObjectByType<SoundwellEntrance>();
            Assert.That(entry, Is.Not.Null);
            // The title offers no trial button; enter through the developer
            // entry that replaced it, which still requests the role encounter.
            Assert.That(entry.GetComponentsInChildren<UnityEngine.UI.Button>(true)
                .Any(value => value.name == "Enter Soundwell button"), Is.False,
                "The title must not offer the developer Soundwell trial.");
            Assert.That(entry.OpenDevTrial(), Is.Not.Null,
                "The developer entry must start loading the Soundwell role encounter.");
            Assert.That(SoundwellEntrance.RoleEncounterRequested, Is.True,
                "The developer entry must request the role encounter, not the prototype.");
            OrkRoleEncounter encounter = null;
            yield return Wait(() =>
            {
                encounter = UnityEngine.Object.FindFirstObjectByType<OrkRoleEncounter>();
                return encounter != null && encounter.IsActive && encounter.Party != null &&
                    encounter.Party.Beast != null && encounter.Party.Members != null &&
                    encounter.Party.Members.Count == 3 && encounter.View != null;
            }, "the visible entry must start a fully initialized ORK role encounter");
            Assert.That(encounter, Is.Not.Null, "The visible entry must retain the live encounter.");
            Assert.That(SoundwellEntrance.RoleEncounterRequested, Is.False,
                "The selected encounter mode must be consumed at scene load.");
            Assert.That(encounter.Party.Members.Count, Is.EqualTo(3));
            Assert.That(encounter.Party.Beast.Status[1].GetValue(), Is.EqualTo(36));
            Assert.That(encounter.Party.Members.All(member => member.Status[1].GetValue() == 16), Is.True);
            receive(encounter);
        }

        private static IEnumerator RunWithKeyboard()
        {
            // Install the test runtime before Bootstrap binds its action maps.
            // A real editor keyboard is disabled when its window lacks focus.
            var input = new InputTestFixture();
            input.Setup();
            try
            {
                // Configure the test device before registering it in the
                // unfocused editor. The fixture restores both settings.
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
                var keyboard = InputSystem.AddDevice<Keyboard>();
                yield return SceneManager.LoadSceneAsync(SoundwellEntrance.BootstrapSceneName);
                yield return RunVisibleEntryExchange(input, keyboard);
            }
            finally
            {
                input.TearDown();
            }
        }

        private static IEnumerator RunVisibleEntryExchange(InputTestFixture input, Keyboard keyboard)
        {
            OrkRoleEncounter encounter = null;
            yield return OpenVisibleRoleEncounter(value => encounter = value);
            bool zh = SoundwellUiLocalization.Language == SoundwellUiLocalization.Chinese;
            yield return Wait(() => !string.IsNullOrEmpty(encounter.View.ThreatLabel.text),
                "initialize the role HUD before capturing the live arena");
            Assert.That(encounter.PendingThreat, Is.EqualTo(OrkRoleEncounter.Threat.Gather));
            Assert.That(encounter.IsPresenting, Is.False, "The opening chooser is still unanswered.");
            Assert.That(encounter.View.ThreatLabel.text, Is.EqualTo(
                zh ? "借声兽蓄势 · 本回合不会攻击" : "GATHERING STRENGTH · No attack this turn"),
                "The first decision must not advertise a lunge before the beast is actually ready.");
            var art = Resources.Load<AdventureArt>("AdventureArt");
            Assert.That(art, Is.Not.Null);
            AssertBeastFrame(art.BeastLunge, "sound_borrowing_beast_lunge");
            var beastRenderer = encounter.Party.Beast.GameObject.GetComponentsInChildren<SpriteRenderer>()
                .Single(renderer => renderer.gameObject.name == "Rescue actor visual 3");
            Assert.That(beastRenderer.sprite, Is.SameAs(art.Actors[3]));
            yield return null; // Let the live threat renderers finish LateUpdate.
            var queuedLines = encounter.GetComponentsInChildren<LineRenderer>(true)
                .Where(line => line.name.StartsWith("Queued beast target ", StringComparison.Ordinal)).ToArray();
            Assert.That(queuedLines.Length, Is.EqualTo(3));
            Assert.That(queuedLines.Count(line => line.enabled), Is.Zero,
                "Gathering strength must not lay a red lock on any rescuer.");
            Capture(encounter, "role-01-queued-threat", beastRenderer);
            int[] hpBeforeGather = encounter.Party.Members
                .Select(member => member.Status[1].GetValue()).ToArray();

            // ORK's first enemy action winds up. Player commands are sent
            // through the same buttons used by keyboard/gamepad Submit.
            yield return PlayUntil(encounter,
                () => encounter.PendingThreat == OrkRoleEncounter.Threat.Lunge,
                interrupt: true);
            Assert.That(encounter.IsPresenting, Is.True);
            Assert.That(encounter.View.ThreatLabel.text, Is.EqualTo(
                zh ? "借声兽正在蓄力" : "ECHO BEAST GATHERING STRENGTH"));
            Assert.That(encounter.View.ExchangeLabel.text, Is.EqualTo(
                zh ? "借声兽压低身体，蓄势待发。" : "The beast crouches and gathers strength."));
            Assert.That(encounter.Party.Members.Select(member => member.Status[1].GetValue()),
                Is.EqualTo(hpBeforeGather),
                "The completed ORK gather action must not damage the party.");
            int[] beforeLunge = encounter.Party.Members.Select(member => member.Status[1].GetValue()).ToArray();
            yield return Wait(() => encounter.Party.ChoosingRescuerIndex >= 0 && !encounter.IsPresenting &&
                encounter.View.RetreatButton.interactable,
                "player response window", () =>
                    "Actor=" + encounter.Party.ChoosingRescuerIndex +
                    ", threat=" + encounter.PendingThreat +
                    ", presenting=" + encounter.IsPresenting +
                    ", enemyChooser=" + encounter.EnemyChooserActive +
                    ", threatSubmitted=" + encounter.EnemyThreatSubmitted +
                    ", activePartyChoosers=" + string.Join(",", encounter.Party.Members
                        .Select(member => member.Actions.IsChoosing)) +
                    ", actionStates=" + string.Join(",", encounter.Party.Members
                        .Select(member => member.Actions.ActionState.ToString())) +
                    ", orkInBattle=" + ORK.Control.InBattle +
                    ", participants=" + ORK.Game.Combatants.GetInBattle().Count +
                    ", submittedActions=" + encounter.SubmittedActionCount +
                    ", animations=" + encounter.ActivePresentationCount);
            AssertBeastFrame(art.BeastWindup, "sound_borrowing_beast_windup");
            Assert.That(beastRenderer.sprite, Is.SameAs(art.BeastWindup));
            string lungeTarget = ExpectedRoleName(encounter.TargetIndex, zh);
            Assert.That(encounter.View.ThreatLabel.text, Is.EqualTo(
                (zh ? "蓄力猛扑 → " : "CHARGED LUNGE → ") + lungeTarget));
            yield return null;
            Assert.That(queuedLines.Where(line => line.enabled).Select(line => line.name).ToArray(),
                Is.EqualTo(new[] { "Queued beast target " + encounter.TargetIndex }),
                "A real queued lunge highlights only its actual target.");
            Capture(encounter, "role-beast-windup", beastRenderer);

            bool capturedInterruption = false;
            AssertBeastFrame(art.BeastStagger, "sound_borrowing_beast_stagger_low");
            yield return PlayUntil(encounter,
                () => encounter.PendingThreat == OrkRoleEncounter.Threat.Howl,
                interrupt: true, observe: () =>
                {
                    if (capturedInterruption || !encounter.IsInterrupted ||
                        encounter.PendingThreat != OrkRoleEncounter.Threat.Lunge ||
                        beastRenderer.sprite != art.BeastStagger)
                        return;
                    Capture(encounter, "role-02-interrupted-lunge", beastRenderer);
                    capturedInterruption = true;
                });
            Assert.That(capturedInterruption, Is.True,
                "The accepted decoy must show its own pose while the actual lunge is interrupted.");
            Assert.That(encounter.IsPresenting, Is.True);
            Assert.That(encounter.IsInterrupted, Is.False, "The queued howl is a fresh threat.");
            Assert.That(encounter.View.ThreatLabel.text, Is.EqualTo(
                (zh ? "猛扑已打断 → " : "LUNGE INTERRUPTED → ") + lungeTarget));
            Assert.That(encounter.View.ExchangeLabel.text, Is.EqualTo(
                zh ? "袭击已被打断，小队毫发无伤。" : "Interrupted. The party takes no damage."));
            Capture(encounter, "role-beast-interrupted-lunge-resolution", beastRenderer);
            Assert.That(encounter.Party.Members.Select(member => member.Status[1].GetValue()),
                Is.EqualTo(beforeLunge), "The cancelled ORK lunge must deal no damage.");
            Assert.That(encounter.IsExposed, Is.True, "A real interrupted action leaves a punish window.");

            yield return Wait(() => !encounter.IsPresenting && encounter.View.RetreatButton.interactable,
                "restore controls after the interrupted lunge");
            Assert.That(encounter.View.ThreatLabel.text, Is.EqualTo(ExpectedQueuedHowl(zh)));
            int enemyBefore = encounter.Party.Beast.Status[1].GetValue();
            AssertBeastFrame(art.BeastRecoil, "sound_borrowing_beast_recoil");
            bool capturedRecoil = false;
            yield return PlayUntil(encounter,
                () => encounter.PendingThreat == OrkRoleEncounter.Threat.Lunge,
                interrupt: true, observe: () =>
                {
                    if (capturedRecoil || encounter.Party.Beast.Status.IsDead ||
                        beastRenderer.sprite != art.BeastRecoil)
                        return;
                    int hp = encounter.Party.Beast.Status[1].GetValue();
                    if (hp <= 0 || hp >= enemyBefore)
                        return;
                    Capture(encounter, "role-beast-nonlethal-recoil", beastRenderer);
                    capturedRecoil = true;
                });
            Assert.That(capturedRecoil, Is.True,
                "An actual nonlethal ORK hit must reach the living beast renderer.");
            Assert.That(enemyBefore - encounter.Party.Beast.Status[1].GetValue(), Is.GreaterThanOrEqualTo(10),
                "The breaker must exploit the persisted ORK combatant opening through a real ability.");
            Assert.That(encounter.IsPresenting, Is.True);
            Assert.That(encounter.View.ThreatLabel.text, Is.EqualTo(
                zh ? "回声嚎叫已打断 → 全队" : "ECHO HOWL INTERRUPTED → Whole party"));
            Assert.That(encounter.View.ExchangeLabel.text, Is.EqualTo(
                zh ? "袭击已被打断，小队毫发无伤。" : "Interrupted. The party takes no damage."));

            yield return PlayUntil(encounter, () => encounter.Party.Beast.Status.IsDead, interrupt: true);
            yield return Wait(() => !encounter.Party.BattleInProgress && !encounter.IsPresenting, "ORK victory");
            Capture(encounter, "role-03-rescue-victory");
            Assert.That(OrkPartyBridge.RescueSettled, Is.False, "Victory alone does not rescue the surveyor.");
            yield return Wait(() => encounter.CanContinue, "open the victory action");
            encounter.View.PrimaryButton.onClick.Invoke();
            yield return Wait(() => encounter.Aftermath != null, "return movement to the surviving party");
            // Explicit input updates keep this path deterministic when the
            // headless editor's test coroutine and GameView advance separately.
            encounter.enabled = false;
            yield return WalkTheRescue(encounter, input, keyboard);
            Assert.That(OrkPartyBridge.RescueSettled, Is.True);
            Assert.That(Maki.Game.Variables.GetInt(SoundwellSignalKeys.RescueKey), Is.EqualTo(1));
            LogAssert.NoUnexpectedReceived();
        }

        private static IEnumerator WalkTheRescue(OrkRoleEncounter encounter,
            InputTestFixture input, Keyboard keyboard)
        {
            var rescue = encounter.Aftermath;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(SoundwellEntrance.SceneName));
            var members = encounter.Party.Members;
            int[] before = members.Select(member => member.Status[OrkPartyBridge.ExperienceStatus].GetValue()).ToArray();
            yield return PressInteraction(rescue, input, keyboard);
            Assert.That(rescue.Escorting || rescue.Rescued, Is.False,
                "An interaction across the room must not pick up the surveyor.");
            yield return WalkAxis(rescue, input, keyboard, 43.5f, horizontal: true);
            yield return PressInteraction(rescue, input, keyboard);
            Assert.That(rescue.Escorting, Is.True, "The nearby surveyor must follow.");
            Assert.That(OrkPartyBridge.RescueSettled, Is.False);
            yield return WalkAxis(rescue, input, keyboard, 36.5f, horizontal: true);
            yield return WalkAxis(rescue, input, keyboard, 11.5f, horizontal: false);
            yield return WalkAxis(rescue, input, keyboard, 46.5f, horizontal: true);
            yield return PressInteraction(rescue, input, keyboard);
            Assert.That(rescue.GateOpen, Is.True, "Hauling the cable must raise the gate.");
            Assert.That(OrkPartyBridge.RescueSettled, Is.False);
            Capture(rescue.Canvas, "role-04-evacuation");
            yield return WalkAxis(rescue, input, keyboard, 78.5f, horizontal: true);
            Assert.That(Vector2.Distance(rescue.SurveyorPosition, rescue.Position), Is.LessThan(1.7f));
            yield return PressInteraction(rescue, input, keyboard);
            Assert.That(rescue.Rescued && OrkPartyBridge.RescueSettled, Is.True,
                "Reward follows the surveyor's actual arrival at the ladder.");
            int[] after = members.Select(member => member.Status[OrkPartyBridge.ExperienceStatus].GetValue()).ToArray();
            Assert.That(after, Is.EqualTo(before.Select(x => x + OrkPartyBridge.RescueExperience).ToArray()));
            yield return PressInteraction(rescue, input, keyboard);
            yield return Wait(() => SceneManager.GetActiveScene().name == SoundwellEntrance.BootstrapSceneName,
                "return from the completed evacuation");
            Assert.That(members.Select(member => member.Status[OrkPartyBridge.ExperienceStatus].GetValue()).ToArray(),
                Is.EqualTo(after), "Leaving after the reward must never award it again.");
        }

        private static IEnumerator WalkAxis(SoundwellRescueAftermath rescue, InputTestFixture input, Keyboard keyboard,
            float target, bool horizontal)
        {
            float Coordinate() => horizontal ? rescue.Position.x : rescue.Position.y;
            bool positive = target > Coordinate();
            Key direction = horizontal ? (positive ? Key.D : Key.A) : (positive ? Key.W : Key.S);
            input.Press(keyboard[direction]);
            InputSystem.Update();
            Assert.That(keyboard[direction].isPressed, Is.True, "The test keyboard must receive the move press.");
            Assert.That(SoundwellInputAdapter.IsGameplayContextActive, Is.True,
                "Evacuation must enable the production gameplay action map.");
            var movement = SoundwellInputAdapter.ReadGameplay();
            Assert.That(movement.Movement.sqrMagnitude, Is.GreaterThan(0.8f),
                "Movement must be read from the real gameplay action.");
            bool StillWalking() => (positive ? target - Coordinate() : Coordinate() - target) > 0.12f;
            float deadline = Time.realtimeSinceStartup + 15f;
            while (StillWalking())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline),
                    $"Evacuation path stalled at {rescue.Position} while walking toward {target} along {direction}.");
                for (int step = 0; step < 4 && StillWalking(); step++)
                    rescue.Tick(movement, 1f / 60f);
                yield return null;
            }
            input.Release(keyboard[direction]);
            InputSystem.Update();
            yield return null;
        }

        private static IEnumerator PressInteraction(SoundwellRescueAftermath rescue,
            InputTestFixture input, Keyboard keyboard)
        {
            input.Press(keyboard.eKey);
            InputSystem.Update();
            SoundwellControlFrame controls = SoundwellInputAdapter.ReadGameplay();
            Assert.That(controls.Ring, Is.True, "The real Gameplay interaction must read the E press.");
            rescue.Tick(controls, 0f);
            input.Release(keyboard.eKey);
            InputSystem.Update();
            yield return null;
        }

        private static IEnumerator RunUninterruptedLunge()
        {
            OrkRoleEncounter encounter = null;
            yield return OpenVisibleRoleEncounter(value => encounter = value);
            var art = Resources.Load<AdventureArt>("AdventureArt");
            Assert.That(art, Is.Not.Null);
            AssertBeastFrame(art.BeastLunge, "sound_borrowing_beast_lunge");
            var beastRenderer = encounter.Party.Beast.GameObject.GetComponentsInChildren<SpriteRenderer>()
                .Single(renderer => renderer.gameObject.name == "Rescue actor visual 3");

            yield return PlayUntil(encounter,
                () => encounter.PendingThreat == OrkRoleEncounter.Threat.Lunge, interrupt: false);
            yield return Wait(() => !encounter.IsPresenting && encounter.Party.ChoosingRescuerIndex >= 0,
                "wait for the charged lunge response window");
            Assert.That(beastRenderer.sprite, Is.SameAs(art.BeastWindup));

            int target = encounter.TargetIndex;
            bool zh = SoundwellUiLocalization.Language == SoundwellUiLocalization.Chinese;
            string lungeTarget = ExpectedRoleName(target, zh);
            var members = encounter.Party.Members;
            int[] before = members.Select(member =>
                member.Status[OrkPartyBridge.HealthStatusIndex].GetValue()).ToArray();
            Transform targetActor = members[target].GameObject.transform;
            Transform visual = beastRenderer.transform;
            Vector3 restingOffset = visual.localPosition;
            float Approach()
            {
                Vector3 home = visual.parent.TransformPoint(restingOffset);
                Vector2 toward = (Vector2)(targetActor.position - home);
                return Vector2.Dot((Vector2)(visual.position - home), toward.normalized);
            }

            // Use the normal commands and let this attack land at full strength.
            // Refresh advances the queued threat to Howl while the lunge is still being drawn.
            yield return PlayUntil(encounter,
                () => encounter.PendingThreat == OrkRoleEncounter.Threat.Howl, interrupt: false);
            yield return Wait(() => encounter.IsPresenting && !encounter.IsInterrupted &&
                beastRenderer.sprite == art.BeastLunge && Approach() > 0.2f,
                "the live beast must use the authored lunge frame while moving toward the original target",
                () => $"pose={beastRenderer.sprite?.name}, towardTarget={Approach():F2}, " +
                    $"presenting={encounter.IsPresenting}, threat={encounter.PendingThreat}, " +
                    $"targetHP={members[target].Status[OrkPartyBridge.HealthStatusIndex].GetValue()}");
            Assert.That(encounter.PendingThreat, Is.EqualTo(OrkRoleEncounter.Threat.Howl));
            Assert.That(encounter.TargetIndex, Is.Not.EqualTo(target), "The queue has already rotated the target.");
            Assert.That(encounter.View.ThreatLabel.text, Is.EqualTo(
                (zh ? "猛扑中 → " : "LUNGE IN PROGRESS → ") + lungeTarget));
            Assert.That(encounter.View.ExchangeLabel.text, Is.EqualTo(
                zh ? "借声兽猛扑向" + lungeTarget + "。" : "The beast lunges at the " + lungeTarget + "."));
            Assert.That(encounter.View.PrimaryButton.interactable, Is.False);
            Assert.That(encounter.View.SecondaryButton.interactable, Is.False);
            Assert.That(encounter.View.RetreatButton.interactable, Is.False);
            Capture(encounter, "role-beast-uninterrupted-lunge", beastRenderer);

            for (int i = 0; i < members.Count; i++)
            {
                int expected = i == target ? before[i] - 8 : before[i];
                Assert.That(members[i].Status[OrkPartyBridge.HealthStatusIndex].GetValue(),
                    Is.EqualTo(expected), $"ORK health for rescuer {i} after the full lunge.");
            }

            yield return Wait(() => !encounter.IsPresenting && beastRenderer.sprite == art.BeastWindup &&
                encounter.View.RetreatButton.interactable, "restore the queued pose and allow retreat");
            Assert.That(encounter.View.ThreatLabel.text, Is.EqualTo(ExpectedQueuedHowl(zh)));
            encounter.View.RetreatButton.onClick.Invoke();
            yield return Wait(() => SceneManager.GetActiveScene().name == SoundwellEntrance.BootstrapSceneName,
                "return to Bootstrap after the real lunge");
            LogAssert.NoUnexpectedReceived();
        }

        private static string ExpectedRoleName(int index, bool zh)
        {
            string[] roles = zh ? new[] { "前卫", "破阵手", "支援手" }
                : new[] { "Vanguard", "Breaker", "Support" };
            return roles[index];
        }

        private static string ExpectedQueuedHowl(bool zh) => zh
            ? "回声嚎叫 → 全队 · 湿布可以封住声口"
            : "ECHO HOWL → Whole party · Muffle the echo";

        private static IEnumerator PlayUntil(OrkRoleEncounter encounter, Func<bool> completed,
            bool interrupt, Action observe = null)
        {
            float deadline = Time.realtimeSinceStartup + 60;
            while (!completed())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline),
                    "Role battle stalled. B=" + encounter.Party.Beast.Actions.ActionState +
                    ", P=" + string.Join("/", encounter.Party.Members
                        .Select(member => member.Actions.ActionState.ToString())) +
                    ", threat=" + encounter.PendingThreat +
                    ", hp=" + encounter.Party.Beast.Status[1].GetValue() +
                    ", sub=" + encounter.SubmittedActionCount +
                    ", turn=" + encounter.TurnSubmittedPartyCount +
                    ", perf=" + encounter.PlannedPerformed +
                    ", tSub=" + encounter.EnemyThreatSubmitted +
                    ", eCh=" + encounter.EnemyChooserActive +
                    ", Actor=" + encounter.Party.ChoosingRescuerIndex +
                    ", busy=" + encounter.IsPresenting);
                observe?.Invoke();
                int actor = encounter.Party.ChoosingRescuerIndex;
                if (!encounter.IsPresenting && actor >= 0)
                {
                    bool useSecond = actor == 1 && interrupt && encounter.CanChoose(1) ||
                        actor == 2 && !encounter.CanChoose(0);
                    var command = useSecond ? encounter.View.SecondaryButton : encounter.View.PrimaryButton;
                    if (command.interactable)
                    {
                        command.onClick.Invoke();
                        Assert.That(encounter.Choose(0), Is.False, "A second same-frame command must be rejected.");
                    }
                }
                yield return null;
            }
        }

        private static IEnumerator Wait(Func<bool> condition, string stage,
            Func<string> diagnostic = null)
        {
            float deadline = Time.realtimeSinceStartup + 30;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline),
                    stage + (diagnostic != null ? ": " + diagnostic() : string.Empty));
                yield return null;
            }
        }

        private static void AssertBeastFrame(Sprite sprite, string name)
        {
            Assert.That(sprite, Is.Not.Null);
            Assert.That(sprite.name, Is.EqualTo(name));
            Assert.That(sprite.rect.size, Is.EqualTo(new Vector2(16, 24)));
            Assert.That(sprite.pixelsPerUnit, Is.EqualTo(16));
            Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(AssetDatabase.GetAssetPath(sprite),
                Is.EqualTo("Assets/Game/Art/Soundwell/soundwell_rescue_action_frames.png"));
        }

        private static void Capture(OrkRoleEncounter encounter, string name,
            SpriteRenderer visibleBeast = null) =>
            Capture(encounter.View.Canvas, name, visibleBeast);

        private static void Capture(Canvas hud, string name, SpriteRenderer visibleBeast = null)
        {
            const int width = 960, height = 540;
            Camera camera = Camera.main;
            Assert.That(camera, Is.Not.Null);
            Rect arena = camera.rect;
            int left = Mathf.Clamp(Mathf.RoundToInt(width * arena.xMin), 0, width);
            int right = Mathf.Clamp(Mathf.RoundToInt(width * arena.xMax), 0, width);
            int bottom = Mathf.Clamp(Mathf.RoundToInt(height * arena.yMin), 0, height);
            int top = Mathf.Clamp(Mathf.RoundToInt(height * arena.yMax), 0, height);
            Assert.That(bottom, Is.GreaterThan(0), "Leave the reserved bottom band to the real HUD.");
            Assert.That(top, Is.LessThan(height), "Leave the reserved top band to the real HUD.");
            int arenaWidth = right - left, arenaHeight = top - bottom;
            Assert.That(arenaWidth, Is.GreaterThan(20));
            Assert.That(arenaHeight, Is.GreaterThan(20));

            var worldTarget = RenderTexture.GetTemporary(arenaWidth, arenaHeight, 24);
            var hudTarget = RenderTexture.GetTemporary(width, height, 24);
            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            var uiObject = new GameObject("Role evidence camera", typeof(Camera));
            var uiCamera = uiObject.GetComponent<Camera>();
            uiCamera.enabled = false;
            var previousMode = hud.renderMode;
            var previousCamera = hud.worldCamera;
            float previousPlane = hud.planeDistance;
            var worldFrame = new Texture2D(arenaWidth, arenaHeight, TextureFormat.RGBA32, false);
            var frame = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                // A camera may ignore rect when drawing to a RenderTexture.
                // Give the world target exactly the dimensions of its own band.
                camera.targetTexture = worldTarget;
                camera.rect = new Rect(0f, 0f, 1f, 1f);
                camera.Render();
                if (visibleBeast != null)
                {
                    Assert.That(visibleBeast.enabled && visibleBeast.gameObject.activeInHierarchy, Is.True);
                    Vector3 lower = camera.WorldToViewportPoint(visibleBeast.bounds.min);
                    Vector3 upper = camera.WorldToViewportPoint(visibleBeast.bounds.max);
                    Assert.That(lower.x, Is.GreaterThan(0f));
                    Assert.That(lower.y, Is.GreaterThan(0f));
                    Assert.That(lower.z, Is.GreaterThan(0f));
                    Assert.That(upper.x, Is.LessThan(1f));
                    Assert.That(upper.y, Is.LessThan(1f));
                }

                RenderTexture.active = worldTarget;
                worldFrame.ReadPixels(new Rect(0, 0, arenaWidth, arenaHeight), 0, 0);
                Color32[] world = worldFrame.GetPixels32();
                Assert.That(world.Where((_, index) => index % 173 == 0).Distinct().Take(11).Count(),
                    Is.EqualTo(11), name + " must render the live arena before drawing the HUD.");
                camera.targetTexture = previous;
                camera.rect = arena;

                // Independent URP camera renders may clear the shared target.
                // Capture both live passes and copy the world into its actual
                // reserved viewport instead of treating a HUD-only image as evidence.
                uiCamera.targetTexture = hudTarget;
                uiCamera.clearFlags = CameraClearFlags.SolidColor;
                uiCamera.backgroundColor = Color.black;
                uiCamera.cullingMask = 1 << hud.gameObject.layer;
                hud.worldCamera = uiCamera;
                hud.planeDistance = 1f;
                hud.renderMode = RenderMode.ScreenSpaceCamera;
                Canvas.ForceUpdateCanvases();
                uiCamera.Render();
                RenderTexture.active = hudTarget;
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                Color32[] composed = frame.GetPixels32();
                Assert.That(composed.Take(bottom * width).Where((_, i) => i % 97 == 0).Distinct().Count(),
                    Is.GreaterThan(6), name + " must also contain the real lower HUD.");
                for (int y = 0; y < arenaHeight; y++)
                    Array.Copy(world, y * arenaWidth, composed, (y + bottom) * width + left, arenaWidth);
                frame.SetPixels32(composed);
                frame.Apply();
                const string folder = "artifacts/p0/soundwell";
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), frame.EncodeToPNG());
            }
            finally
            {
                hud.renderMode = previousMode;
                hud.worldCamera = previousCamera;
                hud.planeDistance = previousPlane;
                camera.targetTexture = previous;
                camera.rect = arena;
                uiCamera.targetTexture = null;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(worldTarget);
                RenderTexture.ReleaseTemporary(hudTarget);
                UnityEngine.Object.DestroyImmediate(worldFrame);
                UnityEngine.Object.DestroyImmediate(frame);
                UnityEngine.Object.DestroyImmediate(uiObject);
                Canvas.ForceUpdateCanvases();
            }
        }

        [UnityTearDown]
        public IEnumerator LeavePlayModeAfterFailure()
        {
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
        }
    }
}
