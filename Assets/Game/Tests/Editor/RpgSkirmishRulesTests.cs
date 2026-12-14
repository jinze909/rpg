using System;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    /// <summary>The RC-05 skirmish numbers of docs/gameplay/STORY_ENCOUNTERS.md.</summary>
    public sealed class RpgSkirmishRulesTests
    {
        private const int You = RC05MountainSkirmish.You;
        private const int Hao = RC05MountainSkirmish.HaoLie;
        private const int Zheng = RC05MountainSkirmish.ZhengYuan;
        private const int Lead = RC05MountainSkirmish.LeadBailiff;
        private const int A = RC05MountainSkirmish.BailiffA;
        private const int B = RC05MountainSkirmish.BailiffB;

        private static RpgSkirmishCommand S(int enemy) => RpgSkirmishCommand.Strike(enemy);
        private static RpgSkirmishCommand Sp(int target = -1) => RpgSkirmishCommand.Special(target);

        [Test]
        public void OpeningCardsShowEveryBeatOfTheFirstRound()
        {
            var rules = RC05MountainSkirmish.CreateRules();
            var start = rules.Initial();
            Assert.That(start.AllyHp(You), Is.EqualTo(14));
            Assert.That(start.AllyHp(Hao), Is.EqualTo(12));
            Assert.That(start.AllyHp(Zheng), Is.EqualTo(9));
            Assert.That(start.EnemyHp(Lead), Is.EqualTo(13));
            Assert.That(rules.BeatFor(start, Lead).Kind, Is.EqualTo(RpgSkirmishBeatKind.Rally));
            Assert.That(rules.BeatFor(start, A).Target, Is.EqualTo(You));
            Assert.That(rules.BeatFor(start, B).Target, Is.EqualTo(Zheng));
            Assert.That(rules.IsLeaderScreened(start), Is.True);
            Assert.That(rules.StrikePreview(start, You, Lead), Is.EqualTo(2));
            Assert.That(rules.StrikePreview(start, You, A), Is.EqualTo(4));
        }

        [Test]
        public void PlannedLineWinsInThreeRoundsAndEveryPreviewIsTheResult()
        {
            var rules = RC05MountainSkirmish.CreateRules();
            var state = rules.Initial();

            // R1: clear the first bailiff, call out the second one's swing.
            var r1 = rules.Step(state, new[] { S(A), S(A), Sp(B) });
            Assert.That(r1.Next.EnemyHp(A), Is.EqualTo(0));
            Assert.That(r1.Next.EnemyHp(B), Is.EqualTo(6));
            Assert.That(r1.AllyLoss(You) + r1.AllyLoss(Hao) + r1.AllyLoss(Zheng), Is.EqualTo(0));
            Assert.That(r1.Outcome, Is.EqualTo(RpgSkirmishOutcome.Ongoing));

            // R2: the call-out rests; the leader's heavy swing on Hao Lie lands.
            Assert.That(rules.IsLegal(r1.Next, Zheng, Sp(Lead)), Is.False);
            RpgSkirmishBeat heavy = rules.BeatFor(r1.Next, Lead);
            Assert.That(heavy.Kind, Is.EqualTo(RpgSkirmishBeatKind.Hit));
            Assert.That(heavy.Target, Is.EqualTo(Hao));
            Assert.That(heavy.Damage, Is.EqualTo(8));
            var r2 = rules.Step(r1.Next, new[] { S(B), S(B), S(Lead) });
            Assert.That(r2.Next.EnemyHp(B), Is.EqualTo(0));
            Assert.That(r2.EnemyLoss(Lead), Is.EqualTo(3), "Bailiff B fell first, so the leader stood unscreened.");
            Assert.That(r2.AllyLoss(Hao), Is.EqualTo(8));

            var r3 = rules.Step(r2.Next, new[] { S(Lead), S(Lead), S(Lead) });
            Assert.That(r3.Outcome, Is.EqualTo(RpgSkirmishOutcome.Won));
            Assert.That(r3.Next.AllyHp(Hao), Is.EqualTo(4));
        }

        [Test]
        public void CoverTakesTheHitHalvedAndCountOffTakesOneMore()
        {
            var rules = RC05MountainSkirmish.CreateRules();
            var r1 = rules.Step(rules.Initial(), new[] { S(A), S(A), Sp(B) });
            var covered = rules.Step(r1.Next, new[] { Sp(Hao), Sp(), S(B) });
            // Leader 8 on Hao Lie -> you, halved to 4, minus 1 for the count-off.
            // Bailiff B 3 on Hao Lie -> you, halved to 1, minus 1 = 0.
            Assert.That(covered.AllyLoss(Hao), Is.EqualTo(0));
            Assert.That(covered.AllyLoss(You), Is.EqualTo(3));
            bool sawCovered = false;
            foreach (RpgSkirmishEvent line in covered.Events)
                sawCovered |= line.Kind == RpgSkirmishEventKind.Hit && line.Covered && line.Target == You;
            Assert.That(sawCovered, Is.True);
        }

        [Test]
        public void CallOutMakesTheSwingMissAndRestsOneRound()
        {
            var rules = RC05MountainSkirmish.CreateRules();
            var r1 = rules.Step(rules.Initial(), new[] { S(A), S(A), Sp(B) });
            Assert.That(r1.AllyLoss(Zheng), Is.EqualTo(0));
            Assert.That(rules.CanUseSpecial(r1.Next, Zheng), Is.False);
            var r2 = rules.Step(r1.Next, new[] { S(B), S(B), S(Lead) });
            Assert.That(rules.CanUseSpecial(r2.Next, Zheng), Is.True);
        }

        [Test]
        public void DrivingBackTheLeaderMakesTheRestStandDown()
        {
            var rules = RC05MountainSkirmish.CreateRules();
            var state = rules.Initial();
            // Three rounds of brute force on the screened leader: 4 a round.
            RpgSkirmishStep step = null;
            for (int i = 0; i < 4; i++)
            {
                var commands = new RpgSkirmishCommand[3];
                for (int ally = 0; ally < 3; ally++)
                    commands[ally] = state.IsAllyUp(ally) ? S(Lead) : S(-1);
                step = rules.Step(state, commands);
                state = step.Next;
                if (step.Outcome != RpgSkirmishOutcome.Ongoing) break;
            }
            Assert.That(step.Outcome, Is.EqualTo(RpgSkirmishOutcome.Won));
            for (int e = 0; e < 3; e++)
                Assert.That(state.EnemyHp(e), Is.EqualTo(0));
            Assert.That(state.AllyHp(Zheng), Is.EqualTo(0), "Brute force costs Zheng Yuan.");
            bool stoodDown = false;
            foreach (RpgSkirmishEvent line in step.Events)
                stoodDown |= line.Kind == RpgSkirmishEventKind.StandDown;
            Assert.That(stoodDown, Is.True);
        }

        [Test]
        public void ThePartyLosesOnlyWhenAllThreeAreDrivenBack()
        {
            var rules = RC05MountainSkirmish.CreateRules();
            var state = rules.Initial();
            RpgSkirmishStep step = null;
            for (int i = 0; i < 30 && rules.OutcomeOf(state) == RpgSkirmishOutcome.Ongoing; i++)
            {
                step = rules.Step(state, PassiveCommands(rules, state));
                if (step.Outcome == RpgSkirmishOutcome.Ongoing)
                    Assert.That(state.IsAllyUp(You) || state.IsAllyUp(Hao) || state.IsAllyUp(Zheng), Is.True);
                state = step.Next;
            }
            Assert.That(rules.OutcomeOf(state), Is.EqualTo(RpgSkirmishOutcome.Lost));
            Assert.That(state.EnemyHp(Lead), Is.GreaterThan(0));
        }

        /// <summary>A losing line also used by the ORK PlayMode test.</summary>
        public static RpgSkirmishCommand[] PassiveCommands(RpgSkirmishRules rules, RpgSkirmishState state)
        {
            var commands = new RpgSkirmishCommand[3];
            commands[You] = state.IsAllyUp(Hao) ? Sp(Hao) : state.IsAllyUp(Zheng) ? Sp(Zheng) : S(Lead);
            if (!rules.IsLegal(state, You, commands[You])) commands[You] = S(Lead);
            commands[Hao] = Sp();
            commands[Zheng] = S(Lead);
            return commands;
        }

        [Test]
        public void IllegalCommandsAreRefusedWithoutChangingTheState()
        {
            var rules = RC05MountainSkirmish.CreateRules();
            var start = rules.Initial();
            Assert.That(rules.IsLegal(start, You, Sp(You)), Is.False, "No covering yourself.");
            Assert.That(rules.IsLegal(start, You, S(7)), Is.False);
            Assert.That(rules.IsLegal(start, Zheng, Sp(9)), Is.False);
            Assert.Throws<ArgumentException>(() => rules.Step(start, new[] { Sp(You), S(A), S(A) }));
            Assert.That(start.EnemyHp(A), Is.EqualTo(6));
            Assert.That(start.Round, Is.EqualTo(0));
        }
    }
}
