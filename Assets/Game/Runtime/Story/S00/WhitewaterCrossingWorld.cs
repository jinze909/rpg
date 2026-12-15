using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// The S00 night crossing: a 104 x 64 river map with the pontoon bridge,
    /// moonlight, flickering braziers and lanterns, drifting river mist, a
    /// far span that sinks at the third bell, and the main cable, Shen Li's
    /// thrown line and the evacuation safe line drawn in the world.
    /// WhitewaterPrelude keeps every phase and reach check; see RpgStageWorld.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class WhitewaterCrossingWorld : RpgStageWorld
    {
        public const string RootName = "S00 Whitewater crossing world";
        public const string WorldCameraName = "S00 Whitewater world camera";

        private static readonly HashSet<string> Replaced = new HashSet<string>(StringComparer.Ordinal)
        {
            "S00 night backdrop", "S00 ferry water", "S00 shallow water", "S00 bridge wash",
            "S00 bridge walkway", "S00 sinking far span", "S00 main cable",
            "S00 Shen Li thrown rescue line", "S00 evacuation safe line",
        };

        private static readonly string[] MirroredPrefixes =
        {
            "Loose cable clamp", "S00 Shen Li", "S00 rescue stretcher", "S00 last boat",
            "S00 Han Qiao in water", "S00 rescue station", "S00 soldier rescue helper",
            "S00 last evacuee", "S00 spare rope at clamp", "S00 bridge defence post",
            "S00 far bank lantern", "S00 forward lookout", "S00 player",
            "S00 far-bank approaching figure", "S00 encircling torch light",
        };

        // The prologue's last boat sails east across the canvas. On the map
        // it is moored in open water north of the deck and leaves upstream,
        // so its stage x travel turns into northward travel. Han Qiao rides
        // with it once he is aboard (stage x past the boat's berth).
        private const float BoatBerthStageX = 295f;
        private const float HanQiaoAboardStageX = 290f;
        private const string SpearmanPrefix = "S00 far-bank approaching figure ";

        private SpriteRenderer mainCable;
        private SpriteRenderer rescueLine;
        private SpriteRenderer safeLine;
        private Sprite whiteSprite;
        private Canvas labelCanvas;
        private Text escortLabel;
        private Text escortSource;
        private float lastFarSpanSink = -1f;
        private readonly List<SpriteRenderer> mist = new List<SpriteRenderer>();

        protected override string ObjectPrefix => "Whitewater";
        protected override string MirrorPrefix => "S00 world ";
        protected override string CameraName => WorldCameraName;
        protected override ICollection<string> ReplacedStageArt => Replaced;
        protected override string PlayerStageName => "S00 player";
        protected override Color GlobalLightColor => new Color(0.60f, 0.69f, 0.96f);
        protected override float GlobalLightIntensity => 0.72f;
        protected override int FarSpanSplitX => Map.FarSpanSplitX;
        protected override bool PlayerCarriesLantern => true;
        protected override bool PropsCastLight => true;

        protected override bool IsMirrored(string stageName)
        {
            foreach (string prefix in MirroredPrefixes)
                if (stageName.StartsWith(prefix, StringComparison.Ordinal))
                    return true;
            return false;
        }

        /// <summary>Build the world for a live prelude; null keeps the flat stage.</summary>
        public static WhitewaterCrossingWorld Attach(Component owner, Canvas canvas) =>
            AttachWorld<WhitewaterCrossingWorld>(owner, canvas != null ? canvas.transform : null, RootName,
                RpgStageMap.WhitewaterPath, RpgStageAtlas.TexturePath, RpgStageAtlas.DataPath);

        // ---------------------------------------------------------------- scene pieces

        internal void SetBridgeDefenseView(bool active)
        {
            if (HoldBattleFocus == active)
                return;
            HoldBattleFocus = active;

            // The rear ranks stand outside the lantern pools. Lift only the
            // armour in the lit sprite shader, leaving the deck in shadow.
            // These world mirrors own their overrides. SpriteRenderer.color
            // stays available for the stage's hit flashes and fades.
            MaterialPropertyBlock fill = null;
            if (active)
            {
                fill = new MaterialPropertyBlock();
                fill.SetVector("_Color", new Vector4(1.85f, 1.85f, 1.6f, 1f));
            }
            foreach (StageMirror mirror in Mirrors)
                if (mirror.Renderer != null && mirror.Name.StartsWith(SpearmanPrefix, StringComparison.Ordinal))
                    mirror.Renderer.SetPropertyBlock(fill);
        }

        protected override void BuildScene()
        {
            whiteSprite = Atlas.Get("white");
            // The river under the bridge and the braziers on both banks.
            AddAmbience(RpgAmbience.RiverNight(1209), 0.32f);
            AddAmbience(RpgAmbience.FireCrackle(77), 0.12f);
            BuildMist();
            BuildLines();
            BuildLabels();
        }

        private void BuildMist()
        {
            IReadOnlyList<Sprite> banks = Atlas.Group("mist");
            if (banks == null || banks.Count == 0)
                return;
            for (int i = 0; i < 9; i++)
            {
                float x = Map.RiverX0 + 2f + (i * 7.3f) % (Map.RiverX1 - Map.RiverX0 - 4);
                float y = (i * 11.7f) % Map.Height;
                SpriteRenderer bank = NewSprite("Whitewater river mist", banks[i % banks.Count], new Vector2(x, y));
                bank.sortingOrder = MistOrder;
                bank.color = new Color(1f, 1f, 1f, 0.55f);
                mist.Add(bank);
            }
        }

        private void BuildLines()
        {
            if (whiteSprite == null)
                return;
            mainCable = NewSprite("Whitewater main cable", whiteSprite, Vector2.zero);
            mainCable.color = new Color(0.55f, 0.44f, 0.29f);
            rescueLine = NewSprite("Whitewater thrown rescue line", whiteSprite, Vector2.zero);
            rescueLine.color = new Color(0.78f, 0.66f, 0.43f);
            rescueLine.gameObject.SetActive(false);
            safeLine = NewSprite("Whitewater evacuation safe line", whiteSprite, Vector2.zero);
            safeLine.gameObject.SetActive(false);
        }

        // Stretch the 4 px white sprite between two world cell points.
        private void StretchBetween(SpriteRenderer line, Vector2 from, Vector2 to, float thickness)
        {
            Vector2 delta = to - from;
            float length = Mathf.Max(0.01f, delta.magnitude);
            float unit = whiteSprite.rect.width / whiteSprite.pixelsPerUnit;
            Transform t = line.transform;
            t.localPosition = new Vector3((from.x + to.x) * 0.5f, (from.y + to.y) * 0.5f, 0f);
            t.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            t.localScale = new Vector3(length / unit, thickness / unit, 1f);
            line.sortingOrder = SortingOrderFor(Mathf.Min(from.y, to.y)) + 2;
        }

        private float ApplyLabelCanvasScale(int screenWidth, int screenHeight)
        {
            if (labelCanvas == null)
                return 1f;

            float scale = RpgUiTheme.ReferenceAreaCounterScale(screenWidth, screenHeight);
            labelCanvas.transform.localScale = new Vector3(scale / 40f, scale / 40f, 1f);
            return scale;
        }

        private void BuildLabels()
        {
            var go = new GameObject("S00 Whitewater world labels", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(WorldRoot, false);
            labelCanvas = go.GetComponent<Canvas>();
            labelCanvas.renderMode = RenderMode.WorldSpace;
            labelCanvas.sortingOrder = LabelOrder;
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(120f, 24f);
            rect.localScale = new Vector3(1f / 40f, 1f / 40f, 1f);
            // Rasterise glyphs at the pixel-perfect upscale, not 1:1.
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 4f;
            go.SetActive(false);
        }

        protected override void OnMirrorBound(StageMirror mirror)
        {
            if (mirror.Name.StartsWith("S00 encircling torch light", StringComparison.Ordinal))
                mirror.Light = NewPointLight(mirror.Renderer.transform, new Color(1f, 0.52f, 0.22f), 5f, 1.2f);
            else if (mirror.Name.StartsWith("S00 far bank lantern", StringComparison.Ordinal))
                mirror.Light = NewPointLight(mirror.Renderer.transform, new Color(1f, 0.82f, 0.5f), 3.2f, 0.9f);
        }

        protected override Vector2 GroundPoint(StageMirror mirror, Vector2 stage)
        {
            float px = Map.StagePixelsPerCell;
            if (mirror.Name == "S00 last boat" && stage.x > BoatBerthStageX)
                return Map.StageToWorld(new Vector2(BoatBerthStageX, stage.y)) +
                    new Vector2(0f, (stage.x - BoatBerthStageX) / px);
            if (mirror.Name == "S00 Han Qiao in water" && stage.x > HanQiaoAboardStageX)
                return Map.StageToWorld(new Vector2(HanQiaoAboardStageX, stage.y)) +
                    new Vector2(0f, (stage.x - HanQiaoAboardStageX) / px);
            // Mirror rear bridge-defense spearmen downward onto the open deck only
            // while the defense battle HUD is active so pre-battle approaching guards
            // keep their authored stage coordinates and battle markers clear the plate.
            if (mirror.Name.StartsWith(SpearmanPrefix, StringComparison.Ordinal) &&
                stage.y > 15f &&
                IsDefenseBattleHudActive())
                return Map.StageToWorld(new Vector2(stage.x, 30f - stage.y));
            return Map.StageToWorld(stage);
        }

        private bool IsDefenseBattleHudActive()
        {
            Transform scope = WorldRoot != null ? WorldRoot.parent : null;
            for (Transform current = scope; current != null; current = current.parent)
            {
                Transform hud = current.Find("S00 ORK bridgehead defence HUD");
                if (hud != null)
                    return hud.gameObject.activeInHierarchy;
            }
            return false;
        }

        protected override int SortingOrderFor(StageMirror mirror, Vector2 ground) =>
            mirror.Name == "S00 last boat" ? BridgeOrder + 1 : SortingOrderFor(ground.y);

        // ---------------------------------------------------------------- per-frame

        protected override void SyncScene()
        {
            StageMirror evacuee = null;
            foreach (StageMirror mirror in Mirrors)
                if (mirror.Name == "S00 last evacuee")
                    evacuee = mirror;
            SyncStageStructures();
            SyncEscortLabel(evacuee);
        }

        private void SyncStageStructures()
        {
            // The far span: intact, sinking with the stage art, or gone.
            RectTransform walkway = StageRect("S00 bridge walkway");
            RectTransform sinking = StageRect("S00 sinking far span");
            bool sinkingNow = sinking != null && sinking.gameObject.activeInHierarchy;
            bool collapsed = walkway != null &&
                walkway.anchoredPosition.x - walkway.sizeDelta.x * 0.5f > -300f;
            if (FarSpanRoot != null)
            {
                float t = sinkingNow ? Mathf.Clamp01((12f - sinking.anchoredPosition.y) / 52f) : 0f;
                bool show = sinkingNow || !collapsed;
                if (FarSpanRoot.gameObject.activeSelf != show)
                    FarSpanRoot.gameObject.SetActive(show);
                FarSpanRoot.localPosition = new Vector3(0f, -Snap(t * 0.8f), 0f);
                if (!Mathf.Approximately(t, lastFarSpanSink))
                {
                    lastFarSpanSink = t;
                    FarSpanTilemap.color = new Color(1f - 0.5f * t, 1f - 0.45f * t, 1f - 0.3f * t, 1f - t);
                }
            }

            // The main cable follows the stage cable's extent, along the north rail.
            RectTransform cableRect = StageRect("S00 main cable");
            if (mainCable != null)
            {
                bool show = cableRect != null && cableRect.gameObject.activeInHierarchy;
                if (mainCable.gameObject.activeSelf != show)
                    mainCable.gameObject.SetActive(show);
                if (show)
                {
                    float half = cableRect.sizeDelta.x * 0.5f;
                    float y = Map.StageToWorld(new Vector2(0f, 12f)).y + 2.75f;
                    var from = new Vector2(Map.StageToWorld(new Vector2(cableRect.anchoredPosition.x - half, 0f)).x, y);
                    var to = new Vector2(Map.StageToWorld(new Vector2(cableRect.anchoredPosition.x + half, 0f)).x, y);
                    StretchBetween(mainCable, from, to, 2f / 16f);
                }
            }

            // Shen Li's thrown line keeps the stage geometry (uniform scale).
            RectTransform lineRect = StageRect("S00 Shen Li thrown rescue line");
            if (rescueLine != null)
            {
                bool show = lineRect != null && lineRect.gameObject.activeInHierarchy;
                if (rescueLine.gameObject.activeSelf != show)
                    rescueLine.gameObject.SetActive(show);
                if (show)
                {
                    float angle = lineRect.localEulerAngles.z * Mathf.Deg2Rad;
                    Vector2 half = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (lineRect.sizeDelta.x * 0.5f);
                    StretchBetween(rescueLine, Map.StageToWorld(lineRect.anchoredPosition - half),
                        Map.StageToWorld(lineRect.anchoredPosition + half), 2f / 16f);
                }
            }

            // The green safe line becomes a painted band across the deck.
            RectTransform safeRect = StageRect("S00 evacuation safe line");
            if (safeLine != null)
            {
                Image safeImage = safeRect != null ? safeRect.GetComponent<Image>() : null;
                bool show = safeImage != null && safeImage.isActiveAndEnabled;
                if (safeLine.gameObject.activeSelf != show)
                    safeLine.gameObject.SetActive(show);
                if (show)
                {
                    Color c = safeImage.color;
                    safeLine.color = new Color(c.r, c.g, c.b, 0.6f);
                    Vector2 centre = Map.StageToWorld(safeRect.anchoredPosition);
                    float unit = whiteSprite.rect.width / whiteSprite.pixelsPerUnit;
                    safeLine.transform.localPosition = new Vector3(Snap(centre.x), Snap(centre.y), 0f);
                    safeLine.transform.localRotation = Quaternion.identity;
                    safeLine.transform.localScale = new Vector3(
                        Mathf.Max(0.25f, safeRect.sizeDelta.x / Map.StagePixelsPerCell) / unit,
                        4f / unit, 1f);
                    safeLine.sortingOrder = BridgeOrder + 2;
                }
            }
        }

        private void SyncEscortLabel(StageMirror evacuee)
        {
            if (labelCanvas == null)
                return;
            float labelScale = ApplyLabelCanvasScale(Screen.width, Screen.height);
            if (escortSource == null && evacuee != null && evacuee.Source != null)
            {
                Transform child = evacuee.Source.transform.Find("S00 evacuee escort status");
                escortSource = child != null ? child.GetComponent<Text>() : null;
            }
            bool show = escortSource != null && escortSource.isActiveAndEnabled &&
                evacuee != null && evacuee.Renderer != null && evacuee.Renderer.gameObject.activeSelf &&
                !string.IsNullOrEmpty(escortSource.text);
            if (escortSource != null)
                escortSource.canvasRenderer.cull = true;
            if (!show)
            {
                if (labelCanvas.gameObject.activeSelf)
                    labelCanvas.gameObject.SetActive(false);
                return;
            }
            if (escortLabel == null)
            {
                var textGo = new GameObject("S00 world escort status", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Text));
                textGo.transform.SetParent(labelCanvas.transform, false);
                escortLabel = textGo.GetComponent<Text>();
                escortLabel.alignment = TextAnchor.MiddleCenter;
                escortLabel.raycastTarget = false;
                escortLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
                var r = escortLabel.rectTransform;
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
                r.offsetMin = r.offsetMax = Vector2.zero;
                var outline = textGo.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
                outline.effectDistance = new Vector2(1f, -1f);
            }
            escortLabel.font = escortSource.font;
            escortLabel.fontSize = 14;
            escortLabel.text = escortSource.text;
            escortLabel.color = escortSource.color;
            Bounds bounds = evacuee.Renderer.bounds;
            labelCanvas.transform.position = new Vector3(
                bounds.center.x, bounds.max.y + 0.35f * labelScale, 0f);
            if (!labelCanvas.gameObject.activeSelf)
                labelCanvas.gameObject.SetActive(true);
        }

        protected override void AnimateScene(float time)
        {
            for (int i = 0; i < mist.Count; i++)
            {
                SpriteRenderer bank = mist[i];
                if (bank == null)
                    continue;
                Vector3 p = bank.transform.localPosition;
                float y = p.y - 0.35f * Time.unscaledDeltaTime;
                if (y < -2f)
                    y += Map.Height + 4f;
                bank.transform.localPosition = new Vector3(p.x, y, 0f);
            }
        }

        protected override void DisposeScene()
        {
            if (escortSource != null)
                escortSource.canvasRenderer.cull = false;
        }
    }
}
