using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapWorldGazetteerHudPanelTests
    {
        [Test]
        public void GazetteerLanguageChangeKeepsTypedSearchRowsAndInputControl()
        {
            var root = new GameObject("Bilingual gazetteer in-progress search");
            string originalLocale = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot);
                Assert.That(panel.Show(), Is.True);
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                var canvas = root.transform.Find("MapWorldGazetteerHudPanel").GetComponent<Canvas>();
                var modal = canvas.transform.Find("GazetteerModalBox");
                var input = modal.Find("GazetteerKeywordInput").GetComponent<InputField>();
                var rows = modal.Find("GazetteerRows");
                Button FindButton(string name) => modal.Find(name).GetComponent<Button>();
                Text Caption(Button button) => button.GetComponentInChildren<Text>(true);
                var search = FindButton("SubmitGazetteerSearchButton");
                var clear = FindButton("ClearSearchButton");
                var close = FindButton("CloseGazetteerButton");
                var searchTab = FindButton("Tab_SearchResults");
                searchTab.onClick.Invoke();
                input.text = "港区航标巡查";
                search.onClick.Invoke();
                Assert.That(panel.SearchQuery, Is.EqualTo("港区航标巡查"));
                Assert.That(panel.LastSearchHitCount, Is.GreaterThan(0));
                int hits = panel.LastSearchHitCount;
                var retainedRow = rows.GetChild(0);
                Assert.That(panel.StatusText, Is.EqualTo($"关键词「港区航标巡查」命中 {hits} 项（四境全图）"));
                input.SetTextWithoutNotify("声井测绘初录");
                Assert.That(Caption(search).text, Is.EqualTo("检索"));
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-gazetteer-live-search-320x568-zh", 320, 568);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(Caption(search).text, Is.EqualTo("Search"));
                Assert.That(Caption(clear).text, Is.EqualTo("Clear keyword"));
                Assert.That(Caption(close).text, Is.EqualTo("Close record"));
                Assert.That(Caption(searchTab).text, Is.EqualTo("Local lore search"));
                Assert.That(panel.ActiveTab, Is.EqualTo(RpgMapGazetteerHudTab.SearchResults));
                Assert.That(input.text, Is.EqualTo("声井测绘初录"));
                Assert.That(panel.SearchQuery, Is.EqualTo("港区航标巡查"), "Language must not auto-submit typing.");
                Assert.That(panel.LastSearchHitCount, Is.EqualTo(hits));
                Assert.That(panel.StatusText,
                    Is.EqualTo($"Keyword \"港区航标巡查\": {hits} matches (all four regions)"),
                    "Localize the report without submitting the draft, changing the scope, or rerunning the search.");
                Assert.That(rows.GetChild(0), Is.SameAs(retainedRow));
                Canvas.ForceUpdateCanvases();
                foreach (var button in new[] { search, clear, close, searchTab })
                {
                    Text text = Caption(button);
                    Vector2 size = text.rectTransform.rect.size;
                    Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(size.x + 1f), text.text);
                    var generator = new TextGenerator();
                    var config = text.GetGenerationSettings(size);
                    config.verticalOverflow = VerticalWrapMode.Overflow;
                    Assert.That(generator.Populate(text.text, config), Is.True);
                    Assert.That(text.cachedTextGenerator.characterCountVisible, Is.EqualTo(generator.characterCountVisible));
                }

                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-gazetteer-live-search-320x568-en", 320, 568);
                search.onClick.Invoke();
                Assert.That(panel.SearchQuery, Is.EqualTo("声井测绘初录"));
                Assert.That(panel.LastSearchHitCount, Is.GreaterThan(0));
                Assert.That(boot.Driver.Facade.CurrentMapId, Is.EqualTo(RpgWorldMapId.EchoWell));
                clear.onClick.Invoke();
                Assert.That(input.text, Is.Empty);
                Assert.That(panel.SearchQuery, Is.Empty);
                close.onClick.Invoke();
                Assert.That(panel.IsVisible, Is.False);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLocale);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void GazetteerSearchHintAndPageFollowLiveLocaleWithoutSubmittingOrMovingRows()
        {
            string locale = RpgUiLocalization.Language;
            var root = new GameObject("Gazetteer search hint and page locale");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot);
                Assert.IsTrue(panel.Show(RpgMapGazetteerHudTab.SearchResults));
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                var canvas = root.transform.Find("MapWorldGazetteerHudPanel").GetComponent<Canvas>();
                var modal = canvas.transform.Find("GazetteerModalBox");
                var input = modal.Find("GazetteerKeywordInput").GetComponent<InputField>();
                var placeholder = (Text)input.placeholder;
                var rows = modal.Find("GazetteerRows");
                var pager = modal.Find("GazetteerSearchPager");
                var pageLabel = pager.Find("SearchPageLabel").GetComponent<Text>();
                var previous = pager.Find("PreviousSearchPage").GetComponent<Button>();
                var next = pager.Find("NextSearchPage").GetComponent<Button>();

                void AssertVisibleLabel(Text label, string expected)
                {
                    Canvas.ForceUpdateCanvases();
                    Assert.IsTrue(label.isActiveAndEnabled, label.name);
                    Assert.AreEqual(expected, label.text, label.name);
                    Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 1f, label.name);
                    Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, label.name);
                }

                Assert.IsEmpty(input.text);
                AssertVisibleLabel(placeholder, "输入关键词，如补给箱或地名");
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-gazetteer-live-placeholder-320x568-zh", 320, 568);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                AssertVisibleLabel(placeholder, "Enter a keyword, such as a cache or place name");
                Assert.IsEmpty(input.text);
                Assert.IsEmpty(panel.SearchQuery);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-gazetteer-live-placeholder-320x568-en", 320, 568);

                Assert.IsTrue(panel.TrySearch("_c", false));
                int hits = panel.LastSearchHitCount;
                int pageCount = Mathf.CeilToInt(hits / 8f);
                Assert.Greater(pageCount, 1);
                Assert.IsTrue(next.IsInteractable());
                next.onClick.Invoke();
                Assert.IsTrue(previous.IsInteractable());
                AssertVisibleLabel(pageLabel, $"Page 2 / {pageCount}");
                var retainedRow = rows.GetChild(0);
                input.SetTextWithoutNotify("声井测绘初录");
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-gazetteer-live-page-320x568-en", 320, 568);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                AssertVisibleLabel(pageLabel, $"第 2 / {pageCount} 页");
                Assert.AreSame(retainedRow, rows.GetChild(0));
                Assert.AreEqual("_c", panel.SearchQuery);
                Assert.AreEqual("声井测绘初录", input.text);
                Assert.AreEqual(hits, panel.LastSearchHitCount);
                Assert.IsTrue(previous.IsInteractable());
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-gazetteer-live-page-320x568-zh", 320, 568);

                // Rotation may repaginate but must retain the old first hit;
                // the resulting desktop page must follow both live languages.
                panel.ApplyLayoutForViewportAspect(16f / 9f);
                int desktopPages = Mathf.CeilToInt(hits / 6f);
                AssertVisibleLabel(pageLabel, $"第 2 / {desktopPages} 页");
                var desktopRow = rows.GetChild(0);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                AssertVisibleLabel(pageLabel, $"Page 2 / {desktopPages}");
                Assert.AreSame(desktopRow, rows.GetChild(0));
                Assert.AreEqual("_c", panel.SearchQuery);
                Assert.AreEqual(hits, panel.LastSearchHitCount);
                Assert.AreEqual(RpgWorldMapId.EchoWell, boot.Driver.Facade.CurrentMapId);

                Assert.IsTrue(panel.TrySearch(string.Empty, false));
                AssertVisibleLabel(placeholder, "Enter a keyword, such as a cache or place name");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                AssertVisibleLabel(placeholder, "输入关键词，如补给箱或地名");
            }
            finally
            {
                RpgUiLocalization.SetLanguage(locale);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void GazetteerSearchStatusFollowsLocaleWithoutChangingQueryScopeOrResults()
        {
            string locale = RpgUiLocalization.Language;
            var root = new GameObject("Gazetteer search status locale");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot);
                Assert.IsTrue(panel.Show(RpgMapGazetteerHudTab.SearchResults));
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                var canvas = root.transform.Find("MapWorldGazetteerHudPanel").GetComponent<Canvas>();
                var modal = canvas.transform.Find("GazetteerModalBox");
                var input = modal.Find("GazetteerKeywordInput").GetComponent<InputField>();
                var status = modal.Find("StatusLabel").GetComponent<Text>();
                var rows = modal.Find("GazetteerRows");

                Assert.AreEqual("输入关键词（如补给箱、捷径、悬赏名）即可在四境全图内检索。", status.text);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.AreEqual("Enter a keyword (a cache, shortcut or bounty name) to search all four regions.", status.text);
                Canvas.ForceUpdateCanvases();
                Assert.LessOrEqual(status.preferredHeight, status.rectTransform.rect.height + 1f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-gazetteer-search-status-empty-320x568-en", 320, 568);
                const string query = "声井测绘初录";
                Assert.IsTrue(panel.TrySearch(query, true));
                int hits = panel.LastSearchHitCount;
                Assert.Greater(hits, 0);
                var row = rows.GetChild(0);
                input.SetTextWithoutNotify("not submitted");
                Assert.AreEqual($"Keyword \"{query}\": {hits} matches (this region only)", status.text);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-gazetteer-search-status-filtered-320x568-en", 320, 568);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.AreEqual($"关键词「{query}」命中 {hits} 项（仅本境）", status.text);
                Assert.AreSame(row, rows.GetChild(0));
                Assert.AreEqual(query, panel.SearchQuery);
                Assert.IsTrue(panel.FilterActiveMapOnly);
                Assert.AreEqual("not submitted", input.text);
                Assert.AreEqual(hits, panel.LastSearchHitCount);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-gazetteer-search-status-filtered-320x568-zh", 320, 568);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(locale);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void GazetteerScopeAndRouteCaptionsPreserveFiltersThroughLanguageChanges()
        {
            string locale = RpgUiLocalization.Language;
            var root = new GameObject("Gazetteer filter captions");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot);
                Assert.IsTrue(panel.Show(RpgMapGazetteerHudTab.SearchResults));
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                Assert.IsTrue(panel.TrySearch("声井测绘初录", filterActiveMapOnly: false));
                Assert.IsTrue(panel.TrySetPreferSafestRoute(false));
                var canvas = root.transform.Find("MapWorldGazetteerHudPanel").GetComponent<Canvas>();
                var modal = canvas.transform.Find("GazetteerModalBox");
                var scope = modal.Find("ToggleSearchScopeButton").GetComponent<Button>();
                var route = modal.Find("ToggleRoutePreferenceButton").GetComponent<Button>();
                var rows = modal.Find("GazetteerRows");
                var input = modal.Find("GazetteerKeywordInput").GetComponent<InputField>();
                Assert.Greater(panel.LastSearchHitCount, 0);
                Transform row = rows.GetChild(0);
                input.SetTextWithoutNotify("港区航标巡查");
                AssertCaption(scope, "检索范围：四境全图");
                AssertCaption(route, "路径：最短耗时");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                AssertCaption(scope, "Scope: all four regions");
                AssertCaption(route, "Route: fastest");
                Assert.AreSame(row, rows.GetChild(0));
                Assert.AreEqual("港区航标巡查", input.text);
                Assert.AreEqual("声井测绘初录", panel.SearchQuery);
                Assert.IsFalse(panel.FilterActiveMapOnly);
                Assert.IsFalse(panel.PreferSafestRoute);

                // Actually switch both filters; a refresh must not revert the new captions to Chinese.
                Assert.IsTrue(panel.TryClickToggleScope());
                Assert.IsTrue(panel.TryToggleSafestRoute());
                AssertCaption(scope, "Scope: this region only");
                AssertCaption(route, "Route: safest first");
                Assert.IsTrue(panel.FilterActiveMapOnly);
                Assert.IsTrue(panel.PreferSafestRoute);
                Assert.AreEqual("声井测绘初录", panel.SearchQuery);
                Assert.AreEqual(RpgWorldMapId.EchoWell, boot.Driver.Facade.CurrentMapId);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-gazetteer-live-filters-320x568-en", 320, 568);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                AssertCaption(scope, "检索范围：仅本境");
                AssertCaption(route, "路径：避险优先");
                Assert.IsTrue(panel.FilterActiveMapOnly);
                Assert.IsTrue(panel.PreferSafestRoute);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-gazetteer-live-filters-320x568-zh", 320, 568);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(locale);
                Object.DestroyImmediate(root);
            }
        }

        private static void AssertCaption(Button button, string expected)
        {
            Canvas.ForceUpdateCanvases();
            Text label = button.GetComponentInChildren<Text>(true);
            Assert.AreEqual(expected, label.text);
            Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width + 1f), expected);
            var generator = new TextGenerator();
            var config = label.GetGenerationSettings(label.rectTransform.rect.size);
            config.verticalOverflow = VerticalWrapMode.Overflow;
            Assert.IsTrue(generator.Populate(RpgCjkText.DrawnTextOf(label), config));
            Assert.AreEqual(generator.characterCountVisible, label.cachedTextGenerator.characterCountVisible, expected);
        }

        [Test]
        public void GazetteerSearchAndCloseReceivePointerHitsOnItsOwnCanvas()
        {
            CheckGazetteerPointer(960, 540);
            CheckGazetteerPointer(320, 800);
        }

        private static void CheckGazetteerPointer(int width, int height)
        {
            var uiRoot = new GameObject("Map Pointer Root", typeof(RectTransform), typeof(Canvas),
                typeof(GraphicRaycaster));
            var cameraRoot = new GameObject("Gazetteer Pointer Camera", typeof(Camera));
            var target = RenderTexture.GetTemporary(width, height, 24);
            var camera = cameraRoot.GetComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.targetTexture = target;
            var parentCanvas = uiRoot.GetComponent<Canvas>();
            parentCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            parentCanvas.worldCamera = camera;
            parentCanvas.planeDistance = 1f;
            var events = EventSystem.current ?? uiRoot.AddComponent<EventSystem>();
            var before = events.currentSelectedGameObject;
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldGazetteerHudPanel(uiRoot.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    panel.ApplyLayoutForViewportAspect((float)width / height);
                    var root = uiRoot.transform.Find("MapWorldGazetteerHudPanel");
                    var canvas = root.GetComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = 1f;
                    var scaler = root.GetComponent<CanvasScaler>();
                    scaler.enabled = false;
                    parentCanvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x,
                        height / scaler.referenceResolution.y);
                    Canvas.ForceUpdateCanvases();
                    camera.Render();

                    var modal = root.Find("GazetteerModalBox");
                    var parent = uiRoot.GetComponent<GraphicRaycaster>();
                    var own = root.GetComponent<GraphicRaycaster>();
                    var hits = new List<RaycastResult>();
                    var click = new PointerEventData(events) { button = PointerEventData.InputButton.Left };

                    void ClickThroughPointer(string name)
                    {
                        var control = (RectTransform)modal.Find(name);
                        click.position = RectTransformUtility.WorldToScreenPoint(camera,
                            control.TransformPoint(control.rect.center));
                        Assert.That(click.position.x, Is.InRange(0f, width - 1f));
                        Assert.That(click.position.y, Is.InRange(0f, height - 1f));
                        hits.Clear();
                        parent.Raycast(click, hits);
                        Assert.IsFalse(hits.Exists(hit => hit.gameObject.transform.IsChildOf(root)),
                            "A parent raycaster does not pick Graphics registered to the nested canvas.");
                        Assert.That(own, Is.Not.Null, "Without a modal raycaster the visible control is pointer-dead.");
                        hits.Clear();
                        own.Raycast(click, hits);
                        Assert.That(hits, Is.Not.Empty, name + " must respond at its visible center.");
                        var handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                        Assert.That(handler, Is.SameAs(control.gameObject), name);
                        Assert.IsTrue(ExecuteEvents.Execute(handler, click, ExecuteEvents.pointerClickHandler));
                    }

                    ClickThroughPointer("Tab_SearchResults");
                    Assert.That(panel.ActiveTab, Is.EqualTo(RpgMapGazetteerHudTab.SearchResults));
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    ClickThroughPointer("CloseGazetteerButton");
                    Assert.IsFalse(panel.IsVisible);
                    Assert.IsFalse(own.isActiveAndEnabled);
                    hits.Clear();
                    parent.Raycast(click, hits);
                    Assert.IsFalse(hits.Exists(hit => hit.gameObject.transform.IsChildOf(root)));
                }
            }
            finally
            {
                if (events != null && !events.alreadySelecting)
                    events.SetSelectedGameObject(before);
                camera.targetTexture = null;
                Object.DestroyImmediate(cameraRoot);
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(uiRoot);
            }
        }

        [Test]
        public void GazetteerMovesFocusIntoItsModalAndRestoresOnlyAnAvailableLauncher()
        {
            var root = new GameObject("GazetteerFocus");
            var events = EventSystem.current;
            GameObject eventObject = null;
            GameObject previousSelection = events != null ? events.currentSelectedGameObject : null;
            bool manuallyRegistered = false;
            var launcher = new GameObject("Map Gazetteer Launcher", typeof(RectTransform), typeof(Button));
            launcher.transform.SetParent(root.transform, false);
            var outside = new GameObject("Outside control", typeof(RectTransform), typeof(Button));
            outside.transform.SetParent(root.transform, false);
            try
            {
                if (events == null)
                {
                    eventObject = new GameObject("GazetteerFocusEvents", typeof(EventSystem));
                    events = eventObject.GetComponent<EventSystem>();
                    // Like the beacon modal regression, register through the
                    // actual lifecycle if Edit Mode did not dispatch OnEnable.
                    if (EventSystem.current == null)
                    {
                        typeof(EventSystem).GetMethod("OnEnable",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                            .Invoke(events, null);
                        manuallyRegistered = true;
                    }
                }
                Assert.That(EventSystem.current, Is.SameAs(events),
                    "The test must drive the EventSystem the modal reads, not an unregistered component.");
                using (var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot))
                {
                    Assert.That(EventSystem.current, Is.SameAs(events));
                    var modal = root.transform.Find("MapWorldGazetteerHudPanel/GazetteerModalBox");
                    var overview = modal.Find("Tab_RegionOverview").gameObject;
                    var search = modal.Find("Tab_SearchResults").gameObject;
                    var close = modal.Find("CloseGazetteerButton").gameObject.GetComponent<Button>();

                    events.SetSelectedGameObject(launcher);
                    Assert.IsTrue(panel.Show());
                    Assert.AreSame(overview, events.currentSelectedGameObject);
                    events.SetSelectedGameObject(search);
                    Assert.IsTrue(panel.Show());
                    Assert.AreSame(search, events.currentSelectedGameObject,
                        "A refresh while opened must not steal in-panel focus.");
                    events.SetSelectedGameObject(close.gameObject);
                    ExecuteEvents.Execute(close.gameObject, new BaseEventData(events), ExecuteEvents.submitHandler);
                    Assert.IsFalse(panel.IsVisible);
                    Assert.AreSame(launcher, events.currentSelectedGameObject);

                    Assert.IsTrue(panel.Show(RpgMapGazetteerHudTab.SearchResults));
                    Assert.AreSame(search, events.currentSelectedGameObject);
                    launcher.GetComponent<Button>().interactable = false;
                    Assert.IsTrue(panel.Hide());
                    Assert.IsNull(events.currentSelectedGameObject);

                    events.SetSelectedGameObject(outside);
                    Assert.IsTrue(panel.Show());
                    events.SetSelectedGameObject(launcher);
                    Assert.IsTrue(panel.Hide());
                    Assert.AreSame(launcher, events.currentSelectedGameObject,
                        "Closing the panel must not overwrite an external selection.");
                    events.SetSelectedGameObject(outside);
                    Assert.IsTrue(panel.Show());
                    panel.Dispose();
                    Assert.AreSame(outside, events.currentSelectedGameObject);
                }
            }
            finally
            {
                if (events != null && EventSystem.current == events)
                    events.SetSelectedGameObject(previousSelection);
                if (manuallyRegistered && events != null)
                    typeof(EventSystem).GetMethod("OnDisable",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        .Invoke(events, null);
                if (eventObject != null)
                    Object.DestroyImmediate(eventObject);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void GazetteerSearchUsesReadableCardsAndKeepsEveryPageReachable()
        {
            var root = new GameObject("GazetteerSearchPages");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot))
                {
                    const string keyword = "_c"; // Authored cache-ID prefix in all four maps.
                    var expected = RpgMapWorldGazetteerService.SearchGazetteer(keyword);
                    Assert.That(expected.Count, Is.GreaterThan(6));
                    Assert.IsTrue(panel.Show());
                    Assert.IsTrue(panel.TrySearch(keyword, false));
                    var canvas = root.transform.Find("MapWorldGazetteerHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("GazetteerModalBox");
                    var pager = modal.Find("GazetteerSearchPager");
                    var previous = pager.Find("PreviousSearchPage").GetComponent<Button>();
                    var next = pager.Find("NextSearchPage").GetComponent<Button>();
                    var rows = modal.Find("GazetteerRows");
                    void AssertDesktopPagerClearsEveryCard()
                    {
                        Canvas.ForceUpdateCanvases();
                        var pagerBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(modal, pager);
                        int visibleCards = 0;
                        foreach (Transform row in rows)
                        {
                            if (!row.gameObject.activeInHierarchy)
                                continue;
                            visibleCards++;
                            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(modal, row);
                            Assert.That(bounds.min.y - pagerBounds.max.y, Is.GreaterThanOrEqualTo(4f),
                                row.name + " must not overlap either desktop paging control.");
                        }
                        Assert.That(visibleCards, Is.EqualTo(panel.DisplayedRowCount));
                    }

                    Assert.That(previous.IsInteractable(), Is.False);
                    Assert.That(next.IsInteractable(), Is.True);
                    Assert.That(panel.DisplayedRowCount, Is.EqualTo(6));
                    Transform firstRow = rows.Find("GazetteerHit_0_" + expected[0].Id);
                    Assert.That(firstRow, Is.Not.Null);
                    Text firstTitle = firstRow.Find("Label").GetComponent<Text>();
                    Text firstDetail = firstRow.Find("Detail").GetComponent<Text>();
                    Assert.AreEqual(14, firstTitle.fontSize);
                    Assert.AreEqual(12, firstDetail.fontSize);
                    Assert.AreEqual(FontStyle.Bold, firstTitle.fontStyle);
                    Assert.AreEqual(RpgUiLocalization.ResolveUiTextFontOrBuiltin(), firstTitle.font);
                    Assert.IsFalse(firstTitle.resizeTextForBestFit);
                    Assert.IsFalse(firstDetail.resizeTextForBestFit);
                    Canvas.ForceUpdateCanvases();
                    Assert.Greater(firstTitle.rectTransform.anchorMin.y,
                        firstDetail.rectTransform.anchorMax.y);
                    Assert.LessOrEqual(firstTitle.preferredHeight,
                        firstTitle.rectTransform.rect.height);
                    Assert.LessOrEqual(firstDetail.preferredHeight,
                        firstDetail.rectTransform.rect.height + 1f);
                    AssertDesktopPagerClearsEveryCard();
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "map-gazetteer-search-page-one");

                    next.onClick.Invoke();
                    Assert.That(previous.IsInteractable(), Is.True);
                    Assert.That(rows.Find("GazetteerHit_0_" + expected[6].Id), Is.Not.Null);
                    Assert.That(panel.LastSearchHitCount, Is.EqualTo(expected.Count));
                    AssertDesktopPagerClearsEveryCard();
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "map-gazetteer-search-page-two");
                    previous.onClick.Invoke();
                    Assert.That(rows.Find("GazetteerHit_0_" + expected[0].Id), Is.Not.Null);
                    Assert.IsTrue(panel.TrySearch("声井测绘初录", false));
                    Assert.That(panel.LastSearchHitCount, Is.EqualTo(1));
                    Assert.That(pager.gameObject.activeSelf, Is.False);
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WorldGazetteerHudPanel_NarrowPortraitLayoutKeepsOverviewPagedSearchAndLegacyRestoreReadable()
        {
            var root = new GameObject("MapGazetteerNarrowPortrait");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Assert.IsTrue(panel.IsNarrowPortraitLayout);

                    // Invalid aspects must not alter the active layout mode.
                    panel.ApplyLayoutForViewportAspect(0f);
                    panel.ApplyLayoutForViewportAspect(-0.5f);
                    panel.ApplyLayoutForViewportAspect(float.NaN);
                    panel.ApplyLayoutForViewportAspect(float.PositiveInfinity);
                    Assert.IsTrue(panel.IsNarrowPortraitLayout);

                    var canvas = root.transform.Find("MapWorldGazetteerHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("GazetteerModalBox");
                    var modalRect = modal.GetComponent<RectTransform>();
                    var rows = modal.Find("GazetteerRows").GetComponent<RectTransform>();
                    var pager = modal.Find("GazetteerSearchPager").GetComponent<RectTransform>();
                    var scopeRect = modal.Find("ToggleSearchScopeButton").GetComponent<RectTransform>();
                    var routeRect = modal.Find("ToggleRoutePreferenceButton").GetComponent<RectTransform>();
                    var clearRect = modal.Find("ClearSearchButton").GetComponent<RectTransform>();
                    var closeRect = modal.Find("CloseGazetteerButton").GetComponent<RectTransform>();

                    void AssertPortraitGeometry(int expectedRows, int minFontSize, bool expectPager)
                    {
                        Canvas.ForceUpdateCanvases();
                        Assert.IsTrue(panel.IsNarrowPortraitLayout);
                        Assert.AreEqual(1220f, modalRect.rect.width, 0.1f);
                        Assert.AreEqual(2020f, modalRect.rect.height, 0.1f);
                        Assert.AreEqual(expectedRows, panel.DisplayedRowCount);

                        // 2x2 bottom control grid with zero overlap.
                        Assert.Greater(scopeRect.anchorMin.y, clearRect.anchorMax.y);
                        Assert.Greater(routeRect.anchorMin.y, closeRect.anchorMax.y);
                        Assert.Less(scopeRect.anchorMax.x, routeRect.anchorMin.x);
                        Assert.Less(clearRect.anchorMax.x, closeRect.anchorMin.x);

                        Assert.AreEqual(expectPager, pager.gameObject.activeSelf);
                        if (expectPager)
                        {
                            Assert.Greater(rows.anchorMin.y, pager.anchorMax.y);
                            Assert.Greater(pager.anchorMin.y, scopeRect.anchorMax.y);
                            Assert.AreEqual(36, pager.Find("SearchPageLabel").GetComponent<Text>().fontSize);
                        }

                        float prevBottom = float.PositiveInfinity;
                        int visibleRows = 0;
                        foreach (Transform child in rows)
                        {
                            if (!child.gameObject.activeInHierarchy)
                                continue;
                            visibleRows++;
                            var rect = child.GetComponent<RectTransform>();
                            float top = rect.anchoredPosition.y;
                            float bottom = top - rect.rect.height;
                            Assert.LessOrEqual(top, prevBottom + 0.1f, child.name);
                            Assert.GreaterOrEqual(bottom, -rows.rect.height - 0.1f, child.name);
                            prevBottom = bottom;
                        }
                        Assert.AreEqual(expectedRows, visibleRows);

                        foreach (Transform child in rows)
                        {
                            if (!child.gameObject.activeInHierarchy)
                                continue;
                            var title = child.Find("Label").GetComponent<Text>();
                            if (panel.ActiveTab == RpgMapGazetteerHudTab.RegionOverview)
                            {
                                var detail = child.Find("Detail").GetComponent<Text>();
                                Assert.IsNotEmpty(title.text);
                                Assert.IsNotEmpty(detail.text);
                                Assert.AreEqual(36, title.fontSize);
                                Assert.AreEqual(32, detail.fontSize);
                                Assert.AreEqual(0.025f, detail.rectTransform.anchorMin.y, 0.001f,
                                    "Existing desktop rows must use the same anchors as rebuilt portrait rows.");
                                Assert.AreEqual(FontStyle.Bold, title.fontStyle);
                                Assert.Greater(title.rectTransform.anchorMin.y, detail.rectTransform.anchorMax.y);
                            }
                            else
                            {
                                StringAssert.Contains("<b>", title.text);
                                StringAssert.Contains("</b>", title.text);
                                Assert.AreEqual(40, title.fontSize);
                            }
                        }

                        foreach (Text label in modal.GetComponentsInChildren<Text>(false))
                        {
                            Assert.IsFalse(label.resizeTextForBestFit, label.name);
                            Assert.GreaterOrEqual(label.fontSize, minFontSize, label.name);
                            if (label.gameObject.name == "KeywordText" ||
                                label.gameObject.name == "KeywordPlaceholder")
                            {
                                continue;
                            }

                            Assert.LessOrEqual(label.preferredHeight,
                                label.rectTransform.rect.height + 1f, label.name);
                        }
                    }

                    AssertPortraitGeometry(4, 28, false);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-gazetteer-portrait-overview-zh", 320, 800);

                    const string phoneKeyword = "_c";
                    const int phonePageSize = 8;
                    var expectedHits = RpgMapWorldGazetteerService.SearchGazetteer(phoneKeyword);
                    Assert.IsTrue(panel.TrySearch(phoneKeyword, false));
                    AssertPortraitGeometry(phonePageSize, 28, true);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-gazetteer-portrait-search-zh", 320, 800);
                    var nextPage = pager.Find("NextSearchPage").GetComponent<Button>();
                    var previousPage = pager.Find("PreviousSearchPage").GetComponent<Button>();
                    int expectedCount = expectedHits.Count;
                    int pageCount = Mathf.CeilToInt(expectedCount / (float)phonePageSize);
                    Assert.Greater(pageCount, 1);
                    for (int page = 0; page < pageCount; page++)
                    {
                        if (page > 0)
                        {
                            Assert.IsTrue(nextPage.IsInteractable());
                            nextPage.onClick.Invoke();
                        }
                        int first = phonePageSize * page;
                        int visible = Mathf.Min(phonePageSize, expectedCount - first);
                        AssertPortraitGeometry(visible, 28, true);
                        Assert.AreEqual(expectedCount, panel.LastSearchHitCount);
                        for (int row = 0; row < visible; row++)
                            Assert.IsNotNull(rows.Find("GazetteerHit_" + row + "_" + expectedHits[first + row].Id),
                                "The full ordered result list must remain reachable at the larger size.");
                    }
                    Assert.IsFalse(nextPage.IsInteractable());
                    Assert.IsTrue(previousPage.IsInteractable());
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "map-gazetteer-portrait-search-last-zh", 320, 800);

                    int oldFirstHit = (pageCount - 1) * phonePageSize;
                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    int desktopFirstHit = (oldFirstHit / 6) * 6;
                    Assert.IsNotNull(rows.Find("GazetteerHit_" + (oldFirstHit - desktopFirstHit) + "_" +
                        expectedHits[oldFirstHit].Id), "Rotating keeps the previous first hit on screen.");
                    Assert.AreEqual(Mathf.Min(6, expectedCount - desktopFirstHit), panel.DisplayedRowCount);

                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Assert.IsNotNull(rows.Find("GazetteerHit_0_" + expectedHits[oldFirstHit].Id),
                        "A round trip restores the original portrait result, not the first desktop hit.");
                    AssertPortraitGeometry(expectedCount - oldFirstHit, 28, true);

                    // Long bounty/site copy must fit the new reading size too,
                    // not just the short cache labels used for page coverage.
                    var directory = RpgMapWorldGazetteerService.SearchGazetteer("_");
                    Assert.Greater(directory.Count, expectedCount);
                    var longest = directory[0];
                    foreach (var hit in directory)
                        if (hit.TitleZh.Length + hit.MapDisplayNameZh.Length + hit.DetailZh.Length >
                            longest.TitleZh.Length + longest.MapDisplayNameZh.Length + longest.DetailZh.Length)
                            longest = hit;
                    Assert.IsTrue(panel.TrySearch(longest.Id, false));
                    Assert.Greater(panel.LastSearchHitCount, 0);
                    AssertPortraitGeometry(Mathf.Min(phonePageSize, panel.LastSearchHitCount), 28,
                        panel.LastSearchHitCount > phonePageSize);

                    Assert.IsTrue(panel.TrySelectTab(RpgMapGazetteerHudTab.RegionOverview));
                    AssertPortraitGeometry(4, 28, false);

                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    Canvas.ForceUpdateCanvases();
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(760f, modalRect.rect.width, 0.1f);
                    Assert.AreEqual(500f, modalRect.rect.height, 0.1f);
                    Assert.AreEqual(scopeRect.anchorMin.y, closeRect.anchorMin.y, 0.001f);
                    Assert.Less(clearRect.anchorMax.x, closeRect.anchorMin.x);
                    foreach (Transform child in rows)
                    {
                        if (!child.gameObject.activeInHierarchy)
                            continue;
                        Assert.AreEqual(0.04f, child.Find("Detail").GetComponent<RectTransform>().anchorMin.y,
                            0.001f, "Resizing back must restore the desktop detail inset.");
                    }
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-gazetteer-legacy-restored-zh", 960, 540);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void GazetteerSearchTab_AcceptsPlayerEnteredKeywordsAndClearResetsItsField()
        {
            var root = new GameObject("Gazetteer typed search");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    var canvas = root.transform.Find("MapWorldGazetteerHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("GazetteerModalBox");
                    var input = modal.Find("GazetteerKeywordInput").GetComponent<UnityEngine.UI.InputField>();
                    var search = modal.Find("SubmitGazetteerSearchButton").GetComponent<UnityEngine.UI.Button>();
                    Assert.IsFalse(input.gameObject.activeInHierarchy);
                    Assert.IsTrue(panel.TrySelectTab(RpgMapGazetteerHudTab.SearchResults));
                    Assert.IsTrue(input.gameObject.activeInHierarchy);
                    input.text = "港区航标巡查";
                    search.onClick.Invoke();
                    Assert.AreEqual("港区航标巡查", panel.SearchQuery);
                    Assert.GreaterOrEqual(panel.LastSearchHitCount, 1);
                    Assert.AreEqual(RpgWorldMapId.EchoWell, boot.Driver.Facade.CurrentMapId);
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "map-gazetteer-typed-search-zh");
                    Assert.IsTrue(panel.TryClickClearSearch());
                    Assert.IsEmpty(input.text);
                    Assert.IsEmpty(panel.SearchQuery);
                    Assert.AreEqual(0, panel.LastSearchHitCount);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WorldGazetteerHudPanel_AllFourRegions_RoutePreferenceButtonUsesLiveCardsAndRespectsInputGuards()
        {
            var font = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.IsNotNull(font);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("GazetteerRouteButton_" + spec.MapId);
                string previousLanguage = RpgUiLocalization.Language;
                try
                {
                    // This test checks Chinese card copy and captures named -zh frames.
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot))
                    {
                        var canvas = root.transform.Find("MapWorldGazetteerHudPanel").GetComponent<Canvas>();
                        var button = canvas.transform.Find("GazetteerModalBox/ToggleRoutePreferenceButton").GetComponent<Button>();
                        var label = button.GetComponentInChildren<Text>(true);
                        Assert.AreSame(font, label.font);
                        button.onClick.Invoke();
                        Assert.IsFalse(panel.PreferSafestRoute, "Hidden callback must not change route preference.");
                        Assert.IsTrue(panel.Show());
                        Canvas.ForceUpdateCanvases();
                        Assert.AreEqual("路径：最短耗时", label.text);
                        button.onClick.Invoke();
                        Assert.IsTrue(panel.PreferSafestRoute);
                        Assert.AreEqual("路径：避险优先", label.text);
                        StringAssert.Contains("路径：避险优先", panel.StatusText);
                        Assert.AreEqual(4, panel.LastCards.Count);
                        Assert.AreEqual(4, panel.DisplayedRowCount);
                        var rows = canvas.transform.Find("GazetteerModalBox/GazetteerRows");
                        foreach (RpgMapRegionGazetteerCard card in panel.LastCards)
                        {
                            var row = rows.Find("GazetteerRegion_" + card.MapId);
                            var title = row.Find("Label").GetComponent<Text>();
                            var detail = row.Find("Detail").GetComponent<Text>();
                            StringAssert.Contains(card.MapDisplayNameZh, title.text);
                            StringAssert.Contains(card.FactionNameZh, detail.text);
                            StringAssert.Contains(card.ReputationRankZh, detail.text);
                            StringAssert.Contains("补给箱", detail.text);
                            StringAssert.Contains("完成度", detail.text);
                            Assert.AreEqual(18, title.fontSize);
                            Assert.AreEqual(12, detail.fontSize);
                            Assert.Greater(title.rectTransform.anchorMin.y, detail.rectTransform.anchorMax.y);
                        }
                        foreach (char glyph in label.text)
                            Assert.IsTrue(font.HasCharacter(glyph), "Missing route label glyph: " + glyph);
                        Assert.GreaterOrEqual(label.rectTransform.rect.width + 1f, label.preferredWidth);
                        Assert.GreaterOrEqual(label.rectTransform.rect.height + 1f, label.preferredHeight);
                        canvas.enabled = false;
                        button.onClick.Invoke();
                        Assert.IsTrue(panel.PreferSafestRoute);
                        canvas.enabled = true;
                        var group = root.AddComponent<CanvasGroup>();
                        group.interactable = false;
                        button.onClick.Invoke();
                        Assert.IsTrue(panel.PreferSafestRoute);
                        group.interactable = true;
                        button.onClick.Invoke();
                        Assert.IsFalse(panel.PreferSafestRoute);
                        Assert.AreEqual("路径：最短耗时", label.text);
                        StringAssert.Contains("路径：最短耗时", panel.StatusText);
                        Assert.IsTrue(panel.TrySearch("港区航标巡查", false));
                        int hits = panel.LastSearchHitCount;
                        button.onClick.Invoke();
                        Assert.IsTrue(panel.PreferSafestRoute);
                        Assert.AreEqual(RpgMapGazetteerHudTab.SearchResults, panel.ActiveTab);
                        Assert.AreEqual("港区航标巡查", panel.SearchQuery);
                        Assert.AreEqual(hits, panel.LastSearchHitCount);
                        Assert.IsTrue(panel.TrySelectTab(RpgMapGazetteerHudTab.RegionOverview));
                        StringAssert.Contains("路径：避险优先", panel.StatusText);
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "map-gazetteer-route-" + spec.MapId + "-zh");
                        boot.Dispose();
                        button.onClick.Invoke();
                        Assert.IsTrue(panel.PreferSafestRoute);
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
                finally
                {
                    Object.DestroyImmediate(root);
                    RpgUiLocalization.SetLanguage(previousLanguage);
                }
            }
        }

        [Test]
        public void WorldGazetteerHudPanel_AllFourRegions_RejectsInvalidTabAndDisposedOwner()
        {
            var invalidTab = (RpgMapGazetteerHudTab)255;
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("GazetteerDisposedOwner_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot))
                    {
                        Assert.IsFalse(panel.Show(invalidTab));
                        Assert.IsFalse(panel.IsVisible);
                        Assert.AreEqual(RpgMapGazetteerHudTab.RegionOverview, panel.ActiveTab);
                        Assert.IsTrue(panel.Show());
                        Assert.IsTrue(panel.TrySearch("港区航标巡查", filterActiveMapOnly: false));
                        Assert.IsTrue(panel.TrySetPreferSafestRoute(true));
                        var canvas = root.transform.Find("MapWorldGazetteerHudPanel");
                        var modal = canvas.Find("GazetteerModalBox");
                        var overview = modal.Find("Tab_RegionOverview").GetComponent<Button>();
                        var scope = modal.Find("ToggleSearchScopeButton").GetComponent<Button>();
                        var clear = modal.Find("ClearSearchButton").GetComponent<Button>();
                        var close = modal.Find("CloseGazetteerButton").GetComponent<Button>();
                        int rows = panel.DisplayedRowCount;
                        int hits = panel.LastSearchHitCount;
                        string query = panel.SearchQuery;
                        string header = panel.HeaderText;
                        string status = panel.StatusText;

                        Assert.IsFalse(panel.TrySelectTab(invalidTab));
                        Assert.IsFalse(panel.Show(invalidTab));
                        Assert.IsTrue(panel.IsVisible);
                        Assert.AreEqual(RpgMapGazetteerHudTab.SearchResults, panel.ActiveTab);
                        Assert.AreEqual(status, panel.StatusText);
                        Assert.AreEqual(rows, panel.DisplayedRowCount);

                        boot.Dispose();
                        overview.onClick.Invoke();
                        scope.onClick.Invoke();
                        clear.onClick.Invoke();
                        close.onClick.Invoke();
                        Assert.IsFalse(panel.TrySelectTab(RpgMapGazetteerHudTab.RegionOverview));
                        Assert.IsFalse(panel.TrySearch("声井测绘初录", true));
                        Assert.IsFalse(panel.TryToggleSafestRoute());
                        Assert.IsTrue(panel.Hide());
                        Assert.IsFalse(panel.Show(RpgMapGazetteerHudTab.RegionOverview));
                        Assert.IsFalse(panel.Show());
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsFalse(canvas.gameObject.activeSelf);
                        panel.Refresh();
                        Assert.AreEqual(RpgMapGazetteerHudTab.SearchResults, panel.ActiveTab);
                        Assert.IsFalse(panel.FilterActiveMapOnly);
                        Assert.IsTrue(panel.PreferSafestRoute);
                        Assert.AreEqual(query, panel.SearchQuery);
                        Assert.AreEqual(rows, panel.DisplayedRowCount);
                        Assert.AreEqual(hits, panel.LastSearchHitCount);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(status, panel.StatusText);
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void WorldGazetteerHudPanel_DisabledCanvasRejectsSearchScopeAndRouteChangesUntilRestored()
        {
            var root = new GameObject("GazetteerDisabledCanvasRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    Assert.IsTrue(panel.TrySearch("港区航标巡查", filterActiveMapOnly: false));
                    Assert.GreaterOrEqual(panel.LastSearchHitCount, 1);
                    var canvas = root.transform.Find("MapWorldGazetteerHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("GazetteerModalBox");
                    var overview = modal.Find("Tab_RegionOverview").GetComponent<Button>();
                    var search = modal.Find("Tab_SearchResults").GetComponent<Button>();
                    var scope = modal.Find("ToggleSearchScopeButton").GetComponent<Button>();
                    var clear = modal.Find("ClearSearchButton").GetComponent<Button>();
                    var close = modal.Find("CloseGazetteerButton").GetComponent<Button>();
                    string query = panel.SearchQuery;
                    string header = panel.HeaderText;
                    string status = panel.StatusText;
                    int rows = panel.DisplayedRowCount;
                    int hits = panel.LastSearchHitCount;

                    canvas.enabled = false;
                    Assert.IsTrue(scope.IsInteractable());
                    overview.onClick.Invoke();
                    search.onClick.Invoke();
                    scope.onClick.Invoke();
                    clear.onClick.Invoke();
                    close.onClick.Invoke();
                    Assert.IsFalse(panel.TrySelectTab(RpgMapGazetteerHudTab.RegionOverview));
                    Assert.IsFalse(panel.TrySearch("声井测绘初录", filterActiveMapOnly: true));
                    Assert.IsFalse(panel.TryClickToggleScope());
                    Assert.IsFalse(panel.TrySetPreferSafestRoute(true));
                    Assert.IsFalse(panel.TryToggleSafestRoute());
                    Assert.IsFalse(panel.TryClickClearSearch());
                    Assert.IsFalse(panel.TryClickClose());
                    Assert.IsTrue(panel.IsVisible);
                    Assert.AreEqual(RpgMapGazetteerHudTab.SearchResults, panel.ActiveTab);
                    Assert.IsFalse(panel.FilterActiveMapOnly);
                    Assert.IsFalse(panel.PreferSafestRoute);
                    Assert.AreEqual(query, panel.SearchQuery);
                    Assert.AreEqual(header, panel.HeaderText);
                    Assert.AreEqual(status, panel.StatusText);
                    Assert.AreEqual(rows, panel.DisplayedRowCount);
                    Assert.AreEqual(hits, panel.LastSearchHitCount);

                    canvas.enabled = true;
                    scope.onClick.Invoke();
                    Assert.IsTrue(panel.FilterActiveMapOnly);
                    Assert.AreEqual(0, panel.LastSearchHitCount);
                    Assert.AreEqual(0, panel.DisplayedRowCount);
                    overview.onClick.Invoke();
                    Assert.AreEqual(RpgMapGazetteerHudTab.RegionOverview, panel.ActiveTab);
                    Assert.AreEqual(4, panel.DisplayedRowCount);
                    Assert.IsTrue(panel.TryToggleSafestRoute());
                    Assert.IsTrue(panel.PreferSafestRoute);
                    Assert.IsTrue(panel.StatusText.Contains(
                        RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "路径：避险优先" : "Route: safest first"));
                    search.onClick.Invoke();
                    clear.onClick.Invoke();
                    Assert.AreEqual(string.Empty, panel.SearchQuery);
                    close.onClick.Invoke();
                    Assert.IsFalse(panel.IsVisible);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WorldGazetteerHudPanel_ListsAllFourRegionsSearchesWithScopeToggleRespectsLockAndZeroLeak()
        {
            var root = new GameObject("MapWorldGazetteerHudPanelTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapWorldGazetteerHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.TrySearch("声井测绘初录");
                    warmupPanel.TryClickClose();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapWorldGazetteerHudPanel(root.transform, boot))
                {
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.Clear);
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.Clear);
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.GaleStorm);

                    // Hidden panel rejects Try* calls AND direct stale button callbacks cleanly.
                    Assert.IsFalse(panel.TrySelectTab(RpgMapGazetteerHudTab.SearchResults));
                    Assert.IsFalse(panel.TrySearch("港区航标巡查"));
                    Assert.IsFalse(panel.TryClickToggleScope());
                    Assert.IsFalse(panel.TryToggleSafestRoute());
                    Assert.IsFalse(panel.TryClickClose());
                    Button searchTabBtn = root.transform
                        .Find("MapWorldGazetteerHudPanel/GazetteerModalBox/Tab_SearchResults")
                        .GetComponent<Button>();
                    Button toggleScopeBtn = root.transform
                        .Find("MapWorldGazetteerHudPanel/GazetteerModalBox/ToggleSearchScopeButton")
                        .GetComponent<Button>();
                    searchTabBtn.onClick.Invoke();
                    toggleScopeBtn.onClick.Invoke();
                    Assert.AreEqual(RpgMapGazetteerHudTab.RegionOverview, panel.ActiveTab);
                    Assert.IsFalse(panel.FilterActiveMapOnly);

                    Assert.IsTrue(panel.Show());
                    Assert.AreEqual(RpgMapGazetteerHudTab.RegionOverview, panel.ActiveTab);
                    Assert.AreEqual(4, panel.DisplayedRowCount);
                    Assert.AreEqual(4, panel.LastCards.Count);
                    Assert.IsFalse(panel.PreferSafestRoute);
                    Assert.IsTrue(panel.StatusText.Contains(
                        RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "路径：最短耗时" : "Route: fastest"));
                    bool isZh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
                    Assert.IsTrue(panel.HeaderText.Contains(isZh ? "补给箱 42" : "Caches 42"));
                    Assert.IsTrue(panel.HeaderText.Contains(isZh ? "捷径 16" : "Shortcuts 16"));
                    Assert.IsTrue(panel.HeaderText.Contains(isZh ? "悬赏 12" : "Bounties 12"));

                    // Toggling safest-route mode updates live status label cleanly.
                    Assert.IsTrue(panel.TryToggleSafestRoute());
                    Assert.IsTrue(panel.PreferSafestRoute);
                    Assert.IsTrue(panel.StatusText.Contains(
                        RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "路径：避险优先" : "Route: safest first"));

                    // Live route-risk & provisioning badges render on MineCamp row and update after auto-provisioning.
                    Text mineRowBefore = root.transform
                        .Find("MapWorldGazetteerHudPanel/GazetteerModalBox/GazetteerRows/GazetteerRegion_MineCamp/Detail")
                        .GetComponent<Text>();
                    Assert.IsTrue(mineRowBefore.text.Contains("2跳险途"));
                    Assert.IsTrue(mineRowBefore.text.Contains("盐银不足"));

                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(300);
                    RpgMapProvisioningReceipt receipt = RpgMapCampProvisioningService.ExecuteAutoProvisioning(
                        boot, RpgWorldMapId.MineCamp, allowPartialIfUnderBudget: false);
                    Assert.IsTrue(receipt.FullyProvisioned);
                    panel.Refresh();

                    Text mineRowAfter = root.transform
                        .Find("MapWorldGazetteerHudPanel/GazetteerModalBox/GazetteerRows/GazetteerRegion_MineCamp/Detail")
                        .GetComponent<Text>();
                    Assert.IsTrue(mineRowAfter.text.Contains("行囊已齐备"));

                    // Search for a RedSaltHarbor bounty across all 4 regions -> found!
                    Assert.IsTrue(panel.TrySearch("港区航标巡查", filterActiveMapOnly: false));
                    Assert.AreEqual(RpgMapGazetteerHudTab.SearchResults, panel.ActiveTab);
                    Assert.GreaterOrEqual(panel.LastSearchHitCount, 1);
                    Assert.GreaterOrEqual(panel.DisplayedRowCount, 1);

                    // Toggle scope to ActiveMapOnly (EchoWell) -> RedSaltHarbor bounty filtered out.
                    Assert.IsTrue(panel.TryClickToggleScope());
                    Assert.IsTrue(panel.FilterActiveMapOnly);
                    Assert.AreEqual(0, panel.LastSearchHitCount);
                    Assert.AreEqual(0, panel.DisplayedRowCount);

                    // Parent CanvasGroup lock blocks tab switch, search, scope toggle, route-mode toggle, clear, close, AND direct stale callbacks.
                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(panel.TrySelectTab(RpgMapGazetteerHudTab.RegionOverview));
                    Assert.IsFalse(panel.TrySearch("声井测绘初录"));
                    Assert.IsFalse(panel.TryClickToggleScope());
                    Assert.IsFalse(panel.TryToggleSafestRoute());
                    Assert.IsFalse(panel.TryClickClearSearch());
                    Assert.IsFalse(panel.TryClickClose());
                    toggleScopeBtn.onClick.Invoke();
                    Assert.IsTrue(panel.FilterActiveMapOnly);
                    group.interactable = true;

                    Assert.IsTrue(panel.TryClickClearSearch());
                    Assert.AreEqual(string.Empty, panel.SearchQuery);
                    Assert.IsTrue(panel.TryClickClose());
                    Assert.IsFalse(panel.IsVisible);
                    Assert.IsFalse(panel.TryClickClose());
                }

                Assert.AreEqual(0, root.transform.childCount);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
                Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
