using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M07RollCallChoiceAndRosterTests
    {
        private static M07ExtractionNightSession AtDockRollCall(M06RescuePlan plan)
        {
            var session = new M07ExtractionNightSession(new M06ReunionRecord(
                plan, reportedUsableCapacity: true,
                letterDelivery: M06LetterDeliveryOutcome.NotCarried,
                retaliationHistoryHeard: true));
            session.ExecuteRoute(blockedInField: false, boardedFirstBatchCount: 4);
            session.AdvanceTunnelOpening();
            session.ResolveRusConfrontation(M07RusFate.Fled, M07LedgerState.Preserved);
            session.AdvanceReturnLettersCheck();
            Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
            return session;
        }

        private static M07ExtractionNightView OpenView(
            Transform parent, M06RescuePlan plan, bool taoJiAtGangway,
            M07YidaChoice defaultYidaChoice = M07YidaChoice.HandToInspector)
        {
            return new M07ExtractionNightView(
                parent, AtDockRollCall(plan), (liang, yida) => { },
                defaultYidaChoice: defaultYidaChoice,
                taoJiRescuedInScene: () => taoJiAtGangway);
        }

        [Test]
        public void RollCallNamesOulinAndSeventyTwoButCallsTaoJiOnlyWhenSheReachesTheGangway()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var root = new GameObject("M07 roll-call roster regression");
            try
            {
                foreach (string language in new[]
                {
                    RpgUiLocalization.English,
                    RpgUiLocalization.Chinese
                })
                {
                    RpgUiLocalization.SetLanguage(language);
                    bool chinese = language == RpgUiLocalization.Chinese;
                    M07ExtractionNightView absent = OpenView(
                        root.transform, M06RescuePlan.CargoCover, taoJiAtGangway: false);
                    try
                    {
                        string text = absent.Body.text;
                        StringAssert.Contains(chinese ? "欧林" : "Oulin", text);
                        StringAssert.Contains(chinese ? "七十二" : "Seventy-two", text);
                        StringAssert.DoesNotContain(chinese ? "沈砾：“陶霁。”" : "Shen Li: \"Tao Ji.\"", text);
                        StringAssert.DoesNotContain(chinese ? "陶霁：“在。”" : "Tao Ji: \"Here.\"", text);
                    }
                    finally { absent.Dispose(); }

                    M07ExtractionNightView present = OpenView(
                        root.transform, M06RescuePlan.CargoCover, taoJiAtGangway: true);
                    try
                    {
                        string text = present.Body.text;
                        StringAssert.Contains(chinese ? "沈砾：“陶霁。”" : "Shen Li: \"Tao Ji.\"", text);
                        StringAssert.Contains(chinese ? "陶霁：“在。”" : "Tao Ji: \"Here.\"", text);
                    }
                    finally { present.Dispose(); }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void YidaChoiceCyclesOnlyThroughOptionsSupportedByTheExecutedRoute()
        {
            var root = new GameObject("M07 Yida choice regression");
            M07ExtractionNightView official = null;
            M07ExtractionNightView cargo = null;
            try
            {
                official = OpenView(root.transform, M06RescuePlan.OfficialHandover,
                    taoJiAtGangway: false, defaultYidaChoice: M07YidaChoice.TakeAlong);
                Assert.That(official.CanHandYidaToInspector, Is.True);
                Assert.That(official.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong));
                official.YidaChoiceButton.onClick.Invoke();
                Assert.That(official.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.HandToInspector));
                official.YidaChoiceButton.onClick.Invoke();
                Assert.That(official.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.LeaveBehind));
                official.YidaChoiceButton.onClick.Invoke();
                Assert.That(official.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong));

                cargo = OpenView(root.transform, M06RescuePlan.CargoCover,
                    taoJiAtGangway: false, defaultYidaChoice: M07YidaChoice.HandToInspector);
                Assert.That(cargo.CanHandYidaToInspector, Is.False);
                Assert.That(cargo.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong),
                    "A non-inspector route must not retain an unavailable handover choice.");
                cargo.YidaChoiceButton.onClick.Invoke();
                Assert.That(cargo.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.LeaveBehind));
                cargo.YidaChoiceButton.onClick.Invoke();
                Assert.That(cargo.SelectedYidaChoice, Is.EqualTo(M07YidaChoice.TakeAlong));
            }
            finally
            {
                official?.Dispose();
                cargo?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
