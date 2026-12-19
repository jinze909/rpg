using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapBestiaryStatusBannersLocaleTests
    {
        [Test]
        public void BatchStudiedAndStaleDetailBannersUpdateLiveAcrossLocales()
        {
            string previous = RpgUiLocalization.Language;
            var root = new GameObject("BestiaryStatusBannersLocaleRoot");
            try
            {
                var specs = RpgExpandedWorldScale.AllSpecs;
                Assert.GreaterOrEqual(specs.Count, 2);
                var origin = specs[0].MapId;
                var destination = specs[1].MapId;

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: origin,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapBestiaryHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    Assert.IsTrue(panel.TryStudyAllUnstudied(out int studiedCount, out int silverAwarded));
                    Assert.Greater(studiedCount, 0);
                    Assert.Greater(silverAwarded, 0);
                    StringAssert.Contains("threat dossiers at once", panel.DetailText);
                    StringAssert.Contains("+" + silverAwarded, panel.DetailText);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.Contains("已批量研读", panel.DetailText);
                    StringAssert.Contains("+" + silverAwarded, panel.DetailText);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains("threat dossiers at once", panel.DetailText);

                    // Switch map without refreshing panel, then attempt a batch study to trigger stale banner.
                    Assert.IsTrue(boot.SwitchMap(destination));
                    Assert.IsFalse(panel.TryStudyAllUnstudied(out _, out _));
                    StringAssert.Contains("codex has changed", panel.DetailText);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    StringAssert.Contains("请确认后重新研读", panel.DetailText);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    StringAssert.Contains("codex has changed", panel.DetailText);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DossierRowsAndTacticsBannerLocalizeLiveWithoutRebuildingRows()
        {
            string previous = RpgUiLocalization.Language;
            var root = new GameObject("BestiaryRowsLocaleRoot");
            try
            {
                var origin = RpgExpandedWorldScale.AllSpecs[0].MapId;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: origin,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapBestiaryHudPanel(root.transform, boot))
                {
                    Assert.IsTrue(panel.Show());
                    var dossiers = boot.Driver.Facade.ThreatCodex.BuildMapDossiers(boot.Driver.Facade.Session.Host.Layout);
                    Assert.Greater(dossiers.Count, 0);

                    var first = dossiers[0];
                    Assert.IsTrue(panel.TryClickStudyDossier(first.MarkerId));

                    Transform rows = root.transform.Find("MapBestiaryHudPanel/BestiaryModalBox/DossierRows");
                    Assert.IsNotNull(rows);
                    Transform firstRow = rows.Find("DossierRow_" + first.MarkerId);
                    Assert.IsNotNull(firstRow);
                    Text titleText = firstRow.Find("Title").GetComponent<Text>();
                    Text detailText = firstRow.Find("Detail").GetComponent<Text>();

                    StringAssert.Contains("弱点：", detailText.text);
                    StringAssert.Contains("推荐补给：", detailText.text);
                    StringAssert.Contains("｜坐标 ", detailText.text);
                    StringAssert.Contains("战术建议：", panel.DetailText);
                    StringAssert.Contains("｜路线：", panel.DetailText);
                    string zhTitle = titleText.text;

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(rows.Find("DossierRow_" + first.MarkerId), Is.SameAs(firstRow));
                    Assert.AreNotEqual(zhTitle, titleText.text);
                    StringAssert.Contains("Weakness: ", detailText.text);
                    StringAssert.Contains("Recommended supply: ", detailText.text);
                    StringAssert.Contains("(owned ", detailText.text);
                    StringAssert.Contains(" | Tile ", detailText.text);
                    StringAssert.Contains("Tactics: ", panel.DetailText);
                    StringAssert.Contains(" | Route: ", panel.DetailText);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(rows.Find("DossierRow_" + first.MarkerId), Is.SameAs(firstRow));
                    Assert.AreEqual(zhTitle, titleText.text);
                    StringAssert.Contains("弱点：", detailText.text);
                    StringAssert.Contains("｜坐标 ", detailText.text);
                    StringAssert.Contains("战术建议：", panel.DetailText);
                    StringAssert.Contains("｜路线：", panel.DetailText);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
                Object.DestroyImmediate(root);
            }
        }
    }
}
