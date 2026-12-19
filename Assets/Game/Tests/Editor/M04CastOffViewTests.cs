using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M04CastOffViewTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> saved)
        {
            return key => saved.TryGetValue(key, out int value) ? value : 0;
        }

        private static void ConfirmReady(Dictionary<string, int> saved)
        {
            // The actual M04 departure follows a committed M03 route.
            saved[M03LuJunFacts.ConfessionKey] = (int)M03LuConfession.NotAsked + 1;
            saved[M03LuJunFacts.SecrecyKey] = (int)M03SecrecyAnswer.NotTriggered + 1;
            saved[M03LuJunFacts.VoyageKey] = (int)M03VoyageChoice.QiQueMerchant + 1;
            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant, "Verified hull", "A Yuan", 4,
                "Actual shallow tender", true, 15, 9, "Named landing receiver",
                false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest,
                (key, value) => saved[key] = value), Is.True);
        }

        [Test]
        public void PointerClickWhileFinalBriefingTypesRevealsItWithoutCastingOff()
        {
            var root = new GameObject("M04 cast off while briefing types");
            var saved = new Dictionary<string, int>();
            float oldRate = RpgDialoguePager.CharactersPerSecond;
            RpgTextSpeedLevel oldSpeed = RpgTextSpeed.Current;
            M04CastOffView view = null;
            try
            {
                ConfirmReady(saved);
                RpgDialoguePager.CharactersPerSecond = 0.01f;
                RpgTextSpeed.Set(RpgTextSpeedLevel.Normal);
                int handoffs = 0;
                var read = Reader(saved);
                view = new M04CastOffView(root.transform, read,
                    (key, value) => saved[key] = value, () => handoffs++);
                for (int press = 0; press < view.Pager.PageCount * 2 && view.Pager.HasMorePages; press++)
                    view.Pager.Continue();
                Assert.That(view.Pager.HasMorePages, Is.False);
                Assert.That(view.Pager.IsReading, Is.True);
                Assert.That(view.CastOffButton.IsInteractable(), Is.True);

                var pointer = new UnityEngine.EventSystems.PointerEventData(null)
                {
                    button = UnityEngine.EventSystems.PointerEventData.InputButton.Left
                };
                view.CastOffButton.OnPointerClick(pointer);
                Assert.That(view.Pager.IsReading, Is.False,
                    "The early click finishes the visible briefing.");
                Assert.That(read(M04DepartureFacts.SailedKey), Is.Zero);
                Assert.That(handoffs, Is.Zero);

                view.CastOffButton.OnPointerClick(pointer);
                Assert.That(read(M04DepartureFacts.SailedKey), Is.EqualTo(1));
                Assert.That(handoffs, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgDialoguePager.CharactersPerSecond = oldRate;
                RpgTextSpeed.Set(oldSpeed);
            }
        }

        [Test]
        public void CastOffSummaryShowsActualVerifiedRouteBeforeAndAfterDeparture()
        {
            var routes = new[]
            {
                (M03VoyageChoice.LuJunEscort, "陆钧护航", "Lu Jun escort"),
                (M03VoyageChoice.QiQueMerchant, "祁雀商路", "Qi Que merchant route"),
                (M03VoyageChoice.HanQiaoOfficial, "韩峤官船", "Han Qiao official ship"),
                (M03VoyageChoice.MixedWithOfficial, "官船混合航路", "Mixed convoy (official)"),
                (M03VoyageChoice.MixedWithCivilian, "民船混合航路", "Mixed convoy (civilian)")
            };
            foreach (var (route, chineseName, englishName) in routes)
            {
                var confirmed = new M04DepartureRecord(route, 4, 15, 9, false, false);
                string awaitingCastOff = M04CastOffCopy.Describe(confirmed, false, false);
                string sailed = M04CastOffCopy.Describe(confirmed, true, true);
                Assert.That(awaitingCastOff, Does.Contain(englishName));
                Assert.That(awaitingCastOff, Does.Contain("still at the dock"));
                Assert.That(sailed, Does.Contain(chineseName));
                Assert.That(sailed, Does.Contain("船已离岸"));
            }
            Assert.That(M04CastOffCopy.Describe(null, false, false),
                Does.Not.Contain("This voyage:"),
                "No route may be presented as verified without a confirmed manifest.");
        }

        [Test]
        public void StatusIconReflectsVerifiedManifestWithPointFilteredPixelArt()
        {
            var root = new GameObject("M04 cast off status icon");
            var saved = new Dictionary<string, int>();
            M04CastOffView view = null;
            try
            {
                RpgPixelArtManifest manifest = RpgPixelArtManifest.LoadDefault();
                Assert.That(manifest, Is.Not.Null);

                view = new M04CastOffView(root.transform,
                    Reader(saved), (key, value) => saved[key] = value, () => { });
                AssertStatusIcon(view.StatusIcon, manifest.FogSignalLanternOff);

                ConfirmReady(saved);
                view.Refresh();
                AssertStatusIcon(view.StatusIcon, manifest.FogSignalLanternOn);

                view.CastOffButton.onClick.Invoke();
                AssertStatusIcon(view.StatusIcon, manifest.FogSignalLanternOn);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AssertStatusIcon(Image icon, Sprite expected)
        {
            Assert.That(icon, Is.Not.Null);
            Assert.That(expected, Is.Not.Null);
            Assert.That(icon.sprite, Is.EqualTo(expected));
            Assert.That(icon.preserveAspect, Is.True);
            Assert.That(icon.raycastTarget, Is.False);
            Assert.That(icon.enabled, Is.True);
            Assert.That(icon.gameObject.activeSelf, Is.True);
            Assert.That(icon.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(icon.sprite.pixelsPerUnit, Is.EqualTo(RpgWorldMapScale.PixelsPerUnit));
        }

        [Test]
        public void ChosenRouteAndUnconfirmedPlanCannotLaunchAnyVessel()
        {
            var root = new GameObject("M04 unconfirmed cast off");
            var saved = new Dictionary<string, int>();
            M04CastOffView view = null;
            try
            {
                int nextScene = 0;
                view = new M04CastOffView(root.transform,
                    Reader(saved), (key, value) => saved[key] = value,
                    () => nextScene++);
                Assert.That(view.CastOffButton.interactable, Is.False);
                Assert.That(view.Details.text, Does.Contain("no verified"));
                view.CastOffButton.onClick.Invoke();
                Assert.That(nextScene, Is.Zero);
                Assert.That(saved.ContainsKey(M04DepartureFacts.SailedKey), Is.False);

                ConfirmReady(saved);
                view.Refresh();
                Assert.That(view.CastOffButton.interactable, Is.True);
                Assert.That(view.Details.text, Does.Contain("still at the dock"));
                Assert.That(saved[M04DepartureFacts.SailedKey], Is.Zero,
                    "Merely opening a cast-off view does not set sail.");
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChangingOrClearingTheM03RouteInvalidatesAStaleCastOffScreen()
        {
            var root = new GameObject("M04 stale route check");
            var saved = new Dictionary<string, int>();
            M04CastOffView view = null;
            try
            {
                ConfirmReady(saved);
                int transitions = 0;
                view = new M04CastOffView(root.transform, Reader(saved),
                    (key, value) => saved[key] = value, () => transitions++);
                Assert.That(view.CastOffButton.interactable, Is.True);

                // A changed M03 choice must invalidate the old M04 hull,
                // including direct onClick.Invoke that bypasses interactable.
                saved[M03LuJunFacts.VoyageKey] = (int)M03VoyageChoice.LuJunEscort + 1;
                view.Refresh();
                Assert.That(view.CastOffButton.interactable, Is.False);
                view.CastOffButton.onClick.Invoke();
                Assert.That(saved[M04DepartureFacts.SailedKey], Is.Zero);
                Assert.That(transitions, Is.Zero);

                // A new visit without a committed route cannot borrow
                // the previous departure confirmation.
                saved[M03LuJunFacts.VoyageKey] = 0;
                view.Refresh();
                Assert.That(view.CastOffButton.interactable, Is.False);
                view.CastOffButton.onClick.Invoke();
                Assert.That(saved[M04DepartureFacts.SailedKey], Is.Zero);
                Assert.That(transitions, Is.Zero);

                // An identical, complete route remains eligible.
                saved[M03LuJunFacts.VoyageKey] = (int)M03VoyageChoice.QiQueMerchant + 1;
                view.Refresh();
                Assert.That(view.CastOffButton.interactable, Is.True);
                view.CastOffButton.onClick.Invoke();
                Assert.That(saved[M04DepartureFacts.SailedKey], Is.EqualTo(1));
                Assert.That(transitions, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void UnconfirmedFogPayloadDisablesLiveCastOffWithoutMarkingTheShipSailed()
        {
            var root = new GameObject("M04 no cast-off into torn fog");
            var saved = new Dictionary<string, int>();
            M04CastOffView view = null;
            string[] keys =
            {
                FogListeningFacts.SucceededKey,
                FogListeningFacts.HullIntegrityKey,
                FogListeningFacts.AvoidedHazardsKey,
                FogListeningFacts.MatchedSignalsKey,
                FogListeningFacts.RemainingFocusKey
            };
            try
            {
                ConfirmReady(saved);
                int transitions = 0, sailWrites = 0;
                Action<string, int> write = (key, value) =>
                {
                    if (key == M04DepartureFacts.SailedKey && value == 1)
                        sailWrites++;
                    saved[key] = value;
                };
                Func<string, int> read = Reader(saved);
                view = new M04CastOffView(root.transform, read, write,
                    () => transitions++);
                Assert.That(view.CastOffButton.interactable, Is.True);
                foreach (string key in keys)
                {
                    Assert.That(FogListeningFacts.TryResetForNewLeg(write), Is.True);
                    saved[key] = 1;
                    view.Refresh();
                    Assert.That(view.CastOffButton.interactable, Is.False, key);
                    view.CastOffButton.onClick.Invoke(); // Bypasses Button.interactable.
                    Assert.That(read(M04DepartureFacts.SailedKey), Is.Zero);
                    Assert.That(saved[key], Is.EqualTo(1));
                    Assert.That(transitions, Is.Zero);
                    Assert.That(sailWrites, Is.Zero);
                }
                Assert.That(FogListeningFacts.TryResetForNewLeg(write), Is.True);
                saved[FogListeningFacts.CompletedKey] = 1;
                view.Refresh();
                Assert.That(view.CastOffButton.interactable, Is.False);
                view.CastOffButton.onClick.Invoke();
                Assert.That(sailWrites, Is.Zero);
                Assert.That(FogListeningFacts.TryResetForNewLeg(write), Is.True);
                view.Refresh();
                Assert.That(view.CastOffButton.interactable, Is.True);
                view.CastOffButton.onClick.Invoke();
                Assert.That(sailWrites, Is.EqualTo(1));
                Assert.That(transitions, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CastOffMarksSailedOnlyAfterButtonAndOnlyOnce()
        {
            var root = new GameObject("M04 real cast off");
            var saved = new Dictionary<string, int>();
            M04CastOffView view = null;
            try
            {
                ConfirmReady(saved);
                int castOffWrites = 0, nextScene = 0;
                view = new M04CastOffView(root.transform, Reader(saved),
                    (key, value) =>
                    {
                        if (key == M04DepartureFacts.SailedKey && value == 1)
                            castOffWrites++;
                        saved[key] = value;
                    }, () =>
                    {
                        nextScene++;
                        view.CastOffButton.onClick.Invoke();
                    });
                Assert.That(saved[M04DepartureFacts.SailedKey], Is.Zero);
                view.CastOffButton.onClick.Invoke();
                view.CastOffButton.onClick.Invoke();
                Assert.That(saved[M04DepartureFacts.SailedKey], Is.EqualTo(1));
                Assert.That(castOffWrites, Is.EqualTo(1));
                Assert.That(nextScene, Is.EqualTo(1));
                Assert.That(view.CastOffButton.gameObject.activeSelf, Is.False);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HostTransitionFailureAllowsRetryWithoutDoubleCastOff()
        {
            var root = new GameObject("M04 transition retry");
            var saved = new Dictionary<string, int>();
            M04CastOffView view = null;
            try
            {
                ConfirmReady(saved);
                int castOffWrites = 0, attempts = 0;
                view = new M04CastOffView(root.transform, Reader(saved),
                    (key, value) =>
                    {
                        saved[key] = value;
                        if (key == M04DepartureFacts.SailedKey && value == 1)
                            castOffWrites++;
                    }, () =>
                    {
                        attempts++;
                        view.CastOffButton.onClick.Invoke();
                        if (attempts == 1)
                            throw new InvalidOperationException("Fog scene unavailable");
                    });
                Assert.Throws<InvalidOperationException>(() =>
                    view.CastOffButton.onClick.Invoke());
                Assert.That(saved[M04DepartureFacts.SailedKey], Is.EqualTo(1));
                Assert.That(view.Details.text, Does.Contain("left the dock"));
                Assert.That(view.CastOffButton.interactable, Is.True);
                Assert.That(attempts, Is.EqualTo(1));
                view.CastOffButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(castOffWrites, Is.EqualTo(1));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void StaleManifestCorruptSailedBitAndInterruptedWriteCannotSail()
        {
            var root = new GameObject("M04 invalid sailing fact");
            var saved = new Dictionary<string, int>();
            M04CastOffView view = null;
            try
            {
                ConfirmReady(saved);
                int nextScene = 0;
                Func<string, int> read = Reader(saved);
                view = new M04CastOffView(root.transform, read,
                    (key, value) =>
                    {
                        if (key == M04DepartureFacts.SailedKey)
                            throw new InvalidOperationException("Save unavailable");
                        saved[key] = value;
                    }, () => nextScene++);
                Assert.Throws<InvalidOperationException>(() =>
                    view.CastOffButton.onClick.Invoke());
                Assert.That(nextScene, Is.Zero);
                Assert.That(saved[M04DepartureFacts.SailedKey], Is.Zero);
                Assert.That(view.CastOffButton.interactable, Is.True);

                saved[M04DepartureFacts.SailedKey] = 2;
                view.Refresh();
                Assert.That(view.CastOffButton.interactable, Is.False);
                view.CastOffButton.onClick.Invoke();
                Assert.That(nextScene, Is.Zero);

                saved[M04DepartureFacts.SailedKey] = 0;
                saved[M04DepartureFacts.ConfirmedKey] = 0;
                view.Refresh();
                Assert.That(view.CastOffButton.interactable, Is.False);
                view.CastOffButton.onClick.Invoke();
                Assert.That(nextScene, Is.Zero);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LanguageAndViewportChangesDoNotLaunchOrInventResources()
        {
            var root = new GameObject("M04 cast off locale");
            var saved = new Dictionary<string, int>();
            M04CastOffView view = null;
            string language = RpgUiLocalization.Language;
            try
            {
                ConfirmReady(saved);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new M04CastOffView(root.transform, Reader(saved),
                    (key, value) => saved[key] = value, () => { });
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Details.text, Does.Contain("可用铺位 15"));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));
                Assert.That(view.Panel.sizeDelta.y, Is.LessThan(210f));
                Assert.That(saved[M04DepartureFacts.SailedKey], Is.Zero);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DisposeRejectsInputAndConstructorRequiresActualSaveDelegates()
        {
            var root = new GameObject("M04 cast off dispose");
            M04CastOffView view = null;
            try
            {
                var saved = new Dictionary<string, int>();
                Func<string, int> read = Reader(saved);
                Action<string, int> write = (key, value) => saved[key] = value;
                Assert.Throws<ArgumentNullException>(() =>
                    new M04CastOffView(null, read, write, () => { }));
                Assert.Throws<ArgumentNullException>(() =>
                    new M04CastOffView(root.transform, null, write, () => { }));
                Assert.Throws<ArgumentNullException>(() =>
                    new M04CastOffView(root.transform, read, null, () => { }));
                Assert.Throws<ArgumentNullException>(() =>
                    new M04CastOffView(root.transform, read, write, null));
                ConfirmReady(saved);
                int callbacks = 0;
                view = new M04CastOffView(root.transform, read, write,
                    () => callbacks++);
                var button = view.CastOffButton;
                view.Dispose();
                button.onClick.Invoke();
                Assert.That(callbacks, Is.Zero);
                Assert.That(saved[M04DepartureFacts.SailedKey], Is.Zero);
                Assert.DoesNotThrow(() => view.Refresh());
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FinishedCastOffButtonStaysVisibleAcrossLanguageAndAspectChanges()
        {
            var root = new GameObject("M04 cast off finished persistence");
            var saved = new Dictionary<string, int>();
            M04CastOffView view = null;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                ConfirmReady(saved);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                bool failOnce = true;
                view = new M04CastOffView(root.transform, Reader(saved),
                    (key, value) => saved[key] = value, () =>
                    {
                        if (failOnce)
                        {
                            failOnce = false;
                            throw new InvalidOperationException("Interrupted scene handoff");
                        }
                    });
                view.LayoutForViewportAspect(16f / 9f);

                // Ready-to-cast-off state stays visible after reading finishes.
                view.Pager.FinishAll();
                AssertFinishedCastOffVisible(view);
                ExerciseLanguageAndAspectChanges(view);

                // Sailed retry state also stays visible after reading finishes.
                Assert.Throws<InvalidOperationException>(() => view.CastOffButton.onClick.Invoke());
                Assert.That(saved[M04DepartureFacts.SailedKey], Is.EqualTo(1));
                view.Pager.FinishAll();
                AssertFinishedCastOffVisible(view);
                ExerciseLanguageAndAspectChanges(view);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void ExerciseLanguageAndAspectChanges(M04CastOffView view)
        {
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            AssertFinishedCastOffVisible(view);

            view.LayoutForViewportAspect(320f / 800f);
            AssertFinishedCastOffVisible(view);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            AssertFinishedCastOffVisible(view);

            view.LayoutForViewportAspect(16f / 9f);
            AssertFinishedCastOffVisible(view);
        }

        private static void AssertFinishedCastOffVisible(M04CastOffView view)
        {
            Assert.That(view.Pager.IsReading, Is.False);
            Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.False);
            Assert.That(view.CastOffButton.gameObject.activeInHierarchy, Is.True);
            Assert.That(view.CastOffButton.interactable, Is.True);
            CanvasGroup group = view.CastOffButton.GetComponent<CanvasGroup>();
            if (group != null)
            {
                Assert.That(group.alpha, Is.EqualTo(1f));
                Assert.That(group.interactable, Is.True);
                Assert.That(group.blocksRaycasts, Is.True);
            }
        }
    }
}
