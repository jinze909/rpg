using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    // UI text fonts resolve through RpgUiLocalization.ResolveUiTextFont().
    // Files still carrying their own built-in fallback are listed below and
    // migrate in later steps; the list may only shrink.
    public sealed class RpgUiTextFontGuardTests
    {
        private const string RuntimeSources = "Assets/Game/Runtime";
        private const string BuiltinFontCall = "GetBuiltinResource<Font>";
        private const string FontOwner = "Assets/Game/Runtime/Core/Localization/RpgUiLocalization.cs";

        private static readonly string[] PendingBuiltinFontFiles =
        {
            "Assets/Game/Runtime/Sandbox/EchoWellTrial/EchoWellLargeMapExplorationHost.cs",
            "Assets/Game/Runtime/Sandbox/EchoWellTrial/EchoWellRescueAftermath.cs",
            "Assets/Game/Runtime/Sandbox/EchoWellTrial/EchoWellView.cs",
            "Assets/Game/Runtime/Sandbox/EchoWellTrial/RoleCombatView.cs",
            "Assets/Game/Runtime/Story/Main/M14/M14FinalPassageView.cs",
            "Assets/Game/Runtime/Story/Regional/RC01/RC01ChenYanView.cs",
            "Assets/Game/Runtime/Story/Regional/RC02/RC02ZhengYuanView.cs",
            "Assets/Game/Runtime/Story/Regional/RC03/RC03BaijiMineView.cs",
            "Assets/Game/Runtime/Story/Regional/RC04/RC04ReefListeningView.cs",
            "Assets/Game/Runtime/Story/Regional/RC04/RC04ReefResolutionView.cs",
            "Assets/Game/Runtime/Story/Regional/RC05/RC05ThirdSquadView.cs",
            "Assets/Game/Runtime/Story/Regional/ST01/ST01TheaterChoiceView.cs",
            "Assets/Game/Runtime/Story/Regional/ST02/ST02RiverLanternsView.cs",
            "Assets/Game/Runtime/Story/Regional/ST03/ST03BathhouseView.cs",
            "Assets/Game/Runtime/Story/Regional/ST04/ST04EchoValleyView.cs",
            "Assets/Game/Runtime/Story/Regional/ST05/ST05TwoDoorsView.cs",
            "Assets/Game/Runtime/Story/Regional/ST06/ST06TaoJiHomecomingView.cs",
            "Assets/Game/Runtime/Story/S00/WhitewaterDefenseEncounter.cs",
            "Assets/Game/Runtime/UI/Hud/RpgLargeMapMinimapAndBeaconHud.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapBestiaryHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapBountyBoardHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapCacheAndShortcutHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapCampMerchantHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapCartographyReputationHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapDangerTacticalBriefHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapExpeditionMilestonesHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapExpeditionReadinessHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapFastTravelBeaconHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapFieldRumorAndLoreHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapFieldSupplyHotbarHud.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapMinimapHud.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapQuestJournalPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapQuickMenuDockHud.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapReconPulseHudBar.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapSaveSlotHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapStatusOverlayHud.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapTravelItineraryHudPanel.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapWeatherAdvisoryHudBadge.cs",
            "Assets/Game/Runtime/UI/Hud/RpgMapWorldGazetteerHudPanel.cs",
            "Assets/Game/Runtime/UI/Menus/RpgStoryPauseView.cs",
            "Assets/Game/Runtime/UI/Theme/RpgUiLabels.cs",
            "Assets/Game/Runtime/World/Map/RpgMapDiscoveryBannerAndLedger.cs",
        };

        [Test]
        public void BuiltinFontLookupStaysInTheLocalizationOwnerAndShrinkingAllowlist()
        {
            Assert.That(Directory.Exists(RuntimeSources), Is.True, RuntimeSources);
            Assert.That(PendingBuiltinFontFiles,
                Is.EqualTo(PendingBuiltinFontFiles.OrderBy(path => path, StringComparer.Ordinal).ToArray()),
                "Keep the pending allowlist sorted.");
            Assert.That(PendingBuiltinFontFiles.Distinct().Count(), Is.EqualTo(PendingBuiltinFontFiles.Length),
                "The pending allowlist must not repeat a file.");

            var pending = new HashSet<string>(PendingBuiltinFontFiles, StringComparer.Ordinal);
            var offenders = new List<string>();
            var found = new HashSet<string>(StringComparer.Ordinal);
            foreach (string file in Directory.GetFiles(RuntimeSources, "*.cs", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                if (!File.ReadAllText(file).Contains(BuiltinFontCall))
                    continue;
                found.Add(path);
                if (path != FontOwner && !pending.Contains(path))
                    offenders.Add(path);
            }

            Assert.That(found.Contains(FontOwner), Is.True,
                FontOwner + " should own the built-in fallback font lookup.");
            Assert.That(offenders, Is.Empty,
                "Resolve UI text fonts with RpgUiLocalization.ResolveUiTextFont() instead of " +
                BuiltinFontCall + ": " + string.Join(", ", offenders));
            string[] stale = PendingBuiltinFontFiles.Where(path => !found.Contains(path)).ToArray();
            Assert.That(stale, Is.Empty,
                "These files no longer look up the built-in font; remove them from the allowlist: " +
                string.Join(", ", stale));
        }

        [Test]
        public void ResolveUiTextFontReturnsThePinnedPixelFontInEnglishAndChinese()
        {
            Font pinned = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.That(pinned, Is.Not.Null, "The pinned pixel font Fonts/RpgCjk must exist.");
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(RpgUiLocalization.ResolveUiTextFont(), Is.SameAs(pinned),
                    "English UI text uses the pinned pixel font.");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(RpgUiLocalization.ResolveUiTextFont(), Is.SameAs(pinned),
                    "Chinese UI text uses the pinned pixel font.");
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }
    }
}
