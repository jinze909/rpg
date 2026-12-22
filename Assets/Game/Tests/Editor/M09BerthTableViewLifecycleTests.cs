using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M09BerthTableViewLifecycleTests
    {
        [Test]
        public void FeeEvidenceReadBlocksReentrantNegotiationAndSettlement()
        {
            var root = new GameObject("M09 fee evidence reentry");
            M09BerthTableView view = null;
            try
            {
                var session = new M09BerthTableSession(
                    shenLiPresent: false, officialRegistrationEffective: true);
                bool paid = true, insideRead = false, exerciseReentry = false;
                int settleCalls = 0, reads = 0;
                view = new M09BerthTableView(root.transform, session, _ => settleCalls++,
                    shipwrightFeePaidInWorld: () =>
                    {
                        reads++;
                        if (exerciseReentry && !insideRead)
                        {
                            insideRead = true;
                            try
                            {
                                view.Refresh();
                                view.HanQiaoButton.onClick.Invoke();
                                view.QiQueButton.onClick.Invoke();
                                view.ShipwrightButton.onClick.Invoke();
                                view.SettleButton.onClick.Invoke();
                            }
                            finally { insideRead = false; }
                        }
                        return paid;
                    });
                exerciseReentry = true;
                int before = reads;
                view.Refresh();
                Assert.That(reads, Is.EqualTo(before + 1));
                Assert.That(session.AddedBerths, Is.Zero);
                Assert.That(settleCalls, Is.Zero);

                paid = false; // Evidence withdrawn after the button was displayed.
                view.ShipwrightButton.onClick.Invoke();
                Assert.That(session.AddedBerths, Is.Zero);
                Assert.That(session.ShipwrightFeePaid, Is.False);
                Assert.That(settleCalls, Is.Zero);

                paid = true;
                view.ShipwrightButton.onClick.Invoke();
                Assert.That(session.AddedBerths, Is.EqualTo(2));
                Assert.That(session.NegotiatedExchanges,
                    Is.EqualTo(M09BerthExchangeFlags.ShipwrightExtraBerths));
                Assert.That(session.ShipwrightFeePaid, Is.True);
                Assert.That(settleCalls, Is.Zero);
                view.ShipwrightButton.onClick.Invoke();
                Assert.That(session.AddedBerths, Is.EqualTo(2));

                view.QiQueButton.onClick.Invoke();
                Assert.That(session.AddedBerths, Is.EqualTo(5));
                view.SettleButton.onClick.Invoke();
                Assert.That(settleCalls, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FeeEvidenceCallbackDisposingPanelCannotCommitExchange()
        {
            var root = new GameObject("M09 fee evidence disposal");
            M09BerthTableView view = null;
            try
            {
                var session = new M09BerthTableSession(shenLiPresent: false);
                bool closeOnRead = false;
                view = new M09BerthTableView(root.transform, session, _ => { },
                    shipwrightFeePaidInWorld: () =>
                    {
                        if (closeOnRead) view.Dispose();
                        return true;
                    });
                Button button = view.ShipwrightButton;
                closeOnRead = true;
                Assert.DoesNotThrow(() => button.onClick.Invoke());
                Assert.That(view.IsDisposed, Is.True);
                Assert.That(session.AddedBerths, Is.Zero);
                Assert.That(session.ShipwrightFeePaid, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LayoutForViewportAspectIgnoresNonFiniteAndNonPositiveAspects()
        {
            var root = new GameObject("M09 view invalid aspect");
            M09BerthTableView view = null;
            try
            {
                var session = new M09BerthTableSession();
                view = new M09BerthTableView(root.transform, session, _ => { });
                Vector3 initialScale = view.Panel.localScale;

                foreach (float aspect in new[]
                    { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 0f, -1.5f })
                {
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));
                    Assert.That(view.Panel.localScale, Is.EqualTo(initialScale));
                    Assert.That(view.IsDisposed, Is.False);
                }
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DestroyedButtonLabelMarksViewDisposedAndPreventsRefreshException()
        {
            var root = new GameObject("M09 view destroyed label");
            M09BerthTableView view = null;
            try
            {
                var session = new M09BerthTableSession();
                view = new M09BerthTableView(root.transform, session, _ => { });
                Text label = view.HanQiaoButton.GetComponentInChildren<Text>(true);
                Assert.That(label, Is.Not.Null);

                UnityEngine.Object.DestroyImmediate(label);
                Assert.That(view.IsDisposed, Is.True);
                Assert.DoesNotThrow(() => view.Refresh());
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ExternalCanvasDestructionDisposesOnActionClickWithoutMutatingSessionOrSettling()
        {
            var root = new GameObject("M09 view destroyed canvas click");
            M09BerthTableView view = null;
            try
            {
                var session = new M09BerthTableSession();
                int settleCalls = 0;
                view = new M09BerthTableView(root.transform, session, _ => settleCalls++);
                Button hanBtn = view.HanQiaoButton;
                Button reconcileBtn = view.ReconcileButton;
                Button settleBtn = view.SettleButton;

                UnityEngine.Object.DestroyImmediate(view.Panel.parent.gameObject);
                Assert.That(view.IsDisposed, Is.True);

                Assert.DoesNotThrow(() => hanBtn.onClick.Invoke());
                Assert.DoesNotThrow(() => reconcileBtn.onClick.Invoke());
                Assert.DoesNotThrow(() => settleBtn.onClick.Invoke());
                Assert.That(session.AddedBerths, Is.Zero);
                Assert.That(session.ShenReconciled, Is.False);
                Assert.That(settleCalls, Is.Zero);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void UnavailablePortraitExchangeStaysLegibleAndCannotWriteABerth()
        {
            AssertUnavailablePortraitExchange(chinese: false);
            AssertUnavailablePortraitExchange(chinese: true);
        }

        private static void AssertUnavailablePortraitExchange(bool chinese)
        {
            var root = new GameObject("M09 unavailable exchange legibility");
            var language = RpgUiLocalization.Language;
            M09BerthTableView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                var session = new M09BerthTableSession(baseBerths: 18, pendingNames: 23,
                    shenLiPresent: true, officialRegistrationEffective: false);
                view = new M09BerthTableView(root.transform, session, _ => { });
                view.LayoutForViewportAspect(320f / 800f);
                var unavailable = view.HanQiaoButton;
                var available = view.QiQueButton;
                Assert.That(unavailable.gameObject.activeInHierarchy, Is.True);
                Assert.That(unavailable.IsInteractable(), Is.False);
                Assert.That(available.IsInteractable(), Is.True);
                var unavailableLabel = unavailable.GetComponentInChildren<Text>();
                var availableLabel = available.GetComponentInChildren<Text>();
                Assert.That(unavailableLabel.color.a, Is.InRange(0.72f, 0.80f),
                    "Keep disabled text readable at narrow scale without using full active ink.");
                Assert.That(availableLabel.color.a, Is.EqualTo(1f));
                unavailable.onClick.Invoke();
                Assert.That(session.AddedBerths, Is.Zero, "Readable does not mean available.");
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PortraitBerthTableStacksAllFiveActionsCleanlyInEnglish()
        {
            AssertPortraitBerthTableLayout(chinese: false);
        }

        [Test]
        public void PortraitBerthTableStacksAllFiveActionsCleanlyInChinese()
        {
            AssertPortraitBerthTableLayout(chinese: true);
        }

        [Test]
        public void MissingPortraitLayoutChildRetiresViewOnResize()
        {
            var root = new GameObject("M09 view missing border on resize");
            M09BerthTableView view = null;
            try
            {
                var session = new M09BerthTableSession();
                view = new M09BerthTableView(root.transform, session, _ => { });
                Transform border = view.Panel.Find("M09 berth border");
                Assert.That(border, Is.Not.Null);
                UnityEngine.Object.DestroyImmediate(border.gameObject);

                Assert.That(view.IsDisposed, Is.True);
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(320f / 800f));
                Assert.That(view.Panel == null, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertPortraitBerthTableLayout(bool chinese)
        {
            var root = new GameObject("M09 berth portrait regression");
            string previousLanguage = RpgUiLocalization.Language;
            M09BerthTableView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                // Effective M02 papers keep Han Qiao's voyage on offer, so
                // all five actions are laid out live.
                var session = new M09BerthTableSession(
                    baseBerths: 18, pendingNames: 23,
                    shenLiPresent: true, qiDebtPreviouslyKnown: false,
                    officialRegistrationEffective: true);
                int settleCalls = 0;
                // Exercise the long second-world paragraph seen by the live port capture,
                // not only the short pre-notice table previously used in this geometry test.
                view = new M09BerthTableView(root.transform, session, _ => settleCalls++,
                    showSecondWorldNotice: true);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Summary.resizeTextForBestFit, Is.False);
                Assert.That(view.Summary.text, Does.Contain(RpgUiLocalization.Get(
                    "m09.berth_table.second_world_notice", RpgUiLocalization.Language)));

                Canvas canvas = view.Summary.GetComponentInParent<Canvas>();
                string suffix = chinese ? "-zh" : "-en";
                var buttons = new[]
                {
                    view.HanQiaoButton,
                    view.ShipwrightButton,
                    view.QiQueButton,
                    view.ReconcileButton,
                    view.SettleButton
                };

                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 980f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(32));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(32));
                Assert.That(view.Summary.fontSize, Is.EqualTo(26));
                Assert.That(view.Summary.resizeTextMaxSize, Is.EqualTo(26));

                var headingRect = view.Heading.rectTransform;
                var summaryRect = view.Summary.rectTransform;
                Assert.That(summaryRect.anchoredPosition.y + summaryRect.rect.height / 2f,
                    Is.LessThan(headingRect.anchoredPosition.y - headingRect.rect.height / 2f));

                float lowerEdge = summaryRect.anchoredPosition.y - summaryRect.rect.height / 2f;
                foreach (Button button in buttons)
                {
                    var rect = (RectTransform)button.transform;
                    var label = button.GetComponentInChildren<Text>();
                    Assert.That(button.IsInteractable(), Is.True, button.name);
                    Assert.That(rect.rect.height / 3f, Is.GreaterThanOrEqualTo(24f), button.name);
                    Assert.That(rect.anchoredPosition.x, Is.Zero, button.name);
                    Assert.That(label.fontSize, Is.EqualTo(27), button.name);
                    Assert.That(label.resizeTextMaxSize, Is.EqualTo(27), button.name);
                    Assert.That(rect.anchoredPosition.y + rect.rect.height / 2f,
                        Is.LessThan(lowerEdge), button.name);
                    lowerEdge = rect.anchoredPosition.y - rect.rect.height / 2f;
                }

                AssertNativePortraitEdgesAndText(canvas, view, buttons, minSummaryPx: 8);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m09-berth-portrait-initial" + suffix, 320, 800);

                // Trigger both disclosures (longest multi-paragraph summary) and verify portrait layout and unclipped text.
                view.QiQueButton.onClick.Invoke();
                view.ReconcileButton.onClick.Invoke();
                Assert.That(session.QiDebtDisclosedHere, Is.True);
                Assert.That(session.ShenReconciled, Is.True);
                AssertNativePortraitEdgesAndText(canvas, view, buttons, minSummaryPx: 7);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m09-berth-portrait-disclosed" + suffix, 320, 800);

                // Restore 16:9 legacy geometry and verify all exact legacy metrics and Best Fit caps.
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Panel.sizeDelta, Is.EqualTo(new Vector2(904f, 328f)));
                Assert.That(view.Heading.fontSize, Is.EqualTo(19));
                Assert.That(view.Heading.resizeTextMaxSize, Is.EqualTo(19));
                Assert.That(view.Summary.fontSize, Is.EqualTo(15));
                Assert.That(view.Summary.resizeTextMaxSize, Is.EqualTo(15));
                Assert.That(((RectTransform)view.HanQiaoButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(414f, 34f)));
                Assert.That(((RectTransform)view.SettleButton.transform).sizeDelta,
                    Is.EqualTo(new Vector2(286f, 34f)));
                var hanLabel = view.HanQiaoButton.GetComponentInChildren<Text>();
                var settleLabel = view.SettleButton.GetComponentInChildren<Text>();
                Assert.That(hanLabel.fontSize, Is.EqualTo(14));
                Assert.That(hanLabel.resizeTextMaxSize, Is.EqualTo(14));
                Assert.That(settleLabel.fontSize, Is.EqualTo(15));
                Assert.That(settleLabel.resizeTextMaxSize, Is.EqualTo(15));
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m09-berth-legacy-layout" + suffix, 320, 800);

                // Return to portrait and verify settle action fires cleanly.
                view.LayoutForViewportAspect(320f / 800f);
                view.SettleButton.onClick.Invoke();
                Assert.That(settleCalls, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertNativePortraitEdgesAndText(
            Canvas canvas, M09BerthTableView view, Button[] controls, int minSummaryPx)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var oldActive = RenderTexture.active;
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            var probeObject = new GameObject("M09 berth 320x800 canvas raycast", typeof(Camera));
            var camera = probeObject.GetComponent<Camera>();
            RenderTexture target = null;
            try
            {
                target = RenderTexture.GetTemporary(320, 800, 24);
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.cullingMask = 1 << canvas.gameObject.layer;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(320f / scaler.referenceResolution.x,
                    800f / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                camera.Render();

                AssertRenderedBestFitUnclipped(view.Heading, minRenderedPx: 9, "heading");
                AssertRenderedBestFitUnclipped(view.Summary, minRenderedPx: minSummaryPx, "summary");

                var corners = new Vector3[4];
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left };
                foreach (var button in controls)
                {
                    AssertRenderedBestFitUnclipped(
                        button.GetComponentInChildren<Text>(), minRenderedPx: 8, button.name);
                    ((RectTransform)button.transform).GetWorldCorners(corners);
                    Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                    Assert.That(low.x >= 0f && high.x <= 320f && low.y >= 0f && high.y <= 800f &&
                        high.y - low.y > 2f, Is.True, button.name + " must fit the evidence viewport.");
                    foreach (float y in new[] { low.y + 1f, high.y - 1f })
                    {
                        data.position = new Vector2((low.x + high.x) * 0.5f, y);
                        hits.Clear();
                        raycaster.Raycast(data, hits);
                        Assert.That(hits, Is.Not.Empty, button.name + " at y=" + y);
                        GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                        Assert.That(handler, Is.SameAs(button.gameObject), button.name + " at y=" + y);
                    }
                }
            }
            finally
            {
                RenderTexture.active = oldActive;
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldDistance;
                canvas.scaleFactor = oldScale;
                scaler.enabled = oldScaler;
                Canvas.ForceUpdateCanvases();
                if (target != null) RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(probeObject);
            }
        }

        private static void AssertRenderedBestFitUnclipped(Text label, int minRenderedPx, string context)
        {
            var actual = label.cachedTextGenerator;
            var settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            int renderedFontPx = label.resizeTextForBestFit
                ? actual.fontSizeUsedForBestFit
                : Mathf.RoundToInt(settings.fontSize * settings.scaleFactor);
            Assert.That(renderedFontPx, Is.GreaterThanOrEqualTo(minRenderedPx), context);
            if (label.resizeTextForBestFit)
                settings.fontSize = Mathf.RoundToInt(renderedFontPx / settings.scaleFactor);
            settings.resizeTextForBestFit = false;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            using (var unclipped = new TextGenerator())
            {
                Assert.That(unclipped.Populate(RpgCjkText.DrawnTextOf(label), settings), Is.True, context);
                Assert.That(actual.characterCountVisible, Is.GreaterThan(0), context);
                Assert.That(actual.characterCountVisible, Is.EqualTo(unclipped.characterCountVisible), context);
            }
        }

        [Test]
        public void BerthExchangeConsequencesFollowPlayerSettingInBothLanguages()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M09 berth choice consequences");
            var paidRoot = new GameObject("M09 paid shipwright consequences");
            M09BerthTableView view = null;
            M09BerthTableView paidView = null;
            using (new ChoiceConsequencesSetting(false))
            {
                ChoiceConsequencesSetting.Clear();
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    view = new M09BerthTableView(root.transform,
                        new M09BerthTableSession(), _ => { });
                    string Label(Button button) => button.GetComponentInChildren<Text>(true).text;

                    Assert.That(RpgChoiceConsequences.Shown, Is.False);
                    Assert.That(Label(view.HanQiaoButton), Is.EqualTo("找韩峤批民用航次"));
                    Assert.That(Label(view.ShipwrightButton), Is.EqualTo("找修船匠加铺"));
                    Assert.That(Label(view.QiQueButton), Is.EqualTo("请祁雀让出载货航次"));

                    RpgChoiceConsequences.Set(true);
                    Assert.That(Label(view.HanQiaoButton), Is.EqualTo("找韩峤批民用航次（+3，需盖印户籍）"));
                    Assert.That(Label(view.ShipwrightButton), Is.EqualTo("找修船匠加铺（+2，沈砾教徒弟两天）"));
                    Assert.That(Label(view.QiQueButton), Is.EqualTo("请祁雀让出载货航次（+3，谈船工分成）"));

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(Label(view.HanQiaoButton), Is.EqualTo("Ask Han Qiao for a run (+3, stamped papers)"));
                    Assert.That(Label(view.ShipwrightButton), Is.EqualTo("Shipwright's bunks (+2, Shen Li teaches 2 days)"));
                    Assert.That(Label(view.QiQueButton), Is.EqualTo("Ask Qi Que for her cargo run (+3, crew's cut)"));

                    RpgChoiceConsequences.Set(false);
                    Assert.That(Label(view.HanQiaoButton), Is.EqualTo("Ask Han Qiao for a run"));
                    Assert.That(Label(view.ShipwrightButton), Is.EqualTo("Shipwright's bunks"));
                    Assert.That(Label(view.QiQueButton), Is.EqualTo("Ask Qi Que for her cargo run"));

                    paidView = new M09BerthTableView(paidRoot.transform,
                        new M09BerthTableSession(shenLiPresent: false), _ => { },
                        shipwrightFeePaidInWorld: () => true);
                    Assert.That(paidView.ShipwrightButton.gameObject.activeSelf, Is.True);
                    Assert.That(Label(paidView.ShipwrightButton), Is.EqualTo("Shipwright's bunks"));
                    RpgChoiceConsequences.Set(true);
                    Assert.That(Label(paidView.ShipwrightButton),
                        Is.EqualTo("Shipwright's bunks (+2, fee already paid)"));
                }
                finally
                {
                    paidView?.Dispose();
                    view?.Dispose();
                    RpgUiLocalization.SetLanguage(previousLanguage);
                    UnityEngine.Object.DestroyImmediate(paidRoot);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

    }
}
