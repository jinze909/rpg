using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgItemPickupToastLocaleTests
    {
        [Test]
        public void ActivePickupToastFollowsLiveLocaleAcrossAllKindsAndUnsubscribesOnCleanup()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("ItemPickupToastLocaleTestHost");
            RpgItemPickupToastDirector director = null;
            try
            {
                director = host.AddComponent<RpgItemPickupToastDirector>();

                // Clue: live ZH <-> EN switch without calling StepToast.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                director.ShowPickup(ItemPickupToastKind.Clue);
                Assert.That(director.IsToastVisible, Is.True);
                Assert.That(director.CategoryLabelText, Is.EqualTo("获得线索"));
                Assert.That(director.ItemNameLabelText, Is.EqualTo("断桥笔录"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.IsToastVisible, Is.True);
                Assert.That(director.CategoryLabelText, Is.EqualTo("Clue Found"));
                Assert.That(director.ItemNameLabelText, Is.EqualTo("Bridge Note"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.CategoryLabelText, Is.EqualTo("获得线索"));
                Assert.That(director.ItemNameLabelText, Is.EqualTo("断桥笔录"));

                // Document: live ZH <-> EN switch.
                director.ShowPickup(ItemPickupToastKind.Document);
                Assert.That(director.CategoryLabelText, Is.EqualTo("获得文书"));
                Assert.That(director.ItemNameLabelText, Is.EqualTo("渡口旧档"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.CategoryLabelText, Is.EqualTo("Document Acquired"));
                Assert.That(director.ItemNameLabelText, Is.EqualTo("Harbor Ledger"));

                // Supply: live EN <-> ZH switch.
                director.ShowPickup(ItemPickupToastKind.Supply);
                Assert.That(director.CategoryLabelText, Is.EqualTo("Supply Acquired"));
                Assert.That(director.ItemNameLabelText, Is.EqualTo("Field Tonic"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.CategoryLabelText, Is.EqualTo("获得补给"));
                Assert.That(director.ItemNameLabelText, Is.EqualTo("行军伤药"));

                // Relic: live ZH <-> EN switch.
                director.ShowPickup(ItemPickupToastKind.Relic);
                Assert.That(director.CategoryLabelText, Is.EqualTo("获得器物"));
                Assert.That(director.ItemNameLabelText, Is.EqualTo("声井铜铃"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.CategoryLabelText, Is.EqualTo("Relic Acquired"));
                Assert.That(director.ItemNameLabelText, Is.EqualTo("Echo Well Chime"));

                // Custom item display name is preserved while category label updates live.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                director.ShowPickup(ItemPickupToastKind.Document, "Pier Manifest #4");
                Assert.That(director.CategoryLabelText, Is.EqualTo("获得文书"));
                Assert.That(director.ItemNameLabelText, Is.EqualTo("Pier Manifest #4"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.CategoryLabelText, Is.EqualTo("Document Acquired"));
                Assert.That(director.ItemNameLabelText, Is.EqualTo("Pier Manifest #4"));

                // Dismissed toast stays hidden across locale changes.
                director.DismissToast();
                Assert.That(director.IsToastVisible, Is.False);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.IsToastVisible, Is.False);

                // Cleanup unsubscribes cleanly.
                director.ShowPickup(ItemPickupToastKind.Clue);
                director.CleanupVisuals();
                Assert.That(director.IsToastVisible, Is.False);
                Assert.That(director.ToastCanvas, Is.Null);
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
            }
            finally
            {
                if (director != null)
                {
                    director.CleanupVisuals();
                }

                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(host);
            }
        }
    }
}
