using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Guards the lazy creation of dormant presentation effects: these classes
    /// render only after an explicit trigger, so they must not create a
    /// DontDestroyOnLoad host (which runs Update every frame) at scene load.
    /// Their static <c>Instance</c> creates the host on first use in Play Mode.
    /// Effects that poll the scene or ORK on their own stay eager and are not
    /// listed here.
    /// </summary>
    public sealed class RpgLazyEffectHostTests
    {
        private static readonly string[] LazyEffectTypeNames =
        {
            "RpgAmbientLightShaftsDirector",
            "RpgBattleResolutionBannerDirector",
            "RpgBossBreakMeterDirector",
            "RpgCampfireWarmthGlowDirector",
            "RpgChapterTitleCardDirector",
            "RpgCharacterEmotionEmoteDirector",
            "RpgCombatHitSparkDirector",
            "RpgCompassLandmarkPipDirector",
            "RpgDialogueSpeakerPlateDirector",
            "RpgFloatingCombatPopupsDirector",
            "RpgInteractPromptBubbleDirector",
            "RpgLiveArchiveCandleDustMoteOverhaul",
            "RpgLiveArchiveSunbeamShimmerOverhaul",
            "RpgLiveAtlasCompassRoseTravelOverhaul",
            "RpgLiveBakeryChimneySmokeOverhaul",
            "RpgLiveBattleVictorySunburstCrestOverhaul",
            "RpgLiveBellResonanceRippleOverhaul",
            "RpgLiveCampfireEmberSmokeOverhaul",
            "RpgLiveChapterRibbonFlourishOverhaul",
            "RpgLiveCharacterEmotionBubbleOverhaul",
            "RpgLiveChestRelicBeamBurstOverhaul",
            "RpgLiveCliffsideSeedDriftOverhaul",
            "RpgLiveClocktowerBellChimeWaveOverhaul",
            "RpgLiveCoastalBreezeRibbonPetalOverhaul",
            "RpgLiveCoastalLanternFireflyDriftOverhaul",
            "RpgLiveCombatAmberAnvilSlamOverhaul",
            "RpgLiveCombatArcaneSigilCastOverhaul",
            "RpgLiveCombatArmorBreakShatterOverhaul",
            "RpgLiveCombatAzureTidalVortexOverhaul",
            "RpgLiveCombatBarrierAegisHexOverhaul",
            "RpgLiveCombatCelestialResonanceFinaleOverhaul",
            "RpgLiveCombatCobaltFrostNeedleOverhaul",
            "RpgLiveCombatCounterattackFlashCrossOverhaul",
            "RpgLiveCombatCrimsonCrescentReapOverhaul",
            "RpgLiveCombatCriticalImpactStarburstOverhaul",
            "RpgLiveCombatCriticalSlashArcOverhaul",
            "RpgLiveCombatCrystalPrismRefractionOverhaul",
            "RpgLiveCombatDawnbreakLotusPulseOverhaul",
            "RpgLiveCombatDodgeDashTrailOverhaul",
            "RpgLiveCombatEarthquakeCrackDustOverhaul",
            "RpgLiveCombatElementalImpactBurstOverhaul",
            "RpgLiveCombatEmeraldVenomSporeBurstOverhaul",
            "RpgLiveCombatEnemyTelegraphIndicatorOverhaul",
            "RpgLiveCombatFireballEmberBurstOverhaul",
            "RpgLiveCombatFloatingDamageNumbersOverhaul",
            "RpgLiveCombatFocusChargeAuraOverhaul",
            "RpgLiveCombatFrostCrystalBurstOverhaul",
            "RpgLiveCombatGoldenSuncrestCounterAuraOverhaul",
            "RpgLiveCombatHealLeafHaloOverhaul",
            "RpgLiveCombatHolySmitePillarBeamOverhaul",
            "RpgLiveCombatImpactMicroShakeOverhaul",
            "RpgLiveCombatItemUseSparkleArcOverhaul",
            "RpgLiveCombatJadeResonanceShieldOverhaul",
            "RpgLiveCombatLightningArcStrikeOverhaul",
            "RpgLiveCombatObsidianGravityWellOverhaul",
            "RpgLiveCombatRevivePhoenixHaloOverhaul",
            "RpgLiveCombatShadowWispCurseRingOverhaul",
            "RpgLiveCombatShieldParrySparkOverhaul",
            "RpgLiveCombatShieldShatterOverhaul",
            "RpgLiveCombatSilverPhantomStepOverhaul",
            "RpgLiveCombatSonicBellShockwaveOverhaul",
            "RpgLiveCombatStarlightMeteorShardOverhaul",
            "RpgLiveCombatStatusAilmentAuraOverhaul",
            "RpgLiveCombatStatusChevronAuraOverhaul",
            "RpgLiveCombatTurnAuraAndTargetReticleOverhaul",
            "RpgLiveCombatVenomBubbleMistOverhaul",
            "RpgLiveCombatVictoryAndLevelUpBannerOverhaul",
            "RpgLiveCombatVioletLightningArcOverhaul",
            "RpgLiveCombatWaterTideSurgeSlashOverhaul",
            "RpgLiveCombatWindBladeGustArcOverhaul",
            "RpgLiveCourtyardFountainRippleMistOverhaul",
            "RpgLiveCourtyardPuddleRippleGlintOverhaul",
            "RpgLiveDockBobberSplashRippleOverhaul",
            "RpgLiveDoorUnlockKeySparkleOverhaul",
            "RpgLiveFerrySteamWhistleOverhaul",
            "RpgLiveFerryWeathercockGlintOverhaul",
            "RpgLiveForageLeafDewBurstOverhaul",
            "RpgLiveForgeAnvilSparkShowerOverhaul",
            "RpgLiveHarborBellBuoyWaveBobOverhaul",
            "RpgLiveHarborFerryBellRippleOverhaul",
            "RpgLiveHarborFogLampHaloBeamOverhaul",
            "RpgLiveHarborFountainWaterJetShimmerOverhaul",
            "RpgLiveHarborInnLanternSteamOverhaul",
            "RpgLiveHarborLampPostSeaMothOverhaul",
            "RpgLiveHarborLighthouseGullFeatherDriftOverhaul",
            "RpgLiveHarborRowboatOarRippleOverhaul",
            "RpgLiveHarborSailboatPennantWakeOverhaul",
            "RpgLiveHarborSeagullGlideWingbeatOverhaul",
            "RpgLiveHarborSignalFlagBreezeOverhaul",
            "RpgLiveHarborStarlightWaterGlintOverhaul",
            "RpgLiveHarborTideChartCompassSparkleOverhaul",
            "RpgLiveHarborTideChartLanternMoteOverhaul",
            "RpgLiveHarborTideFoamCrestOverhaul",
            "RpgLiveHarborTidepoolSeaGlassShimmerOverhaul",
            "RpgLiveHarborWharfMooringLanternSwayOverhaul",
            "RpgLiveHarborWindvaneBreezeStreamerOverhaul",
            "RpgLiveInnRestRecoveryZzzOverhaul",
            "RpgLiveInvestigationClueMagnifierGlintOverhaul",
            "RpgLiveLanternMothHaloOverhaul",
            "RpgLiveLighthouseBeaconSweepOverhaul",
            "RpgLiveLighthouseLensBeamMistOverhaul",
            "RpgLiveMailLetterEnvelopeArrivalOverhaul",
            "RpgLiveMarketBannerSunbeamOverhaul",
            "RpgLiveMeadowButterflyFlutterPairOverhaul",
            "RpgLiveMineCampBrazierEmberGlowOverhaul",
            "RpgLiveNightHarborStarlightShimmerOverhaul",
            "RpgLiveNpcDialogueEmoteBubbleOverhaul",
            "RpgLivePartyLevelUpCrestOverhaul",
            "RpgLivePierRopeLanternSwayOverhaul",
            "RpgLivePotionSipBubbleShimmerOverhaul",
            "RpgLiveQuestScrollSealSparkleOverhaul",
            "RpgLiveQuestWaypointBeaconOverhaul",
            "RpgLiveRainPuddleSplashOverhaul",
            "RpgLiveRiverLanternWaterFloatGlowOverhaul",
            "RpgLiveSaveBellShrineChimeAuraOverhaul",
            "RpgLiveSaveBookFeatherQuillSealOverhaul",
            "RpgLiveSaveSealAndJournalToastOverhaul",
            "RpgLiveShopCoinPouchGleamOverhaul",
            "RpgLiveShrineIncenseAuraOverhaul",
            "RpgLiveSkillCastChargeSigilOverhaul",
            "RpgLiveSunsetHorizonShimmerOverhaul",
            "RpgLiveTavernHearthFireflyMoteOverhaul",
            "RpgLiveTavernTeaSteamCurlOverhaul",
            "RpgLiveTidepoolFoamSparkleOverhaul",
            "RpgLiveWaypointRunePulseOverhaul",
            "RpgMemoryEchoFlashbackFrameDirector",
            "RpgObjectiveUpdateBannerDirector",
            "RpgPartyResonancePipGaugeDirector",
            "RpgPartyVitalsRibbonDirector",
            "RpgSkillChargeTelegraphRingDirector",
            "RpgTimeOfDayDialDirector",
            "RpgWaterRippleAndShoreFoamDirector"
        };

        [Test]
        public void DormantEffectsCreateTheirHostOnFirstUseNotAtSceneLoad()
        {
            Assembly runtime = typeof(RpgLazyEffectHost).Assembly;
            Assert.That(runtime.GetName().Name, Is.EqualTo("Rpg.Runtime"));
            Assert.That(RpgLazyEffectHost.CanCreate, Is.False, "EditMode must never create a lazy host.");

            const BindingFlags anyStatic = BindingFlags.Static | BindingFlags.Public |
                BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var problems = new List<string>();
            foreach (string name in LazyEffectTypeNames)
            {
                Type type = runtime.GetType("Rpg.Runtime." + name);
                if (type == null)
                {
                    problems.Add(name + ": type not found in Rpg.Runtime");
                    continue;
                }

                foreach (MethodInfo method in type.GetMethods(anyStatic))
                {
                    foreach (RuntimeInitializeOnLoadMethodAttribute hook in
                             method.GetCustomAttributes<RuntimeInitializeOnLoadMethodAttribute>(false))
                    {
                        if (hook.loadType == RuntimeInitializeLoadType.AfterSceneLoad)
                            problems.Add(name + "." + method.Name + ": eager AfterSceneLoad bootstrap");
                    }
                }

                PropertyInfo instance = type.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public);
                if (instance == null || instance.PropertyType != type)
                {
                    problems.Add(name + ": missing lazy static Instance");
                    continue;
                }

                // Outside Play Mode the getter only reports a bound instance;
                // it must not spawn a host.
                int before = UnityEngine.Object.FindObjectsByType(type,
                    FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
                instance.GetValue(null);
                int after = UnityEngine.Object.FindObjectsByType(type,
                    FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
                if (after != before)
                    problems.Add(name + ": EditMode Instance created a host");
            }

            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }
    }
}
