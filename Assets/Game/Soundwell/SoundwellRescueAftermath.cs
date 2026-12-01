using System;
using System.Collections.Generic;
using GamingIsLove.Makinom;
using UnityEngine;
using UnityEngine.UI;
using static Rpg.Soundwell.SoundwellSignalKeys;

namespace Rpg.Soundwell
{
    /// <summary>Hands the standing ORK rescuers back to the player in the same room after victory.</summary>
    public sealed class SoundwellRescueAftermath : IDisposable
    {
        private const float Reach = 1.65f;
        private readonly OrkPartyBridge party;
        private readonly Action leave;
        private readonly AdventureArt art;
        private readonly RpgLargeMapExplorerController explorer;
        private readonly SoundwellLargeMapLayout layout;
        private readonly GameObject root;
        private readonly SpriteRenderer surveyor;
        private readonly SpriteRenderer cable;
        private readonly GameObject openGate;
        private readonly Camera camera;
        private readonly Rect previousViewport;
        private readonly Canvas canvas;
        private readonly Text prompt;
        private readonly List<Vector2> trail = new List<Vector2>(40);
        private readonly List<GameObject> walkers = new List<GameObject>(3);
        private readonly List<Rigidbody2D> bodies = new List<Rigidbody2D>(3);
        private readonly string interactKey;
        private readonly string moveKey;
        private readonly string exitKey;
        private int screenWidth = -1, screenHeight = -1;
        private int previousPrompt = -1;
        private string previousLanguage;
        private float walkingDistance;
        private bool leaving;

        public Canvas Canvas => canvas;
        public Vector2 Position => explorer.Position;
        public Vector2 SurveyorPosition => surveyor.transform.position;
        public bool Escorting => Maki.Game.Variables.GetInt(EscortKey) == 1;
        public bool GateOpen => Maki.Game.Variables.GetInt(GateKey) == 1;
        public bool Rescued => Maki.Game.Variables.GetInt(RescueKey) == 1;
        private Vector2 Lever => (Vector2)layout.GateLeverTile + Vector2.one * 0.5f;
        private Vector2 Hatch => (Vector2)layout.ExtractionTile + Vector2.one * 0.5f;

