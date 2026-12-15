using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Rpg.Tests.Editor
{
    public sealed class M06MineCampReconViewTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedVerifiedM05Arrival(Dictionary<string, int> values)
        {
            Action<string, int> write = (key, value) => values[key] = value;
            Func<string, int> read = Reader(values);
            var manifest = new M04DepartureManifest(M03VoyageChoice.QiQueMerchant,
                "Verified civilian hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(fog.IsComplete && fog.Succeeded, Is.True);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);

            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, 10, true, true), read, write), Is.True);
        }

        [Test]
        public void RecordingReconLeadPersistsOnceAndHidesConfirmButton()
        {
            var root = new GameObject("M06 recon view confirm");
            var values = new Dictionary<string, int>();
            SeedVerifiedM05Arrival(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampReconView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(M06MineCampReconSession.TryLoad(read, out var session), Is.True);
                int callbacks = 0;
                view = new M06MineCampReconView(root.transform, M06MineCampLead.MineTunnelAndPump, lead =>
                {
                    callbacks++;
                    Assert.That(session.TryInspectLead(lead, read, write), Is.True);
                });

                Assert.That(view.Heading.text, Does.Contain("矿道与主排水泵"));
                Assert.That(view.Summary.text, Does.Contain("五百人"));
                Assert.That(session.IsLeadObserved(M06MineCampLead.MineTunnelAndPump), Is.False);

                view.ConfirmButton.onClick.Invoke();
                view.ConfirmButton.onClick.Invoke();
                Assert.That(callbacks, Is.EqualTo(1));
                Assert.That(view.ConfirmButton.gameObject.activeSelf, Is.False);
                Assert.That(session.IsLeadObserved(M06MineCampLead.MineTunnelAndPump), Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void BottomPanelStaysInSafeRegionAndSupportsLocaleAndAspectSwitches()
        {
            var root = new GameObject("M06 recon view layout");
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampReconView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new M06MineCampReconView(root.transform, M06MineCampLead.GuardPatrol, _ => { });
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));
                Assert.That(view.Panel.anchorMax.y, Is.EqualTo(0f));
                Assert.That(view.Panel.sizeDelta.y, Is.LessThan(220f));
                Assert.That(view.Panel.sizeDelta.x, Is.LessThan(RpgUiTheme.ReferenceWidth));
                Assert.That(view.Heading.text, Does.Contain("RED SALT MINE CAMP"));
                Assert.That(view.Summary.text, Does.Contain("20 minutes"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Heading.text, Does.Contain("赤盐矿营侦察"));
                Assert.That(view.Summary.text, Does.Contain("二十分钟"));

                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));
                Assert.That(view.ConfirmButton.interactable, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedHostSaveRetainsConfirmButtonForExactlyOneRetry()
        {
            var root = new GameObject("M06 recon view retry");
            M06MineCampReconView view = null;
            try
            {
                int attempts = 0;
                int successes = 0;
                view = new M06MineCampReconView(root.transform, M06MineCampLead.EscortSchedule, _ =>
                {
                    attempts++;
                    view.ConfirmButton.onClick.Invoke();
                    if (attempts == 1)
                        throw new InvalidOperationException("Interrupted Makinom recon write");
                    successes++;
                });

                Assert.Throws<InvalidOperationException>(() =>
                    view.ConfirmButton.onClick.Invoke());
                Assert.That(view.ConfirmButton.interactable, Is.True);
                Assert.That(attempts, Is.EqualTo(1));

                view.ConfirmButton.onClick.Invoke();
                view.ConfirmButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(successes, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InvalidLeadOrNullArgumentsAreRejectedAndDisposalBlocksLateCallbacks()
        {
            var root = new GameObject("M06 recon view guards");
            M06MineCampReconView view = null;
            try
            {
                Assert.Throws<ArgumentNullException>(() =>
                    new M06MineCampReconView(null, M06MineCampLead.SupplyLedger, _ => { }));
                Assert.Throws<ArgumentNullException>(() =>
                    new M06MineCampReconView(root.transform, M06MineCampLead.SupplyLedger, null));
                Assert.Throws<ArgumentOutOfRangeException>(() =>
                    new M06MineCampReconView(root.transform, (M06MineCampLead)99, _ => { }));

                int calls = 0;
                view = new M06MineCampReconView(root.transform, M06MineCampLead.SupplyLedger, _ => calls++);
                var button = view.ConfirmButton;
                view.Dispose();
                button.onClick.Invoke();
                Assert.That(calls, Is.Zero);
                Assert.DoesNotThrow(() => view.Refresh());
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(1f));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ReconLeadsNameWhoSpeaksAndOpenOnTheLeadTitleInEnglish() =>
            ReconLeadsNameWhoSpeaksAndOpenOnTheLeadTitle("en", "Old man", "Skinny boy", "Old guard", "RED SALT MINE CAMP");
        [Test]
        public void ReconLeadsNameWhoSpeaksAndOpenOnTheLeadTitleInChinese() =>
            ReconLeadsNameWhoSpeaksAndOpenOnTheLeadTitle("zh", "煎鱼的老头", "一个瘦小的少年", "押运处的老兵", "赤盐矿营侦察");

        private void ReconLeadsNameWhoSpeaksAndOpenOnTheLeadTitle(string language,
            string fishFryer, string boy, string guard, string camp)
        {
            var root = new GameObject("M06 recon nameplate " + language);
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampReconView patrol = null;
            M06MineCampReconView ledger = null;
            try
            {
                RpgUiLocalization.SetLanguage(language == "zh"
                    ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                patrol = new M06MineCampReconView(root.transform, M06MineCampLead.GuardPatrol, _ => { });
                Assert.That(patrol.Pager.SpeakerPages, Is.True);
                Assert.That(patrol.Heading.text, Does.Contain(camp), "A lead opens on what you see.");
                M04QiQueCupTests.TurnToSpeaker(patrol.Pager, fishFryer);
                Assert.That(patrol.Heading.text, Is.EqualTo(fishFryer));

                ledger = new M06MineCampReconView(root.transform, M06MineCampLead.SupplyLedger, _ => { });
                Assert.That(ledger.Heading.text, Does.Contain(camp));
                M04QiQueCupTests.TurnToSpeaker(ledger.Pager, boy);
                Assert.That(ledger.Heading.text, Is.EqualTo(boy));
                M04QiQueCupTests.TurnToSpeaker(ledger.Pager, guard);
                Assert.That(ledger.Heading.text, Is.EqualTo(guard));
            }
            finally
            {
                patrol?.Dispose();
                ledger?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedReconConfirmButtonStaysVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("M06 recon choice persistence");
            string previousLanguage = RpgUiLocalization.Language;
            M06MineCampReconView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new M06MineCampReconView(root.transform, M06MineCampLead.GuardPatrol, _ => { });
                Assert.That(view.Pager, Is.Not.Null);

                view.Pager.FinishAll();
                AssertControlVisible(view.ConfirmButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ConfirmButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ConfirmButton);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedReconConfirmViaContinuePersistsAcrossPortraitSwitch()
        {
            var root = new GameObject("M06 recon continue portrait persistence");
            string previousLanguage = RpgUiLocalization.Language;
            float previousTyping = RpgDialoguePager.CharactersPerSecond;
            M06MineCampReconView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                RpgDialoguePager.CharactersPerSecond = 40f;
                int callbacks = 0;
                M06MineCampLead recorded = default;
                view = new M06MineCampReconView(root.transform, M06MineCampLead.GuardPatrol, lead =>
                {
                    callbacks++;
                    recorded = lead;
                });
                Assert.That(view.Pager, Is.Not.Null);

                view.LayoutForViewportAspect(16f / 9f);
                int guard = 0;
                while (view.Pager.IsReading && guard++ < 64)
                    view.Pager.Continue();
                Assert.That(view.Pager.IsReading, Is.False);
                view.Pager.RevealPage();
                AssertControlVisible(view.ConfirmButton);

                // Switching from landscape to narrow portrait reflows into more pages;
                // the unlocked confirm button must stay visible and interactive.
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ConfirmButton);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ConfirmButton);

                view.LayoutForViewportAspect(320f / 568f);
                Assert.That(view.Pager.IsReading, Is.False);
                AssertControlVisible(view.ConfirmButton);
                Assert.That(callbacks, Is.Zero, "Reflow and switching language cannot record the recon lead.");
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    ClickLowerConfirmEdge(root, view.ConfirmButton);
                else
                    view.ConfirmButton.onClick.Invoke();
                Assert.That(callbacks, Is.EqualTo(1));
                Assert.That(recorded, Is.EqualTo(M06MineCampLead.GuardPatrol));
                view.ConfirmButton.onClick.Invoke();
                Assert.That(callbacks, Is.EqualTo(1), "A second activation cannot record a second lead.");
            }
            finally
            {
                view?.Dispose();
                RpgDialoguePager.CharactersPerSecond = previousTyping;
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void ClickLowerConfirmEdge(GameObject root, Button button)
        {
            const int width = 320, height = 568;
            var canvas = button.GetComponentInParent<Canvas>();
            RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m06-recon-short-before-confirm-zh", width, height);
            var probe = new GameObject("M06 confirm pointer", typeof(Camera));
            var camera = probe.GetComponent<Camera>();
            var target = RenderTexture.GetTemporary(width, height, 0);
            var scaler = canvas.GetComponent<CanvasScaler>();
            var old = (canvas.renderMode, canvas.worldCamera, canvas.planeDistance, canvas.scaleFactor, scaler.enabled);
            var click = new PointerEventData(EventSystem.current ?? root.AddComponent<EventSystem>())
                { button = PointerEventData.InputButton.Left };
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
                Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                // 72 authored units at 1/3 scale are 24 px. Camera projection
                // returned 23.9999847 for that exact boundary in native CI.
                const float projectionRoundoffPixels = 0.001f;
                Assert.That(max.y - min.y + projectionRoundoffPixels,
                    Is.GreaterThanOrEqualTo(24f), "The short-portrait button must be at least 24 rendered pixels tall.");
                Assert.That(min.x >= 0f && max.x <= width && min.y >= 0f && max.y <= height, Is.True);
                var hits = new List<RaycastResult>();
                var raycaster = canvas.GetComponent<GraphicRaycaster>();
                GameObject ClickTargetAt(Vector2 point)
                {
                    click.position = point;
                    hits.Clear();
                    raycaster.Raycast(click, hits);
                    return hits.Count == 0 ? null :
                        ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                }
                float centerX = (min.x + max.x) * 0.5f;
                Assert.That(ClickTargetAt(new Vector2(centerX, min.y - 1f)), Is.Not.SameAs(button.gameObject),
                    "The area just below the button must not record the lead.");
                Assert.That(ClickTargetAt(new Vector2(min.x + 2f, min.y + 1f)), Is.SameAs(button.gameObject));
                var lowerRightTarget = ClickTargetAt(new Vector2(max.x - 2f, min.y + 1f));
                Assert.That(lowerRightTarget, Is.SameAs(button.gameObject));
                Assert.That(ExecuteEvents.Execute(lowerRightTarget, click, ExecuteEvents.pointerClickHandler), Is.True);
            }
            finally
            {
                (canvas.renderMode, canvas.worldCamera, canvas.planeDistance, canvas.scaleFactor, scaler.enabled) = old;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(probe);
            }
        }

        private static void AssertControlVisible(Button button)
        {
            Assert.That(button.gameObject.activeSelf, Is.True);
            Assert.That(button.IsInteractable(), Is.True);
            var group = button.GetComponent<CanvasGroup>();
            if (group != null)
            {
                Assert.That(group.alpha, Is.EqualTo(1f));
                Assert.That(group.interactable, Is.True);
                Assert.That(group.blocksRaycasts, Is.True);
            }
        }
    }
}
