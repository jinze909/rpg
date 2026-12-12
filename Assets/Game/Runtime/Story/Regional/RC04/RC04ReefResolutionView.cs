using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// RC04 on-reef choice panel, downstream from the three verified fog
    /// rounds and a real scene-owned landing. Never invents a safe boat,
    /// A Yuan's presence, combat victory, Ding Yue's arrival on shore,
    /// willing patrol crew, or money already paid for the decoy.
    ///
    /// The scene callback is the single authority to record the outcome
    /// through RC04DingYueReefSession.TryResolveReef/Makinom.
    /// </summary>
    public sealed class RC04ReefResolutionView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private readonly Text heading;
        private readonly Text story;
        private readonly Button[] buttons = new Button[4];
        private readonly Text[] labels = new Text[4];
        private readonly RC04Resolution[] choices = new[]
        {
            RC04Resolution.KillMimicBeastWithAyuanSong,
            RC04Resolution.KillMimicBeastWithPreparedDecoy,
            RC04Resolution.BringDingYueBack,
            RC04Resolution.LeaveWithSignalBeacon
        };
        private readonly RC04DingYueReefSession session;
        private Func<RC04Resolution, bool> verifiedSceneConditions;
        private Func<RC04Resolution, bool> onResolutionRequested;
        private bool submitting;
        private bool delivered;
        private bool? portraitLayout;
        private bool disposed;
        private RpgDialoguePager pager;
        private readonly Text nextLabel;

        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Story => story;
        /// <summary>Reads the case text a page at a time (presentation only).</summary>
        public RpgDialoguePager Pager => pager;
        public Button SongKillButton => buttons[0];
        public Button DecoyKillButton => buttons[1];
        public Button BringDingYueButton => buttons[2];
        public Button BeaconButton => buttons[3];
        public bool ResolutionDelivered => delivered;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public RC04ReefResolutionView(
            Transform parent,
            RC04DingYueReefSession session,
            Func<RC04Resolution, bool> verifiedSceneConditions,
            Func<RC04Resolution, bool> onResolutionRequested)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.verifiedSceneConditions = verifiedSceneConditions ??
                throw new ArgumentNullException(nameof(verifiedSceneConditions));
            this.onResolutionRequested = onResolutionRequested ??
                throw new ArgumentNullException(nameof(onResolutionRequested));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "RC04 reef resolution canvas", 141).gameObject;

            var holder = new GameObject("RC04 reef resolution bottom panel",
                typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 286f);
            panel.anchoredPosition = new Vector2(0f, 154f);
            panelBorder = RpgUiTheme.CreatePanel(panel, "RC04 resolution border",
                new Vector2(904f, 286f), new Color(0.64f, 0.56f, 0.42f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "RC04 resolution backing",
                new Vector2(900f, 282f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);
            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 115f), new Vector2(842f, 27f), ink);
            heading.alignment = TextAnchor.MiddleLeft;
            story = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 53f), new Vector2(842f, 89f), ink);
            story.alignment = TextAnchor.UpperLeft;
            story.horizontalOverflow = HorizontalWrapMode.Wrap;

            var positions = new[]
            {
                new Vector2(-222f, -50f),
                new Vector2(222f, -50f),
                new Vector2(-222f, -103f),
                new Vector2(222f, -103f)
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                int choice = i;
                buttons[i] = RpgUiTheme.CreateButton(
                    panel, "RC04 resolution " + choices[i], positions[i],
                    new Vector2(426f, 40f), 14, out labels[i]);
                buttons[i].onClick.AddListener(() => Choose(choice));
            }

            // The case is read a page at a time at the panel's own size (no
            // best-fit shrinking) and the choices wait for its last page.
            // The heading names the scene and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(story, heading, null, () =>
            {
                if (!disposed && !CanvasDestroyed())
                    Refresh();
            }, "Ding Yue", "丁岳", "The fisherwoman", "渔婆", "A Yuan", "阿鸢");
            // Each spoken line gets its own page, so the nameplate turns
            // to the speaker while they talk.
            pager.SpeakerPages = true;
            pager.HoldChoices(buttons);
            nextLabel = pager.NextButton != null
                ? pager.NextButton.GetComponentInChildren<Text>(true)
                : null;

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            RpgUiLocalization.Changed += Refresh;
            Refresh();
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f) return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            if (portraitLayout == portrait)
                return;
            portraitLayout = portrait;

            float height = portrait ? 860f : 286f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, portrait ? 440f : 154f);

            SetRect(heading.rectTransform, 0f, portrait ? 382f : 115f, 842f, portrait ? 56f : 27f);
            SetType(heading, portrait ? 32 : 19);

            SetRect(story.rectTransform, 0f, portrait ? 176f : 53f, 842f, portrait ? 320f : 89f);
            SetType(story, portrait ? 29 : 15);

            var legacyPositions = new[]
            {
                new Vector2(-222f, -50f),
                new Vector2(222f, -50f),
                new Vector2(-222f, -103f),
                new Vector2(222f, -103f)
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                Vector2 pos = portrait ? new Vector2(0f, -94f - 86f * i) : legacyPositions[i];
                SetRect((RectTransform)buttons[i].transform, pos.x, pos.y,
                    portrait ? 842f : 426f, portrait ? 72f : 40f);
                SetType(labels[i], portrait ? 28 : 14);
            }

            var nextRect = (RectTransform)pager.NextButton.transform;
            nextRect.pivot = portrait ? new Vector2(1f, 1f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = portrait ? new Vector2(180f, 72f) : new Vector2(64f, 26f);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait
                ? new Vector2(6f, 1f) : new Vector2(8f, 2f);
            nextLabel.rectTransform.offsetMax = portrait
                ? new Vector2(-6f, -1f) : new Vector2(-8f, -2f);
            pager.ReserveNextControlFooter = portrait;
            pager.Sync();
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

        public bool CanChoose(RC04Resolution resolution)
        {
            if (disposed || delivered || submitting || CanvasDestroyed() ||
                !session.TidalWindowLocated ||
                session.IsResolved || verifiedSceneConditions == null ||
                !verifiedSceneConditions(resolution))
                return false;

            switch (resolution)
            {
                case RC04Resolution.KillMimicBeastWithAyuanSong:
                    return session.AyuanSongPlayed && !session.DecoyAmbushPrepared;
                case RC04Resolution.KillMimicBeastWithPreparedDecoy:
                    return session.DecoyAmbushPrepared &&
                        session.DecoyBeastDefeatVerified &&
                        !session.AyuanSongPlayed;
                case RC04Resolution.BringDingYueBack:
                case RC04Resolution.LeaveWithSignalBeacon:
                    return true;
                default:
                    return false;
            }
        }

        public void Refresh()
        {
            if (disposed || IsDestroyedExternally()) return;
            RefreshContent();
            if (pager != null)
                pager.Sync();
        }

        private void RefreshContent()
        {
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = story.font = font;
            foreach (Text label in labels)
                label.font = font;
            heading.text = zh ? "丁岳与借声兽" : "DING YUE AND THE VOICE MIMIC";

            if (delivered || session.IsResolved)
            {
                story.text = Ending(zh);
                foreach (var button in buttons)
                {
                    button.gameObject.SetActive(false);
                    button.interactable = false;
                }
                return;
            }

            if (!session.TidalWindowLocated)
            {
                story.text = zh
                    ? "盐雾压在礁区外围，什么也听不清。得先分清雾里哪一声是活人，丁岳在哪儿都还说不准。"
                    : "Salt fog smothers the edge of the reef, and nothing is clear. First you have to tell which voice out there is alive; where Ding Yue is, nobody can say yet.";
            }
            else
            {
                string preparation = session.AyuanSongPlayed
                    ? (zh ? "\n阿鸢已经站上了船头，唱起歌来，每一遍都不一样。雾里那个声音学不会，开始乱了。"
                          : "\nA Yuan is already standing in the bow, singing, and every verse is different. The voice in the fog can't keep up, and starts to falter.")
                    : session.DecoyAmbushPrepared && session.DecoyBeastDefeatVerified
                        ? (zh ? "\n假声源在雾里一声一声地响，兽追了过去。伏在礁后的船工动了手，雾里那个声音断了。"
                              : "\nThe decoy calls out into the fog, again and again, and the beast goes after it. The crew waiting behind the rocks strike, and the voice in the fog breaks off.")
                        : session.DecoyAmbushPrepared
                            ? (zh ? "\n假声源已经放下了水，愿意动手的船工伏在礁后，等那个声音追过来。"
                                  : "\nThe decoy is in the water, and the crew who agreed to fight lie in wait behind the rocks for the voice to follow it.")
                            : string.Empty;
                story.text = (zh
                    ? "礁岛。你们顺着那道慢半拍的回声，赶在潮窗里靠上了一座孤礁。礁石黑得发亮，长满了贝壳，船底擦过去咯吱作响。\n石洞里有一个活人。他叫丁岳，晏国人。十年前被迫给瑟兰商船当渡引，沉船后一直困在这座礁上，靠石缝里的雨水、低潮时的贝和偶尔捞到的鱼活下来。洞口的贝壳堆得比人还高。\n这十年里，他每夜对着盐雾叫当年死难旧部的名字。一只借声兽学会了他的声音，开始用它在雾里诱船。\n你问他，知不知道那东西用他的声音害撞了三条船。他低着头，很久才开口，嗓子哑得厉害。\n丁岳：“我不是要诱他们。我只是怕雾忘了他们的名字。”\n渔婆从你身后冲了上去，指着他哭喊。\n渔婆：“我儿子是被叫去的，他听见有人叫他，就答应了。他才十九岁，船撞在礁上连尸首都没找全！”\n丁岳没有躲。他跪在贝壳堆上，一句话也没有回。\n掌舵的人看着那片雾算账：这只兽留着，商船每次过海峡都得绕三十里外海；要硬杀，得有人能破掉它学舌的本事。\n潮水在往上涨。杀了兽，丁岳就没了唯一的应答者；带他上岸，还得跟渔婆谈赔偿；不杀而设航标，每年得有人来守，商船从此绕远。"
                    : "The reef. Following that half-beat-late echo, you make the tide window and run up on a lone rock. It is glossy black and crusted with shells, and they grind against the hull.\nIn a cave there is a living man. His name is Ding Yue, a Yan. Ten years ago he was forced to pilot for a Seran merchant ship; since the wreck he has been stranded here, living on rain caught in a cleft, shellfish at low tide and a few stray fish. The shells at the cave mouth are piled higher than a man.\nFor ten years he has called the names of his dead crew into the salt fog, every night. A voice mimic learned his voice, and began to use it to lure boats.\nYou ask whether he knows that thing has used his voice to wreck three boats. He keeps his head down a long time before he speaks, his voice in shreds.\nDing Yue: \"I never meant to lure them. I was only afraid the fog would forget their names.\"\nThe fisherwoman pushes past you and points at him, sobbing.\nThe fisherwoman: \"My son was called out there. He heard someone call his name, and he answered. He was nineteen. The boat broke on the rocks and we never even found all of him!\"\nDing Yue doesn't flinch. He kneels on the pile of shells and says nothing.\nWhoever holds the helm looks out at the fog and does the sums: leave the beast, and every merchant ship crossing the strait swings thirty li out to sea; kill it outright, and someone has to break its trick of copying voices.\nThe tide is rising. Kill the beast, and Ding Yue loses the only thing that ever answered him. Take him ashore, and there is still the fisherwoman's reckoning. Spare it and set a beacon, and someone must keep it every year while the ships go around.") + preparation;
            }

            labels[0].text = zh ? "阿鸢唱歌乱它，杀兽"
                                : "A Yuan's song throws it off; kill it";
            labels[1].text = zh ? "假声源引兽，船工伏击杀兽"
                                : "Decoy and ambush; kill it";
            labels[2].text = zh ? RpgChoiceConsequences.Label("引开兽，带丁岳上岸", "赔偿未了", true)
                                : RpgChoiceConsequences.Label("Lure it off; take Ding Yue ashore",
                                    "her claim still open", false);
            labels[3].text = zh ? RpgChoiceConsequences.Label("留兽设航标", "船队绕远", true)
                                : RpgChoiceConsequences.Label("Set a beacon", "the ships go around", false);

            Button focus = null;
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].gameObject.SetActive(true);
                buttons[i].interactable = !submitting && CanChoose(choices[i]);
                if (focus == null && buttons[i].interactable)
                    focus = buttons[i];
            }
            if (!submitting && focus != null)
                KeepFocus(focus);
        }

        private string Ending(bool zh)
        {
            RC04Resolution? settled = session.CompletedRecord.HasValue
                ? session.CompletedRecord.Value.Resolution
                : (RC04Resolution?)null;
            if (!settled.HasValue)
                return zh ? "潮水正涨，船已经动了。" : "The tide is rising, and the boat is already moving.";
            string ending;
            switch (settled.Value)
            {
                case RC04Resolution.KillMimicBeastWithAyuanSong:
                    ending = zh
                        ? "阿鸢站上船头唱歌，每一遍都不一样。兽学不会，丢了目标，船工趁机伏击。兽死了。\n丁岳失去了他唯一的应答者。\n回程的船上，阿鸢一直没出声，快到岸时才开口。\n阿鸢：“我以后不敢在雾里唱歌了。”"
                        : "A Yuan stands in the bow and sings, every verse different. The beast can't copy it, loses its mark, and the crew strike. The beast is dead.\nDing Yue has lost the only thing that ever answered him.\nA Yuan says nothing on the way back until the shore is close.\nA Yuan: \"I don't think I'll dare sing in fog again.\"";
                    break;
                case RC04Resolution.KillMimicBeastWithPreparedDecoy:
                    ending = zh
                        ? "假声源在雾里一声一声地响，兽追了过去，船工伏在礁后动了手。兽死了。\n丁岳失去了他唯一的应答者。那一夜，礁上第一次没有人叫名字。"
                        : "The decoy calls out into the fog, again and again; the beast goes after it, and the crew strike from behind the rocks. The beast is dead.\nDing Yue has lost the only thing that ever answered him. That night, for the first time, no one calls names from the reef.";
                    break;
                case RC04Resolution.LeaveWithSignalBeacon:
                    ending = zh
                        ? "雾里的回声留着。外围立起了航标，等着愿意年年来守的人。\n商船从此要绕远。丁岳还是每夜叫那些名字，雾里也还有声音答他。"
                        : "The echo in the fog stays. A beacon goes up on the outer rocks, waiting for someone willing to keep it year after year.\nFrom now on the merchant ships go the long way around. Ding Yue still calls the names every night, and something in the fog still answers.";
                    break;
                default:
                    ending = zh
                        ? "你们把假声源放进一只小筏，推向礁石的另一边。雾里那个声音追了过去，越来越远。\n丁岳缩在船舱里，抱着膝盖，一直回头看那座礁。船出了雾，太阳照下来，他眯起眼睛，像是很多年没见过这么亮的光。\n赔偿还没谈完。这笔债，还在。"
                        : "You set the decoy on a little raft and push it toward the far side of the reef. The voice in the fog goes after it, farther and farther away.\nDing Yue huddles in the hold, hugging his knees, looking back at the reef the whole way. The boat comes out of the fog; the sun hits him and he squints, as if he hasn't seen light this bright in years.\nThe reckoning with the fisherwoman isn't settled. That debt is still there.";
                    break;
            }
            return ending + (zh
                ? "\n你翻开名册，丁岳那一页多了一行字，是渔婆的笔迹。"
                : "\nYou open the roster. Ding Yue's page has one more line, in the fisherwoman's hand.");
        }

        // Read on before choosing: while another page waits, its next
        // control keeps the focus instead of the scene's own choice.
        private void KeepFocus(Button choice)
        {
            if (pager != null)
            {
                pager.Sync();
                if (pager.IsReading && pager.NextButton.gameObject.activeInHierarchy)
                    choice = pager.NextButton;
            }
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, choice);
        }

        private void Choose(int index)
        {
            if (disposed || IsDestroyedExternally() || delivered || submitting ||
                index < 0 || index >= choices.Length ||
                !buttons[index].IsActive() || !buttons[index].IsInteractable())
                return;
            RC04Resolution choice = choices[index];
            // Scene facts can change between Refresh and button Submit.
            if (!CanChoose(choice))
            {
                Refresh();
                return;
            }
            submitting = true;
            Refresh();
            try
            {
                if (!onResolutionRequested(choice))
                    return;

                delivered = true;
                verifiedSceneConditions = null;
                onResolutionRequested = null;
            }
            finally
            {
                submitting = false;
                if (!disposed) Refresh();
            }
        }

        private bool IsDestroyedExternally()
        {
            if (!CanvasDestroyed()) return false;
            Dispose();
            return true;
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || panel == null ||
                panelBorder == null || panelBacking == null ||
                heading == null || story == null ||
                pager == null || pager.NextButton == null || nextLabel == null)
                return true;
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] == null || labels[i] == null)
                    return true;
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            RpgUiLocalization.Changed -= Refresh;
            verifiedSceneConditions = null;
            onResolutionRequested = null;
            foreach (Button button in buttons)
                if (button != null) button.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
