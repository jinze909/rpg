using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.TestTools;
using UnityEngine.EventSystems;
using UnityEditor.SceneManagement;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapExpeditionDigestHudPanelTests
    {
        [UnityTest]
        public IEnumerator ExpeditionDigestRiskBannerCapturesSafeAndHazardousGameView()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapExpeditionDigestVisualEvidenceRoot");
            var controller = root.AddComponent<RpgMapPlayModeController>();
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                controller.Initialize(overrideMap: RpgWorldMapId.EchoWell,
                    saveStorage: new RpgMapInMemorySaveSlotStorage(), overrideTileSlices: new Sprite[] { null });
                yield return null;
                {
                    var panel = controller.MenuRouter.ExpeditionDigestPanel;
                    var atmosphere = controller.Bootstrapper.Driver.Facade.Atmosphere;
                    foreach (RpgWorldMapId map in Enum.GetValues(typeof(RpgWorldMapId)))
                        atmosphere.SetWeather(map, RpgMapWeatherKind.Clear);

                    var events = EventSystem.current;
                    Assert.IsNotNull(events, "Use the EventSystem from the actual map bootstrap.");
                    var opener = root.transform.Find(
                        "MapPlayModeUiRoot/MapQuickMenuDockHud/QuickMenuDockPanel/DockBtn_ExpeditionDigest").gameObject;
                    events.SetSelectedGameObject(opener);
                    ExecuteEvents.Execute(opener, new BaseEventData(events), ExecuteEvents.submitHandler);
                    Assert.IsTrue(panel.IsVisible);
                    yield return null;
                    var canvas = root.transform.Find("MapPlayModeUiRoot/MapExpeditionDigestHudPanel").GetComponent<Canvas>();
                    var refresh = canvas.transform.Find("DigestModalBox/RefreshDigestButton").gameObject;
                    var close = canvas.transform.Find("DigestModalBox/CloseDigestButton").gameObject;
                    Assert.AreSame(refresh, events.currentSelectedGameObject);
                    var focusColors = refresh.GetComponent<Button>().colors;
                    Assert.That(focusColors.selectedColor.r, Is.GreaterThan(focusColors.selectedColor.b));
                    Assert.That(focusColors.normalColor.r, Is.LessThan(focusColors.normalColor.b));
                    // Give the actual selectable tint time to settle before capture.
                    yield return new WaitForSecondsRealtime(0.12f);
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "map-expedition-digest-focus-refresh");
                    var right = new AxisEventData(events) { moveDir = MoveDirection.Right };
                    ExecuteEvents.Execute(refresh, right, ExecuteEvents.moveHandler);
                    Assert.AreSame(close, events.currentSelectedGameObject);
                    ExecuteEvents.Execute(close, new AxisEventData(events) { moveDir = MoveDirection.Right },
                        ExecuteEvents.moveHandler);
                    Assert.AreSame(close, events.currentSelectedGameObject, "Do not escape the modal.");
                    Assert.IsTrue(panel.Show(0f), "Refreshing an open modal must not steal selection.");
                    Assert.AreSame(close, events.currentSelectedGameObject);
                    var banner = canvas.transform.Find("DigestModalBox/RiskBannerBox/RiskBannerLabel").GetComponent<Text>();
                    Font expectedFont = Resources.Load<Font>("Fonts/RpgCjk");
                    Assert.IsNotNull(expectedFont);
                    foreach (Text label in canvas.GetComponentsInChildren<Text>(true))
                        Assert.AreSame(expectedFont, label.font, label.name + " must render Chinese glyphs.");
                    foreach (char glyph in "远征营火手记行旅风险高危区域刷新合上")
                        Assert.IsTrue(expectedFont.HasCharacter(glyph), "Missing glyph: " + glyph);
                    Assert.AreEqual(RpgMapTravelRiskLevel.Safe, panel.LastDigest.TravelRiskLevel);
                    StringAssert.Contains("高危区域 " + panel.HazardousRegionCount + " 境", banner.text);
                    AssertReadableLayout(canvas);
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "map-expedition-digest-risk-safe");

                    atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.GaleStorm);
                    atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.GaleStorm);
                    Assert.IsTrue(panel.TryClickRefresh(1f));
                    yield return null;
                    Assert.AreEqual(RpgMapTravelRiskLevel.Hazardous, panel.LastDigest.TravelRiskLevel);
                    Assert.GreaterOrEqual(panel.HazardousRegionCount, 2);
                    StringAssert.Contains("高危区域 " + panel.HazardousRegionCount + " 境", banner.text);
                    AssertReadableLayout(canvas);
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "map-expedition-digest-risk-hazardous");
                    ExecuteEvents.Execute(close, new BaseEventData(events), ExecuteEvents.submitHandler);
                    Assert.IsFalse(panel.IsVisible);
                    Assert.AreSame(opener, events.currentSelectedGameObject);

                    // If another map control already owns selection, hiding a
                    // journal must not send the player back to its old opener.
                    Assert.IsTrue(panel.Show());
                    var itinerary = root.transform.Find(
                        "MapPlayModeUiRoot/MapQuickMenuDockHud/QuickMenuDockPanel/DockBtn_TravelItinerary").gameObject;
                    events.SetSelectedGameObject(itinerary);
                    Assert.IsTrue(panel.Hide());
                    Assert.AreSame(itinerary, events.currentSelectedGameObject);

                    events.SetSelectedGameObject(opener);
                    Assert.IsTrue(panel.Show());
                    opener.SetActive(false);
                    panel.Dispose();
                    Assert.IsNull(events.currentSelectedGameObject, "Never restore to a hidden button.");
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                controller.Shutdown();
                UnityEngine.Object.Destroy(root);
            }
            yield return null;
            yield return new ExitPlayMode();
        }

        private static void AssertReadableLayout(Canvas canvas)
        {
            Canvas.ForceUpdateCanvases();
            Assert.IsTrue(canvas.pixelPerfect);
            Assert.AreEqual(new Vector2(960f, 540f), canvas.GetComponent<CanvasScaler>().referenceResolution);
            foreach (Text label in canvas.GetComponentsInChildren<Text>(true))
            {
                Assert.GreaterOrEqual(label.fontSize, 16, label.name + " is too small at the native reference size.");
                Assert.IsFalse(label.resizeTextForBestFit, label.name + " must not silently shrink text.");
                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f,
                    label.name + " clips wrapped text.");
            }
        }

        [Test]
        public void ExpeditionDigestHudPanel_AllFourRegions_SupplyTotalMatchesDigestAtAndBeyondIntLimit()
        {
            string previousLanguage = RpgUiLocalization.Language;
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("DigestSupplySummary_" + spec.MapId);
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapExpeditionDigestHudPanel(root.transform, boot))
                    {
                        var flags = new Dictionary<string, int>(StringComparer.Ordinal);
                        foreach (var entry in boot.Store)
                            flags[entry.Key] = entry.Value;
                        foreach (var item in RpgMapBountyAndSupplyCatalog.GetCampSupplies())
                            flags[item.OwnedCountKey] = 0;

                        const string gauzeKey = "rpg.world.supply.item.gauze";
                        const string rationsKey = "rpg.world.supply.item.rations";
                        Assert.IsTrue(panel.Show());
                        var canvas = root.transform.Find("MapExpeditionDigestHudPanel").GetComponent<Canvas>();
                        var ribbon = canvas.transform.Find("DigestModalBox/StatusRibbonLabel").GetComponent<Text>();

                        void CheckTotal(int gauze, int rations, int capped, bool overflowed)
                        {
                            flags[gauzeKey] = gauze;
                            flags[rationsKey] = rations;
                            var facade = boot.Driver.Facade;
                            var snapshot = RpgMapSaveSnapshotSerializer.Capture(
                                spec.MapId, facade.Session.Host.PlayerPosition, flags, facade.Atmosphere);
                            Assert.IsTrue(boot.TryImportSaveJson(
                                RpgMapSaveSnapshotSerializer.Serialize(snapshot), out string error), error);
                            var before = new Dictionary<string, int>(StringComparer.Ordinal);
                            foreach (var entry in boot.Store)
                                before[entry.Key] = entry.Value;

                            Assert.IsTrue(panel.TryClickRefresh());
                            string display = capped.ToString() + (overflowed ? "+" : string.Empty);
                            Assert.AreEqual(capped, panel.LastDigest.TotalOwnedSupplyItems);
                            Assert.AreEqual(overflowed, panel.LastDigest.TotalOwnedSupplyItemsOverflowed);
                            Assert.AreEqual(display, panel.LastDigest.TotalOwnedSupplyItemsDisplayZh);
                            StringAssert.Contains("随身补给 " + display + " 件", panel.StatusRibbonText);
                            StringAssert.Contains("随身补给 " + display + " 件", panel.DigestBodyText);
                            CollectionAssert.AreEquivalent(before, boot.Store);
                            Canvas.ForceUpdateCanvases();
                            Assert.LessOrEqual(ribbon.preferredHeight, ribbon.rectTransform.rect.height + 1f,
                                ribbon.text);
                        }

                        CheckTotal(3, 2, 5, false);
                        CheckTotal(int.MaxValue - 2, 2, int.MaxValue, false);
                        CheckTotal(int.MaxValue, 2, int.MaxValue, true);
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "map-digest-supply-overflow-" + spec.MapId);
                        CheckTotal(3, 2, 5, false);
                    }
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(previousLanguage);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void ExpeditionDigestHudPanel_AllFourRegions_RejectsReopenAfterOwnerDisposal()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("DigestDisposedOwner_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapExpeditionDigestHudPanel(root.transform, boot))
                    {
                        Assert.IsTrue(panel.Show(2f), spec.MapId.ToString());
                        var canvas = root.transform.Find("MapExpeditionDigestHudPanel");
                        var refresh = canvas.Find("DigestModalBox/RefreshDigestButton").GetComponent<Button>();
                        var close = canvas.Find("DigestModalBox/CloseDigestButton").GetComponent<Button>();
                        var digest = panel.LastDigest;
                        int refreshCount = panel.RefreshCount;
                        string header = panel.HeaderText;
                        string status = panel.StatusRibbonText;
                        string risk = panel.RiskBannerText;
                        string body = panel.DigestBodyText;

                        boot.Dispose();
                        refresh.onClick.Invoke();
                        close.onClick.Invoke();
                        Assert.IsFalse(panel.TryClickRefresh(9f));
                        Assert.IsFalse(panel.TryClickClose());
                        Assert.IsTrue(panel.Hide());
                        Assert.IsFalse(panel.Show(12f), spec.MapId.ToString());
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsFalse(canvas.gameObject.activeSelf);
                        panel.Refresh(15f);
                        Assert.AreEqual(refreshCount, panel.RefreshCount);
                        Assert.AreEqual(2f, panel.LastElapsedSeconds);
                        Assert.AreEqual(digest, panel.LastDigest);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(status, panel.StatusRibbonText);
                        Assert.AreEqual(risk, panel.RiskBannerText);
                        Assert.AreEqual(body, panel.DigestBodyText);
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
        public void ExpeditionDigestHudPanel_DisabledCanvasRejectsInvisibleRefreshAndCloseUntilRestored()
        {
            var root = new GameObject("MapDigestDisabledCanvas");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapExpeditionDigestHudPanel(root.transform, boot))
                {
                    boot.Driver.Facade.Atmosphere.SetWeather(
                        RpgWorldMapId.EchoWell, RpgMapWeatherKind.Clear);
                    Assert.IsTrue(panel.Show(2f));
                    var canvas = root.transform.Find("MapExpeditionDigestHudPanel").GetComponent<Canvas>();
                    var refresh = canvas.transform.Find("DigestModalBox/RefreshDigestButton").GetComponent<Button>();
                    var close = canvas.transform.Find("DigestModalBox/CloseDigestButton").GetComponent<Button>();
                    int before = panel.RefreshCount;
                    Assert.AreEqual(RpgMapTravelRiskLevel.Safe, panel.LastDigest.TravelRiskLevel);
                    Assert.IsTrue(refresh.IsInteractable());
                    Assert.IsTrue(close.IsInteractable());

                    canvas.enabled = false;
                    boot.Driver.Facade.Atmosphere.SetWeather(
                        RpgWorldMapId.EchoWell, RpgMapWeatherKind.GaleStorm);
                    refresh.onClick.Invoke();
                    close.onClick.Invoke();
                    Assert.IsFalse(panel.TryClickRefresh(9f));
                    Assert.IsFalse(panel.TryClickClose());
                    Assert.IsTrue(panel.IsVisible);
                    Assert.AreEqual(before, panel.RefreshCount);
                    Assert.AreEqual(2f, panel.LastElapsedSeconds);
                    Assert.AreEqual(RpgMapTravelRiskLevel.Safe, panel.LastDigest.TravelRiskLevel);

                    canvas.enabled = true;
                    Assert.IsTrue(panel.TryClickRefresh(12f));
                    Assert.AreEqual(before + 1, panel.RefreshCount);
                    Assert.AreEqual(12f, panel.LastElapsedSeconds);
                    Assert.AreEqual(RpgMapTravelRiskLevel.Hazardous, panel.LastDigest.TravelRiskLevel);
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
        public void ExpeditionDigestHudPanel_RendersLiveDigestRespectsCanvasGroupLockAndZeroLeak()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapExpeditionDigestHudPanelTestRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapExpeditionDigestHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show(0f);
                    warmupPanel.TryClickRefresh(1f);
                    warmupPanel.TryClickClose();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                var supplyStore = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    ["rpg.world.supply.item.lamp_oil"] = 1
                };
                var supplyUse = new RpgMapFieldSupplyUseService(
                    k => supplyStore.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => supplyStore[k] = v);

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapExpeditionDigestHudPanel(root.transform, boot, supplyUse))
                {
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(88);
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.Clear);

                    // Hidden panel rejects Try* calls AND direct stale button callbacks cleanly.
                    int refreshesWhileHidden = panel.RefreshCount;
                    Assert.IsFalse(panel.TryClickRefresh(1f));
                    Assert.IsFalse(panel.TryClickClose());
                    Button refreshBtn = root.transform
                        .Find("MapExpeditionDigestHudPanel/DigestModalBox/RefreshDigestButton")
                        .GetComponent<Button>();
                    refreshBtn.onClick.Invoke();
                    Assert.AreEqual(refreshesWhileHidden, panel.RefreshCount);

                    Assert.IsTrue(panel.Show(2f));
                    Assert.IsTrue(panel.IsVisible);
                    Assert.AreEqual(RpgWorldMapId.EchoWell, panel.LastDigest.MapId);
                    Assert.AreEqual(RpgMapTravelRiskLevel.Safe, panel.LastDigest.TravelRiskLevel);
                    Assert.Greater(panel.LastDigest.ReadinessScore, 0);
                    StringAssert.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese
                        ? "远征营火手记" : "Expedition campfire journal", panel.HeaderText);
                    Assert.IsTrue(panel.StatusRibbonText.Contains("盐银 88"));
                    Assert.IsTrue(panel.RiskBannerText.Contains("平稳"));
                    Assert.IsTrue(panel.RiskBannerText.Contains("高危区域"));
                    Assert.IsTrue(panel.WorldWeatherBulletinText.Contains("【四境气象速报】"));
                    Assert.IsTrue(panel.WorldReputationSummaryText.Contains("【四境声望总览】"));
                    Assert.IsTrue(panel.MilestoneSummaryText.Contains("【远征里程碑】"));
                    Assert.IsTrue(panel.DigestBodyText.Contains("远征营火纪要"));
                    Assert.IsTrue(panel.DigestBodyText.Contains("整备状态："));
                    Assert.IsTrue(panel.DigestBodyText.Contains("本境待补"));

                    int refreshesBeforeLock = panel.RefreshCount;

                    // Parent CanvasGroup lock blocks refresh, close, AND direct stale callbacks cleanly.
                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(panel.TryClickRefresh(10f));
                    Assert.IsFalse(panel.TryClickClose());
                    refreshBtn.onClick.Invoke();
                    Assert.IsTrue(panel.IsVisible);
                    Assert.AreEqual(refreshesBeforeLock, panel.RefreshCount);
                    group.interactable = true;

                    // Activate lamp_oil buff and trigger GaleStorm -> Refresh updates risk & buff caption.
                    Assert.IsTrue(supplyUse.TryConsumeSupply("lamp_oil", 5f).Succeeded);
                    boot.Driver.Facade.Atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.GaleStorm);

                    Assert.IsTrue(panel.TryClickRefresh(12f));
                    Assert.AreEqual(refreshesBeforeLock + 1, panel.RefreshCount);
                    Assert.AreEqual(RpgMapTravelRiskLevel.Hazardous, panel.LastDigest.TravelRiskLevel);
                    Assert.GreaterOrEqual(panel.HazardousRegionCount, 1);
                    Assert.IsTrue(panel.RiskBannerText.Contains("高危"));
                    Assert.IsTrue(panel.DigestBodyText.Contains("灯油照明"));
                    Assert.IsTrue(panel.DigestBodyText.Contains("营火休整"));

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
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ExpeditionDigestHudPanel_NarrowPortraitReflowsSafelyAndRestoresLandscape()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapExpeditionDigestPortraitTestRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var supplyStore = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    ["rpg.world.supply.item.lamp_oil"] = 1
                };
                var supplyUse = new RpgMapFieldSupplyUseService(
                    k => supplyStore.TryGetValue(k, out int v) ? v : 0,
                    (k, v) => supplyStore[k] = v);

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapExpeditionDigestHudPanel(root.transform, boot, supplyUse))
                {
                    var atmosphere = boot.Driver.Facade.Atmosphere;
                    foreach (RpgWorldMapId map in Enum.GetValues(typeof(RpgWorldMapId)))
                        atmosphere.SetWeather(map, RpgMapWeatherKind.Clear);

                    Assert.IsTrue(panel.Show(2f));
                    var canvas = root.transform.Find("MapExpeditionDigestHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("DigestModalBox").GetComponent<RectTransform>();
                    var header = modal.Find("HeaderLabel").GetComponent<Text>();
                    var ribbon = modal.Find("StatusRibbonLabel").GetComponent<Text>();
                    var riskBox = modal.Find("RiskBannerBox").GetComponent<RectTransform>();
                    var riskLabel = riskBox.Find("RiskBannerLabel").GetComponent<Text>();
                    var bodyBox = modal.Find("DigestBodyBox").GetComponent<RectTransform>();
                    var bodyLabel = bodyBox.Find("DigestBodyLabel").GetComponent<Text>();
                    var refreshBtn = modal.Find("RefreshDigestButton").GetComponent<Button>();
                    var closeBtn = modal.Find("CloseDigestButton").GetComponent<Button>();

                    // Safe state in tall narrow portrait (320x800 -> 960x2400 logical, 90% = 2160).
                    panel.LayoutForViewportAspect(320f / 800f);
                    Assert.AreEqual(920f, modal.sizeDelta.x, 0.5f);
                    Assert.AreEqual(2160f, modal.sizeDelta.y, 0.5f);
                    Assert.AreEqual(32, header.fontSize);
                    Assert.AreEqual(32, ribbon.fontSize);
                    Assert.AreEqual(32, riskLabel.fontSize);
                    Assert.AreEqual(32, bodyLabel.fontSize);
                    Assert.AreEqual(38, refreshBtn.GetComponentInChildren<Text>().fontSize);
                    Assert.AreEqual(38, closeBtn.GetComponentInChildren<Text>().fontSize);
                    foreach (float invalid in new[] { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                    {
                        Assert.DoesNotThrow(() => panel.LayoutForViewportAspect(invalid));
                        Assert.AreEqual(920f, modal.sizeDelta.x, 0.5f);
                        Assert.AreEqual(2160f, modal.sizeDelta.y, 0.5f);
                    }
                    AssertPortraitModalLayout(modal,
                        new[] { header.rectTransform, ribbon.rectTransform, riskBox, bodyBox,
                            (RectTransform)refreshBtn.transform, (RectTransform)closeBtn.transform },
                        new[] { header, ribbon, riskLabel, bodyLabel,
                            refreshBtn.GetComponentInChildren<Text>(), closeBtn.GetComponentInChildren<Text>() },
                        32);
                    Assert.AreSame(closeBtn, refreshBtn.navigation.selectOnDown);
                    Assert.AreSame(refreshBtn, closeBtn.navigation.selectOnUp);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-expedition-digest-portrait-safe", 320, 800);

                    // Hazardous weather + active buff state (longest digest copy) on 320x800.
                    Assert.IsTrue(supplyUse.TryConsumeSupply("lamp_oil", 5f).Succeeded);
                    atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.GaleStorm);
                    atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.GaleStorm);
                    Assert.IsTrue(panel.TryClickRefresh(12f));
                    AssertPortraitModalLayout(modal,
                        new[] { header.rectTransform, ribbon.rectTransform, riskBox, bodyBox,
                            (RectTransform)refreshBtn.transform, (RectTransform)closeBtn.transform },
                        new[] { header, ribbon, riskLabel, bodyLabel,
                            refreshBtn.GetComponentInChildren<Text>(), closeBtn.GetComponentInChildren<Text>() },
                        32);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-expedition-digest-portrait-hazardous", 320, 800);

                    // Short narrow portrait (320x568 -> 960x1704 logical, 90% = 1533.6) with longest digest copy.
                    panel.LayoutForViewportAspect(320f / 568f);
                    Assert.AreEqual(920f, modal.sizeDelta.x, 0.5f);
                    Assert.AreEqual(1533.6f, modal.sizeDelta.y, 1f);
                    Assert.AreEqual(28, header.fontSize);
                    Assert.AreEqual(28, ribbon.fontSize);
                    Assert.AreEqual(28, riskLabel.fontSize);
                    Assert.AreEqual(26, bodyLabel.fontSize);
                    Assert.AreEqual(32, refreshBtn.GetComponentInChildren<Text>().fontSize);
                    Assert.AreEqual(32, closeBtn.GetComponentInChildren<Text>().fontSize);
                    AssertPortraitModalLayout(modal,
                        new[] { header.rectTransform, ribbon.rectTransform, riskBox, bodyBox,
                            (RectTransform)refreshBtn.transform, (RectTransform)closeBtn.transform },
                        new[] { header, ribbon, riskLabel, bodyLabel,
                            refreshBtn.GetComponentInChildren<Text>(), closeBtn.GetComponentInChildren<Text>() },
                        26);
                    Assert.GreaterOrEqual(((RectTransform)refreshBtn.transform).rect.height * (320f / 960f), 44f,
                        "RefreshDigestButton must meet 44px touch target on 320x568.");
                    Assert.GreaterOrEqual(((RectTransform)closeBtn.transform).rect.height * (320f / 960f), 44f,
                        "CloseDigestButton must meet 44px touch target on 320x568.");
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-expedition-digest-portrait-short", 320, 568);

                    // Restore 16:9 legacy layout and verify exact legacy metrics.
                    panel.LayoutForViewportAspect(16f / 9f);
                    Assert.AreEqual(new Vector2(900f, 510f), modal.sizeDelta);
                    Assert.AreEqual(20, header.fontSize);
                    Assert.AreEqual(16, ribbon.fontSize);
                    Assert.AreEqual(16, riskLabel.fontSize);
                    Assert.AreEqual(16, bodyLabel.fontSize);
                    Assert.AreEqual(16, refreshBtn.GetComponentInChildren<Text>().fontSize);
                    Assert.AreEqual(16, closeBtn.GetComponentInChildren<Text>().fontSize);
                    Assert.IsNull(refreshBtn.navigation.selectOnDown);
                    Assert.IsNull(closeBtn.navigation.selectOnUp);
                    AssertReadableLayout(canvas);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-expedition-digest-legacy-layout", 960, 540);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertPortraitModalLayout(
            RectTransform modal,
            RectTransform[] regions,
            Text[] labels,
            int minFontSize)
        {
            Canvas.ForceUpdateCanvases();
            Rect modalRect = modal.rect;
            var bounds = new Bounds[regions.Length];
            for (int i = 0; i < regions.Length; i++)
            {
                bounds[i] = RectTransformUtility.CalculateRelativeRectTransformBounds(modal, regions[i]);
                Assert.IsTrue(modalRect.Contains(bounds[i].min, true) && modalRect.Contains(bounds[i].max, true),
                    regions[i].name + " must stay inside portrait modal.");
                for (int j = 0; j < i; j++)
                    Assert.IsFalse(bounds[i].Intersects(bounds[j]),
                        regions[i].name + " overlaps " + regions[j].name);
            }
            foreach (Text label in labels)
            {
                Assert.GreaterOrEqual(label.fontSize, minFontSize, label.name + " portrait font too small.");
                Assert.IsFalse(label.resizeTextForBestFit, label.name + " must not silently shrink text.");
                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f,
                    label.name + " clips wrapped text in portrait.");
            }
        }
    }
}
