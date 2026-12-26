using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>A story panel opened from a stop on the campaign road. The
    /// HUD lays the frozen road above its bottom panel.</summary>
    public interface IRpgCampaignStopView
    {
        RectTransform Panel { get; }
        bool IsDisposed { get; }
        void LayoutForViewportAspect(float aspect);
    }

    /// <summary>The map is rendered between two fixed rails. Text never
    /// covers the walkable road, including on a portrait display.</summary>
    public sealed class RpgCampaignMapHud : IDisposable
    {
        private static readonly Vector2 Reference = new Vector2(320f, 540f);
        private readonly RpgLargeMapExplorerController walker;
        private readonly Text place;
        private readonly Text direction;
        private readonly Text controls;
        private readonly Text returnText;
        private readonly RawImage viewport;
        private readonly Text investigateText;
        private string stopLabelKey;
        private RawImage caseBackdrop;
        private float caseAspect;
        private RenderTexture target;
        private float aspect;
        private readonly RpgCampaignPlace where;
        private string returnKey;
        private string returnPromptKey;
        private (string Place, string Direction) shownCopy;

        public Canvas Canvas { get; }
        public Camera WorldCamera { get; }
        public Button ReturnButton { get; }
        public Button InvestigateButton { get; }

        /// <summary>Whether Interact away from a stop leaves the road. When it
        /// does not, the Return label names no key, so it never promises a
        /// press that does nothing.</summary>
        internal bool InteractLeaves
        {
            get => interactLeaves;
            set
            {
                if (interactLeaves == value) return;
                interactLeaves = value;
                Refresh();
            }
        }
        private bool interactLeaves = true;

        /// <summary>
        /// On a road that one Interact must not leave (missing the show is
        /// final), the first press away from a stop arms Return and the
        /// second leaves. Without this a keyboard or controller player had no
        /// way off the road but the mouse.
        /// </summary>
        internal bool ReturnArmed
        {
            get => returnArmed;
            set
            {
                if (value) ReturnArmedAt = Time.unscaledTime;
                if (returnArmed == value) return;
                returnArmed = value;
                Refresh();
            }
        }
        private bool returnArmed;
        internal float ReturnArmedAt { get; private set; }

        internal RpgCampaignMapHud(Transform parent, Transform world,
            RpgLargeMapExplorerController walker, Action leave, RpgCampaignPlace where = null,
            string returnCopyPrefix = null)
        {
            this.walker = walker;
            this.where = where ?? RpgCampaignPlace.WhiteReed;
            returnKey = string.IsNullOrEmpty(returnCopyPrefix) ? this.where.ReturnKey : returnCopyPrefix;
            returnPromptKey = string.IsNullOrEmpty(returnCopyPrefix)
                ? this.where.ReturnPromptKey : returnCopyPrefix + ".prompt";
            Canvas = RpgUiTheme.CreateScreenCanvas(parent, "Campaign map", 171);
            RpgUiTheme.FitReferenceArea(Canvas.GetComponent<CanvasScaler>(), Reference);
            Transform root = Canvas.transform;
            var ground = RpgUiTheme.CreatePanel(root, "Ink", Vector2.zero,
                new Color(0.052f, 0.083f, 0.102f, 1f));
            Stretch(ground.rectTransform, 0f, 0f);
            var line = RpgUiTheme.CreatePanel(root, "Brass", Vector2.zero, RpgUiTheme.CardBorderColor);
            var window = new GameObject("Road", typeof(RectTransform), typeof(RawImage));
            window.transform.SetParent(root, false);
            viewport = window.GetComponent<RawImage>();
            viewport.raycastTarget = false;
            place = RpgUiTheme.CreateLabel(root, 22, Vector2.zero, Vector2.zero, RpgUiTheme.CardAccentColor);
            direction = RpgUiTheme.CreateLabel(root, 17, Vector2.zero, Vector2.zero);
            controls = RpgUiTheme.CreateLabel(root, 16, Vector2.zero, Vector2.zero);
            ReturnButton = RpgUiTheme.CreateButton(root, "Back to campaign",
                Vector2.zero, new Vector2(216, 38), 17, out returnText);
            InvestigateButton = RpgUiTheme.CreateButton(root, "Campaign stop",
                Vector2.zero, new Vector2(260, 38), 17, out investigateText);
            RpgCjkText.FollowTextSize(place);
            RpgCjkText.FollowTextSize(direction);
            RpgCjkText.FollowTextSize(controls);
            RpgCjkText.FollowTextSize(returnText);
            RpgCjkText.FollowTextSize(investigateText);
            InvestigateButton.navigation = new Navigation { mode = Navigation.Mode.None };
            InvestigateButton.gameObject.SetActive(false);
            ReturnButton.navigation = new Navigation { mode = Navigation.Mode.None };
            ReturnButton.onClick.AddListener(() => leave());

            var lens = new GameObject("Road camera", typeof(Camera));
            lens.transform.SetParent(world, false);
            WorldCamera = lens.GetComponent<Camera>();
            WorldCamera.orthographic = true;
            WorldCamera.clearFlags = CameraClearFlags.SolidColor;
            WorldCamera.backgroundColor = ground.color;
            WorldCamera.transform.localPosition = new Vector3(walker.Position.x, walker.Position.y, -10f);
            WorldCamera.allowMSAA = false;
            WorldCamera.allowHDR = false;
            border = line.rectTransform;
            LayoutForViewportAspect(ScreenAspect);
            Refresh();
            RpgLiveUiArtSkinOverhaul.SkinHierarchy(root);
            RpgUiLocalization.Changed += Refresh;
        }

        private readonly RectTransform border;
        private static float ScreenAspect => (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);

        private static void Stretch(RectTransform rect, float bottom, float top)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(0f, bottom);
            rect.offsetMax = new Vector2(0f, -top);
        }

        private static void At(RectTransform rect, float edge, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, edge);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        public void LayoutForViewportAspect(float next)
        {
            if (!(next > 0f) || float.IsInfinity(next) || Mathf.Approximately(aspect, next)) return;
            aspect = next;
            Vector2 size = RpgUiTheme.LogicalCanvasSize(aspect, Reference);
            bool narrow = size.x < 680f;
            float top = narrow ? 80f : 54f;
            float bottom = narrow ? 112f : 64f;
            float buttonHeight = narrow ? 44f : 38f;
            Stretch(border, bottom - 1, top - 1);
            Stretch(viewport.rectTransform, bottom, top);
            float column = narrow ? size.x - 24 : size.x * 0.5f - 44;
            place.alignment = narrow ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            direction.alignment = narrow ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight;
            controls.alignment = place.alignment;
            At(place.rectTransform, 1, narrow ? 0 : -size.x / 4, -27, column, 34);
            At(direction.rectTransform, 1, narrow ? 0 : size.x / 4, narrow ? -56 : -27, column, 30);
            At(controls.rectTransform, 0, narrow ? 0 : -124, narrow ? 82 : 32,
                size.x - (narrow ? 16 : 292), 32);
            At((RectTransform)InvestigateButton.transform, 0, narrow ? 0 : -size.x / 2 + 152,
                narrow ? 82 : 32, 260, buttonHeight);
            At((RectTransform)ReturnButton.transform, 0, narrow ? 0 : size.x / 2 - 130,
                narrow ? 30 : 32, 216, buttonHeight);

            // Render at the native 16 pixels per tile with a point sampler.
            const float zoom = 2f;
            int w = Mathf.RoundToInt(size.x / zoom);
            int h = Mathf.RoundToInt((size.y - top - bottom) / zoom);
            ReleaseTarget();
            target = new RenderTexture(w, h, 24) { filterMode = FilterMode.Point };
            viewport.texture = WorldCamera.targetTexture = target;
            WorldCamera.orthographicSize = h / 32f;
            WorldCamera.aspect = (float)w / h;
            Focus(2f);
        }

        private void Focus(float seconds)
        {
            float half = WorldCamera.orthographicSize;
            Vector3 position = walker.ComputeClampedCameraPosition(WorldCamera.transform.localPosition,
                seconds, half * WorldCamera.aspect, half);
            WorldCamera.transform.localPosition = new Vector3(
                Mathf.Round(position.x * 16f) / 16f, Mathf.Round(position.y * 16f) / 16f, -10f);
        }

        internal void Follow(float seconds)
        {
            LayoutForViewportAspect(ScreenAspect);
            Focus(seconds);
            if (shownCopy != where.Copy(walker)) Refresh();
        }

        /// <summary>Switch the Return label (null: the place's own).</summary>
        internal void UseReturnCopy(string returnCopyPrefix)
        {
            returnKey = string.IsNullOrEmpty(returnCopyPrefix) ? where.ReturnKey : returnCopyPrefix;
            returnPromptKey = string.IsNullOrEmpty(returnCopyPrefix)
                ? where.ReturnPromptKey : returnCopyPrefix + ".prompt";
            Refresh();
        }

        private void Refresh()
        {
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            shownCopy = where.Copy(walker);
            place.font = direction.font = controls.font = returnText.font = RpgUiLocalization.ResolveUiTextFont();
            place.text = MapCopy(shownCopy.Place, zh);
            direction.text = MapCopy(shownCopy.Direction, zh);
            string move = RpgInputAdapter.GameplayKeyboardMovementLabel();
            string use = RpgInputAdapter.GameplayKeyboardInteractionLabel();
            controls.text = string.Format(MapCopy("ui.campaign_map.controls", zh), move);
            investigateText.font = returnText.font;
            investigateText.text = string.IsNullOrEmpty(stopLabelKey) ? string.Empty
                : $"{RpgUiLocalization.Get(stopLabelKey)}  {use} / A";
            if (InvestigateButton.gameObject.activeSelf)
                returnText.text = MapCopy(returnKey, zh);
            else if (interactLeaves)
                returnText.text = string.Format(MapCopy(returnPromptKey, zh), use);
            else
                returnText.text = string.Format(MapCopy(returnArmed
                    ? "ui.campaign_map.return.confirm" : "ui.campaign_map.return.twice", zh),
                    use, MapCopy(returnKey, zh));
        }

        private static string MapCopy(string key, bool zh) =>
            RpgUiLocalization.Get(key, zh ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        /// <summary>Lines shown at the top: the place name and its direction hint.</summary>
        public string PlaceText => place.text;
        public string DirectionText => direction.text;
        public string ReturnText => returnText.text;

        /// <summary>Offers the stop the walker stands at (its label from the
        /// saved tables), or hides the button for null.</summary>
        internal void OfferStop(string labelKey)
        {
            bool offer = !string.IsNullOrEmpty(labelKey);
            stopLabelKey = offer ? labelKey : null;
            controls.gameObject.SetActive(!offer);
            InvestigateButton.gameObject.SetActive(offer);
            Refresh();
        }

        internal void PresentCase(IRpgCampaignStopView view)
        {
            // Reuse the real frozen road in the space above the case text.
            // The case canvas owns this image and destroys it with the panel.
            Canvas.gameObject.SetActive(false);
            Transform root = view.Panel.parent;
            var ink = RpgUiTheme.CreatePanel(root, "Road ink", Vector2.zero,
                new Color(0.052f, 0.083f, 0.102f, 1f));
            ink.transform.SetAsFirstSibling();
            Stretch(ink.rectTransform, 0, 0);
            var image = new GameObject("Road view", typeof(RectTransform), typeof(RawImage));
            image.transform.SetParent(root, false);
            image.transform.SetSiblingIndex(1);
            caseBackdrop = image.GetComponent<RawImage>();
            caseBackdrop.raycastTarget = false;
            caseAspect = 0;
            LayoutCase(view);
        }

        internal void LayoutCase(IRpgCampaignStopView view) => LayoutCaseForViewportAspect(view, ScreenAspect);

        public void LayoutCaseForViewportAspect(IRpgCampaignStopView view, float next)
        {
            if (caseBackdrop == null || view == null || view.IsDisposed || !(next > 0f) ||
                float.IsInfinity(next) || Mathf.Approximately(caseAspect, next)) return;
            caseAspect = next;
            view.LayoutForViewportAspect(next);
            LayoutForViewportAspect(next);
            caseBackdrop.texture = target;
            var size = RpgUiTheme.LogicalCanvasSize(next);
            float bottom = view.Panel.anchoredPosition.y + view.Panel.sizeDelta.y * 0.5f + 8;
            Stretch(caseBackdrop.rectTransform, bottom, 0);
            float ratio = size.x / (size.y - bottom) / WorldCamera.aspect;
            float x = Mathf.Min(1, ratio), y = Mathf.Min(1, 1 / ratio);
            // Keep the top of the road fixed when the header disappears.
            // Only trim pixels hidden behind the dialogue, without scaling
            // the character to the shorter space above it.
            caseBackdrop.uvRect = new Rect((1 - x) / 2, 1 - y, x, y);
        }

        /// <summary>Lays the open case out again after its panel changed height.</summary>
        public void RefreshCaseLayout(IRpgCampaignStopView view)
        {
            caseAspect = 0f;
            LayoutCase(view);
        }

        internal void ResumeJourney()
        {
            caseBackdrop = null;
            Canvas.gameObject.SetActive(true);
            LayoutForViewportAspect(ScreenAspect);
        }

        private void ReleaseTarget()
        {
            if (target == null) return;
            if (WorldCamera != null) WorldCamera.targetTexture = null;
            if (viewport != null) viewport.texture = null;
            target.Release();
            if (Application.isPlaying) UnityEngine.Object.Destroy(target);
            else UnityEngine.Object.DestroyImmediate(target);
            target = null;
        }

        public void Dispose()
        {
            RpgUiLocalization.Changed -= Refresh;
            if (ReturnButton != null) ReturnButton.onClick.RemoveAllListeners();
            if (InvestigateButton != null) InvestigateButton.onClick.RemoveAllListeners();
            if (WorldCamera != null) WorldCamera.enabled = false;
            ReleaseTarget();
            if (Canvas != null) RpgUiTheme.SafeDestroyCanvas(Canvas.gameObject);
        }
    }
}
