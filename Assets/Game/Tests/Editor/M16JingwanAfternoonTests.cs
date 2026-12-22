using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// M16 route C (SCENE_SCRIPT_M16 一): after the roll call the player can
    /// take the boat to Jingwan instead of staying in Linchao. The crossing
    /// comes first (another afternoon), the counting house and the new
    /// street are walked on the real Jingwan quay, and the evening there
    /// saves M16 with the Jingwan quay as the standing spot: Shen Li is in
    /// Linchao, so she says no closing line.
    /// </summary>
    public sealed class M16JingwanAfternoonTests
    {
        [Test]
        public void TakingTheBoatIsNeverAlsoTheLinchaoAfternoon()
        {
            var facts = ReturnFinaleFlowHostTests.SeedThroughBanquet(M15ShenFuturePlan.OpenWorkshopTogether);
            Func<string, int> read = ReturnFinaleFlowHostTests.Reader(facts);
            Assert.That(M16AfternoonArrival.TryBegin(read, out M16AfternoonArrival visit), Is.True);
            using (visit)
            {
                Assert.That(visit.TryTakeBoatToJingwan(), Is.True);
                Assert.That(visit.AtJingwanAfternoon, Is.True);
                Assert.That(visit.AtLinchaoAfternoon, Is.False);
                Assert.That(visit.TryStepOutside(), Is.False, "One afternoon, one place.");
                Assert.That(visit.TryTakeBoatToJingwan(), Is.False);
            }
            Assert.That(M16AfternoonArrival.TryBegin(read, out M16AfternoonArrival other), Is.True);
            using (other)
            {
                Assert.That(other.TryStepOutside(), Is.True);
                Assert.That(other.TryTakeBoatToJingwan(), Is.False);
            }
        }

        [Test]
        public void TheJingwanQuayRecordKeepsShenLisWillingnessButNotHerLine()
        {
            var record = new M16EpilogueRecord(M16WalkStops.None, M16DeliveredLettersFlags.None, false,
                M16StandingSpot.JingwanQuay, true, M16RespectAgencyTone.RespectedOthersChoices);
            Assert.That(record.ShenLiSpokeClosingLine, Is.False);
            var linchao = new M16EpilogueRecord(M16WalkStops.None, M16DeliveredLettersFlags.None, false,
                M16StandingSpot.MemorialSteleSunset, true, M16RespectAgencyTone.RespectedOthersChoices);
            Assert.That(linchao.ShenLiSpokeClosingLine, Is.True);
        }

        [Test]
        public void TheJingwanQuayShowsWhoTheSavePutsThere()
        {
            RpgPixelArtManifest art = RpgPixelArtManifest.LoadDefault();
            Assert.That(art, Is.Not.Null);

            // No RC-02 or ST-05 record: neither Shi Leng nor the old woman,
            // Cheng Wu at home; nobody who is in Linchao a year on.
            string[] none = QuayCast(new Dictionary<string, int>(), art);
            Assert.That(none, Has.No.Member("Shi Leng").And.No.Member("Shi Leng at the shack")
                .And.No.Member("Old woman"));
            Assert.That(none, Has.Member("Cheng Wu").And.Member("Yu He").And.Member("Registry clerk"));
            Assert.That(none, Has.No.Member("Ruiya").And.No.Member("Yi Lei").And.No.Member("Yi Lei at the window")
                .And.No.Member("Qi Que"));

            foreach (RC02Resolution kept in new[] { RC02Resolution.AdoptAsShiLeng, RC02Resolution.AllowByException })
            {
                string[] cast = QuayCast(WithRC02(kept), art);
                Assert.That(cast, Has.Member("Shi Leng at the shack"), kept.ToString());
                Assert.That(cast, Has.No.Member("Shi Leng").And.No.Member("Old woman"), kept.ToString());
            }
            string[] exposed = QuayCast(WithRC02(RC02Resolution.ExposeImpostor), art);
            Assert.That(exposed, Has.Member("Old woman"));
            Assert.That(exposed, Has.No.Member("Shi Leng").And.No.Member("Shi Leng at the shack"));

            Assert.That(QuayCast(WithST05(ST05ChengAssignment.AcceptOutsideSurvey), art), Has.No.Member("Cheng Wu"));
            Assert.That(QuayCast(WithST05(ST05ChengAssignment.StayLocal), art), Has.Member("Cheng Wu"));
        }

        // Builds the M16 quay from saved facts and lists who stands there;
        // building it must not write or change a fact.
        private static string[] QuayCast(Dictionary<string, int> facts, RpgPixelArtManifest art)
        {
            var before = new Dictionary<string, int>(facts);
            Func<string, int> read = key => facts.TryGetValue(key, out int value) ? value : 0;
            string[] shown = M16JingwanAfternoon.Place(read).Cast(art)
                .Where(f => f.Shown == null || f.Shown()).Select(f => f.Name).ToArray();
            Assert.That(facts, Is.EqualTo(before), "The M16 quay only reads the save.");
            return shown;
        }

        private static Dictionary<string, int> WithRC02(RC02Resolution resolution)
        {
            var facts = new Dictionary<string, int>();
            RC05ThirdSquadViewHostTests.SeedM08RosterCasesAvailable(facts);
            Func<string, int> read = key => facts.TryGetValue(key, out int value) ? value : 0;
            bool adopt = resolution == RC02Resolution.AdoptAsShiLeng;
            Assert.That(RC02ZhengYuanFacts.TryRecord(new RC02ZhengYuanRecord(
                RC02IntakeChecks.All, true, resolution,
                motherCalledShiLeng: adopt, shiLengConsented: adopt,
                realZhengYuanFound: false), read, (key, value) => facts[key] = value), Is.True);
            return facts;
        }

        private static Dictionary<string, int> WithST05(ST05ChengAssignment assignment)
        {
            var facts = new Dictionary<string, int>();
            Func<string, int> read = key => facts.TryGetValue(key, out int value) ? value : 0;
            Action<string, int> write = (key, value) => facts[key] = value;
            Assert.That(ST05TwoDoorsFacts.TryRecordHome(new ST05HouseholdRecord(
                ST05BedResolution.ConvertBedToCourtyardBenches,
                ST05HomeArrangement.KeepTwoDoorsAndCourtyardTable, false), read, write), Is.True);
            Assert.That(ST05TwoDoorsFacts.TryRecordAssignment(assignment, read, write), Is.True);
            return facts;
        }

        [UnityTest]
        public IEnumerator TakingTheBoatSpendsTheAfternoonOnTheJingwanQuay()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            // Lambdas' closures created before the reload would be lost:
            // the walk runs in its own iterator.
            yield return RunJingwanAfternoon();
            yield return new ExitPlayMode();
        }

        private static IEnumerator RunJingwanAfternoon()
        {
            float typing = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 0f;
            var input = new InputTestFixture();
            var owner = new GameObject("M16 Jingwan afternoon");
            string language = RpgUiLocalization.Language;
            M06MineCampSceneHost host = null;
            input.Setup();
            try
            {
                InputSystem.AddDevice<Gamepad>();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var facts = ReturnFinaleFlowHostTests.SeedThroughBanquet(M15ShenFuturePlan.OpenWorkshopTogether);
                Func<string, int> read = ReturnFinaleFlowHostTests.Reader(facts);
                var written = new List<string>();
                Action<string, int> write = (key, value) =>
                {
                    written.Add(key);
                    facts[key] = value;
                };
                Assert.That(M06MineCampSceneHost.TryCreateResume(owner.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out host), Is.True);
                yield return Frames(host, 2);

                RpgStoryChoiceCardView card = host.ActiveAfternoonCard;
                Assert.That(card, Is.Not.Null);
                Assert.That(card.Choice(1).gameObject.activeSelf, Is.True, "Jingwan is the second way to spend it.");
                Assert.That(card.Choice(1).GetComponentInChildren<UnityEngine.UI.Text>().text, Does.Contain("镜湾"));
                card.LayoutForViewportAspect(16f / 9f);
                RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, "m16-afternoon-card-two-ways-zh-960x540", 960, 540);
                card.Choice(1).onClick.Invoke();
                yield return Frames(host, 2);

                M16JingwanAfternoon trip = host.ActiveJingwanAfternoon;
                Assert.That(trip, Is.Not.Null, "Taking the boat starts the crossing.");
                Assert.That(host.ActiveAfternoonCard, Is.Null);
                Assert.That(host.ActiveCampaignEntry.CommandHub.FinaleHub.ActiveM16Host, Is.Null,
                    "The Linchao afternoon does not open.");
                RpgStoryChoiceCardView crossing = trip.ActiveCard;
                Assert.That(crossing, Is.Not.Null);
                Assert.That(crossing.Body.text.Replace("\n", ""), Does.Contain("另一个下午"));
                Assert.That(trip.CrossingSea, Is.Not.Null, "The crossing is read on the sea.");
                crossing.LayoutForViewportAspect(16f / 9f);
                RpgFrameCapture.CaptureOverlayCanvasAt(crossing.Canvas, "m16-jingwan-crossing-zh-960x540", 960, 540);
                AssertShortPortraitChoices(crossing, null, "m16-jingwan-crossing");
                Assert.That(written, Is.Empty, "Taking the boat writes nothing.");
                crossing.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);

                Assert.That(trip.OnQuay, Is.True);
                RpgMapPlayModeController map = trip.Map;
                RpgCampaignRoute quay = trip.Quay;
                RpgCampaignMapHud hud = quay.Hud;
                hud.LayoutForViewportAspect(16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(hud.Canvas, "m16-jingwan-quay-zh-960x540", 960, 540);

                // The counting house: the lists, no invented names.
                yield return WalkTo(host, map, () => quay.StopHere == M16JingwanAfternoon.CountingHouseStop,
                    new Vector2(15.5f, 18.5f));
                Assert.That(hud.InvestigateButton.isActiveAndEnabled, Is.True);
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                RpgStoryChoiceCardView counting = trip.ActiveCard;
                Assert.That(counting, Is.Not.Null);
                Assert.That(counting.Body.text.Replace("\n", ""), Does.Contain("船债"));
                hud.LayoutCaseForViewportAspect(counting, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(counting.Canvas, "m16-jingwan-counting-house-zh-960x540", 960, 540);
                hud.LayoutCaseForViewportAspect(counting, 320f / 800f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(counting.Canvas, "m16-jingwan-counting-house-zh-320x800", 320, 800);
                AssertShortPortraitChoices(counting, hud, "m16-jingwan-counting-house");
                counting.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(trip.CountingHouseVisited, Is.True);

                // The new street at the old warehouse.
                yield return WalkTo(host, map, () => quay.StopHere == M16JingwanAfternoon.NewStreetStop,
                    new Vector2(43.5f, 18.5f));
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                RpgStoryChoiceCardView street = trip.ActiveCard;
                Assert.That(street, Is.Not.Null);
                Assert.That(street.Body.text.Replace("\n", ""), Does.Contain("工钱"));
                street.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(written, Is.Empty, "Walking the quay writes nothing.");

                // Evening: one more look is allowed, then stand until dark.
                Assert.That(hud.ReturnButton.GetComponentInChildren<UnityEngine.UI.Text>().text, Does.Contain("傍晚"));
                hud.ReturnButton.onClick.Invoke();
                yield return Frames(host, 1);
                RpgStoryChoiceCardView evening = trip.ActiveCard;
                Assert.That(evening, Is.Not.Null);
                evening.Choice(1).onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(trip.ActiveCard, Is.Null, "Walk a little more goes back to the quay.");
                Assert.That(written, Is.Empty);
                hud.ReturnButton.onClick.Invoke();
                yield return Frames(host, 1);
                evening = trip.ActiveCard;
                hud.LayoutCaseForViewportAspect(evening, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(evening.Canvas, "m16-jingwan-evening-zh-960x540", 960, 540);
                AssertShortPortraitChoices(evening, hud, "m16-jingwan-evening");
                evening.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);

                Assert.That(trip.Ended, Is.True);
                Assert.That(evening.Body.text.Replace("\n", ""), Does.Contain("全剧终"));
                Assert.That(evening.Body.text, Does.Not.Contain("椅子给你留着"),
                    "Shen Li is in Linchao: no closing line from her.");
                hud.LayoutCaseForViewportAspect(evening, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(evening.Canvas, "m16-jingwan-ending-zh-960x540", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                hud.LayoutCaseForViewportAspect(evening, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(evening.Canvas, "m16-jingwan-ending-en-960x540", 960, 540);
                Canvas.ForceUpdateCanvases();
                Assert.That(evening.Body.preferredHeight,
                    Is.LessThanOrEqualTo(evening.Body.rectTransform.rect.height + 0.5f),
                    "The English last page shows its last line.");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);

                Assert.That(M16EpilogueFacts.TryRead(read, out M16EpilogueRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.StandingSpot, Is.EqualTo(M16StandingSpot.JingwanQuay));
                Assert.That(saved.Value.ShenLiSpokeClosingLine, Is.False);
                Assert.That(saved.Value.StopsVisited, Is.EqualTo(M16WalkStops.None));
                Assert.That(saved.Value.LettersReadMask, Is.EqualTo(M16DeliveredLettersFlags.None));
                foreach (string key in written)
                    Assert.That(key, Does.StartWith("rpg.story.m16."), "Only M16's own facts are written.");
                Assert.That(host.ActiveCampaignEntry.CommandHub.FinaleHub.EvaluateNextStage(),
                    Is.EqualTo(ReturnFinaleStage.Completed));

                // The closing page stays up until it is closed.
                Assert.That(host.ActiveJingwanAfternoon, Is.SameAs(trip));
                evening.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(host.ActiveJingwanAfternoon, Is.Null);
                Assert.That(host.ActiveAfternoonCard, Is.Null, "The afternoon is spent.");
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.Destroy(owner);
                RpgUiLocalization.SetLanguage(language);
                RpgDialoguePager.CharactersPerSecond = typing;
                input.TearDown();
            }
        }

        private static void AssertShortPortraitChoices(RpgStoryChoiceCardView card, RpgCampaignMapHud hud, string stage)
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                const float aspect = 320f / 568f;
                float pixelsPerUnit = 320f / RpgUiTheme.LogicalCanvasSize(aspect).x;
                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    if (hud != null)
                        hud.LayoutCaseForViewportAspect(card, aspect);
                    else
                        card.LayoutForViewportAspect(aspect);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(card.Body.preferredHeight,
                        Is.LessThanOrEqualTo(card.Body.rectTransform.rect.height + 0.5f),
                        $"{stage} ({lang}) body must not clip at 320x568.");
                    float previousBottom = float.PositiveInfinity;
                    for (int i = 0; i < card.ChoiceCount; i++)
                    {
                        UnityEngine.UI.Button choice = card.Choice(i);
                        Assert.That(choice.gameObject.activeInHierarchy && choice.IsInteractable(), Is.True,
                            $"{stage} ({lang}) choice {i} must be active and interactable.");
                        var rect = (RectTransform)choice.transform;
                        Assert.That(rect.rect.height * pixelsPerUnit, Is.GreaterThanOrEqualTo(44f - 0.01f),
                            $"{stage} ({lang}) choice {i} must meet the 44px portrait target floor.");
                        float top = rect.anchoredPosition.y + rect.rect.height * 0.5f;
                        Assert.That(top, Is.LessThan(previousBottom),
                            $"{stage} ({lang}) choice targets must not overlap.");
                        previousBottom = rect.anchoredPosition.y - rect.rect.height * 0.5f;
                        UnityEngine.UI.Text label = choice.GetComponentInChildren<UnityEngine.UI.Text>();
                        Assert.That(label, Is.Not.Null);
                        Assert.That(label.text, Is.Not.Empty);
                        Assert.That(label.preferredHeight,
                            Is.LessThanOrEqualTo(label.rectTransform.rect.height + 0.5f),
                            $"{stage} ({lang}) choice {i} label must fit inside its button.");
                    }
                    string suffix = lang == RpgUiLocalization.Chinese ? "zh" : "en";
                    hud?.WorldCamera.Render();
                    RpgFrameCapture.CaptureOverlayCanvasAt(card.Canvas, $"{stage}-{suffix}-320x568", 320, 568);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
            }
        }

        private static IEnumerator Frames(M06MineCampSceneHost host, int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
                if (host != null && !host.IsDisposed)
                    host.Tick(Time.unscaledDeltaTime);
            }
        }

        // Walk the quay's real tiles toward a point: along the cobbled lane
        // (y 14.5) first, then across, until done or the walk stalls.
        private static IEnumerator WalkTo(M06MineCampSceneHost host, RpgMapPlayModeController map,
            Func<bool> done, Vector2 target)
        {
            const float dt = 1f / 30f;
            RpgCampaignRoute route = map.CampaignRoute;
            for (int leg = 0; leg < 3 && !done(); leg++)
            {
                for (int i = 0; i < 600 && !done(); i++)
                {
                    Vector2 at = route.Position;
                    Vector2 goal = leg == 0 ? new Vector2(at.x, 14.5f)
                        : leg == 1 ? new Vector2(target.x, 14.5f) : target;
                    Vector2 delta = goal - at;
                    if (delta.magnitude < 0.2f)
                        break;
                    map.ProcessInputFrame(new RpgMapInputFrame { Move = delta.normalized }, dt);
                }
                yield return Frames(host, 1);
            }
            Assert.That(done(), Is.True, $"Walking toward {target} stopped at {route.Position}.");
        }
    }
}
