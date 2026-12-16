using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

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
    }
}
