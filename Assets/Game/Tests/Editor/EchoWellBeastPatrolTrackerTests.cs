using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class EchoWellBeastPatrolTrackerTests
    {
        [Test]
        public void BeastCyclesThroughEchoWellPatrolWaypointsWhenPlayerIsQuietOrFar()
        {
            EchoWellLargeMapLayout layout = EchoWellLargeMapLayout.Build();
            var acoustic = new EchoWellAcousticBreakTracker();
            var patrol = new EchoWellBeastPatrolTracker(layout, acoustic);

            Vector2 farPlayer = new Vector2(10.5f, 30.5f);
            Assert.That(patrol.State, Is.EqualTo(EchoWellBeastAlertState.Patrolling));
            int startWaypoint = patrol.CurrentWaypointIndex;

            for (int i = 0; i < 120; i++)
                patrol.Step(0.1f, farPlayer, playerMoved: false);

            Assert.That(patrol.CurrentWaypointIndex, Is.Not.EqualTo(startWaypoint));
            Assert.That(patrol.State, Is.EqualTo(EchoWellBeastAlertState.Patrolling));
        }

        [Test]
        public void DirectContactRefreshesPursuitTargetEvenWithoutAudibleMovement()
        {
            var layout = EchoWellLargeMapLayout.Build();
            var acoustic = new EchoWellAcousticBreakTracker();
            Assert.That(acoustic.ApplyAcousticCounter(CombatLockKind.WetClothMuffle), Is.True);
            var patrol = new EchoWellBeastPatrolTracker(layout, acoustic);
            int encounters = 0;
            patrol.EncounterTriggered += () => encounters++;

            Vector2 start = patrol.Position;
            Vector2 firstContact = start + new Vector2(0.8f, 0f);
            Vector2 latestContact = start + new Vector2(0f, 0.8f);
            patrol.Step(0.1f, firstContact, playerMoved: false);
            patrol.Step(0.1f, latestContact, playerMoved: false);
            Assert.That(encounters, Is.EqualTo(1), "Continuous contact must not duplicate the ORK handoff.");
            Assert.That(patrol.State, Is.EqualTo(EchoWellBeastAlertState.Alerted));
            Assert.That(patrol.Position, Is.EqualTo(start));

            Vector2 quietFarPlayer = start + new Vector2(12f, 12f);
            patrol.Step(0.1f, quietFarPlayer, playerMoved: false);
            Vector2 expected = Vector2.MoveTowards(start, latestContact, patrol.ChaseSpeedTilesPerSecond * 0.1f);
            Assert.That(Vector2.Distance(patrol.Position, expected), Is.LessThan(0.0001f),
                "Pursuit must use the latest actual contact rather than the map origin or first contact.");
            Assert.That(patrol.State, Is.EqualTo(EchoWellBeastAlertState.Alerted));

            patrol.Step(0.1f, quietFarPlayer, playerMoved: false);
            Assert.That(Vector2.Distance(patrol.Position, latestContact), Is.LessThan(0.0001f));
            Assert.That(patrol.State, Is.EqualTo(EchoWellBeastAlertState.Patrolling));
            Assert.That(encounters, Is.EqualTo(1));

            patrol.Step(0.1f, patrol.Position, playerMoved: false);
            Assert.That(encounters, Is.EqualTo(2), "A separate contact must still request the encounter.");
        }

        [Test]
        public void WetClothMuffleShrinksHearingRadiusAndPreventsMidRangeDetection()
        {
            EchoWellLargeMapLayout layout = EchoWellLargeMapLayout.Build();
            var acoustic = new EchoWellAcousticBreakTracker();
            var patrol = new EchoWellBeastPatrolTracker(layout, acoustic);

            // Player moving 5 tiles away is within BaseHearingRadiusTiles (7.0) -> Alerted.
            Vector2 midRangePlayer = patrol.Position + new Vector2(5.0f, 0f);
            Assert.That(patrol.ActiveHearingRadiusTiles,
                Is.EqualTo(EchoWellBeastPatrolTracker.BaseHearingRadiusTiles));
            patrol.Step(0.1f, midRangePlayer, playerMoved: true);
            Assert.That(patrol.State, Is.EqualTo(EchoWellBeastAlertState.Alerted));

            // With wet cloth applied on a fresh patrol, 5 tiles exceeds MuffledHearingRadiusTiles (2.5).
            var muffledAcoustic = new EchoWellAcousticBreakTracker();
            Assert.That(muffledAcoustic.ApplyAcousticCounter(CombatLockKind.WetClothMuffle), Is.True);
            var muffledPatrol = new EchoWellBeastPatrolTracker(layout, muffledAcoustic);
            Assert.That(muffledPatrol.ActiveHearingRadiusTiles,
                Is.EqualTo(EchoWellBeastPatrolTracker.MuffledHearingRadiusTiles));

            Vector2 fiveTilesAway = muffledPatrol.Position + new Vector2(5.0f, 0f);
            muffledPatrol.Step(0.1f, fiveTilesAway, playerMoved: true);
            Assert.That(muffledPatrol.State, Is.EqualTo(EchoWellBeastAlertState.Patrolling));
        }

        [Test]
        public void BronzeBellLuresBeastAndBrokenStateBlocksEncounterForNonViolentEscape()
        {
            EchoWellLargeMapLayout layout = EchoWellLargeMapLayout.Build();
            var acoustic = new EchoWellAcousticBreakTracker();
            var patrol = new EchoWellBeastPatrolTracker(layout, acoustic);
            int encounterCount = 0;
            patrol.EncounterTriggered += () => encounterCount++;

            // Ring bronze bell -> beast moves toward BronzeBellTile (80, 34).
            float startDistToBell = Vector2.Distance(
                patrol.Position, new Vector2(layout.BronzeBellTile.x + 0.5f, layout.BronzeBellTile.y + 0.5f));
            patrol.NotifyBronzeBellRung(layout.BronzeBellTile, investigateSeconds: 2.0f);
            Assert.That(patrol.State, Is.EqualTo(EchoWellBeastAlertState.InvestigatingBell));

            for (int i = 0; i < 40; i++)
                patrol.Step(0.1f, new Vector2(10.5f, 30.5f), playerMoved: false);

            float afterDistToBell = Vector2.Distance(
                patrol.Position, new Vector2(layout.BronzeBellTile.x + 0.5f, layout.BronzeBellTile.y + 0.5f));
            Assert.That(afterDistToBell, Is.LessThan(startDistToBell - 10f));

            // Break both acoustic locks -> beast enters StaggeredBroken and never triggers encounter at contact.
            Assert.That(acoustic.ApplyAcousticCounter(CombatLockKind.WetClothMuffle), Is.True);
            Assert.That(acoustic.ApplyAcousticCounter(CombatLockKind.DecoyBellRing), Is.True);
            Assert.That(acoustic.IsBeastBroken, Is.True);

            Vector2 frozenPos = patrol.Position;
            patrol.Step(0.2f, frozenPos, playerMoved: true);
            Assert.That(patrol.State, Is.EqualTo(EchoWellBeastAlertState.StaggeredBroken));
            Assert.That(patrol.Position, Is.EqualTo(frozenPos));
            Assert.That(encounterCount, Is.Zero,
                "A staggered/broken beast must preserve the non-violent escape window.");

            // After cycle reset, contact triggers ORK encounter handoff once.
            acoustic.ResetCycle();
            patrol.Step(0.1f, frozenPos, playerMoved: true);
            Assert.That(encounterCount, Is.EqualTo(1));

            Assert.Throws<ArgumentNullException>(() =>
                new EchoWellBeastPatrolTracker(null, acoustic));
            Assert.Throws<ArgumentNullException>(() =>
                new EchoWellBeastPatrolTracker(layout, null));
        }
    }
}
