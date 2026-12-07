using UnityEngine;

namespace Rpg.Runtime
{
    public enum RpgTextSpeedLevel
    {
        Slow = 0,
        Normal = 1,
        Fast = 2,
        Instant = 3
    }

    /// <summary>
    /// The player's dialogue typing speed (pause menu): slow, normal, fast
    /// or instant. Stored in PlayerPrefs like the sound setting; it scales
    /// the dialogue pager's typing and never touches story state.
    /// </summary>
    public static class RpgTextSpeed
    {
        public const string PreferenceKey = "rpg.settings.text-speed.v1";

        public static RpgTextSpeedLevel Current
        {
            get
            {
                int stored = PlayerPrefs.GetInt(PreferenceKey, (int)RpgTextSpeedLevel.Normal);
                return stored >= 0 && stored <= (int)RpgTextSpeedLevel.Instant
                    ? (RpgTextSpeedLevel)stored : RpgTextSpeedLevel.Normal;
            }
        }

        public static void Set(RpgTextSpeedLevel level)
        {
            PlayerPrefs.SetInt(PreferenceKey, (int)level);
            PlayerPrefs.Save();
        }

        /// <summary>Step to the next speed (instant wraps to slow).</summary>
        public static RpgTextSpeedLevel Cycle()
        {
            RpgTextSpeedLevel next = Current == RpgTextSpeedLevel.Instant
                ? RpgTextSpeedLevel.Slow : Current + 1;
            Set(next);
            return next;
        }

        /// <summary>
        /// Characters per second for a base speed at the chosen level; zero
        /// shows a page at once.
        /// </summary>
        public static float Scale(float baseCharactersPerSecond)
        {
            if (baseCharactersPerSecond <= 0f)
                return 0f;
            switch (Current)
            {
                case RpgTextSpeedLevel.Slow: return baseCharactersPerSecond * 0.6f;
                case RpgTextSpeedLevel.Fast: return baseCharactersPerSecond * 2f;
                case RpgTextSpeedLevel.Instant: return 0f;
                default: return baseCharactersPerSecond;
            }
        }

        // M9: captions from tools/localization/strings/settings_text_speed.json.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese
                ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        /// <summary>The pause-menu caption for the current speed.</summary>
        public static string Caption(bool chinese)
        {
            switch (Current)
            {
                case RpgTextSpeedLevel.Slow: return Copy("settings.text_speed.slow", chinese);
                case RpgTextSpeedLevel.Fast: return Copy("settings.text_speed.fast", chinese);
                case RpgTextSpeedLevel.Instant: return Copy("settings.text_speed.instant", chinese);
                default: return Copy("settings.text_speed.normal", chinese);
            }
        }
    }
}
