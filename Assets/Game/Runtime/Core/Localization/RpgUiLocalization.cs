using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization.Tables;

namespace Rpg.Runtime
{
    // Shared UGUI copy and font. ORK/Makinom texts retain their authority.
    // Translations exist solely in the saved Unity Localization StringTables.
    public static class RpgUiLocalization
    {
        public const string English = "en";
        public const string Chinese = "zh-Hans";
        public const string LanguagePreferenceKey = "rpg.settings.language.v1";
        private const string Folder = "Localization/RpgUI-";
        private static string language = English;
        public static string Language => language;
        public static event Action Changed;
        private const string CjkFontPath = "Fonts/RpgCjk";
        private static Font cjkFont;
        private static Font builtinFallbackFont;
        // Keep references to authored tables instead of loading on every HUD
        // refresh. Unity-null also allows reloading destroyed editor assets.
        private static StringTable englishTable;
        private static StringTable chineseTable;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            language = English;
            Changed = null;
            Font.textureRebuilt -= ConfigureUiAtlas;
            cjkFont = null;
            builtinFallbackFont = null;
            englishTable = null;
            chineseTable = null;
        }

        private static StringTable RequireSavedTable(string code)
        {
            bool chinese = code == Chinese;
            StringTable table = chinese ? chineseTable : englishTable;
            if (table == null)
            {
                table = Resources.Load<StringTable>(Folder + code);
                if (table == null)
                    throw new InvalidOperationException(chinese
                        ? "Saved Chinese EchoWell StringTable is missing."
                        : "Saved English EchoWell StringTable is missing.");
                if (chinese)
                    chineseTable = table;
                else
                    englishTable = table;
            }
            return table;
        }

        // Apply the last player-selected locale before the first scene Awake,
        // so the entry screen and trial HUD never flash the wrong language.
        // Only the two shipped StringTables are accepted; a stale/unknown
        // preference gracefully falls back to English.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RestoreSavedLanguage()
        {
            string saved = PlayerPrefs.GetString(LanguagePreferenceKey, English);
            language = saved == Chinese ? Chinese : English;
        }

        // The dynamic atlas belongs to the bundled UGUI face. Keep its
        // fractional coverage and exclude only this screen-aligned texture
        // from the high quality presets' forced anisotropic filtering.
        private static void ConfigureUiAtlas(Font font)
        {
            if (font == null || font != cjkFont)
                return;

            Material material = font.material;
            Texture atlas = material != null ? material.mainTexture : null;
            if (atlas != null && atlas.anisoLevel != 0)
                atlas.anisoLevel = 0;
        }

        private static Font LoadUiFont()
        {
            if (cjkFont != null)
                return cjkFont;

            cjkFont = Resources.Load<Font>(CjkFontPath);
            if (cjkFont != null)
            {
                // Re-importing a font can invalidate the cached Unity object.
                // Keep one handler, including when domain reload is disabled.
                Font.textureRebuilt -= ConfigureUiAtlas;
                Font.textureRebuilt += ConfigureUiAtlas;
                ConfigureUiAtlas(cjkFont);
            }
            return cjkFont;
        }

        /// <summary>The bundled UI face, or null if missing or lacking Latin glyphs.</summary>
        public static Font UiFont
        {
            get
            {
                Font font = LoadUiFont();
                return font != null && font.HasCharacter('A') && font.HasCharacter('g')
                    ? font : null;
            }
        }

        /// <summary>The UI typeface, or the given fallback when it is missing.</summary>
        public static Font UiFontOr(Font fallback)
        {
            Font font = UiFont;
            return font != null ? font : fallback;
        }

        // The OS fallback can report HasCharacter but draw empty Chinese
        // glyphs. Keep the Chinese path strict even in the Editor.
        public static Font PresentationFont(Font englishFont)
        {
            if (language != Chinese)
                return UiFontOr(englishFont);
            Font font = LoadUiFont();
            if (font == null || !font.HasCharacter('中') ||
                !font.HasCharacter('声') || !font.HasCharacter('铃'))
                throw new InvalidOperationException(
                    "The pinned Chinese font is missing or lacks required glyphs: " + CjkFontPath);
            return font;
        }

        // Unity's built-in LegacyRuntime face: the last-resort fallback when
        // the bundled UI font is unavailable. Cached once; Unity-null
        // reloads it, and a failed lookup yields null as before.
        private static Font BuiltinFallback
        {
            get
            {
                if (builtinFallbackFont == null)
                {
                    try
                    {
                        builtinFallbackFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    }
                    catch
                    {
                        builtinFallbackFont = null;
                    }
                }
                return builtinFallbackFont;
            }
        }

