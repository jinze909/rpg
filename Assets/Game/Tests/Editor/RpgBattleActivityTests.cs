using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// EditMode coverage for the battle-activity registry that replaced the
    /// per-director FindObjectsByType scans. EditMode cannot start a real ORK
    /// battle and does not run OnEnable/OnDisable for these components, so the
    /// positive "battle running" path is covered by a plain C# fake source;
    /// the real encounters are checked for their negative predicates (idle,
    /// disabled, missing bridge) and for destroyed-object pruning.
    /// </summary>
    public sealed class RpgBattleActivityTests
    {
        private const string DirectorsPath = "Assets/Game/Runtime/Presentation/Directors";
        private const string RolePhaseDirector = "RpgBattleTurnIndicatorDirector.cs";

        private sealed class FakeSource : IRpgBattleActivitySource
        {
            public bool Running;
            public bool IsBattleInProgress => Running;
        }

        [Test]
        public void RegisteredSourceCountsOnlyWhileRunningAndUntilUnregistered()
        {
            Assert.That(RpgBattleActivity.AnyBattleInProgress(), Is.False,
                "EditMode starts without a live battle source.");
            RpgBattleActivity.AnyBattleInProgress(); // prune destroyed leftovers first
            int baseline = RpgBattleActivity.RegisteredCount;
            var source = new FakeSource();
            try
            {
                RpgBattleActivity.Register(source);
                RpgBattleActivity.Register(source);
                RpgBattleActivity.Register(null);
                Assert.That(RpgBattleActivity.RegisteredCount, Is.EqualTo(baseline + 1),
                    "Duplicate and null registrations are ignored.");
                Assert.That(RpgBattleActivity.AnyBattleInProgress(), Is.False);

                source.Running = true;
                Assert.That(RpgBattleActivity.AnyBattleInProgress(), Is.True);

                RpgBattleActivity.Unregister(source);
                RpgBattleActivity.Unregister(null);
                Assert.That(RpgBattleActivity.RegisteredCount, Is.EqualTo(baseline));
                Assert.That(RpgBattleActivity.AnyBattleInProgress(), Is.False,
                    "An unregistered source no longer counts even while it reports a battle.");
            }
            finally
            {
                RpgBattleActivity.Unregister(source);
            }
        }

        [Test]
        public void DestroyedUnitySourceIsDroppedFromTheRegistry()
        {
            RpgBattleActivity.AnyBattleInProgress(); // prune destroyed leftovers first
            int baseline = RpgBattleActivity.RegisteredCount;
            var host = new GameObject("Destroyed battle source");
            var encounter = host.AddComponent<OrkRoleEncounter>();
            try
            {
                RpgBattleActivity.Register(encounter);
                Assert.That(RpgBattleActivity.RegisteredCount, Is.EqualTo(baseline + 1));

                Object.DestroyImmediate(host);
                host = null;
                Assert.That(RpgBattleActivity.AnyBattleInProgress(), Is.False);
                Assert.That(RpgBattleActivity.RegisteredCount, Is.EqualTo(baseline),
                    "A destroyed encounter that missed OnDisable is pruned, not leaked.");

                RpgBattleActivity.Register(encounter);
                Assert.That(RpgBattleActivity.RegisteredCount, Is.EqualTo(baseline),
                    "A destroyed encounter cannot be registered again.");
            }
            finally
            {
                RpgBattleActivity.Unregister(encounter);
                if (host != null)
                    Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void IdleOrDisabledRoleEncounterIsNotABattle()
        {
            Assert.That(typeof(IRpgBattleActivitySource).IsAssignableFrom(typeof(OrkRoleEncounter)), Is.True);
            var host = new GameObject("Idle role encounter");
            var encounter = host.AddComponent<OrkRoleEncounter>();
            IRpgBattleActivitySource source = encounter;
            try
            {
                RpgBattleActivity.Register(encounter);
                Assert.That(encounter.IsActive, Is.False);
                Assert.That(source.IsBattleInProgress, Is.False, "An unconfigured encounter is idle.");

                encounter.enabled = false;
                Assert.That(source.IsBattleInProgress, Is.False, "A disabled encounter is never counted.");
                Assert.That(RpgBattleActivity.AnyBattleInProgress(), Is.False);
            }
            finally
            {
                RpgBattleActivity.Unregister(encounter);
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void DisabledOrBridgelessWhitewaterDefenceIsNotABattle()
        {
            Assert.That(typeof(IRpgBattleActivitySource).IsAssignableFrom(typeof(WhitewaterDefenseEncounter)), Is.True);
            FieldInfo activeField = typeof(WhitewaterDefenseEncounter).GetField("active",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(activeField, Is.Not.Null);

            var bridgeless = new GameObject("Bridgeless S00 defence");
            var withBridge = new GameObject("Idle-bridge S00 defence");
            var lonely = bridgeless.AddComponent<WhitewaterDefenseEncounter>();
            withBridge.AddComponent<OrkPartyBridge>();
            var defence = withBridge.AddComponent<WhitewaterDefenseEncounter>();
            try
            {
                RpgBattleActivity.Register(lonely);
                RpgBattleActivity.Register(defence);

                // Latched active but no OrkPartyBridge sibling: null-safe false.
                activeField.SetValue(lonely, true);
                Assert.That(((IRpgBattleActivitySource)lonely).IsBattleInProgress, Is.False);

                // Latched active with a bridge whose ORK battle has not started.
                activeField.SetValue(defence, true);
                Assert.That(((IRpgBattleActivitySource)defence).IsBattleInProgress, Is.False);

                // A disabled defence is excluded before the bridge is consulted.
                defence.enabled = false;
                Assert.That(((IRpgBattleActivitySource)defence).IsBattleInProgress, Is.False);
                Assert.That(RpgBattleActivity.AnyBattleInProgress(), Is.False);
            }
            finally
            {
                activeField.SetValue(lonely, false);
                activeField.SetValue(defence, false);
                RpgBattleActivity.Unregister(lonely);
                RpgBattleActivity.Unregister(defence);
                Object.DestroyImmediate(bridgeless);
                Object.DestroyImmediate(withBridge);
            }
        }

        [Test]
        public void PresentationDirectorsDoNotNameTheEchoWellRoleEncounter()
        {
            Assert.That(Directory.Exists(DirectorsPath), Is.True, DirectorsPath);
            string[] files = Directory.GetFiles(DirectorsPath, "*.cs", SearchOption.AllDirectories);
            Assert.That(files.Length, Is.GreaterThan(0));
            var roleEncounter = new Regex(@"\b(OrkRoleEncounter|WhitewaterDefenseEncounter)\b");
            foreach (string file in files)
            {
                // The turn indicator reads role phases (enemy chooser, active
                // enemy action) that the plain activity gate cannot express.
                if (Path.GetFileName(file) == RolePhaseDirector)
                    continue;
                Assert.That(roleEncounter.IsMatch(File.ReadAllText(file)), Is.False,
                    file + " should ask RpgBattleActivity.AnyBattleInProgress() instead of naming OrkRoleEncounter.");
            }
        }
    }
}
