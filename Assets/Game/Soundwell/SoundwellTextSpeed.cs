using UnityEngine;

namespace Rpg.Soundwell
{
    public enum SoundwellTextSpeedLevel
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
    public static class SoundwellTextSpeed
    {
        public const string PreferenceKey = "rpg.return.text_speed";

        public static SoundwellTextSpeedLevel Current
        {
            get
            {
                int stored = PlayerPrefs.GetInt(PreferenceKey, (int)SoundwellTextSpeedLevel.Normal);
                return stored >= 0 && stored <= (int)SoundwellTextSpeedLevel.Instant
                    ? (SoundwellTextSpeedLevel)stored : SoundwellTextSpeedLevel.Normal;
            }
        }

        public static void Set(SoundwellTextSpeedLevel level)
        {
            PlayerPrefs.SetInt(PreferenceKey, (int)level);
            PlayerPrefs.Save();
        }

        /// <summary>Step to the next speed (instant wraps to slow).</summary>
        public static SoundwellTextSpeedLevel Cycle()
        {
            SoundwellTextSpeedLevel next = Current == SoundwellTextSpeedLevel.Instant
                ? SoundwellTextSpeedLevel.Slow : Current + 1;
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
                case SoundwellTextSpeedLevel.Slow: return baseCharactersPerSecond * 0.6f;
                case SoundwellTextSpeedLevel.Fast: return baseCharactersPerSecond * 2f;
                case SoundwellTextSpeedLevel.Instant: return 0f;
                default: return baseCharactersPerSecond;
            }
        }

        // M9: captions from tools/localization/strings/settings_text_speed.json.
        private static string Copy(string key, bool chinese) =>
            SoundwellUiLocalization.Get(key, chinese
                ? SoundwellUiLocalization.Chinese : SoundwellUiLocalization.English);

        /// <summary>The pause-menu caption for the current speed.</summary>
        public static string Caption(bool chinese)
        {
            switch (Current)
            {
                case SoundwellTextSpeedLevel.Slow: return Copy("settings.text_speed.slow", chinese);
                case SoundwellTextSpeedLevel.Fast: return Copy("settings.text_speed.fast", chinese);
                case SoundwellTextSpeedLevel.Instant: return Copy("settings.text_speed.instant", chinese);
                default: return Copy("settings.text_speed.normal", chinese);
            }
        }
    }
}
