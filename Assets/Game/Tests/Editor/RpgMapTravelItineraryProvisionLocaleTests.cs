using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapTravelItineraryProvisionLocaleTests
    {
        [Test]
        public void TravelItineraryHudPanel_StockedProvisionButtonFollowsLiveLocaleAndFitsBounds()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("MapItineraryProvisionLocaleTestRoot");
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                using (var boot = new RpgMapSceneBootstrapper(
                    initialMapId: RpgWorldMapId.EchoWell,
                    overrideTileSlices: new Sprite[] { null }))
                using (var panel = new RpgMapTravelItineraryHudPanel(root.transform, boot))
                {
                    RpgMapGrandRuntimeFacade facade = boot.Driver.Facade;
                    facade.Atmosphere.SetWeather(RpgWorldMapId.EchoWell, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.RedSaltHarbor, RpgMapWeatherKind.Clear);
                    facade.Atmosphere.SetWeather(RpgWorldMapId.MineCamp, RpgMapWeatherKind.GaleStorm);
                    facade.BountyAndSupply.AddSaltSilver(300);

                    Assert.IsTrue(panel.Show(RpgWorldMapId.MineCamp));
                    Assert.IsTrue(panel.TryClickAutoProvision());
                    Assert.AreEqual(0, panel.LastProvisioningPlan.Lines.Count);

                    Button provisionBtn = root.transform
                        .Find("MapTravelItineraryHudPanel/ItineraryModalBox/AutoProvisionItineraryButton")
                        .GetComponent<Button>();
                    Text provisionLabel = provisionBtn.GetComponentInChildren<Text>(true);
                    Assert.IsFalse(provisionBtn.interactable);
                    Assert.AreEqual(
                        RpgMapCampProvisioningService.FormatPlanBreakdownZh(panel.LastProvisioningPlan),
                        provisionLabel.text);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.IsFalse(provisionBtn.interactable);
                    Assert.AreEqual(
                        RpgMapCampProvisioningService.FormatPlanBreakdownLocalized(panel.LastProvisioningPlan),
                        provisionLabel.text);
                    Assert.AreNotEqual(
                        RpgMapCampProvisioningService.FormatPlanBreakdownZh(panel.LastProvisioningPlan),
                        provisionLabel.text);

                    panel.ApplyLayoutForViewportAspect(16f / 9f);
                    Canvas.ForceUpdateCanvases();
                    Assert.Greater(provisionLabel.rectTransform.rect.height, 0f);
                    Assert.LessOrEqual(provisionLabel.preferredHeight, provisionLabel.rectTransform.rect.height + 1f);

                    panel.ApplyLayoutForViewportAspect(320f / 568f);
                    Canvas.ForceUpdateCanvases();
                    Assert.Greater(provisionLabel.rectTransform.rect.height, 0f);
                    Assert.LessOrEqual(provisionLabel.preferredHeight, provisionLabel.rectTransform.rect.height + 1f);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.AreEqual(
                        RpgMapCampProvisioningService.FormatPlanBreakdownZh(panel.LastProvisioningPlan),
                        provisionLabel.text);
                }

                Assert.AreEqual(0, root.transform.childCount);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
