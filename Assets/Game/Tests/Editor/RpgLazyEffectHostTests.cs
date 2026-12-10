using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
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
            "RpgLiveCombatArmorBreakShatterOverhaul",
            "RpgLiveCombatAzureTidalVortexOverhaul",
            "RpgLiveCombatCelestialResonanceFinaleOverhaul",
            "RpgLiveCombatCounterattackFlashCrossOverhaul",
            "RpgLiveCombatCrimsonCrescentReapOverhaul",
            "RpgLiveCombatCriticalImpactStarburstOverhaul",
            "RpgLiveCombatCriticalSlashArcOverhaul",
            "RpgLiveCombatDodgeDashTrailOverhaul",
            "RpgLiveCombatEarthquakeCrackDustOverhaul",
            "RpgLiveCombatEmeraldVenomSporeBurstOverhaul",
            "RpgLiveCombatEnemyTelegraphIndicatorOverhaul",
            "RpgLiveCombatFloatingDamageNumbersOverhaul",
            "RpgLiveCombatFocusChargeAuraOverhaul",
            "RpgLiveCombatGoldenSuncrestCounterAuraOverhaul",
            "RpgLiveCombatHealLeafHaloOverhaul",
            "RpgLiveCombatImpactMicroShakeOverhaul",
            "RpgLiveCombatItemUseSparkleArcOverhaul",
            "RpgLiveCombatJadeResonanceShieldOverhaul",
            "RpgLiveCombatShieldParrySparkOverhaul",
            "RpgLiveCombatShieldShatterOverhaul",
            "RpgLiveCombatSilverPhantomStepOverhaul",
            "RpgLiveCombatSonicBellShockwaveOverhaul",
            "RpgLiveCombatStatusAilmentAuraOverhaul",
            "RpgLiveCombatStatusChevronAuraOverhaul",
            "RpgLiveCombatTurnAuraAndTargetReticleOverhaul",
            "RpgLiveCombatVenomBubbleMistOverhaul",
            "RpgLiveCombatVictoryAndLevelUpBannerOverhaul",
            "RpgLiveCombatVioletLightningArcOverhaul",
            "RpgLiveCombatWaterTideSurgeSlashOverhaul",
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

        // Public static entry points that can create an effect host: the
        // global trigger/activate/set-active helpers and the public Ensure*
        // creators they call. Clear*Global paths only read the raw field.
        private static readonly Regex HostEntryName = new Regex(
            @"^(Trigger\w*Global\w*|Activate\w*Global\w*|Set\w*ActiveGlobal|EnsureLiveInstance|EnsureRuntimeInstance)$");

        // Entry points known to have bypassed RpgLazyEffectHost.CanCreate; the
        // scan must keep reaching them even if the name pattern drifts.
        private static readonly string[] RequiredHostEntries =
        {
            "RpgLiveHarborSignalFlagBreezeOverhaul.ActivateGlobal",
            "RpgLiveHarborSignalFlagBreezeOverhaul.ActivateGlobalOnTransform",
            "RpgLiveCombatAmberAnvilSlamOverhaul.TriggerGlobal",
            "RpgLiveCombatAmberAnvilSlamOverhaul.EnsureLiveInstance",
            "RpgLiveCombatGoldenSuncrestCounterAuraOverhaul.TriggerGlobalOnTransform",
            "RpgLiveHarborSeagullGlideWingbeatOverhaul.SetSeagullsActiveGlobal",
            "RpgLiveRiverLanternWaterFloatGlowOverhaul.SetLanternsActiveGlobal",
            "RpgLiveCoastalLanternFireflyDriftOverhaul.SetFirefliesActiveGlobal",
            "RpgLiveAtlasCompassRoseTravelOverhaul.TriggerAtlasCompassGlobal",
            "RpgLiveCombatVictoryAndLevelUpBannerOverhaul.EnsureRuntimeInstance"
        };

        [Test]
        public void GlobalHostEntryPointsCreateNothingOutsidePlayMode()
        {
            Assembly runtime = typeof(RpgLazyEffectHost).Assembly;
            Assert.That(RpgLazyEffectHost.CanCreate, Is.False, "EditMode must never create a lazy host.");

            Type[] types;
            try
            {
                types = runtime.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                types = e.Types.Where(t => t != null).ToArray();
            }

            const BindingFlags publicStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly;
            var problems = new List<string>();
            var invoked = new HashSet<string>();
            foreach (Type type in types)
            {
                // Only presentation effects: never invoke gameplay, ORK or quest APIs
                // that happen to share a name pattern.
                if (type.ContainsGenericParameters
                    || !(type.Name.EndsWith("Overhaul", StringComparison.Ordinal)
                         || type.Name.EndsWith("Director", StringComparison.Ordinal)))
                    continue;

                foreach (MethodInfo method in type.GetMethods(publicStatic))
                {
                    if (method.ContainsGenericParameters || !HostEntryName.IsMatch(method.Name))
                        continue;

                    string label = type.Name + "." + method.Name;
                    if (!TryBuildArguments(method, out object[] args))
                    {
                        problems.Add(label + ": cannot build arguments for the EditMode scan");
                        continue;
                    }

                    var before = new HashSet<GameObject>(SceneGameObjects());
                    try
                    {
                        method.Invoke(null, args);
                    }
                    catch (TargetInvocationException e)
                    {
                        Exception inner = e.InnerException ?? e;
                        problems.Add(label + ": threw " + inner.GetType().Name + ": " + inner.Message);
                    }
                    catch (Exception e)
                    {
                        problems.Add(label + ": could not be invoked: " + e.GetType().Name + ": " + e.Message);
                    }
                    finally
                    {
                        // A host is a new root object. Children that a
                        // previously bound instance builds are not hosts.
                        foreach (GameObject created in SceneGameObjects())
                        {
                            if (created == null || before.Contains(created) || created.transform.parent != null)
                                continue;
                            problems.Add(label + ": created GameObject '" + created.name + "' outside Play Mode");
                            UnityEngine.Object.DestroyImmediate(created);
                        }
                    }

                    invoked.Add(label);
                }
            }

            foreach (string required in RequiredHostEntries)
            {
                if (!invoked.Contains(required))
                    problems.Add(required + ": not reached by the host entry scan");
            }

            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        private static GameObject[] SceneGameObjects()
        {
            return UnityEngine.Object.FindObjectsByType<GameObject>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        // Fills every parameter so the creating branch is exercised: optional
        // parameters keep their declared default, bools are true (an
        // "activate" request), other value types use default(T) and reference
        // types (Transform anchors) are null.
        private static bool TryBuildArguments(MethodInfo method, out object[] args)
        {
            ParameterInfo[] parameters = method.GetParameters();
            args = new object[parameters.Length];
            for (int i = 0; i < parameters.Length; i++)
            {
                ParameterInfo parameter = parameters[i];
                Type parameterType = parameter.ParameterType;
                if (parameterType.IsByRef || parameterType.IsPointer || parameterType.ContainsGenericParameters)
                    return false;

                if (parameter.HasDefaultValue && parameter.DefaultValue != null)
                    args[i] = parameter.DefaultValue;
                else if (parameterType == typeof(bool))
                    args[i] = true;
                else if (parameterType.IsValueType)
                    args[i] = Activator.CreateInstance(parameterType);
                else
                    args[i] = null;
            }

            return true;
        }
    }
}
