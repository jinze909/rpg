using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// RC-03 ("白矶岛的多数") by sea: on the M09 day in Linchao the
    /// short-haul boat for Baiji Island waits below the quay steps while the
    /// case is open. The player boards, crosses, walks the pier to Chairman
    /// Luo's rota board, works the case there and reads its ending before
    /// sailing back to the same steps. Only the case's own facts are written.
    /// </summary>
    public sealed class RC03BaijiVoyageTests
    {
        private static Dictionary<string, int> SeedM09Day()
        {
            Dictionary<string, int> values = M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true);
            Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
            Assert.That(M08FirstWorldNoticeFacts.TryRecord(true, read, (k, v) => values[k] = v), Is.True);
            return values;
        }

        [Test]
        public void TheBoatIsOfferedOnlyWhileTheCaseIsOpen()
        {
            Assert.That(RC03BaijiVoyage.Offered(M08LinchaoNightTownTests.Reader(
                M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: true))), Is.False,
                "Before the notice lists the cases there is no boat.");
            Dictionary<string, int> values = SeedM09Day();
            Func<string, int> read = M08LinchaoNightTownTests.Reader(values);
            Assert.That(RC03BaijiVoyage.Offered(read), Is.True);
            values[RC03BaijiMineFacts.ResolutionKey] = (int)RC03Resolution.StayOneYearByConsent;
            Assert.That(RC03BaijiVoyage.Offered(read), Is.False, "A settled case has no boat.");
        }

        [Test]
        public void TheRotaBoardIsReachableOnFootFromThePier()
        {
            var place = new RpgBaijiIslandPlace(() => RC03BaijiVoyage.BoardGoalKey);
            var start = new Vector2Int(Mathf.FloorToInt(place.Start.x), Mathf.FloorToInt(place.Start.y));
            Assert.That(RedSaltHarborMapLayout.IsWalkable(place.Tile(start.x, start.y)), Is.True,
                "The player steps off the boat onto the pier.");
            var seen = new HashSet<Vector2Int> { start };
            var open = new Queue<Vector2Int>();
            open.Enqueue(start);
            while (open.Count > 0)
            {
                Vector2Int at = open.Dequeue();
                foreach (Vector2Int step in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                {
                    Vector2Int next = at + step;
                    if (next.x < 0 || next.y < 0 || next.x >= place.Width || next.y >= place.Height ||
                        seen.Contains(next) || !RedSaltHarborMapLayout.IsWalkable(place.Tile(next.x, next.y)))
                        continue;
                    seen.Add(next);
                    open.Enqueue(next);
                }
            }
            foreach (RpgMapTriggerAnchor stop in place.Stops)
            {
                var center = new Vector2(stop.Tile.x + 0.5f, stop.Tile.y + 0.5f);
                bool reached = false;
                foreach (Vector2Int cell in seen)
                    reached |= (new Vector2(cell.x + 0.5f, cell.y + 0.5f) - center).sqrMagnitude <=
                        stop.RadiusTiles * stop.RadiusTiles;
                Assert.That(reached, Is.True, stop.Id + " can be stood at.");
            }
        }

        [UnityTest]
        public IEnumerator TheBoatFromTheQuayStepsSettlesTheCaseOnBaijiIsland()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            // Lambdas' closures created before the reload would be lost:
            // the voyage runs in its own iterator.
            yield return RunVoyage();
            yield return new ExitPlayMode();
        }

        private static IEnumerator RunVoyage()
        {
            float typing = RpgDialoguePager.CharactersPerSecond;
            RpgDialoguePager.CharactersPerSecond = 0f;
            var input = new InputTestFixture();
            var owner = new GameObject("RC03 Baiji voyage");
            string language = RpgUiLocalization.Language;
            M06MineCampSceneHost host = null;
            input.Setup();
            try
            {
                InputSystem.AddDevice<Gamepad>();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Dictionary<string, int> facts = SeedM09Day();
                Func<string, int> read = M08LinchaoNightTownTests.Reader(facts);
                var written = new List<string>();
                bool recording = false;
                Action<string, int> write = (key, value) =>
                {
                    if (recording) written.Add(key);
                    facts[key] = value;
                };
                Assert.That(M06MineCampSceneHost.TryCreateResume(owner.transform,
                    ReturnStoryResumePoint.CampaignEntry, read, write, () => { }, out host), Is.True);
                yield return Frames(host, 2);

                M08LinchaoNightTown town = host.ActiveNightTown;
                Assert.That(town, Is.Not.Null);
                Assert.That(town.IsAfterNotice, Is.True);
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.BaijiBoatSpot), Is.True,
                    "The boat waits below the quay steps on the M09 day.");
                recording = true;
                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.BaijiBoatSpot), Is.True);
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                yield return Frames(host, 2);

                RC03BaijiVoyage voyage = host.ActiveBaijiVoyage;
                Assert.That(voyage, Is.Not.Null, "Going down the steps offers the boat.");
                RpgStoryChoiceCardView boat = voyage.ActiveCard;
                Assert.That(boat, Is.Not.Null);
                Assert.That(boat.Body.text.Replace("\n", ""), Does.Contain("白矶"));
                boat.LayoutForViewportAspect(16f / 9f);
                RpgFrameCapture.CaptureOverlayCanvasAt(boat.Canvas, "rc03-baiji-boat-card-zh-960x540", 960, 540);
                AssertShortPortraitChoices(boat, null, "rc03-baiji-boat-card");

                // Not yet: back to the walk, the boat still there.
                boat.Choice(1).onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(host.ActiveBaijiVoyage, Is.Null);
                Assert.That(host.ActiveNightTown, Is.SameAs(town));
                Assert.That(town.IsWalking, Is.True);
                Assert.That(town.Walk.HasSpot(M08LinchaoNightTown.BaijiBoatSpot), Is.True);

                Assert.That(town.Walk.PlaceAtSpot(M08LinchaoNightTown.BaijiBoatSpot), Is.True);
                Assert.That(town.Walk.TryArriveAtSpot(), Is.True);
                yield return Frames(host, 2);
                voyage = host.ActiveBaijiVoyage;
                Assert.That(voyage, Is.Not.Null);
                voyage.ActiveCard.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);

                Assert.That(voyage.Boarded, Is.True);
                Assert.That(host.ActiveNightTown, Is.Null, "Boarding lets the town go.");
                RpgStoryChoiceCardView crossing = voyage.ActiveCard;
                Assert.That(crossing, Is.Not.Null);
                Assert.That(voyage.CrossingSea, Is.Not.Null, "The crossing is read on the sea.");
                crossing.LayoutForViewportAspect(16f / 9f);
                RpgFrameCapture.CaptureOverlayCanvasAt(crossing.Canvas, "rc03-baiji-crossing-zh-960x540", 960, 540);
                AssertShortPortraitChoices(crossing, null, "rc03-baiji-crossing");
                crossing.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);

                Assert.That(voyage.Ashore, Is.True);
                RpgMapPlayModeController map = voyage.Map;
                RpgCampaignRoute island = voyage.Island;
                RpgCampaignMapHud hud = island.Hud;
                hud.LayoutForViewportAspect(16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(hud.Canvas, "rc03-baiji-pier-zh-960x540", 960, 540);
                Assert.That(written, Is.Empty, "The boat and the crossing write nothing.");

                // Up the pier to Chairman Luo's rota board.
                yield return WalkTo(host, map, () => island.StopHere == RC03BaijiVoyage.BoardStop,
                    new Vector2(12.5f, 11.5f));
                Assert.That(hud.InvestigateButton.isActiveAndEnabled, Is.True);
                hud.InvestigateButton.onClick.Invoke();
                yield return Frames(host, 1);
                RC03BaijiMineView view = voyage.ActiveCase;
                Assert.That(view, Is.Not.Null, "The rota board opens the case.");
                Canvas caseCanvas = view.Body.GetComponentInParent<Canvas>();
                hud.LayoutCaseForViewportAspect(view, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(caseCanvas, "rc03-baiji-rota-board-zh-960x540", 960, 540);

                // Each visit and step is read to its last page before the
                // next choice can be pressed, as a player would.
                yield return ClickWhenReady(host, view.Pager, () => view.CanteenVisitButton);
                yield return ClickWhenReady(host, view.Pager, () => view.PumpRoomVisitButton);
                yield return ClickWhenReady(host, view.Pager, () => view.CharterTalksButton);
                yield return ClickWhenReady(host, view.Pager, () => view.VerifyDiagramButton);
                yield return ClickWhenReady(host, view.Pager, () => view.SecureTrainingButton);
                yield return ClickWhenReady(host, view.Pager, () => view.AmendCharterButton);
                yield return Frames(host, 2);

                Assert.That(voyage.IsSettled, Is.True);
                Assert.That(voyage.ActiveCase, Is.Null);
                RpgStoryChoiceCardView ending = voyage.ActiveCard;
                Assert.That(ending, Is.Not.Null, "The ending is read before sailing home.");
                Assert.That(ending.Body.text.Replace("\n", ""), Does.Contain("罗会长的笔迹"));
                hud.LayoutCaseForViewportAspect(ending, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(ending.Canvas, "rc03-baiji-ending-zh-960x540", 960, 540);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                hud.LayoutCaseForViewportAspect(ending, 16f / 9f);
                hud.WorldCamera.Render();
                RpgFrameCapture.CaptureOverlayCanvasAt(ending.Canvas, "rc03-baiji-ending-en-960x540", 960, 540);
                Canvas.ForceUpdateCanvases();
                Assert.That(ending.Body.preferredHeight,
                    Is.LessThanOrEqualTo(ending.Body.rectTransform.rect.height + 0.5f),
                    "The English ending shows its last line.");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                AssertShortPortraitChoices(ending, hud, "rc03-baiji-ending");

                Assert.That(RC03BaijiMineFacts.TryRead(read, out RC03BaijiMineRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True);
                Assert.That(saved.Value.Resolution, Is.EqualTo(RC03Resolution.AmendCharterWithSuccessors));
                Assert.That(written, Is.Not.Empty);
                foreach (string key in written)
                    Assert.That(key, Does.StartWith("rpg.story.rc03."), "Only RC-03's own facts are written.");

                ending.Choice(0).onClick.Invoke();
                yield return Frames(host, 2);
                Assert.That(voyage.ActiveCard, Is.Null);
                Assert.That(hud.ReturnButton.GetComponentInChildren<UnityEngine.UI.Text>().text, Does.Contain("临潮"));
                hud.ReturnButton.onClick.Invoke();
                yield return Frames(host, 2);

                Assert.That(host.ActiveBaijiVoyage, Is.Null);
                M08LinchaoNightTown back = host.ActiveNightTown;
                Assert.That(back, Is.Not.Null, "The boat comes back to the Linchao quay.");
                Assert.That(back.IsWalking, Is.True);
                Assert.That(back.Walk.HasSpot(M08LinchaoNightTown.BaijiBoatSpot), Is.False,
                    "The case is settled: no boat waits any more.");
                Assert.That(back.Walk.HasSpot(M08LinchaoNightTown.QiQueSpot), Is.True,
                    "The day goes on to Qi Que's table.");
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

        // Read the pager to its last page, wait for the held choice to fade
        // in, then press it: the clicks a player makes, without timing guesses.
        private static IEnumerator ClickWhenReady(M06MineCampSceneHost host, RpgDialoguePager pager,
            Func<UnityEngine.UI.Button> button)
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < deadline)
            {
                UnityEngine.UI.Button target = button();
                if (pager != null)
                {
                    pager.RevealPage();
                    if (pager.HasMorePages)
                    {
                        pager.NextButton.onClick.Invoke();
                        yield return Frames(host, 1);
                        continue;
                    }
                }
                if (target != null && target.IsActive() && target.IsInteractable())
                    break;
                yield return Frames(host, 1);
            }
            UnityEngine.UI.Button ready = button();
            Assert.That(ready != null && ready.IsActive() && ready.IsInteractable(), Is.True,
                "The choice " + (ready != null ? ready.name : "(none)") + " never became pressable.");
            ready.onClick.Invoke();
            yield return Frames(host, 1);
        }

        // Walk the island's real tiles toward a point: up the pier (x 9.5)
        // to the quay first, then along it, until done or the walk stalls.
        private static IEnumerator WalkTo(M06MineCampSceneHost host, RpgMapPlayModeController map,
            Func<bool> done, Vector2 target)
        {
            const float dt = 1f / 30f;
            RpgCampaignRoute route = map.CampaignRoute;
            for (int leg = 0; leg < 2 && !done(); leg++)
            {
                for (int i = 0; i < 600 && !done(); i++)
                {
                    Vector2 at = route.Position;
                    Vector2 goal = leg == 0 ? new Vector2(at.x, target.y) : target;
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
