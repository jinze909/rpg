using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum M04DockPreflightStage
    {
        DawnSupply,
        VerifyVoyageRoute,
        VerifyPhysicalReadiness,
        Finished
    }

    /// <summary>
    /// Last playable M04 dockside conversation after Qi Que's cup is recorded.
    /// Route is read from this visit's M03 Makinom record by the host.
    /// It cannot turn a chosen route into a verified vessel or an actual
    /// cast-off: those require a separate, real M04 departure manifest.
    /// </summary>
    public sealed class M04DockPreflightView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image stageIcon;
        private readonly Text heading;
        private readonly Text dialogue;
        private readonly Text advanceLabel;
        private readonly Text nextLabel;
        private readonly Button advance;
        private Action onFinished;
        private bool delivering;
        private bool disposed;
        private bool? portraitLayout;
        private RpgDialoguePager pager;

        public M03VoyageChoice Route { get; }
        /// <summary>Reads each dockside beat a page at a time.</summary>
        public RpgDialoguePager Pager => pager;
        public M04DockPreflightStage Stage { get; private set; }
        public Button AdvanceButton => advance;
        public Text Dialogue => dialogue;
        /// <summary>The check's title, or whoever speaks on the page.</summary>
        public Text Heading => heading;
        public RectTransform Panel => panel;
        public Image StageIcon => stageIcon;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M04DockPreflightView(Transform parent,
            M03VoyageChoice route, Action onFinished)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (!Enum.IsDefined(typeof(M03VoyageChoice), route))
                throw new ArgumentOutOfRangeException(nameof(route));
            this.onFinished = onFinished ?? throw new ArgumentNullException(nameof(onFinished));
            Route = route;
            artManifest = RpgPixelArtManifest.LoadDefault();

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M04 dock preflight canvas", 129).gameObject;

            var holder = new GameObject("M04 dock lower dialogue",
                typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(914f, 229f);
            panel.anchoredPosition = new Vector2(0f, 123f);

            // Do not use an opaque full-screen canvas behind the dock map.
            panelBorder = RpgUiTheme.CreatePanel(panel, "M04 preflight thin border",
                new Vector2(914f, 229f),
                new Color(0.67f, 0.60f, 0.45f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M04 preflight dark backing",
                new Vector2(910f, 225f),
                new Color(0.06f, 0.10f, 0.12f, 0.97f)).rectTransform;
            stageIcon = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                panel, "M04 preflight stage icon",
                new Vector2(-376f, 22f), new Vector2(96f, 96f),
                ResolveStageSprite(Stage));

            var paper = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 20,
                new Vector2(64f, 91f), new Vector2(730f, 32f), paper);
            heading.alignment = TextAnchor.MiddleLeft;
            dialogue = RpgUiTheme.CreateLabel(panel, 18,
                new Vector2(64f, 14f), new Vector2(730f, 137f), paper);
            dialogue.alignment = TextAnchor.MiddleLeft;
            dialogue.horizontalOverflow = HorizontalWrapMode.Wrap;
            advance = RpgUiTheme.CreateButton(panel,
                "M04 dock preflight advance",
                new Vector2(295f, -91f), new Vector2(252f, 36f),
                16, out advanceLabel);
            advance.onClick.AddListener(Advance);
            // Each beat is read a page at a time at its authored size (no
            // best-fit shrinking); the advance control waits for the reading.
            // The heading names the check and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(dialogue, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Courier", "随从", "Lu Jun's contact", "陆钧的联络人", "Qi Que", "祁雀");
            // Each spoken line gets its own page, so the nameplate follows it.
            pager.SpeakerPages = true;
            pager.HoldChoices(advance);
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true)
                : null;
            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            RpgUiLocalization.Changed += Refresh;
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            if (portraitLayout == portrait)
                return;
            portraitLayout = portrait;

            float width = portrait ? 904f : 914f;
            float height = portrait ? 720f : 229f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(width, height);
            panelBacking.sizeDelta = new Vector2(width - 4f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 380f : 123f);

            if (stageIcon != null)
            {
                SetRect(stageIcon.rectTransform,
                    portrait ? -356f : -376f, portrait ? 264f : 22f,
                    portrait ? 128f : 96f, portrait ? 128f : 96f);
            }

            SetRect(heading.rectTransform,
                portrait ? 82f : 64f, portrait ? 264f : 91f,
                portrait ? 676f : 730f, portrait ? 96f : 32f);
            SetType(heading, portrait ? 32 : 20);

            SetRect(dialogue.rectTransform,
                portrait ? 0f : 64f, portrait ? 12f : 14f,
                portrait ? 840f : 730f, portrait ? 336f : 137f);
            SetType(dialogue, portrait ? 30 : 18);

            SetRect((RectTransform)advance.transform,
                portrait ? 0f : 295f, portrait ? -284f : -91f,
                portrait ? 840f : 252f, portrait ? 80f : 36f);
            SetType(advanceLabel, portrait ? 30 : 16);

            if (pager != null)
            {
                if (pager.NextButton != null)
                {
                    var nextRect = (RectTransform)pager.NextButton.transform;
                    nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
                    nextRect.sizeDelta = portrait ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
                }
                if (nextLabel != null)
                {
                    SetType(nextLabel, portrait ? 30 : 14);
                    nextLabel.resizeTextForBestFit = !portrait;
                    nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
                    nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
                }
                pager.ReserveNextControlFooter = portrait;
                pager.Sync();
            }
        }

        private static void SetRect(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void SetType(Text label, int size)
        {
            label.fontSize = size;
            label.resizeTextMaxSize = size;
        }

        public void Refresh()
        {
            if (disposed) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (stageIcon != null)
                RpgStoryArtResolver.ApplyPixelSprite(stageIcon, ResolveStageSprite(Stage));
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = dialogue.font = advanceLabel.font = font;
            heading.text = M04DockPreflightCopy.Title(Stage, zh);
            dialogue.text = M04DockPreflightCopy.Describe(Stage, Route, zh);
            if (pager != null)
                pager.Sync();
            advanceLabel.text = Stage == M04DockPreflightStage.VerifyPhysicalReadiness
                ? (zh ? "读完清单" : "Finish reviewing the checklist")
                : (zh ? "继续核对" : "Continue checking");
            advance.gameObject.SetActive(Stage != M04DockPreflightStage.Finished);
            advance.interactable = !delivering && Stage != M04DockPreflightStage.Finished;
            if (advance.interactable)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(advance));
        }

        // While more of the beat waits, Submit / Pad A turns the page.
        private Button ReadingFocus(Button target)
        {
            if (pager != null && pager.IsReading && pager.NextButton != null &&
                pager.NextButton.gameObject.activeInHierarchy)
                return pager.NextButton;
            return target;
        }

        private bool CanvasDestroyed()
        {
            return canvasObject == null || panel == null || panelBorder == null ||
                panelBacking == null || heading == null || dialogue == null ||
                advance == null || advanceLabel == null;
        }

        private Sprite ResolveStageSprite(M04DockPreflightStage currentStage)
        {
            switch (currentStage)
            {
                case M04DockPreflightStage.DawnSupply:
                    return RpgStoryArtResolver.ResolveM07CargoCrateSprite(false, artManifest);
                case M04DockPreflightStage.VerifyVoyageRoute:
                    return RpgStoryArtResolver.ResolveM03TidalChartSprite(true, artManifest);
                case M04DockPreflightStage.VerifyPhysicalReadiness:
                    return RpgStoryArtResolver.ResolveM02LedgerSprite(artManifest);
                default:
                    return null;
            }
        }

        private void Advance()
        {
            if (disposed || delivering || Stage == M04DockPreflightStage.Finished)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (Stage != M04DockPreflightStage.VerifyPhysicalReadiness)
            {
                Stage++;
                Refresh();
                return;
            }
            delivering = true;
            Refresh();
            try
            {
                onFinished?.Invoke();
                onFinished = null;
                Stage = M04DockPreflightStage.Finished;
            }
            catch
            {
                // A failed scene transition keeps the player at the same
                // checkpoint; nothing is booked, saved or sailed by this UI.
                delivering = false;
                if (!disposed) Refresh();
                throw;
            }
            if (!disposed) Refresh();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onFinished = null;
            RpgUiLocalization.Changed -= Refresh;
            if (advance != null) advance.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }

    public static class M04DockPreflightCopy
    {
        public static string Title(M04DockPreflightStage stage, bool zh)
        {
            switch (stage)
            {
                case M04DockPreflightStage.DawnSupply:
                    return zh ? "临潮港 · 黎明的两份善意" : "LINCHAO · TWO OFFERS AT DAWN";
                case M04DockPreflightStage.VerifyVoyageRoute:
                    return zh ? "临潮港 · 核对实际航路" : "LINCHAO · CHECK THE REAL VOYAGE";
                case M04DockPreflightStage.VerifyPhysicalReadiness:
                    return zh ? "临潮港 · 拔锚前的核验" : "LINCHAO · BEFORE CAST-OFF";
                case M04DockPreflightStage.Finished:
                    return string.Empty;
                default:
                    throw new ArgumentOutOfRangeException(nameof(stage));
            }
        }

        public static string Describe(M04DockPreflightStage stage,
            M03VoyageChoice route, bool zh)
        {
            if (!Enum.IsDefined(typeof(M03VoyageChoice), route))
                throw new ArgumentOutOfRangeException(nameof(route));
            switch (stage)
            {
                case M04DockPreflightStage.DawnSupply:
                    return zh
                        ? "黎明拔锚前。雾从海上漫过来，码头的灯一盏一盏变成模糊的光团。\n韩峤的随从赶着一辆板车来了，车上几只补给箱，盖着真实的民用航次印记，红印很新。\n随从：“大人交代：当年在白水渡，是你把他从水里拖上来的。”\n箱子就是箱子，不是船。\n陆钧的联络人站在岸边，等你走到跳板口才开口。\n陆钧的联络人：“人带回来，总要有归属。”\n他说完就走了，袖口那条蓝布在雾里一闪。"
                        : "Dawn, before the anchor comes up. Fog rolls in off the sea, and the dock lamps blur one by one into smudges of light.\nHan Qiao's courier delivers supplies on a handcart: a few crates stamped with a genuine civilian-voyage seal, the red still fresh.\nCourier: \"The master says: at Whitewater Crossing, you were the one who dragged him out of the river.\"\nCrates are only crates, not a ship.\nLu Jun's contact waits on the shore until you reach the gangplank.\nLu Jun's contact: \"Bring people back, and they'll need somewhere to belong.\"\nThen he is gone, the blue cloth at his cuff flashing once in the fog.";
                case M04DockPreflightStage.VerifyVoyageRoute:
                    return RouteCopy(route, zh);
                case M04DockPreflightStage.VerifyPhysicalReadiness:
                    return zh
                        ? "雾里，绞盘吱吱地转。拔锚前，还得沿着码头走一圈，亲眼看过：船体、领航的人、已经上船的船工、吃水、浅水接驳艇、外港约好的接应、能空出来的铺位。\n铺位先给要接的人留着，至少留出一个。\n没点清之前，缆就还拴在桩上。没亲眼见到的，只能记在岸上的单子里。"
                        : "In the fog the capstan creaks. Before the anchor comes up you still have to walk the quay and see it all for yourself: the hull, the pilot, the crew already aboard, the draft, the shallow tender, the receivers promised at the outer harbor, the berths you can clear.\nReserve at least one berth for the people you are going to fetch.\nA full count is not a cast-off; until it's done, the lines stay on the piles. Whatever you haven't seen with your own eyes stays on the shore list.";
                case M04DockPreflightStage.Finished:
                    return string.Empty;
                default:
                    throw new ArgumentOutOfRangeException(nameof(stage));
            }
        }

        private static string RouteCopy(M03VoyageChoice route, bool zh)
        {
            switch (route)
            {
                case M03VoyageChoice.LuJunEscort:
                    return zh
                        ? "陆钧答应的护卫和公开旗号，到了码头上，得变成一条看得见的船。\n你沿着栈桥找过去：护航船在不在，领航的是谁，船上到了几个人，旗号是不是真批了下来。"
                        : "Lu Jun promised guards and a public flag. Here on the quay, that promise has to become a ship you can see.\nYou walk the jetty looking: is the escort ship here, who is piloting, how many crew are aboard, and is it an accepted flag or only a promise?";
                case M03VoyageChoice.QiQueMerchant:
                    return zh
                        ? "祁雀在跳板上冲你招手。领航船是她的船，船底刚补过；阿鸢蹲在舵边理缆绳，船尾拖着一条浅水接驳艇。\n祁雀：“走我的商路，可不等于我本人也跟着上船。我另算钱。”\n阿鸢头也不抬，只是笑。"
                        : "Qi Que waves to you from the gangplank. The lead ship is hers, the hull freshly patched; A Yuan crouches by the helm coiling line, and a shallow tender trails astern.\nQi Que: \"My route, sure. But that does not put me aboard. I cost extra.\"\nA Yuan doesn't look up. He just grins.";
                case M03VoyageChoice.HanQiaoOfficial:
                    return zh
                        ? "韩峤答应过第一条船。官船算不算你的，要看官署的登记盖没盖章，船工到没到。\n那几只补给箱码在栈桥边，红印很新。箱子再多，也拼不成一条船。"
                        : "Han Qiao promised you the first ship. Whether she is truly yours depends on an effective registration, stamped at the harbor office, and a crew that actually turns up.\nHis supply crates sit stacked by the jetty, the red seals fresh. No number of crates adds up to a ship.";
                case M03VoyageChoice.MixedWithOfficial:
                    return zh
                        ? "这趟走的是含官船的混合航路：哪一条是底船，哪几条是护卫，得一条一条分开记。\n官署的章盖没盖，你要亲眼看。民船是民船，官船是官船，账上不能混成一条。"
                        : "This is a mixed route with an official ship in it: which hull carries the voyage and which ones escort her has to be written down ship by ship.\nYou need to see the harbor-office stamp yourself. A civilian ship is civilian, an official one is official; the ledger cannot fold them into one.";
                case M03VoyageChoice.MixedWithCivilian:
                    return zh
                        ? "这趟走的是民船的混合航路。先找到真正扛这一趟的那条民船和她的领航人，再去点护卫、接驳艇和舱位。\n说好的船，得先看见它拴在码头上。"
                        : "This is a mixed route on a civilian hull. First find the one ship actually carrying this voyage and her pilot, then count the escorts, the tender and the berths.\nA ship you were promised has to be seen tied up at the quay first.";
                default:
                    throw new ArgumentOutOfRangeException(nameof(route));
            }
        }
    }
}
