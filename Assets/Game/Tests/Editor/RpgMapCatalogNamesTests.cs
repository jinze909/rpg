using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// The map catalog's places have English names in the UI string table, so
    /// English panels name a cache or a story spot in English rather than in
    /// Chinese (L10N-ZH-ONLY-001). The table's Chinese must stay the catalog's.
    /// </summary>
    public sealed class RpgMapCatalogNamesTests
    {
        private static readonly RpgWorldMapId[] Maps =
        {
            RpgWorldMapId.EchoWell, RpgWorldMapId.RedSaltHarbor,
            RpgWorldMapId.WhitewaterCrossing, RpgWorldMapId.MineCamp
        };

        private static IEnumerable<(string Id, string Zh)> CatalogNames()
        {
            foreach (RpgWorldMapId map in Maps)
            {
                foreach (RpgSupplyCacheDef c in RpgMapContentCatalog.GetCaches(map))
                    yield return (c.Id, c.TitleZh);
                foreach (RpgWorldShortcutDef s in RpgMapContentCatalog.GetShortcuts(map))
                    yield return (s.Id, s.TitleZh);
                foreach (RpgStorySpotDef s in RpgMapLivingWorldCatalog.GetStorySpots(map))
                    yield return (s.Id, s.TitleZh);
                foreach (RpgAmbientMicroEventZoneDef z in RpgMapLivingWorldCatalog.GetAmbientZones(map))
                    yield return (z.Id, z.CaptionZh);
            }
        }

        private static bool HasCjk(string value)
        {
            foreach (char c in value)
                if (c >= 0x3000 && c <= 0x9fff || c >= 0xff00 && c <= 0xffef)
                    return true;
            return false;
        }

        [Test]
        public void EveryCatalogPlaceHasAnEnglishNameAndTheTableKeepsItsChinese()
        {
            int count = 0;
            foreach (var (id, zh) in CatalogNames())
            {
                count++;
                string en = RpgMapCatalogNames.English(id);
                Assert.That(en, Is.Not.Empty, id + " has an English name.");
                Assert.That(HasCjk(en), Is.False, id + ": " + en);
                Assert.That(RpgUiLocalization.Get(RpgMapCatalogNames.KeyPrefix + id, RpgUiLocalization.Chinese),
                    Is.EqualTo(zh), id + " keeps the catalog's Chinese name in the table.");
            }
            Assert.That(count, Is.EqualTo(86));
            Assert.That(RpgMapCatalogNames.English("no-such-place"), Is.Empty);
        }

        [Test]
        public void ReconPingsCarryTheEnglishNameOfEveryKindOfPlace()
        {
            foreach (RpgWorldMapId map in Maps)
            {
                var targets = new List<(RpgMapReconPingKind Kind, string Id, Vector2Int Tile)>();
                IReadOnlyList<RpgSupplyCacheDef> caches = RpgMapContentCatalog.GetCaches(map);
                IReadOnlyList<RpgWorldShortcutDef> shortcuts = RpgMapContentCatalog.GetShortcuts(map);
                IReadOnlyList<RpgStorySpotDef> spots = RpgMapLivingWorldCatalog.GetStorySpots(map);
                IReadOnlyList<RpgAmbientMicroEventZoneDef> zones = RpgMapLivingWorldCatalog.GetAmbientZones(map);
                targets.Add((RpgMapReconPingKind.HiddenCache, caches[0].Id, caches[0].Tile));
                targets.Add((RpgMapReconPingKind.LockedShortcut, shortcuts[0].Id, shortcuts[0].TriggerTile));
                targets.Add((RpgMapReconPingKind.UninspectedStorySpot, spots[0].Id, spots[0].Tile));
                targets.Add((RpgMapReconPingKind.AmbientEventZone, zones[0].Id, zones[0].CenterTile));
                foreach (var target in targets)
                {
                    var scanner = new RpgMapFieldReconScannerService(cooldownSeconds: 0f);
                    var near = new Vector2(target.Tile.x + 0.5f, target.Tile.y + 0.5f);
                    Assert.That(scanner.TryPulseScan(map, near, 1f, out List<RpgMapReconPing> pings, out string _,
                        filterKind: target.Kind), Is.True, map + " " + target.Id);
                    RpgMapReconPing ping = pings.Find(p => p.EntityId == target.Id);
                    Assert.That(ping.EntityId, Is.EqualTo(target.Id), map + " finds " + target.Id);
                    Assert.That(ping.TitleEn, Is.EqualTo(RpgMapCatalogNames.English(target.Id)), target.Id);
                    Assert.That(ping.TitleEn, Is.Not.Empty, target.Id);
                }
            }
        }
    }
}
