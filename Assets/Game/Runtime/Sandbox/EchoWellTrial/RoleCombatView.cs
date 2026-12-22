using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// One compact command surface for the live ORK encounter, with framed
    /// pixel-RPG health bars, delayed trailing damage gauges, top sheen
    /// highlights, low-HP warning tints, and active-rescuer backing plates.
    /// </summary>
    public sealed class RoleCombatView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform top;
        private readonly RectTransform bottom;
        private readonly UnityEngine.UI.Text threat;
        private readonly UnityEngine.UI.Text exchange;
        private readonly UnityEngine.UI.Image[] cardPlates = new UnityEngine.UI.Image[3];
        private readonly UnityEngine.UI.Text[] cards = new UnityEngine.UI.Text[4];
        private readonly UnityEngine.UI.Image[] healthTracks = new UnityEngine.UI.Image[4];
        private readonly UnityEngine.UI.Image[] healthTrails = new UnityEngine.UI.Image[4];
        private readonly UnityEngine.UI.Image[] healthBars = new UnityEngine.UI.Image[4];
        private readonly UnityEngine.UI.Image[] healthSheens = new UnityEngine.UI.Image[4];
        private readonly float[] displayedTrailRatios = { 1f, 1f, 1f, 1f };
        private readonly UnityEngine.UI.Button[] commands = new UnityEngine.UI.Button[3];
        private readonly UnityEngine.UI.Text[] captions = new UnityEngine.UI.Text[3];
        private readonly OrkRoleEncounter encounter;
        private readonly Canvas canvas;
        private readonly UnityEngine.UI.CanvasScaler scaler;
        private int focusedActor = -2;
        private int lastWidth, lastHeight;
        private float lastScale;
        private bool disposed;

        public Canvas Canvas => canvas;
        public UnityEngine.UI.Button PrimaryButton => commands[0];
        public UnityEngine.UI.Button SecondaryButton => commands[1];
        public UnityEngine.UI.Button RetreatButton => commands[2];
        public UnityEngine.UI.Text ThreatLabel => threat;
        public UnityEngine.UI.Text ExchangeLabel => exchange;
        public bool IsDisposed => disposed || CanvasDestroyed();

        /// <summary>
        /// Advances a trailing damage gauge ratio: snaps up immediately on heal
        /// and drains smoothly toward a lower HP ratio after damage.
        /// </summary>
        public static float EvaluateTrailRatio(float currentTrail, float targetRatio, float deltaTime)
        {
            if (float.IsNaN(targetRatio) || float.IsInfinity(targetRatio))
                return 0f;
            float target = Mathf.Clamp01(targetRatio);
            if (float.IsNaN(currentTrail) || float.IsInfinity(currentTrail) || currentTrail <= target)
                return target;
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f)
                return Mathf.Clamp01(currentTrail);
            return Mathf.MoveTowards(Mathf.Clamp01(currentTrail), target, deltaTime * 0.65f);
        }

        public RoleCombatView(Transform parent, OrkRoleEncounter encounter)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            if (encounter == null)
                throw new ArgumentNullException(nameof(encounter));

            this.encounter = encounter;
            canvasObject = new GameObject("Rescue battle HUD", typeof(RectTransform), typeof(Canvas));
            canvasObject.transform.SetParent(parent, false);
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 180;
            scaler = canvasObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960f, 540f);
            RpgUiTheme.FitReferenceArea(scaler);
            canvasObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            top = Panel("Enemy intent", new Vector2(0.5f, 1f));
            bottom = Panel("Party commands", new Vector2(0.5f, 0f));
            threat = RpgUiTheme.CreateLabel(top, 18, Vector2.zero, new Vector2(850, 48), Color.white);
            threat.alignment = TextAnchor.MiddleCenter;
            exchange = RpgUiTheme.CreateLabel(bottom, 15, new Vector2(0, 50), new Vector2(850, 32), Color.white);

            // Subtle backing plates highlight whichever rescuer is currently choosing.
            for (int i = 0; i < cardPlates.Length; i++)
            {
                var plate = new GameObject("ORK rescuer plate " + i, typeof(RectTransform), typeof(UnityEngine.UI.Image));
                plate.transform.SetParent(bottom, false);
                cardPlates[i] = plate.GetComponent<UnityEngine.UI.Image>();
                cardPlates[i].color = new Color(0.10f, 0.14f, 0.17f, 0.45f);
                cardPlates[i].raycastTarget = false;
                var plateOutline = plate.AddComponent<UnityEngine.UI.Outline>();
                plateOutline.effectColor = new Color(0.45f, 0.42f, 0.34f, 0.45f);
                plateOutline.effectDistance = Vector2.one;
            }

            for (int i = 0; i < 4; i++)
            {
                RectTransform parentPanel = i == 3 ? top : bottom;
                cards[i] = RpgUiTheme.CreateLabel(parentPanel, 15, Vector2.zero, new Vector2(250, 24), Color.white);

                // Framed dark recessed HP track.
                var track = new GameObject("ORK health track " + i, typeof(RectTransform), typeof(UnityEngine.UI.Image));
                track.transform.SetParent(parentPanel, false);
                healthTracks[i] = track.GetComponent<UnityEngine.UI.Image>();
                healthTracks[i].color = new Color(0.06f, 0.08f, 0.10f, 0.96f);
                healthTracks[i].raycastTarget = false;
                var trackOutline = track.AddComponent<UnityEngine.UI.Outline>();
                trackOutline.effectColor = new Color(0.56f, 0.48f, 0.34f, 0.85f);
                trackOutline.effectDistance = Vector2.one;

                // Delayed trailing damage bar (left-aligned inside the track).
                var trail = new GameObject("ORK health trail " + i, typeof(RectTransform), typeof(UnityEngine.UI.Image));
                trail.transform.SetParent(track.transform, false);
                healthTrails[i] = trail.GetComponent<UnityEngine.UI.Image>();
                healthTrails[i].color = new Color(0.98f, 0.86f, 0.56f, 0.92f);
                healthTrails[i].raycastTarget = false;
                ConfigureLeftFill(healthTrails[i].rectTransform);

                // Live HP fill bar (left-aligned inside the track).
                var bar = new GameObject("ORK health " + i, typeof(RectTransform), typeof(UnityEngine.UI.Image));
                bar.transform.SetParent(track.transform, false);
                healthBars[i] = bar.GetComponent<UnityEngine.UI.Image>();
                healthBars[i].color = i == 3 ? new Color(0.88f, 0.34f, 0.31f) : new Color(0.34f, 0.78f, 0.65f);
                healthBars[i].raycastTarget = false;
                ConfigureLeftFill(healthBars[i].rectTransform);

                // Crisp 2px top sheen strip for retro pixel-RPG bar depth.
                var sheen = new GameObject("ORK health sheen " + i, typeof(RectTransform), typeof(UnityEngine.UI.Image));
                sheen.transform.SetParent(bar.transform, false);
                healthSheens[i] = sheen.GetComponent<UnityEngine.UI.Image>();
                healthSheens[i].color = new Color(1f, 1f, 1f, 0.28f);
                healthSheens[i].raycastTarget = false;
                var sheenRect = healthSheens[i].rectTransform;
                sheenRect.anchorMin = new Vector2(0f, 1f);
                sheenRect.anchorMax = new Vector2(1f, 1f);
                sheenRect.pivot = new Vector2(0.5f, 1f);
                sheenRect.offsetMin = new Vector2(0f, -2f);
                sheenRect.offsetMax = Vector2.zero;
            }
            for (int i = 0; i < commands.Length; i++)
            {
                int index = i;
                commands[i] = RpgUiTheme.CreateButton(bottom, "Rescue command " + i,
                    Vector2.zero, new Vector2(250, 36), 17, out captions[i]);
                commands[i].onClick.AddListener(() => HandleCommandClick(index));
                commands[i].gameObject.AddComponent<RpgActionMenuCancelHandler>()
                    .Initialize(HandleCancel);
            }
            RpgInputAdapter.SetUiContext();
            foreach (Transform child in canvasObject.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = 5;
            Layout();
        }

        private static void ConfigureLeftFill(RectTransform rect)
        {
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(1f, 0f);
        }

        private bool CanvasDestroyed() => canvasObject == null || canvas == null;

        private bool IsDestroyedExternally()
        {
            if (CanvasDestroyed() || top == null || bottom == null || threat == null || exchange == null)
                return true;
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i] == null || healthBars[i] == null || healthTracks[i] == null || healthTrails[i] == null)
                    return true;
            }
            for (int i = 0; i < commands.Length; i++)
            {
                if (commands[i] == null || captions[i] == null)
                    return true;
            }
            return false;
        }

        private void HandleCommandClick(int index)
        {
            if (disposed || IsDestroyedExternally())
            {
                Dispose();
                return;
            }
            if (encounter == null)
                return;
            if (index == 2)
            {
                encounter.Leave();
                return;
            }
            if (index == 0 && encounter.CanContinue)
                encounter.ContinueAfterBattle();
            else
                encounter.Choose(index);
        }

        private void HandleCancel()
        {
            if (disposed || IsDestroyedExternally())
            {
                Dispose();
                return;
            }
            if (encounter == null)
                return;
            encounter.Leave();
        }

        private RectTransform Panel(string name, Vector2 anchor)
        {
            var result = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            result.transform.SetParent(canvasObject.transform, false);
            var rect = (RectTransform)result.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            var image = result.GetComponent<UnityEngine.UI.Image>();
            image.color = new Color(0.035f, 0.065f, 0.08f, 0.98f);
            image.raycastTarget = false;
            var outline = result.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color(0.58f, 0.53f, 0.39f);
            outline.effectDistance = Vector2.one;
            return rect;
        }

        private void Layout()
        {
            if (disposed || IsDestroyedExternally())
                return;
            // A very wide, short window must still leave vertical room for the arena.
            scaler.matchWidthOrHeight = Screen.width * 9f > Screen.height * 16f ? 1f : 0.5f;
            Canvas.ForceUpdateCanvases();
            var canvasRect = canvas.transform as RectTransform;
            float rawWidth = canvasRect != null ? canvasRect.rect.width - 20f : 940f;
            if (float.IsNaN(rawWidth) || float.IsInfinity(rawWidth))
                rawWidth = 940f;
            float width = Mathf.Max(300f, rawWidth);
            // Use the tall viewport's free space for legible text and taller
            // targets while retaining the full three-column width.
            float portrait = Mathf.InverseLerp(0.95f, 0.50f,
                (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
            float rowScale = Mathf.Lerp(1f, 2f, portrait);
            top.sizeDelta = new Vector2(width, 86f * rowScale);
            // Leave one additional wrapped feedback line in the phone HUD.
            // The three allies, command buttons and landscape geometry stay anchored.
            bottom.sizeDelta = new Vector2(width, (140f + 26f * portrait) * rowScale);
            top.anchoredPosition = new Vector2(0, -10);
            bottom.anchoredPosition = new Vector2(0, 10);
            foreach (RectTransform child in top)
                child.anchorMin = child.anchorMax = new Vector2(0.5f, 1f);
            foreach (RectTransform child in bottom)
                child.anchorMin = child.anchorMax = new Vector2(0.5f, 0f);
            threat.rectTransform.anchoredPosition = new Vector2(0, -26f * rowScale);
            threat.rectTransform.sizeDelta = new Vector2(width - 20, 44f * rowScale);
            cards[3].rectTransform.anchoredPosition = new Vector2(0, -58f * rowScale);
            healthTracks[3].rectTransform.anchoredPosition = new Vector2(0, -75f * rowScale);
            healthTracks[3].rectTransform.sizeDelta = new Vector2(width * 0.55f, 10f * rowScale);
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * width / 3f;
                float slotWidth = width / 3f - 12f;
                if (cardPlates[i] != null)
                {
                    cardPlates[i].rectTransform.anchoredPosition = new Vector2(x, 76f * rowScale);
                    cardPlates[i].rectTransform.sizeDelta = new Vector2(slotWidth, 40f * rowScale);
                }
                cards[i].rectTransform.anchoredPosition = new Vector2(x, 84f * rowScale);
                cards[i].rectTransform.sizeDelta = new Vector2(slotWidth, 25f * rowScale);
                healthTracks[i].rectTransform.anchoredPosition = new Vector2(x, 66f * rowScale);
                healthTracks[i].rectTransform.sizeDelta = new Vector2(Mathf.Max(40f, width / 3f - 24f), 9f * rowScale);
                var buttonRect = commands[i].GetComponent<RectTransform>();
                if (buttonRect != null)
                {
                    buttonRect.anchoredPosition = new Vector2(x, 25f * rowScale);
                    buttonRect.sizeDelta = new Vector2(slotWidth, 38f * rowScale);
                }
            }
            exchange.rectTransform.anchoredPosition = new Vector2(0, (119f + 13f * portrait) * rowScale);
            exchange.rectTransform.sizeDelta = new Vector2(width - 18, (33f + 25f * portrait) * rowScale);
            ScaleHudFont(threat, 18, rowScale);
            ScaleHudFont(exchange, Mathf.RoundToInt(15f + 6f * portrait), rowScale);
            foreach (var card in cards)
                ScaleHudFont(card, 15, rowScale);
            // Existing caption insets stay attached to their taller buttons.
            foreach (var caption in captions)
                ScaleHudFont(caption, 17, rowScale, 12);
            lastWidth = Screen.width;
            lastHeight = Screen.height;
            lastScale = canvas.scaleFactor;
            float scale = !float.IsNaN(lastScale) && !float.IsInfinity(lastScale) && lastScale > 0f
                ? lastScale : 1f;
            RpgPixelViewport.Fit(Camera.main,
                (bottom.sizeDelta.y + bottom.anchoredPosition.y) * scale,
                (top.sizeDelta.y - top.anchoredPosition.y) * scale,
                new Vector2Int(160, 96));
        }

        private static void ScaleHudFont(UnityEngine.UI.Text label, int baseSize, float scale, int minimum = 10)
        {
            label.fontSize = Mathf.RoundToInt(baseSize * scale);
            // Best Fit uses its separate maximum, not Text.fontSize.
            label.resizeTextMinSize = Mathf.RoundToInt(minimum * scale);
            label.resizeTextMaxSize = label.fontSize;
        }

        public void Refresh(string lastExchange, bool ending)
        {
            if (disposed || IsDestroyedExternally())
            {
                Dispose();
                return;
            }
            if (encounter == null || encounter.Party == null || encounter.Party.Beast == null ||
                encounter.Party.Members == null || encounter.Party.Members.Count < 3)
            {
                return;
            }
            if (Screen.width != lastWidth || Screen.height != lastHeight ||
                !Mathf.Approximately(canvas.scaleFactor, lastScale))
            {
                Layout();
                if (disposed || IsDestroyedExternally())
                {
                    Dispose();
                    return;
                }
            }
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            int active = encounter.Party.ChoosingRescuerIndex;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            threat.font = exchange.font = font;
            if (!ending && encounter.ActiveEnemyAction is { } action)
            {
                (threat.text, exchange.text) = EnemyActionCopy(action, zh);
            }
            else
            {
                threat.text = ending ? (zh ? "交锋结束" : "ENCOUNTER ENDED") :
                    encounter.IsInterrupted ? (zh ? "打断成功 · 下次重击可追击破绽" : "INTERRUPTED · Exploit the opening with a heavy strike") :
                    QueuedThreatCopy(encounter.PendingThreat, encounter.TargetIndex, zh);
                exchange.text = lastExchange ?? string.Empty;
            }

            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < cards.Length; i++)
            {
                var actor = i == 3 ? encounter.Party.Beast : encounter.Party.Members[i];
                if (actor == null || actor.Status == null)
                    continue;
                int hp = actor.Status[1].GetValue();
                int max = Mathf.Max(1, actor.Status[1].GetMaxValue());
                float ratio = Mathf.Clamp01((float)hp / max);
                displayedTrailRatios[i] = EvaluateTrailRatio(displayedTrailRatios[i], ratio, dt);

                cards[i].font = font;
                cards[i].text = (i == 3 ? (zh ? "借声兽" : "Echo beast") : RoleName(i, zh)) + "  " + hp + "/" + max;
                bool isActiveRescuer = i < 3 && i == active && !ending;
                cards[i].color = isActiveRescuer ? new Color(1f, 0.85f, 0.44f) : Color.white;

                if (i < cardPlates.Length && cardPlates[i] != null)
                {
                    cardPlates[i].color = isActiveRescuer
                        ? new Color(0.20f, 0.17f, 0.10f, 0.78f)
                        : new Color(0.08f, 0.11f, 0.14f, 0.36f);
                    var outline = cardPlates[i].GetComponent<UnityEngine.UI.Outline>();
                    if (outline != null)
                        outline.effectColor = isActiveRescuer
                            ? new Color(0.94f, 0.76f, 0.38f, 0.92f)
                            : new Color(0.42f, 0.40f, 0.34f, 0.32f);
                }

                float innerMaxW = Mathf.Max(4f, healthTracks[i].rectTransform.sizeDelta.x - 2f);
                float fillH = Mathf.Max(4f, healthTracks[i].rectTransform.sizeDelta.y - 2f);
                healthTrails[i].rectTransform.sizeDelta = new Vector2(innerMaxW * displayedTrailRatios[i], fillH);
                healthBars[i].rectTransform.sizeDelta = new Vector2(innerMaxW * ratio, fillH);
                if (i == 3)
                {
                    healthBars[i].color = encounter.IsExposed
                        ? new Color(0.96f, 0.62f, 0.24f)
                        : new Color(0.88f, 0.34f, 0.31f);
                }
                else
                {
                    healthBars[i].color = ratio <= 0.35f
                        ? new Color(0.92f, 0.42f, 0.28f)
                        : new Color(0.34f, 0.78f, 0.65f);
                }
            }
            string[] pair = Commands(active, zh);
            bool beastDead = encounter.Party.Beast.Status != null && encounter.Party.Beast.Status.IsDead;
            captions[0].text = ending
                ? beastDead
                    ? (zh ? "去找测路人" : "Find the surveyor")
                    : (zh ? "回港整队" : "Regroup")
                : pair[0];
            captions[1].text = pair[1];
            captions[2].text = zh ? "撤退" : "Retreat";
            foreach (var caption in captions) caption.font = font;
            commands[0].interactable = !encounter.IsPresenting && (ending || encounter.CanChoose(0));
            commands[1].interactable = !ending && encounter.CanChoose(1);
            commands[2].interactable = !encounter.IsPresenting;
            int focusState = ending ? -3 : active;
            if (focusState != focusedActor && (ending || active >= 0) && !encounter.IsPresenting)
            {
                focusedActor = focusState;
                if (ending && UnityEngine.EventSystems.EventSystem.current != null)
                    UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(commands[0].gameObject);
                else
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform,
                        commands[0].interactable ? commands[0] : commands[1]);
            }
        }

        private static string QueuedThreatCopy(OrkRoleEncounter.Threat threat, int target, bool zh)
        {
            switch (threat)
            {
                case OrkRoleEncounter.Threat.Gather:
                    return zh ? "借声兽蓄势 · 本回合不会攻击" : "GATHERING STRENGTH · No attack this turn";
                case OrkRoleEncounter.Threat.Howl:
                    return zh ? "回声嚎叫 → 全队 · 湿布可以封住声口"
                        : "ECHO HOWL → Whole party · Muffle the echo";
                case OrkRoleEncounter.Threat.Lunge:
                    return (zh ? "蓄力猛扑 → " : "CHARGED LUNGE → ") + RoleName(target, zh);
                default:
                    return string.Empty;
            }
        }

        private static (string Threat, string Exchange) EnemyActionCopy(
            (OrkRoleEncounter.Threat Kind, int TargetIndex, bool Interrupted) action, bool zh)
        {
            if (action.Kind == OrkRoleEncounter.Threat.Gather)
                return zh ? ("借声兽正在蓄力", "借声兽压低身体，蓄势待发。")
                    : ("ECHO BEAST GATHERING STRENGTH", "The beast crouches and gathers strength.");

            bool howl = action.Kind == OrkRoleEncounter.Threat.Howl;
            string target = howl ? (zh ? "全队" : "Whole party") : RoleName(action.TargetIndex, zh);
            if (action.Interrupted)
            {
                string cancelled = howl ? (zh ? "回声嚎叫已打断" : "ECHO HOWL INTERRUPTED")
                    : (zh ? "猛扑已打断" : "LUNGE INTERRUPTED");
                return (cancelled + " → " + target, zh ? "袭击已被打断，小队毫发无伤。"
                    : "Interrupted. The party takes no damage.");
            }

            return howl
                ? ((zh ? "回声嚎叫中" : "ECHO HOWL IN PROGRESS") + " → " + target,
                    zh ? "回声冲向全队。" : "The echo sweeps over the party.")
                : ((zh ? "猛扑中" : "LUNGE IN PROGRESS") + " → " + target,
                    zh ? "借声兽猛扑向" + target + "。" : "The beast lunges at the " + target + ".");
        }

        private static string RoleName(int index, bool zh) => index == 0
            ? (zh ? "前卫" : "Vanguard") : index == 1
            ? (zh ? "破阵手" : "Breaker") : (zh ? "支援手" : "Support");

        private static string[] Commands(int index, bool zh)
        {
            if (index == 0) return zh ? new[] { "盾击", "举盾援护" } : new[] { "Shield bash", "Cover party" };
            if (index == 1) return zh ? new[] { "破绽重击", "敲铃断扑" } : new[] { "Heavy strike", "Decoy bell" };
            if (index == 2) return zh ? new[] { "湿布消音", "包扎" } : new[] { "Muffle howl", "Bandage" };
            return zh ? new[] { "等待交锋", "等待交锋" } : new[] { "Resolving...", "Resolving..." };
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            for (int i = 0; i < commands.Length; i++)
            {
                if (commands[i] != null)
                    commands[i].onClick.RemoveAllListeners();
            }
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
