using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M09BerthTableViewTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values)
        {
            return key => values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void SeedVerifiedM07(Dictionary<string, int> values)
        {
            Action<string, int> write = (key, value) => values[key] = value;
            Func<string, int> read = Reader(values);

            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant,
                "Confirmed hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);

            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, 10, true, true), read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    M06RescuePlan.OfficialHandover,
                    true,
                    M06LetterDeliveryOutcome.NotCarried,
                    true),
                read, write), Is.True);
            Assert.That(M07ExtractionFacts.TryRecord(
                new M07ExtractionRecord(
                    M07ExecutedRoute.OfficialHandover,
                    M07PumpShutdownState.KeptRunning,
                    M07RouteCostFlags.HarborSupplyDebt,
                    boardedFirstBatchCount: 300,
                    lowerLevelEvacuatedCount: 0,
                    M07RusFate.Arrested,
                    M07LedgerState.Preserved,
                    M07LiangChoice.StayOnIsland,
                    M07YidaChoice.HandToInspector,
                    taoJiRescued: true),
                read, write), Is.True);
        }

        [Test]
        public void HanQiaoButtonIsDisabledWithoutEffectiveOfficialRegistration()
        {
            var root = new GameObject("M09 Han Qiao unavailable without stamped papers");
            M09BerthTableView view = null;
            try
            {
                var session = new M09BerthTableSession(officialRegistrationEffective: false);
                view = new M09BerthTableView(root.transform, session, _ => { });
                Assert.That(view.HanQiaoButton.gameObject.activeSelf, Is.True);
                Assert.That(view.HanQiaoButton.interactable, Is.False);
                view.HanQiaoButton.onClick.Invoke();
                Assert.That(session.AddedBerths, Is.Zero);
                Assert.That(session.NegotiatedExchanges, Is.EqualTo(M09BerthExchangeFlags.None));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ExchangeButtonsAreDarkAndReadableAndUnavailableOnesAreDimmed()
        {
            var root = new GameObject("M09 berth button contrast");
            M09BerthTableView view = null;
            try
            {
                // As the day quay opens it: Shen Li along, no stamped papers.
                var session = new M09BerthTableSession(
                    shenLiPresent: true, officialRegistrationEffective: false);
                view = new M09BerthTableView(root.transform, session, _ => { });
                // The live skinner restyles buttons in play mode; it must not
                // change the tint or the label ink.
                Color backing = new Color(0.06f, 0.09f, 0.11f, 1f);
                var buttons = new[]
                {
                    view.HanQiaoButton, view.ShipwrightButton, view.QiQueButton,
                    view.ReconcileButton, view.SettleButton,
                };
                foreach (var button in buttons)
                    RpgLiveUiArtSkinOverhaul.SkinButton(button);

                float availableInk = -1f;
                foreach (var button in buttons)
                {
                    Assert.That(button.gameObject.activeSelf, Is.True, button.name);
                    Color label = button.GetComponentInChildren<UnityEngine.UI.Text>().color;
                    // The bar shows the image colour multiplied by the renderer tint.
                    Color rendered = button.image.color * button.targetGraphic.canvasRenderer.GetColor();
                    Color fill = Over(rendered, backing);
                    Color ink = Over(label, fill);
                    Assert.That(RelativeLuminance(fill), Is.LessThan(0.05f),
                        button.name + " is a dark bar, not a light one.");
                    Assert.That((RelativeLuminance(ink) + 0.05f) / (RelativeLuminance(fill) + 0.05f),
                        Is.GreaterThanOrEqualTo(4.5f), button.name + " keeps its label legible.");
                    if (button.interactable)
                    {
                        Assert.That(button.targetGraphic.canvasRenderer.GetColor(),
                            Is.EqualTo(button.colors.normalColor * button.colors.colorMultiplier),
                            button.name + " rests on its normal tint.");
                        availableInk = RelativeLuminance(ink);
                    }
                }

                Assert.That(view.HanQiaoButton.interactable, Is.False);
                Assert.That(view.QiQueButton.interactable, Is.True);
                Color hanLabel = view.HanQiaoButton.GetComponentInChildren<UnityEngine.UI.Text>().color;
                Color hanFill = Over(view.HanQiaoButton.image.color * view.HanQiaoButton.targetGraphic.canvasRenderer.GetColor(), backing);
                Assert.That(availableInk - RelativeLuminance(Over(hanLabel, hanFill)), Is.GreaterThan(0.2f),
                    "Han Qiao without stamped papers reads as unavailable.");

                // A used exchange dims; the label stays legible.
                view.QiQueButton.onClick.Invoke();
                Assert.That(view.QiQueButton.interactable, Is.False);
                Color qiLabel = view.QiQueButton.GetComponentInChildren<UnityEngine.UI.Text>().color;
                Assert.That(qiLabel.a, Is.LessThan(1f));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Color Over(Color top, Color under)
        {
            Color result = Color.Lerp(under, top, top.a);
            result.a = 1f;
            return result;
        }

        private static float RelativeLuminance(Color color)
        {
            Color linear = color.linear;
            return linear.r * 0.2126f + linear.g * 0.7152f + linear.b * 0.0722f;
        }

        [Test]
        public void NegotiatingExchangesUpdatesShortfallDisclosesQiDebtAndSettlesOnce()
        {
            var root = new GameObject("M09 view negotiate");
            var values = new Dictionary<string, int>();
            SeedVerifiedM07(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string previousLanguage = RpgUiLocalization.Language;
            M09BerthTableView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M09BerthTableSession(
                    baseBerths: 18, pendingNames: 23,
                    shenLiPresent: true, qiDebtPreviouslyKnown: false,
                    officialRegistrationEffective: true);
                int saves = 0;
                view = new M09BerthTableView(root.transform, session, s =>
                {
                    saves++;
                    Assert.That(s.TrySettleBerthTable(read, write), Is.True);
                });

                Assert.That(view.Summary.text, Does.Contain("尚缺铺位：5"));
                view.QiQueButton.onClick.Invoke();
                Assert.That(view.Summary.text, Does.Contain("尚缺铺位：2"));
                Assert.That(view.Summary.text, Does.Contain("祁雀已摊开船贷"));
                Assert.That(view.QiQueButton.interactable, Is.False);

                view.ShipwrightButton.onClick.Invoke();
                Assert.That(view.Summary.text, Does.Contain("尚缺铺位：0"));
                view.ReconcileButton.onClick.Invoke();
                Assert.That(view.Summary.text, Does.Contain("已与沈砾谈妥各自打算"));

                view.SettleButton.onClick.Invoke();
                view.SettleButton.onClick.Invoke();
                Assert.That(saves, Is.EqualTo(1));
                Assert.That(session.IsSettled, Is.True);
                Assert.That(view.SettleButton.gameObject.activeSelf, Is.False);

                Assert.That(M09BerthTableFacts.TryRead(read, out M09BerthTableRecord? saved), Is.True);
                Assert.That(saved.Value.TotalBerths, Is.EqualTo(23));
                Assert.That(saved.Value.ShenReconciled, Is.True);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OlinAndShenLiOpeningExchangePrecedesTheBerthTableInBothLanguages()
        {
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(language);
                    bool zh = language == RpgUiLocalization.Chinese;
                    var root = new GameObject("M09 Olin opening exchange");
                    M09BerthTableView view = null;
                    int readCount = 0;
                    try
                    {
                        view = new M09BerthTableView(root.transform,
                            new M09BerthTableSession(shenLiPresent: true), _ => { },
                            showOpeningExchange: true,
                            onOpeningExchangeRead: () => readCount++);

                        Assert.That(view.OpeningExchangePending, Is.True);
                        Assert.That(view.OpeningContinueButton.gameObject.activeSelf, Is.True);
                        Assert.That(view.OpeningContinueButton.interactable, Is.True);
                        Assert.That(view.HanQiaoButton.gameObject.activeSelf, Is.False);
                        Assert.That(view.ShipwrightButton.gameObject.activeSelf, Is.False);
                        Assert.That(view.QiQueButton.gameObject.activeSelf, Is.False);
                        Assert.That(view.ReconcileButton.gameObject.activeSelf, Is.False);
                        Assert.That(view.SettleButton.gameObject.activeSelf, Is.False);
                        Assert.That(view.Summary.text, Does.Contain(zh
                            ? "欧林：你又替谁答应了什么？"
                            : "Olin: What have you promised on someone else's behalf this time?"));
                        Assert.That(view.Summary.text, Does.Contain(zh
                            ? "沈砾：……顺手接的。"
                            : "Shen Li: ...I just picked it up."));

                        Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
                        RpgFrameCapture.CaptureStoryCanvas(canvas,
                            "m09-berth-opening-exchange-" + (zh ? "zh" : "en"));
                        view.LayoutForViewportAspect(320f / 800f);
                        Canvas.ForceUpdateCanvases();
                        var openingLabel = view.OpeningContinueButton.GetComponentInChildren<UnityEngine.UI.Text>(true);
                        Assert.That(openingLabel, Is.Not.Null);
                        Assert.That(view.Summary.fontSize, Is.EqualTo(36));
                        Assert.That(openingLabel.fontSize, Is.EqualTo(36));
                        Assert.That(view.Summary.preferredHeight, Is.LessThanOrEqualTo(view.Summary.rectTransform.rect.height));
                        Assert.That(openingLabel.preferredWidth, Is.LessThanOrEqualTo(openingLabel.rectTransform.rect.width));
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                            "m09-berth-opening-exchange-320x800-" + (zh ? "zh" : "en"),
                            320, 800);
                        view.LayoutForViewportAspect(16f / 9f);
                        Assert.That(view.Summary.fontSize, Is.EqualTo(15), "Keep the landscape typography.");
                        Assert.That(openingLabel.fontSize, Is.EqualTo(15));
                        view.LayoutForViewportAspect(320f / 800f);

                        view.OpeningContinueButton.onClick.Invoke();
                        Assert.That(view.Summary.fontSize, Is.EqualTo(26),
                            "Continuing on the same phone restores the table's existing portrait body size.");
                        Assert.That(view.OpeningExchangePending, Is.False);
                        Assert.That(readCount, Is.EqualTo(1));
                        Assert.That(view.OpeningContinueButton.gameObject.activeSelf, Is.False);
                        Assert.That(view.HanQiaoButton.gameObject.activeSelf, Is.True);
                        Assert.That(view.Summary.text, Does.Contain(zh ? "等着上船的名字" : "Names waiting"));

                        view.OpeningContinueButton.onClick.Invoke();
                        Assert.That(readCount, Is.EqualTo(1));
                    }
                    finally
                    {
                        view?.Dispose();
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        [Test]
        public void OpeningExchangeIsSkippedWhenShenLiIsAbsent()
        {
            var root = new GameObject("M09 opening exchange without Shen Li");
            M09BerthTableView view = null;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                view = new M09BerthTableView(root.transform,
                    new M09BerthTableSession(shenLiPresent: false), _ => { },
                    showOpeningExchange: true);
                Assert.That(view.OpeningExchangePending, Is.False);
                Assert.That(view.OpeningContinueButton.gameObject.activeSelf, Is.False);
                Assert.That(view.Summary.text, Does.Contain("Shen Li isn't with you"));
                Assert.That(view.Summary.text, Does.Not.Contain("Olin:"));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void BerthConsequencesAndBothConversationsStayVisibleInEitherOrder()
        {
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (var language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(language);
                    bool zh = language == RpgUiLocalization.Chinese;
                    foreach (bool reconcileFirst in new[] { false, true })
                    {
                        var root = new GameObject("M09 combined berth disclosures");
                        M09BerthTableView view = null;
                        try
                        {
                            var session = new M09BerthTableSession();
                            view = new M09BerthTableView(root.transform, session, _ => { });
                            if (reconcileFirst) view.ReconcileButton.onClick.Invoke();
                            view.QiQueButton.onClick.Invoke();
                            if (!reconcileFirst) view.ReconcileButton.onClick.Invoke();
                            Assert.That(session.CurrentShortfall, Is.EqualTo(2));
                            Assert.That(view.Summary.text, Does.Contain(zh ? "排不上的名字不划掉" : "names that don't fit stay on the list"));
                            Assert.That(view.Summary.text, Does.Contain(zh ? "晚还一期" : "means paying late"));
                            Assert.That(view.Summary.text, Does.Contain(zh ? "再亲口问蕊亚走不走" : "I'll ask Ruiya myself"));
                            Canvas.ForceUpdateCanvases();
                            var heading = new Vector3[4];
                            var summary = new Vector3[4];
                            var action = new Vector3[4];
                            view.Heading.rectTransform.GetWorldCorners(heading);
                            view.Summary.rectTransform.GetWorldCorners(summary);
                            Assert.That(heading[0].y, Is.GreaterThan(summary[1].y));
                            foreach (var button in new[] { view.HanQiaoButton, view.ShipwrightButton,
                                view.QiQueButton, view.ReconcileButton, view.SettleButton })
                            {
                                ((RectTransform)button.transform).GetWorldCorners(action);
                                Assert.That(summary[0].y, Is.GreaterThan(action[1].y));
                            }
                            if (reconcileFirst)
                                RpgFrameCapture.CaptureStoryCanvas(view.Panel.GetComponentInParent<Canvas>(),
                                    "m09-berth-combined-disclosures" + (zh ? "-zh" : "-en"));
                            view.ShipwrightButton.onClick.Invoke();
                            Assert.That(session.CurrentShortfall, Is.Zero);
                            Assert.That(view.Summary.text, Does.Contain(zh ? "没有一个名字被挤出去" : "no name is squeezed out"));
                            Assert.That(view.Summary.text, Does.Contain(zh ? "晚还一期" : "means paying late"));
                        }
                        finally
                        {
                            view?.Dispose();
                            UnityEngine.Object.DestroyImmediate(root);
                        }
                    }
                }
            }
            finally { RpgUiLocalization.SetLanguage(previousLanguage); }
        }

        [Test]
        public void LockedBerthTableCannotNegotiateReconcileOrSettleUntilUnlocked()
        {
            var root = new GameObject("M09 berth table input lock");
            var values = new Dictionary<string, int>();
            SeedVerifiedM07(values);
            values[M02OfficialDockFacts.LivingRegistrationStampedKey] = 1;
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M09BerthTableView view = null;
            try
            {
                var session = new M09BerthTableSession(
                    baseBerths: 18, pendingNames: 23,
                    shenLiPresent: true, qiDebtPreviouslyKnown: false,
                    officialRegistrationEffective: true);
                int saves = 0;
                view = new M09BerthTableView(root.transform, session, s =>
                {
                    saves++;
                    Assert.That(s.TrySettleBerthTable(read, write), Is.True);
                });
                var group = view.Panel.gameObject.AddComponent<CanvasGroup>();
                group.interactable = false;
                Assert.That(view.HanQiaoButton.IsInteractable(), Is.False);
                view.HanQiaoButton.onClick.Invoke();
                view.ShipwrightButton.onClick.Invoke();
                view.QiQueButton.onClick.Invoke();
                view.ReconcileButton.onClick.Invoke();
                view.SettleButton.onClick.Invoke();
                Assert.That(session.AddedBerths, Is.Zero);
                Assert.That(session.QiDebtDisclosedHere, Is.False);
                Assert.That(session.ShenReconciled, Is.False);
                Assert.That(saves, Is.Zero);
                Assert.That(session.IsSettled, Is.False);

                group.interactable = true;
                view.Panel.gameObject.SetActive(false);
                view.HanQiaoButton.onClick.Invoke();
                view.ShipwrightButton.onClick.Invoke();
                view.QiQueButton.onClick.Invoke();
                view.ReconcileButton.onClick.Invoke();
                view.SettleButton.onClick.Invoke();
                Assert.That(session.AddedBerths, Is.Zero);
                Assert.That(session.ShenReconciled, Is.False);
                Assert.That(saves, Is.Zero);
                view.Panel.gameObject.SetActive(true);

                view.HanQiaoButton.onClick.Invoke();
                view.ShipwrightButton.onClick.Invoke();
                view.QiQueButton.onClick.Invoke();
                view.QiQueButton.onClick.Invoke();
                view.ReconcileButton.onClick.Invoke();
                Assert.That(session.TotalBerths, Is.EqualTo(26));
                Assert.That(session.QiDebtDisclosedHere, Is.True);
                Assert.That(session.ShenReconciled, Is.True);
                view.SettleButton.onClick.Invoke();
                view.SettleButton.onClick.Invoke();
                Assert.That(saves, Is.EqualTo(1));
                Assert.That(session.IsSettled, Is.True);
                Assert.That(M09BerthTableFacts.TryRead(read, out M09BerthTableRecord? saved), Is.True);
                Assert.That(saved.Value.TotalBerths, Is.EqualTo(26));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AbsentShenLiHidesShipwrightAndReconcileButtonsAndKeepsUnassignedPending()
        {
            var root = new GameObject("M09 view absent shen");
            var values = new Dictionary<string, int>();
            SeedVerifiedM07(values);
            values[M02OfficialDockFacts.LivingRegistrationStampedKey] = 1;
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string previousLanguage = RpgUiLocalization.Language;
            M09BerthTableView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M09BerthTableSession(
                    baseBerths: 18, pendingNames: 23,
                    shenLiPresent: false, qiDebtPreviouslyKnown: true,
                    officialRegistrationEffective: true);
                view = new M09BerthTableView(root.transform, session, s =>
                {
                    Assert.That(s.TrySettleBerthTable(read, write), Is.True);
                });

                Assert.That(view.ShipwrightButton.gameObject.activeSelf, Is.False);
                Assert.That(view.ReconcileButton.gameObject.activeSelf, Is.False);
                Assert.That(view.Summary.text, Does.Contain("沈砾未同行"));

                view.HanQiaoButton.onClick.Invoke();
                Assert.That(session.CurrentShortfall, Is.EqualTo(2));
                view.SettleButton.onClick.Invoke();
                Assert.That(M09BerthTableFacts.TryRead(read, out M09BerthTableRecord? saved), Is.True);
                Assert.That(saved.Value.RemainingUnassigned, Is.EqualTo(2));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AbsentShenLiCanClaimOnlyWorldVerifiedPaidShipwrightBerths()
        {
            var root = new GameObject("M09 paid shipyard alternate");
            var values = new Dictionary<string, int>();
            SeedVerifiedM07(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            bool feeVerified = false;
            string language = RpgUiLocalization.Language;
            M09BerthTableView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M09BerthTableSession(shenLiPresent: false);
                view = new M09BerthTableView(root.transform, session,
                    s => Assert.That(s.TrySettleBerthTable(read, write), Is.True),
                    shipwrightFeePaidInWorld: () => feeVerified);
                Assert.That(view.ShipwrightButton.gameObject.activeSelf, Is.False);
                view.ShipwrightButton.onClick.Invoke();
                Assert.That(session.AddedBerths, Is.Zero);

                feeVerified = true; // A separate scene verified actual payment.
                view.Refresh();
                Assert.That(view.ShipwrightButton.gameObject.activeSelf, Is.True);
                Assert.That(view.ShipwrightButton.interactable, Is.True);
                using (new ChoiceConsequencesSetting(false))
                {
                    Assert.That(view.ShipwrightButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                        Is.EqualTo("找修船匠加铺"));
                    RpgChoiceConsequences.Set(true);
                    Assert.That(view.ShipwrightButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                        Does.Contain("已付修船费"));
                }
                feeVerified = false; // The world proof was revoked before the click.
                view.ShipwrightButton.onClick.Invoke();
                Assert.That(session.AddedBerths, Is.Zero);

                feeVerified = true;
                view.ShipwrightButton.onClick.Invoke();
                Assert.That(session.TotalBerths, Is.EqualTo(20));
                Assert.That(session.ShipwrightFeePaid, Is.True);
                Assert.That(session.ShenLiTwoDayApprenticeLeave, Is.False);
                Assert.That(view.ReconcileButton.gameObject.activeSelf, Is.False);
                view.SettleButton.onClick.Invoke();
                Assert.That(M09BerthTableFacts.TryRead(
                    read, out M09BerthTableRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.ShipwrightFeePaid, Is.True);
                Assert.That(saved.Value.ShenReconciled, Is.False);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InterruptedSettleSaveRetainsSettleButtonForCleanRetry()
        {
            var root = new GameObject("M09 view retry");
            var values = new Dictionary<string, int>();
            SeedVerifiedM07(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M09BerthTableView view = null;
            try
            {
                var session = new M09BerthTableSession();
                int attempts = 0;
                view = new M09BerthTableView(root.transform, session, s =>
                {
                    attempts++;
                    if (attempts == 1)
                        throw new InvalidOperationException("Interrupted M09 settle write");
                    Assert.That(s.TrySettleBerthTable(read, write), Is.True);
                });

                Assert.Throws<InvalidOperationException>(() => view.SettleButton.onClick.Invoke());
                Assert.That(session.IsSettled, Is.False);
                Assert.That(view.SettleButton.interactable, Is.True);

                view.SettleButton.onClick.Invoke();
                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(session.IsSettled, Is.True);
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LocaleSwitchAspectScalingAndDisposalGuardsWorkCleanly()
        {
            var root = new GameObject("M09 view locale");
            string previousLanguage = RpgUiLocalization.Language;
            M09BerthTableView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var session = new M09BerthTableSession();
                view = new M09BerthTableView(root.transform, session, _ => { });
                Assert.That(view.Heading.text, Does.Contain("CABIN BERTH TABLE"));
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(view.Heading.text, Does.Contain("船舱床位表"));
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(aspect));

                var btn = view.HanQiaoButton;
                view.Dispose();
                btn.onClick.Invoke();
                Assert.That(session.AddedBerths, Is.Zero);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChoiceConsequencesToggleControlsExchangeParentheticals()
        {
            var root = new GameObject("M09 choice consequences toggle");
            string previousLanguage = RpgUiLocalization.Language;
            M09BerthTableView view = null;
            using (new ChoiceConsequencesSetting(false))
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M09BerthTableSession(shenLiPresent: true);
                view = new M09BerthTableView(root.transform, session, _ => { });

                var hanText = view.HanQiaoButton.GetComponentInChildren<UnityEngine.UI.Text>();
                var shipText = view.ShipwrightButton.GetComponentInChildren<UnityEngine.UI.Text>();
                var qiText = view.QiQueButton.GetComponentInChildren<UnityEngine.UI.Text>();

                Assert.That(hanText.text, Is.EqualTo("找韩峤批民用航次"));
                Assert.That(shipText.text, Is.EqualTo("找修船匠加铺"));
                Assert.That(qiText.text, Is.EqualTo("请祁雀让出载货航次"));

                RpgChoiceConsequences.Set(true);
                Assert.That(hanText.text, Is.EqualTo("找韩峤批民用航次（+3，需盖印户籍）"));
                Assert.That(shipText.text, Is.EqualTo("找修船匠加铺（+2，沈砾教徒弟两天）"));
                Assert.That(qiText.text, Is.EqualTo("请祁雀让出载货航次（+3，谈船工分成）"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(hanText.text, Is.EqualTo("Ask Han Qiao for a run (+3, stamped papers)"));
                Assert.That(shipText.text, Is.EqualTo("Shipwright's bunks (+2, Shen Li teaches 2 days)"));
                Assert.That(qiText.text, Is.EqualTo("Ask Qi Que for her cargo run (+3, crew's cut)"));

                RpgChoiceConsequences.Set(false);
                Assert.That(hanText.text, Is.EqualTo("Ask Han Qiao for a run"));
                Assert.That(shipText.text, Is.EqualTo("Shipwright's bunks"));
                Assert.That(qiText.text, Is.EqualTo("Ask Qi Que for her cargo run"));
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
        [Test]
        public void SecondWorldNoticeAppearsInBothLanguagesAndCanBeOmittedAfterFirstRead()
        {
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    bool zh = language == RpgUiLocalization.Chinese;
                    var root = new GameObject("M09 second world notice");
                    M09BerthTableView view = null;
                    try
                    {
                        view = new M09BerthTableView(root.transform,
                            new M09BerthTableSession(), _ => { },
                            showSecondWorldNotice: true);
                        string expected = zh
                            ? "跑船人带来消息：祁雀老友的货船在回澜关附近被军方“借用”了。"
                            : "A runner brought word that the army had “borrowed” a friend's cargo ship near Huilan Pass.";
                        Assert.That(view.Summary.text, Does.Contain(expected));
                        RpgFrameCapture.CaptureStoryCanvas(
                            view.Panel.GetComponentInParent<Canvas>(),
                            "m09-second-world-notice-" + (zh ? "zh" : "en"));
                        view.Dispose();
                        view = new M09BerthTableView(root.transform,
                            new M09BerthTableSession(), _ => { },
                            showSecondWorldNotice: false);
                        Assert.That(view.Summary.text, Does.Not.Contain(expected));
                    }
                    finally
                    {
                        view?.Dispose();
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

    }
}
