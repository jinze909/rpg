using System;
using UnityEngine;

namespace Rpg.Runtime
{
    public enum RpgMapInteractionKind : byte
    {
        None = 0,
        ShortcutUnlocked = 1,
        CacheLooted = 2,
        NpcDialogue = 3,
        StorySpotInspected = 4
    }

    public readonly struct RpgMapInteractionResult
    {
        public RpgMapInteractionResult(
            RpgMapInteractionKind kind,
            string entityId,
            string titleZh,
            string bodyZh,
            string revealedMarkerId = null,
            int saltSilverGranted = 0,
            bool firstTimeDiscovery = false)
        {
            Kind = kind;
            EntityId = entityId ?? string.Empty;
            TitleZh = titleZh ?? string.Empty;
            BodyZh = bodyZh ?? string.Empty;
            RevealedMarkerId = revealedMarkerId ?? string.Empty;
            SaltSilverGranted = saltSilverGranted;
            FirstTimeDiscovery = firstTimeDiscovery;
        }

        public RpgMapInteractionKind Kind { get; }
        public string EntityId { get; }
        public string TitleZh { get; }
        public string BodyZh { get; }
        public string RevealedMarkerId { get; }
        public int SaltSilverGranted { get; }
        public bool FirstTimeDiscovery { get; }
        public bool Succeeded => Kind != RpgMapInteractionKind.None;

        public static RpgMapInteractionResult None =>
            new RpgMapInteractionResult(RpgMapInteractionKind.None, string.Empty, string.Empty, string.Empty);
    }

    public readonly struct RpgMapEffectiveExplorationModifiers
    {
        public RpgMapEffectiveExplorationModifiers(
            RpgMapAtmosphereSnapshot atmosphere,
            RpgActiveAmbientState ambientEvent,
            float effectiveMoveSpeedMultiplier,
            float effectivePatrolSightMultiplier,
            float effectivePatrolNoiseMultiplier,
            float effectiveEncounterTensionMultiplier,
            string combinedStatusCaptionZh)
        {
            Atmosphere = atmosphere;
            AmbientEvent = ambientEvent;
            EffectiveMoveSpeedMultiplier = effectiveMoveSpeedMultiplier;
            EffectivePatrolSightMultiplier = effectivePatrolSightMultiplier;
            EffectivePatrolNoiseMultiplier = effectivePatrolNoiseMultiplier;
            EffectiveEncounterTensionMultiplier = effectiveEncounterTensionMultiplier;
            CombinedStatusCaptionZh = combinedStatusCaptionZh ?? string.Empty;
        }

        public RpgMapAtmosphereSnapshot Atmosphere { get; }
        public RpgActiveAmbientState AmbientEvent { get; }
        public float EffectiveMoveSpeedMultiplier { get; }
        public float EffectivePatrolSightMultiplier { get; }
        public float EffectivePatrolNoiseMultiplier { get; }
        public float EffectiveEncounterTensionMultiplier { get; }
        public string CombinedStatusCaptionZh { get; }
    }

    /// <summary>
    /// Unified coordinator combining world-map world interactive activities (shortcuts,
    /// hidden caches/relics, field NPCs & rumor brokers, environmental story spots)
    /// with live 24h weather/time-of-day + regional ambient micro-event modifiers.
    /// </summary>
    public sealed class RpgMapWorldActivityDirector
    {
        // Toast titles/bodies are the Chinese (*Zh) channel; they read the
        // zh-Hans Rpg UI table whatever the current UI language.
        private static string Zh(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);

        private readonly RpgWorldMapId _mapId;
        private readonly int _mapWidth;
        private readonly int _mapHeight;
        private readonly RpgMapCachesAndShortcutsController _cachesAndShortcuts;
        private readonly RpgMapLivingWorldService _livingWorld;
        private readonly RpgMapWeatherAndTimeOfDayService _atmosphere;
        private readonly Action<string, string> _onToast;
        private bool _interactionInProgress;

        public RpgWorldMapId MapId => _mapId;
        public int TotalSaltSilverEarned { get; private set; }
        public int InteractionCount { get; private set; }

        public RpgMapWorldActivityDirector(
            RpgMapLayout layout,
            RpgMapExplorationTracker explorationTracker,
            Func<string, int> getInt = null,
            Action<string, int> setInt = null,
            RpgMapWeatherAndTimeOfDayService atmosphere = null,
            Action<string, string> onToast = null)
        {
            if (layout == null)
            {
                throw new ArgumentNullException(nameof(layout));
            }

            if (explorationTracker == null)
            {
                throw new ArgumentNullException(nameof(explorationTracker));
            }

            // Validate ownership before the cache controller reads saved facts
            // or restores unlocked shortcut tiles into the supplied layout.
            if (explorationTracker.MapId != layout.MapId)
                throw new ArgumentException("Exploration tracker belongs to a different region.", nameof(explorationTracker));

            _mapId = layout.MapId;
            _mapWidth = layout.Width;
            _mapHeight = layout.Height;
            _onToast = onToast;
            _cachesAndShortcuts = new RpgMapCachesAndShortcutsController(
                layout,
                getInt,
                setInt,
                cache => TotalSaltSilverEarned += cache.SaltSilverReward);
            _livingWorld = new RpgMapLivingWorldService(_mapId, explorationTracker, getInt, setInt);
            _atmosphere = atmosphere ?? new RpgMapWeatherAndTimeOfDayService();
        }

