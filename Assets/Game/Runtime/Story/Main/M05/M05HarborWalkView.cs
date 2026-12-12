using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    public enum M05HarborBeat
    {
        RepairStall,
        FisherRumor,
        MarketAccusation,
        Finished
    }

    /// <summary>
    /// The M05 harbor's observed conversations, staged after a real arrival.
    /// This is not evidence of a vessel arriving or of letters being delivered.
    /// The host controls navigation; this view owns no Makinom facts.
    /// </summary>
    public sealed class M05HarborWalkView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly RpgPixelArtManifest artManifest;
        private readonly Image speakerPortrait;
        private readonly Text heading;
        private readonly Text dialogue;
        private readonly Text advanceLabel;
        private readonly Text nextLabel;
        private readonly Button advance;
        private Action onFinished;
        private Action<M05HarborBeat> onBeatObserved;
        private M05HarborBeat beat;
        private readonly bool singleBeat;
        private bool delivering;
        private bool disposed;
        private bool? portraitLayout;
        private RpgDialoguePager pager;

        public M05HarborBeat Beat => beat;
        /// <summary>Reads each overheard conversation a page at a time.</summary>
        public RpgDialoguePager Pager => pager;
        public Text Dialogue => dialogue;
        /// <summary>The place title, or whoever speaks on the page.</summary>
        public Text Heading => heading;
        public Button AdvanceButton => advance;
        public RectTransform Panel => panel;
        public Image SpeakerPortrait => speakerPortrait;
        public bool IsDisposed => disposed || CanvasDestroyed();

        // The original sequential staging remains available to existing M05 hosts.
        public M05HarborWalkView(Transform parent, Action onFinished)
            : this(parent, onFinished, M05HarborBeat.RepairStall, false, null) { }

        // A sequential host can record a completed conversation before the
        // view advances. The view itself owns no new save authority.
        public M05HarborWalkView(Transform parent, Action onFinished,
            Action<M05HarborBeat> onBeatObserved)
            : this(parent, onFinished, M05HarborBeat.RepairStall, false, onBeatObserved) { }

        // The exploration map presents only the scene tied to its physical location.
        public M05HarborWalkView(Transform parent, Action onFinished, M05HarborBeat onlyBeat)
            : this(parent, onFinished, onlyBeat, true, null) { }

        private M05HarborWalkView(Transform parent, Action onFinished,
            M05HarborBeat startBeat, bool singleBeat,
            Action<M05HarborBeat> onBeatObserved)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (startBeat < M05HarborBeat.RepairStall ||
                startBeat >= M05HarborBeat.Finished)
                throw new ArgumentOutOfRangeException(nameof(startBeat));
            this.onFinished = onFinished ?? throw new ArgumentNullException(nameof(onFinished));
            this.onBeatObserved = onBeatObserved;
            this.singleBeat = singleBeat;
            beat = startBeat;
            artManifest = RpgPixelArtManifest.LoadDefault();
            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M05 harbor walk canvas", 132).gameObject;

            var holder = new GameObject("M05 harbor bottom dialogue", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 202f);
            panel.anchoredPosition = new Vector2(0f, 112f);

            // A compact bottom panel rather than a full-screen map cover.
            panelBorder = RpgUiTheme.CreatePanel(panel, "M05 fine border",
                new Vector2(904f, 202f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M05 dark backing",
                new Vector2(900f, 198f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            speakerPortrait = RpgStoryArtResolver.CreateOrUpdatePixelIcon(
                panel, "M05 speaker portrait",
                new Vector2(-372f, 20f), new Vector2(96f, 96f),
                ResolveSpeakerSprite(beat));
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(64f, 76f), new Vector2(714f, 30f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            dialogue = RpgUiTheme.CreateLabel(panel, 17,
                new Vector2(64f, 6f), new Vector2(714f, 110f), ink);
            dialogue.alignment = TextAnchor.MiddleLeft;
            dialogue.horizontalOverflow = HorizontalWrapMode.Wrap;
            advance = RpgUiTheme.CreateButton(panel, "M05 harbor advance",
                new Vector2(312f, -79f), new Vector2(202f, 35f), 16,
                out advanceLabel,
                // Dark ink stays readable as the brass fill brightens on focus and press.
                buttonColor: new Color(0.76f, 0.65f, 0.46f, 1f));
            advance.onClick.AddListener(Advance);
            // Each conversation is read a page at a time at its authored size
            // (no best-fit shrinking); the advance control waits for it. The
            // heading names the place and turns to whoever is overheard.
            pager = RpgDialoguePager.AttachScene(dialogue, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Miner A", "矿工甲", "Miner B", "矿工乙", "Fisherman", "渔民",
                "Miner's daughter", "矿工家属");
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

            float height = portrait ? 720f : 202f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 380f : 112f);

            if (speakerPortrait != null)
            {
                SetRect(speakerPortrait.rectTransform,
                    portrait ? -356f : -372f, portrait ? 264f : 20f,
                    portrait ? 128f : 96f, portrait ? 128f : 96f);
            }

            SetRect(heading.rectTransform,
                portrait ? 82f : 64f, portrait ? 264f : 76f,
                portrait ? 676f : 714f, portrait ? 96f : 30f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(dialogue.rectTransform,
                portrait ? 0f : 64f, portrait ? 12f : 6f,
                portrait ? 840f : 714f, portrait ? 336f : 110f);
            SetType(dialogue, portrait ? 30 : 17);

            SetRect((RectTransform)advance.transform,
                portrait ? 0f : 312f, portrait ? -284f : -79f,
                portrait ? 840f : 202f, portrait ? 80f : 35f);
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
            if (speakerPortrait != null)
                RpgStoryArtResolver.ApplyPixelSprite(speakerPortrait, ResolveSpeakerSprite(beat));
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = dialogue.font = advanceLabel.font = font;
            heading.text = M05HarborWalkCopy.Title(beat, zh);
            dialogue.text = M05HarborWalkCopy.Describe(beat, zh);
            if (pager != null)
                pager.Sync();
            advanceLabel.text = beat == M05HarborBeat.MarketAccusation
                ? (zh ? "离开盐市" : "Leave the market")
                : singleBeat
                    ? (zh ? "返回外港" : "Return to harbor")
                    : (zh ? "继续听" : "Keep listening");
            advance.gameObject.SetActive(beat != M05HarborBeat.Finished);
            advance.interactable = !delivering && beat != M05HarborBeat.Finished;
            if (advance.interactable)
                RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(advance));
        }

        // While more of the conversation waits, Submit / Pad A turns the page.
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

        private Sprite ResolveSpeakerSprite(M05HarborBeat currentBeat)
        {
            if (artManifest == null) return null;
            switch (currentBeat)
            {
                case M05HarborBeat.RepairStall:
                    return artManifest.HarborRepairer;
                case M05HarborBeat.FisherRumor:
                    return artManifest.OuterHarborFisher;
                case M05HarborBeat.MarketAccusation:
                    return artManifest.MiningFamilySaltVendor;
                default:
                    return null;
            }
        }

        private void Advance()
        {
            // Button.onClick.Invoke bypasses interactable: guard reentrancy.
            if (disposed || delivering || beat == M05HarborBeat.Finished)
                return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            // Direct or stale UI callbacks must respect the effective parent
            // interaction lock before witnessing a conversation.
            if (!advance.IsActive() || !advance.IsInteractable())
                return;

            // A failed save must leave this same witnessed beat actionable;
            // do not advance to the next conversation until it is committed.
            delivering = true;
            Refresh();
            try
            {
                onBeatObserved?.Invoke(beat);
                if (!singleBeat && beat < M05HarborBeat.MarketAccusation)
                {
                    beat++;
                    delivering = false;
                    if (!disposed) Refresh();
                    return;
                }
                onFinished?.Invoke();
                onFinished = null;
                beat = M05HarborBeat.Finished;
            }
            catch
            {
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
            onBeatObserved = null;
            RpgUiLocalization.Changed -= Refresh;
            if (advance != null) advance.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }

    public static class M05HarborWalkCopy
    {
        public static string Title(M05HarborBeat beat, bool zh)
        {
            switch (beat)
            {
                case M05HarborBeat.RepairStall:
                    return zh ? "赤盐外港 · 修船摊" : "RED SALT · REPAIR STALL";
                case M05HarborBeat.FisherRumor:
                    return zh ? "赤盐外港 · 雾的传闻" : "RED SALT · FOG RUMOR";
                case M05HarborBeat.MarketAccusation:
                    return zh ? "赤盐盐市 · 摊位前" : "RED SALT · MARKET STALL";
                case M05HarborBeat.Finished:
                    return string.Empty;
                default:
                    throw new ArgumentOutOfRangeException(nameof(beat));
            }
        }

        public static string Describe(M05HarborBeat beat, bool zh)
        {
            switch (beat)
            {
                case M05HarborBeat.RepairStall:
                    return zh
                        ? "修船摊在堤岸尽头。两个矿工蹲在一条翻过来的小艇边上，正跟一颗螺母较劲。\n矿工甲：“把‘税务官’递我！这螺母锈死了，不敲两下不听话！”\n矿工乙：“你手边那把是‘监察员’，漏油的！”\n你停住了脚步。这两个外号，你在很多个很黑的晚上，听一个人一边修东西一边骂过。\n矿工乙：“沈工今早点过这一班的工具。她让咱们收工把漏油的这把送到泵房去。”\n今早。她还在点工具，还在带修理班，还在嫌一把扳手漏油。她还活着，而且很忙。"
                        : "The repair stall is at the far end of the breakwater. Two miners crouch by an upturned skiff, fighting a nut.\nMiner A: \"Pass me the Tax Collector! This nut's rusted solid. Won't listen till you whack it twice!\"\nMiner B: \"The one by your hand is the Inspector. It leaks oil!\"\nYou stop walking. You heard those two names on a great many dark nights, from someone swearing at whatever she was fixing.\nMiner B: \"Shen Li checked our tools this morning. She wants the leaky one taken to the pump room after shift.\"\nThis morning. She is still counting tools, still running the repair crew, still griping about a leaky wrench. She is alive, and busy.";
                case M05HarborBeat.FisherRumor:
                    return zh
                        ? "你沿着堤岸往东南走。几个渔民蹲在堤边补网，其中一个把你叫住了。\n渔民：“别往那边去。那片雾里有人叫名字，应了就回不来。这三个月里，已经有三条船撞礁。”\n东南的海上贴着一片雾，像一块没有拧干的布。是真是假没人说得清，渔民们只是背对着它补网。"
                        : "You walk the breakwater southeast. A few fishermen crouch mending nets; one of them calls you back.\nFisherman: \"Don't go that way. Something in that fog calls your name, and if you answer you don't come back. Three boats have hit the reef in three months.\"\nA fog clings to the sea there like a cloth nobody wrung out. Truth or rumor, no one can say; the fishermen just mend their nets with their backs to it.";
                case M05HarborBeat.MarketAccusation:
                    return zh
                        ? "盐市里有人开始收摊。你在一个摊子前买干粮，顺口问摊主往内营的水路怎么走。\n她抬头看清了你的脸。手里的秤杆停住了，秤砣荡了两下，碰在秤杆上。\n矿工家属（声音发颤）：“你就是那个逃出去的？我爹那个月只吃半碗。”\n你说：“哪个月？那个月营里——”\n她已经低下头，把称好的干粮推到你面前，没要你的钱，转身去照看摊子另一头的客人，再也没看你一眼。"
                        : "The salt market is packing up. Buying dry rations at a stall, you ask the young woman behind it the way to the inner camp.\nShe looks up and sees your face. The steelyard stops; the weight swings twice and knocks against the beam.\nMiner's daughter: \"You're the one who got out? My father ate half a bowl that month.\"\nYou say: \"Which month? What happened in the camp that—\"\nShe has already bowed her head. She pushes the rations across, takes no money, and turns to the customers at the other end of the stall. She never looks at you again.";
                case M05HarborBeat.Finished:
                    return string.Empty;
                default:
                    throw new ArgumentOutOfRangeException(nameof(beat));
            }
        }
    }
}
