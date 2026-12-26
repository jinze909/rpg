using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GamingIsLove.Makinom;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Plays the second half of the story, from the title's Continue after the
    /// voyage home (M07) through the workshop, the berth table, Jingwan and
    /// Huilan to the end of the epilogue (M16) and back to the title, with a
    /// gamepad only. The save is the one a player has after M07; every scene
    /// input after that comes from the live campaign, none is stubbed.
    /// It explores like a curious player: on a walk it goes to the place it
    /// has visited least, and on a screen it has already answered once it
    /// moves down to the next option. A frame "playthrough-m08-m16-*" is
    /// captured at each new screen. The run fails with what is on screen and
    /// what has focus when the player could not get on.
    /// </summary>
    public sealed class PlaythroughM08ToM16Tests
    {
        private const float StallSeconds = 45f;
        private const float RunSeconds = 1500f;
        private const int MaxFrames = 150;
        private const string Prefix = "playthrough-m08-m16-";

        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo RouteWalker = typeof(RpgCampaignRoute).GetField("walker", Private);
        private static readonly FieldInfo RouteAnchors = typeof(RpgCampaignRoute).GetField("routeAnchors", Private);
        private static readonly FieldInfo RoutePlace = typeof(RpgCampaignRoute).GetField("place", Private);
        private static readonly MethodInfo Footprint =
            typeof(RpgLargeMapExplorerController).GetMethod("IsPositionWalkable", Private);

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator AControllerPlayerContinuesAfterTheVoyageHomeAndFinishesTheStory()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            // Locals that lambdas capture must be created after the reload.
            yield return Play();
            yield return new ExitPlayMode();
        }

        private static IEnumerator Play()
        {
            Assert.That(RouteWalker, Is.Not.Null);
            Assert.That(RouteAnchors, Is.Not.Null);
            Assert.That(RoutePlace, Is.Not.Null);
            Assert.That(Footprint, Is.Not.Null);
            InputTestFixture input = new InputTestFixture();
            input.Setup();
            string language = RpgUiLocalization.Language;
            float typing = RpgDialoguePager.CharactersPerSecond;
            RpgStorySaveIsolation.Begin();
            RpgStorySaveIsolation.ClearTestSaves();
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Gamepad pad = InputSystem.AddDevice<Gamepad>();
                var pilot = new RpgPlayPilot(input, pad);
                EditorSceneManager.LoadSceneInPlayMode("Assets/Game/Scenes/Bootstrap.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                RpgTitleEntrance title = null;
                float deadline = Time.realtimeSinceStartup + 30f;
                while ((title == null || !Maki.Initialized || Maki.Game?.Variables == null) &&
                       Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    title = Object.FindFirstObjectByType<RpgTitleEntrance>();
                }
                Assert.That(title, Is.Not.Null, "The title must load.");
                Assert.That(Maki.Initialized && Maki.Game?.Variables != null, Is.True, "Makinom must start.");

                foreach (KeyValuePair<string, int> fact in M08LinchaoNightTownTests.SeedAfterVoyage(payDeposit: false))
                    Maki.Game.Variables.Set(fact.Key, fact.Value);
                Assert.That(ReturnStoryResume.Evaluate(), Is.EqualTo(ReturnStoryResumePoint.CampaignEntry));
                deadline = Time.realtimeSinceStartup + 10f;
                while (title.ContinueButton == null && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(title.ContinueButton, Is.Not.Null, "The title offers Continue after M07.");
                EventSystem.current.SetSelectedGameObject(title.ContinueButton.gameObject);
                yield return pilot.TapA();
                deadline = Time.realtimeSinceStartup + 10f;
                while (title.CurrentResume == null && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(title.CurrentResume, Is.Not.Null, "A on Continue opens the story.");
                RpgDialoguePager.CharactersPerSecond = 0f;
                yield return PlayOn(title, pilot);
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = typing;
                RpgUiLocalization.SetLanguage(language);
                input.TearDown();
                RpgStorySaveIsolation.ClearTestSaves();
            }
        }

        private static IEnumerator PlayOn(RpgTitleEntrance title, RpgPlayPilot pilot)
        {
            // How often each place was walked to and each screen answered.
            var visits = new Dictionary<string, int>();
            var answers = new Dictionary<string, int>();
            string lastScreen = null, lastPage = null;
            float start = Time.realtimeSinceStartup;
            float lastChange = start;
            int frames = 0;
            while (title.CurrentResume != null)
            {
                if (Time.realtimeSinceStartup - start > RunSeconds)
                    Fail(pilot, "The story did not finish in " + RunSeconds + " s.");

                RpgStageWalk walk = RpgPlayPilot.ActiveStageWalk();
                RpgCampaignRoute route = walk == null ? ActiveRoute() : null;
                string screen = walk != null ? "walk " + walk.name + " | " + walk.ObjectiveText
                    : route != null ? "map " + Place(route).WorldName
                    : "ui " + RpgPlayPilot.Selected();
                string page = screen + "\n" + RpgPlayPilot.ScreenText(40);
                bool newPage = page != lastPage;
                if (newPage)
                {
                    lastPage = page;
                    lastChange = Time.realtimeSinceStartup;
                }
                else if (Time.realtimeSinceStartup - lastChange > StallSeconds)
                {
                    Fail(pilot, "The player could not get on for " + StallSeconds + " s.");
                }
                if (screen != lastScreen)
                {
                    lastScreen = screen;
                    pilot.Log.AppendLine((Time.realtimeSinceStartup - start).ToString("0") + "s " + screen);
                    Canvas canvas = walk != null ? walk.GetComponentInChildren<Canvas>() : RpgPlayPilot.FocusedCanvas();
                    // Turning a page inside one panel is not a new screen: a frame
                    // for its first page is enough, so the last chapters get theirs.
                    bool laterPage = screen.Contains("Trial label next") && !screen.Contains(" 1/");
                    if (canvas != null && !laterPage && frames < MaxFrames)
                        RpgFrameCapture.CaptureStoryCanvas(canvas,
                            Prefix + (frames++).ToString("000") + "-" + Slug(screen));
                }

                if (walk != null)
                {
                    string spot = walk.IsSpotWalk
                        ? LeastVisited(visits, walk.name, RpgPlayPilot.SpotKeys(walk)) : null;
                    if (walk.IsSpotWalk && spot == null)
                        Fail(pilot, "The walk has nowhere to go: " + walk.name);
                    if (spot != null)
                        pilot.Log.AppendLine("  walk to " + spot);
                    yield return pilot.WalkStage(walk, spot);
                    if (pilot.Problem != null)
                        Fail(pilot, pilot.Problem);
                    // Arriving counts as getting on, even back at the same goal.
                    lastPage = null;
                    yield return Wait(0.3f);
                    continue;
                }
                if (route != null)
                {
                    yield return PlayRoute(route, pilot, visits);
                    lastPage = null;
                    yield return Wait(0.3f);
                    continue;
                }

                // A screen met again gets the next option down, so that a
                // player who came back to a menu does not circle in it.
                if (newPage && RpgPlayPilot.FocusOnScreen())
                {
                    answers.TryGetValue(page, out int seen);
                    answers[page] = seen + 1;
                    for (int i = 0; i < seen % 4; i++)
                        yield return NextOption(pilot);
                }
                else if (!newPage && Time.realtimeSinceStartup - lastChange > 2f)
                {
                    yield return NextOption(pilot);
                }
                yield return pilot.TapA();
                yield return Wait(0.2f);
            }
            pilot.Log.AppendLine("Back at the title after " +
                (Time.realtimeSinceStartup - start).ToString("0") + " s.");
            Debug.Log("PLAYTHROUGH M08-M16\n" + pilot.Log);
            Assert.That(M16EpilogueFacts.TryRead(out M16EpilogueRecord? ending) && ending.HasValue, Is.True,
                "The story went back to the title before the epilogue was finished.\n" + pilot.Log);
        }

        // ---- the road, the Jingwan quay and the islands ----

        private static RpgCampaignRoute ActiveRoute()
        {
            if (!RpgInputAdapter.IsWorldMapContextActive)
                return null;
            foreach (RpgMapPlayModeController map in
                     Object.FindObjectsByType<RpgMapPlayModeController>(FindObjectsSortMode.None))
                if (map.isActiveAndEnabled && map.CampaignRoute != null)
                    return map.CampaignRoute;
            return null;
        }

        private static RpgCampaignPlace Place(RpgCampaignRoute route) => (RpgCampaignPlace)RoutePlace.GetValue(route);

        private static IEnumerator PlayRoute(RpgCampaignRoute route, RpgPlayPilot pilot, Dictionary<string, int> visits)
        {
            string name = Place(route).WorldName;
            var anchors = (RpgMapTriggerAnchor[])RouteAnchors.GetValue(route);
            // Two rounds of every stop, then Interact away from the stops
            // leaves. The quay is left through its hall instead.
            bool leaves = !anchors.Any(anchor => anchor.Id == M10JingwanArrival.HallStop);
            string stop = LeastVisited(visits, name, anchors.Select(anchor => anchor.Id).ToList());
            bool done = stop == null || leaves && visits[name + "/" + stop] > 2;
            var walker = (RpgLargeMapExplorerController)RouteWalker.GetValue(route);
            // The pilot steers in stage pixels; a tile is as many of them as
            // the stage walker covers while this one covers a tile.
            float scale = RpgStageWalk.WalkSpeed / walker.MoveSpeedTilesPerSecond;
            Func<Vector2, bool> walkable = p => (bool)Footprint.Invoke(walker, new object[] { p / scale });
            Func<bool> gone = () => !RpgInputAdapter.IsWorldMapContextActive;
            Vector2 goal;
            Func<bool> reached;
            if (done)
            {
                goal = AwayFromStops(walker, anchors, Place(route));
                reached = () => gone() || route.StopHere == null;
            }
            else
            {
                RpgMapTriggerAnchor anchor = anchors.First(candidate => candidate.Id == stop);
                goal = new Vector2(anchor.Tile.x + 0.5f, anchor.Tile.y + 0.5f);
                reached = () => gone() || route.StopHere == stop;
            }
            pilot.Log.AppendLine(done ? "  leave " + name : "  walk to " + stop);
            yield return pilot.WalkTo(name + " → " + (done ? "away from the stops" : stop),
                () => walker.Position * scale, walkable,
                new Rect(0f, 0f, Place(route).Width * scale, Place(route).Height * scale),
                0.5f * scale, goal * scale, reached);
            if (pilot.Problem != null)
                Fail(pilot, pilot.Problem);
            // At a stop a player presses A only when the prompt offers it;
            // anywhere else the same button is the way back.
            if (gone())
                yield break;
            if (done)
            {
                yield return pilot.TapA();
                yield return Wait(0.3f);
                if (!gone() && route.Hud != null && route.Hud.ReturnArmed)
                    yield return pilot.TapA();
            }
            else if (route.Hud.InvestigateButton.isActiveAndEnabled)
            {
                yield return pilot.TapA();
            }
            else
            {
                pilot.Log.AppendLine("  nothing offered at " + stop);
            }
        }

        // The nearest walkable tile that is outside every stop.
        private static Vector2 AwayFromStops(RpgLargeMapExplorerController walker,
            RpgMapTriggerAnchor[] anchors, RpgCampaignPlace place)
        {
            Vector2 best = walker.Position;
            float bestDistance = float.MaxValue;
            for (int x = 0; x < place.Width; x++)
            for (int y = 0; y < place.Height; y++)
            {
                var tile = new Vector2(x + 0.5f, y + 0.5f);
                float distance = (tile - walker.Position).sqrMagnitude;
                if (distance < bestDistance && (bool)Footprint.Invoke(walker, new object[] { tile }) &&
                    anchors.All(anchor => (tile - new Vector2(anchor.Tile.x + 0.5f, anchor.Tile.y + 0.5f)).magnitude >
                        anchor.RadiusTiles + 1f))
                {
                    best = tile;
                    bestDistance = distance;
                }
            }
            return best;
        }

        // ---- helpers ----

        // Options stand one above the other on some cards and side by side on
        // others: try down, then right.
        private static IEnumerator NextOption(RpgPlayPilot pilot)
        {
            GameObject before = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            yield return pilot.TapDown();
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == before)
                yield return pilot.TapRight();
        }

        private static string LeastVisited(Dictionary<string, int> visits, string place, List<string> keys)
        {
            string best = null;
            int fewest = int.MaxValue;
            foreach (string key in keys)
            {
                visits.TryGetValue(place + "/" + key, out int count);
                if (count < fewest)
                {
                    fewest = count;
                    best = key;
                }
            }
            if (best != null)
                visits[place + "/" + best] = fewest + 1;
            return best;
        }

        private static void Fail(RpgPlayPilot pilot, string problem)
        {
            Canvas canvas = RpgPlayPilot.FocusedCanvas();
            if (canvas == null)
                canvas = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                    .FirstOrDefault(candidate => candidate.isActiveAndEnabled && candidate.isRootCanvas);
            if (canvas != null)
                RpgFrameCapture.CaptureStoryCanvas(canvas, Prefix + "stuck");
            Assert.Fail(problem + "\nFocus: " + RpgPlayPilot.Selected() + "\n" +
                RpgPlayPilot.ScreenText(20) + "\n" + pilot.Log);
        }

        private static IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
                yield return null;
        }

        private static string Slug(string text)
        {
            var slug = new System.Text.StringBuilder();
            foreach (char c in text)
            {
                if (slug.Length >= 40)
                    break;
                if (c < 128 && char.IsLetterOrDigit(c))
                    slug.Append(char.ToLowerInvariant(c));
                else if (slug.Length > 0 && slug[slug.Length - 1] != '-')
                    slug.Append('-');
            }
            return slug.ToString().Trim('-');
        }
    }
}
