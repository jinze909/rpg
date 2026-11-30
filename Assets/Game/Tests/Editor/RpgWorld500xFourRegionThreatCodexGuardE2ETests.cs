using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Soundwell;

namespace Rpg.Tests.Editor
{
    public sealed class RpgWorld500xFourRegionThreatCodexGuardE2ETests
    {
        [Test]
        public void AllFourRegions_DossierReadRejectsForeignOrNonDangerMarkerBeforeStoreAccess()
        {
            var specs = RpgExpandedWorldScale.AllSpecs;
            Assert.AreEqual(4, specs.Count);
            for (int r = 0; r < specs.Count; r++)
            {
                var localId = specs[r].MapId;
                var foreignId = specs[(r + 1) % specs.Count].MapId;
                var local = RpgWorld500xMapLayout.Build(localId);
                var foreign = RpgWorld500xMapLayout.Build(foreignId);
                var catalog = new RpgWorld500xThreatCodexService();
                var localDanger = catalog.BuildMapDossiers(local)[0];
                var foreignDanger = catalog.BuildMapDossiers(foreign)[0];
                string ordinary = null;
                foreach (var marker in local.Markers)
                    if (marker.Category != RpgMapMarkerCategory.DangerZone)
                    {
                        ordinary = marker.Id;
                        break;
                    }
                Assert.IsNotNull(ordinary);

                var facts = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    [foreignDanger.CodexMakinomKey] = 1,
                    [RpgWorld500xThreatCodexService.CodexKey(ordinary)] = 1,
                    [RpgWorld500xThreatCodexService.CodexKey("not-a-real-marker")] = 1
                };
                int reads = 0, writes = 0, rewards = 0;
                var codex = new RpgWorld500xThreatCodexService(
                    k => { reads++; return facts.TryGetValue(k, out int value) ? value : 0; },
                    (k, v) => { writes++; facts[k] = v; }, _ => rewards++);

                foreach (string invalid in new[] { foreignDanger.MarkerId, ordinary, "not-a-real-marker", "", null })
                {
                    var rejected = codex.GetDossier(localId, invalid);
                    Assert.IsTrue(string.IsNullOrEmpty(rejected.MarkerId));
                    Assert.IsTrue(string.IsNullOrEmpty(rejected.Profile.ProfileId));
                    Assert.IsFalse(rejected.IsStudied);
                }
                Assert.IsTrue(string.IsNullOrEmpty(
                    codex.GetDossier((RpgWorldMapId)255, localDanger.MarkerId).MarkerId));
                Assert.AreEqual(0, reads);
                Assert.AreEqual(0, writes);
                Assert.AreEqual(0, rewards);
                Assert.AreEqual(3, facts.Count);

                var foreignRead = codex.GetDossier(foreignId, foreignDanger.MarkerId);
                Assert.IsTrue(foreignRead.IsStudied);
                Assert.AreEqual(foreignId, foreignRead.Profile.MapId);
                Assert.IsFalse(codex.GetDossier(localId, localDanger.MarkerId).IsStudied);
                Assert.IsTrue(codex.TryRecordDangerZoneStudied(localId, localDanger.MarkerId, out _));
                Assert.IsTrue(codex.GetDossier(localId, localDanger.MarkerId).IsStudied);
                Assert.AreEqual(1, writes);
                Assert.AreEqual(1, rewards);
                Assert.AreEqual(1, codex.BuildMapCodexSummary(local).StudiedCount);
            }
        }

