using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using GamingIsLove.Makinom;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class M03LiveCoastHandoffTests
    {
        [UnityTest]
        public IEnumerator FinishingQiQueNightOpensLuJunAndPersistsOnlyTheChosenPassage()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;

            var input = new InputTestFixture();
            input.Setup();
            GameObject owner = null;
            try
            {
                Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
                EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/Game/Scenes/Bootstrap.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));

                float deadline = Time.realtimeSinceStartup + 8f;
                while ((!Maki.Initialized || Maki.Game?.Variables == null) &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(Maki.Initialized && Maki.Game?.Variables != null, Is.True,
                    "The continuous opening needs the live Makinom story store.");

                var variables = Maki.Game.Variables;
                variables.Set(M02BridgeEvidenceFacts.EvidenceKey, (int)M02BridgeEvidence.WarReportDraft);
                variables.Set(M02OfficialDockFacts.LivingRegistrationStampedKey, 0);
                variables.Set(M02MissingReturnFacts.ApprovalKey, 0);
                variables.Set(M02QiQueDebtFacts.DebtKnownKey, 1);
                variables.Set(M00MemorialSquare.XiaodouPromptedKey, 1);
                variables.Set(M04XiaodouFarewellFacts.RealLineKey, 2);
                variables.Set(M04QiQueCupFacts.CupCarriedKey, 1);
                // A previous visit qualified for an official ship and heard the secret.
                var previousVisit = new M03LuJunEncounter(M02BridgeEvidence.WarReportDraft, true);
                previousVisit.Begin();
                previousVisit.ObserveRollCall();
                previousVisit.Ask(M03LuJunOpening.AskWhoCutBridge);
                previousVisit.Respond(M03ConfessionResponse.RemainSilent);
                previousVisit.AnswerSecrecy(M03SecrecyAnswer.PromiseSecrecy);
                previousVisit.ChooseVoyage(M03VoyageChoice.MixedWithOfficial);
                Assert.That(M03LuJunFacts.TryRecord(previousVisit), Is.True);

                owner = new GameObject("M02 to M03 live opening owner");
                var opening = owner.AddComponent<ReturnOpeningContinuation>();
                int deliveries = 0;
                var completion = typeof(ReturnOpeningContinuation).GetField(
                    "onFinished", BindingFlags.Instance | BindingFlags.NonPublic);
                var nextNight = typeof(ReturnOpeningContinuation).GetMethod(
                    "QueueQiQueNight", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(completion, Is.Not.Null);
                Assert.That(nextNight, Is.Not.Null);
                completion.SetValue(opening, new Action(() => deliveries++));

                // The M00 -> M02 path is verified separately. Run the actual
                // night UI callback that this story owner wires to M03.
                nextNight.Invoke(opening, null);
                // Night has fallen: the player walks from the harbor office
                // back to the dock warehouse, where Qi Que talks on location.
                yield return WalkToQiQuesWarehouseAtNight(opening);
                Button night = FindButton(owner, "M02 Qi Que continue");
                Assert.That(night.gameObject.activeInHierarchy, Is.True);
                for (int i = 0; i < 4; i++)
                    night.onClick.Invoke();

                Assert.That(night.gameObject.activeInHierarchy, Is.False,
                    "The finished night should not remain interactive.");
                int liveSideTripCaptures = 0;
                SkipThePlaybill(opening, (continuation, card) =>
                {
                    CaptureSideTripsOverHeldTown(continuation, card);
                    liveSideTripCaptures++;
                });
                Assert.That(liveSideTripCaptures, Is.EqualTo(1),
                    "This visit must offer both destinations over the still-held Linchao map.");
                Assert.That(opening.ActiveSceneBackdrop, Is.Null, "Leaving Qi Que leaves Linchao.");
                yield return WalkToLuJunsTable(opening);
                Button roll = FindButton(owner, "M03 Lu Jun advance");
                Assert.That(roll.gameObject.activeInHierarchy, Is.True,
                    "The night-to-camp handoff must open an actual M03 scene.");
                Assert.That(M03LuJunFacts.TryRead(out M03LuConfession pendingConfession,
                    out M03SecrecyAnswer pendingSecrecy, out M03VoyageChoice? pendingVoyage), Is.True);
                Assert.That(pendingConfession, Is.EqualTo(M03LuConfession.NotAsked));
                Assert.That(pendingSecrecy, Is.EqualTo(M03SecrecyAnswer.NotTriggered));
                Assert.That(pendingVoyage, Is.Null,
                    "A fresh camp visit must not inherit the previously selected official route.");
                Assert.That(deliveries, Is.Zero);

                // The optional informant is a walk to his tent on the camp's
                // east edge; the report is the same as the card's button.
                M03LuJunView camp = opening.ActiveLuJun;
                OldGuardCampWalk campWalk = opening.ActiveCampWalk;
                Vector2 tableStop = campWalk.WalkerPosition;
                FindButton(owner, "M03 miner informant").onClick.Invoke();
                Assert.That(camp.WalkingToInformant, Is.True);
                Assert.That(camp.InformantVisited, Is.False);
                Assert.That(campWalk.IsHolding, Is.False, "The player walks again.");
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
                Assert.That(roll.gameObject.activeInHierarchy, Is.False,
                    "The conversation steps aside while the player walks.");
                campWalk.PlaceAtTarget();
                Assert.That(campWalk.TryArrive(), Is.True);
                float tentDeadline = Time.realtimeSinceStartup + 4f;
                while (camp.WalkingToInformant && Time.realtimeSinceStartup < tentDeadline)
                    yield return null;
                Assert.That(camp.InformantVisited, Is.True);
                Assert.That(campWalk.IsHolding, Is.True, "The tent scene plays on location too.");
                Assert.That(camp.Dialogue.text, Does.Contain("only shows at low tide"));
                Assert.That(roll.gameObject.activeInHierarchy, Is.True);
                roll.onClick.Invoke();
                Assert.That(campWalk.WalkerPosition, Is.EqualTo(tableStop),
                    "Leaving the tent rejoins the roll call at Lu Jun's table.");
                Assert.That(camp.RollCallBeat, Is.Zero);

                // Both the original and the extended three-name roll call
                // must finish before opening Lu Jun's conversation.
                for (int beat = 0; beat < 6 && roll.gameObject.activeInHierarchy; beat++)
                    roll.onClick.Invoke();
                Assert.That(roll.gameObject.activeInHierarchy, Is.False,
                    "After the roll call Lu Jun should present dialogue options.");
                FindButton(owner, "M03 Lu Jun option 2").onClick.Invoke();
                Button officialShip = FindButton(owner, "M03 Lu Jun option 2");
                Button officialWithCharts = FindButton(owner, "M03 Lu Jun option 3");
                Assert.That(officialShip.gameObject.activeInHierarchy, Is.True,
                    "The locked official ship option should explain the missing stamp.");
                Assert.That(officialWithCharts.gameObject.activeInHierarchy, Is.True);
                Assert.That(officialShip.interactable, Is.False);
                Assert.That(officialWithCharts.interactable, Is.False);
                officialShip.onClick.Invoke();
                officialWithCharts.onClick.Invoke();
                Assert.That(M03LuJunFacts.TryRead(out _, out _, out M03VoyageChoice? lockedVoyage),
                    Is.True);
                Assert.That(lockedVoyage, Is.Null,
                    "Direct UGUI callbacks must never book a locked official route.");
                FindButton(owner, "M03 Lu Jun option 1").onClick.Invoke();

                Assert.That(deliveries, Is.Zero,
                    "M03 should lead into M04, not skip the playable farewell.");
                Assert.That(opening.ActiveCampWalk, Is.Null, "The farewell leaves the camp.");
                Assert.That(campWalk.IsHolding, Is.False, "The held camp is released.");
                Assert.That(campWalk.StageWorld.IsDisposed, Is.True);
                Button sweet = FindButton(owner, "M04 Xiaodou advance");
                Assert.That(sweet.gameObject.activeInHierarchy, Is.True);
                Assert.That(variables.GetInt(M04XiaodouFarewellFacts.RealLineKey), Is.Zero,
                    "A replay must clear the previous voyage's answer.");
                sweet.onClick.Invoke();
                Assert.That(sweet.gameObject.activeInHierarchy, Is.False,
                    "Taking the sweet must not silently answer Xiaodou.");
                Button teach = FindButton(owner, "M04 Xiaodou choice 0");
                Assert.That(teach.gameObject.activeInHierarchy, Is.True);
                teach.onClick.Invoke();
                Assert.That(deliveries, Is.Zero,
                    "The opening should finish only after the farewell is spoken.");
                sweet.onClick.Invoke();
                Assert.That(deliveries, Is.Zero,
                    "The opening must include the dockside gift after Xiaodou.");
                Assert.That(variables.GetInt(M04XiaodouFarewellFacts.RealLineKey), Is.EqualTo(1),
                    "A completed choice is saved before the cup scene.");

                Button cupAdvance = FindButton(owner, "M04 Qi cup continue");
                Assert.That(cupAdvance.gameObject.activeInHierarchy, Is.True);
                Assert.That(variables.GetInt(M04QiQueCupFacts.CupCarriedKey), Is.Zero,
                    "An old voyage's cup cannot teleport onto this sailing.");
                cupAdvance.onClick.Invoke();
                Assert.That(cupAdvance.gameObject.activeInHierarchy, Is.False,
                    "Inspecting the cup is not accepting the gift.");
                CaptureQiCupRefusalChoice(owner);
                Button debtReply = FindButton(owner, "M04 Qi cup choice 2");
                Assert.That(debtReply.gameObject.activeInHierarchy, Is.True,
                    "Only the known debt grants this third reply.");
                debtReply.onClick.Invoke();
                Assert.That(variables.GetInt(M04QiQueCupFacts.CupCarriedKey), Is.Zero,
                    "Do not save the carried cup until farewell completion.");
                cupAdvance.onClick.Invoke();
                Assert.That(deliveries, Is.Zero,
                    "The cup now hands off to M04 dock preflight, not straight to Entry.");
                Assert.That(variables.GetInt(M04QiQueCupFacts.CupCarriedKey), Is.EqualTo(1));

                Button preflight = FindButton(owner, "M04 dock preflight advance");
                Assert.That(preflight.gameObject.activeInHierarchy, Is.True);
                Assert.That(variables.GetInt(M04DepartureFacts.ConfirmedKey), Is.Zero);
                preflight.onClick.Invoke();
                preflight.onClick.Invoke();
                Assert.That(deliveries, Is.Zero,
                    "Route review and the physical-check beat must be heard before leaving.");
                preflight.onClick.Invoke();
                Assert.That(opening.ActiveDockVerification, Is.Not.Null,
                    "The chosen merchant route opens the working wharf for physical checks.");
                Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
                Assert.That(deliveries, Is.Zero,
                    "The opening stays active until the player leaves the wharf.");
                Assert.That(variables.GetInt(M04DepartureFacts.ConfirmedKey), Is.Zero);
                input.Press(keyboard.escapeKey);
                yield return null;
                input.Release(keyboard.escapeKey);
                yield return null;
                Assert.That(deliveries, Is.Zero, "Back pauses the wharf instead of leaving.");
                Button returnFromWharf = FindButton(owner, "Story pause return");
                returnFromWharf.onClick.Invoke();
                Assert.That(deliveries, Is.Zero, "The first Return only asks for confirmation.");
                yield return null;
                returnFromWharf.onClick.Invoke();
                Assert.That(deliveries, Is.EqualTo(1),
                    "Confirmed exit from the wharf returns control exactly once.");
                Assert.That(variables.GetInt(M04DepartureFacts.SailedKey), Is.Zero,
                    "Dockside preflight must never be mistaken for actually sailing.");
                Assert.That(M03LuJunFacts.TryRead(out M03LuConfession confession,
                    out M03SecrecyAnswer secrecy, out M03VoyageChoice? voyage), Is.True);
                Assert.That(confession, Is.EqualTo(M03LuConfession.NotAsked));
                Assert.That(secrecy, Is.EqualTo(M03SecrecyAnswer.NotTriggered));
                Assert.That(voyage, Is.EqualTo(M03VoyageChoice.QiQueMerchant));
                Assert.That(variables.GetInt(M03LuJunFacts.VoyageKey), Is.GreaterThan(0));
                Assert.That(M02OfficialDockFacts.TryReadEffective(out bool official), Is.True);
                Assert.That(official, Is.False);
            }
            finally
            {
                if (owner != null)
                    UnityEngine.Object.Destroy(owner);
                input.TearDown();
            }
            yield return new ExitPlayMode();
        }

        // M02's night conversation is reached on foot through Linchao at
        // night; it then plays on location at the dock warehouse door.
        internal static IEnumerator WalkToQiQuesWarehouseAtNight(ReturnOpeningContinuation opening)
        {
            LinchaoTownWalk walk = opening.ActiveTownWalk != null
                ? opening.ActiveTownWalk : opening.ActiveSceneBackdrop;
            Assert.That(walk, Is.Not.Null, "Qi Que's warehouse is reached on foot.");
            Assert.That(walk.World, Is.Not.Null);
            Assert.That(walk.World.TimeOfDay, Is.EqualTo(LinchaoTimeOfDay.Night));
            Assert.That(walk.CanArrive, Is.False, "The walk starts at the harbor office.");
            Assert.That(opening.ActiveQiQueNight, Is.Null, "The night scene opens at the warehouse door.");
            walk.PlaceAtTarget();
            Assert.That(walk.TryArrive(), Is.True);
            // Three thieves are at Qi Que's crates first (FUN-001): fight them off.
            float arrival = Time.realtimeSinceStartup + 4f;
            while (opening.ActiveWarehouseFight == null && opening.ActiveQiQueNight == null &&
                   Time.realtimeSinceStartup < arrival)
                yield return null;
            Assert.That(opening.ActiveWarehouseFight, Is.Not.Null, "The night thieves are at the warehouse door.");
            M02WarehouseFight fight = opening.ActiveWarehouseFight;
            yield return M02WarehouseFightTests.FightThrough(fight, M02WarehouseFightTests.ClearFirst, viaUi: false);
            Assert.That(fight.Runner.Phase, Is.EqualTo(RpgSkirmishPhase.Won), fight.Runner.Describe());
            yield return RC05MountainSkirmishTests.WaitFor(() => fight.View.Commands[0].gameObject.activeSelf, 5,
                "the go-on button", fight.Runner);
            RC05MountainSkirmishTests.SubmitBattleButton(fight.View.Commands[0]);
            Assert.That(opening.ActiveWarehouseFight, Is.Null);
            float deadline = Time.realtimeSinceStartup + 4f;
            while (opening.ActiveQiQueNight == null && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(opening.ActiveQiQueNight, Is.Not.Null, "Arriving at the warehouse opens the night scene.");
            Assert.That(opening.ActiveQiQueNight.OnLocation, Is.True);
            Assert.That(opening.ActiveSceneBackdrop, Is.SameAs(walk));
            Assert.That(walk.IsHolding, Is.True);
            Assert.That(walk.World.HostsScene, Is.True);
        }

        // The next day's playbill (ST-01's first encounter) waits before
        // M03 while the troupe can still be met; missing the show writes
        // nothing (ST01PlaybillDetourTests walks the other way).
        internal static void SkipThePlaybill(ReturnOpeningContinuation opening,
            Action<ReturnOpeningContinuation, RpgStoryChoiceCardView> inspectSideTrips = null)
        {
            ReturnWhiteReedDetour detour = opening.ActiveWhiteReedDetour;
            if (detour == null)
            {
                Assert.That(ST01RegionalStoryFacts.TryRead(out ST01RegionalOutcome settled) &&
                    settled.Departure.HasValue, Is.True, "Only a settled White Reed night skips the playbill.");
                SkipTheLanternWord(opening, inspectSideTrips);
                return;
            }
            Assert.That(detour.Card, Is.Not.Null);
            Assert.That(opening.ActiveCampWalk, Is.Null, "Lu Jun waits for the player's answer.");
            int departure = Maki.Game.Variables.GetInt(ST01RegionalStoryFacts.DepartureConfirmedKey);
            detour.Card.Choice(ReturnWhiteReedDetour.SkipChoice).onClick.Invoke();
            Assert.That(opening.ActiveWhiteReedDetour, Is.Null);
            Assert.That(Maki.Game.Variables.GetInt(ST01RegionalStoryFacts.DepartureConfirmedKey),
                Is.EqualTo(departure), "Missing the show is not a saved fact.");
            SkipTheLanternWord(opening, inspectSideTrips);
        }

        // Then the word from Luting (ST-02) waits in the same window while
        // its festival can still be met; not going writes nothing
        // (ST02LutingLanternDetourTests goes to Luting).
        internal static void SkipTheLanternWord(ReturnOpeningContinuation opening,
            Action<ReturnOpeningContinuation, RpgStoryChoiceCardView> inspectSideTrips = null)
        {
            // While both Luting and Zhongling can still be visited, one card
            // names both; going straight on skips every side trip and writes
            // nothing (M02SideTripWindowTests takes the trips).
            ReturnM02SideTripWindow sideTrips = opening.ActiveSideTrips;
            if (sideTrips != null && sideTrips.Card != null)
            {
                Assert.That(opening.ActiveCampWalk, Is.Null, "Lu Jun waits for the player's answer.");
                Assert.That(sideTrips.Luting, Is.Null);
                Assert.That(sideTrips.Bathhouse, Is.Null);
                Assert.That(sideTrips.EchoValley, Is.Null);
                inspectSideTrips?.Invoke(opening, sideTrips.Card);
                int lanterns = Maki.Game.Variables.GetInt(ST02RiverLanternsFacts.ConfirmedKey);
                int bathhouse = Maki.Game.Variables.GetInt(ST03BathhouseFacts.ConfirmedKey);
                int valley = Maki.Game.Variables.GetInt(ST04EchoValleyFacts.ConfirmedKey);
                sideTrips.Card.Choice(ReturnM02SideTripWindow.GoOnChoice).onClick.Invoke();
                Assert.That(opening.ActiveSideTrips, Is.Null, "Going on closes the side trips.");
                Assert.That(Maki.Game.Variables.GetInt(ST02RiverLanternsFacts.ConfirmedKey), Is.EqualTo(lanterns));
                Assert.That(Maki.Game.Variables.GetInt(ST03BathhouseFacts.ConfirmedKey), Is.EqualTo(bathhouse));
                Assert.That(Maki.Game.Variables.GetInt(ST04EchoValleyFacts.ConfirmedKey), Is.EqualTo(valley),
                    "Going straight on is not a saved fact.");
                return;
            }
            ReturnLutingLanternDetour detour = opening.ActiveLutingLanternDetour;
            if (detour == null)
            {
                Assert.That(ST02RiverLanternsFacts.TryRead(out ST02RiverLanternsRecord? settled) &&
                    settled.HasValue, Is.True, "Only a settled festival skips the word from Luting.");
                SkipTheBathhouseWord(opening);
                return;
            }
            Assert.That(detour.Card, Is.Not.Null);
            Assert.That(opening.ActiveCampWalk, Is.Null, "Lu Jun waits for the player's answer.");
            int confirmed = Maki.Game.Variables.GetInt(ST02RiverLanternsFacts.ConfirmedKey);
            detour.Card.Choice(ReturnLutingLanternDetour.SkipChoice).onClick.Invoke();
            Assert.That(opening.ActiveLutingLanternDetour, Is.Null);
            Assert.That(Maki.Game.Variables.GetInt(ST02RiverLanternsFacts.ConfirmedKey),
                Is.EqualTo(confirmed), "Missing the festival is not a saved fact.");
            SkipTheBathhouseWord(opening);
        }

        // Last in the window, the word from Zhongling (ST-03) waits while
        // the bathhouse can still be met; not going writes nothing
        // (ST03ZhonglingBathhouseDetourTests goes to Zhongling).
        internal static void SkipTheBathhouseWord(ReturnOpeningContinuation opening)
        {
            ReturnZhonglingBathhouseDetour detour = opening.ActiveZhonglingBathhouseDetour;
            if (detour == null)
            {
                Assert.That(ST03BathhouseFacts.TryRead(out ST03BathhouseRecord? settled) &&
                    settled.HasValue, Is.True, "Only a settled bathhouse skips the word from Zhongling.");
                SkipTheEchoValleyWord(opening);
                return;
            }
            Assert.That(detour.Card, Is.Not.Null);
            Assert.That(opening.ActiveCampWalk, Is.Null, "Lu Jun waits for the player's answer.");
            int confirmed = Maki.Game.Variables.GetInt(ST03BathhouseFacts.ConfirmedKey);
            detour.Card.Choice(ReturnZhonglingBathhouseDetour.SkipChoice).onClick.Invoke();
            Assert.That(opening.ActiveZhonglingBathhouseDetour, Is.Null);
            Assert.That(Maki.Game.Variables.GetInt(ST03BathhouseFacts.ConfirmedKey),
                Is.EqualTo(confirmed), "Leaving the notes unanswered is not a saved fact.");
            SkipTheEchoValleyWord(opening);
        }

        // Last in the window, the word from the Zhongling road (ST-04) waits
        // while the valley can still be met; not going writes nothing
        // (ST04ZhonglingEchoValleyDetourTests walks the road).
        internal static void SkipTheEchoValleyWord(ReturnOpeningContinuation opening)
        {
            ReturnZhonglingEchoValleyDetour detour = opening.ActiveZhonglingEchoValleyDetour;
            if (detour == null)
            {
                Assert.That(Maki.Game.Variables.GetInt(ST04EchoValleyFacts.ConfirmedKey), Is.Not.Zero,
                    "Only a settled valley skips the word from the Zhongling road.");
                return;
            }
            Assert.That(detour.Card, Is.Not.Null);
            Assert.That(opening.ActiveCampWalk, Is.Null, "Lu Jun waits for the player's answer.");
            int confirmed = Maki.Game.Variables.GetInt(ST04EchoValleyFacts.ConfirmedKey);
            detour.Card.Choice(ReturnZhonglingEchoValleyDetour.SkipChoice).onClick.Invoke();
            Assert.That(opening.ActiveZhonglingEchoValleyDetour, Is.Null);
            Assert.That(Maki.Game.Variables.GetInt(ST04EchoValleyFacts.ConfirmedKey),
                Is.EqualTo(confirmed), "Staying away from the valley is not a saved fact.");
        }

        // M03 is reached on foot through Lu Jun's camp; the conversation then
        // plays on location at the roll table.
        internal static IEnumerator WalkToLuJunsTable(ReturnOpeningContinuation opening)
        {
            OldGuardCampWalk walk = opening.ActiveCampWalk;
            Assert.That(walk, Is.Not.Null, "Lu Jun's camp is reached on foot.");
            Assert.That(walk.World, Is.Not.Null);
            Assert.That(walk.CanArrive, Is.False, "The walk starts on the camp road.");
            Assert.That(opening.ActiveLuJun, Is.Null, "M03 opens at the table, not on the road.");
            walk.PlaceAtTarget();
            Assert.That(walk.TryArrive(), Is.True);
            float deadline = Time.realtimeSinceStartup + 4f;
            while (opening.ActiveLuJun == null && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(opening.ActiveLuJun, Is.Not.Null, "Arriving at the table opens M03.");
            Assert.That(opening.ActiveLuJun.OnLocation, Is.True);
            Assert.That(opening.ActiveCampWalk, Is.SameAs(walk));
            Assert.That(walk.IsHolding, Is.True);
            Assert.That(walk.World.HostsScene, Is.True);
        }

        private static void CaptureSideTripsOverHeldTown(ReturnOpeningContinuation opening,
            RpgStoryChoiceCardView card)
        {
            const int width = 320, height = 568;
            LinchaoTownWalk backdrop = opening.ActiveSceneBackdrop;
            Assert.That(backdrop, Is.Not.Null, "The actual side-trip prompt should keep Linchao visible.");
            Assert.That(backdrop.IsHolding && backdrop.World != null && backdrop.World.HostsScene, Is.True,
                "Capture the same held map that presented Qi Que, not an isolated overlay canvas.");
            Button middle = card.Choice(ReturnM02SideTripWindow.ZhonglingChoice);
            Assert.That(middle.gameObject.activeInHierarchy && middle.IsInteractable(), Is.True);
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                card.LayoutForViewportAspect((float)width / height);
                foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(language);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(middle.GetComponentInChildren<Text>().text, Is.Not.Empty);
                    string suffix = language == RpgUiLocalization.English ? "en" : "zh";
                    RpgFrameCapture.CaptureWorldWithNativePixelCrop(backdrop.World,
                        "m02-live-side-trips-native-" + suffix + "-320x568", width, height,
                        overlayCanvas: card.Canvas);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                card.LayoutForViewportAspect((float)Screen.width / Mathf.Max(1, Screen.height));
            }
        }

        private static void CaptureQiCupRefusalChoice(GameObject owner)
        {
            Button decline = FindButton(owner, "M04 Qi cup choice 3");
            Canvas canvas = decline.GetComponentInParent<Canvas>();
            Text caption = decline.GetComponentInChildren<Text>();
            Assert.That(decline.gameObject.activeInHierarchy && decline.IsInteractable(), Is.True,
                "Players must be able to decline after inspecting the offered cup.");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Canvas.ForceUpdateCanvases();
                Assert.That(caption.text, Does.Contain("leave it with you"));
                RpgFrameCapture.CaptureStoryCanvas(canvas, "m04-qi-cup-refusal-choice-en");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Canvas.ForceUpdateCanvases();
                Assert.That(caption.text, Does.Contain("我还是不收了"));
                RpgFrameCapture.CaptureStoryCanvas(canvas, "m04-qi-cup-refusal-choice-zh");
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        private static Button FindButton(GameObject owner, string name)
        {
            return owner.GetComponentsInChildren<Button>(true)
                .Single(button => button.gameObject.name == name);
        }
    }
}