        public RpgMapCachesAndShortcutsController CachesAndShortcuts => _cachesAndShortcuts;
        public RpgMapLivingWorldService LivingWorld => _livingWorld;
        public RpgMapWeatherAndTimeOfDayService Atmosphere => _atmosphere;

        /// <summary>
        /// Priority-dispatched single-button world interaction:
        /// 1. Unlock nearby shortcut -> 2. Loot nearby cache/relic ->
        /// 3. Talk to nearby field NPC / rumor broker -> 4. Inspect nearby story spot.
        /// </summary>
        public bool TryInteractPriority(
            Vector2 playerTile,
            float interactRadius,
            out RpgMapInteractionResult result)
        {
            result = RpgMapInteractionResult.None;
            // Persisted state and toast callbacks may synchronously request another
            // interaction. One input must dispatch at most one world activity.
            if (_interactionInProgress)
                return false;

            _interactionInProgress = true;
            try
            {
                return TryInteractPriorityCore(playerTile, interactRadius, out result);
            }
            finally
            {
                _interactionInProgress = false;
            }
        }

        private bool TryInteractPriorityCore(
            Vector2 playerTile,
            float interactRadius,
            out RpgMapInteractionResult result)
        {
            if (_cachesAndShortcuts.TryUnlockNearbyShortcut(playerTile, interactRadius, out RpgWorldShortcutDef shortcut))
            {
                InteractionCount++;
                result = new RpgMapInteractionResult(
                    RpgMapInteractionKind.ShortcutUnlocked,
                    shortcut.Id,
                    shortcut.TitleZh,
                    shortcut.UnlockedToastZh,
                    firstTimeDiscovery: true);
                _onToast?.Invoke(result.TitleZh, result.BodyZh);
                return true;
            }

            if (_cachesAndShortcuts.TryLootNearbyCache(playerTile, interactRadius, out RpgSupplyCacheDef cache))
            {
                InteractionCount++;
                string body = string.IsNullOrEmpty(cache.LoreNoteZh)
                    ? cache.RewardSummaryZh
                    : string.Format(Zh("map.runtime.cache.body"), cache.RewardSummaryZh, cache.LoreNoteZh);
                result = new RpgMapInteractionResult(
                    RpgMapInteractionKind.CacheLooted,
                    cache.Id,
                    cache.TitleZh,
                    body,
                    saltSilverGranted: cache.SaltSilverReward,
                    firstTimeDiscovery: true);
                _onToast?.Invoke(result.TitleZh, result.BodyZh);
                return true;
            }

            if (_livingWorld.TryTalkToNearbyNpc(playerTile, interactRadius,
                out RpgFieldNpcDef npc, out string dialogueLineZh, out string revealedMarkerId,
                out bool firstHearing))
            {
                InteractionCount++;
                result = new RpgMapInteractionResult(
                    RpgMapInteractionKind.NpcDialogue,
                    npc.Id,
                    npc.DisplayNameZh,
                    dialogueLineZh,
                    revealedMarkerId: revealedMarkerId,
                    firstTimeDiscovery: firstHearing);
                _onToast?.Invoke(result.TitleZh, result.BodyZh);
                return true;
            }

            if (_livingWorld.TryInspectNearbyStorySpot(playerTile, interactRadius,
                out RpgStorySpotDef spot, out bool firstInspection))
            {
                InteractionCount++;
                result = new RpgMapInteractionResult(
                    RpgMapInteractionKind.StorySpotInspected,
                    spot.Id,
                    spot.TitleZh,
                    spot.DescriptionZh,
                    firstTimeDiscovery: firstInspection);
                _onToast?.Invoke(result.TitleZh, result.BodyZh);
                return true;
            }

            result = RpgMapInteractionResult.None;
            return false;
        }

