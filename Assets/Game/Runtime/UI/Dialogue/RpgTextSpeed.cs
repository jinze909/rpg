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

    /// <summary>
    /// Whether story choice buttons also say what a choice will cost or lead
    /// to, such as "Drag him back (badly hurt)". Off by default so a choice
    /// does not spoil its outcome; the player can turn it on in the pause
    /// menu. Stored in PlayerPrefs like the text speed; it changes wording
    /// only and never touches story state.
    /// </summary>
    public static class RpgChoiceConsequences
    {
        public const string PreferenceKey = "rpg.settings.choice-consequences.v1";

        /// <summary>True when choice buttons show their consequence note.</summary>
        public static bool Shown => PlayerPrefs.GetInt(PreferenceKey, 0) == 1;

        /// <summary>
        /// Stores the setting and asks open views to redraw their text
        /// (through <see cref="RpgUiLocalization.Changed"/>, which every story
        /// view already listens to for language changes).
        /// </summary>
        public static void Set(bool shown)
        {
            bool changed = Shown != shown;
            PlayerPrefs.SetInt(PreferenceKey, shown ? 1 : 0);
            PlayerPrefs.Save();
            if (changed)
                RpgUiLocalization.RefreshDisplayedText();
        }

        public static bool Toggle()
        {
            bool next = !Shown;
            Set(next);
            return next;
        }

        /// <summary>
        /// A choice caption: the action alone, or with its consequence in
        /// brackets ("拼力拉他回来（重伤）", "Drag him back (badly hurt)") when
        /// the player asked to see consequences.
        /// </summary>
        public static string Label(string action, string consequence, bool chinese)
        {
            if (!Shown || string.IsNullOrEmpty(consequence))
                return action;
            return chinese ? action + "（" + consequence + "）" : action + " (" + consequence + ")";
        }

        /// <summary>Picks between two whole texts, for passages that spell an outcome out.</summary>
        public static string Pick(string withoutConsequence, string withConsequence) =>
            Shown ? withConsequence : withoutConsequence;

        // M9: captions from tools/localization/strings/settings_choice_consequences.json.
        /// <summary>The pause-menu caption for the current setting.</summary>
        public static string Caption(bool chinese) =>
            RpgUiLocalization.Get(Shown ? "settings.choice_consequences.shown" : "settings.choice_consequences.hidden",
                chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
    }

    /// <summary>
    /// The player's story text size (pause menu): standard or large. Stored
    /// in PlayerPrefs like the text speed. Large draws the dialogue pager's
    /// pages a quarter larger; the pager re-pages, so every word is still
    /// shown, over more pages. Story choice cards draw their body a quarter
    /// larger when it still fits the card. Other panels keep their type.
    /// </summary>
    public static class RpgTextSize
    {
        public const string PreferenceKey = "rpg.settings.text-size.v1";
        public const float LargeScale = 1.25f;

        public static bool Large => PlayerPrefs.GetInt(PreferenceKey, 0) == 1;

        /// <summary>Raised when the size changes, so open cards redraw.</summary>
        public static event System.Action Changed;

        public static void SetLarge(bool large)
        {
            bool was = Large;
            PlayerPrefs.SetInt(PreferenceKey, large ? 1 : 0);
            PlayerPrefs.Save();
            if (was != large)
                Changed?.Invoke();
        }

        public static bool Toggle()
        {
            SetLarge(!Large);
            return Large;
        }

        /// <summary>A page's font size for the scene's authored size.</summary>
        public static int Scale(int authoredSize) =>
            Large && authoredSize > 0 ? Mathf.RoundToInt(authoredSize * LargeScale) : authoredSize;

        /// <summary>The pause-menu caption for the current size.</summary>
        public static string Caption(bool chinese) =>
            RpgUiLocalization.Get(Large ? "settings.text_size.large" : "settings.text_size.standard",
                chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
    }
}
