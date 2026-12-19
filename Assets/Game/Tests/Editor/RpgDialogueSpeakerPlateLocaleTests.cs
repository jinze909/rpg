using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgDialogueSpeakerPlateLocaleTests
    {
        [Test]
        public void ActiveSpeakerPlateFollowsLiveLocaleAcrossAllCrestsAndUnsubscribesOnCleanup()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("DialogueSpeakerPlateLocaleTestHost");
            RpgDialogueSpeakerPlateDirector director = null;
            try
            {
                director = host.AddComponent<RpgDialogueSpeakerPlateDirector>();

                // HarborWatch: live ZH <-> EN switch without calling StepPlate.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                director.ShowSpeaker(SpeakerCrestKind.HarborWatch);
                Assert.That(director.SpeakerLabelText, Is.EqualTo("韩峤"));
                Assert.That(director.RoleLabelText, Is.EqualTo("渡口守望"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.SpeakerLabelText, Is.EqualTo("Han Qiao"));
                Assert.That(director.RoleLabelText, Is.EqualTo("Harbor Watch"));

                // Ferryfolk
                director.ShowSpeaker(SpeakerCrestKind.Ferryfolk);
                Assert.That(director.SpeakerLabelText, Is.EqualTo("Ferryman"));
                Assert.That(director.RoleLabelText, Is.EqualTo("Whitewater Ferry"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.SpeakerLabelText, Is.EqualTo("老船工"));
                Assert.That(director.RoleLabelText, Is.EqualTo("白水渡口"));

                // Archivist
                director.ShowSpeaker(SpeakerCrestKind.Archivist);
                Assert.That(director.SpeakerLabelText, Is.EqualTo("档案书记"));
                Assert.That(director.RoleLabelText, Is.EqualTo("旧档库"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.SpeakerLabelText, Is.EqualTo("Harbor Archivist"));
                Assert.That(director.RoleLabelText, Is.EqualTo("Harbor Archive"));

                // MineCamp
                director.ShowSpeaker(SpeakerCrestKind.MineCamp);
                Assert.That(director.SpeakerLabelText, Is.EqualTo("Camp Steward"));
                Assert.That(director.RoleLabelText, Is.EqualTo("Mine Camp"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.SpeakerLabelText, Is.EqualTo("矿营执事"));
                Assert.That(director.RoleLabelText, Is.EqualTo("山南矿营"));

                // Traveler
                director.ShowSpeaker(SpeakerCrestKind.Traveler);
                Assert.That(director.SpeakerLabelText, Is.EqualTo("行客"));
                Assert.That(director.RoleLabelText, Is.EqualTo("钟岭同行"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.SpeakerLabelText, Is.EqualTo("Traveler"));
                Assert.That(director.RoleLabelText, Is.EqualTo("Echo Well Party"));

                // Custom speaker name is preserved while default role updates live.
                director.ShowSpeaker(SpeakerCrestKind.HarborWatch, speakerName: "Lin");
                Assert.That(director.SpeakerLabelText, Is.EqualTo("Lin"));
                Assert.That(director.RoleLabelText, Is.EqualTo("Harbor Watch"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.SpeakerLabelText, Is.EqualTo("Lin"));
                Assert.That(director.RoleLabelText, Is.EqualTo("渡口守望"));

                // Custom role label is preserved while default speaker name updates live.
                director.ShowSpeaker(SpeakerCrestKind.Ferryfolk, roleLabel: "Custom Berth");
                Assert.That(director.SpeakerLabelText, Is.EqualTo("老船工"));
                Assert.That(director.RoleLabelText, Is.EqualTo("Custom Berth"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.SpeakerLabelText, Is.EqualTo("Ferryman"));
                Assert.That(director.RoleLabelText, Is.EqualTo("Custom Berth"));

                // Portrait viewport clamping is preserved across live locale switches.
                director.StepPlate(0.25f, 220f);
                Assert.That(director.PlateRect.sizeDelta.x, Is.EqualTo(184f).Within(0.01f));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.PlateRect.sizeDelta.x, Is.EqualTo(184f).Within(0.01f));

                // Mid-fade-out plate still updates text live before reaching hidden state.
                director.ShowSpeaker(SpeakerCrestKind.MineCamp);
                director.StepPlate(0.25f, 320f);
                director.HideSpeaker();
                director.StepPlate(0.01f, 320f);
                Assert.That(director.IsPlateVisible, Is.True);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.SpeakerLabelText, Is.EqualTo("Camp Steward"));
                Assert.That(director.RoleLabelText, Is.EqualTo("Mine Camp"));

                // Hidden plate stays hidden after fade-out across locale switches.
                director.StepPlate(0.25f, 320f);
                Assert.That(director.IsPlateVisible, Is.False);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.IsPlateVisible, Is.False);

                // Cleanup unsubscribes safely, and re-showing re-subscribes for live updates.
                director.ShowSpeaker(SpeakerCrestKind.HarborWatch);
                director.CleanupVisuals();
                Assert.That(director.IsPlateVisible, Is.False);
                Assert.That(director.PlateCanvas, Is.Null);
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));

                director.ShowSpeaker(SpeakerCrestKind.Archivist);
                Assert.That(director.SpeakerLabelText, Is.EqualTo("档案书记"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.SpeakerLabelText, Is.EqualTo("Harbor Archivist"));
                Assert.That(director.RoleLabelText, Is.EqualTo("Harbor Archive"));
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