        public SoundwellRescueAftermath(OrkPartyBridge party, SoundwellLargeMapLayout layout,
            AdventureArt art, Action returnFromTrial)
        {
            this.party = party;
            this.layout = layout;
            this.art = art;
            leave = returnFromTrial ?? throw new ArgumentNullException(nameof(returnFromTrial));
            if (party == null || !party.EncounterWon || art == null ||
                art.SurveyorFrames == null || art.SurveyorFrames.Length < 4 ||
                art.GateCableFrames == null || art.GateCableFrames.Length < 2 ||
                art.SoundwellTiles == null || art.SoundwellTiles.Length <= (int)SoundwellTileKind.GateOpen)
                throw new InvalidOperationException("Soundwell extraction requires a won ORK battle and the rescue cast.");
            foreach (var member in party.Members)
            {
                if (member == null || member.Status.IsDead || member.GameObject == null)
                    continue;
                walkers.Add(member.GameObject);
                bodies.Add(member.GameObject.GetComponent<Rigidbody2D>());
            }
            explorer = RpgLargeMapExplorerController.ForSoundwell(layout, () => GateOpen);
            if (walkers.Count == 0 || !explorer.TryPlaceAtWalkableTile(
                Vector2Int.FloorToInt(walkers[0].transform.position)))
                throw new InvalidOperationException("No standing rescuer on the Soundwell map.");
            if (bodies[0] != null) bodies[0].position = Position;
            walkers[0].transform.position = Position;
            trail.Add(Position);
            root = new GameObject("Soundwell evacuation");
            root.transform.SetParent(party.transform, false);
            surveyor = Figure("Trapped surveyor", art.SurveyorFrames[0], new Vector2(43.5f, 29.5f), 31, root.transform);
            cable = Figure("Iron gate cable", art.GateCableFrames[0], Lever, 21, root.transform);
            openGate = new GameObject("Raised evacuation gate");
            openGate.transform.SetParent(root.transform, false);
            for (int y = 0; y < layout.Height; y++)
                for (int x = 0; x < layout.Width; x++)
                    if (layout.Tiles[x, y] == SoundwellTileKind.GateClosed)
                    {
                        Vector2 tile = new Vector2(x + 0.5f, y + 0.5f);
                        Figure("Threshold", art.SoundwellTiles[(int)SoundwellTileKind.FloorPlain], tile, 1, openGate.transform);
                        Figure("Open gate", art.SoundwellTiles[(int)SoundwellTileKind.GateOpen], tile, 2, openGate.transform);
                    }
            ShowGate();
            Maki.Game.Variables.Set(DirectCombatCompleteKey, 1);
            Maki.Game.Variables.Set(RescueApproachKey, 2);
            camera = Camera.main;
            if (camera != null) previousViewport = camera.rect;
            var hud = new GameObject("Evacuation HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            hud.transform.SetParent(root.transform, false);
            canvas = hud.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 180;
            var scale = hud.GetComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(960, 540);
            scale.matchWidthOrHeight = 0.5f;
            var strip = SoundwellUiTheme.CreatePanel(hud.transform, "Evacuation dialogue",
                Vector2.zero, SoundwellUiTheme.DefaultBackdropColor);
            strip.rectTransform.anchorMin = Vector2.zero;
            strip.rectTransform.anchorMax = Vector2.right;
            strip.rectTransform.pivot = new Vector2(0.5f, 0f);
            strip.rectTransform.sizeDelta = new Vector2(0f, 68f);
            var border = strip.gameObject.AddComponent<Outline>();
            border.effectColor = new Color(0.58f, 0.53f, 0.39f);
            border.effectDistance = Vector2.one;
            prompt = SoundwellUiTheme.CreateLabel(strip.transform, 18, Vector2.zero, Vector2.zero, Color.white);
            prompt.rectTransform.anchorMin = Vector2.zero;
            prompt.rectTransform.anchorMax = Vector2.one;
            prompt.rectTransform.offsetMin = new Vector2(12, 4);
            prompt.rectTransform.offsetMax = new Vector2(-12, -4);
            prompt.alignment = TextAnchor.MiddleCenter;
            foreach (Transform child in hud.GetComponentsInChildren<Transform>())
                child.gameObject.layer = 5;
            SoundwellInputAdapter.SetGameplayContext();
            interactKey = KeyPair(SoundwellInputAdapter.GameplayKeyboardInteractionLabel(),
                SoundwellInputAdapter.GameplayGamepadInteractionLabel());
            moveKey = SoundwellInputAdapter.GameplayKeyboardMovementLabel();
            exitKey = KeyPair(SoundwellInputAdapter.GameplayKeyboardBackLabel(), SoundwellInputAdapter.GameplayGamepadBackLabel());
            RefreshCamera(0f);
            RefreshPrompt();
        }

        private static string KeyPair(string keyboard, string pad) =>
            string.IsNullOrEmpty(keyboard) ? pad : string.IsNullOrEmpty(pad) ? keyboard : keyboard + " / " + pad;

        private static SpriteRenderer Figure(string name, Sprite sprite, Vector2 position, int order, Transform parent)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.transform.position = position;
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        public void Tick(SoundwellControlFrame input, float deltaTime)
        {
            if (leaving) return;
            if (input.Back || (Rescued && input.Ring))
            {
                leaving = true;
                leave();
                return;
            }
            if (!Rescued)
            {
                Vector2 old = Position;
                explorer.StepMovement(input.Movement, deltaTime);
                if ((Position - old).sqrMagnitude > 0.000001f)
                    MoveGroup(old);
                if (input.Ring)
                    Interact();
            }
            RefreshCamera(deltaTime);
            RefreshPrompt();
        }

        private void MoveGroup(Vector2 previous)
        {
            walkingDistance += Vector2.Distance(previous, Position);
            if (Vector2.Distance(Position, trail[trail.Count - 1]) >= 0.1f)
                trail.Add(Position);
            // Discard only the stretch behind the last companion. Keep the actual
            // turns through the gate so followers don't chase a straight line through the wall.
            float length = Vector2.Distance(Position, trail[trail.Count - 1]);
            for (int i = trail.Count - 2; i >= 0; --i)
            {
                length += Vector2.Distance(trail[i + 1], trail[i]);
                if (length < 4f) continue;
                if (i > 0) trail.RemoveRange(0, i);
                break;
            }
            for (int i = 0; i < walkers.Count; i++)
            {
                Vector2 target = i == 0 ? Position : TrailPosition((Escorting ? 0.9f : 0f) + i);
                if (i > 0) target = FollowWalkable(walkers[i].transform.position, target,
                    Vector2.Distance(previous, Position) * 1.2f);
                if (bodies[i] != null) bodies[i].position = target;
                walkers[i].transform.position = target;
            }
            if (!Escorting) return;
            Vector2 before = SurveyorPosition;
            Vector2 after = FollowWalkable(before, TrailPosition(0.9f),
                Vector2.Distance(previous, Position) * 1.25f);
            surveyor.transform.position = after;
            surveyor.sprite = art.SurveyorFrames[2 + (Mathf.FloorToInt(walkingDistance * 1.5f) & 1)];
            if (Mathf.Abs(after.x - before.x) > 0.001f) surveyor.flipX = after.x < before.x;
        }

        private Vector2 FollowWalkable(Vector2 position, Vector2 target, float distance)
        {
            // Keep the followers on the same collision grid as the leader.
            // Checking X then Y preserves the walkable path around wall corners.
            float remaining = distance;
            while (remaining > 0f && position != target)
            {
                float step = Mathf.Min(remaining, 0.16f);
                remaining -= step;
                Vector2 next = Vector2.MoveTowards(position, target, step);
                var horizontal = new Vector2(next.x, position.y);
                if (explorer.IsPositionWalkable(horizontal)) position = horizontal;
                var vertical = new Vector2(position.x, next.y);
                if (explorer.IsPositionWalkable(vertical)) position = vertical;
            }
            return position;
        }

        private Vector2 TrailPosition(float behind)
        {
            Vector2 last = Position;
            for (int i = trail.Count - 1; i >= 0; i--)
            {
                float distance = Vector2.Distance(last, trail[i]);
                if (distance >= behind) return Vector2.MoveTowards(last, trail[i], behind);
                behind -= distance;
                last = trail[i];
            }
            return last;
        }

        private void Interact()
        {
            if (!Escorting && Vector2.Distance(Position, SurveyorPosition) <= Reach)
            {
                Maki.Game.Variables.Set(SurveyorClueKey, 1);
                Maki.Game.Variables.Set(EscortKey, 1);
                surveyor.sprite = art.SurveyorFrames[1];
            }
            else if (Escorting && !GateOpen && Vector2.Distance(Position, Lever) <= Reach)
            {
                Maki.Game.Variables.Set(GateKey, 1);
                ShowGate();
            }
            else if (Escorting && GateOpen && Vector2.Distance(Position, Hatch) <= Reach &&
                Vector2.Distance(SurveyorPosition, Hatch) <= Reach + 0.25f && party.SettleRescue())
            {
                Maki.Game.Variables.Set(RescueKey, 1);
                surveyor.sprite = art.SurveyorFrames[1];
            }
        }

        private void ShowGate()
        {
            openGate.SetActive(GateOpen);
            cable.sprite = art.GateCableFrames[GateOpen ? 1 : 0];
        }

        private void RefreshCamera(float dt)
        {
            if (camera == null) return;
            if (screenWidth != Screen.width || screenHeight != Screen.height)
            {
                screenWidth = Screen.width;
                screenHeight = Screen.height;
                Canvas.ForceUpdateCanvases();
                float bottom = Mathf.Clamp01(70f * canvas.scaleFactor / Mathf.Max(1, Screen.height));
                camera.rect = new Rect(0f, bottom, 1f, 1f - bottom);
            }
            camera.transform.position = explorer.ComputeClampedCameraPosition(camera.transform.position, dt,
                camera.orthographicSize * camera.aspect, camera.orthographicSize);
        }

        private enum Prompt { Seek, Help, South, East, Lift, Hatch, LiftPatient, Return }
        private void RefreshPrompt()
        {
            Prompt state;
            if (Rescued) state = Prompt.Return;
            else if (!Escorting) state = Vector2.Distance(Position, SurveyorPosition) <= Reach ? Prompt.Help : Prompt.Seek;
            else if (!GateOpen && Vector2.Distance(Position, Lever) <= Reach) state = Prompt.Lift;
            else if (!GateOpen) state = Position.y > 16 ? Prompt.South : Prompt.East;
            else state = Vector2.Distance(Position, Hatch) <= Reach &&
                Vector2.Distance(SurveyorPosition, Hatch) <= Reach + 0.25f ? Prompt.LiftPatient : Prompt.Hatch;
            string language = SoundwellUiLocalization.Language;
            if ((int)state == previousPrompt && previousLanguage == language) return;
            previousPrompt = (int)state;
            previousLanguage = language;
            bool zh = language == SoundwellUiLocalization.Chinese;
            prompt.font = SoundwellUiLocalization.PresentationFont(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            switch (state)
            {
                case Prompt.Seek:
                    prompt.text = zh ? moveKey + " 移动　东边的排水沟旁，有人在敲石头。"
                        : moveKey + "  Move · Someone is tapping on stone beside the drain to the east."; break;
                case Prompt.Help:
                    prompt.text = zh ? interactKey + "　扶起测路人" : interactKey + "  Help the surveyor to his feet"; break;
                case Prompt.South:
                    prompt.text = zh ? "测路人：「腿使不上劲。回到西南缺口，走南边的铁闸暗廊。」"
                        : "“My leg won’t hold. Go back to the southwest gap, then down to the iron gate.”"; break;
                case Prompt.East:
                    prompt.text = zh ? "测路人：「往东。这条牵索能把铁闸吊起来。」"
                        : "“East from here. That cable will lift the gate.”"; break;
                case Prompt.Lift:
                    prompt.text = zh ? interactKey + "　收紧牵索，吊起铁闸" : interactKey + "  Haul the cable to raise the gate"; break;
                case Prompt.Hatch:
                    prompt.text = zh ? "测路人：「我能看见光了。」沿暗廊向东，带他到井梯旁。"
                        : "“I can see daylight.” Follow the corridor east and bring him to the ladder."; break;
                case Prompt.LiftPatient:
                    prompt.text = zh ? interactKey + "　托住伤腿，一起攀上井梯" : interactKey + "  Support his leg and take the ladder together"; break;
                default:
                    prompt.text = zh ? "测路人已安全出井。　" + interactKey + "　回港"
                        : "The surveyor is safe above ground.  " + interactKey + "  Return to port"; break;
            }
            if (!Rescued && !string.IsNullOrEmpty(exitKey))
                prompt.text += zh ? "\n" + exitKey + "　撤退" : "\n" + exitKey + "  Retreat";
        }

        public void Dispose()
        {
            leaving = true;
            if (camera != null) camera.rect = previousViewport;
            if (root == null) return;
            root.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(root);
            else UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
