using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapExpeditionReadinessHeadingLocaleTests
    {
        [Test]
        public void ReadinessHeadingFollowsLocaleForLocalAndRemotePreviewWithoutRebuildingRows()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapExpeditionReadinessHeadingLocaleRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                {
                    var panel = new RpgMapExpeditionReadinessHudPanel(root.transform, boot);
                    try
                    {
                        boot.Driver.Facade.BountyAndSupply.AddSaltSilver(120);
                        Assert.IsTrue(panel.Show(4f));
                        var canvas = root.transform.Find("MapExpeditionReadinessHudPanel").GetComponent<Canvas>();
                        var modal = canvas.transform.Find("ReadinessModalBox");
                        var header = modal.Find("HeaderLabel").GetComponent<Text>();
                        var rows = modal.Find("ReadinessRows");
                        Assert.AreEqual(4, rows.childCount);

                        Transform firstRow = rows.GetChild(0);
                        int balance = boot.Driver.Facade.BountyAndSupply.SaltSilverBalance;
                        int lockedLocal = panel.LastReport.LockedShortcutCount;
                        string localMap = panel.LastReport.MapDisplayNameZh;
                        string expectedLocalZh = $"【启程整备核验】{localMap}｜盐银余额 {balance}｜未通捷径 {lockedLocal} 处";
                        string expectedLocalEn = $"[Departure check] {localMap} | salt silver {balance} | {lockedLocal} shortcuts still closed";

                        Assert.AreEqual(expectedLocalZh, panel.HeaderText);
                        panel.ApplyLayoutForViewportAspect(320f / 568f);
                        Canvas.ForceUpdateCanvases();
                        Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-readiness-heading-local-320x568-zh", 320, 568);

                        firstRow = rows.GetChild(0);
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        Assert.AreEqual(expectedLocalEn, panel.HeaderText);
                        Assert.AreSame(firstRow, rows.GetChild(0));
                        Assert.AreEqual(balance, boot.Driver.Facade.BountyAndSupply.SaltSilverBalance);
                        Assert.IsFalse(panel.IsPreviewingRemoteMap);
                        Canvas.ForceUpdateCanvases();
                        Assert.IsFalse(header.resizeTextForBestFit);
                        Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-readiness-heading-local-320x568-en", 320, 568);

                        Assert.IsTrue(panel.TryPreviewTargetMap(RpgWorldMapId.MineCamp));
                        Assert.IsTrue(panel.IsPreviewingRemoteMap);
                        Transform previewRow = rows.GetChild(0);
                        int lockedRemote = panel.LastReport.LockedShortcutCount;
                        string remoteMap = panel.LastReport.MapDisplayNameZh;
                        string expectedRemoteEn = $"[Expedition preview] {remoteMap} | salt silver {balance} | {lockedRemote} shortcuts still closed";
                        string expectedRemoteZh = $"【远征预检】{remoteMap}｜盐银余额 {balance}｜未通捷径 {lockedRemote} 处";
                        Assert.AreEqual(expectedRemoteEn, panel.HeaderText);
                        Canvas.ForceUpdateCanvases();
                        Assert.LessOrEqual(header.preferredHeight, header.rectTransform.rect.height + 1f);
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "map-readiness-heading-preview-320x568-en", 320, 568);

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        Assert.AreEqual(expectedRemoteZh, panel.HeaderText);
                        Assert.AreSame(previewRow, rows.GetChild(0));
                        Assert.IsTrue(panel.IsPreviewingRemoteMap);
                    }
                    finally
                    {
                        panel.Dispose();
                    }

                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                    Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }
    }
}
