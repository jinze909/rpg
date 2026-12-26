using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// M07 「强行突围」 pier battle (docs/gameplay/STORY_ENCOUNTERS.md, M07):
    /// QA criteria 1-7, 9, 10 and 12 without ORK. The fight itself is a fake
    /// that reports an outcome; M07PierBattlePlayTests fights it in ORK.
    /// </summary>
    public sealed class M07PierBattleTests
    {
        private const int You = M07PierBattle.You;
        private const int VolA = M07PierBattle.VolunteerA;
        private const int VolB = M07PierBattle.VolunteerB;
        private const int Lead = M07PierBattle.EscortLead;
        private const int EscortA = M07PierBattle.EscortA;
        private const int EscortB = M07PierBattle.EscortB;

        // Approved lines (M07_PIER_BREAKOUT_DESIGN.md §5). Line 1 is spoken,
        // so it is quoted like every other line of the cast in M07.
        internal const string Line1Zh = "沈砾：“掩体后面的人我看着。你去把桥拿下来。”";
        internal const string Line1En = "Shen Li: \"I'll mind the ones in cover. You go take the pier.\"";
        internal const string Line2Zh = "夺下栈桥。押运队的人堵在跳板前，矿工都在你身后的掩体里。";
        internal const string Line2En = "Take the pier. The escort blocks the gangway; the miners are in cover behind you.";
        internal const string Line3Zh = "押运队还占着栈桥。重新整队，再试一次。";
        internal const string Line3En = "The escort still holds the pier. Regroup and try again.";
        internal const string Line4Zh = "重新整队";
        internal const string Line4En = "Regroup";
        internal const string Line5Zh = "栈桥拿下了。押运队的人扔下灯，退到盐堆后面。";
        internal const string Line5En = "The pier is ours. The escort men drop their lamps and fall back behind the salt heaps.";
        internal const string Line6Zh = "你先确认撤离通道已经打开、不打仗的矿工都在掩体后面，再带着自愿的护卫夺下栈桥和巡逻艇；主泵由留守的工匠维持运转。码头毁了一段，伤员要治，修复要钱。";
        internal const string Line6En = "You make sure the way out is open and the miners who won't fight are in cover, then take the pier and the patrol boat with the volunteers; the craftsmen who stayed keep the main pump running. A stretch of the dock is wrecked; the wounded need care, and repairs cost money.";
        internal const string HandoverZh = "路堵死了，转伊蕾的移交";

        internal static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        internal static void SeedVerifiedM06(Dictionary<string, int> values, M06RescuePlan plan)
        {
            Action<string, int> write = (key, value) => values[key] = value;
            Func<string, int> read = Reader(values);

            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant,
                "Confirmed hull", "A Yuan", 4, "Shallow tender",
                true, 16, 8, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);

            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, 10, true, true), read, write), Is.True);
            Assert.That(M05LettersFacts.TryRecord(
                M05LetterDecision.TakePacket, read, write), Is.True);
            foreach (M06FamilyLetterRecipient recipient in new[]
            {
                M06FamilyLetterRecipient.TaoJi,
                M06FamilyLetterRecipient.LedgerMiner,
                M06FamilyLetterRecipient.PendingMiner
            })
                Assert.That(M06FamilyLetterDeliveryFacts.TryRecord(
                    recipient, read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    plan, true, M06LetterDeliveryOutcome.DeliveredWithPending, true),
                read, write), Is.True);
        }

        /// <summary>Stands in for the ORK fight: holds the report until the test gives it.</summary>
        internal sealed class FakeBattle : IDisposable
        {
            public Action<M07PierBattleOutcome> Report;
            public bool Disposed;
            public void Dispose() => Disposed = true;
        }

        /// <summary>One extraction night on a recording Makinom store.</summary>
        internal sealed class Night : IDisposable
        {
            public readonly GameObject Root;
            public readonly Dictionary<string, int> Values;
            public readonly List<string> Writes = new List<string>();
            public readonly List<FakeBattle> Battles = new List<FakeBattle>();
            public M07ExtractionNightHost Host;

            public Night(M06RescuePlan plan, bool offerPierBattle, bool fakeBattle = true,
                Dictionary<string, int> values = null)
            {
                Root = new GameObject("M07 pier battle night " + plan);
                Values = values ?? new Dictionary<string, int>();
                if (values == null)
                    SeedVerifiedM06(Values, plan);
                Open(offerPierBattle, fakeBattle);
            }

            public void Open(bool offerPierBattle, bool fakeBattle = true)
            {
                Host = new M07ExtractionNightHost(Root.transform, () => true, () => true,
                    Reader(Values), (key, value) =>
                    {
                        Writes.Add(key);
                        Values[key] = value;
                    }, offerPierBattle: offerPierBattle);
                if (fakeBattle)
                    Host.PierBattleFactory = (parent, finished) =>
                    {
                        var battle = new FakeBattle { Report = finished };
                        Battles.Add(battle);
                        return battle;
                    };
                Assert.That(Host.TryOpen(), Is.True);
            }

            public M07ExtractionNightView View => Host.ActiveView;
            public M07ExtractionNightSession Session => Host.Session;

            public void Dispose()
            {
                Host?.Dispose();
                UnityEngine.Object.DestroyImmediate(Root);
            }
        }

        // A player reads the page before choosing.
        internal static void Press(M07ExtractionNightView view, Button button)
        {
            view.Pager.FinishAll();
            view.Pager.Sync();
            button.onClick.Invoke();
        }

        internal static string Label(Button button) => button.GetComponentInChildren<Text>(true).text;

        /// <summary>From Oulin's lock to the committed roll call, with the same choices every time.</summary>
        internal static void RunToRollCall(M07ExtractionNightView view)
        {
            Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.OulinLockAndYidaGate));
            Press(view, view.AdvanceButton);
            Press(view, view.ArrestRusButton);
            Press(view, view.AdvanceButton);
            Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
            Press(view, view.LiangStayButton);
            Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
        }

        private static void WithLanguage(string language, Action body)
        {
            string previous = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                body();
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previous);
            }
        }

        private static M07ExtractionRecord Saved(Night night)
        {
            Assert.That(M07ExtractionFacts.TryRead(Reader(night.Values), out M07ExtractionRecord? saved), Is.True);
            Assert.That(saved.HasValue, Is.True);
            return saved.Value;
        }

        // ---- 1. Only 强行突围 offers the fight ------------------------------

        [Test]
        public void OnlyForceBreakoutOffersPierBattle()
        {
            WithLanguage(RpgUiLocalization.Chinese, () =>
            {
                foreach (M06RescuePlan plan in new[]
                {
                    M06RescuePlan.MinerShutdown, M06RescuePlan.OfficialHandover,
                    M06RescuePlan.CargoCover, M06RescuePlan.ForceBreakout
                })
                {
                    using (var night = new Night(plan, offerPierBattle: true))
                    {
                        M07ExtractionNightView view = night.View;
                        bool breakout = plan == M06RescuePlan.ForceBreakout;
                        Assert.That(view.OffersPierBattle, Is.EqualTo(breakout), plan.ToString());
                        Assert.That(view.ExecutePlanButton.gameObject.activeSelf, Is.True, plan.ToString());
                        Assert.That(view.PivotFallbackButton.gameObject.activeSelf, Is.True, plan.ToString());
                        Assert.That(view.LiangForceButton.gameObject.activeSelf, Is.False, plan.ToString());
                        Assert.That(view.YidaChoiceButton.gameObject.activeSelf, Is.False, plan.ToString());
                        Assert.That(Label(view.ExecutePlanButton), Is.EqualTo(breakout ? "照计划走，夺下栈桥" : "照计划走，动手。"),
                            plan.ToString());
                        Assert.That(Label(view.PivotFallbackButton), Is.EqualTo(HandoverZh), plan.ToString());
                        Assert.That(view.Pager.FullText.Contains("掩体后面的人我看着"), Is.EqualTo(breakout), plan.ToString());
                        Assert.That(night.Battles, Is.Empty);
                    }
                }
            });
        }

        // ---- 1. The other plans click through exactly as before -------------

        private static void AssertRouteUnchanged(M06RescuePlan plan)
        {
            foreach (bool blocked in new[] { false, true })
            {
                using (var before = new Night(plan, offerPierBattle: false))
                using (var now = new Night(plan, offerPierBattle: true))
                {
                    Press(before.View, blocked ? before.View.PivotFallbackButton : before.View.ExecutePlanButton);
                    Press(now.View, blocked ? now.View.PivotFallbackButton : now.View.ExecutePlanButton);
                    Assert.That(now.Battles, Is.Empty, plan + " never starts the pier battle.");
                    Assert.That(now.Session.Stage, Is.EqualTo(before.Session.Stage));
                    Assert.That(now.Session.ExecutedRoute, Is.EqualTo(before.Session.ExecutedRoute));
                    Assert.That(now.Session.RouteCosts, Is.EqualTo(before.Session.RouteCosts));
                    Assert.That(now.Session.PumpState, Is.EqualTo(before.Session.PumpState));
                    Assert.That(now.Session.BoardedFirstBatchCount, Is.EqualTo(before.Session.BoardedFirstBatchCount));
                    Assert.That(now.Session.LowerLevelEvacuatedCount, Is.EqualTo(before.Session.LowerLevelEvacuatedCount));
                    Assert.That(now.Session.OldZhangFarewellSpoken, Is.EqualTo(before.Session.OldZhangFarewellSpoken));
                    Assert.That(now.View.Pager.FullText, Is.EqualTo(before.View.Pager.FullText));
                    RunToRollCall(before.View);
                    RunToRollCall(now.View);
                    CollectionAssert.AreEquivalent(before.Values, now.Values);
                    CollectionAssert.AreEqual(before.Writes, now.Writes);
                }
            }
        }

        [Test]
        public void OtherPlansRouteExecutionUnchangedForMinerShutdown() =>
            AssertRouteUnchanged(M06RescuePlan.MinerShutdown);

        [Test]
        public void OtherPlansRouteExecutionUnchangedForOfficialHandover() =>
            AssertRouteUnchanged(M06RescuePlan.OfficialHandover);

        [Test]
        public void OtherPlansRouteExecutionUnchangedForCargoCover() =>
            AssertRouteUnchanged(M06RescuePlan.CargoCover);

        // ---- 2. 受阻 before the fight ----------------------------------------

        [Test]
        public void BlockedBeforeFightSkipsBattle()
        {
            WithLanguage(RpgUiLocalization.Chinese, () =>
            {
                using (var before = new Night(M06RescuePlan.ForceBreakout, offerPierBattle: false))
                using (var now = new Night(M06RescuePlan.ForceBreakout, offerPierBattle: true))
                {
                    Assert.That(now.View.OffersPierBattle, Is.True);
                    Press(before.View, before.View.PivotFallbackButton);
                    Press(now.View, now.View.PivotFallbackButton);
                    Assert.That(now.Battles, Is.Empty);
                    Assert.That(now.View.PierBattleActive, Is.False);
                    Assert.That(now.View.PierTaken, Is.False);
                    Assert.That(now.Session.ExecutedRoute, Is.EqualTo(M07ExecutedRoute.FallbackOfficialHandover));
                    Assert.That(now.Session.RouteCosts, Is.EqualTo(
                        M07RouteCostFlags.PierRepairAndInjuryCost | M07RouteCostFlags.FallbackTransferCost));
                    Assert.That(now.Session.BoardedFirstBatchCount, Is.EqualTo(180));
                    string text = now.View.Pager.FullText;
                    Assert.That(text, Is.EqualTo(before.View.Pager.FullText));
                    Assert.That(text, Does.Not.Contain(Line5Zh));
                    Assert.That(text, Does.Not.Contain("夺下栈桥和巡逻艇"));
                    Assert.That(text, Does.Contain("主泵由留守工匠维持运转"));
                    RunToRollCall(before.View);
                    RunToRollCall(now.View);
                    CollectionAssert.AreEquivalent(before.Values, now.Values);
                }
            });
        }

        // ---- 3. A won fight commits the unchanged route ----------------------

        [Test]
        public void WinCommitsUnchangedForceBreakoutRecord()
        {
            WithLanguage(RpgUiLocalization.Chinese, () =>
            {
                Assert.That(RpgUiLocalization.Get(M07PierBattle.Copy.WonKey), Is.EqualTo(Line5Zh),
                    "Line 5 closes the fight on the battle panel.");
                using (var before = new Night(M06RescuePlan.ForceBreakout, offerPierBattle: false))
                using (var now = new Night(M06RescuePlan.ForceBreakout, offerPierBattle: true))
                {
                    M07ExtractionNightView view = now.View;
                    Assert.That(view.Pager.FullText, Does.Contain(Line1Zh));
                    Press(view, view.ExecutePlanButton);
                    Assert.That(now.Battles.Count, Is.EqualTo(1));
                    Assert.That(view.PierBattleActive, Is.True);
                    Assert.That(view.Panel.gameObject.activeInHierarchy, Is.False, "The fight panel replaces the night panel.");
                    Assert.That(now.Session.Stage, Is.EqualTo(M07ExtractionStage.RouteExecution));
                    Assert.That(now.Session.ExecutedRoute, Is.Null);
                    Press(view, view.ExecutePlanButton);
                    Assert.That(now.Battles.Count, Is.EqualTo(1), "One fight at a time.");

                    now.Battles[0].Report(M07PierBattleOutcome.Won);
                    Assert.That(view.PierBattleActive, Is.False);
                    Assert.That(view.Panel.gameObject.activeInHierarchy, Is.True);
                    Assert.That(view.PierTaken, Is.True);
                    Assert.That(now.Session.Stage, Is.EqualTo(M07ExtractionStage.OulinLockAndYidaGate));
                    Assert.That(now.Session.ExecutedRoute, Is.EqualTo(M07ExecutedRoute.ForceBreakout));
                    Assert.That(now.Session.RouteCosts, Is.EqualTo(M07RouteCostFlags.PierRepairAndInjuryCost));
                    Assert.That(now.Session.PumpState, Is.EqualTo(M07PumpShutdownState.KeptRunning));
                    Assert.That(now.Session.LowerLevelEvacuatedCount, Is.Zero);
                    Assert.That(now.Session.OldZhangFarewellSpoken, Is.False);
                    Assert.That(now.Session.BoardedFirstBatchCount, Is.EqualTo(300));
                    Assert.That(view.Pager.FullText, Does.StartWith(Line6Zh + "\n"), "Line 6 opens the next page, verbatim.");
                    Assert.That(view.Pager.FullText, Does.Contain("欧林带人一路开锁"), "Oulin's lock still follows.");
                    Assert.That(view.Pager.FullText, Does.Not.Contain("对不住了，老张"));
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    Assert.That(view.Pager.FullText, Does.StartWith(Line6En + "\n"));
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(now.Writes, Is.Empty, "The fight is not a story fact.");

                    Press(before.View, before.View.ExecutePlanButton);
                    RunToRollCall(before.View);
                    RunToRollCall(view);
                    M07ExtractionRecord record = Saved(now);
                    M07ExtractionRecord baseline = Saved(before);
                    Assert.That(record.ExecutedRoute, Is.EqualTo(baseline.ExecutedRoute));
                    Assert.That(record.RouteCosts, Is.EqualTo(M07RouteCostFlags.PierRepairAndInjuryCost));
                    Assert.That(record.RouteCosts, Is.EqualTo(baseline.RouteCosts));
                    Assert.That(record.PumpState, Is.EqualTo(M07PumpShutdownState.KeptRunning));
                    Assert.That(record.LowerLevelEvacuatedCount, Is.Zero);
                    Assert.That(record.BoardedFirstBatchCount, Is.EqualTo(baseline.BoardedFirstBatchCount));
                    Assert.That(record.RusFate, Is.EqualTo(baseline.RusFate));
                    Assert.That(record.LedgerState, Is.EqualTo(baseline.LedgerState));
                    Assert.That(record.LiangChoice, Is.EqualTo(baseline.LiangChoice));
                    Assert.That(record.YidaChoice, Is.EqualTo(baseline.YidaChoice));
                    Assert.That(record.TaoJiRescued, Is.EqualTo(baseline.TaoJiRescued));
                    Assert.That(record.TaoJiVesselAssignment, Is.EqualTo(baseline.TaoJiVesselAssignment));
                    CollectionAssert.AreEquivalent(before.Values, now.Values, "Every saved key and value as today.");
                }
            });
        }

        // ---- 6. Handover after a loss is the 受阻 of today --------------------

        [Test]
        public void HandoverAfterLossMatchesHandoverBeforeFight()
        {
            WithLanguage(RpgUiLocalization.Chinese, () =>
            {
                using (var before = new Night(M06RescuePlan.ForceBreakout, offerPierBattle: true))
                using (var now = new Night(M06RescuePlan.ForceBreakout, offerPierBattle: true))
                {
                    Assert.That(RpgUiLocalization.Get(M07PierBattle.Copy.BackOffKey),
                        Is.EqualTo(Label(before.View.PivotFallbackButton)), "Same words as the 受阻 button.");
                    Press(before.View, before.View.PivotFallbackButton);
                    Press(now.View, now.View.ExecutePlanButton);
                    Assert.That(now.Session.Stage, Is.EqualTo(M07ExtractionStage.RouteExecution));
                    now.Battles[0].Report(M07PierBattleOutcome.Handover);
                    Assert.That(now.View.PierTaken, Is.False);
                    Assert.That(now.Session.ExecutedRoute, Is.EqualTo(M07ExecutedRoute.FallbackOfficialHandover));
                    Assert.That(now.Session.RouteCosts, Is.EqualTo(before.Session.RouteCosts));
                    Assert.That(now.Session.BoardedFirstBatchCount, Is.EqualTo(180));
                    Assert.That(now.View.Pager.FullText, Is.EqualTo(before.View.Pager.FullText));
                    Assert.That(now.View.Pager.FullText, Does.Not.Contain(Line6Zh));
                    RunToRollCall(before.View);
                    RunToRollCall(now.View);
                    CollectionAssert.AreEquivalent(before.Values, now.Values);
                }
            });
        }

        // ---- 7. No new keys ---------------------------------------------------

        private static HashSet<string> KeysAfter(Action<Night> play, M06RescuePlan plan, bool offer)
        {
            using (var night = new Night(plan, offer))
            {
                play(night);
                RunToRollCall(night.View);
                return new HashSet<string>(night.Writes);
            }
        }

        [Test]
        public void PierBattleWritesNoNewKeys()
        {
            HashSet<string> plainRoute = KeysAfter(n => Press(n.View, n.View.ExecutePlanButton),
                M06RescuePlan.ForceBreakout, false);
            HashSet<string> plainBlocked = KeysAfter(n => Press(n.View, n.View.PivotFallbackButton),
                M06RescuePlan.ForceBreakout, false);
            HashSet<string> won = KeysAfter(n =>
            {
                Press(n.View, n.View.ExecutePlanButton);
                n.Battles[0].Report(M07PierBattleOutcome.Won);
            }, M06RescuePlan.ForceBreakout, true);
            HashSet<string> handover = KeysAfter(n =>
            {
                Press(n.View, n.View.ExecutePlanButton);
                n.Battles[0].Report(M07PierBattleOutcome.Handover);
            }, M06RescuePlan.ForceBreakout, true);
            CollectionAssert.AreEquivalent(plainRoute, won);
            CollectionAssert.AreEquivalent(plainBlocked, handover);

            // Losing and regrouping happen inside the fight and report
            // nothing; leaving mid-fight writes nothing and reopens clean.
            using (var night = new Night(M06RescuePlan.ForceBreakout, offerPierBattle: true))
            {
                Press(night.View, night.View.ExecutePlanButton);
                FakeBattle battle = night.Battles[0];
                Assert.That(night.Writes, Is.Empty);
                night.Host.Dispose();
                Assert.That(battle.Disposed, Is.True, "Disposing the host ends the fight.");
                battle.Report(M07PierBattleOutcome.Won);
                Assert.That(night.Writes, Is.Empty, "A report after the night closed changes nothing.");
                Assert.That(night.Values.ContainsKey(M07ExtractionFacts.ConfirmedKey), Is.False);
                night.Open(offerPierBattle: true);
                Assert.That(night.Session.Stage, Is.EqualTo(M07ExtractionStage.RouteExecution));
                Assert.That(night.View.OffersPierBattle, Is.True);
                Assert.That(night.Host.IsCompleted, Is.False);
            }
        }

        // ---- 10. Who fights ---------------------------------------------------

        [Test]
        public void PierBattleRosterIsThreeVsThree()
        {
            RpgSkirmishRules rules = M07PierBattle.CreateRules();
            Assert.That(rules.Allies.Count, Is.EqualTo(OrkPartyRoster.MaxPartySize));
            Assert.That(rules.Enemies.Count, Is.EqualTo(3));
            Assert.That(rules.Leader, Is.EqualTo(Lead));
            var names = new List<string>();
            foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                foreach (RpgSkirmishAlly ally in rules.Allies)
                    names.Add(RpgUiLocalization.Get(ally.NameKey, language));
            foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                foreach (RpgSkirmishEnemy enemy in rules.Enemies)
                    names.Add(RpgUiLocalization.Get(enemy.NameKey, language));
            CollectionAssert.AreEqual(new[]
            {
                "你", "自愿护卫甲", "自愿护卫乙", "You", "Volunteer A", "Volunteer B",
                "押运队员（领头）", "押运队员甲", "押运队员乙", "Escort guard (lead)", "Escort guard A", "Escort guard B"
            }, names);
            foreach (string name in names)
                foreach (string bystander in new[] { "沈砾", "欧林", "小七", "易达", "Shen Li", "Oulin", "Xiaoqi", "Yida" })
                    Assert.That(name, Does.Not.Contain(bystander));
        }

        // ---- Balance (the brute-force search in STORY_ENCOUNTERS.md) ---------

        private static RpgSkirmishCommand S(int enemy) => RpgSkirmishCommand.Strike(enemy);
        private static RpgSkirmishCommand Sp(int target = -1) => RpgSkirmishCommand.Special(target);

        /// <summary>The fastest win the search found (4 rounds, nobody driven back).</summary>
        internal static RpgSkirmishCommand WinningLine(RpgSkirmishRules rules, RpgSkirmishState state, int ally)
        {
            RpgSkirmishCommand[] plan;
            switch (state.Round)
            {
                case 0: plan = new[] { S(EscortA), S(EscortA), S(EscortA) }; break;
                case 1: plan = new[] { S(EscortB), Sp(), Sp(Lead) }; break;
                case 2: plan = new[] { S(EscortB), S(Lead), S(Lead) }; break;
                default: plan = new[] { S(Lead), S(Lead), S(Lead) }; break;
            }
            return plan[ally];
        }

        /// <summary>Everyone only blocks and calls; nobody takes the pier.</summary>
        internal static RpgSkirmishCommand PassiveLine(RpgSkirmishRules rules, RpgSkirmishState state, int ally)
        {
            int firstUp = 0;
            while (firstUp < state.EnemyCount && !state.IsEnemyUp(firstUp)) firstUp++;
            RpgSkirmishCommand command;
            switch (ally)
            {
                case You:
                    command = state.IsAllyUp(VolB) ? Sp(VolB) : Sp(VolA);
                    break;
                case VolA:
                    command = Sp();
                    break;
                default:
                    command = Sp(firstUp);
                    break;
            }
            return rules.IsLegal(state, ally, command) ? command : S(firstUp);
        }

        private static RpgSkirmishState Play(RpgSkirmishRules rules,
            Func<RpgSkirmishRules, RpgSkirmishState, int, RpgSkirmishCommand> line, int maxRounds)
        {
            RpgSkirmishState state = rules.Initial();
            for (int round = 0; round < maxRounds && rules.OutcomeOf(state) == RpgSkirmishOutcome.Ongoing; round++)
            {
                var commands = new RpgSkirmishCommand[rules.Allies.Count];
                for (int ally = 0; ally < commands.Length; ally++)
                    commands[ally] = state.IsAllyUp(ally) ? line(rules, state, ally) : S(0);
                state = rules.Step(state, commands).Next;
            }
            return state;
        }

        [Test]
        public void ReadingTheLeadsSwingWinsStandingIgnoringItCostsTheVolunteersOrThePier()
        {
            RpgSkirmishRules rules = M07PierBattle.CreateRules();
            RpgSkirmishState best = Play(rules, WinningLine, 10);
            Assert.That(rules.OutcomeOf(best), Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(best.Round, Is.EqualTo(4));
            Assert.That(best.IsAllyUp(You) && best.IsAllyUp(VolA) && best.IsAllyUp(VolB), Is.True);
            Assert.That(best.AllyHp(You) + best.AllyHp(VolA) + best.AllyHp(VolB), Is.EqualTo(28), "33 at the start.");

            RpgSkirmishState naive = Play(rules, (r, s, ally) =>
            {
                int weakest = -1;
                for (int e = 0; e < s.EnemyCount; e++)
                    if (s.IsEnemyUp(e) && (weakest < 0 || s.EnemyHp(e) < s.EnemyHp(weakest))) weakest = e;
                return S(weakest);
            }, 10);
            Assert.That(rules.OutcomeOf(naive), Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(naive.IsAllyUp(You), Is.True);
            Assert.That(naive.IsAllyUp(VolA) || naive.IsAllyUp(VolB), Is.False,
                "Everyone on the weakest leaves both volunteers to the lead's swings.");

            RpgSkirmishState allOnLead = Play(rules, (r, s, ally) => S(Lead), 10);
            Assert.That(rules.OutcomeOf(allOnLead), Is.EqualTo(RpgSkirmishOutcome.Lost),
                "Rushing the lead while his guards screen him loses the pier.");

            // The simple habit the cards teach: answer the lead's shown swing
            // with a call-out, otherwise clear his guards first, then him.
            RpgSkirmishState reader = Play(rules, (r, s, ally) =>
            {
                if (ally == VolB && r.BeatFor(s, Lead).Kind == RpgSkirmishBeatKind.Hit && r.IsLegal(s, ally, Sp(Lead)))
                    return Sp(Lead);
                return S(s.IsEnemyUp(EscortB) ? EscortB : s.IsEnemyUp(EscortA) ? EscortA : Lead);
            }, 10);
            Assert.That(rules.OutcomeOf(reader), Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(reader.IsAllyUp(You) && reader.IsAllyUp(VolA) && reader.IsAllyUp(VolB), Is.True,
                "No perfect play is needed to keep both volunteers standing.");

            RpgSkirmishState passive = Play(rules, PassiveLine, 30);
            Assert.That(rules.OutcomeOf(passive), Is.EqualTo(RpgSkirmishOutcome.Lost));
        }

        [Test]
        public void NoGuardRunsOutOfTargetsWhenOneAllyIsDrivenBack()
        {
            foreach (RpgSkirmishEnemy enemy in M07PierBattle.CreateRules().Enemies)
            {
                var targets = new HashSet<int>();
                foreach (RpgSkirmishBeat beat in enemy.Beats)
                    if (beat.Kind == RpgSkirmishBeatKind.Hit) targets.Add(beat.Target);
                Assert.That(targets.Count, Is.GreaterThan(1), enemy.NameKey);
            }
        }

        // ---- 12. Strings ------------------------------------------------------

        [Test]
        public void PierBattleLinesComeFromTheStringTables()
        {
            string Zh(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);
            string En(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.English);
            RpgSkirmishCopy copy = M07PierBattle.Copy;
            Assert.That(Zh("m07.pier_battle.shen_li"), Is.EqualTo(Line1Zh));
            Assert.That(En("m07.pier_battle.shen_li"), Is.EqualTo(Line1En));
            Assert.That(Zh(copy.ObjectiveKey), Does.StartWith(Line2Zh));
            Assert.That(En(copy.ObjectiveKey), Does.StartWith(Line2En));
            Assert.That(Zh(copy.LostKey), Is.EqualTo(Line3Zh));
            Assert.That(En(copy.LostKey), Is.EqualTo(Line3En));
            Assert.That(Zh(copy.RetryKey), Is.EqualTo(Line4Zh));
            Assert.That(En(copy.RetryKey), Is.EqualTo(Line4En));
            Assert.That(Zh(copy.WonKey), Is.EqualTo(Line5Zh));
            Assert.That(En(copy.WonKey), Is.EqualTo(Line5En));
            Assert.That(Zh("m07.pier_battle.after_victory"), Is.EqualTo(Line6Zh));
            Assert.That(En("m07.pier_battle.after_victory"), Is.EqualTo(Line6En));
            Assert.That(Zh(copy.BackOffKey), Is.EqualTo(HandoverZh));
            foreach (string key in new[] { copy.TitleKey, copy.CancelKey, "m07.pier_battle.choice.take_pier" })
            {
                Assert.That(Zh(key), Is.Not.Empty.And.Not.EqualTo(key), key);
                Assert.That(En(key), Is.Not.Empty.And.Not.EqualTo(key), key);
            }

            // The canon sentence of SCENE_SCRIPT_M07 §一, word for word.
            Assert.That(File.ReadAllText("docs/narrative/SCENE_SCRIPT_M07.md"), Does.Contain("〔分岔·强行突围〕" + Line6Zh));

            // No inline zh/en literals for the new lines.
            string battle = File.ReadAllText("Assets/Game/Runtime/Story/Main/M07/M07PierBattle.cs");
            string night = File.ReadAllText("Assets/Game/Runtime/Story/Main/M07/M07ExtractionNightView.cs");
            Assert.That(battle, Does.Not.Contain("zh ?"));
            foreach (string line in new[] { "掩体后面的人", "押运队", "栈桥拿下了", "重新整队", "夺下栈桥和巡逻艇",
                Line1En, Line3En, Line5En, Line6En, "Escort guard", "Volunteer A" })
            {
                Assert.That(battle, Does.Not.Contain(line), line);
                Assert.That(night, Does.Not.Contain(line), line);
            }
        }

        // ---- 9. Damage only through ORK (source lint) -------------------------

        [Test]
        public void PierBattleSourcesNeverWriteHp()
        {
            foreach (string path in new[]
            {
                "Assets/Game/Runtime/Story/Main/M07/M07PierBattle.cs",
                "Assets/Game/Runtime/Story/Main/M07/M07ExtractionNightView.cs",
                "Assets/Game/Runtime/Story/Main/M07/M07ExtractionNightHost.cs"
            })
            {
                string source = File.ReadAllText(path);
                Assert.That(source, Does.Not.Contain(".InitValue("), path);
                Assert.That(source, Does.Not.Contain("SetValue("), path);
                Assert.That(source, Does.Not.Contain("HealthStatusIndex"), path);
            }
        }

        // ---- 11 (layout half). The HUD never covers the fight band ------------

        private static Rect WorldRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(
                Mathf.Min(corners[0].x, corners[2].x), Mathf.Min(corners[0].y, corners[2].y),
                Mathf.Max(corners[0].x, corners[2].x), Mathf.Max(corners[0].y, corners[2].y));
        }

        /// <summary>
        /// Every HUD rect (heading, objective, log, prompt, cards, visible
        /// buttons) clears every fighter, the miners and their cover, and the
        /// gangway; those stay inside the arena band, apart from one another.
        /// </summary>
        internal static void AssertHudClearsArena(RpgSkirmishView view, string context)
        {
            Canvas.ForceUpdateCanvases();
            Assert.That(view.Arena, Is.Not.Null, context);
            Assert.That(view.ArenaFighters.Count, Is.EqualTo(6), context);
            Assert.That(view.ArenaSheltered.Count, Is.EqualTo(3), context + ": cover and two miners");
            Assert.That(view.ArenaGoal, Is.Not.Null, context);
            var guarded = new List<RectTransform>(view.ArenaFighters);
            guarded.AddRange(view.ArenaSheltered);
            guarded.Add(view.ArenaGoal);
            Rect arena = WorldRect(view.Arena);
            Rect panel = WorldRect(view.Panel);
            Assert.That(panel.Contains(arena.min) && panel.Contains(arena.max - new Vector2(0.01f, 0.01f)), Is.True,
                context + ": the arena stays inside the panel");
            foreach (RectTransform hud in view.HudRects)
            {
                Rect h = WorldRect(hud);
                Assert.That(h.Overlaps(arena), Is.False, $"{context}: {hud.name} overlaps the arena band");
                foreach (RectTransform figure in guarded)
                    Assert.That(h.Overlaps(WorldRect(figure)), Is.False, $"{context}: {hud.name} covers {figure.name}");
            }
            for (int i = 0; i < guarded.Count; i++)
            {
                Rect a = WorldRect(guarded[i]);
                Assert.That(a.width > 1f && a.height > 1f, Is.True, $"{context}: {guarded[i].name} is drawn");
                Assert.That(a.xMin >= arena.xMin - 0.01f && a.xMax <= arena.xMax + 0.01f &&
                    a.yMin >= arena.yMin - 0.01f && a.yMax <= arena.yMax + 0.01f, Is.True,
                    $"{context}: {guarded[i].name} stays in the arena");
                for (int j = i + 1; j < guarded.Count; j++)
                {
                    bool bothSheltered = guarded[i].name.Contains("sheltered") && guarded[j].name.Contains("sheltered");
                    if (!bothSheltered)
                        Assert.That(a.Overlaps(WorldRect(guarded[j])), Is.False,
                            $"{context}: {guarded[i].name} overlaps {guarded[j].name}");
                }
            }
        }

        [Test]
        public void WithoutOrkTheFightStepsBackAndTheRouteCommitsAsBefore()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            WithLanguage(RpgUiLocalization.Chinese, () =>
            {
                using (var night = new Night(M06RescuePlan.ForceBreakout, offerPierBattle: true, fakeBattle: false))
                {
                    M07ExtractionNightView view = night.View;
                    LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("Story skirmish unavailable"));
                    Press(view, view.ExecutePlanButton);
                    M07PierBattle battle = night.Host.ActivePierBattle;
                    Assert.That(battle, Is.Not.Null);
                    Assert.That(view.PierBattleActive, Is.True);
                    Assert.That(battle.Runner.Phase, Is.EqualTo(RpgSkirmishPhase.Unavailable));
                    Assert.That(battle.View.Commands[0].gameObject.activeSelf, Is.True);
                    Assert.That(battle.View.Commands[1].gameObject.activeSelf, Is.False);
                    Assert.That(Label(battle.View.Commands[0]), Is.EqualTo("退回栈桥下"));
                    battle.View.LayoutForViewportAspect(16f / 9f);
                    AssertHudClearsArena(battle.View, "16:9");
                    battle.View.LayoutForViewportAspect(320f / 800f);
                    AssertHudClearsArena(battle.View, "320x800");
                    view.LayoutForViewportAspect(16f / 9f);
                    AssertHudClearsArena(battle.View, "16:9 through the night view");

                    battle.View.Commands[0].onClick.Invoke();
                    Assert.That(battle.IsDisposed, Is.True);
                    Assert.That(night.Host.ActivePierBattle, Is.Null);
                    Assert.That(view.PierBattleActive, Is.False);
                    Assert.That(view.Panel.gameObject.activeInHierarchy, Is.True);
                    Assert.That(night.Session.Stage, Is.EqualTo(M07ExtractionStage.RouteExecution));
                    Assert.That(view.OffersPierBattle, Is.False, "Without ORK the plan's route commits as before.");
                    Assert.That(Label(view.ExecutePlanButton), Is.EqualTo("照计划走，动手。"));
                    Assert.That(night.Writes, Is.Empty);
                    Press(view, view.ExecutePlanButton);
                    Assert.That(night.Session.ExecutedRoute, Is.EqualTo(M07ExecutedRoute.ForceBreakout));
                    Assert.That(view.PierTaken, Is.False);
                    Assert.That(view.Pager.FullText, Does.Not.Contain(Line6Zh));
                }
            });
        }
    }
}
