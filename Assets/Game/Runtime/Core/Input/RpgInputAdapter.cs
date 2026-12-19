using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// The sole game-owned input adapter for the EchoWell sample.
    /// ORK's original Input Key data remains untouched; this adapter owns
    /// only the trial's movement, actions, entry prompt and focus handoff.
    /// </summary>
    public static class RpgInputAdapter
    {
        internal const string ResourcePath = "Input/RpgControls";
        private const string BindingOverridesKey = "rpg.settings.input-bindings.v1";
        private static InputActionAsset actions;
        internal static event Action BindingOverridesChanged;
        private static InputActionMap entryMap;
        private static InputActionMap gameplayMap;
        private static InputActionMap worldMap;
        private static InputAction interact, move, ring, wrap, retry, back, carry, gate, toggleMenu;
        // Large-map (RpgMapPlayModeController) actions. Move, Ring, Back and
        // ToggleMenu are shared with Gameplay so one player remap covers both.
        private static InputAction sprint, interactAlt, quickSave, reconPulse;
        private const int SupplySlotCount = 6;
        private const int ModalToggleCount = 16;
        private static readonly InputAction[] supplySlots = new InputAction[SupplySlotCount];
        // Index i is RpgMapModalKind (i + 1); enum order is the legacy hotkey priority.
        private static readonly InputAction[] modalToggles = new InputAction[ModalToggleCount];
        // Every world button read as a fresh press, in one latch table.
        private static InputAction[] worldButtons;
        private static bool[] worldHeldUntilRelease;
        private static bool initialized;
        private enum HeldControl { Toggle, Entry, Back }
        // One context-transfer latch table, not one state machine for each
        // menu key. Every release frame is consumed before re-arming a press.
        private static readonly bool[] heldUntilRelease = new bool[3];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            if (actions != null)
                actions.Disable();
            actions = null;
            entryMap = null;
            gameplayMap = null;
            worldMap = null;
            interact = move = ring = wrap = retry = back = carry = gate = toggleMenu = null;
            sprint = interactAlt = quickSave = reconPulse = null;
            Array.Clear(supplySlots, 0, supplySlots.Length);
            Array.Clear(modalToggles, 0, modalToggles.Length);
            worldButtons = null;
            worldHeldUntilRelease = null;
            worldPressed = null;
            initialized = false;
            Array.Clear(heldUntilRelease, 0, heldUntilRelease.Length);
        }

        private static void ArmHeldLatch(HeldControl control, bool isHeld) =>
            heldUntilRelease[(int)control] |= isHeld;
        private static void ClearHeldLatch(HeldControl control) =>
            heldUntilRelease[(int)control] = false;

        public static void SetEntryContext()
        {
            EnsureLoaded();
            ClearHeldLatch(HeldControl.Toggle);
            actions.Disable();
            entryMap.Enable();
            // A held gamepad Submit may have just closed the S00 prologue.
            // Re-enabling Entry must not turn that same press into a new trial.
            ArmHeldLatch(HeldControl.Entry, EntryControlHeld());
        }

        public static void SetGameplayContext()
        {
            EnsureLoaded();
            // Re-enabling an InputAction while Tab/Start is held may treat
            // its initial state as another press, reopening a just-closed menu.
            ArmHeldLatch(HeldControl.Toggle, ToggleControlHeld());
            // UGUI Cancel and Gameplay Back share Escape/Pad B. An action
            // that was already held while dismissing a focused menu must not
            // be replayed as a fresh request to exit the entire scene.
            ArmHeldLatch(HeldControl.Back, BackControlHeld());
            actions.Disable();
            gameplayMap.Enable();
        }

        // UGUI owns navigation, Submit and Cancel while world actions are
        // disabled. Keep ONLY ToggleMenu enabled so Tab / Gamepad Start can
        // close the focus menu; otherwise it can open but cannot close.
        public static void SetUiContext()
        {
            EnsureLoaded();
            // A held opening press must not immediately close the newly
            // focused menu when this action is disabled and enabled again.
            ArmHeldLatch(HeldControl.Toggle, ToggleControlHeld());
            actions.Disable();
            toggleMenu.Enable();
        }

        // The explorable large map (RpgMapPlayModeController) reads the shared
        // Gameplay Move / Ring / Back / ToggleMenu actions plus the World map.
        // Its UGUI modals stay under the controller's own Back/hotkey routing,
        // exactly as the former hardware poll did, so World stays enabled there.
        public static void SetWorldMapContext()
        {
            EnsureLoaded();
            // Re-enabling actions while a key or pad button is still held
            // (Tab/Start, E/South, a slot or modal key used to reach the map)
            // must not replay that held press as a new world action.
            for (int i = 0; i < worldButtons.Length; i++)
                worldHeldUntilRelease[i] = ActionControlHeld(worldButtons[i]);
            actions.Disable();
            move.Enable();
            ring.Enable();
            back.Enable();
            toggleMenu.Enable();
            worldMap.Enable();
        }

        // Release only a context the large map still owns. Never disable an
        // Entry / Gameplay / UI context another screen switched to since; every
        // other context disables World first, so World enabled means ours.
        public static void ReleaseWorldMapContext()
        {
            if (!initialized || worldMap == null || !worldMap.enabled)
                return;
            actions.Disable();
            Array.Clear(worldHeldUntilRelease, 0, worldHeldUntilRelease.Length);
        }

        public static bool IsWorldMapContextActive
        {
            get { EnsureLoaded(); return worldMap.enabled && move.enabled && !entryMap.enabled; }
        }

        // One large-map input frame from the project's action asset, honoring
        // player binding overrides and gamepads. Priority rules match the
        // legacy poll: the lowest supply slot and the first modal kind (enum
        // order == former J,M,B,K,T,N,O,L,U,C,H,V,P,X,G,Y order) win a frame.
        public static RpgMapInputFrame ReadWorldMap()
        {
            EnsureLoaded();
            var frame = new RpgMapInputFrame();
            if (!worldMap.enabled)
                return frame;

            // Evaluate every latch each frame (no short-circuit), so a held
            // button's release frame is always consumed before its next press.
            for (int i = 0; i < worldButtons.Length; i++)
                worldPressed[i] = WorldButtonPressed(i);

            // A text field owns its keystrokes until editing ends. Keep
            // sampling latches above, but don't convert typed keys to a
            // modal switch, movement, or even a quick save.
            EventSystem eventSystem = EventSystem.current;
            GameObject selection = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
            if (selection != null && selection.TryGetComponent<InputField>(out var field) &&
                field.isActiveAndEnabled && field.IsInteractable() && field.isFocused)
                return frame;

            frame.Move = move.enabled ? move.ReadValue<Vector2>() : Vector2.zero;
            frame.Sprint = sprint.enabled && ActionControlHeld(sprint);
            frame.InteractPressed = worldPressed[WorldRing] || worldPressed[WorldInteractAlt];
            frame.ToggleOverviewMapPressed = worldPressed[WorldToggleOverview];
            frame.QuickAutoSavePressed = worldPressed[WorldQuickSave];
            frame.CloseModalPressed = worldPressed[WorldBack];
            frame.ReconPulsePressed = worldPressed[WorldReconPulse];
            for (int i = 0; i < SupplySlotCount; i++)
            {
                if (worldPressed[WorldFirstSupplySlot + i])
                {
                    frame.RequestedSupplySlotIndex = i + 1;
                    break;
                }
            }
            for (int i = 0; i < ModalToggleCount; i++)
            {
                if (worldPressed[WorldFirstModal + i])
                {
                    frame.RequestedModalToggle = (RpgMapModalKind)(i + 1);
                    break;
                }
            }
            return frame;
        }

        private const int WorldRing = 0;
        private const int WorldInteractAlt = 1;
        private const int WorldToggleOverview = 2;
        private const int WorldQuickSave = 3;
        private const int WorldBack = 4;
        private const int WorldReconPulse = 5;
        private const int WorldFirstSupplySlot = 6;
        private const int WorldFirstModal = WorldFirstSupplySlot + SupplySlotCount;
        private static bool[] worldPressed;

        private static bool WorldButtonPressed(int index)
        {
            InputAction action = worldButtons[index];
            if (worldHeldUntilRelease[index])
            {
                // Same rule as ConsumeHeldLatch: the release frame stays consumed.
                if (!ActionControlHeld(action))
                    worldHeldUntilRelease[index] = false;
                return false;
            }
            return action.enabled && action.WasPressedThisFrame();
        }

        private static bool ActionControlHeld(InputAction action)
        {
            foreach (InputControl control in action.controls)
                if (control is ButtonControl button && button.isPressed)
                    return true;
            return action.IsPressed();
        }

        // Shared context-switch latch: a held button may never be treated
        // as a new press after enabling another action map. The release
        // frame itself remains consumed; the next press is intentional.
        private static bool ConsumeHeldLatch(HeldControl control, bool controlStillHeld)
        {
            int index = (int)control;
            if (!heldUntilRelease[index])
                return false;
            if (!controlStillHeld)
                heldUntilRelease[index] = false;
            return true;
        }

        public static bool InteractPressed()
        {
            EnsureLoaded();
            if (ConsumeHeldLatch(HeldControl.Entry, EntryControlHeld()))
                return false;
            return interact.WasPressedThisFrame();
        }

        private static bool EntryControlHeld()
        {
            foreach (InputControl control in interact.controls)
                if (control is ButtonControl button && button.isPressed)
                    return true;
            return interact.IsPressed();
        }

        // The entry shortcut follows the player's saved keyboard remap.
        // Gamepad South is also UGUI Submit, so it must still respect a
        // focused settings button rather than entering the trial.
        public static bool EntryKeyboardShortcutPressed()
        {
            EnsureLoaded();
            return InteractPressed() && interact.activeControl != null &&
                interact.activeControl.device is Keyboard;
        }

        // Read the effective keyboard binding (including saved overrides) for
        // the actual Entry button hint. Do not tell players to press F2 when
        // they intentionally rebound it, or advertise a keyboard key if none
        // remains. The entry's focused UGUI Submit route is separate.
        public static string EntryKeyboardShortcutLabel()
        {
            EnsureLoaded();
            return FirstBindingDisplayString(interact, "<Keyboard>/");
        }

        // S00 and the trial share Gameplay/Ring as their physical confirm
        // action. Present the effective keyboard binding rather than a
        // hardcoded E when the player has saved a valid remap.
        public static string GameplayKeyboardInteractionLabel()
        {
            EnsureLoaded();
            return FirstBindingDisplayString(ring, "<Keyboard>/");
        }

        // S00's printed pad confirm must follow the same Gameplay/Ring
        // effective binding used by actual controls. No fallback to Pad A
        // after the user has rebound or removed the gamepad binding.
        public static string GameplayGamepadInteractionLabel()
        {
            EnsureLoaded();
            return FirstBindingDisplayString(ring, "<Gamepad>/");
        }

        // Gameplay Back is independently rebindable from UI Cancel.
        // S00's active walking prompts must advertise the live binding.
        public static string GameplayKeyboardBackLabel()
        {
            EnsureLoaded();
            return FirstBindingDisplayString(back, "<Keyboard>/");
        }

        public static string GameplayGamepadBackLabel()
        {
            EnsureLoaded();
            return FirstBindingDisplayString(back, "<Gamepad>/");
        }

        private static readonly string[] supplyKeyboardPaths = new string[SupplySlotCount];
        private static readonly string[] supplyKeyboardLabels = new string[SupplySlotCount];

        internal static string WorldModalKeyboardShortcutLabel(RpgMapModalKind kind)
        {
            int index = (int)kind - 1;
            if (index < 0 || index >= ModalToggleCount)
                return string.Empty;
            EnsureLoaded();
            return FirstBindingDisplayString(modalToggles[index], "<Keyboard>/");
        }

        public static string WorldSupplyKeyboardShortcutLabel(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= SupplySlotCount)
                return string.Empty;
            EnsureLoaded();
            InputAction action = supplySlots[slotIndex];
            int bindingIndex = -1;
            string path = string.Empty;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (!binding.isComposite && !binding.isPartOfComposite &&
                    binding.effectivePath?.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase) == true)
                {
                    path = binding.effectivePath;
                    bindingIndex = i;
                    break;
                }
            }
            // The hotbar refreshes every frame. Only format labels when their
            // actual bindings (including a cleared binding) change.
            if (!string.Equals(supplyKeyboardPaths[slotIndex], path, StringComparison.Ordinal))
            {
                supplyKeyboardPaths[slotIndex] = path;
                supplyKeyboardLabels[slotIndex] = bindingIndex < 0
                    ? string.Empty
                    : action.GetBindingDisplayString(bindingIndex);
            }
            return supplyKeyboardLabels[slotIndex] ?? string.Empty;
        }

        private static string FirstBindingDisplayString(InputAction action, string devicePrefix)
        {
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (!binding.isComposite && !binding.isPartOfComposite &&
                    !string.IsNullOrEmpty(binding.effectivePath) &&
                    binding.effectivePath.StartsWith(devicePrefix,
                        StringComparison.OrdinalIgnoreCase))
                {
                    // With no physical keyboard, Escape can be a control
                    // character instead of a printable label. Match the
                    // effective path so remapped keys keep their own label.
                    if (string.Equals(binding.effectivePath, "<Keyboard>/escape", StringComparison.OrdinalIgnoreCase))
                        return "Escape";
                    return action.GetBindingDisplayString(i);
                }
            }
            return string.Empty;
        }

        // The playable S00 walks with Gameplay/Move, not a hardcoded WASD
        // input reader. Show the first still-usable keyboard composite's
        // effective Up/Left/Down/Right bindings after player rebinding.
        public static string GameplayKeyboardMovementLabel()
        {
            string partialLabel = null;
            EnsureLoaded();
            for (int start = 0; start + 4 < move.bindings.Count; start++)
            {
                // A disabled composite can leave valid-looking direction
                // child paths that no longer drive the Move action. Never
                // advertise those orphaned keys in the S00 walk prompt.
                if (!move.bindings[start].isComposite ||
                    string.IsNullOrWhiteSpace(move.bindings[start].effectivePath))
                    continue;
                var labels = new string[4];
                bool allDirectionsBound = true;
                bool hasKeyboardDirection = false;
                bool keyboardComposite = true;
                for (int part = 0; part < 4; part++)
                {
                    int index = start + part + 1;
                    var binding = move.bindings[index];
                    if (!binding.isPartOfComposite)
                    {
                        keyboardComposite = false;
                        break;
                    }
                    if (string.IsNullOrEmpty(binding.effectivePath))
                    {
                        // A genuinely unbound direction must never appear as
                        // its old default key in a playable S00 prompt.
                        labels[part] = "-";
                        allDirectionsBound = false;
                        continue;
                    }
                    if (!binding.effectivePath.StartsWith("<Keyboard>/",
                        StringComparison.OrdinalIgnoreCase))
                    {
                        keyboardComposite = false;
                        break;
                    }
                    labels[part] = move.GetBindingDisplayString(index);
                    if (string.IsNullOrEmpty(labels[part]))
                    {
                        allDirectionsBound = false;
                        labels[part] = "-";
                    }
                    else
                        hasKeyboardDirection = true;
                }
                if (!keyboardComposite || !hasKeyboardDirection)
                    continue;
                // 2DVector parts are Up, Down, Left, Right. Keep complete
                // WASD/IJKL style prompts; when every composite is partial,
                // show the surviving keys with '-' for unbound directions
                // instead of hiding keyboard movement entirely.
                string label = allDirectionsBound && labels.All(l => l.Length == 1)
                    ? labels[0] + labels[2] + labels[1] + labels[3]
                    : labels[0] + "/" + labels[2] + "/" + labels[1] + "/" + labels[3];
                if (allDirectionsBound)
                    return label;
                if (partialLabel == null)
                    partialLabel = label;
            }
            return partialLabel ?? string.Empty;
        }

        // Both the action's button state and its physical bound controls are
        // checked so a held Start/Tab remains suppressed across re-enables.
        // Releasing it rearms the next intentional menu-toggle press.
        public static bool ToggleMenuPressed()
        {
            EnsureLoaded();
            if (ConsumeHeldLatch(HeldControl.Toggle, ToggleControlHeld()))
                return false;
            return toggleMenu.WasPressedThisFrame();
        }

        private static bool ToggleControlHeld()
        {
            foreach (InputControl control in toggleMenu.controls)
            {
                if (control is ButtonControl button && button.isPressed)
                    return true;
            }
            return toggleMenu.IsPressed();
        }

        private static bool BackControlHeld()
        {
            foreach (InputControl control in back.controls)
                if (control is ButtonControl button && button.isPressed)
                    return true;
            return back.IsPressed();
        }

        public static bool IsEntryContextActive
        {
            get { EnsureLoaded(); return entryMap.enabled && !gameplayMap.enabled; }
        }

        public static bool IsGameplayContextActive
        {
            get { EnsureLoaded(); return move.enabled && gameplayMap.enabled && !entryMap.enabled && !worldMap.enabled; }
        }

        public static bool IsUiContextActive
        {
            // Enabling a single action also marks its map enabled. Check the
            // world Move action, rather than the map, to distinguish focus mode.
            get { EnsureLoaded(); return !entryMap.enabled && !move.enabled && toggleMenu.enabled; }
        }

        public static RpgControlFrame ReadGameplay()
        {
            EnsureLoaded();
            bool backPressed = back.WasPressedThisFrame();
            // A held UI-cancel stays suppressed across UGUI -> world until
            // release; the next intentional Back works after a fresh press.
            if (ConsumeHeldLatch(HeldControl.Back, BackControlHeld()))
                backPressed = false;
            return RpgControlFrame.FromActions(move.ReadValue<Vector2>(), ring.WasPressedThisFrame(),
                wrap.WasPressedThisFrame(), retry.WasPressedThisFrame(), backPressed,
                carry.WasPressedThisFrame(), gate.WasPressedThisFrame());
        }

        public static void SaveBindingOverrides()
        {
            EnsureLoaded();
            PlayerPrefs.SetString(BindingOverridesKey, actions.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
            BindingOverridesChanged?.Invoke();
        }

        public static void ResetBindingOverrides()
        {
            EnsureLoaded();
            actions.RemoveAllBindingOverrides();
            PlayerPrefs.DeleteKey(BindingOverridesKey);
            PlayerPrefs.Save();
            BindingOverridesChanged?.Invoke();
        }

        public static void ValidateActionAsset()
        {
            EnsureLoaded();
            if (actions.actionMaps.Count != 3)
                throw new InvalidOperationException("EchoWell must have exactly Entry, Gameplay and World action maps.");
            RequireBinding(interact, "<Keyboard>/f2");
            RequireBinding(interact, "<Gamepad>/buttonSouth");
            foreach (string path in new[] { "2DVector", "<Keyboard>/w", "<Keyboard>/a", "<Keyboard>/s",
                "<Keyboard>/d", "<Keyboard>/upArrow", "<Keyboard>/leftArrow", "<Keyboard>/downArrow",
                "<Keyboard>/rightArrow", "<Gamepad>/leftStick", "<Gamepad>/dpad" })
                RequireBinding(move, path);
            RequireBinding(ring, "<Keyboard>/e"); RequireBinding(ring, "<Gamepad>/buttonSouth");
            RequireBinding(wrap, "<Keyboard>/q"); RequireBinding(wrap, "<Gamepad>/buttonWest");
            RequireBinding(retry, "<Keyboard>/r"); RequireBinding(retry, "<Gamepad>/buttonNorth");
            RequireBinding(back, "<Keyboard>/escape"); RequireBinding(back, "<Gamepad>/buttonEast");
            RequireBinding(carry, "<Keyboard>/f"); RequireBinding(carry, "<Gamepad>/leftShoulder");
            RequireBinding(gate, "<Keyboard>/g"); RequireBinding(gate, "<Gamepad>/rightShoulder");
            RequireBinding(toggleMenu, "<Keyboard>/tab"); RequireBinding(toggleMenu, "<Gamepad>/start");

            // World (large map). Defaults keep the former keyboard hotkeys.
            RequireBinding(sprint, "<Keyboard>/leftShift"); RequireBinding(sprint, "<Keyboard>/rightShift");
            RequireBinding(sprint, "<Gamepad>/leftStickPress");
            RequireBinding(interactAlt, "<Keyboard>/space");
            RequireBinding(quickSave, "<Keyboard>/f5"); RequireBinding(quickSave, "<Gamepad>/select");
            RequireBinding(reconPulse, "<Keyboard>/r"); RequireBinding(reconPulse, "<Gamepad>/buttonNorth");
            string[] supplyPads = { "<Gamepad>/leftShoulder", "<Gamepad>/rightShoulder",
                "<Gamepad>/leftTrigger", "<Gamepad>/rightTrigger", "<Gamepad>/buttonWest",
                "<Gamepad>/rightStickPress" };
            for (int i = 0; i < SupplySlotCount; i++)
            {
                RequireBinding(supplySlots[i], "<Keyboard>/" + (i + 1));
                RequireBinding(supplySlots[i], supplyPads[i]);
            }
            string[] modalKeys = { "j", "m", "b", "k", "t", "n", "o", "l", "u", "c", "h", "v", "p", "x", "g", "y" };
            for (int i = 0; i < ModalToggleCount; i++)
                RequireBinding(modalToggles[i], "<Keyboard>/" + modalKeys[i]);
        }

        internal static void KeepDialogFocus(Transform dialog, Button firstVisible)
        {
            EventSystem system = EventSystem.current;
            if (!Application.isPlaying || system == null || system.alreadySelecting)
                return;

            GameObject current = system.currentSelectedGameObject;
            bool insideDialog = current != null && current.transform.IsChildOf(dialog);
            if (insideDialog && current.activeInHierarchy)
                return;

            if (firstVisible != null)
                system.SetSelectedGameObject(firstVisible.gameObject);
            else if (insideDialog)
                system.SetSelectedGameObject(null);
        }

        public static EventSystem EnsureEventSystem(Transform owner)
        {
            // ORK/Makinom may park an inactive UI owner and reactivate it
            // later. Excluding inactive objects here leaves a duplicate
            // EventSystem able to steal focus after scene handoff.
            var systems = UnityEngine.Object.FindObjectsByType<EventSystem>(
                FindObjectsInactive.Include);
            EventSystem current = EventSystem.current;
            // Prefer an ACTIVE Rpg UI owner, never one on an inactive
            // GameObject. Enabling its component cannot activate the host.
            EventSystem eventSystem = systems.FirstOrDefault(system =>
                system.gameObject.activeInHierarchy &&
                system.name == "EchoWell EventSystem" &&
                system.GetComponent<InputSystemUIInputModule>() != null) ??
                (current != null && current.gameObject.activeInHierarchy &&
                    current.GetComponent<InputSystemUIInputModule>() != null ? current : null) ??
                systems.FirstOrDefault(system =>
                    system.gameObject.activeInHierarchy &&
                    system.GetComponent<InputSystemUIInputModule>() != null) ??
                (current != null && current.gameObject.activeInHierarchy ? current : null) ??
                systems.FirstOrDefault(system => system.gameObject.activeInHierarchy);

            if (eventSystem == null)
            {
                var instance = new GameObject("EchoWell EventSystem", typeof(EventSystem));
                if (owner != null) instance.transform.SetParent(owner, false);
                eventSystem = instance.GetComponent<EventSystem>();
            }

            // ORK may create its own EventSystem after the scene has loaded.
            // Keep the project-owned New Input System instance and retire any
            // duplicates instead of failing the whole trial or running two UIs.
            foreach (EventSystem duplicate in systems)
            {
                if (duplicate == null || duplicate == eventSystem)
                    continue;
                foreach (BaseInputModule duplicateModule in duplicate.GetComponents<BaseInputModule>())
                {
                    duplicateModule.enabled = false;
                    DestroyObject(duplicateModule);
                }
                duplicate.enabled = false;
                DestroyObject(duplicate);
            }

            if (!eventSystem.enabled)
                eventSystem.enabled = true;
            if (EventSystem.current != eventSystem)
            {
                eventSystem.enabled = false;
                eventSystem.enabled = true;
            }

            foreach (var module in eventSystem.GetComponents<BaseInputModule>())
            {
                if (module is InputSystemUIInputModule) continue;
                module.enabled = false;
                DestroyObject(module);
            }
            var ui = eventSystem.GetComponent<InputSystemUIInputModule>();
            if (ui == null) ui = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            ui.enabled = true;
            if (ui.actionsAsset == null) ui.AssignDefaultActions();
            if (ui.actionsAsset == null) throw new InvalidOperationException("New Input System UI module has no action asset.");
            var active = eventSystem.GetComponents<BaseInputModule>().Where(m => m != null && m.enabled).ToArray();
            if (active.Length != 1 || active[0] != ui)
                throw new InvalidOperationException("EventSystem must have exactly one active New Input UI module.");
            // A previous battle HUD may have disabled navigation on the
            // persistent EventSystem; visible Entry/M00 must restore Submit.
            eventSystem.sendNavigationEvents = true;
            return eventSystem;
        }

        private static void DestroyObject(UnityEngine.Object target)
        {
            if (target == null)
                return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(target);
            else
                UnityEngine.Object.DestroyImmediate(target);
        }

        private static void EnsureLoaded()
        {
            if (initialized) return;
            actions = Resources.Load<InputActionAsset>(ResourcePath);
            if (actions == null) throw new InvalidOperationException("Missing Resources/Input/RpgControls.inputactions asset.");
            entryMap = actions.FindActionMap("Entry", true);
            gameplayMap = actions.FindActionMap("Gameplay", true);
            interact = entryMap.FindAction("Interact", true);
            move = gameplayMap.FindAction("Move", true);
            ring = gameplayMap.FindAction("Ring", true);
            wrap = gameplayMap.FindAction("Wrap", true);
            retry = gameplayMap.FindAction("Retry", true);
            back = gameplayMap.FindAction("Back", true);
            carry = gameplayMap.FindAction("Carry", true);
            gate = gameplayMap.FindAction("Gate", true);
            toggleMenu = gameplayMap.FindAction("ToggleMenu", true);
            worldMap = actions.FindActionMap("World", true);
            sprint = worldMap.FindAction("Sprint", true);
            interactAlt = worldMap.FindAction("InteractAlt", true);
            quickSave = worldMap.FindAction("QuickSave", true);
            reconPulse = worldMap.FindAction("ReconPulse", true);
            for (int i = 0; i < SupplySlotCount; i++)
                supplySlots[i] = worldMap.FindAction("SupplySlot" + (i + 1), true);
            for (int i = 0; i < ModalToggleCount; i++)
            {
                var kind = (RpgMapModalKind)(i + 1);
                if (!Enum.IsDefined(typeof(RpgMapModalKind), kind))
                    throw new InvalidOperationException("RpgMapModalKind changed; update World modal actions.");
                modalToggles[i] = worldMap.FindAction("Modal" + kind, true);
            }
            // Order must match the World* index constants used by ReadWorldMap.
            worldButtons = new[] { ring, interactAlt, toggleMenu, quickSave, back, reconPulse }
                .Concat(supplySlots).Concat(modalToggles).ToArray();
            worldHeldUntilRelease = new bool[worldButtons.Length];
            worldPressed = new bool[worldButtons.Length];
            RestoreSavedBindingOverrides(actions);
            initialized = true;
        }

        // A malformed or obsolete local binding file must never prevent the
        // game from reaching its Entry/Gameplay action maps. Preserve valid
        // player rebinding data; only a proven invalid preference is cleared.
        private static void RestoreSavedBindingOverrides(InputActionAsset target)
        {
            string saved = PlayerPrefs.GetString(BindingOverridesKey, string.Empty);
            if (string.IsNullOrEmpty(saved))
                return;
            try
            {
                string trimmed = saved.Trim();
                if (trimmed.Length < 2 || trimmed[0] != '{' ||
                    trimmed[trimmed.Length - 1] != '}')
                    throw new FormatException("Saved input binding overrides are not JSON.");
                target.LoadBindingOverridesFromJson(saved);
                // Well-formed override JSON can silently disable every path
                // for a required action. In UI mode the game enables only
                // ToggleMenu, so losing all its bindings strands keyboard/pad
                // players in the focus menu. Preserve genuine remaps, but
                // reject a preference that removes every usable control.
                foreach (var required in new[]
                {
                    (Map: "Entry", Action: "Interact"),
                    (Map: "Gameplay", Action: "Move"),
                    (Map: "Gameplay", Action: "Back"),
                    (Map: "Gameplay", Action: "ToggleMenu"),
                    // EchoWell's existing bell/escort puzzle is controlled
                    // through these actual game-owned world input actions.
                    // A valid JSON override that unbinds one of them must
                    // not silently make the authored trial controls unusable.
                    (Map: "Gameplay", Action: "Ring"),
                    (Map: "Gameplay", Action: "Wrap"),
                    (Map: "Gameplay", Action: "Carry"),
                    (Map: "Gameplay", Action: "Gate"),
                    // Retry is the only input route back to a failed trial.
                    // A saved unbound override must not strand the player.
                    (Map: "Gameplay", Action: "Retry")
                })
                {
                    InputAction action = target.FindActionMap(required.Map, true)
                        .FindAction(required.Action, true);
                    if (!HasUsableBinding(action))
                        throw new InvalidOperationException(
                            "Saved input overrides disabled all bindings for " +
                            required.Map + "/" + required.Action + ".");
                }
            }
            catch (Exception error)
            {
                target.RemoveAllBindingOverrides();
                PlayerPrefs.DeleteKey(BindingOverridesKey);
                PlayerPrefs.Save();
                Debug.LogWarning("EchoWell binding overrides are invalid; restored default controls (" +
                    error.GetType().Name + ").");
            }
        }

        // Movement uses 2DVector composite roots followed by individual
        // direction parts. A saved override may disable the composite root
        // and both direct gamepad paths while leaving the orphaned W/A/S/D
        // parts with nonempty effectivePath. Those parts cannot move the player.
        // Require either a direct binding or an enabled composite with a
        // still-bound child; keep legitimate partial keyboard remaps usable.
        private static bool HasUsableBinding(InputAction action)
        {
            var bindings = action.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                var binding = bindings[i];
                if (string.IsNullOrWhiteSpace(binding.effectivePath))
                    continue;
                if (!binding.isComposite && !binding.isPartOfComposite)
                    return true;
                if (!binding.isComposite)
                    continue;
                for (int part = i + 1; part < bindings.Count &&
                    bindings[part].isPartOfComposite; part++)
                {
                    if (!string.IsNullOrWhiteSpace(bindings[part].effectivePath))
                        return true;
                }
            }
            return false;
        }

        private static void RequireBinding(InputAction action, string path)
        {
            if (!action.bindings.Any(b => string.Equals(b.path, path, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Input action " + action.name + " is missing binding " + path + ".");
        }
    }
}