        /// <summary>
        /// The single entry point for UGUI Text fonts: the presentation font
        /// for the current language, falling back to the built-in face.
        /// Equivalent to PresentationFont(built-in LegacyRuntime font).
        /// </summary>
        public static Font ResolveUiTextFont() => PresentationFont(BuiltinFallback);

        /// <summary>
        /// Non-throwing variant for hierarchies built before any text shows
        /// (for example at scene load): the bundled UI font when present,
        /// otherwise the built-in face, in either language.
        /// </summary>
        public static Font ResolveUiTextFontOrBuiltin() => UiFontOr(BuiltinFallback);

        /// <summary>
        /// The authored copy for one locale, whatever the current language.
        /// Walk objectives keep both languages so a live language switch can
        /// re-render them; both still come only from the saved tables.
        /// </summary>
        public static string Get(string key, string languageCode)
        {
            if (string.IsNullOrEmpty(key))
                throw new ArgumentException("Localization key cannot be empty.", nameof(key));
            if (languageCode != English && languageCode != Chinese)
                throw new ArgumentOutOfRangeException(nameof(languageCode), "Only authored EN/zh UI is supported.");
            var en = RequireSavedTable(English);
            var selected = languageCode == Chinese ? RequireSavedTable(Chinese) : en;
            var translated = selected.GetEntry(key)?.LocalizedValue;
            return !string.IsNullOrEmpty(translated) ? translated : en.GetEntry(key)?.LocalizedValue ?? key;
        }

        public static string Get(string key)
        {
            if (string.IsNullOrEmpty(key))
                throw new ArgumentException("Localization key cannot be empty.", nameof(key));
            var en = RequireSavedTable(English);
            var selected = language == Chinese ? RequireSavedTable(Chinese) : en;
            var translated = selected.GetEntry(key)?.LocalizedValue;
            string copy = !string.IsNullOrEmpty(translated) ? translated :
                en.GetEntry(key)?.LocalizedValue ?? key;
            // The trial's Retry input is rebindable. Preserve the authored
            // localized instruction but replace its default shortcut with
            // the effective Gameplay/Retry bindings actually listened for.
            return key == "hint.reset_here" ? WithRetryControls(copy) : copy;
        }

        private static string WithRetryControls(string copy)
        {
            if (string.IsNullOrEmpty(copy) || copy[0] != '[')
                return copy;
            int end = copy.IndexOf(']');
            if (end < 0)
                return copy;

            var asset = Resources.Load<InputActionAsset>(RpgInputAdapter.ResourcePath);
            var action = asset?.FindActionMap("Gameplay", false)?.FindAction("Retry", false);
            if (action == null)
                return copy;
            string keyboard = string.Empty;
            string gamepad = string.Empty;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (binding.isComposite || binding.isPartOfComposite ||
                    string.IsNullOrEmpty(binding.effectivePath))
                    continue;
                if (string.IsNullOrEmpty(keyboard) &&
                    binding.effectivePath.StartsWith("<Keyboard>/",
                        StringComparison.OrdinalIgnoreCase))
                    keyboard = action.GetBindingDisplayString(i);
                if (string.IsNullOrEmpty(gamepad) &&
                    binding.effectivePath.StartsWith("<Gamepad>/",
                        StringComparison.OrdinalIgnoreCase))
                    gamepad = action.GetBindingDisplayString(i);
            }
            string padLabel = string.IsNullOrEmpty(gamepad) ? string.Empty :
                (language == Chinese ? "手柄 " : "Pad ") + gamepad;
            string label = !string.IsNullOrEmpty(keyboard) && !string.IsNullOrEmpty(padLabel)
                ? keyboard + (language == Chinese ? "／" : " / ") + padLabel
                : !string.IsNullOrEmpty(keyboard) ? keyboard
                : !string.IsNullOrEmpty(padLabel) ? padLabel
                : language == Chinese ? "重试" : "Retry";
            return "[" + label + "]" + copy.Substring(end + 1);
        }

        public static void SetLanguage(string code)
        {
            if (code != English && code != Chinese)
                throw new ArgumentOutOfRangeException(nameof(code), "Only authored EN/zh UI is supported.");
            RequireSavedTable(English);
            RequireSavedTable(Chinese);
            if (language == code)
                return;
            language = code;
            Changed?.Invoke();
        }

        /// <summary>
        /// Asks every open view to redraw its text in the current language,
        /// for a display setting that changes wording (RpgChoiceConsequences).
        /// </summary>
        public static void RefreshDisplayedText() => Changed?.Invoke();

        // Persist only an intentional player UI toggle, not programmatic
        // language changes used for diagnostics or isolated Unity tests.
        public static void Toggle()
        {
            SetLanguage(language == English ? Chinese : English);
            PlayerPrefs.SetString(LanguagePreferenceKey, language);
            PlayerPrefs.Save();
        }
    }
}