        public RpgMapEffectiveExplorationModifiers StepEnvironment(
            Vector2 playerTile,
            float deltaSeconds,
            float totalElapsedSeconds)
        {
            // A malformed frame must not advance the shared clock or refresh
            // any regional weather. Return the current atmosphere and no local
            // ambient event until a complete valid sample arrives.
            bool validSample = IsFinite(playerTile.x) && IsFinite(playerTile.y) &&
                playerTile.x >= 0f && playerTile.x < _mapWidth &&
                playerTile.y >= 0f && playerTile.y < _mapHeight &&
                IsFinite(deltaSeconds) && deltaSeconds >= 0f &&
                IsFinite(totalElapsedSeconds) && totalElapsedSeconds >= 0f;
            RpgMapAtmosphereSnapshot atmo = validSample
                ? _atmosphere.AdvanceRealSeconds(deltaSeconds, _mapId)
                : _atmosphere.GetSnapshot(_mapId);
            RpgActiveAmbientState ambient = validSample
                ? _livingWorld.EvaluateAmbientEvent(playerTile, totalElapsedSeconds)
                : RpgActiveAmbientState.Neutral;

            float moveSpeed = Mathf.Clamp(atmo.MovementSpeedMultiplier * ambient.MoveSpeedMultiplier, 0.72f, 1.15f);
            float patrolSight = Mathf.Clamp(atmo.PatrolDetectionMultiplier * ambient.PatrolSightMultiplier, 0.45f, 1.35f);
            float patrolNoise = Mathf.Clamp(ambient.PatrolNoiseMultiplier, 0.60f, 1.50f);
            float tension = Mathf.Clamp(atmo.EncounterTensionMultiplier, 0.85f, 1.50f);

            string caption = FormatEnvironmentCaption(atmo, ambient, chinese: true);

            return new RpgMapEffectiveExplorationModifiers(
                atmo,
                ambient,
                moveSpeed,
                patrolSight,
                patrolNoise,
                tension,
                caption);
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        internal string ReadEnvironmentCaption(Vector2 playerTile, float totalElapsedSeconds, bool chinese)
        {
            // HUD synchronization is a read, not an environment tick. In
            // particular it must not refresh automatic weather or advance time.
            return FormatEnvironmentCaption(_atmosphere.GetSnapshot(_mapId),
                _livingWorld.EvaluateAmbientEvent(playerTile, totalElapsedSeconds), chinese);
        }

        private static string FormatEnvironmentCaption(
            RpgMapAtmosphereSnapshot atmo, RpgActiveAmbientState ambient, bool chinese)
        {
            string phase = chinese ? atmo.PhaseDisplayName : atmo.Phase switch
            {
                RpgMapTimePhase.Dawn => "Dawn",
                RpgMapTimePhase.Day => "Day",
                RpgMapTimePhase.Dusk => "Dusk",
                _ => "Night"
            };
            string weather = chinese ? atmo.WeatherDisplayName : WeatherCaptionEn(atmo.MapId, atmo.Weather);
            string caption = atmo.FormattedClock + " " + phase + " · " + weather;
            // "｜" separates caption segments; RpgMapStatusOverlayHud splits on
            // it in portrait, so it is a layout token, not copy.
            if (ambient.IsActive && !string.IsNullOrEmpty(ambient.CaptionZh))
                caption += "｜" + ambient.CaptionZh;
            return caption;
        }

        private static string WeatherCaptionEn(RpgWorldMapId map, RpgMapWeatherKind weather) => map switch
        {
            RpgWorldMapId.RedSaltHarbor => weather switch
            {
                RpgMapWeatherKind.MistFog => "Thick harbor fog",
                RpgMapWeatherKind.RainDrizzle => "Salt-wind downpour",
                RpgMapWeatherKind.GaleStorm => "Salt-tide gale",
                RpgMapWeatherKind.AshHaze => "Dockside haze",
                _ => "Clear salt-air skies"
            },
            RpgWorldMapId.WhitewaterCrossing => weather switch
            {
                RpgMapWeatherKind.MistFog => "Rapids fog",
                RpgMapWeatherKind.RainDrizzle => "Crossing drizzle",
                RpgMapWeatherKind.GaleStorm => "River gale",
                RpgMapWeatherKind.AshHaze => "Light crossing smoke",
                _ => "Clear over Whitewater"
            },
            RpgWorldMapId.MineCamp => weather switch
            {
                RpgMapWeatherKind.MistFog => "Cold mine-valley fog",
                RpgMapWeatherKind.RainDrizzle => "Cold rain on the slopes",
                RpgMapWeatherKind.GaleStorm => "Mine sandstorm",
                RpgMapWeatherKind.AshHaze => "Coal-smoke haze",
                _ => "Dry mine breeze"
            },
            _ => weather switch
            {
                RpgMapWeatherKind.MistFog => "Thin mountain fog",
                RpgMapWeatherKind.RainDrizzle => "Light mountain drizzle",
                RpgMapWeatherKind.GaleStorm => "Valley gale",
                RpgMapWeatherKind.AshHaze => "Thin woodsmoke",
                _ => "Clear skies, light breeze"
            }
        };

        public RpgMapAtmosphereSnapshot RestAtCampfire()
        {
            RpgMapAtmosphereSnapshot dawn = _atmosphere.RestAtCampfire(_mapId);
            _onToast?.Invoke(Zh("map.runtime.toast.camp_rest.title"),
                string.Format(Zh("map.runtime.toast.camp_rest.body"), dawn.DayCount, dawn.FormattedClock, dawn.WeatherDisplayName));
            return dawn;
        }
    }
}
