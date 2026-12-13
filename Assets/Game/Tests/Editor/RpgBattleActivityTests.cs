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

        private sealed class FakeSource : IRpgBattleActivitySource
        {
            public bool Running;
            public bool IsBattleInProgress => Running;
        }

        private sealed class TurnSource : IRpgBattleTurnSource, IRpgBattleTurnSignals
        {
            public bool Running;
            public bool OwnsImpacts;
            public bool IsBattleInProgress => Running;
            public bool PresentsResolvedActions => OwnsImpacts;
            public IRpgBattleTurnSignals Signals => this;
            public event System.Action<int> ActorChanged;
            public void Act(int slot) => ActorChanged?.Invoke(slot);
            public RpgBattleTurn ReadTurn(int slot) => new RpgBattleTurn(slot, 3, slot < 0);
        }

        [Test]
        public void NeutralSourceOwnsArrivalAndTracksAllThreeSpearmenBeforeReleasingTurnCues()
        {
            string previousLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            var source = new TurnSource { OwnsImpacts = true };
            var host = new GameObject("Turn cue observer");
            var director = host.AddComponent<RpgBattleTurnIndicatorDirector>();
            try
            {
                RpgBattleActivity.Register(source);
                Assert.That(RpgBattleActivity.HasResolvedActionPresenter, Is.True);
                Assert.That(RpgBattleActivity.CurrentTurnSource, Is.Null);
                source.Running = true;
                Assert.That(RpgBattleActivity.CurrentTurnSource, Is.SameAs(source));
                director.RefreshLiveBattleState();
                Assert.That(director.CurrentPhase, Is.EqualTo(BattleTurnPhase.PlayerPhase));

                source.Act(0);
                Assert.That(director.CurrentPhase, Is.EqualTo(BattleTurnPhase.EnemyPhase));
                Assert.That(director.CurrentLabel, Is.EqualTo("ENEMY 1/3"));
                source.Act(1);
                Assert.That(director.CurrentLabel, Is.EqualTo("ENEMY 2/3"));
                source.Act(2);
                Assert.That(director.CurrentLabel, Is.EqualTo("ENEMY 3/3"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                source.Act(2);
                Assert.That(director.CurrentLabel, Is.EqualTo("敌方行动 · 3/3"),
                    "The live actor signal must refresh the active language as well as the enemy slot.");

                source.Act(-1);
                Assert.That(director.CurrentPhase, Is.EqualTo(BattleTurnPhase.PlayerPhase));
                RpgBattleActivity.Unregister(source);
                director.RefreshLiveBattleState();
                source.Act(0);
                Assert.That(director.CurrentPhase, Is.EqualTo(BattleTurnPhase.Hidden));
                Assert.That(RpgBattleActivity.HasResolvedActionPresenter, Is.False);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
                RpgBattleActivity.Unregister(source);
                director.CleanupVisuals();
                Object.DestroyImmediate(host);
            }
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
            foreach (var path in new[] {
                "Assets/Game/Runtime/Presentation/Live/RpgLiveCombatBladeSlashAndHitFlashOverhaul.cs",
                "Assets/Game/Runtime/Presentation/Live/RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul.cs" })
                Assert.That(roleEncounter.IsMatch(File.ReadAllText(path)), Is.False, path);
            foreach (string file in files)
            {
                Assert.That(roleEncounter.IsMatch(File.ReadAllText(file)), Is.False,
                    file + " should ask RpgBattleActivity.AnyBattleInProgress() instead of naming OrkRoleEncounter.");
            }
        }
    }
}
