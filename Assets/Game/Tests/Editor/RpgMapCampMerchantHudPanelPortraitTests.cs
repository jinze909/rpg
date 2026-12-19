using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapCampMerchantHudPanelPortraitTests
    {
        [Test]
        public void CampMerchantHudPanel_NarrowPortraitLayout_FitsSuppliesBountiesAndRestoresLegacy()
        {
            var root = new GameObject("CampMerchantNarrowPortraitLayout");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var store = (IDictionary<string, int>)boot.Store;
                    var haven = new RpgMapCampHavenService(
                        k => store.TryGetValue(k, out int v) ? v : 0,
                        (k, v) => store[k] = v);

                    using (var panel = new RpgMapCampMerchantHudPanel(root.transform, boot, haven))
                    {
                        var canvas = root.transform.Find("MapCampMerchantHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("MerchantModalBox").GetComponent<RectTransform>();
                        var header = modal.Find("HeaderLabel").GetComponent<Text>();
                        var feedback = modal.Find("FeedbackLabel").GetComponent<Text>();
                        var rows = modal.Find("MerchantRows").GetComponent<RectTransform>();
                        var suppliesTab = modal.Find("SuppliesTabButton").GetComponent<RectTransform>();
                        var bountiesTab = modal.Find("BountiesTabButton").GetComponent<RectTransform>();

                        Assert.IsTrue(panel.Show(RpgCampMerchantTab.Supplies));
                        panel.ApplyLayoutForViewportAspect(320f / 800f);
                        Canvas.ForceUpdateCanvases();

                        Assert.IsTrue(panel.IsNarrowPortraitLayout);
                        Assert.AreEqual(new Vector2(916f, 2160f), modal.sizeDelta);
                        Assert.AreEqual(34, header.fontSize);
                        Assert.AreEqual(28, feedback.fontSize);
                        Assert.AreEqual(30, suppliesTab.Find("Text").GetComponent<Text>().fontSize);
                        Assert.AreEqual(30, bountiesTab.Find("Text").GetComponent<Text>().fontSize);
                        Assert.Less(suppliesTab.anchorMax.x, bountiesTab.anchorMin.x);
                        Assert.AreEqual(0.04f, suppliesTab.anchorMin.x, 0.001f);
                        Assert.AreEqual(0.96f, bountiesTab.anchorMax.x, 0.001f);

                        Assert.Greater(panel.DisplayedRowCount, 0);
                        AssertRowsFit(rows, 30);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-camp-merchant-portrait-supplies-zh", 320, 800);

                        Assert.IsTrue(panel.SetTab(RpgCampMerchantTab.Bounties));
                        Canvas.ForceUpdateCanvases();
                        Assert.AreEqual(4, panel.DisplayedRowCount);
                        AssertRowsFit(rows, 30);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-camp-merchant-portrait-bounties-zh", 320, 800);

                        // Short phone portrait (320x568) adapts height to 90% of viewport without clipping rows.
                        panel.ApplyLayoutForViewportAspect(320f / 568f);
                        Canvas.ForceUpdateCanvases();
                        Assert.IsTrue(panel.IsNarrowPortraitLayout);
                        Assert.AreEqual(new Vector2(916f, 1534f), modal.sizeDelta);
                        AssertRowsFit(rows, 30);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-camp-merchant-portrait-short-bounties-zh", 320, 568);

                        Assert.IsTrue(panel.SetTab(RpgCampMerchantTab.Supplies));
                        Canvas.ForceUpdateCanvases();
                        AssertRowsFit(rows, 30);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-camp-merchant-portrait-short-supplies-zh", 320, 568);

                        // Invalid aspect values must not disturb active narrow-portrait state.
                        panel.ApplyLayoutForViewportAspect(float.NaN);
                        panel.ApplyLayoutForViewportAspect(float.PositiveInfinity);
                        panel.ApplyLayoutForViewportAspect(0f);
                        panel.ApplyLayoutForViewportAspect(-0.4f);
                        Assert.IsTrue(panel.IsNarrowPortraitLayout);

                        // Restoring 16:9 returns legacy geometry and font sizes cleanly.
                        panel.ApplyLayoutForViewportAspect(16f / 9f);
                        Canvas.ForceUpdateCanvases();
                        Assert.IsFalse(panel.IsNarrowPortraitLayout);
                        Assert.AreEqual(new Vector2(900f, 510f), modal.sizeDelta);
                        Assert.AreEqual(18, header.fontSize);
                        Assert.AreEqual(16, feedback.fontSize);
                        AssertRowsFit(rows, 16);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-camp-merchant-legacy-restored-zh", 960, 540);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LiveMerchantTabsChangeLanguageWithoutReplacingStockQuotes()
        {
            string previous = RpgUiLocalization.Language;
            var root = new GameObject("Merchant tabs live locale");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                // Own the EventSystem so EditMode does not depend on EventSystem.current registration.
                var events = root.AddComponent<EventSystem>();
                var controller = root.AddComponent<RpgMapPlayModeController>();
                controller.Initialize(overrideMap: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null });
                var menu = controller.MenuRouter;
                var haven = controller.CampHaven;
                var supply = controller.Bootstrapper.Driver.Facade.BountyAndSupply;
                supply.AddSaltSilver(40);
                Assert.IsTrue(menu.OpenModal(RpgMapModalKind.CampMerchant));
                var panel = menu.MerchantPanel;
                Assert.IsTrue(panel.SetTab(RpgCampMerchantTab.Supplies));
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                var canvas = root.transform.Find("MapPlayModeUiRoot/MapCampMerchantHudPanel").GetComponent<Canvas>();
                var modal = canvas.transform.Find("MerchantModalBox");
                var rows = modal.Find("MerchantRows");
                var supplies = modal.Find("SuppliesTabButton").GetComponent<Button>();
                var bounties = modal.Find("BountiesTabButton").GetComponent<Button>();
                var stockRow = rows.Find("SupplyRow_flare");
                Assert.IsNotNull(stockRow);
                var quotedAction = stockRow.Find("ActionButton").GetComponent<Button>();
                var originalOffer = quotedAction.onClick;
                Assert.IsTrue(quotedAction.IsInteractable());
                var quote = stockRow.Find("Label").GetComponent<Text>();
                string quotedText = quote.text;
                Assert.IsTrue(quotedText.Contains("单价") && quotedText.Contains("盐银"), quotedText);
                int silver = supply.SaltSilverBalance;
                int owned = supply.GetOwnedSupplyCount("flare");
                int price = haven.GetDiscountedUnitCost(RpgWorldMapId.EchoWell, "flare");
                var actionCaption = quotedAction.GetComponentInChildren<Text>(true);
                Assert.AreEqual("兑换×1", actionCaption.text);

                AssertTab(supplies, "营地补给兑换");
                AssertTab(bounties, "区域悬赏契约");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Canvas.ForceUpdateCanvases();
                AssertTab(supplies, "Camp supplies");
                AssertTab(bounties, "Regional bounty contracts");
                Assert.AreSame(stockRow, rows.Find("SupplyRow_flare"));
                Assert.AreNotEqual(quotedText, quote.text);
                Assert.IsTrue(quote.text.Contains("Salt-Silver each"), quote.text);
                Assert.LessOrEqual(quote.preferredHeight, quote.rectTransform.rect.height + 1f);
                Assert.AreSame(quotedAction, stockRow.Find("ActionButton").GetComponent<Button>());
                Assert.AreSame(originalOffer, quotedAction.onClick);
                Assert.AreEqual("Buy ×1", actionCaption.text);
                Assert.LessOrEqual(actionCaption.preferredHeight, actionCaption.rectTransform.rect.height + 1f);
                Assert.AreEqual(silver, supply.SaltSilverBalance);
                Assert.AreEqual(owned, supply.GetOwnedSupplyCount("flare"));
                Assert.AreEqual(RpgCampMerchantTab.Supplies, panel.CurrentTab);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-camp-merchant-live-tabs-320x568-en", 320, 568);

                // Existing quote remains usable once. Refresh must retire this
                // exact callback so a duplicated input cannot buy another flare.
                ClickMerchantAtPhoneEdge(canvas, events, quotedAction);
                Assert.AreEqual(silver - price, supply.SaltSilverBalance);
                Assert.AreEqual(owned + 1, supply.GetOwnedSupplyCount("flare"));
                originalOffer.Invoke();
                Assert.AreEqual(silver - price, supply.SaltSilverBalance);
                Assert.AreEqual(owned + 1, supply.GetOwnedSupplyCount("flare"));

                ClickMerchantAtPhoneEdge(canvas, events, bounties);
                Assert.AreEqual(RpgCampMerchantTab.Bounties, panel.CurrentTab);
                Transform bountyRow = rows.GetChild(rows.childCount - 2);
                Transform claimRow = rows.Find("ClaimAllBountiesRow");
                Assert.IsNotNull(bountyRow);
                Assert.IsNotNull(claimRow);
                Text bountyRowLabel = bountyRow.Find("Label").GetComponent<Text>();
                Text claimRowLabel = claimRow.Find("Label").GetComponent<Text>();
                Text bountyActionLabel = bountyRow.Find("ActionButton/Text").GetComponent<Text>();
                Text claimActionLabel = claimRow.Find("ActionButton/Text").GetComponent<Text>();
                Assert.IsTrue(bountyRowLabel.text.Contains("Reward Salt-Silver +"), bountyRowLabel.text);
                Assert.AreEqual("Settle every completed bounty contract in this region at once", claimRowLabel.text);
                Assert.AreEqual("In progress", bountyActionLabel.text);
                Assert.AreEqual("Nothing to claim", claimActionLabel.text);
                Canvas.ForceUpdateCanvases();
                Assert.LessOrEqual(bountyActionLabel.preferredHeight, bountyActionLabel.rectTransform.rect.height + 1f);
                Assert.LessOrEqual(claimActionLabel.preferredHeight, claimActionLabel.rectTransform.rect.height + 1f);
                int bountySilver = supply.SaltSilverBalance;
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-camp-merchant-bounties-320x568-en", 320, 568);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Canvas.ForceUpdateCanvases();
                AssertTab(supplies, "营地补给兑换");
                AssertTab(bounties, "区域悬赏契约");
                Assert.AreSame(bountyRow, rows.GetChild(rows.childCount - 2));
                Assert.AreSame(claimRow, rows.Find("ClaimAllBountiesRow"));
                Assert.IsTrue(bountyRowLabel.text.Contains("奖励 盐银+"), bountyRowLabel.text);
                Assert.AreEqual("一次性结算本区域全部已完成悬赏契约", claimRowLabel.text);
                Assert.AreEqual("进行中", bountyActionLabel.text);
                Assert.AreEqual("暂无可领", claimActionLabel.text);
                Assert.LessOrEqual(bountyRowLabel.preferredHeight, bountyRowLabel.rectTransform.rect.height + 1f);
                Assert.LessOrEqual(claimRowLabel.preferredHeight, claimRowLabel.rectTransform.rect.height + 1f);
                Assert.AreEqual(RpgCampMerchantTab.Bounties, panel.CurrentTab);
                Assert.AreEqual(silver - price, supply.SaltSilverBalance);
                Assert.AreEqual(bountySilver, supply.SaltSilverBalance);
                Assert.LessOrEqual(bountyActionLabel.preferredHeight, bountyActionLabel.rectTransform.rect.height + 1f);
                Assert.LessOrEqual(claimActionLabel.preferredHeight, claimActionLabel.rectTransform.rect.height + 1f);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-camp-merchant-bounties-320x568-zh", 320, 568);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-camp-merchant-live-tabs-320x568-zh", 320, 568);

                panel.ApplyLayoutForViewportAspect(16f / 9f);
                Transform legacyBountyRow = rows.GetChild(rows.childCount - 2);
                Transform legacyClaimRow = rows.Find("ClaimAllBountiesRow");
                Text legacyBountyLabel = legacyBountyRow.Find("ActionButton/Text").GetComponent<Text>();
                Text legacyClaimLabel = legacyClaimRow.Find("ActionButton/Text").GetComponent<Text>();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.AreSame(legacyBountyRow, rows.GetChild(rows.childCount - 2));
                Assert.AreSame(legacyClaimRow, rows.Find("ClaimAllBountiesRow"));
                Assert.AreEqual("Settle every completed bounty contract in this region at once", legacyClaimRow.Find("Label").GetComponent<Text>().text);
                Assert.AreEqual("In progress", legacyBountyLabel.text);
                Assert.AreEqual("Nothing to claim", legacyClaimLabel.text);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void ClickMerchantAtPhoneEdge(Canvas canvas, EventSystem events, Button button)
        {
            const int width = 320, height = 568;
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            Assert.IsNotNull(raycaster, "The playable map controller supplies the real merchant raycaster.");
            var rig = new GameObject("Merchant short portrait evidence camera", typeof(Camera));
            var camera = rig.GetComponent<Camera>();
            var target = RenderTexture.GetTemporary(width, height, 0);
            var scaler = canvas.GetComponent<CanvasScaler>();
            var old = (canvas.renderMode, canvas.worldCamera, canvas.planeDistance, canvas.scaleFactor, scaler.enabled);
            var click = new PointerEventData(events) { button = PointerEventData.InputButton.Left };
            try
            {
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x, height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                var corners = new Vector3[4];
                ((RectTransform)button.transform).GetWorldCorners(corners);
                Vector2 lower = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                Vector2 upper = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                Assert.That(lower.x >= 0f && upper.x <= width && lower.y >= 0f && upper.y <= height, Is.True, button.name);
                Assert.That(upper.y - lower.y, Is.GreaterThanOrEqualTo(22f), button.name);
                var hits = new List<RaycastResult>();
                GameObject At(float x, float y)
                {
                    click.position = new Vector2(x, y);
                    hits.Clear();
                    raycaster.Raycast(click, hits);
                    return hits.Count > 0 ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) : null;
                }
                Assert.That(At((upper.x + lower.x) * 0.5f, lower.y - 1f), Is.Not.SameAs(button.gameObject));
                var hit = At(upper.x - 2f, lower.y + 1f);
                Assert.That(hit, Is.SameAs(button.gameObject));
                Assert.That(ExecuteEvents.Execute(hit, click, ExecuteEvents.pointerClickHandler), Is.True);
            }
            finally
            {
                (canvas.renderMode, canvas.worldCamera, canvas.planeDistance, canvas.scaleFactor, scaler.enabled) = old;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(rig);
            }
        }

        private static void AssertTab(Button button, string expected)
        {
            Canvas.ForceUpdateCanvases();
            var label = button.GetComponentInChildren<Text>();
            Assert.AreEqual(expected, label.text);
            Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 1f, label.text);
            Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, label.text);
        }

        private static void AssertRowsFit(RectTransform rows, int expectedFontSize)
        {
            float previousBottom = 0f;
            foreach (Transform child in rows)
            {
                if (!child.gameObject.activeInHierarchy)
                    continue;
                var rect = child.GetComponent<RectTransform>();
                Assert.LessOrEqual(rect.anchoredPosition.y, previousBottom + 0.1f, child.name);
                previousBottom = rect.anchoredPosition.y - rect.rect.height;
                Assert.GreaterOrEqual(previousBottom, -rows.rect.height - 0.1f, child.name);
                var label = child.Find("Label").GetComponent<Text>();
                var btnText = child.Find("ActionButton/Text").GetComponent<Text>();
                Assert.AreEqual(expectedFontSize, label.fontSize, child.name);
                Assert.AreEqual(expectedFontSize, btnText.fontSize, child.name);
                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, label.text);
            }
        }
    }
}
