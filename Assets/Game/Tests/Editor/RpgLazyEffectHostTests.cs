using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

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
            Assert.That(RpgLazyEffectHost.CanCreate, Is.False, "EditMode must never create a lazy host.");

            List<string> problems = InvokeHostEntryPointsAndCollectNewRoots("outside Play Mode");

            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        // Covers the other half of RpgLazyEffectHost.CanCreate: in Play Mode,
        // once the application is quitting, no entry point may spawn a host.
        [UnityTest]
        public IEnumerator GlobalHostEntryPointsCreateNothingWhileQuittingInPlayMode()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            // Let eager AfterSceneLoad hosts settle so only the scan's own
            // synchronous creations are compared below.
            yield return null;

            Assert.That(Application.isPlaying, Is.True);
            FieldInfo quitting = typeof(RpgLazyEffectHost).GetField(
                "s_quitting", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(quitting, Is.Not.Null,
                "RpgLazyEffectHost.s_quitting was renamed or removed; update this test with the new quitting flag.");
            Assert.That(quitting.FieldType, Is.EqualTo(typeof(bool)));
            bool original = (bool)quitting.GetValue(null);
            Assert.That(original, Is.False, "A fresh Play Mode session must start with the quitting flag cleared.");
            Assert.That(RpgLazyEffectHost.CanCreate, Is.True, "Play Mode must allow lazy hosts before quitting.");

            List<string> problems;
            try
            {
                quitting.SetValue(null, true);
                Assert.That(RpgLazyEffectHost.CanCreate, Is.False, "Quitting must close the lazy host gate.");
                problems = InvokeHostEntryPointsAndCollectNewRoots("while quitting in Play Mode");
                problems.AddRange(ReadLazyInstancesAndCollectNewRoots());
            }
            finally
            {
                quitting.SetValue(null, original);
            }

            Assert.That(problems, Is.Empty, string.Join("\n", problems));

            // Control: with the flag restored, a lazy entry that checks only
            // CanCreate does create a new root host, so the scan above can
            // see a creation in Play Mode and the quitting flag is what
            // prevented it.
            Assert.That(RpgLazyEffectHost.CanCreate, Is.True);
            var before = new HashSet<GameObject>(SceneGameObjects());
            GameObject host = null;
            try
            {
                RpgLiveCombatAmberAnvilSlamOverhaul effect = RpgLiveCombatAmberAnvilSlamOverhaul.EnsureLiveInstance();
                Assert.That(effect, Is.Not.Null, "Play Mode before quitting must create the lazy host.");
                host = effect.gameObject;
                Assert.That(before.Contains(host), Is.False, "The control host must be newly created.");
                Assert.That(host.transform.parent, Is.Null, "A lazy host is a new root object.");
            }
            finally
            {
                if (host != null)
                    UnityEngine.Object.DestroyImmediate(host);
            }

            AssertEagerHostExitBoundary(RpgLiveChimneyAndBrazierSmokePlumesOverhaul.EnsureRuntimeInstance, quitting, original);
            AssertEagerHostExitBoundary(RpgLiveCoastalBreezePetalsAndLeavesOverhaul.EnsureRuntimeInstance, quitting, original);
            AssertEagerHostExitBoundary(RpgLiveCoastalRainAndPuddleSplashOverhaul.EnsureRuntimeInstance, quitting, original);
            AssertEagerHostExitBoundary(RpgLiveCoastalSunlightShaftsAndDustMotesOverhaul.EnsureRuntimeInstance, quitting, original);
            AssertEagerHostExitBoundary(RpgLiveLootPickupCoinSparkleOverhaul.EnsureRuntimeInstance, quitting, original);
            AssertEagerHostExitBoundary(RpgLiveSprintTrailAndAfterimageOverhaul.EnsureRuntimeInstance, quitting, original);

            yield return new ExitPlayMode();
        }

        private static void AssertEagerHostExitBoundary<T>(Func<T> ensure, FieldInfo quitting, bool original)
            where T : Component
        {
            string label = typeof(T).Name;
            T existing = ensure();
            Assert.That(existing != null, Is.True, label + " must exist before quitting.");
            Assert.That(FindSceneEffectCount<T>(), Is.EqualTo(1), label + " should have only one live host.");

            try
            {
                quitting.SetValue(null, true);
                Assert.That(ensure(), Is.SameAs(existing), label + " must return its existing host while quitting.");
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
                Assert.That(FindSceneEffectCount<T>(), Is.Zero, label + " teardown must remove the host.");

                T duringExit = ensure();
                Assert.That(duringExit == null, Is.True, label + " must not recreate its host while quitting.");
                Assert.That(FindSceneEffectCount<T>(), Is.Zero, label + " must leave the scene without a replacement host.");
            }
            finally
            {
                quitting.SetValue(null, original);
            }

            T recovered = ensure();
            Assert.That(recovered != null, Is.True, label + " must still create a host when the gate is open.");
            Assert.That(FindSceneEffectCount<T>(), Is.EqualTo(1), label + " should recover to a single host.");
        }

        private static int FindSceneEffectCount<T>() where T : Component
        {
            return UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        }

        // The lazy Instance getters are the main creation path; each has its
        // own inline CanCreate check, so read every one with the gate closed.
        private static List<string> ReadLazyInstancesAndCollectNewRoots()
        {
            Assembly runtime = typeof(RpgLazyEffectHost).Assembly;
            var problems = new List<string>();
            int read = 0;
            foreach (string name in LazyEffectTypeNames)
            {
                Type type = runtime.GetType("Rpg.Runtime." + name);
                PropertyInfo instance = type?.GetProperty("Instance",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (instance == null || instance.GetIndexParameters().Length != 0)
                    continue;
                var before = new HashSet<GameObject>(SceneGameObjects());
                try
                {
                    instance.GetValue(null);
                    read++;
                }
                catch (TargetInvocationException e)
                {
                    Exception inner = e.InnerException ?? e;
                    problems.Add(name + ".Instance: threw " + inner.GetType().Name + ": " + inner.Message);
                }
                foreach (GameObject created in SceneGameObjects())
                {
                    if (created == null || before.Contains(created) || created.transform.parent != null)
                        continue;
                    problems.Add(name + ".Instance: created GameObject '" + created.name + "' while quitting in Play Mode");
                    UnityEngine.Object.DestroyImmediate(created);
                }
            }
            if (read == 0)
                problems.Add("No lazy Instance getter was read; the scan no longer reaches the lazy effects.");
            return problems;
        }

        [UnityTearDown]
        public IEnumerator RestoreEditMode()
        {
            if (Application.isPlaying)
                yield return new ExitPlayMode();
        }

        // Invokes every public static host entry point of the presentation
        // effects with arguments that request creation, and reports each new
        // root GameObject (a host) it created. Created roots are destroyed.
        private static List<string> InvokeHostEntryPointsAndCollectNewRoots(string context)
        {
            Assembly runtime = typeof(RpgLazyEffectHost).Assembly;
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
                        problems.Add(label + ": cannot build arguments for the host entry scan");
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
                            problems.Add(label + ": created GameObject '" + created.name + "' " + context);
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

            return problems;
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
