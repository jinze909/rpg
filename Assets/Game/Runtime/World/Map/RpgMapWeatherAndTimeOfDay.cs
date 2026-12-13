using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Rpg.Runtime
{
    public enum RpgMapTimePhase
    {
        Dawn = 0,
        Day = 1,
        Dusk = 2,
        Night = 3
    }

    public enum RpgMapWeatherKind
    {
        Clear = 0,
        MistFog = 1,
        RainDrizzle = 2,
        GaleStorm = 3,
        AshHaze = 4
    }

    public sealed class RpgMapAtmosphereSnapshot
    {
        public RpgWorldMapId MapId { get; }
        public int DayCount { get; }
        public float TimeOfDayMinutes { get; }
        public RpgMapTimePhase Phase { get; }
        public RpgMapWeatherKind Weather { get; }
        public string PhaseDisplayName { get; }
        public string WeatherDisplayName { get; }
        public string FormattedClock { get; }
        public Color32 AmbientTint { get; }
        public float PatrolDetectionMultiplier { get; }
        public float MovementSpeedMultiplier { get; }
        public float EncounterTensionMultiplier { get; }
        public float LanternHaloScale { get; }

        public RpgMapAtmosphereSnapshot(
            RpgWorldMapId mapId,
            int dayCount,
            float timeOfDayMinutes,
            RpgMapTimePhase phase,
            RpgMapWeatherKind weather,
            string phaseDisplayName,
            string weatherDisplayName,
            string formattedClock,
            Color32 ambientTint,
            float patrolDetectionMultiplier,
            float movementSpeedMultiplier,
            float encounterTensionMultiplier,
            float lanternHaloScale)
        {
            MapId = mapId;
            DayCount = dayCount;
            TimeOfDayMinutes = timeOfDayMinutes;
            Phase = phase;
            Weather = weather;
            PhaseDisplayName = phaseDisplayName;
            WeatherDisplayName = weatherDisplayName;
            FormattedClock = formattedClock;
            AmbientTint = ambientTint;
            PatrolDetectionMultiplier = patrolDetectionMultiplier;
            MovementSpeedMultiplier = movementSpeedMultiplier;
            EncounterTensionMultiplier = encounterTensionMultiplier;
            LanternHaloScale = lanternHaloScale;
        }
    }

    /// <summary>
    /// Deterministic 24-hour time-of-day clock, regional weather cycle, campfire rest
    /// transition, and gameplay modifier service for the world-map RPG world.
    /// </summary>
    public sealed class RpgMapWeatherAndTimeOfDayService
    {
        public const float MinutesPerDay = 1440f;
        public const float DefaultDawnMinutes = 360f;
        public const float DefaultGameMinutesPerRealSecond = 2f;
        public const float WeatherSlotMinutes = 180f;

        public const string TimeMinutesKey = "rpg.world.atmosphere.time_minutes";
        public const string DayCountKey = "rpg.world.atmosphere.day_count";

        private readonly Dictionary<RpgWorldMapId, RpgMapWeatherKind> _mapWeathers =
            new Dictionary<RpgWorldMapId, RpgMapWeatherKind>();
        private readonly Dictionary<RpgWorldMapId, int> _lastAutoWeatherSlot =
            new Dictionary<RpgWorldMapId, int>();

        private static readonly RpgWorldMapId[] RegionalMaps =
            (RpgWorldMapId[])Enum.GetValues(typeof(RpgWorldMapId));

        private float _timeOfDayMinutes;
        private int _dayCount;
        private readonly float _gameMinutesPerRealSecond;

        public RpgMapWeatherAndTimeOfDayService(
            float initialMinutes = 480f,
            int initialDay = 1,
            float gameMinutesPerRealSecond = DefaultGameMinutesPerRealSecond)
        {
            _dayCount = Math.Max(1, initialDay);
            _timeOfDayMinutes = NormalizeMinutes(initialMinutes);
            _gameMinutesPerRealSecond = gameMinutesPerRealSecond > 0f &&
                !float.IsInfinity(gameMinutesPerRealSecond)
                ? gameMinutesPerRealSecond
                : DefaultGameMinutesPerRealSecond;

            var maps = (RpgWorldMapId[])Enum.GetValues(typeof(RpgWorldMapId));
            int slot = ComputeWeatherSlot(_dayCount, _timeOfDayMinutes);
            for (int i = 0; i < maps.Length; i++)
            {
                RpgWorldMapId map = maps[i];
                _mapWeathers[map] = PickDeterministicWeather(map, _dayCount, slot);
                _lastAutoWeatherSlot[map] = slot;
            }
        }

        public int DayCount => _dayCount;

        public float TimeOfDayMinutes => _timeOfDayMinutes;

        public RpgMapTimePhase CurrentPhase => ResolveTimePhase(_timeOfDayMinutes);

        public static string GetWeatherKey(RpgWorldMapId mapId)
        {
            return "rpg.world.atmosphere.weather." + mapId.ToString().ToLowerInvariant();
        }

        public static RpgMapTimePhase ResolveTimePhase(float minutes)
        {
            float normalized = NormalizeMinutes(minutes);
            if (normalized >= 300f && normalized < 480f)
            {
                return RpgMapTimePhase.Dawn;
            }

            if (normalized >= 480f && normalized < 1020f)
            {
                return RpgMapTimePhase.Day;
            }

            if (normalized >= 1020f && normalized < 1200f)
            {
                return RpgMapTimePhase.Dusk;
            }

            return RpgMapTimePhase.Night;
        }

        public static RpgMapWeatherKind[] GetAllowedWeathers(RpgWorldMapId mapId)
        {
            switch (mapId)
            {
                case RpgWorldMapId.RedSaltHarbor:
                    return new[]
                    {
                        RpgMapWeatherKind.Clear,
                        RpgMapWeatherKind.MistFog,
                        RpgMapWeatherKind.RainDrizzle,
                        RpgMapWeatherKind.GaleStorm
                    };
                case RpgWorldMapId.WhitewaterCrossing:
                    return new[]
                    {
                        RpgMapWeatherKind.Clear,
                        RpgMapWeatherKind.MistFog,
                        RpgMapWeatherKind.RainDrizzle,
                        RpgMapWeatherKind.GaleStorm
                    };
                case RpgWorldMapId.MineCamp:
                    return new[]
                    {
                        RpgMapWeatherKind.Clear,
                        RpgMapWeatherKind.AshHaze,
                        RpgMapWeatherKind.GaleStorm,
                        RpgMapWeatherKind.MistFog
                    };
                case RpgWorldMapId.EchoWell:
                default:
                    return new[]
                    {
                        RpgMapWeatherKind.Clear,
                        RpgMapWeatherKind.MistFog,
                        RpgMapWeatherKind.RainDrizzle,
                        RpgMapWeatherKind.MistFog
                    };
            }
        }

        public RpgMapAtmosphereSnapshot AdvanceRealSeconds(float deltaSeconds, RpgWorldMapId activeMap)
        {
            // An unknown region cannot advance the shared world clock or
            // refresh regional weather. Keep the read-only snapshot contract.
            if (!Enum.IsDefined(typeof(RpgWorldMapId), activeMap))
                return GetSnapshot(activeMap);

            if (deltaSeconds > 0f && !float.IsNaN(deltaSeconds) && !float.IsInfinity(deltaSeconds))
            {
                // Calculate elapsed days directly: large finite time steps must
                // not hang in a per-day loop or overflow the persisted day count.
                double totalMinutes = _timeOfDayMinutes + (double)deltaSeconds * _gameMinutesPerRealSecond;
                double elapsedDays = Math.Floor(totalMinutes / MinutesPerDay);
                _dayCount += (int)Math.Min(elapsedDays, int.MaxValue - _dayCount);
                _timeOfDayMinutes = (float)(totalMinutes % MinutesPerDay);
                // Rounding the remainder back to float may land exactly at midnight.
                if (_timeOfDayMinutes >= MinutesPerDay)
                {
                    _timeOfDayMinutes = 0f;
                    if (_dayCount < int.MaxValue)
                        _dayCount++;
                }
            }

            int slot = ComputeWeatherSlot(_dayCount, _timeOfDayMinutes);
            // All four regions share the same world clock. Keep remote forecasts
            // current even when the player stays on a different map.
            RefreshRegionalWeather(slot);
            RefreshAutomaticWeather(activeMap, slot);

            return GetSnapshot(activeMap);
        }

        public RpgMapAtmosphereSnapshot RestAtCampfire(RpgWorldMapId activeMap)
        {
            // Only a playable region can initiate a campfire rest.
            if (!Enum.IsDefined(typeof(RpgWorldMapId), activeMap))
                return GetSnapshot(activeMap);

            if (_timeOfDayMinutes >= DefaultDawnMinutes && _dayCount < int.MaxValue)
            {
                _dayCount++;
            }

            _timeOfDayMinutes = DefaultDawnMinutes;
            RpgMapWeatherKind current = GetWeather(activeMap);
            if (current == RpgMapWeatherKind.GaleStorm || current == RpgMapWeatherKind.AshHaze)
            {
                _mapWeathers[activeMap] = activeMap == RpgWorldMapId.EchoWell
                    ? RpgMapWeatherKind.MistFog
                    : RpgMapWeatherKind.Clear;
            }

            int slot = ComputeWeatherSlot(_dayCount, _timeOfDayMinutes);
            _lastAutoWeatherSlot[activeMap] = slot;
            // The resting region keeps its explicit campfire weather outcome.
            // Other regions advance to the new global slot.
            RefreshRegionalWeather(slot);
            return GetSnapshot(activeMap);
        }

        public void SetWeather(RpgWorldMapId mapId, RpgMapWeatherKind weather)
        {
            // Invalid overrides must not replace a valid forecast or change its auto-weather slot.
            if (!Enum.IsDefined(typeof(RpgWorldMapId), mapId) ||
                !Enum.IsDefined(typeof(RpgMapWeatherKind), weather))
            {
                return;
            }

            _mapWeathers[mapId] = weather;
            _lastAutoWeatherSlot[mapId] = ComputeWeatherSlot(_dayCount, _timeOfDayMinutes);
        }

        public RpgMapWeatherKind GetWeather(RpgWorldMapId mapId)
        {
            return _mapWeathers.TryGetValue(mapId, out RpgMapWeatherKind weather)
                ? weather
                : RpgMapWeatherKind.Clear;
        }

        public RpgMapAtmosphereSnapshot GetSnapshot(RpgWorldMapId mapId)
        {
            RpgMapTimePhase phase = CurrentPhase;
            RpgMapWeatherKind weather = GetWeather(mapId);

            Color32 tint = ComputeAmbientTint(phase, weather);
            float patrolDetection = ComputePatrolDetectionMultiplier(phase, weather);
            float moveSpeed = ComputeMovementSpeedMultiplier(weather);
            float encounterTension = ComputeEncounterTensionMultiplier(phase, weather);
            float lanternScale = ComputeLanternHaloScale(phase, weather);

            return new RpgMapAtmosphereSnapshot(
                mapId,
                _dayCount,
                _timeOfDayMinutes,
                phase,
                weather,
                GetPhaseDisplayName(phase),
                GetWeatherDisplayName(mapId, weather),
                FormatClock(_timeOfDayMinutes),
                tint,
                patrolDetection,
                moveSpeed,
                encounterTension,
                lanternScale);
        }

        public Dictionary<string, string> ExportPersistenceState()
        {
            var data = new Dictionary<string, string>
            {
                // Preserve the actual float, especially immediately before midnight
                // and phase boundaries: rounding to two decimals can wrap the day.
                [TimeMinutesKey] = _timeOfDayMinutes.ToString("R", CultureInfo.InvariantCulture),
                [DayCountKey] = _dayCount.ToString(CultureInfo.InvariantCulture)
            };

            var maps = (RpgWorldMapId[])Enum.GetValues(typeof(RpgWorldMapId));
            for (int i = 0; i < maps.Length; i++)
            {
                RpgWorldMapId map = maps[i];
                data[GetWeatherKey(map)] = GetWeather(map).ToString();
            }

            return data;
        }

        public void ImportPersistenceState(IReadOnlyDictionary<string, string> state)
        {
            if (state == null)
            {
                return;
            }

            if (state.TryGetValue(DayCountKey, out string dayStr) &&
                int.TryParse(dayStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedDay))
            {
                _dayCount = Math.Max(1, parsedDay);
            }

            if (state.TryGetValue(TimeMinutesKey, out string minStr) &&
                float.TryParse(minStr, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedMinutes) &&
                !float.IsNaN(parsedMinutes) && !float.IsInfinity(parsedMinutes))
            {
                _timeOfDayMinutes = NormalizeMinutes(parsedMinutes);
            }

            int slot = ComputeWeatherSlot(_dayCount, _timeOfDayMinutes);
            var maps = (RpgWorldMapId[])Enum.GetValues(typeof(RpgWorldMapId));
            for (int i = 0; i < maps.Length; i++)
            {
                RpgWorldMapId map = maps[i];
                if (state.TryGetValue(GetWeatherKey(map), out string weatherStr))
                {
                    // Enum.TryParse accepts undefined numeric values. Do not expose
                    // those as real weather or silently keep stale forecasts.
                    _mapWeathers[map] =
                        Enum.TryParse(weatherStr, true, out RpgMapWeatherKind parsedWeather) &&
                        Enum.IsDefined(typeof(RpgMapWeatherKind), parsedWeather)
                            ? parsedWeather
                            : PickDeterministicWeather(map, _dayCount, slot);
                    _lastAutoWeatherSlot[map] = slot;
                }
                else
                {
                    // Legacy or partial saves may omit regional weather. Reconcile
                    // the slot now, before any HUD snapshot or movement tick.
                    RefreshAutomaticWeather(map, slot);
                }
            }
        }

        // The atmosphere snapshot's display names are its Chinese record fields
        // (callers pair them with other *Zh copy), so they read the zh-Hans table
        // whatever the current language.
        private static string CopyZh(string key) => RpgUiLocalization.Get(key, RpgUiLocalization.Chinese);

        public static string GetPhaseDisplayName(RpgMapTimePhase phase)
        {
            switch (phase)
            {
                case RpgMapTimePhase.Dawn:
                    return CopyZh("map.weather.phase.dawn");
                case RpgMapTimePhase.Day:
                    return CopyZh("map.weather.phase.day");
                case RpgMapTimePhase.Dusk:
                    return CopyZh("map.weather.phase.dusk");
                case RpgMapTimePhase.Night:
                default:
                    return CopyZh("map.weather.phase.night");
            }
        }

        public static string GetWeatherDisplayName(RpgWorldMapId mapId, RpgMapWeatherKind weather)
        {
            switch (mapId)
            {
                case RpgWorldMapId.RedSaltHarbor:
                    switch (weather)
                    {
                        case RpgMapWeatherKind.MistFog: return CopyZh("map.weather.name.red_salt_harbor.mist_fog");
                        case RpgMapWeatherKind.RainDrizzle: return CopyZh("map.weather.name.red_salt_harbor.rain_drizzle");
                        case RpgMapWeatherKind.GaleStorm: return CopyZh("map.weather.name.red_salt_harbor.gale_storm");
                        case RpgMapWeatherKind.AshHaze: return CopyZh("map.weather.name.red_salt_harbor.ash_haze");
                        default: return CopyZh("map.weather.name.red_salt_harbor.clear");
                    }
                case RpgWorldMapId.WhitewaterCrossing:
                    switch (weather)
                    {
                        case RpgMapWeatherKind.MistFog: return CopyZh("map.weather.name.whitewater.mist_fog");
                        case RpgMapWeatherKind.RainDrizzle: return CopyZh("map.weather.name.whitewater.rain_drizzle");
                        case RpgMapWeatherKind.GaleStorm: return CopyZh("map.weather.name.whitewater.gale_storm");
                        case RpgMapWeatherKind.AshHaze: return CopyZh("map.weather.name.whitewater.ash_haze");
                        default: return CopyZh("map.weather.name.whitewater.clear");
                    }
                case RpgWorldMapId.MineCamp:
                    switch (weather)
                    {
                        case RpgMapWeatherKind.MistFog: return CopyZh("map.weather.name.mine_camp.mist_fog");
                        case RpgMapWeatherKind.RainDrizzle: return CopyZh("map.weather.name.mine_camp.rain_drizzle");
                        case RpgMapWeatherKind.GaleStorm: return CopyZh("map.weather.name.mine_camp.gale_storm");
                        case RpgMapWeatherKind.AshHaze: return CopyZh("map.weather.name.mine_camp.ash_haze");
                        default: return CopyZh("map.weather.name.mine_camp.clear");
                    }
                case RpgWorldMapId.EchoWell:
                default:
                    switch (weather)
                    {
                        case RpgMapWeatherKind.MistFog: return CopyZh("map.weather.name.echo_well.mist_fog");
                        case RpgMapWeatherKind.RainDrizzle: return CopyZh("map.weather.name.echo_well.rain_drizzle");
                        case RpgMapWeatherKind.GaleStorm: return CopyZh("map.weather.name.echo_well.gale_storm");
                        case RpgMapWeatherKind.AshHaze: return CopyZh("map.weather.name.echo_well.ash_haze");
                        default: return CopyZh("map.weather.name.echo_well.clear");
                    }
            }
        }

        public static string FormatClock(float minutes)
        {
            int total = Mathf.FloorToInt(NormalizeMinutes(minutes));
            int hours = (total / 60) % 24;
            int mins = total % 60;
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", hours, mins);
        }

        private static Color32 ComputeAmbientTint(RpgMapTimePhase phase, RpgMapWeatherKind weather)
        {
            Color baseColor;
            switch (phase)
            {
                case RpgMapTimePhase.Dawn:
                    baseColor = new Color(0.95f, 0.86f, 0.78f, 1f);
                    break;
                case RpgMapTimePhase.Dusk:
                    baseColor = new Color(0.92f, 0.72f, 0.58f, 1f);
                    break;
                case RpgMapTimePhase.Night:
                    baseColor = new Color(0.46f, 0.52f, 0.70f, 1f);
                    break;
                case RpgMapTimePhase.Day:
                default:
                    baseColor = Color.white;
                    break;
            }

            Color weatherFactor;
            switch (weather)
            {
                case RpgMapWeatherKind.MistFog:
                    weatherFactor = new Color(0.88f, 0.92f, 0.96f, 1f);
                    break;
                case RpgMapWeatherKind.RainDrizzle:
                    weatherFactor = new Color(0.78f, 0.84f, 0.92f, 1f);
                    break;
                case RpgMapWeatherKind.GaleStorm:
                    weatherFactor = new Color(0.70f, 0.74f, 0.82f, 1f);
                    break;
                case RpgMapWeatherKind.AshHaze:
                    weatherFactor = new Color(0.84f, 0.78f, 0.70f, 1f);
                    break;
                case RpgMapWeatherKind.Clear:
                default:
                    weatherFactor = Color.white;
                    break;
            }

            Color blended = baseColor * weatherFactor;
            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(blended.r * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(blended.g * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(blended.b * 255f), 0, 255),
                255);
        }

        private static float ComputePatrolDetectionMultiplier(RpgMapTimePhase phase, RpgMapWeatherKind weather)
        {
            float value = phase == RpgMapTimePhase.Night ? 0.82f
                : phase == RpgMapTimePhase.Dusk ? 0.92f
                : 1.0f;

            switch (weather)
            {
                case RpgMapWeatherKind.MistFog:
                case RpgMapWeatherKind.AshHaze:
                    value *= 0.82f;
                    break;
                case RpgMapWeatherKind.RainDrizzle:
                    value *= 0.90f;
                    break;
                case RpgMapWeatherKind.GaleStorm:
                    value *= 0.85f;
                    break;
            }

            return Mathf.Clamp(value, 0.65f, 1.20f);
        }

        private static float ComputeMovementSpeedMultiplier(RpgMapWeatherKind weather)
        {
            switch (weather)
            {
                case RpgMapWeatherKind.GaleStorm:
                    return 0.90f;
                case RpgMapWeatherKind.RainDrizzle:
                    return 0.96f;
                case RpgMapWeatherKind.AshHaze:
                    return 0.95f;
                default:
                    return 1.0f;
            }
        }

        private static float ComputeEncounterTensionMultiplier(RpgMapTimePhase phase, RpgMapWeatherKind weather)
        {
            float value = phase == RpgMapTimePhase.Night ? 1.20f
                : phase == RpgMapTimePhase.Dusk ? 1.08f
                : 1.0f;

            if (weather == RpgMapWeatherKind.GaleStorm)
            {
                value *= 1.12f;
            }
            else if (weather == RpgMapWeatherKind.MistFog || weather == RpgMapWeatherKind.AshHaze)
            {
                value *= 1.05f;
            }

            return Mathf.Clamp(value, 0.90f, 1.35f);
        }

        private static float ComputeLanternHaloScale(RpgMapTimePhase phase, RpgMapWeatherKind weather)
        {
            float value = phase == RpgMapTimePhase.Night ? 1.40f
                : phase == RpgMapTimePhase.Dusk ? 1.20f
                : phase == RpgMapTimePhase.Dawn ? 1.05f
                : 0.80f;

            if (weather == RpgMapWeatherKind.MistFog || weather == RpgMapWeatherKind.AshHaze)
            {
                value += 0.15f;
            }

            return Mathf.Clamp(value, 0.60f, 1.60f);
        }

        private void RefreshRegionalWeather(int slot)
        {
            for (int i = 0; i < RegionalMaps.Length; i++)
            {
                RefreshAutomaticWeather(RegionalMaps[i], slot);
            }
        }

        private void RefreshAutomaticWeather(RpgWorldMapId map, int slot)
        {
            if (!_lastAutoWeatherSlot.TryGetValue(map, out int previousSlot) || previousSlot != slot)
            {
                _mapWeathers[map] = PickDeterministicWeather(map, _dayCount, slot);
                _lastAutoWeatherSlot[map] = slot;
            }
        }

        private static int ComputeWeatherSlot(int dayCount, float minutes)
        {
            int slotInDay = Mathf.FloorToInt(NormalizeMinutes(minutes) / WeatherSlotMinutes);
            return unchecked((dayCount * 8) + slotInDay);
        }

        private static RpgMapWeatherKind PickDeterministicWeather(RpgWorldMapId mapId, int dayCount, int slot)
        {
            RpgMapWeatherKind[] allowed = GetAllowedWeathers(mapId);
            unchecked
            {
                int hash = ((int)mapId + 1) * 73856093 ^ (dayCount * 19349663) ^ (slot * 83492791);
                int index = (int)(Math.Abs((long)hash) % allowed.Length);
                return allowed[index];
            }
        }

        internal static float NormalizeMinutes(float minutes)
        {
            if (float.IsNaN(minutes) || float.IsInfinity(minutes))
            {
                return 0f;
            }

            float mod = minutes % MinutesPerDay;
            if (mod >= 0f)
                return mod;

            // A tiny negative remainder belongs to the preceding day's final
            // minute. Rounding the sum to 1440 would create an invalid clock
            // and a ninth weather slot, or display midnight on the wrong day.
            float wrapped = mod + MinutesPerDay;
            return wrapped >= MinutesPerDay ? 1439.9998779296875f : wrapped;
        }
    }
}
