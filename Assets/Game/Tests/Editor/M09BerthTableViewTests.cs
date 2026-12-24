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

                        ReadOpening(view);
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
                            : "A runner brought word that the army had \"borrowed\" a friend's cargo ship near Huilan Pass.";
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

        private static readonly (M07RouteCostFlags Flag, string Key)[] RouteCostKeys =
        {
            (M07RouteCostFlags.HarborSupplyDebt, "m09.berth_table.route_costs.harbor_supply_debt"),
            (M07RouteCostFlags.FreightCapacityLoss, "m09.berth_table.route_costs.freight_capacity_loss"),
            (M07RouteCostFlags.PumpOverhaulShiftCost, "m09.berth_table.route_costs.pump_overhaul_shift"),
            (M07RouteCostFlags.PierRepairAndInjuryCost, "m09.berth_table.route_costs.pier_repair_injury"),
            (M07RouteCostFlags.FallbackTransferCost, "m09.berth_table.route_costs.fallback_transfer"),
        };

        private static string RouteCostHeadingPrefix(string language) =>
            RpgUiLocalization.Get("m09.berth_table.route_costs.heading", language)
                .Replace("{0}", string.Empty);

        [Test]
        public void RouteCostRowListsEachRecordedCostInFlagOrder()
        {
            Assert.That(M09BerthTableView.RouteCostRow(
                    M07RouteCostFlags.HarborSupplyDebt | M07RouteCostFlags.FallbackTransferCost, true),
                Is.EqualTo("赤盐那夜的账，从这一趟的货舱和口粮里扣：停港补给债（三天口粮）；转分批移交的另一笔（一天口粮）"));
            Assert.That(M09BerthTableView.RouteCostRow(
                    M07RouteCostFlags.PierRepairAndInjuryCost | M07RouteCostFlags.FallbackTransferCost, false),
                Is.EqualTo("Red Salt's bill, taken from this run's hold and rations: " +
                    "pier repairs, the wounded (1 berth); batched handover (1 day's food)"));

            int all = 0;
            foreach (var (flag, _) in RouteCostKeys) all |= (int)flag;
            foreach (bool zh in new[] { true, false })
            {
                string language = zh ? RpgUiLocalization.Chinese : RpgUiLocalization.English;
                string separator = zh ? "；" : "; ";
                for (int bits = 0; bits <= all; bits++)
                {
                    var costs = (M07RouteCostFlags)bits;
                    var expected = new List<string>();
                    foreach (var (flag, key) in RouteCostKeys)
                        if ((costs & flag) != 0)
                            expected.Add(RpgUiLocalization.Get(key, language));
                    string row = M09BerthTableView.RouteCostRow(costs, zh);
                    if (expected.Count == 0)
                    {
                        Assert.That(row, Is.Empty, "No recorded cost prints nothing, never 'none'.");
                        continue;
                    }
                    Assert.That(row, Is.EqualTo(string.Format(
                        RpgUiLocalization.Get("m09.berth_table.route_costs.heading", language),
                        string.Join(separator, expected))), costs.ToString());
                    Assert.That(row, Does.Not.Contain("\n"), "One ledger row.");
                    // Amounts appear only in each cost's own bracket (provisional
                    // berths and rations, SCENE_SCRIPT_M09 暂定细节).
                    string outsideAmounts = System.Text.RegularExpressions.Regex.Replace(
                        row, @"\([^)]*\)|（[^）]*）", string.Empty);
                    Assert.That(System.Text.RegularExpressions.Regex.IsMatch(outsideAmounts, "[0-9０-９]"), Is.False,
                        "The ledger invents no numbers outside each cost's amount.");
                }
                Assert.That(M09BerthTableView.RouteCostRow((M07RouteCostFlags)(1 << 5), zh), Is.Empty,
                    "Unknown bits are not a cost the table can name.");
            }
        }

        [Test]
        public void RouteCostRowIsHiddenWithoutCostsAndOnOpeningPage()
        {
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string prefix = RouteCostHeadingPrefix(language);
                    foreach (var costs in new[] { M07RouteCostFlags.None, (M07RouteCostFlags)(1 << 5) })
                    {
                        var root = new GameObject("M09 berth table without route costs");
                        M09BerthTableView view = null;
                        try
                        {
                            view = new M09BerthTableView(root.transform,
                                new M09BerthTableSession(m07RouteCosts: costs), _ => { });
                            Assert.That(view.Summary.text, Does.Not.Contain(prefix));
                            Assert.That(view.Summary.text, Does.Not.Contain("\n\n"),
                                "A missing row leaves no blank line.");
                        }
                        finally
                        {
                            view?.Dispose();
                            UnityEngine.Object.DestroyImmediate(root);
                        }
                    }

                    var openingRoot = new GameObject("M09 berth opening without ledger");
                    M09BerthTableView opening = null;
                    try
                    {
                        opening = new M09BerthTableView(openingRoot.transform,
                            new M09BerthTableSession(shenLiPresent: true,
                                m07RouteCosts: M07RouteCostFlags.FreightCapacityLoss),
                            _ => { }, showOpeningExchange: true);
                        Assert.That(opening.OpeningExchangePending, Is.True);
                        Assert.That(opening.Summary.text, Does.Not.Contain(prefix));
                        ReadOpening(opening);
                        Assert.That(opening.Summary.text, Does.Contain(prefix),
                            "The bill is on the table once the player reaches it.");
                    }
                    finally
                    {
                        opening?.Dispose();
                        UnityEngine.Object.DestroyImmediate(openingRoot);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        [Test]
        public void RouteCostRowSitsBeforeTableLineAndLeavesBerthsUnchanged()
        {
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    bool zh = language == RpgUiLocalization.Chinese;
                    const M07RouteCostFlags costs =
                        M07RouteCostFlags.PumpOverhaulShiftCost | M07RouteCostFlags.FallbackTransferCost;
                    var root = new GameObject("M09 berth table route cost placement");
                    M09BerthTableView plain = null;
                    M09BerthTableView ledger = null;
                    try
                    {
                        var plainSession = new M09BerthTableSession();
                        var ledgerSession = new M09BerthTableSession(m07RouteCosts: costs);
                        plain = new M09BerthTableView(root.transform, plainSession, _ => { });
                        ledger = new M09BerthTableView(root.transform, ledgerSession, _ => { },
                            showSecondWorldNotice: true);
                        string row = M09BerthTableView.RouteCostRow(costs, zh);
                        string[] lines = ledger.Summary.text.Split('\n');
                        Assert.That(lines[0], Is.EqualTo(plain.Summary.text.Split('\n')[0]),
                            "The berth summary and its notes are unchanged.");
                        Assert.That(lines[1], Is.EqualTo(row));
                        string tableLine = string.Format(
                            RpgUiLocalization.Get("m09.berth_table.table.short", language), 5);
                        string notice = RpgUiLocalization.Get("m09.berth_table.second_world_notice", language);
                        Assert.That(ledger.Summary.text.IndexOf(row, StringComparison.Ordinal),
                            Is.LessThan(ledger.Summary.text.IndexOf(notice, StringComparison.Ordinal)));
                        Assert.That(ledger.Summary.text.IndexOf(row, StringComparison.Ordinal),
                            Is.LessThan(ledger.Summary.text.IndexOf(tableLine, StringComparison.Ordinal)));

                        foreach (var session in new[] { plainSession, ledgerSession })
                        {
                            Assert.That(session.TotalBerths, Is.EqualTo(M09BerthTableFacts.DefaultBaseBerths));
                            Assert.That(session.PendingNames, Is.EqualTo(M09BerthTableFacts.DefaultPendingNames));
                            Assert.That(session.CurrentShortfall, Is.EqualTo(5));
                        }
                        ledger.QiQueButton.onClick.Invoke();
                        plain.QiQueButton.onClick.Invoke();
                        Assert.That(ledgerSession.TotalBerths, Is.EqualTo(plainSession.TotalBerths),
                            "The hold-and-rations bill never takes a berth.");
                        Assert.That(ledger.Summary.text.Split('\n')[1], Is.EqualTo(row),
                            "The bill stays on the table after a deal.");
                    }
                    finally
                    {
                        plain?.Dispose();
                        ledger?.Dispose();
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        /// <summary>Reads every opening page, the way a player presses Continue.</summary>
        internal static void ReadOpening(M09BerthTableView view)
        {
            for (int page = 0; page < M09BerthTableView.OpeningPageCount && view.OpeningExchangePending; page++)
                view.OpeningContinueButton.onClick.Invoke();
        }

        private static void AssertSummaryFits(M09BerthTableView view, string context)
        {
            Canvas.ForceUpdateCanvases();
            var summary = view.Summary;
            Rect bounds = summary.rectTransform.rect;
            var settings = summary.GetGenerationSettings(bounds.size);
            float needed = summary.cachedTextGeneratorForLayout.GetPreferredHeight(summary.text, settings) /
                summary.pixelsPerUnit;
            Assert.That(needed, Is.GreaterThan(0f).And.LessThanOrEqualTo(bounds.height + 1f),
                "The whole table body, ledger row included, fits: " + context);
            var body = summary.rectTransform;
            var heading = view.Heading.rectTransform;
            Assert.That(body.anchoredPosition.y + bounds.yMax,
                Is.LessThan(heading.anchoredPosition.y + heading.rect.yMin), context);
            foreach (var button in new[] { view.HanQiaoButton, view.ShipwrightButton,
                view.QiQueButton, view.ReconcileButton, view.SettleButton })
            {
                // Actions not on offer are hidden and take no room.
                if (!button.gameObject.activeSelf)
                    continue;
                var rect = (RectTransform)button.transform;
                Assert.That(body.anchoredPosition.y + bounds.yMin,
                    Is.GreaterThan(rect.anchoredPosition.y + rect.rect.yMax), context + " " + button.name);
            }
        }

        [Test]
        public void RouteCostRowFitsSummaryInLandscapeAndPortrait()
        {
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    bool zh = language == RpgUiLocalization.Chinese;
                    string suffix = zh ? "zh" : "en";
                    string prefix = RouteCostHeadingPrefix(language);
                    foreach (var costs in new[]
                    {
                        M07RouteCostFlags.HarborSupplyDebt | M07RouteCostFlags.FallbackTransferCost,
                        M07RouteCostFlags.PierRepairAndInjuryCost | M07RouteCostFlags.FallbackTransferCost,
                    })
                    {
                        var root = new GameObject("M09 berth table ledger fit");
                        M09BerthTableView view = null;
                        try
                        {
                            // Longest table without the first-visit notice: both
                            // conversations, a remaining shortfall, a fallback bill.
                            var session = new M09BerthTableSession(m07RouteCosts: costs);
                            view = new M09BerthTableView(root.transform, session, _ => { });
                            view.QiQueButton.onClick.Invoke();
                            view.ReconcileButton.onClick.Invoke();
                            Assert.That(session.CurrentShortfall, Is.GreaterThan(0));
                            Assert.That(view.Summary.text, Does.Contain(prefix));
                            Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
                            view.LayoutForViewportAspect(16f / 9f);
                            AssertSummaryFits(view, "16:9 full table " + costs + " " + suffix);
                            bool capture = costs == (M07RouteCostFlags.HarborSupplyDebt |
                                M07RouteCostFlags.FallbackTransferCost);
                            if (capture)
                                RpgFrameCapture.CaptureStoryCanvas(canvas, "m09-berth-route-costs-full-" + suffix);
                            view.LayoutForViewportAspect(320f / 800f);
                            AssertSummaryFits(view, "320x800 full table " + costs + " " + suffix);
                            if (capture)
                                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                    "m09-berth-route-costs-full-320x800-" + suffix, 320, 800);
                            // The tall portrait capture does not cover a short
                            // handset. Keep the same ledger and focusable actions.
                            view.LayoutForViewportAspect(320f / 568f);
                            AssertSummaryFits(view, "320x568 full table " + costs + " " + suffix);
                            AssertActionsClearAndPanelUnchanged(view, true, "320x568 full table " + costs + " " + suffix);
                            if (capture)
                                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                    "m09-berth-route-costs-full-320x568-" + suffix, 320, 568);
                        }
                        finally
                        {
                            view?.Dispose();
                            UnityEngine.Object.DestroyImmediate(root);
                        }
                    }

                    // First visit without Shen Li: the world notice shares the body.
                    var noticeRoot = new GameObject("M09 berth table ledger with notice");
                    M09BerthTableView noticeView = null;
                    try
                    {
                        noticeView = new M09BerthTableView(noticeRoot.transform,
                            new M09BerthTableSession(shenLiPresent: false,
                                m07RouteCosts: M07RouteCostFlags.PierRepairAndInjuryCost |
                                    M07RouteCostFlags.FallbackTransferCost),
                            _ => { }, showSecondWorldNotice: true);
                        Canvas canvas = noticeView.Panel.GetComponentInParent<Canvas>();
                        noticeView.LayoutForViewportAspect(16f / 9f);
                        AssertSummaryFits(noticeView, "16:9 notice " + suffix);
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "m09-berth-route-costs-notice-" + suffix);
                        noticeView.LayoutForViewportAspect(320f / 800f);
                        AssertSummaryFits(noticeView, "320x800 notice " + suffix);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                            "m09-berth-route-costs-notice-320x800-" + suffix, 320, 800);
                        // On first entry both the inherited cost and the
                        // no-Shen notice must remain readable above the actions.
                        noticeView.LayoutForViewportAspect(320f / 568f);
                        Assert.That(noticeView.Summary.text, Does.Contain(prefix));
                        Assert.That(noticeView.Summary.text, Does.Contain(RpgUiLocalization.Get(
                            "m09.berth_table.second_world_notice", language)),
                            "The short viewport must preserve the same first-visit notice.");
                        AssertSummaryFits(noticeView, "320x568 notice " + suffix);
                        AssertActionsClearAndPanelUnchanged(noticeView, true, "320x568 notice " + suffix);
                        Assert.That(noticeView.HanQiaoButton.interactable, Is.False,
                            "Viewing the notice cannot make an unstamped request available.");
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                            "m09-berth-route-costs-notice-320x568-" + suffix, 320, 568);
                    }
                    finally
                    {
                        noticeView?.Dispose();
                        UnityEngine.Object.DestroyImmediate(noticeRoot);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        private const M07RouteCostFlags EveryRouteCost =
            M07RouteCostFlags.HarborSupplyDebt | M07RouteCostFlags.FreightCapacityLoss |
            M07RouteCostFlags.PumpOverhaulShiftCost | M07RouteCostFlags.PierRepairAndInjuryCost |
            M07RouteCostFlags.FallbackTransferCost;

        private static void AssertActionsClearAndPanelUnchanged(M09BerthTableView view, bool portrait, string context)
        {
            Assert.That(view.Panel.sizeDelta,
                Is.EqualTo(portrait ? new Vector2(904f, 980f) : new Vector2(904f, 328f)),
                "The panel never grows over the quay: " + context);
            Rect panel = view.Panel.rect;
            var shown = new List<RectTransform>();
            foreach (var button in new[] { view.HanQiaoButton, view.ShipwrightButton,
                view.QiQueButton, view.ReconcileButton, view.SettleButton })
            {
                if (!button.gameObject.activeSelf)
                    continue;
                var rect = (RectTransform)button.transform;
                Rect r = new Rect(rect.anchoredPosition + rect.rect.position, rect.rect.size);
                Assert.That(r.xMin, Is.GreaterThanOrEqualTo(panel.xMin), context + " " + button.name);
                Assert.That(r.xMax, Is.LessThanOrEqualTo(panel.xMax), context + " " + button.name);
                Assert.That(r.yMin, Is.GreaterThanOrEqualTo(panel.yMin), context + " " + button.name);
                Assert.That(r.yMax, Is.LessThanOrEqualTo(panel.yMax), context + " " + button.name);
                foreach (var other in shown)
                {
                    Rect o = new Rect(other.anchoredPosition + other.rect.position, other.rect.size);
                    Assert.That(r.Overlaps(o), Is.False, context + " " + button.name + " vs " + other.name);
                }
                shown.Add(rect);
            }
        }

        [Test]
        public void ShortPortraitPointerChoosesTheCargoOfferAndCannotRepeatIt()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Native-size pointer raycasts require the graphics device used by story evidence.");
            var root = new GameObject("M09 short portrait native pointer");
            var cameraHost = new GameObject("M09 portrait raycast camera", typeof(Camera));
            var camera = cameraHost.GetComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            var target = RenderTexture.GetTemporary(320, 568, 24);
            GameObject eventOwner = null;
            M09BerthTableView view = null;
            try
            {
                var events = UnityEngine.EventSystems.EventSystem.current;
                if (events == null)
                {
                    eventOwner = new GameObject("M09 test events", typeof(UnityEngine.EventSystems.EventSystem));
                    events = eventOwner.GetComponent<UnityEngine.EventSystems.EventSystem>();
                }
                var session = new M09BerthTableSession(shenLiPresent: false,
                    officialRegistrationEffective: false, m07RouteCosts: EveryRouteCost);
                view = new M09BerthTableView(root.transform, session, _ => { }, showSecondWorldNotice: true);
                var canvas = view.Panel.GetComponentInParent<Canvas>();
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                view.LayoutForViewportAspect(320f / 568f);
                Canvas.ForceUpdateCanvases();
                camera.Render();
                Canvas.ForceUpdateCanvases();
                Assert.That(camera.pixelWidth, Is.EqualTo(320));
                Assert.That(camera.pixelHeight, Is.EqualTo(568));

                var initial = session.TotalBerths;
                ClickShortPortraitButton(canvas, camera, events, view.HanQiaoButton);
                Assert.That(session.TotalBerths, Is.EqualTo(initial),
                    "A pointer over the visible unstamped offer cannot trade.");
                Assert.That(session.NegotiatedExchanges, Is.EqualTo(M09BerthExchangeFlags.None));

                ClickShortPortraitButton(canvas, camera, events, view.QiQueButton);
                Assert.That(session.TotalBerths, Is.EqualTo(initial + 3));
                Assert.That(session.NegotiatedExchanges, Is.EqualTo(M09BerthExchangeFlags.QiQueCargoVoyage));
                Assert.That(view.QiQueButton.IsInteractable(), Is.False);

                // The burned offer is still rendered. Resolve the hit again
                // from its live post-trade bounds before retrying the click.
                ClickShortPortraitButton(canvas, camera, events, view.QiQueButton);
                Assert.That(session.TotalBerths, Is.EqualTo(initial + 3));
                Assert.That(session.NegotiatedExchanges, Is.EqualTo(M09BerthExchangeFlags.QiQueCargoVoyage));
                Assert.That(session.IsSettled, Is.False, "Adjacent Confirm was not hit.");
            }
            finally
            {
                view?.Dispose();
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(cameraHost);
                UnityEngine.Object.DestroyImmediate(root);
                if (eventOwner != null)
                    UnityEngine.Object.DestroyImmediate(eventOwner);
            }
        }

        [Test]
        public void ShortPortraitOpeningAcceptsAnEdgeTapWithoutSettlingTheBerthTable()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Native-size pointer raycasts require the graphics device used by story evidence.");

            string previousLanguage = RpgUiLocalization.Language;
            foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
            {
                var root = new GameObject("M09 short opening");
                var cameraHost = new GameObject("M09 portrait opening raycast camera", typeof(Camera));
                var camera = cameraHost.GetComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                var target = RenderTexture.GetTemporary(320, 568, 24);
                GameObject eventOwner = null;
                M09BerthTableView view = null;
                try
                {
                    RpgUiLocalization.SetLanguage(language);
                    var events = UnityEngine.EventSystems.EventSystem.current;
                    if (events == null)
                    {
                        eventOwner = new GameObject("M09 opening test events", typeof(UnityEngine.EventSystems.EventSystem));
                        events = eventOwner.GetComponent<UnityEngine.EventSystems.EventSystem>();
                    }
                    int readCount = 0;
                    var session = new M09BerthTableSession(shenLiPresent: true);
                    int initialBerths = session.TotalBerths;
                    view = new M09BerthTableView(root.transform, session, _ => { },
                        showSecondWorldNotice: true, showOpeningExchange: true, onOpeningExchangeRead: () => readCount++);
                    var canvas = view.Panel.GetComponentInParent<Canvas>();
                    camera.targetTexture = target;
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = 1f;
                    view.LayoutForViewportAspect(320f / 568f);
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    Canvas.ForceUpdateCanvases();

                    var button = (RectTransform)view.OpeningContinueButton.transform;
                    float canvasPixels = 320f / RpgUiTheme.LogicalCanvasSize(320f / 568f).x;
                    Assert.That(button.rect.height * canvasPixels, Is.GreaterThanOrEqualTo(44f));
                    Assert.That(button.anchoredPosition.y + 55f, Is.GreaterThan(-376f),
                        "The tap must be above the original 72-unit button.");
                    Assert.That(view.Summary.rectTransform.anchoredPosition.y + view.Summary.rectTransform.rect.yMin,
                        Is.GreaterThan(button.anchoredPosition.y + button.rect.yMax));
                    AssertSummaryFits(view, "M09 short opening " + language);
                    // This fixture uses a camera for the synthetic pointer; the
                    // live host opening tests capture its unchanged overlay canvas.
                    for (int page = 0; page < M09BerthTableView.OpeningPageCount && view.OpeningExchangePending; page++)
                        ClickShortPortraitButton(canvas, camera, events, view.OpeningContinueButton, 55f);
                    Assert.That(readCount, Is.EqualTo(1));
                    Assert.That(view.OpeningExchangePending, Is.False);
                    Assert.That(view.OpeningContinueButton.gameObject.activeSelf, Is.False);
                    Assert.That(session.IsSettled, Is.False);
                    Assert.That(session.TotalBerths, Is.EqualTo(initialBerths));
                    Assert.That(((RectTransform)view.SettleButton.transform).rect.height, Is.EqualTo(72f),
                        "The subsequent action column must not change.");
                }
                finally
                {
                    view?.Dispose();
                    RpgUiLocalization.SetLanguage(previousLanguage);
                    camera.targetTexture = null;
                    RenderTexture.ReleaseTemporary(target);
                    UnityEngine.Object.DestroyImmediate(cameraHost);
                    UnityEngine.Object.DestroyImmediate(root);
                    if (eventOwner != null)
                        UnityEngine.Object.DestroyImmediate(eventOwner);
                }
            }
        }

        private static void ClickShortPortraitButton(Canvas canvas, Camera camera,
            UnityEngine.EventSystems.EventSystem events, UnityEngine.UI.Button expected, float offsetY = 0f)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)expected.transform;
            var pointer = new UnityEngine.EventSystems.PointerEventData(events)
            {
                position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center + Vector2.up * offsetY)),
                button = UnityEngine.EventSystems.PointerEventData.InputButton.Left
            };
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>().Raycast(pointer, hits);
            Assert.That(hits, Is.Not.Empty, expected.name);
            Assert.That(UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<
                UnityEngine.EventSystems.IPointerClickHandler>(hits[0].gameObject),
                Is.SameAs(expected.gameObject), "The actual 320 x 568 hit must resolve to " + expected.name);
            UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer,
                UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
        }

        private static void AssertLongestBodyFits(M09BerthTableView view, string name, string suffix, bool capture)
        {
            Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
            view.LayoutForViewportAspect(16f / 9f);
            AssertSummaryFits(view, "16:9 " + name + " " + suffix);
            AssertActionsClearAndPanelUnchanged(view, false, "16:9 " + name + " " + suffix);
            if (capture)
                RpgFrameCapture.CaptureStoryCanvas(canvas, "m09-berth-longest-" + name + "-" + suffix);
            view.LayoutForViewportAspect(320f / 800f);
            AssertSummaryFits(view, "320x800 " + name + " " + suffix);
            AssertActionsClearAndPanelUnchanged(view, true, "320x800 " + name + " " + suffix);
            if (capture)
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                    "m09-berth-longest-" + name + "-320x800-" + suffix, 320, 800);
            Assert.That(view.Summary.fontSize, Is.EqualTo(26), "No shrinking below the portrait body size.");
            Assert.That(view.Summary.resizeTextForBestFit, Is.False);

            view.LayoutForViewportAspect(320f / 568f);
            AssertSummaryFits(view, "320x568 " + name + " " + suffix);
            AssertActionsClearAndPanelUnchanged(view, true, "320x568 " + name + " " + suffix);
            if (capture)
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                    "m09-berth-longest-" + name + "-320x568-" + suffix, 320, 568);
            Assert.That(view.Summary.fontSize, Is.EqualTo(26), "No shrinking on a short phone.");

            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.Summary.fontSize, Is.EqualTo(15), "No shrinking below the landscape body size.");
        }

        [Test]
        public void LongestTableBodyFitsEveryLayoutInBothLanguages()
        {
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string suffix = language == RpgUiLocalization.Chinese ? "zh" : "en";
                    string notice = RpgUiLocalization.Get("m09.berth_table.second_world_notice", language);
                    string debt = RpgUiLocalization.Get("m09.berth_table.debt_moment", language);
                    string costRow = M09BerthTableView.RouteCostRow(EveryRouteCost,
                        language == RpgUiLocalization.Chinese);
                    string tableLine = RpgUiLocalization.Get("m09.berth_table.table.short", language)
                        .Split('{')[0];

                    // First visit without Shen Li, after Qi Que's cargo deal, with
                    // every M07 bill: the runner's news shares the body. A
                    // paid shipwright deal adds a fourth action on offer.
                    foreach (bool feePaid in new[] { false, true })
                    {
                        var root = new GameObject("M09 berth longest table without Shen Li");
                        M09BerthTableView view = null;
                        try
                        {
                            var session = new M09BerthTableSession(shenLiPresent: false,
                                officialRegistrationEffective: true, m07RouteCosts: EveryRouteCost);
                            view = new M09BerthTableView(root.transform, session, _ => { },
                                shipwrightFeePaidInWorld: () => feePaid, showSecondWorldNotice: true);
                            // Reach the offer through the visible UI control and inspect the
                            // native short-phone screen before and after the one-time deal.
                            view.LayoutForViewportAspect(320f / 568f);
                            AssertSummaryFits(view, "320x568 before the cargo deal " + suffix);
                            AssertActionsClearAndPanelUnchanged(view, true, "320x568 before the cargo deal " + suffix);
                            if (!feePaid)
                            {
                                Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
                                RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                                    "m09-berth-longest-before-320x568-" + suffix, 320, 568);
                            }
                            Assert.That(view.QiQueButton.IsActive() && view.QiQueButton.IsInteractable(), Is.True);
                            var submit = new UnityEngine.EventSystems.BaseEventData(
                                UnityEngine.EventSystems.EventSystem.current);
                            int startingBerths = session.TotalBerths;
                            view.QiQueButton.OnSubmit(submit);
                            Assert.That(session.QiDebtDisclosedHere, Is.True);
                            Assert.That(session.NegotiatedExchanges,
                                Is.EqualTo(M09BerthExchangeFlags.QiQueCargoVoyage));
                            int acceptedBerths = session.TotalBerths;
                            Assert.That(acceptedBerths, Is.EqualTo(startingBerths + 3),
                                "The first submit really accepts the offer.");
                            Assert.That(view.QiQueButton.IsActive() && view.QiQueButton.IsInteractable(), Is.False);
                            view.QiQueButton.OnSubmit(submit);
                            Assert.That(session.TotalBerths, Is.EqualTo(acceptedBerths),
                                "A second submit cannot add the cargo bunks again.");
                            Assert.That(session.CurrentShortfall, Is.GreaterThan(0));
                            Assert.That(view.ShipwrightButton.gameObject.activeSelf, Is.EqualTo(feePaid));
                            Assert.That(view.ReconcileButton.gameObject.activeSelf, Is.False);
                            Assert.That(view.Summary.text, Does.Contain(notice).And.Contain(debt)
                                .And.Contain(costRow).And.Contain(tableLine));
                            AssertLongestBodyFits(view, feePaid ? "shen-absent-paid" : "shen-absent",
                                suffix, capture: !feePaid);
                        }
                        finally
                        {
                            view?.Dispose();
                            UnityEngine.Object.DestroyImmediate(root);
                        }
                    }

                    // First visit with Shen Li: the news was on the opening page;
                    // after Continue both conversations and every bill share the
                    // body under all five actions.
                    var presentRoot = new GameObject("M09 berth longest table with Shen Li");
                    M09BerthTableView presentView = null;
                    try
                    {
                        var session = new M09BerthTableSession(shenLiPresent: true,
                            officialRegistrationEffective: true, m07RouteCosts: EveryRouteCost);
                        presentView = new M09BerthTableView(presentRoot.transform, session, _ => { },
                            showSecondWorldNotice: true, showOpeningExchange: true);
                        ReadOpening(presentView);
                        presentView.QiQueButton.onClick.Invoke();
                        presentView.ReconcileButton.onClick.Invoke();
                        Assert.That(session.QiDebtDisclosedHere && session.ShenReconciled, Is.True);
                        Assert.That(presentView.Summary.text, Does.Contain(debt).And.Contain(costRow)
                            .And.Contain(RpgUiLocalization.Get("m09.berth_table.shen_moment", language)));
                        AssertLongestBodyFits(presentView, "shen-present", suffix, capture: false);
                    }
                    finally
                    {
                        presentView?.Dispose();
                        UnityEngine.Object.DestroyImmediate(presentRoot);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        [Test]
        public void SecondWorldNoticeIsNotRepeatedAfterTheOpeningPage()
        {
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(language);
                    string notice = RpgUiLocalization.Get("m09.berth_table.second_world_notice", language);
                    var root = new GameObject("M09 berth notice read once");
                    M09BerthTableView view = null;
                    try
                    {
                        view = new M09BerthTableView(root.transform,
                            new M09BerthTableSession(shenLiPresent: true), _ => { },
                            showSecondWorldNotice: true, showOpeningExchange: true);
                        Assert.That(view.OpeningExchangePending, Is.True);
                        Assert.That(view.Summary.text, Does.Contain(notice));
                        ReadOpening(view);
                        Assert.That(view.Summary.text, Does.Not.Contain(notice),
                            "Read once on the opening page, not again in the table.");
                        RpgUiLocalization.SetLanguage(language == RpgUiLocalization.Chinese
                            ? RpgUiLocalization.English : RpgUiLocalization.Chinese);
                        Assert.That(view.Summary.text, Does.Not.Contain(RpgUiLocalization.Get(
                            "m09.berth_table.second_world_notice", RpgUiLocalization.Language)));
                        view.Dispose();

                        // Without the opening page the table body carries it.
                        RpgUiLocalization.SetLanguage(language);
                        view = new M09BerthTableView(root.transform,
                            new M09BerthTableSession(shenLiPresent: false), _ => { },
                            showSecondWorldNotice: true, showOpeningExchange: true);
                        Assert.That(view.OpeningExchangePending, Is.False);
                        Assert.That(view.Summary.text, Does.Contain(notice));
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
