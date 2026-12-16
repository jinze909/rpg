using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapBountyBoardHudPanelTests
    {
        [Test]
        public void BountyBoardHudPanel_AllFourRegions_ReadableRowsFitBothScopesWithoutRewardWrites()
        {
            Font font = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.IsNotNull(font);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("BountyReadableRows_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapBountyBoardHudPanel(root.transform, boot))
                    {
                        Assert.IsTrue(panel.Show());
                        var canvas = root.transform.Find("MapBountyBoardHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("BountyBoardModalBox");
                        var rows = modal.Find("BountyRows").GetComponent<RectTransform>();
                        var all = modal.Find("Tab_AllRegions").GetComponent<Button>();
                        var active = modal.Find("Tab_ActiveMap").GetComponent<Button>();
                        var supply = boot.Driver.Facade.BountyAndSupply;
                        int balance = supply.SaltSilverBalance;
                        int claimed = panel.ClaimedCount;

                        void AssertReadable(int expectedRows)
                        {
                            Canvas.ForceUpdateCanvases();
                            Assert.AreEqual(expectedRows, panel.DisplayedRowCount);
                            var modalRect = modal.GetComponent<RectTransform>();
                            Assert.AreEqual(1120f, modalRect.rect.width, 0.1f);
                            Assert.AreEqual(680f, modalRect.rect.height, 0.1f);
                            int visibleRows = 0;
                            foreach (Transform child in rows)
                            {
                                if (!child.gameObject.activeInHierarchy)
                                    continue;
                                visibleRows++;
                                var rect = child.GetComponent<RectTransform>();
                                Assert.GreaterOrEqual(rect.anchoredPosition.y - rect.rect.height,
                                    -rows.rect.height - 0.1f, child.name);
                            }
                            Assert.AreEqual(expectedRows, visibleRows);
                            foreach (Text label in modal.GetComponentsInChildren<Text>())
                            {
                                Assert.AreSame(font, label.font, label.text);
                                Assert.GreaterOrEqual(label.fontSize, 18, label.text);
                                Assert.LessOrEqual(label.preferredHeight,
                                    label.rectTransform.rect.height + 1f, label.text);
                            }
                            Assert.AreEqual(balance, supply.SaltSilverBalance);
                            Assert.AreEqual(claimed, panel.ClaimedCount);
                        }

                        AssertReadable(3);
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "map-bounty-readable-active-" + spec.MapId);
                        all.onClick.Invoke();
                        Assert.AreEqual(RpgMapBountyBoardScope.AllRegions, panel.ActiveScope);
                        AssertReadable(12);
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "map-bounty-readable-all-" + spec.MapId);
                        active.onClick.Invoke();
                        Assert.AreEqual(RpgMapBountyBoardScope.ActiveMap, panel.ActiveScope);
                        AssertReadable(3);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void BountyBoardHudPanel_NarrowPortraitLayoutKeepsBothScopesAndStackedActionsReadableAndRestoresLegacy()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapBountyBoardNarrowPortrait");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapBountyBoardHudPanel(root.transform, boot))
                {
                    UnlockRegionShortcuts(boot, RpgWorldMapId.EchoWell);
                    Assert.IsTrue(panel.Show());
                    panel.ApplyLayoutForViewportAspect(320f / 800f);
                    Assert.IsTrue(panel.IsNarrowPortraitLayout);

                    // Invalid aspects must not alter the active layout mode.
                    panel.ApplyLayoutForViewportAspect(0f);
                    panel.ApplyLayoutForViewportAspect(-0.5f);
                    panel.ApplyLayoutForViewportAspect(float.NaN);
                    panel.ApplyLayoutForViewportAspect(float.PositiveInfinity);
                    Assert.IsTrue(panel.IsNarrowPortraitLayout);

                    var canvas = root.transform.Find("MapBountyBoardHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("BountyBoardModalBox");
                    var modalRect = modal.GetComponent<RectTransform>();
                    var rows = modal.Find("BountyRows").GetComponent<RectTransform>();
                    var claimRect = modal.Find("ClaimEligibleBountiesButton").GetComponent<RectTransform>();
                    var closeRect = modal.Find("CloseBountyBoardButton").GetComponent<RectTransform>();

                    void AssertPortraitGeometry(int expectedRows, int minRowFontSize, float viewportAspect)
                    {
                        Canvas.ForceUpdateCanvases();
                        Assert.IsTrue(panel.IsNarrowPortraitLayout);
                        float expectedModalHeight = Mathf.Min(2800f, (1280f / viewportAspect) * 0.90f);
                        Assert.AreEqual(1220f, modalRect.rect.width, 0.1f);
                        Assert.AreEqual(expectedModalHeight, modalRect.rect.height, 0.5f);
                        Assert.AreEqual(expectedRows, panel.DisplayedRowCount);

                        // Stacked full-width action buttons with no overlap.
                        Assert.Greater(claimRect.anchorMin.y, closeRect.anchorMax.y);
                        Assert.AreEqual(0.04f, claimRect.anchorMin.x, 0.001f);
                        Assert.AreEqual(0.96f, claimRect.anchorMax.x, 0.001f);
                        Assert.AreEqual(0.04f, closeRect.anchorMin.x, 0.001f);
                        Assert.AreEqual(0.96f, closeRect.anchorMax.x, 0.001f);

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

                        foreach (Text label in modal.GetComponentsInChildren<Text>())
                        {
                            Assert.IsFalse(label.resizeTextForBestFit, label.name);
                            Assert.GreaterOrEqual(label.fontSize, minRowFontSize, label.name);
                            Assert.LessOrEqual(label.preferredHeight,
                                label.rectTransform.rect.height + 1f, label.name);
                        }
                    }

                    const float tallAspect = 320f / 800f;
                    AssertPortraitGeometry(3, 38, tallAspect);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-bounty-portrait-active-zh", 320, 800);

                    Assert.IsTrue(panel.TrySelectScope(RpgMapBountyBoardScope.AllRegions));
                    AssertPortraitGeometry(12, 36, tallAspect);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-bounty-portrait-all-zh", 320, 800);

                    const float shortAspect = 320f / 568f;
                    panel.ApplyLayoutForViewportAspect(shortAspect);
                    AssertPortraitGeometry(12, 32, shortAspect);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-bounty-portrait-short-all-zh", 320, 568);

                    const float phoneAspect = 390f / 844f;
                    panel.ApplyLayoutForViewportAspect(phoneAspect);
                    AssertPortraitGeometry(12, 36, phoneAspect);

                    panel.ApplyLayoutForViewportAspect(tallAspect);
                    Assert.IsTrue(panel.TrySelectScope(RpgMapBountyBoardScope.ActiveMap));
                    AssertPortraitGeometry(3, 38, tallAspect);

                    int before = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                    Assert.IsTrue(panel.TryClickClaimEligible());
                    Assert.Greater(boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, before);
                    AssertPortraitGeometry(3, 38, tallAspect);

                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    Canvas.ForceUpdateCanvases();
                    Assert.IsFalse(panel.IsNarrowPortraitLayout);
                    Assert.AreEqual(1120f, modalRect.rect.width, 0.1f);
                    Assert.AreEqual(680f, modalRect.rect.height, 0.1f);
                    Assert.AreEqual(claimRect.anchorMin.y, closeRect.anchorMin.y, 0.001f);
                    Assert.Less(claimRect.anchorMax.x, closeRect.anchorMin.x);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-bounty-legacy-restored-zh", 960, 540);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void BountyBoardHudPanel_AllFourRegions_RejectsInvalidScopeAndDisposedOwner()
        {
            var invalidScope = (RpgMapBountyBoardScope)255;
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("BountyDisposedOwner_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapBountyBoardHudPanel(root.transform, boot))
                    {
                        var canvas = root.transform.Find("MapBountyBoardHudPanel");
                        var modal = canvas.Find("BountyBoardModalBox");
                        var claim = modal.Find("ClaimEligibleBountiesButton").GetComponent<Button>().onClick;
                        var active = modal.Find("Tab_ActiveMap").GetComponent<Button>().onClick;
                        var all = modal.Find("Tab_AllRegions").GetComponent<Button>().onClick;
                        var close = modal.Find("CloseBountyBoardButton").GetComponent<Button>().onClick;

                        Assert.IsFalse(panel.Show(invalidScope));
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsFalse(canvas.gameObject.activeSelf);
                        Assert.IsTrue(panel.Show(RpgMapBountyBoardScope.ActiveMap));
                        Assert.IsFalse(panel.TrySelectScope(invalidScope));
                        Assert.IsFalse(panel.Show(invalidScope));
                        Assert.AreEqual(RpgMapBountyBoardScope.ActiveMap, panel.ActiveScope);
                        Assert.AreEqual(3, panel.DisplayedRowCount);
                        Assert.IsTrue(panel.TrySelectScope(RpgMapBountyBoardScope.AllRegions));
                        Assert.AreEqual(12, panel.DisplayedRowCount);
                        var summary = panel.ActiveMapSummary;
                        int claimed = panel.ClaimedCount;
                        int claimable = panel.ClaimableCount;
                        int rows = panel.DisplayedRowCount;
                        string header = panel.HeaderText;
                        string feedback = panel.FeedbackText;
                        string label = panel.ClaimButtonLabelText;

                        boot.Dispose();
                        claim.Invoke();
                        active.Invoke();
                        all.Invoke();
                        close.Invoke();
                        Assert.IsTrue(panel.IsVisible);
                        Assert.IsFalse(panel.TrySelectScope(RpgMapBountyBoardScope.ActiveMap));
                        Assert.IsFalse(panel.TryClickClaimEligible());
                        Assert.IsFalse(panel.TryClickClose());
                        Assert.IsTrue(panel.Hide());
                        Assert.IsFalse(panel.Show(RpgMapBountyBoardScope.ActiveMap));
                        Assert.IsFalse(panel.Show());
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsFalse(canvas.gameObject.activeSelf);
                        Assert.AreEqual(RpgMapBountyBoardScope.AllRegions, panel.ActiveScope);
                        Assert.AreEqual(summary, panel.ActiveMapSummary);
                        Assert.AreEqual(claimed, panel.ClaimedCount);
                        Assert.AreEqual(claimable, panel.ClaimableCount);
                        Assert.AreEqual(rows, panel.DisplayedRowCount);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(feedback, panel.FeedbackText);
                        Assert.AreEqual(label, panel.ClaimButtonLabelText);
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
        public void BountyBoardHudPanel_DisabledCanvasRejectsClaimScopeAndCloseUntilRestored()
        {
            var root = new GameObject("MapBountyBoardDisabledCanvas");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapBountyBoardHudPanel(root.transform, boot))
                {
                    UnlockRegionShortcuts(boot, RpgWorldMapId.EchoWell);
                    Assert.IsTrue(panel.Show());
                    var supply = boot.Driver.Facade.BountyAndSupply;
                    int before = supply.SaltSilverBalance;
                    int eligible = panel.ClaimableCount;
                    int reward = panel.ClaimableSaltSilver;
                    Assert.Greater(eligible, 0);
                    Assert.Greater(reward, 0);
                    string feedback = panel.FeedbackText;
                    var canvas = root.transform.Find("MapBountyBoardHudPanel").GetComponent<Canvas>();
                    var modal = canvas.transform.Find("BountyBoardModalBox");
                    var claim = modal.Find("ClaimEligibleBountiesButton").GetComponent<Button>();
                    var all = modal.Find("Tab_AllRegions").GetComponent<Button>();
                    var close = modal.Find("CloseBountyBoardButton").GetComponent<Button>();

                    canvas.enabled = false;
                    Assert.IsTrue(claim.IsInteractable());
                    all.onClick.Invoke();
                    claim.onClick.Invoke();
                    close.onClick.Invoke();
                    Assert.IsFalse(panel.TrySelectScope(RpgMapBountyBoardScope.AllRegions));
                    Assert.IsFalse(panel.TryClickClaimEligible());
                    Assert.IsFalse(panel.TryClickClose());
                    Assert.IsTrue(panel.IsVisible);
                    Assert.AreEqual(RpgMapBountyBoardScope.ActiveMap, panel.ActiveScope);
                    Assert.AreEqual(3, panel.DisplayedRowCount);
                    Assert.AreEqual(0, panel.ClaimedCount);
                    Assert.AreEqual(eligible, panel.ClaimableCount);
                    Assert.AreEqual(before, supply.SaltSilverBalance);
                    Assert.AreEqual(feedback, panel.FeedbackText);

                    canvas.enabled = true;
                    Assert.IsTrue(panel.TrySelectScope(RpgMapBountyBoardScope.AllRegions));
                    Assert.AreEqual(12, panel.DisplayedRowCount);
                    claim.onClick.Invoke();
                    Assert.AreEqual(eligible, panel.ClaimedCount);
                    Assert.AreEqual(before + reward, supply.SaltSilverBalance);
                    Assert.IsFalse(panel.TryClickClaimEligible());
                    Assert.IsTrue(panel.TryClickClose());
                    Assert.IsFalse(panel.IsVisible);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void BountyBoardHudPanel_SameRegionRestoreRequiresFreshClaimConfirmation()
        {
            var root = new GameObject("MapBountyBoardRestoredView");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapBountyBoardHudPanel(root.transform, boot))
                {
                    UnlockRegionShortcuts(boot, RpgWorldMapId.EchoWell);
                    string snapshot = boot.ExportSaveJson();
                    Assert.IsNotEmpty(snapshot);
                    boot.Driver.Facade.BountyAndSupply.AddSaltSilver(37);
                    Assert.IsTrue(panel.Show());
                    Assert.Greater(panel.ClaimableCount, 0);
                    var claim = root.transform.Find(
                        "MapBountyBoardHudPanel/BountyBoardModalBox/ClaimEligibleBountiesButton")
                        .GetComponent<Button>();
                    Assert.IsTrue(claim.IsInteractable());
                    int balanceBeforeRestore = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                    Assert.IsTrue(boot.TryImportSaveJson(snapshot, out string error), error);
                    Assert.AreNotEqual(balanceBeforeRestore, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                    var facade = boot.Driver.Facade;
                    Assert.AreEqual(RpgWorldMapId.EchoWell, facade.CurrentMapId);
                    var supply = facade.BountyAndSupply;
                    int before = supply.SaltSilverBalance;
                    var current = supply.BuildBountyBoardSummary(facade.GetCompletionSummary());
                    Assert.Greater(current.ClaimableCount, 0);
                    int claimedBefore = panel.ClaimedCount;

                    claim.onClick.Invoke();
                    Assert.AreEqual(before, supply.SaltSilverBalance);
                    Assert.AreEqual(claimedBefore, panel.ClaimedCount);
                    Assert.AreEqual(current.ClaimableCount, panel.ClaimableCount);
                    StringAssert.Contains("本境悬赏已更新", panel.FeedbackText);

                    Assert.IsTrue(panel.TryClickClaimEligible());
                    Assert.AreEqual(before + current.ClaimableSaltSilver, supply.SaltSilverBalance);
                    Assert.AreEqual(claimedBefore + current.ClaimableCount, panel.ClaimedCount);
                    Assert.IsFalse(panel.TryClickClaimEligible());
                    Assert.AreEqual(before + current.ClaimableSaltSilver, supply.SaltSilverBalance);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void BountyBoardHudPanel_RejectsStaleRegionClaimUntilBoardRefreshIsConfirmed()
        {
            var root = new GameObject("MapBountyBoardStaleRegion");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapBountyBoardHudPanel(root.transform, boot))
                {
                    UnlockRegionShortcuts(boot, RpgWorldMapId.EchoWell);
                    Assert.IsTrue(panel.Show());
                    Assert.Greater(panel.ClaimableCount, 0);
                    var claim = root.transform.Find(
                        "MapBountyBoardHudPanel/BountyBoardModalBox/ClaimEligibleBountiesButton")
                        .GetComponent<Button>();
                    Assert.IsTrue(claim.IsInteractable());
                    Assert.IsTrue(boot.SwitchMap(RpgWorldMapId.RedSaltHarbor));
                    // Red Salt Harbor has a landmark survey bounty, not a shortcut bounty.
                    var facade = boot.Driver.Facade;
                    var host = facade.Session.Host;
                    var markers = host.Layout.Markers;
                    Assert.GreaterOrEqual(markers.Count, 8);
                    for (int i = 0; i < 8; i++)
                    {
                        if (!host.Tracker.IsMarkerDiscovered(markers[i].Id))
                            Assert.IsTrue(host.Tracker.TryDiscoverMarker(markers[i].Id));
                    }
                    Assert.GreaterOrEqual(facade.GetCompletionSummary().DiscoveredMarkers, 8);
                    var supply = facade.BountyAndSupply;
                    var current = supply.BuildBountyBoardSummary(facade.GetCompletionSummary());
                    Assert.Greater(current.ClaimableCount, 0);
                    Assert.GreaterOrEqual(current.ClaimableSaltSilver, 45);
                    int before = supply.SaltSilverBalance;

                    claim.onClick.Invoke();
                    Assert.AreEqual(before, supply.SaltSilverBalance);
                    Assert.AreEqual(0, panel.ClaimedCount);
                    Assert.AreEqual(RpgWorldMapId.RedSaltHarbor, panel.ActiveMapSummary.MapId);
                    Assert.AreEqual(current.ClaimableCount, panel.ClaimableCount);
                    StringAssert.Contains("本境悬赏已更新", panel.FeedbackText);

                    Assert.IsTrue(panel.TryClickClaimEligible());
                    Assert.AreEqual(current.ClaimableCount, panel.ClaimedCount);
                    Assert.AreEqual(0, panel.ClaimableCount);
                    Assert.AreEqual(before + current.ClaimableSaltSilver, supply.SaltSilverBalance);
                    Assert.IsFalse(panel.TryClickClaimEligible());
                    Assert.AreEqual(before + current.ClaimableSaltSilver, supply.SaltSilverBalance);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void BountyBoardRequiresTheVisibleQuoteAfterSameRegionLiveProgressChanges()
        {
            var root = new GameObject("MapBountyBoardChangedLiveQuote");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapBountyBoardHudPanel(root.transform, boot))
                {
                    UnlockRegionShortcuts(boot, RpgWorldMapId.EchoWell);
                    Assert.IsTrue(panel.Show());
                    Assert.AreEqual(1, panel.ClaimableCount);
                    Assert.AreEqual(60, panel.ClaimableSaltSilver);
                    var revisionProperty = typeof(RpgMapSceneBootstrapper).GetProperty(
                        "SaveRestoreRevision", System.Reflection.BindingFlags.Instance |
                        System.Reflection.BindingFlags.NonPublic);
                    Assert.IsNotNull(revisionProperty);
                    var revision = (ulong)revisionProperty.GetValue(boot);
                    var facade = boot.Driver.Facade;
                    var host = facade.Session.Host;
                    Assert.GreaterOrEqual(host.Layout.Markers.Count, 6);
                    for (int i = 0; i < 6; i++)
                    {
                        string id = host.Layout.Markers[i].Id;
                        if (!host.Tracker.IsMarkerDiscovered(id))
                            Assert.IsTrue(host.Tracker.TryDiscoverMarker(id));
                    }
                    Assert.AreEqual(revision, (ulong)revisionProperty.GetValue(boot));
                    Assert.AreEqual(RpgWorldMapId.EchoWell, facade.CurrentMapId);
                    Assert.AreEqual(60, panel.ClaimableSaltSilver, "The old quote is still displayed.");

                    var canvas = root.transform.Find("MapBountyBoardHudPanel").GetComponent<Canvas>();
                    var claim = canvas.transform.Find("BountyBoardModalBox/ClaimEligibleBountiesButton")
                        .GetComponent<Button>();
                    int before = facade.BountyAndSupply.SaltSilverBalance;
                    claim.onClick.Invoke();
                    Assert.AreEqual(before, facade.BountyAndSupply.SaltSilverBalance);
                    Assert.AreEqual(0, panel.ClaimedCount);
                    Assert.AreEqual(2, panel.ClaimableCount);
                    Assert.AreEqual(100, panel.ClaimableSaltSilver);
                    StringAssert.Contains("本境悬赏已更新", panel.FeedbackText);
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "map-bounty-live-quote-updated-zh");

                    Assert.IsTrue(panel.TryClickClaimEligible());
                    Assert.AreEqual(before + 100, facade.BountyAndSupply.SaltSilverBalance);
                    Assert.AreEqual(2, panel.ClaimedCount);
                    Assert.IsFalse(panel.TryClickClaimEligible());
                    Assert.AreEqual(before + 100, facade.BountyAndSupply.SaltSilverBalance);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void UnlockRegionShortcuts(RpgMapSceneBootstrapper boot, RpgWorldMapId map)
        {
            var shortcuts = RpgMapContentCatalog.GetShortcuts(map);
            Assert.GreaterOrEqual(shortcuts.Count, 2);
            for (int i = 0; i < shortcuts.Count; i++)
            {
                var pos = new Vector2(shortcuts[i].TriggerTile.x + 0.5f,
                    shortcuts[i].TriggerTile.y + 0.5f);
                Assert.IsTrue(boot.Driver.Facade.ActivityDirector.CachesAndShortcuts
                    .TryUnlockNearbyShortcut(pos, 6f, out _));
            }
        }

        [Test]
        public void BountyBoardHudPanel_SwitchesScopesClaimsCompletedBountyIdempotentlyRespectsLockAndZeroLeak()
        {
            var root = new GameObject("MapBountyBoardHudPanelTestRoot");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapBountyBoardHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.TrySelectScope(RpgMapBountyBoardScope.AllRegions);
                    warmupPanel.TryClickClose();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapBountyBoardHudPanel(root.transform, boot))
                {
                    // Unlock 2 EchoWell shortcuts first while panel is still hidden.
                    IReadOnlyList<RpgWorldShortcutDef> shortcuts =
                        RpgMapContentCatalog.GetShortcuts(RpgWorldMapId.EchoWell);
                    Assert.GreaterOrEqual(shortcuts.Count, 2);
                    for (int i = 0; i < 2; i++)
                    {
                        Vector2 pos = new Vector2(shortcuts[i].TriggerTile.x + 0.5f, shortcuts[i].TriggerTile.y + 0.5f);
                        Assert.IsTrue(boot.Driver.Facade.ActivityDirector.CachesAndShortcuts
                            .TryUnlockNearbyShortcut(pos, 6f, out _));
                    }

                    panel.Refresh();
                    Assert.AreEqual(1, panel.ClaimableCount);
                    Assert.AreEqual(60, panel.ClaimableSaltSilver);
                    Assert.AreEqual(150, panel.RemainingSaltSilver);
                    StringAssert.Contains("+60 盐银", panel.ClaimButtonLabelText);
                    StringAssert.Contains("可领 1 项（+60 盐银）", panel.ActiveMapSummaryZh);

                    // Hidden panel must reject Try* calls AND direct stale button callbacks without claiming rewards.
                    Assert.IsFalse(panel.TrySelectScope(RpgMapBountyBoardScope.AllRegions));
                    Assert.IsFalse(panel.TryClickClaimEligible());
                    Assert.IsFalse(panel.TryClickClose());
                    Button claimBtn = root.transform
                        .Find("MapBountyBoardHudPanel/BountyBoardModalBox/ClaimEligibleBountiesButton")
                        .GetComponent<Button>();
                    claimBtn.onClick.Invoke();
                    Assert.AreEqual(0, panel.ClaimedCount);
                    Assert.AreEqual(0, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);

                    Assert.IsTrue(panel.Show());
                    Assert.AreEqual(RpgMapBountyBoardScope.ActiveMap, panel.ActiveScope);
                    Assert.AreEqual(3, panel.DisplayedRowCount);
                    Assert.AreEqual(12, panel.TotalBountyCount);
                    Assert.AreEqual(0, panel.ClaimedCount);
                    Assert.AreEqual(1, panel.ClaimableCount);

                    // Switch to AllRegions scope -> 12 regional bounties across all 4 maps.
                    Assert.IsTrue(panel.TrySelectScope(RpgMapBountyBoardScope.AllRegions));
                    Assert.AreEqual(RpgMapBountyBoardScope.AllRegions, panel.ActiveScope);
                    Assert.AreEqual(12, panel.DisplayedRowCount);

                    // Parent CanvasGroup lock blocks scope switch, claim, close, AND direct stale claim clicks cleanly.
                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(panel.TrySelectScope(RpgMapBountyBoardScope.ActiveMap));
                    Assert.IsFalse(panel.TryClickClaimEligible());
                    Assert.IsFalse(panel.TryClickClose());
                    claimBtn.onClick.Invoke();
                    Assert.AreEqual(0, panel.ClaimedCount);
                    Assert.AreEqual(0, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                    group.interactable = true;

                    // Claim eligible bounty -> credits 60 Salt-Silver idempotently.
                    Assert.IsTrue(panel.TryClickClaimEligible());
                    Assert.AreEqual(1, panel.ClaimedCount);
                    Assert.AreEqual(0, panel.ClaimableCount);
                    Assert.AreEqual(0, panel.ClaimableSaltSilver);
                    Assert.AreEqual(90, panel.RemainingSaltSilver);
                    Assert.AreEqual("领取本境已达标悬赏", panel.ClaimButtonLabelText);
                    StringAssert.Contains("剩余总赏 90", panel.HeaderText);
                    Assert.GreaterOrEqual(boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, 60);
                    Assert.IsTrue(panel.FeedbackText.Contains("盐银 +60"));
                    Assert.IsFalse(panel.TryClickClaimEligible());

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
    }
}