        [Test]
        public void AllFourRegions_ThreatStudyRequiresConfirmedWriteAndBlocksNestedSettlement()
        {
            Assert.AreEqual(4, RpgExpandedWorldScale.AllSpecs.Count);
            foreach (var spec in RpgExpandedWorldScale.AllSpecs)
            {
                var layout = RpgWorld500xMapLayout.Build(spec.MapId);
                var facts = new Dictionary<string, int>(StringComparer.Ordinal);
                var dossiers = new RpgWorld500xThreatCodexService().BuildMapDossiers(layout);
                Assert.GreaterOrEqual(dossiers.Count, 2, spec.MapId.ToString());
                string first = dossiers[0].MarkerId;
                string second = dossiers[1].MarkerId;
                string key = dossiers[0].CodexMakinomKey;
                int writes = 0, rewards = 0, nestedChecks = 0;
                bool reject = true, throwBeforeWrite = false;
                RpgWorld500xThreatCodexService codex = null;
                void CheckNested()
                {
                    nestedChecks++;
                    Assert.IsFalse(codex.TryRecordDangerZoneStudied(spec.MapId, second, out _));
                }
                codex = new RpgWorld500xThreatCodexService(k =>
                {
                    CheckNested();
                    return facts.TryGetValue(k, out int v) ? v : 0;
                }, (k, v) =>
                {
                    writes++;
                    CheckNested();
                    if (throwBeforeWrite) throw new InvalidOperationException("unavailable");
                    if (!reject) facts[k] = v;
                }, _ =>
                {
                    rewards++;
                    CheckNested();
                });

                Assert.IsFalse(codex.TryRecordDangerZoneStudied(spec.MapId, first, out var rejected));
                Assert.IsFalse(rejected.IsStudied);
                Assert.AreEqual(1, writes);
                Assert.AreEqual(0, rewards);
                Assert.IsEmpty(facts);

                throwBeforeWrite = true;
                Assert.Throws<InvalidOperationException>(() =>
                    codex.TryRecordDangerZoneStudied(spec.MapId, first, out _));
                Assert.AreEqual(2, writes);
                Assert.AreEqual(0, rewards);
                Assert.IsEmpty(facts);

                throwBeforeWrite = false;
                reject = false;
                Assert.IsTrue(codex.TryRecordDangerZoneStudied(spec.MapId, first, out var confirmed));
                Assert.IsTrue(confirmed.IsStudied);
                Assert.AreEqual(1, facts[key]);
                Assert.AreEqual(3, writes);
                Assert.AreEqual(1, rewards);
                Assert.AreEqual(1, facts.Count);
                Assert.IsFalse(codex.TryRecordDangerZoneStudied(spec.MapId, first, out _));
                Assert.AreEqual(3, writes);
                Assert.AreEqual(1, rewards);

                Assert.IsTrue(codex.TryRecordDangerZoneStudied(spec.MapId, second, out _));
                Assert.AreEqual(4, writes);
                Assert.AreEqual(2, rewards);
                Assert.AreEqual(2, facts.Count);
                Assert.Greater(nestedChecks, 0);
                var restored = new RpgWorld500xThreatCodexService(k =>
                    facts.TryGetValue(k, out int v) ? v : 0);
                Assert.IsTrue(restored.IsStudied(first));
                Assert.IsTrue(restored.IsStudied(second));
            }
        }

        [Test]
        public void AllFourRegions_ThreatCodexEnforcesDangerValidationReadOnlyGuardAndIdempotentStudy()
        {
            RpgWorldMapId[] regions =
            {
                RpgWorldMapId.Soundwell,
                RpgWorldMapId.RedSaltHarbor,
                RpgWorldMapId.WhitewaterCrossing,
                RpgWorldMapId.MineCamp
            };

            int verifiedRegions = 0;
            for (int r = 0; r < regions.Length; r++)
            {
                RpgWorldMapId mapId = regions[r];
                RpgWorldMapId otherMapId = regions[(r + 1) % regions.Length];

                var store = new Dictionary<string, int>(StringComparer.Ordinal);
                Func<string, int> read = k => store.TryGetValue(k, out int v) ? v : 0;
                int rewards = 0;

                var codex = new RpgWorld500xThreatCodexService(
                    read, (k, v) => store[k] = v, _ => rewards++);
                var readOnlyCodex = new RpgWorld500xThreatCodexService(
                    read, onDossierStudied: _ => rewards++);

                var map = RpgWorld500xMapLayout.Build(mapId);
                var dossiers = codex.BuildMapDossiers(map);
                Assert.IsNotEmpty(dossiers, "Expected danger dossiers in " + mapId);

                string ordinaryMarker = null;
                for (int i = 0; i < map.Markers.Count; i++)
                {
                    if (map.Markers[i].Category != RpgMapMarkerCategory.DangerZone)
                    {
                        ordinaryMarker = map.Markers[i].Id;
                        break;
                    }
                }

                Assert.IsNotNull(ordinaryMarker, "Expected non-danger marker in " + mapId);
                var firstDanger = dossiers[0];

                // Reject non-danger markers, unknown IDs, cross-region mismatches, invalid enums, and read-only instances.
                Assert.IsFalse(codex.TryRecordDangerZoneStudied(mapId, ordinaryMarker, out _));
                Assert.IsFalse(codex.TryRecordDangerZoneStudied(mapId, "not-a-real-marker", out _));
                Assert.IsFalse(codex.TryRecordDangerZoneStudied(otherMapId, firstDanger.MarkerId, out _));
                Assert.IsFalse(codex.TryRecordDangerZoneStudied((RpgWorldMapId)255, firstDanger.MarkerId, out _));
                Assert.IsFalse(readOnlyCodex.TryRecordDangerZoneStudied(mapId, firstDanger.MarkerId, out _));
                Assert.AreEqual(0, rewards);
                Assert.AreEqual(0, store.Count);

                // Study every real danger zone in the region idempotently.
                for (int i = 0; i < dossiers.Count; i++)
                {
                    var d = dossiers[i];
                    Assert.IsTrue(codex.TryRecordDangerZoneStudied(mapId, d.MarkerId, out var studied));
                    Assert.IsTrue(studied.IsStudied);
                    Assert.IsFalse(codex.TryRecordDangerZoneStudied(mapId, d.MarkerId, out _));
                    Assert.AreEqual(1, store[d.CodexMakinomKey]);
                }

                Assert.AreEqual(dossiers.Count, rewards);
                Assert.AreEqual(dossiers.Count, store.Count);
                verifiedRegions++;
            }

            Assert.AreEqual(4, verifiedRegions);
        }
    }
}
