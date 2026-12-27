using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>Story-specific copy keys for one skirmish panel.</summary>
    public sealed class RpgSkirmishCopy
    {
        public string TitleKey;
        public string ObjectiveKey;
        public string WonKey;
        public string LostKey;
        /// <summary>The way out that skips the fight (shown after a loss).</summary>
        public string BackOffKey;
        /// <summary>Optional label of the retry after a loss (default battle.skirmish.retry).</summary>
        public string RetryKey;
        /// <summary>
        /// Optional label of the way back when ORK cannot run the fight. When
        /// set it replaces <see cref="BackOffKey"/> there, for stories where
        /// backing off has a cost the player did not choose.
        /// </summary>
        public string CancelKey;
    }

    /// <summary>
    /// Optional picture of where the fight happens, drawn in its own band of
    /// the panel that no card, line or button covers: the fighters, the
    /// people the party protects, and the way the fight is about.
    /// All sprites may be placeholders; a missing one draws a plain block.
    /// </summary>
    public sealed class RpgSkirmishArena
    {
        public Sprite[] AllySprites = Array.Empty<Sprite>();
        public Sprite[] EnemySprites = Array.Empty<Sprite>();
        /// <summary>What the protected people shelter behind (left edge).</summary>
        public Sprite Cover;
        /// <summary>The protected people, drawn behind the cover.</summary>
        public Sprite[] Sheltered = Array.Empty<Sprite>();
        /// <summary>What the fight is for (right edge), such as a gangway.</summary>
        public Sprite Goal;
        public Color Sky = new Color(0.05f, 0.08f, 0.13f, 1f);
        public Color Ground = new Color(0.30f, 0.30f, 0.29f, 1f);
        /// <summary>Plain shapes on the ground, such as salt heaps.</summary>
        public Color PropColor = new Color(0.82f, 0.80f, 0.74f, 1f);
        public int PropCount = 2;
        /// <summary>Optional pictures for the props, in place of plain shapes.</summary>
        public Sprite[] PropSprites = Array.Empty<Sprite>();
        /// <summary>Optional building drawn again and again along the back of the band.</summary>
        public Sprite BackWall;
        /// <summary>Optional floor tile laid over the ground colour.</summary>
        public Sprite GroundTile;
        /// <summary>Optional lit decoration hung across the top, such as lanterns.</summary>
        public Sprite Overhead;
        /// <summary>Light on the scenery (walls, floor, props, cover, goal); fighters and the overhead keep their own colours.</summary>
        public Color Ambient = Color.white;
    }

    /// <summary>
    /// UGUI panel for an <see cref="RpgSkirmishRunner"/>: every opponent's
    /// telegraphed beat, every ally's HP and command, the round's results,
    /// and the commands of whoever ORK is asking. Holds no fight state: all
    /// numbers come from the director (the rules' preview, which is what ORK
    /// is given) and every command goes through it.
    /// </summary>
    public sealed class RpgSkirmishView : IDisposable
    {
        private const int CommandCount = 4;
        private static readonly Color Ink = new Color(0.93f, 0.89f, 0.81f, 1f);
        private static readonly Color Accent = new Color(0.94f, 0.78f, 0.48f, 1f);
        private static readonly Color Muted = new Color(0.62f, 0.60f, 0.55f, 1f);
        private static readonly Color Threat = new Color(0.95f, 0.56f, 0.44f, 1f);
        private static readonly Color CardFill = new Color(0.10f, 0.13f, 0.15f, 1f);
        private static readonly Color ActiveFill = new Color(0.20f, 0.17f, 0.10f, 1f);

        private sealed class Card
        {
            public RectTransform Root;
            public Image Fill;
            public Text Name;
            public Text Hp;
            public Text Line;
        }

        private enum Picking { None, StrikeTarget, SpecialTarget }

        private readonly RpgSkirmishRunner runner;
        private readonly RpgSkirmishCopy copy;
        private readonly Action<bool> finished;
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly Image border;
        private readonly Image backing;
        private readonly Text heading;
        private readonly Text objective;
        private readonly Text log;
        private readonly Text prompt;
        private readonly Card[] enemyCards;
        // Opponents left to right, cards and figures alike: everyone else in
        // rules order, the leader last, at the back. "While another stands in
        // front of him, blows on him count half" then reads off the band.
        private readonly int[] enemyDisplay;
        private readonly Card[] allyCards;
        private readonly Button[] commands = new Button[CommandCount];
        private readonly Text[] commandLabels = new Text[CommandCount];
        private readonly Action[] commandActions = new Action[CommandCount];
        private Picking picking;
        private int pickingAlly = -1;
        private bool? portraitLayout;
        // The leader's intent and its "hits halved" note, joined to suit the card width.
        private string leaderIntent;
        private string leaderNote;
        private readonly TextGenerator objectiveWrapProbe = new TextGenerator();
        private string objectiveWrapRaw;
        private string objectiveWrapRendered;
        private Font objectiveWrapFont;
        private Vector2 objectiveWrapSize;
        private float objectiveWrapPixelsPerUnit;
        private bool disposed;
        private bool reported;
        private readonly TextGenerator terminalLogProbe = new TextGenerator();
        private string terminalLogRaw;
        private string terminalLogWrapped;
        private Font terminalLogFont;
        private int terminalLogSize;
        private Vector2 terminalLogBounds;
        private readonly RpgSkirmishArena arenaSpec;
        private RectTransform arena;
        private Image arenaGround;
        private readonly List<Image> arenaProps = new List<Image>();
        private Image arenaCover;
        private readonly List<Image> arenaSheltered = new List<Image>();
        private Image arenaGoal;
        private Image[] arenaAllies = Array.Empty<Image>();
        private Image[] arenaEnemies = Array.Empty<Image>();
        private readonly List<Image> arenaWalls = new List<Image>();
        private readonly List<Image> arenaFloor = new List<Image>();
        private readonly List<Image> arenaOverhead = new List<Image>();
        private RpgSkirmishFeedback feedback;
        private int feedbackSteps;
        private float arenaScale = 1f;
        private float arenaFigure;
        private Text[] enemyTags = Array.Empty<Text>();
        private Text[] allyTags = Array.Empty<Text>();
        private readonly Dictionary<Button, Text> focusTags = new Dictionary<Button, Text>();
        public IReadOnlyList<Text> EnemyTags => enemyTags;
        public IReadOnlyList<Text> AllyTags => allyTags;

        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Objective => objective;
        public Text Log => log;
        public Text Prompt => prompt;
        public IReadOnlyList<Button> Commands => commands;
        public bool IsDisposed => disposed || canvasObject == null;

        public RectTransform Arena => arena;
        /// <summary>Every fighter drawn in the arena: the party, then the opponents.</summary>
        public IReadOnlyList<RectTransform> ArenaFighters
        {
            get
            {
                var all = new List<RectTransform>();
                foreach (Image image in arenaAllies) all.Add(image.rectTransform);
                foreach (Image image in arenaEnemies) all.Add(image.rectTransform);
                return all;
            }
        }
        /// <summary>The cover and the people behind it.</summary>
        public IReadOnlyList<RectTransform> ArenaSheltered
        {
            get
            {
                var all = new List<RectTransform>();
                if (arenaCover != null) all.Add(arenaCover.rectTransform);
                foreach (Image image in arenaSheltered) all.Add(image.rectTransform);
                return all;
            }
        }
        public RectTransform ArenaGoal => arenaGoal != null ? arenaGoal.rectTransform : null;
        /// <summary>Every visible text and button of the panel (the HUD).</summary>
        public IReadOnlyList<RectTransform> HudRects
        {
            get
            {
                var all = new List<RectTransform> { heading.rectTransform, objective.rectTransform,
                    log.rectTransform, prompt.rectTransform };
                foreach (Card card in enemyCards) all.Add(card.Root);
                foreach (Card card in allyCards) all.Add(card.Root);
                foreach (Button button in commands)
                    if (button.gameObject.activeSelf) all.Add((RectTransform)button.transform);
                return all;
            }
        }

        public string EnemyLine(int index) => enemyCards[index].Line.text;
        public string AllyLine(int index) => allyCards[index].Line.text;
        public Text EnemyNameLabel(int index) => enemyCards[index].Name;
        public Text EnemyLineLabel(int index) => enemyCards[index].Line;
        public Text AllyNameLabel(int index) => allyCards[index].Name;
        public int EnemyCount => enemyCards.Length;
        /// <summary>The opponent shown at a place, counted left to right (leader last).</summary>
        public int EnemyAtSlot(int slot) => enemyDisplay[slot];

        private static int[] DisplayOrder(int count, int leader)
        {
            var order = new int[count];
            int at = 0;
            for (int i = 0; i < count; i++)
                if (i != leader) order[at++] = i;
            if (leader >= 0 && leader < count) order[at] = leader;
            return order;
        }
        public int AllyCount => allyCards.Length;

        public RpgSkirmishView(Transform parent, RpgSkirmishRunner runner, RpgSkirmishCopy copy,
            Action<bool> finished) : this(parent, runner, copy, finished, null)
        {
        }

        public RpgSkirmishView(Transform parent, RpgSkirmishRunner runner, RpgSkirmishCopy copy,
            Action<bool> finished, RpgSkirmishArena arena)
        {
            arenaSpec = arena;
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.runner = runner != null ? runner : throw new ArgumentNullException(nameof(runner));
            this.copy = copy ?? throw new ArgumentNullException(nameof(copy));
            this.finished = finished ?? throw new ArgumentNullException(nameof(finished));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "Story skirmish canvas", 156).gameObject;
            RpgUiTheme.CreatePanel(canvasObject.transform, "Story skirmish dim",
                new Vector2(4000f, 4000f), new Color(0f, 0f, 0f, 0.55f));
            var holder = new GameObject("Story skirmish panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            border = RpgUiTheme.CreatePanel(panel, "Story skirmish border", Vector2.one, RpgUiTheme.CardBorderColor);
            backing = RpgUiTheme.CreatePanel(panel, "Story skirmish backing", Vector2.one,
                new Color(0.06f, 0.09f, 0.11f, 0.97f));

            enemyDisplay = DisplayOrder(runner.Rules.Enemies.Count, runner.Rules.Leader);
            if (arenaSpec != null)
                BuildArena(runner.Rules.Allies.Count, runner.Rules.Enemies.Count);
            heading = Label(20, Accent, TextAnchor.MiddleLeft);
            objective = Label(14, Ink, TextAnchor.UpperLeft);
            log = Label(14, Ink, TextAnchor.UpperLeft);
            // Wrap at the set size: best fit shrinks unbroken Chinese to one line.
            objective.resizeTextForBestFit = false;
            log.resizeTextForBestFit = false;
            prompt = Label(15, Accent, TextAnchor.MiddleLeft);

            enemyCards = new Card[runner.Rules.Enemies.Count];
            for (int i = 0; i < enemyCards.Length; i++)
                enemyCards[i] = CreateCard("Skirmish opponent card " + i);
            allyCards = new Card[runner.Rules.Allies.Count];
            for (int i = 0; i < allyCards.Length; i++)
                allyCards[i] = CreateCard("Skirmish ally card " + i);

            for (int i = 0; i < CommandCount; i++)
            {
                int index = i;
                commands[i] = RpgUiTheme.CreateButton(panel, "Skirmish command " + i, Vector2.zero,
                    new Vector2(200f, 40f), 14, out commandLabels[i]);
                RpgCjkText.FollowTextSize(commandLabels[i]);
                commands[i].onClick.AddListener(() => HandleCommand(index));
            }

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height));
            runner.Changed += Refresh;
            RpgUiLocalization.Changed += Refresh;
            Refresh();
        }

        private void BuildArena(int allies, int enemies)
        {
            Image sky = RpgUiTheme.CreatePanel(panel, "Skirmish arena", Vector2.one, arenaSpec.Sky);
            arena = sky.rectTransform;
            bool scenery = arenaSpec.BackWall != null || arenaSpec.GroundTile != null || arenaSpec.Overhead != null;
            if (scenery)
                sky.gameObject.AddComponent<RectMask2D>();
            if (arenaSpec.BackWall != null)
                for (int i = 0; i < 8; i++)
                    arenaWalls.Add(Scenery("Skirmish arena wall " + i, arenaSpec.BackWall, arenaSpec.Ambient));
            arenaGround = RpgUiTheme.CreatePanel(arena, "Skirmish arena ground", Vector2.one, arenaSpec.Ground);
            if (arenaSpec.GroundTile != null)
                for (int i = 0; i < 160; i++)
                    arenaFloor.Add(Scenery("Skirmish arena floor " + i, arenaSpec.GroundTile, arenaSpec.Ambient, false));
            if (arenaSpec.Overhead != null)
                for (int i = 0; i < 2; i++)
                    arenaOverhead.Add(Scenery("Skirmish arena overhead " + i, arenaSpec.Overhead, Color.white));
            for (int i = 0; i < Mathf.Max(0, arenaSpec.PropCount); i++)
            {
                Sprite prop = arenaSpec.PropSprites != null && i < arenaSpec.PropSprites.Length ? arenaSpec.PropSprites[i] : null;
                arenaProps.Add(prop != null
                    ? Scenery("Skirmish arena prop " + i, prop, arenaSpec.Ambient)
                    : RpgUiTheme.CreatePanel(arena, "Skirmish arena prop " + i, Vector2.one, arenaSpec.PropColor));
            }
            int sheltered = Mathf.Max(1, arenaSpec.Sheltered.Length);
            for (int i = 0; i < sheltered; i++)
                arenaSheltered.Add(Figure("Skirmish arena sheltered " + i,
                    i < arenaSpec.Sheltered.Length ? arenaSpec.Sheltered[i] : null, false));
            arenaCover = Figure("Skirmish arena cover", arenaSpec.Cover, false);
            arenaGoal = Figure("Skirmish arena goal", arenaSpec.Goal, false);
            arenaAllies = new Image[allies];
            for (int i = 0; i < allies; i++)
                arenaAllies[i] = Figure("Skirmish arena ally " + i,
                    i < arenaSpec.AllySprites.Length ? arenaSpec.AllySprites[i] : null, false);
            arenaEnemies = new Image[enemies];
            for (int i = 0; i < enemies; i++)
                arenaEnemies[i] = Figure("Skirmish arena opponent " + i,
                    i < arenaSpec.EnemySprites.Length ? arenaSpec.EnemySprites[i] : null, true);
            if (scenery)
            {
                // Scenery is lit by the arena's light; the people in it are not.
                foreach (Image image in arenaSheltered) Light(image);
                Light(arenaCover);
                Light(arenaGoal);
            }
            enemyTags = new Text[enemies];
            for (int i = 0; i < enemies; i++)
                enemyTags[i] = Tag("Skirmish arena opponent tag " + i);
            allyTags = new Text[allies];
            for (int i = 0; i < allies; i++)
                allyTags[i] = Tag("Skirmish arena ally tag " + i);
            if (Application.isPlaying)
            {
                feedback = canvasObject.AddComponent<RpgSkirmishFeedback>();
                feedback.Tick = FollowTargetFocus;
            }
        }

        // While a target is being picked, each one in the arena carries the
        // name the buttons use, and the one under the cursor or focus lights up.
        private Text Tag(string name)
        {
            Text tag = RpgUiTheme.CreateLabel(arena, 12, Vector2.zero, new Vector2(100f, 18f), Ink);
            tag.gameObject.name = name;
            tag.alignment = TextAnchor.MiddleCenter;
            tag.horizontalOverflow = HorizontalWrapMode.Overflow;
            tag.raycastTarget = false;
            var outline = tag.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(1f, -1f);
            tag.gameObject.SetActive(false);
            return tag;
        }

        private void LayoutTags()
        {
            float size = Mathf.Max(11f, Mathf.Round(12f * arenaScale));
            void Over(Text tag, Image figure)
            {
                if (tag == null || figure == null) return;
                RectTransform r = figure.rectTransform;
                tag.fontSize = (int)size;
                tag.rectTransform.anchorMin = tag.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                tag.rectTransform.sizeDelta = new Vector2(arenaFigure * 1.6f, size * 1.5f);
                tag.rectTransform.anchoredPosition = r.anchoredPosition + new Vector2(0f, r.sizeDelta.y / 2f + size * 0.6f);
            }
            for (int i = 0; i < enemyTags.Length && i < arenaEnemies.Length; i++) Over(enemyTags[i], arenaEnemies[i]);
            for (int i = 0; i < allyTags.Length && i < arenaAllies.Length; i++) Over(allyTags[i], arenaAllies[i]);
        }

        private void ShowTags(bool enemies, bool allies, RpgSkirmishState state)
        {
            focusTags.Clear();
            for (int i = 0; i < enemyTags.Length; i++)
            {
                bool show = enemies && state != null && state.IsEnemyUp(i);
                enemyTags[i].gameObject.SetActive(show);
                if (show) { enemyTags[i].text = EnemyName(i); enemyTags[i].color = Ink; }
            }
            for (int i = 0; i < allyTags.Length; i++)
            {
                bool show = allies && state != null && state.IsAllyUp(i);
                allyTags[i].gameObject.SetActive(show);
                if (show) { allyTags[i].text = AllyName(i); allyTags[i].color = Ink; }
            }
        }

        private void FollowTargetFocus()
        {
            if (focusTags.Count == 0) return;
            GameObject selected = UnityEngine.EventSystems.EventSystem.current != null
                ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject : null;
            foreach (KeyValuePair<Button, Text> pair in focusTags)
                if (pair.Value != null)
                    pair.Value.color = pair.Key != null && selected == pair.Key.gameObject ? Accent : Ink;
        }

        private void Light(Image image)
        {
            if (image != null && image.sprite != null)
                image.color = arenaSpec.Ambient;
        }

        private Image Scenery(string name, Sprite sprite, Color light, bool preserveAspect = true)
        {
            Image image = RpgUiTheme.CreatePanel(arena, name, Vector2.one, light);
            RpgStoryArtResolver.ApplyPixelSprite(image, sprite);
            image.color = light;
            image.preserveAspect = preserveAspect;
            image.raycastTarget = false;
            return image;
        }

        // Walls stand on the ground line, side by side across the band; the
        // floor tiles cover the ground; the overhead hangs from the top edge.
        private void LayoutScenery(float w, float h, float groundH)
        {
            float groundTop = -h / 2f + groundH;
            if (arenaWalls.Count > 0)
            {
                Rect r = arenaSpec.BackWall.rect;
                float wallH = Mathf.Min(h - groundH + groundH * 0.25f, h * 0.95f);
                float wallW = wallH * r.width / Mathf.Max(1f, r.height);
                int count = Mathf.Min(arenaWalls.Count, Mathf.CeilToInt(w / Mathf.Max(1f, wallW)) + 1);
                float start = -count * wallW / 2f + wallW / 2f;
                for (int i = 0; i < arenaWalls.Count; i++)
                {
                    arenaWalls[i].enabled = i < count;
                    PlaceRect(arenaWalls[i].rectTransform, start + i * wallW, groundTop - groundH * 0.25f + wallH / 2f, wallW, wallH);
                }
            }
            if (arenaFloor.Count > 0)
            {
                int rows = Mathf.Max(1, Mathf.RoundToInt(groundH / 64f));
                float tile = groundH / rows;
                int cols = Mathf.CeilToInt(w / Mathf.Max(1f, tile));
                int used = 0;
                for (int row = 0; row < rows; row++)
                    for (int col = 0; col < cols && used < arenaFloor.Count; col++, used++)
                        PlaceRect(arenaFloor[used].rectTransform, -w / 2f + tile * (col + 0.5f),
                            groundTop - tile * (row + 0.5f), tile + 0.5f, tile + 0.5f);
                for (int i = 0; i < arenaFloor.Count; i++)
                    arenaFloor[i].enabled = i < used;
            }
            for (int i = 0; i < arenaOverhead.Count; i++)
            {
                Rect r = arenaSpec.Overhead.rect;
                float oh = Mathf.Min((h - groundH) * 0.55f, h * 0.4f);
                float ow = oh * r.width / Mathf.Max(1f, r.height);
                float x = (i == 0 ? -1f : 1f) * w * 0.22f;
                PlaceRect(arenaOverhead[i].rectTransform, x, h / 2f - oh / 2f, ow, oh);
            }
        }

        private Image Figure(string name, Sprite sprite, bool faceLeft)
        {
            Image image = RpgUiTheme.CreatePanel(arena, name, Vector2.one,
                sprite != null ? Color.white : new Color(0.45f, 0.42f, 0.38f, 1f));
            if (sprite != null)
            {
                RpgStoryArtResolver.ApplyPixelSprite(image, sprite);
                image.preserveAspect = true;
            }
            image.raycastTarget = false;
            if (faceLeft)
                image.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            return image;
        }

        private static void PlaceRect(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
        }

        // The band is the fight: sheltered people and their cover at the left,
        // the party, the opponents, and the goal at the right. Nothing overlaps.
        // Every figure is sized so the whole row fits the band's width. A tall
        // screen splits it in two rows: the stakes (cover and goal) behind,
        // the two lines of fighters in front, so the figures stay large.
        private void LayoutArenaBand(float y, float w, float h, float k, bool portrait)
        {
            PlaceRect(arena, 0f, y, w, h);
            float groundH = h * (portrait ? 0.8f : 0.42f);
            PlaceRect(arenaGround.rectTransform, 0f, -h / 2f + groundH / 2f, w, groundH);
            LayoutScenery(w, h, groundH);
            arenaScale = k;
            float margin = 8f * k;
            float gap = 6f * k;
            int allies = arenaAllies.Length;
            int enemies = arenaEnemies.Length;
            int sheltered = arenaSheltered.Count;
            // Widths in figure heights: sheltered people step 0.72 and are 0.8
            // wide, the cover 0.8, the goal 1.3, a fighter 1, and open ground
            // of 0.5 between the two lines of fighters.
            float stakesUnits = 0.72f * (sheltered - 1) + 0.8f + 0.8f + 1.3f;
            float fightUnits = allies + enemies + 0.5f;
            float fightGaps = gap * Mathf.Max(0, allies + enemies - 2) + 4f * gap;
            float fig;
            float stakesFeet;
            float fightFeet;
            float fightLeft;
            float fightRight;
            float left = -w / 2f + margin;
            float right = w / 2f - margin;
            if (portrait)
            {
                float rowH = (h - 3f * margin) / 2f;
                fig = Mathf.Min(rowH, 72f * k, (right - left - fightGaps) / fightUnits);
                fightFeet = -h / 2f + margin;
                stakesFeet = fightFeet + fig + margin;
            }
            else
            {
                fig = Mathf.Min(h * 0.62f, 72f * k,
                    (right - left - fightGaps - 2f * gap) / (fightUnits + stakesUnits));
                fightFeet = stakesFeet = -h / 2f + groundH * 0.55f;
            }

            float shelteredW = fig * 0.8f;
            for (int i = 0; i < sheltered; i++)
                PlaceRect(arenaSheltered[i].rectTransform, left + shelteredW / 2f + i * fig * 0.72f,
                    stakesFeet + fig * 0.85f / 2f, shelteredW, fig * 0.85f);
            float coverLeft = left + fig * 0.72f * (sheltered - 1) + shelteredW + gap;
            PlaceRect(arenaCover.rectTransform, coverLeft + fig * 0.4f, stakesFeet + fig * 0.3f,
                fig * 0.8f, fig * 0.6f);
            float goalW = fig * 1.3f;
            PlaceRect(arenaGoal.rectTransform, right - goalW / 2f, stakesFeet + fig / 2f, goalW, fig);

            fightLeft = portrait ? left : coverLeft + fig * 0.8f + 2f * gap;
            fightRight = portrait ? right : right - goalW - 2f * gap;
            float step = fig + gap;
            for (int i = 0; i < allies; i++)
                PlaceRect(arenaAllies[i].rectTransform, fightLeft + fig / 2f + step * i,
                    fightFeet + fig / 2f, fig, fig);
            // Left to right in the same order as the opponents' cards below,
            // the leader last, at the back.
            for (int s = 0; s < enemies; s++)
                PlaceRect(arenaEnemies[enemyDisplay[s]].rectTransform, fightRight - fig / 2f - step * (enemies - 1 - s),
                    fightFeet + fig / 2f, fig, fig);
            arenaFigure = fig;
            LayoutTags();
            float propsLeft = fightLeft + step * allies;
            float propsRight = fightRight - step * enemies;
            for (int i = 0; i < arenaProps.Count; i++)
            {
                float px = Mathf.Lerp(propsLeft, propsRight, (i + 1f) / (arenaProps.Count + 1f));
                float propW = Mathf.Max(0f, Mathf.Min(fig * 0.7f, (propsRight - propsLeft) / (arenaProps.Count + 1f)));
                bool pictured = arenaProps[i].sprite != null;
                float propH = pictured ? propW * 0.75f : fig * 0.24f;
                PlaceRect(arenaProps[i].rectTransform, px, fightFeet + propH / 2f, propW, propH);
            }
        }

        private void RefreshArena(RpgSkirmishState state)
        {
            if (arena == null) return;
            for (int i = 0; i < arenaAllies.Length; i++)
                Fade(arenaAllies[i], state != null && !state.IsAllyUp(i));
            for (int i = 0; i < arenaEnemies.Length; i++)
                Fade(arenaEnemies[i], state != null && !state.IsEnemyUp(i));
        }

        // A round that has just resolved lands in the arena: whoever was hit
        // flashes and the damage floats up from them (presentation only).
        private void PlayNewRound(RpgSkirmishOrkDirector director, Font font)
        {
            int steps = director != null ? director.History.Count : 0;
            if (steps < feedbackSteps || feedback == null || arena == null)
            {
                feedbackSteps = steps;
                return;
            }
            for (int s = feedbackSteps; s < steps; s++)
                PlayStep(director.History[s], font);
            feedbackSteps = steps;
        }

        private static readonly Color HitFlash = new Color(1f, 0.42f, 0.36f, 1f);
        private static readonly Color GuardFlash = new Color(1f, 0.86f, 0.42f, 1f);

        private void PlayStep(RpgSkirmishStep step, Font font)
        {
            var stacked = new Dictionary<Image, int>();
            foreach (RpgSkirmishEvent e in step.Events)
            {
                switch (e.Kind)
                {
                    case RpgSkirmishEventKind.Strike:
                        if (e.Actor >= 0 && e.Actor < arenaAllies.Length)
                            feedback.Lunge(arenaAllies[e.Actor].rectTransform, new Vector2(arenaFigure * 0.3f, 0f));
                        if (e.Target >= 0 && e.Target < arenaEnemies.Length)
                            Land(arenaEnemies[e.Target], "-" + e.Amount, Ink, HitFlash, font, stacked);
                        break;
                    case RpgSkirmishEventKind.Hit:
                        if (e.Actor >= 0 && e.Actor < arenaEnemies.Length)
                            feedback.Lunge(arenaEnemies[e.Actor].rectTransform, new Vector2(-arenaFigure * 0.3f, 0f));
                        if (e.Target >= 0 && e.Target < arenaAllies.Length)
                            Land(arenaAllies[e.Target], "-" + e.Amount, e.Covered ? Accent : Threat,
                                e.Covered ? GuardFlash : HitFlash, font, stacked);
                        break;
                    case RpgSkirmishEventKind.Special:
                        if (e.ByAlly && e.Actor >= 0 && e.Actor < arenaAllies.Length)
                            feedback.FlashImage(arenaAllies[e.Actor], GuardFlash);
                        break;
                }
            }
        }

        private void Land(Image target, string text, Color textColor, Color flash, Font font,
            Dictionary<Image, int> stacked)
        {
            if (target == null) return;
            feedback.FlashImage(target, flash);
            stacked.TryGetValue(target, out int already);
            stacked[target] = already + 1;
            RectTransform rect = target.rectTransform;
            int size = Mathf.RoundToInt(18f * arenaScale);
            Vector2 at = rect.anchoredPosition + new Vector2(0f, rect.sizeDelta.y * 0.35f + already * size);
            feedback.Pop(arena, at, rect.sizeDelta.y * 0.3f, text, textColor, size, font);
        }

        private static void Fade(Image image, bool down)
        {
            Color c = image.color;
            c.a = down ? 0.3f : 1f;
            image.color = c;
        }

        private Text Label(int size, Color color, TextAnchor anchor)
        {
            Text label = RpgUiTheme.CreateLabel(panel, size, Vector2.zero, new Vector2(100f, 20f), color);
            label.alignment = anchor;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            RpgCjkText.FollowTextSize(label);
            return label;
        }

        private Card CreateCard(string name)
        {
            var card = new Card();
            card.Fill = RpgUiTheme.CreatePanel(panel, name, new Vector2(280f, 84f), CardFill);
            card.Root = card.Fill.rectTransform;
            var outline = card.Fill.gameObject.AddComponent<Outline>();
            outline.effectColor = RpgUiTheme.CardBorderColor;
            outline.effectDistance = new Vector2(1f, -1f);
            card.Name = RpgUiTheme.CreateLabel(card.Root, 15, Vector2.zero, new Vector2(100f, 20f), Accent);
            card.Name.alignment = TextAnchor.MiddleLeft;
            RpgCjkText.FollowTextSize(card.Name);
            card.Hp = RpgUiTheme.CreateLabel(card.Root, 14, Vector2.zero, new Vector2(100f, 20f), Ink);
            card.Hp.alignment = TextAnchor.MiddleRight;
            RpgCjkText.FollowTextSize(card.Hp);
            card.Line = RpgUiTheme.CreateLabel(card.Root, 14, Vector2.zero, new Vector2(100f, 20f), Ink);
            card.Line.alignment = TextAnchor.MiddleLeft;
            RpgCjkText.FollowTextSize(card.Line);
            return card;
        }

        /// <summary>Landscape keeps one row of opponents above one row of the
        /// party; a tall screen stacks every card so the type stays large.</summary>
        public void LayoutForViewportAspect(float aspect)
        {
            if (IsDisposed || float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f) return;
            feedback?.SettleMoves();
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool portrait = aspect <= 0.60f;
            float height = portrait ? 1640f : (arena != null ? 530f : 500f);
            if (portrait)
            {
                // Near 3:5 the expanded canvas is shorter than the tall template.
                // Refit on every viewport change, even when the portrait mode is unchanged.
                float logicalHeight = RpgUiTheme.LogicalCanvasSize(aspect).y;
                float fit = Mathf.Min(1f, (logicalHeight - 8f) / height);
                panel.localScale = new Vector3(fit, fit, 1f);
            }
            if (portraitLayout == portrait)
            {
                ApplyObjectiveText();
                return;
            }
            portraitLayout = portrait;
            float k = portrait ? 1.9f : 1f;
            float width = 904f;
            panel.sizeDelta = border.rectTransform.sizeDelta = new Vector2(width, height);
            backing.rectTransform.sizeDelta = new Vector2(width - 4f, height - 4f);
            panel.anchoredPosition = Vector2.zero;
            float top = height / 2f;
            float inner = width - 48f;

            Place(heading, 0f, top - 26f * k, inner, 30f * k, Size(20, k));
            // Portrait: the objective wraps to three lines at the larger type.
            float objectiveH = portrait ? 150f : 44f;
            Place(objective, 0f, top - 50f * k - objectiveH / 2f, inner, objectiveH, Size(14, k));
            ApplyObjectiveText();

            float y = top - 50f * k - objectiveH - (portrait ? 18f : 8f);
            if (arena != null)
            {
                LayoutWithArena(portrait, k, y, inner);
                ApplyLeaderIntent();
                return;
            }
            if (portrait)
            {
                float cardH = 120f;
                for (int i = 0; i < enemyCards.Length; i++)
                    PlaceCard(enemyCards[enemyDisplay[i]], 0f, y - cardH / 2f - i * (cardH + 10f), inner, cardH, k);
                y -= enemyCards.Length * (cardH + 10f) + 14f;
                for (int i = 0; i < allyCards.Length; i++)
                    PlaceCard(allyCards[i], 0f, y - cardH / 2f - i * (cardH + 10f), inner, cardH, k);
                y -= allyCards.Length * (cardH + 10f) + 10f;
                Place(log, 0f, y - 100f, inner, 200f, Size(14, k));
                y -= 210f;
                Place(prompt, 0f, y - 28f, inner, 56f, Size(15, k));
                y -= 64f;
                const float commandHeight = 132f;
                const float commandPitch = commandHeight + 12f;
                for (int i = 0; i < CommandCount; i++)
                {
                    float x = i % 2 == 0 ? -inner / 4f - 6f : inner / 4f + 6f;
                    float row = y - commandHeight / 2f - (i / 2) * commandPitch;
                    PlaceButton(i, x, row, inner / 2f - 12f, commandHeight, Size(14, k));
                }
            }
            else
            {
                float cardW = (inner - 20f) / 3f;
                for (int i = 0; i < enemyCards.Length; i++)
                    PlaceCard(enemyCards[enemyDisplay[i]], (i - 1) * (cardW + 10f), y - 42f, cardW, 84f, k);
                y -= 84f + 14f;
                for (int i = 0; i < allyCards.Length; i++)
                    PlaceCard(allyCards[i], (i - 1) * (cardW + 10f), y - 42f, cardW, 84f, k);
                y -= 84f + 10f;
                Place(log, 0f, y - 36f, inner, 72f, Size(14, k));
                y -= 80f;
                Place(prompt, 0f, y - 14f, inner, 26f, Size(15, k));
                y -= 34f;
                float buttonW = (inner - 30f) / 4f;
                for (int i = 0; i < CommandCount; i++)
                    PlaceButton(i, (i - 1.5f) * (buttonW + 10f), y - 22f, buttonW, 42f, Size(14, k));
            }
        }

        // With an arena the cards sit in rows of three under the arena band,
        // so the band stays clear of every card, line and button.
        private void LayoutWithArena(bool portrait, float k, float y, float inner)
        {
            float arenaH = portrait ? 380f : 150f;
            LayoutArenaBand(y - arenaH / 2f, inner, arenaH, k, portrait);
            y -= arenaH + (portrait ? 16f : 8f);
            float cardW = (inner - 20f) / 3f;
            // Portrait: a third of the panel is too narrow to share one row
            // between a name like 押运队员（领头） and its HP, so best fit shrank
            // the name and the intent to a few pixels on a phone. Give the name
            // its own full-width row, then the HP, then the intent.
            float cardH = portrait ? 190f : 60f;
            for (int i = 0; i < enemyCards.Length; i++)
                PlaceCard(enemyCards[enemyDisplay[i]], (i - 1) * (cardW + 10f), y - cardH / 2f, cardW, cardH, k, portrait);
            y -= cardH + (portrait ? 12f : 6f);
            for (int i = 0; i < allyCards.Length; i++)
                PlaceCard(allyCards[i], (i - 1) * (cardW + 10f), y - cardH / 2f, cardW, cardH, k, portrait);
            y -= cardH + (portrait ? 12f : 6f);
            if (portrait)
            {
                // The English victory log needs 204 units at 32pt. Use part of the
                // existing gap without moving the prompt or the command buttons.
                bool pierBattle = copy.TitleKey == "m07.pier_battle.title";
                float logHeight = pierBattle ? 212f : 200f;
                Place(log, 0f, y - logHeight / 2f, inner, logHeight, Size(pierBattle ? 17 : 14, k));
                y -= 212f;
                Place(prompt, 0f, y - 28f, inner, 56f, Size(15, k));
                y -= 64f;
                const float commandHeight = 132f;
                float commandPitch = commandHeight + 12f;
                for (int i = 0; i < CommandCount; i++)
                {
                    float x = i % 2 == 0 ? -inner / 4f - 6f : inner / 4f + 6f;
                    float row = y - commandHeight / 2f - (i / 2) * commandPitch;
                    PlaceButton(i, x, row, inner / 2f - 12f, commandHeight, Size(14, k));
                }
            }
            else
            {
                Place(log, 0f, y - 23f, inner, 46f, Size(13, k));
                y -= 50f;
                Place(prompt, 0f, y - 11f, inner, 22f, Size(14, k));
                y -= 26f;
                float buttonW = (inner - 30f) / 4f;
                for (int i = 0; i < CommandCount; i++)
                    PlaceButton(i, (i - 1.5f) * (buttonW + 10f), y - 20f, buttonW, 40f, Size(14, k));
            }
        }

        private static int Size(int size, float k) => Mathf.RoundToInt(size * k);

        private static void Place(Text label, float x, float y, float w, float h, int size)
        {
            label.rectTransform.anchoredPosition = new Vector2(x, y);
            label.rectTransform.sizeDelta = new Vector2(w, h);
            label.fontSize = size;
            label.resizeTextMaxSize = size;
        }

        private static void PlaceCard(Card card, float x, float y, float w, float h, float k,
            bool nameOnItsOwnRow = false)
        {
            card.Root.anchoredPosition = new Vector2(x, y);
            card.Root.sizeDelta = new Vector2(w, h);
            float pad = 12f;
            // Name row on top, the intent line in the rest of the card: never overlapping.
            float nameH = 26f * k;
            float nameY = h / 2f - 6f - nameH / 2f;
            if (nameOnItsOwnRow)
            {
                float hpH = 22f * k;
                float hpY = nameY - nameH / 2f - hpH / 2f;
                Place(card.Name, 0f, nameY, w - pad * 2f, nameH, Size(15, k));
                Place(card.Hp, 0f, hpY, w - pad * 2f, hpH, Size(14, k));
                float top = hpY - hpH / 2f - 2f, bottom = -h / 2f + 6f;
                Place(card.Line, 0f, (top + bottom) / 2f, w - pad * 2f, top - bottom, Size(14, k));
                return;
            }
            Place(card.Name, -w / 4f + pad / 2f, nameY, w / 2f - pad, nameH, Size(15, k));
            Place(card.Hp, w / 4f - pad / 2f, nameY, w / 2f - pad, nameH, Size(14, k));
            float lineTop = h / 2f - 6f - nameH - 2f, lineBottom = -h / 2f + 6f;
            Place(card.Line, 0f, (lineTop + lineBottom) / 2f, w - pad * 2f, lineTop - lineBottom, Size(14, k));
        }

        private void PlaceButton(int index, float x, float y, float w, float h, int size)
        {
            var rect = (RectTransform)commands[index].transform;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            commandLabels[index].fontSize = size;
            commandLabels[index].resizeTextMaxSize = size;
        }

        private static string T(string key) => RpgUiLocalization.Get(key);
        private static string F(string key, params object[] args) => string.Format(T(key), args);

        private void ApplyObjectiveText()
        {
            string raw = T(copy.ObjectiveKey);
            // The ST04 320x568 objective stranded a full stop even though the
            // rest of the objective fit. Keep its punctuation with the text
            // without shrinking the font or changing the shared battle layout.
            if (portraitLayout != true || RpgUiLocalization.Language != RpgUiLocalization.Chinese ||
                copy.ObjectiveKey?.StartsWith("st04.beast_fight.", StringComparison.Ordinal) != true || objective.font == null)
            {
                objective.text = raw;
                return;
            }

            Vector2 size = objective.rectTransform.rect.size;
            float pixelsPerUnit = objective.pixelsPerUnit;
            if (objectiveWrapRaw != raw || objectiveWrapSize != size || objectiveWrapFont != objective.font ||
                objectiveWrapPixelsPerUnit != pixelsPerUnit)
            {
                var settings = objective.GetGenerationSettings(size);
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                objectiveWrapRendered = RpgDialoguePager.WrapChineseKinsoku(raw, objectiveWrapProbe, settings);
                objectiveWrapRaw = raw;
                objectiveWrapSize = size;
                objectiveWrapFont = objective.font;
                objectiveWrapPixelsPerUnit = pixelsPerUnit;
            }
            objective.text = objectiveWrapRendered;
        }

        private string AllyName(int i) => T(runner.Rules.Allies[i].NameKey);
        private string EnemyName(int i) => T(runner.Rules.Enemies[i].NameKey);

        public void Refresh()
        {
            if (IsDisposed) return;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            foreach (Text label in panel.GetComponentsInChildren<Text>(true))
                label.font = font;

            RpgSkirmishOrkDirector director = runner.Director;
            RpgSkirmishState state = director?.State;
            // While fighting: the round being chosen. Once ORK ended it: the last round fought.
            int round = state == null ? 1 :
                runner.Phase == RpgSkirmishPhase.Won || runner.Phase == RpgSkirmishPhase.Lost
                    ? Math.Max(1, state.Round) : state.Round + 1;
            heading.text = F("battle.skirmish.heading", T(copy.TitleKey), round);
            ApplyObjectiveText();

            for (int i = 0; i < enemyCards.Length; i++)
                RefreshEnemy(i, state);
            int choosing = runner.Phase == RpgSkirmishPhase.Fighting && director != null ? director.ChoosingAlly : -1;
            if (choosing != pickingAlly)
            {
                picking = Picking.None;
                pickingAlly = choosing;
            }
            for (int i = 0; i < allyCards.Length; i++)
                RefreshAlly(i, state, choosing);
            RefreshArena(state);
            PlayNewRound(director, font);

            log.text = RoundLog(director);
            ClearCommands();
            switch (runner.Phase)
            {
                case RpgSkirmishPhase.Loading:
                case RpgSkirmishPhase.Restarting:
                    prompt.text = T("battle.skirmish.waiting");
                    break;
                case RpgSkirmishPhase.Fighting:
                    ShowCommands(choosing, state);
                    break;
                case RpgSkirmishPhase.Won:
                    log.text = KeepTerminalPunctuationWithText(RoundLog(director) + "\n" + T(copy.WonKey));
                    prompt.text = string.Empty;
                    Offer(0, T("battle.skirmish.continue"), () => Report(true));
                    break;
                case RpgSkirmishPhase.Lost:
                    log.text = KeepTerminalPunctuationWithText(RoundLog(director) + "\n" + T(copy.LostKey));
                    prompt.text = string.Empty;
                    Offer(0, T(string.IsNullOrEmpty(copy.RetryKey) ? "battle.skirmish.retry" : copy.RetryKey),
                        () => runner.TryRetry());
                    Offer(1, T(copy.BackOffKey), () => Report(false));
                    break;
                case RpgSkirmishPhase.Unavailable:
                    prompt.text = T("battle.skirmish.unavailable");
                    Offer(0, T(string.IsNullOrEmpty(copy.CancelKey) ? copy.BackOffKey : copy.CancelKey),
                        () => Report(false));
                    break;
            }
            FocusFirstCommand();
        }

        private string KeepTerminalPunctuationWithText(string raw)
        {
            // Deliberately scoped to the measured RC05 portrait regression.
            // Leave other matches, opening frames, localization and fonts alone.
            if (portraitLayout != true || copy.TitleKey != "rc05.skirmish.title" ||
                raw.IndexOf('。') < 0 || log.font == null)
                return raw;
            Vector2 bounds = log.rectTransform.rect.size;
            if (raw == terminalLogRaw && terminalLogFont == log.font &&
                terminalLogSize == log.fontSize && terminalLogBounds == bounds)
                return terminalLogWrapped;

            var settings = log.GetGenerationSettings(bounds);
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            string shown = raw;
            // One terminal outcome plus one last-round text paragraph. Add
            // at most one break per paragraph, never alter any visible glyph.
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (!terminalLogProbe.Populate(shown, settings)) break;
                int split = -1;
                var lines = terminalLogProbe.lines;
                for (int i = 1; i < lines.Count; i++)
                {
                    int start = lines[i].startCharIdx;
                    if (start <= 0 || start >= shown.Length || shown[start] != '。') continue;
                    int previous = start - 1;
                    if (char.IsWhiteSpace(shown[previous])) continue;
                    if (char.IsLowSurrogate(shown[previous])) previous--;
                    // A partial Latin word or number must not be glued to a
                    // Chinese stop in a way that breaks the word/number.
                    while (previous > 0 && IsAsciiWordCharacter(shown[previous]) &&
                        IsAsciiWordCharacter(shown[previous - 1]))
                        previous--;
                    if (previous > lines[i - 1].startCharIdx)
                    {
                        split = previous;
                        break;
                    }
                }
                if (split < 0) break;
                shown = shown.Insert(split, "\n");
            }

            terminalLogRaw = raw;
            terminalLogFont = log.font;
            terminalLogSize = log.fontSize;
            terminalLogBounds = bounds;
            terminalLogWrapped = shown;
            return shown;
        }

        private static bool IsAsciiWordCharacter(char character) =>
            character <= '\u007F' && char.IsLetterOrDigit(character);

        private void RefreshEnemy(int i, RpgSkirmishState state)
        {
            Card card = enemyCards[i];
            if (i == runner.Rules.Leader)
                leaderIntent = leaderNote = null;
            RpgSkirmishEnemy enemy = runner.Rules.Enemies[i];
            card.Name.text = EnemyName(i);
            int hp = state != null ? state.EnemyHp(i) : enemy.MaxHp;
            card.Hp.text = F("battle.skirmish.hp", hp, enemy.MaxHp);
            card.Fill.color = CardFill;
            if (state == null || hp <= 0)
            {
                card.Line.text = hp <= 0 ? T("battle.skirmish.down.enemy") : string.Empty;
                card.Line.color = Muted;
                return;
            }
            RpgSkirmishBeat beat = runner.Rules.BeatFor(state, i);
            string line = beat.Kind == RpgSkirmishBeatKind.Rally
                ? T("battle.skirmish.intent.rally")
                : F("battle.skirmish.intent.hit", AllyName(beat.Target), beat.Damage);
            card.Line.text = line;
            card.Line.color = beat.Kind == RpgSkirmishBeatKind.Hit ? Threat : Ink;
            if (i == runner.Rules.Leader && runner.Rules.IsLeaderScreened(state))
            {
                leaderIntent = line;
                leaderNote = T("battle.skirmish.intent.screened");
                ApplyLeaderIntent();
            }
        }

        // An unbroken Chinese line does not wrap, so on the narrow portrait
        // cards best fit shrank intent plus note to a few pixels: the one
        // number the round is played around. There the note gets its own line.
        private void ApplyLeaderIntent()
        {
            if (string.IsNullOrEmpty(leaderIntent)) return;
            bool narrowCard = arena != null && portraitLayout == true;
            enemyCards[runner.Rules.Leader].Line.text = narrowCard
                ? leaderIntent + "\n" + leaderNote.Trim()
                : leaderIntent + leaderNote;
        }

        private void RefreshAlly(int i, RpgSkirmishState state, int choosing)
        {
            Card card = allyCards[i];
            RpgSkirmishAlly ally = runner.Rules.Allies[i];
            card.Name.text = AllyName(i);
            int hp = state != null ? state.AllyHp(i) : ally.MaxHp;
            card.Hp.text = F("battle.skirmish.hp", hp, ally.MaxHp);
            card.Fill.color = i == choosing ? ActiveFill : CardFill;
            card.Line.color = Ink;
            RpgSkirmishCommand? command = runner.Director?.CommittedCommand(i);
            if (state != null && hp <= 0)
            {
                card.Line.text = T("battle.skirmish.down.ally");
                card.Line.color = Muted;
            }
            else if (command.HasValue)
                card.Line.text = CommandText(i, command.Value);
            else if (i == choosing)
            {
                card.Line.text = T("battle.skirmish.your_turn");
                card.Line.color = Accent;
            }
            else
                card.Line.text = string.Empty;
        }

        private string SpecialLabel(int ally) =>
            T("battle.skirmish.special." + SpecialId(runner.Rules.Allies[ally].Special));

        private static string SpecialId(RpgSkirmishSpecial special)
        {
            switch (special)
            {
                case RpgSkirmishSpecial.Cover: return "cover";
                case RpgSkirmishSpecial.CountOff: return "count_off";
                case RpgSkirmishSpecial.CallOut: return "call_out";
                default: return "none";
            }
        }

        private string CommandText(int ally, RpgSkirmishCommand command)
        {
            if (command.Kind == RpgSkirmishCommandKind.Strike)
                return F("battle.skirmish.committed.strike", EnemyName(command.Target));
            switch (runner.Rules.Allies[ally].Special)
            {
                case RpgSkirmishSpecial.Cover:
                    return F("battle.skirmish.committed.cover", AllyName(command.Target));
                case RpgSkirmishSpecial.CallOut:
                    return F("battle.skirmish.committed.call_out", EnemyName(command.Target));
                default:
                    return SpecialLabel(ally);
            }
        }

        private void ShowCommands(int ally, RpgSkirmishState state)
        {
            if (ally < 0 || state == null)
            {
                prompt.text = T("battle.skirmish.waiting");
                return;
            }
            RpgSkirmishRules rules = runner.Rules;
            RpgSkirmishSpecial special = rules.Allies[ally].Special;
            if (picking == Picking.None)
            {
                prompt.text = F("battle.skirmish.prompt", AllyName(ally));
                Offer(0, T("battle.skirmish.strike"), () => { picking = Picking.StrikeTarget; Refresh(); });
                if (special == RpgSkirmishSpecial.None) return;
                bool ready = rules.CanUseSpecial(state, ally);
                string label = ready ? SpecialLabel(ally) : F("battle.skirmish.special.resting", SpecialLabel(ally));
                if (special == RpgSkirmishSpecial.CountOff)
                    Offer(1, label, () => Commit(ally, RpgSkirmishCommand.Special()), ready);
                else
                    Offer(1, label, () => { picking = Picking.SpecialTarget; Refresh(); }, ready);
                return;
            }

            int slot = 0;
            if (picking == Picking.StrikeTarget)
            {
                prompt.text = F("battle.skirmish.pick.strike", AllyName(ally));
                ShowTags(true, false, state);
                for (int place = 0; place < rules.Enemies.Count && slot < CommandCount - 1; place++)
                {
                    int e = enemyDisplay[place];
                    if (!state.IsEnemyUp(e)) continue;
                    int target = e;
                    if (e < enemyTags.Length) focusTags[commands[slot]] = enemyTags[e];
                    Offer(slot++, F("battle.skirmish.target.strike", EnemyName(e), rules.StrikePreview(state, ally, e)),
                        () => Commit(ally, RpgSkirmishCommand.Strike(target)));
                }
            }
            else if (special == RpgSkirmishSpecial.Cover)
            {
                prompt.text = F("battle.skirmish.pick.cover", AllyName(ally));
                ShowTags(false, true, state);
                for (int a = 0; a < rules.Allies.Count && slot < CommandCount - 1; a++)
                {
                    if (a == ally || !state.IsAllyUp(a)) continue;
                    int target = a;
                    if (a < allyTags.Length) focusTags[commands[slot]] = allyTags[a];
                    Offer(slot++, AllyName(a), () => Commit(ally, RpgSkirmishCommand.Special(target)));
                }
            }
            else
            {
                prompt.text = F("battle.skirmish.pick.call_out", AllyName(ally));
                ShowTags(true, false, state);
                for (int place = 0; place < rules.Enemies.Count && slot < CommandCount - 1; place++)
                {
                    int e = enemyDisplay[place];
                    if (!state.IsEnemyUp(e)) continue;
                    int target = e;
                    if (e < enemyTags.Length) focusTags[commands[slot]] = enemyTags[e];
                    Offer(slot++, EnemyName(e), () => Commit(ally, RpgSkirmishCommand.Special(target)));
                }
            }
            Offer(CommandCount - 1, T("battle.skirmish.back"), () => { picking = Picking.None; Refresh(); });
        }

        private void Commit(int ally, RpgSkirmishCommand command)
        {
            picking = Picking.None;
            runner.Director.TryCommit(ally, command);
            Refresh();
        }

        private string RoundLog(RpgSkirmishOrkDirector director)
        {
            RpgSkirmishStep step = director?.LastStep;
            if (step == null) return string.Empty;
            var lines = new List<string>();
            foreach (RpgSkirmishEvent line in step.Events)
            {
                switch (line.Kind)
                {
                    case RpgSkirmishEventKind.Special:
                        RpgSkirmishSpecial special = runner.Rules.Allies[line.Actor].Special;
                        if (special == RpgSkirmishSpecial.Cover)
                            lines.Add(F("battle.skirmish.log.cover", AllyName(line.Actor), AllyName(line.Target)));
                        else if (special == RpgSkirmishSpecial.CallOut)
                            lines.Add(F("battle.skirmish.log.call_out", AllyName(line.Actor), EnemyName(line.Target)));
                        else
                            lines.Add(F("battle.skirmish.log.count_off", AllyName(line.Actor)));
                        break;
                    case RpgSkirmishEventKind.Strike:
                        lines.Add(F(line.Screened ? "battle.skirmish.log.strike_screened" : "battle.skirmish.log.strike",
                            AllyName(line.Actor), EnemyName(line.Target), line.Amount));
                        break;
                    case RpgSkirmishEventKind.StrikeWasted:
                        lines.Add(F("battle.skirmish.log.wasted", AllyName(line.Actor)));
                        break;
                    case RpgSkirmishEventKind.Rally:
                        lines.Add(F("battle.skirmish.log.rally", EnemyName(line.Actor)));
                        break;
                    case RpgSkirmishEventKind.Hit:
                        lines.Add(F(line.Covered ? "battle.skirmish.log.hit_covered" : "battle.skirmish.log.hit",
                            EnemyName(line.Actor), AllyName(line.Target), line.Amount));
                        break;
                    case RpgSkirmishEventKind.HitMissed:
                        lines.Add(F("battle.skirmish.log.missed", EnemyName(line.Actor)));
                        break;
                    case RpgSkirmishEventKind.StandDown:
                        lines.Add(F("battle.skirmish.log.stand_down", EnemyName(line.Actor)));
                        break;
                }
            }
            return string.Join(T("battle.skirmish.log.separator"), lines);
        }

        private void ClearCommands()
        {
            for (int i = 0; i < CommandCount; i++)
            {
                commands[i].gameObject.SetActive(false);
                commands[i].interactable = false;
                commandActions[i] = null;
            }
            ShowTags(false, false, null);
            if (runner.Phase != RpgSkirmishPhase.Fighting)
                prompt.text = string.Empty;
        }

        private void Offer(int index, string label, Action action, bool interactable = true)
        {
            commandLabels[index].text = label;
            commandActions[index] = action;
            commands[index].gameObject.SetActive(true);
            commands[index].interactable = interactable;
        }

        private void HandleCommand(int index)
        {
            if (IsDisposed || index < 0 || index >= CommandCount) return;
            if (!commands[index].IsActive() || !commands[index].IsInteractable()) return;
            commandActions[index]?.Invoke();
        }

        private void FocusFirstCommand()
        {
            for (int i = 0; i < CommandCount; i++)
                if (commands[i].gameObject.activeSelf && commands[i].interactable)
                {
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, commands[i]);
                    return;
                }
        }

        private void Report(bool won)
        {
            if (reported) return;
            reported = true;
            finished(won);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (runner != null)
                runner.Changed -= Refresh;
            RpgUiLocalization.Changed -= Refresh;
            for (int i = 0; i < commands.Length; i++)
                if (commands[i] != null)
                    commands[i].onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
