using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapBestiaryHudPanelTests
    {
        [Test]
        public void BestiaryFiltersFollowLocaleWithoutRebuildingDossiersOrStudyingThem()
        {
            var root = new GameObject("BestiaryLocaleControls");
            string oldLocale = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapBestiaryHudPanel(root.transform, boot);
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                Assert.That(panel.Show(), Is.True);
                var canvas = root.transform.Find("MapBestiaryHudPanel").GetComponent<Canvas>();
                var modal = canvas.transform.Find("BestiaryModalBox");
                var filter = modal.Find("ToggleUnstudiedFilterButton").GetComponent<Button>();
                filter.onClick.Invoke();
                Assert.That(panel.UnstudiedOnly, Is.True);
                var rows = modal.Find("DossierRows");
                Assert.That(panel.DisplayedDossierRowCount, Is.GreaterThan(0));
                Transform originalRow = rows.GetChild(rows.childCount - 1);
                int initialCount = panel.DisplayedDossierRowCount;
                int balance = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                int studied = panel.StudiedCount;
                string Label(string control) => modal.Find(control + "/Text").GetComponent<Text>().text;
                Assert.That(Label("ToggleUnstudiedFilterButton"), Is.EqualTo("显示：未研读"));
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-bestiary-filters-320x568-zh", 320, 568);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(Label("ToggleUnstudiedFilterButton"), Is.EqualTo("Show: unstudied"));
                Assert.That(Label("CycleDossierTierButton"), Is.EqualTo("Type: All"));
                Assert.That(Label("CloseBestiaryButton"), Is.EqualTo("Close codex"));
                void AssertUnclipped(string name)
                {
                    Canvas.ForceUpdateCanvases();
                    var caption = modal.Find(name + "/Text").GetComponent<Text>();
                    var generator = new TextGenerator();
                    var settings = caption.GetGenerationSettings(caption.rectTransform.rect.size);
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    Assert.That(generator.Populate(caption.text, settings), Is.True, name);
                    Assert.That(caption.cachedTextGenerator.characterCountVisible,
                        Is.EqualTo(generator.characterCountVisible), name + " must fit without truncation");
                }
                foreach (string name in new[] { "ToggleUnstudiedFilterButton", "CycleDossierTierButton", "CloseBestiaryButton" })
                    AssertUnclipped(name);
                Assert.That(modal.Find("EmptyDossierLabel").GetComponent<Text>().text,
                    Is.EqualTo(RpgUiLocalization.Get("map.bestiary.empty.no_match")));
                Assert.That(rows.GetChild(rows.childCount - 1), Is.SameAs(originalRow));
                Assert.That(originalRow.gameObject.activeInHierarchy, Is.True);
                Assert.That(panel.DisplayedDossierRowCount, Is.EqualTo(initialCount));
                Assert.That(panel.UnstudiedOnly, Is.True);
                Assert.That(panel.StudiedCount, Is.EqualTo(studied));
                Assert.That(boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, Is.EqualTo(balance));
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-bestiary-filters-320x568-en", 320, 568);

                var tier = modal.Find("CycleDossierTierButton").GetComponent<Button>();
                foreach (var expectedTier in new[] { RpgMapThreatTier.Skirmisher, RpgMapThreatTier.ElitePatrol, RpgMapThreatTier.HazardBoss })
                {
                    tier.onClick.Invoke();
                    Assert.That(panel.TierFilter, Is.EqualTo(expectedTier));
                    AssertUnclipped("CycleDossierTierButton");
                }
                tier.onClick.Invoke();
                Assert.That(panel.TierFilter, Is.Null);
                var first = boot.Driver.Facade.ThreatCodex.BuildMapDossiers(
                    boot.Driver.Facade.Session.Host.Layout)[0];
                Assert.That(panel.TrySetTierFilter(first.Profile.Tier), Is.True);
                Assert.That(panel.DisplayedDossierRowCount, Is.GreaterThan(0));
                Transform filteredRow = rows.GetChild(rows.childCount - 1);
                Assert.That(Label("CycleDossierTierButton"), Does.StartWith("Type: "));
                Assert.That(Label("CycleDossierTierButton"), Is.Not.EqualTo("Type: All"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(Label("CloseBestiaryButton"), Is.EqualTo("关闭图鉴"));
                Assert.That(Label("CycleDossierTierButton"), Does.StartWith("类型："));
                Assert.That(Label("CycleDossierTierButton"), Is.Not.EqualTo("类型：全部"));
                Assert.That(rows.GetChild(rows.childCount - 1), Is.SameAs(filteredRow));
                Assert.That(panel.TierFilter, Is.EqualTo(first.Profile.Tier));
                Assert.That(panel.StudiedCount, Is.EqualTo(studied));
                Assert.That(boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, Is.EqualTo(balance));
                modal.Find("CloseBestiaryButton").GetComponent<Button>().onClick.Invoke();
                Assert.That(panel.IsVisible, Is.False);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(oldLocale);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void BestiaryHeaderFollowsLocaleWithoutReplacingRowsOrChangingCounts()
        {
            var root = new GameObject("Bestiary header locale");
            string locale = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapBestiaryHudPanel(root.transform, boot);
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                Assert.IsTrue(panel.Show());
                var canvas = root.transform.Find("MapBestiaryHudPanel").GetComponent<Canvas>();
                var modal = canvas.transform.Find("BestiaryModalBox");
                var rows = modal.Find("DossierRows");
                var header = modal.Find("HeaderLabel").GetComponent<Text>();
                Assert.Greater(rows.childCount, 0);
                var row = rows.GetChild(rows.childCount - 1);
                int studied = panel.StudiedCount;
                int total = panel.TotalDossierCount;
                int reward = panel.RemainingStudySilver;
                int saltSilver = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                string map = boot.Driver.Facade.Session.Host.Layout.Spec.DisplayNameZh;
                string chinese = $"{map} · 危险区威胁图鉴（已收录 {studied}/{total}｜待研读盐银 +{reward}）";
                Assert.AreEqual(chinese, panel.HeaderText);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-bestiary-header-320x568-zh", 320, 568);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.AreEqual($"{map} · Danger Zone Threat Codex ({studied}/{total} recorded | study Salt-Silver left +{reward})", panel.HeaderText);
                Canvas.ForceUpdateCanvases();
                Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f);
                Assert.AreSame(row, rows.GetChild(rows.childCount - 1));
                Assert.AreEqual(studied, panel.StudiedCount);
                Assert.AreEqual(total, panel.TotalDossierCount);
                Assert.AreEqual(reward, panel.RemainingStudySilver);
                Assert.AreEqual(saltSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-bestiary-header-320x568-en", 320, 568);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.AreEqual(chinese, panel.HeaderText);
                Assert.AreSame(row, rows.GetChild(rows.childCount - 1));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(locale);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void BestiaryStudyButtonsFollowLocaleWithoutRebuildingRowsOrStudying()
        {
            var root = new GameObject("BestiaryStudyButtonLocale");
            string oldLocale = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell, overrideTileSlices: new Sprite[] { null });
                using var panel = new RpgMapBestiaryHudPanel(root.transform, boot);
                panel.ApplyLayoutForViewportAspect(320f / 568f);
                Assert.That(panel.Show(), Is.True);

                var facade = boot.Driver.Facade;
                var dossiers = facade.ThreatCodex.BuildMapDossiers(facade.Session.Host.Layout);
                Assert.That(dossiers.Count, Is.GreaterThanOrEqualTo(2));

                var canvas = root.transform.Find("MapBestiaryHudPanel").GetComponent<Canvas>();
                var rows = canvas.transform.Find("BestiaryModalBox/DossierRows");
                string studiedMarkerId = dossiers[0].MarkerId;
                string unstudiedMarkerId = dossiers[1].MarkerId;
                int unstudiedBonus = dossiers[1].Profile.CodexStudySilverBonus;

                rows.Find("DossierRow_" + studiedMarkerId + "/StudyButton").GetComponent<Button>().onClick.Invoke();
                Assert.That(panel.StudiedCount, Is.EqualTo(1));
                int balanceAfterStudy = facade.BountyAndSupply.SaltSilverBalance;

                Transform studiedRow = rows.Find("DossierRow_" + studiedMarkerId);
                Transform unstudiedRow = rows.Find("DossierRow_" + unstudiedMarkerId);
                Button studiedBtn = studiedRow.Find("StudyButton").GetComponent<Button>();
                Button unstudiedBtn = unstudiedRow.Find("StudyButton").GetComponent<Button>();
                Text studiedText = studiedRow.Find("StudyButton/Text").GetComponent<Text>();
                Text unstudiedText = unstudiedRow.Find("StudyButton/Text").GetComponent<Text>();

                Assert.That(studiedBtn.interactable, Is.False);
                Assert.That(unstudiedBtn.interactable, Is.True);
                Assert.That(studiedText.text, Is.EqualTo("已收录"));
                Assert.That(unstudiedText.text, Is.EqualTo("研读\n+" + unstudiedBonus + "盐银"));

                void AssertUnclipped(Text caption, string label)
                {
                    Canvas.ForceUpdateCanvases();
                    var generator = new TextGenerator();
                    var settings = caption.GetGenerationSettings(caption.rectTransform.rect.size);
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    Assert.That(generator.Populate(caption.text, settings), Is.True, label);
                    Assert.That(caption.cachedTextGenerator.characterCountVisible,
                        Is.EqualTo(generator.characterCountVisible), label + " must fit without truncation");
                }

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(rows.Find("DossierRow_" + studiedMarkerId), Is.SameAs(studiedRow));
                Assert.That(rows.Find("DossierRow_" + unstudiedMarkerId), Is.SameAs(unstudiedRow));
                Assert.That(studiedBtn.interactable, Is.False);
                Assert.That(unstudiedBtn.interactable, Is.True);
                Assert.That(studiedText.text, Is.EqualTo("Recorded"));
                Assert.That(unstudiedText.text, Is.EqualTo("Study\n+" + unstudiedBonus + " Salt-Silver"));
                AssertUnclipped(studiedText, "PortraitStudiedEn");
                AssertUnclipped(unstudiedText, "PortraitUnstudiedEn");
                Assert.That(panel.StudiedCount, Is.EqualTo(1));
                Assert.That(facade.BountyAndSupply.SaltSilverBalance, Is.EqualTo(balanceAfterStudy));

                panel.ApplyLayoutForViewportAspect(16f / 9f);
                Transform legacyStudiedRow = rows.Find("DossierRow_" + studiedMarkerId);
                Transform legacyUnstudiedRow = rows.Find("DossierRow_" + unstudiedMarkerId);
                Text legacyStudiedText = legacyStudiedRow.Find("StudyButton/Text").GetComponent<Text>();
                Text legacyUnstudiedText = legacyUnstudiedRow.Find("StudyButton/Text").GetComponent<Text>();
                Assert.That(legacyStudiedText.text, Is.EqualTo("Recorded"));
                Assert.That(legacyUnstudiedText.text, Is.EqualTo("Study (+" + unstudiedBonus + " Salt-Silver)"));
                AssertUnclipped(legacyStudiedText, "LegacyStudiedEn");
                AssertUnclipped(legacyUnstudiedText, "LegacyUnstudiedEn");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(rows.Find("DossierRow_" + studiedMarkerId), Is.SameAs(legacyStudiedRow));
                Assert.That(rows.Find("DossierRow_" + unstudiedMarkerId), Is.SameAs(legacyUnstudiedRow));
                Assert.That(legacyStudiedText.text, Is.EqualTo("已收录"));
                Assert.That(legacyUnstudiedText.text, Is.EqualTo("研读（+" + unstudiedBonus + "盐银）"));
                Assert.That(panel.StudiedCount, Is.EqualTo(1));
                Assert.That(facade.BountyAndSupply.SaltSilverBalance, Is.EqualTo(balanceAfterStudy));

                panel.Dispose();
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(oldLocale);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void BestiaryHudPanel_AllFourRegions_NativeReadableRowsFitWithoutExtraRewards()
        {
            var font = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.IsNotNull(font);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("BestiaryNativeReadable_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapBestiaryHudPanel(root.transform, boot))
                    {
                        var facade = boot.Driver.Facade;
                        var dossiers = facade.ThreatCodex.BuildMapDossiers(facade.Session.Host.Layout);
                        Assert.Greater(dossiers.Count, 0);
                        int wallet = facade.BountyAndSupply.SaltSilverBalance;
                        Assert.IsTrue(panel.Show());
                        var canvas = root.transform.Find("MapBestiaryHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("BestiaryModalBox");
                        var rows = modal.Find("DossierRows").GetComponent<RectTransform>();
                        Assert.IsTrue(canvas.pixelPerfect);
                        Assert.AreEqual(new Vector2(960f, 540f), canvas.GetComponent<CanvasScaler>().referenceResolution);

                        void AssertReadable()
                        {
                            Canvas.ForceUpdateCanvases();
                            int count = 0;
                            float previousBottom = 0f;
                            foreach (Transform child in rows)
                            {
                                if (!child.gameObject.activeInHierarchy)
                                    continue;
                                var rect = child.GetComponent<RectTransform>();
                                Assert.LessOrEqual(rect.anchoredPosition.y, previousBottom + 0.1f, child.name);
                                previousBottom = rect.anchoredPosition.y - rect.rect.height;
                                Assert.GreaterOrEqual(previousBottom, -rows.rect.height - 0.1f, child.name);
                                var title = child.Find("Title").GetComponent<Text>();
                                var detail = child.Find("Detail").GetComponent<Text>();
                                bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
                                StringAssert.StartsWith("[", title.text);
                                StringAssert.Contains("] ", title.text);
                                StringAssert.Contains(zh ? "弱点：" : "Weakness: ", detail.text);
                                StringAssert.Contains(zh ? "推荐补给：" : "Recommended supply: ", detail.text);
                                StringAssert.Contains(zh ? "（持有 " : "(owned ", detail.text);
                                StringAssert.Contains(zh ? "）" : ")", detail.text);
                                Assert.AreEqual(FontStyle.Bold, title.fontStyle);
                                Assert.AreEqual(18, title.fontSize);
                                Assert.AreEqual(16, detail.fontSize);
                                Assert.Greater(title.rectTransform.anchorMin.y, detail.rectTransform.anchorMax.y);
                                Assert.Less(title.rectTransform.anchorMax.x,
                                    child.Find("StudyButton").GetComponent<RectTransform>().anchorMin.x);
                                Assert.Less(detail.rectTransform.anchorMax.x,
                                    child.Find("StudyButton").GetComponent<RectTransform>().anchorMin.x);
                                const string prefix = "DossierRow_";
                                StringAssert.StartsWith(prefix, child.name);
                                Assert.IsTrue(RpgWorldLandmarkCatalog.TryGetMarker(
                                    spec.MapId, child.name.Substring(prefix.Length), out RpgMapLandmarkMarker marker), child.name);
                                StringAssert.EndsWith(
                                    string.Format(RpgUiLocalization.Get("map.bestiary.row.site"), marker.Tile.x, marker.Tile.y),
                                    detail.text);
                                count++;
                            }
                            Assert.AreEqual(panel.DisplayedDossierRowCount, count);
                            foreach (Text label in modal.GetComponentsInChildren<Text>())
                            {
                                Assert.AreSame(font, label.font, label.name);
                                Assert.GreaterOrEqual(label.fontSize, 16, label.name);
                                Assert.IsFalse(label.raycastTarget, label.name);
                                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1f, label.text);
                            }
                        }

                        Assert.AreEqual(dossiers.Count, panel.DisplayedDossierRowCount);
                        AssertReadable();
                        Assert.AreEqual(wallet, facade.BountyAndSupply.SaltSilverBalance);
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "map-bestiary-native-" + spec.MapId);

                        var first = dossiers[0];
                        Assert.IsTrue(panel.TryClickStudyDossier(first.MarkerId));
                        int expected = wallet + first.Profile.CodexStudySilverBonus;
                        Assert.AreEqual(expected, facade.BountyAndSupply.SaltSilverBalance);
                        StringAssert.Contains(
                            RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "战术建议" : "Tactics:",
                            panel.DetailText);
                        AssertReadable();
                        Assert.IsTrue(panel.TrySetUnstudiedOnly(true));
                        AssertReadable();
                        Assert.IsTrue(panel.TrySetUnstudiedOnly(false));
                        AssertReadable();
                        Assert.AreEqual(expected, facade.BountyAndSupply.SaltSilverBalance);
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "map-bestiary-native-studied-" + spec.MapId);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void BestiaryHudPanel_AllFourRegions_FilterButtonsExposeUnstudiedAndTierWithoutRewards()
        {
            var font = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.IsNotNull(font);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("BestiaryFilterButtons_" + spec.MapId);
                string oldLocale = RpgUiLocalization.Language;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapBestiaryHudPanel(root.transform, boot))
                    {
                        var facade = boot.Driver.Facade;
                        var layout = facade.Session.Host.Layout;
                        var canvas = root.transform.Find("MapBestiaryHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("BestiaryModalBox");
                        var filter = modal.Find("ToggleUnstudiedFilterButton").GetComponent<Button>();
                        var tier = modal.Find("CycleDossierTierButton").GetComponent<Button>();
                        var empty = modal.Find("EmptyDossierLabel").GetComponent<Text>();
                        var filterLabel = filter.GetComponentInChildren<Text>(true);
                        var tierLabel = tier.GetComponentInChildren<Text>(true);
                        filter.onClick.Invoke();
                        tier.onClick.Invoke();
                        Assert.IsFalse(panel.UnstudiedOnly);
                        Assert.IsNull(panel.TierFilter);
                        Assert.IsTrue(panel.Show());
                        int total = panel.TotalDossierCount;
                        int wallet = facade.BountyAndSupply.SaltSilverBalance;
                        int remaining = panel.RemainingStudySilver;
                        Assert.Greater(total, 0);
                        Assert.AreSame(font, filterLabel.font);
                        Assert.AreSame(font, tierLabel.font);
                        Assert.AreEqual(total, panel.DisplayedDossierRowCount);
                        filter.onClick.Invoke();
                        Assert.IsTrue(panel.UnstudiedOnly);
                        Assert.AreEqual("显示：未研读", filterLabel.text);
                        foreach (var expectedTier in new[] { RpgMapThreatTier.Skirmisher, RpgMapThreatTier.ElitePatrol, RpgMapThreatTier.HazardBoss })
                        {
                            tier.onClick.Invoke();
                            Assert.AreEqual(expectedTier, panel.TierFilter);
                            Assert.AreEqual(facade.ThreatCodex.FilterDossiers(layout, true, expectedTier).Count, panel.DisplayedDossierRowCount);
                            Assert.AreEqual(panel.DisplayedDossierRowCount == 0, empty.gameObject.activeSelf);
                        }
                        tier.onClick.Invoke();
                        Assert.IsNull(panel.TierFilter);
                        Assert.AreEqual(total, panel.DisplayedDossierRowCount);
                        canvas.enabled = false;
                        filter.onClick.Invoke();
                        tier.onClick.Invoke();
                        Assert.IsTrue(panel.UnstudiedOnly);
                        Assert.IsNull(panel.TierFilter);
                        canvas.enabled = true;
                        var group = root.AddComponent<CanvasGroup>();
                        group.interactable = false;
                        filter.onClick.Invoke();
                        tier.onClick.Invoke();
                        Assert.IsTrue(panel.UnstudiedOnly);
                        Assert.IsNull(panel.TierFilter);
                        group.interactable = true;
                        Assert.AreEqual(wallet, facade.BountyAndSupply.SaltSilverBalance);
                        Assert.AreEqual(remaining, panel.RemainingStudySilver);
                        Canvas.ForceUpdateCanvases();
                        Assert.GreaterOrEqual(filterLabel.rectTransform.rect.width + 1f, filterLabel.preferredWidth);
                        Assert.GreaterOrEqual(tierLabel.rectTransform.rect.width + 1f, tierLabel.preferredWidth);
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "map-bestiary-filter-" + spec.MapId + "-unread-zh");
                        Assert.IsTrue(panel.TryStudyAllUnstudied(out int count, out int awarded));
                        Assert.AreEqual(total, count);
                        Assert.AreEqual(wallet + awarded, facade.BountyAndSupply.SaltSilverBalance);
                        Assert.AreEqual(0, panel.DisplayedDossierRowCount);
                        Assert.IsTrue(empty.gameObject.activeSelf);
                        StringAssert.Contains("均已研读", empty.text);
                        RpgFrameCapture.CaptureStoryCanvas(canvas, "map-bestiary-filter-" + spec.MapId + "-empty-zh");
                        filter.onClick.Invoke();
                        Assert.IsFalse(panel.UnstudiedOnly);
                        Assert.AreEqual(total, panel.DisplayedDossierRowCount);
                        Assert.IsFalse(empty.gameObject.activeSelf);
                        Assert.AreEqual(wallet + awarded, facade.BountyAndSupply.SaltSilverBalance);
                        boot.Dispose();
                        filter.onClick.Invoke();
                        tier.onClick.Invoke();
                        Assert.IsFalse(panel.UnstudiedOnly);
                        Assert.IsNull(panel.TierFilter);
                    }
                    Assert.AreEqual(0, root.transform.childCount);
                }
                finally
                {
                    RpgUiLocalization.SetLanguage(oldLocale);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void BestiaryHudPanel_AllFourRegions_RejectsUnknownTierWithoutChangingStudyState()
        {
            var invalidTier = (RpgMapThreatTier)255;
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("BestiaryUnknownTier_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapBestiaryHudPanel(root.transform, boot))
                    {
                        var facade = boot.Driver.Facade;
                        var dossiers = facade.ThreatCodex.BuildMapDossiers(facade.Session.Host.Layout);
                        Assert.Greater(dossiers.Count, 0, spec.MapId.ToString());
                        var dossier = dossiers[0];
                        var tier = dossier.Profile.Tier;
                        int initialSilver = facade.BountyAndSupply.SaltSilverBalance;

                        Assert.IsTrue(panel.Show());
                        Assert.IsTrue(panel.TrySetUnstudiedOnly(true));
                        Assert.IsTrue(panel.TrySetTierFilter(tier));
                        int rows = panel.DisplayedDossierRowCount;
                        int studied = panel.StudiedCount;
                        int remaining = panel.RemainingStudySilver;
                        string header = panel.HeaderText;
                        string detail = panel.DetailText;
                        string summary = panel.CodexSummaryText;
                        Assert.Greater(rows, 0);

                        Assert.IsFalse(panel.TrySetTierFilter(invalidTier));
                        Assert.IsTrue(panel.IsVisible);
                        Assert.IsTrue(panel.UnstudiedOnly);
                        Assert.AreEqual(tier, panel.TierFilter);
                        Assert.AreEqual(rows, panel.DisplayedDossierRowCount);
                        Assert.AreEqual(studied, panel.StudiedCount);
                        Assert.AreEqual(remaining, panel.RemainingStudySilver);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(detail, panel.DetailText);
                        Assert.AreEqual(summary, panel.CodexSummaryText);
                        Assert.AreEqual(initialSilver, facade.BountyAndSupply.SaltSilverBalance);
                        Assert.AreEqual(spec.MapId, facade.CurrentMapId);

                        Assert.IsTrue(panel.TryClickStudyDossier(dossier.MarkerId));
                        Assert.AreEqual(studied + 1, panel.StudiedCount);
                        Assert.AreEqual(initialSilver + dossier.Profile.CodexStudySilverBonus,
                            facade.BountyAndSupply.SaltSilverBalance);
                        Assert.IsFalse(panel.TryClickStudyDossier(dossier.MarkerId));
                        Assert.IsTrue(panel.TrySetTierFilter(null));
                        Assert.IsNull(panel.TierFilter);
                        Assert.IsTrue(panel.Hide());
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
        public void BestiaryHudPanel_AllFourRegions_RejectsReopenAfterOwnerDisposal()
        {
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var root = new GameObject("BestiaryDisposedOwner_" + spec.MapId);
                try
                {
                    using (var boot = new RpgMapSceneBootstrapper(
                        initialMapId: spec.MapId, overrideTileSlices: new Sprite[] { null }))
                    using (var panel = new RpgMapBestiaryHudPanel(root.transform, boot))
                    {
                        var facade = boot.Driver.Facade;
                        var dossiers = facade.ThreatCodex.BuildMapDossiers(facade.Session.Host.Layout);
                        Assert.Greater(dossiers.Count, 0, spec.MapId.ToString());
                        string markerId = dossiers[0].MarkerId;
                        Assert.IsTrue(panel.Show(), spec.MapId.ToString());
                        var canvas = root.transform.Find("MapBestiaryHudPanel");
                        var study = canvas.Find("BestiaryModalBox/DossierRows/DossierRow_" +
                            markerId + "/StudyButton").GetComponent<UnityEngine.UI.Button>().onClick;
                        int rows = panel.DisplayedDossierRowCount;
                        int studied = panel.StudiedCount;
                        int remaining = panel.RemainingStudySilver;
                        string header = panel.HeaderText;
                        string detail = panel.DetailText;

                        boot.Dispose();
                        // Reject retained input even before the stale panel is hidden.
                        study.Invoke();
                        Assert.IsFalse(panel.TryClickStudyDossier(markerId));
                        Assert.IsFalse(panel.TryStudyAllUnstudied(out int count, out int silver));
                        Assert.AreEqual(0, count);
                        Assert.AreEqual(0, silver);
                        Assert.IsFalse(panel.TrySetUnstudiedOnly(true));
                        Assert.IsFalse(panel.TrySetTierFilter(RpgMapThreatTier.HazardBoss));

                        Assert.IsTrue(panel.Hide());
                        Assert.IsFalse(panel.Show(), spec.MapId.ToString());
                        Assert.IsFalse(panel.IsVisible);
                        Assert.IsFalse(canvas.gameObject.activeSelf);
                        study.Invoke();
                        Assert.IsFalse(panel.UnstudiedOnly);
                        Assert.IsNull(panel.TierFilter);
                        Assert.AreEqual(rows, panel.DisplayedDossierRowCount);
                        Assert.AreEqual(studied, panel.StudiedCount);
                        Assert.AreEqual(remaining, panel.RemainingStudySilver);
                        Assert.AreEqual(header, panel.HeaderText);
                        Assert.AreEqual(detail, panel.DetailText);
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
        public void BestiaryHudPanel_DisabledCanvasRejectsStudyAndFiltersUntilRestored()
        {
            var root = new GameObject("BestiaryDisabledCanvasRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapBestiaryHudPanel(root.transform, boot))
                {
                    var facade = boot.Driver.Facade;
                    var dossiers = facade.ThreatCodex.BuildMapDossiers(facade.Session.Host.Layout);
                    Assert.Greater(dossiers.Count, 1);
                    string markerId = dossiers[0].MarkerId;
                    int bonus = dossiers[0].Profile.CodexStudySilverBonus;
                    Assert.IsTrue(panel.Show());
                    var canvas = root.transform.Find("MapBestiaryHudPanel").GetComponent<Canvas>();
                    var button = canvas.transform.Find("BestiaryModalBox/DossierRows/DossierRow_" +
                        markerId + "/StudyButton").GetComponent<UnityEngine.UI.Button>();
                    var action = button.onClick;
                    var close = canvas.transform.Find("BestiaryModalBox/CloseBestiaryButton")
                        .GetComponent<Button>();
                    RpgFrameCapture.CaptureStoryCanvas(canvas, "map-bestiary-close-footer-zh");
                    int initialSilver = facade.BountyAndSupply.SaltSilverBalance;
                    int remaining = panel.RemainingStudySilver;
                    int total = panel.TotalDossierCount;
                    string header = panel.HeaderText;
                    string detail = panel.DetailText;
                    Assert.Greater(remaining, 0);

                    canvas.enabled = false;
                    close.onClick.Invoke();
                    Assert.IsTrue(panel.IsVisible, "A disabled canvas cannot close through its old callback.");
                    Assert.IsTrue(button.IsInteractable());
                    action.Invoke();
                    Assert.IsFalse(panel.TryClickStudyDossier(markerId));
                    Assert.IsFalse(panel.TryStudyAllUnstudied(out int blockedCount, out int blockedSilver));
                    Assert.AreEqual(0, blockedCount);
                    Assert.AreEqual(0, blockedSilver);
                    Assert.IsFalse(panel.TrySetUnstudiedOnly(true));
                    Assert.IsFalse(panel.TrySetTierFilter(dossiers[0].Profile.Tier));
                    Assert.IsFalse(panel.UnstudiedOnly);
                    Assert.IsNull(panel.TierFilter);
                    Assert.AreEqual(0, panel.StudiedCount);
                    Assert.AreEqual(total, panel.DisplayedDossierRowCount);
                    Assert.AreEqual(remaining, panel.RemainingStudySilver);
                    Assert.AreEqual(header, panel.HeaderText);
                    Assert.AreEqual(detail, panel.DetailText);
                    Assert.AreEqual(initialSilver, facade.BountyAndSupply.SaltSilverBalance);
                    foreach (var dossier in facade.ThreatCodex.BuildMapDossiers(facade.Session.Host.Layout))
                        Assert.IsFalse(dossier.IsStudied);

                    canvas.enabled = true;
                    action.Invoke();
                    Assert.AreEqual(1, panel.StudiedCount);
                    Assert.AreEqual(initialSilver + bonus, facade.BountyAndSupply.SaltSilverBalance);
                    Assert.IsTrue(panel.TrySetUnstudiedOnly(true));
                    Assert.AreEqual(total - 1, panel.DisplayedDossierRowCount);
                    Assert.IsTrue(panel.TrySetTierFilter(dossiers[1].Profile.Tier));
                    Assert.IsTrue(panel.TrySetTierFilter(null));
                    Assert.IsTrue(panel.TryStudyAllUnstudied(out int count, out int awarded));
                    Assert.AreEqual(total - 1, count);
                    Assert.AreEqual(remaining - bonus, awarded);
                    Assert.AreEqual(total, panel.StudiedCount);
                    Assert.AreEqual(0, panel.RemainingStudySilver);
                    Assert.AreEqual(0, panel.DisplayedDossierRowCount);
                    Assert.AreEqual(initialSilver + remaining, facade.BountyAndSupply.SaltSilverBalance);
                    Assert.IsFalse(panel.TryStudyAllUnstudied(out _, out _));
                    action.Invoke();
                    Assert.AreEqual(initialSilver + remaining, facade.BountyAndSupply.SaltSilverBalance);
                    close.onClick.Invoke();
                    Assert.IsFalse(panel.IsVisible);
                    Assert.AreEqual(initialSilver + remaining, facade.BountyAndSupply.SaltSilverBalance,
                        "Closing the panel cannot settle an extra study reward.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void BestiaryHudPanel_RejectsHiddenDisabledRetiredAndDisposedStudyActions()
        {
            var root = new GameObject("BestiaryStudyLifetimeRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var facade = boot.Driver.Facade;
                    var dossiers = facade.ThreatCodex.BuildMapDossiers(facade.Session.Host.Layout);
                    Assert.Greater(dossiers.Count, 0);
                    string markerId = dossiers[0].MarkerId;
                    int bonus = dossiers[0].Profile.CodexStudySilverBonus;
                    int initialSilver = facade.BountyAndSupply.SaltSilverBalance;
                    UnityEngine.UI.Button StudyButton() => root.transform
                        .Find("MapBestiaryHudPanel/BestiaryModalBox/DossierRows/DossierRow_" +
                              markerId + "/StudyButton").GetComponent<UnityEngine.UI.Button>();
                    void AssertNotStudied()
                    {
                        Assert.AreEqual(initialSilver, facade.BountyAndSupply.SaltSilverBalance);
                        Assert.IsFalse(facade.ThreatCodex.BuildMapDossiers(facade.Session.Host.Layout)[0].IsStudied);
                    }

                    using (var panel = new RpgMapBestiaryHudPanel(root.transform, boot))
                    {
                        StudyButton().onClick.Invoke();
                        Assert.IsFalse(panel.TryClickStudyDossier(markerId));
                        AssertNotStudied();

                        Assert.IsTrue(panel.Show());
                        var retired = StudyButton().onClick;
                        Assert.IsTrue(panel.Hide());
                        retired.Invoke();
                        Assert.IsFalse(panel.TryClickStudyDossier(markerId));
                        AssertNotStudied();

                        Assert.IsTrue(panel.Show());
                        retired.Invoke();
                        var current = StudyButton();
                        current.interactable = false;
                        current.onClick.Invoke();
                        Assert.IsFalse(panel.TryClickStudyDossier(markerId));
                        AssertNotStudied();

                        current.interactable = true;
                        panel.Refresh();
                        current.onClick.Invoke();
                        AssertNotStudied();

                        var disposed = StudyButton().onClick;
                        panel.Dispose();
                        disposed.Invoke();
                        Assert.IsFalse(panel.TryClickStudyDossier(markerId));
                        AssertNotStudied();
                    }

                    using (var reopened = new RpgMapBestiaryHudPanel(root.transform, boot))
                    {
                        Assert.IsTrue(reopened.Show());
                        Assert.IsTrue(reopened.TryClickStudyDossier(markerId));
                        Assert.IsTrue(facade.ThreatCodex.BuildMapDossiers(facade.Session.Host.Layout)[0].IsStudied);
                        Assert.AreEqual(initialSilver + bonus, facade.BountyAndSupply.SaltSilverBalance);
                        Assert.IsFalse(reopened.TryClickStudyDossier(markerId));
                        Assert.AreEqual(initialSilver + bonus, facade.BountyAndSupply.SaltSilverBalance);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void BestiaryHudPanel_StudiesDangerZoneDossiersCreditsSilverAndDisposesWithZeroLeak()
        {
            var root = new GameObject("MapBestiaryHudPanelTestRoot");
            try
            {
                // Warm up one-time UGUI/font caches before steady-state leak baseline.
                using (var warmupBoot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var warmupPanel = new RpgMapBestiaryHudPanel(root.transform, warmupBoot))
                {
                    warmupPanel.Show();
                    warmupPanel.Hide();
                }

                int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
                int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapBestiaryHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    List<RpgMapDangerZoneDossier> dossiers =
                        boot.Driver.Facade.ThreatCodex.BuildMapDossiers(boot.Driver.Facade.Session.Host.Layout);
                    Assert.AreEqual(dossiers.Count, panel.DisplayedDossierRowCount);
                    Assert.Greater(dossiers.Count, 0);

                    string firstId = dossiers[0].MarkerId;
                    int bonus = dossiers[0].Profile.CodexStudySilverBonus;

                    Assert.IsTrue(panel.TryClickStudyDossier(firstId));
                    Assert.IsTrue(panel.DetailText.Contains(
                        RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "战术建议" : "Tactics:"));
                    Assert.GreaterOrEqual(boot.Driver.Facade.BountyAndSupply.SaltSilverBalance, bonus);

                    // Studying same dossier twice is disabled/idempotent.
                    Assert.IsFalse(panel.TryClickStudyDossier(firstId));

                    Assert.IsTrue(panel.Hide());
                    Assert.IsFalse(panel.IsVisible);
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

        [Test]
        public void BestiaryHudPanel_SupportsUnstudiedFilterRemainingSilverAndBatchStudyRespectingCanvasGroupLock()
        {
            var root = new GameObject("BestiaryFilterBatchRoot");
            try
            {
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapBestiaryHudPanel(root.transform, boot))
                {
                    // Hidden panel rejects filter and batch-study actions cleanly.
                    Assert.IsFalse(panel.TrySetUnstudiedOnly(true));
                    Assert.IsFalse(panel.TrySetTierFilter(RpgMapThreatTier.HazardBoss));
                    Assert.IsFalse(panel.TryStudyAllUnstudied(out _, out _));

                    Assert.IsTrue(panel.Show());
                    int total = panel.TotalDossierCount;
                    Assert.Greater(total, 1);
                    Assert.AreEqual(0, panel.StudiedCount);
                    int initialRemainingSilver = panel.RemainingStudySilver;
                    Assert.Greater(initialRemainingSilver, 0);
                    Assert.AreEqual(string.Format(RpgUiLocalization.Get("map.bestiary.header"),
                        boot.Driver.Facade.Session.Host.Layout.Spec.DisplayNameZh, 0, total, initialRemainingSilver),
                        panel.HeaderText);
                    Assert.AreEqual(total, panel.LastCodexSummary.TotalDossiers);
                    StringAssert.Contains("【图鉴考据】", panel.CodexSummaryText);
                    Assert.Greater(panel.RecommendedUnstudiedSupplyIds.Count, 0);

                    // Study first dossier and enable UnstudiedOnly filter -> DisplayedDossierRowCount drops by 1.
                    List<RpgMapDangerZoneDossier> dossiers =
                        boot.Driver.Facade.ThreatCodex.BuildMapDossiers(boot.Driver.Facade.Session.Host.Layout);
                    int firstBonus = dossiers[0].Profile.CodexStudySilverBonus;
                    Assert.IsTrue(panel.TryClickStudyDossier(dossiers[0].MarkerId));
                    Assert.AreEqual(1, panel.StudiedCount);
                    Assert.AreEqual(initialRemainingSilver - firstBonus, panel.RemainingStudySilver);

                    Assert.IsTrue(panel.TrySetUnstudiedOnly(true));
                    Assert.IsTrue(panel.UnstudiedOnly);
                    Assert.AreEqual(total - 1, panel.DisplayedDossierRowCount);

                    // Filter by threat tier of an unstudied dossier, then clear tier filter.
                    RpgMapThreatTier sampleTier = dossiers[1].Profile.Tier;
                    Assert.IsTrue(panel.TrySetTierFilter(sampleTier));
                    Assert.AreEqual(sampleTier, panel.TierFilter);
                    Assert.Greater(panel.DisplayedDossierRowCount, 0);
                    Assert.LessOrEqual(panel.DisplayedDossierRowCount, total - 1);
                    Assert.IsTrue(panel.TrySetTierFilter(null));
                    Assert.IsNull(panel.TierFilter);
                    Assert.AreEqual(total - 1, panel.DisplayedDossierRowCount);

                    // Ancestor CanvasGroup lock blocks filter changes and batch study cleanly.
                    CanvasGroup group = root.AddComponent<CanvasGroup>();
                    group.interactable = false;
                    Assert.IsFalse(panel.TrySetUnstudiedOnly(false));
                    Assert.IsFalse(panel.TrySetTierFilter(sampleTier));
                    Assert.IsFalse(panel.TryStudyAllUnstudied(out _, out _));
                    Assert.AreEqual(1, panel.StudiedCount);
                    group.interactable = true;

                    // Batch study finishes all remaining dossiers idempotently.
                    Assert.IsTrue(panel.TryStudyAllUnstudied(out int batchCount, out int batchSilver));
                    Assert.AreEqual(total - 1, batchCount);
                    Assert.AreEqual(initialRemainingSilver - firstBonus, batchSilver);
                    Assert.AreEqual(total, panel.StudiedCount);
                    Assert.AreEqual(0, panel.RemainingStudySilver);
                    Assert.AreEqual(0, panel.DisplayedDossierRowCount);
                    Assert.AreEqual(0, panel.RecommendedUnstudiedSupplyIds.Count);
                    StringAssert.Contains("已全部收录", panel.CodexSummaryText);
                    StringAssert.Contains(RpgUiLocalization.Language == RpgUiLocalization.Chinese ? "已批量研读" : "threat dossiers at once", panel.DetailText);
                    Assert.AreEqual(initialRemainingSilver, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);

                    // Second batch study is idempotent and returns false.
                    Assert.IsFalse(panel.TryStudyAllUnstudied(out _, out _));

                    // Clearing UnstudiedOnly restores all rows.
                    Assert.IsTrue(panel.TrySetUnstudiedOnly(false));
                    Assert.AreEqual(total, panel.DisplayedDossierRowCount);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
