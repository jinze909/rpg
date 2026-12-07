using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLargeMapMinimapAndBeaconHudTests
    {
        [Test]
        public void MinimapBakesPointFilteredTexturesTracksPlayerAndTogglesBeaconsAcrossAllThreeMaps()
        {
            var root = new GameObject("Large map minimap test");
            string prevLang = RpgUiLocalization.Language;
            RpgLargeMapMinimapAndBeaconHud echoWell = null;
            RpgLargeMapMinimapAndBeaconHud harbor = null;
            RpgLargeMapMinimapAndBeaconHud whitewater = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                echoWell = RpgLargeMapMinimapAndBeaconHud.BuildForEchoWell(
                    root.transform, EchoWellLargeMapLayout.Build());
                Assert.That(echoWell.MinimapTexture.width, Is.EqualTo(RpgWorldMapScale.EchoWellMinWidth));
                Assert.That(echoWell.MinimapTexture.height, Is.EqualTo(RpgWorldMapScale.EchoWellMinHeight));
                Assert.That(echoWell.MinimapTexture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(echoWell.BeaconCount, Is.EqualTo(4));
                Assert.That(echoWell.ActiveBeaconCount, Is.EqualTo(4));
                Assert.That(echoWell.TitleLabel.text, Does.Contain("钟岭声井"));
                Assert.That(root.GetComponentInChildren<GraphicRaycaster>(), Is.Null,
                    "Minimap HUD must remain visual-only and never intercept clicks.");

                Vector2 initialMarker = echoWell.PlayerMarkerRect.anchoredPosition;
                echoWell.UpdatePlayerPosition(new Vector2(80.5f, 34.5f));
                Assert.That(echoWell.PlayerMarkerRect.anchoredPosition.x,
                    Is.GreaterThan(initialMarker.x + 80f));
                var tip = (RectTransform)echoWell.PlayerMarkerRect.Find("Player facing tip");
                Assert.That(tip, Is.Not.Null);
                Assert.That(tip.gameObject.activeSelf, Is.False, "Position-only callers do not guess a heading.");
                Vector2 markerAfterMove = echoWell.PlayerMarkerRect.anchoredPosition;
                foreach (Vector2Int direction in new[] {
                    Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down })
                {
                    echoWell.UpdatePlayerPose(new Vector2(80.5f, 34.5f), direction);
                    Assert.That(tip.gameObject.activeSelf, Is.True);
                    Assert.That(tip.anchoredPosition, Is.EqualTo((Vector2)direction * 4f));
                    Assert.That(echoWell.PlayerMarkerRect.anchoredPosition, Is.EqualTo(markerAfterMove),
                        "Changing heading moves the facing tip, not the player position.");
                }
                echoWell.UpdatePlayerPose(new Vector2(float.NaN, 0f), Vector2Int.right);
                Assert.That(tip.anchoredPosition, Is.EqualTo(Vector2.down * 4f),
                    "Invalid position must not overwrite a previously valid heading.");

                Assert.That(echoWell.SetBeaconCompleted("echo-well.bell", true), Is.True);
                Assert.That(echoWell.ActiveBeaconCount, Is.EqualTo(3));
                Assert.That(echoWell.SetBeaconCompleted("unknown.beacon", true), Is.False);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(echoWell.TitleLabel.text, Does.Contain("Echo Well"));

                harbor = RpgLargeMapMinimapAndBeaconHud.BuildForRedSaltHarbor(
                    root.transform, RedSaltHarborMapLayout.Build());
                Assert.That(harbor.MinimapTexture.width, Is.EqualTo(RpgWorldMapScale.RedSaltHarborMinWidth));
                Assert.That(harbor.MinimapTexture.height, Is.EqualTo(RpgWorldMapScale.RedSaltHarborMinHeight));
                Assert.That(harbor.BeaconCount, Is.EqualTo(5));
                Assert.That(harbor.SetBeaconCompleted("m06.mine-camp-gate", true), Is.False,
                    "The next chapter's inactive gate cannot count as a current M05 objective.");

                whitewater = RpgLargeMapMinimapAndBeaconHud.BuildForWhitewaterCrossing(
                    root.transform, WhitewaterCrossingMapLayout.Build());
                Assert.That(whitewater.MinimapTexture.width, Is.EqualTo(RpgWorldMapScale.WhitewaterCrossingMinWidth));
                Assert.That(whitewater.MinimapTexture.height, Is.EqualTo(RpgWorldMapScale.WhitewaterCrossingMinHeight));
                Assert.That(whitewater.BeaconCount, Is.EqualTo(3));
            }
            finally
            {
                echoWell?.Dispose();
                harbor?.Dispose();
                whitewater?.Dispose();
                RpgUiLocalization.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NullArgumentsRejectedAndDisposeCleansUpCanvasAndTextures()
        {
            var root = new GameObject("Minimap teardown test");
            RpgLargeMapMinimapAndBeaconHud hud = null;
            try
            {
                Assert.Throws<ArgumentNullException>(() =>
                    RpgLargeMapMinimapAndBeaconHud.BuildForEchoWell(null, EchoWellLargeMapLayout.Build()));
                Assert.Throws<ArgumentNullException>(() =>
                    RpgLargeMapMinimapAndBeaconHud.BuildForRedSaltHarbor(root.transform, null));
                Assert.Throws<ArgumentNullException>(() =>
                    RpgLargeMapMinimapAndBeaconHud.BuildForWhitewaterCrossing(root.transform, null));

                hud = RpgLargeMapMinimapAndBeaconHud.BuildForEchoWell(
                    root.transform, EchoWellLargeMapLayout.Build());
                foreach (float aspect in new[] { 9f / 16f, 16f / 9f, 32f / 9f })
                    Assert.DoesNotThrow(() => hud.LayoutForViewportAspect(aspect));

                hud.Dispose();
                Assert.That(hud.IsDisposed, Is.True);
                Assert.That(root.transform.childCount, Is.Zero);
            }
            finally
            {
                hud?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
