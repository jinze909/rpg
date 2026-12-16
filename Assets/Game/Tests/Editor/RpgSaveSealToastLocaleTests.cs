using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class RpgSaveSealToastLocaleTests
    {
        [Test]
        public void ActiveSaveSealToastLabelFollowsLiveLocaleAcrossAllKindsAndUnsubscribesOnCleanup()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("SaveSealToastLocaleTestHost");
            try
            {
                var director = host.AddComponent<RpgSaveSealToastDirector>();

                (SaveSealKind kind, string zhLabel, string enLabel)[] cases =
                {
                    (SaveSealKind.Saving, "正在存档…", "SAVING..."),
                    (SaveSealKind.Saved, "已存档", "SAVED"),
                    (SaveSealKind.Checkpoint, "已记录节点", "CHECKPOINT")
                };

                for (int i = 0; i < cases.Length; i++)
                {
                    var c = cases[i];
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    director.ShowToast(c.kind, null, 1.6f);
                    director.StepToast(0.35f);

                    var labelText = director.ToastCanvas.GetComponentInChildren<Text>(true);
                    Assert.IsNotNull(labelText);
                    Assert.IsTrue(director.IsToastVisible);
                    Assert.AreEqual(c.zhLabel, director.CurrentLabel);
                    Assert.AreEqual(c.zhLabel, labelText.text);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.IsTrue(director.IsToastVisible);
                    Assert.AreEqual(c.enLabel, director.CurrentLabel);
                    Assert.AreEqual(c.enLabel, labelText.text);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.AreEqual(c.zhLabel, director.CurrentLabel);
                    Assert.AreEqual(c.zhLabel, labelText.text);

                    director.HideToast();
                    Assert.IsFalse(director.IsToastVisible);
                }

                // Custom label should be preserved across live locale switches.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                director.ShowToast(SaveSealKind.Saved, "Slot 2", 1.6f);
                director.StepToast(0.35f);
                var customLabelText = director.ToastCanvas.GetComponentInChildren<Text>(true);
                Assert.AreEqual("Slot 2", director.CurrentLabel);
                Assert.AreEqual("Slot 2", customLabelText.text);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.AreEqual("Slot 2", director.CurrentLabel);
                Assert.AreEqual("Slot 2", customLabelText.text);

                director.CleanupVisuals();
                Assert.IsFalse(director.IsToastVisible);
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(host);
            }
        }
    }
}
