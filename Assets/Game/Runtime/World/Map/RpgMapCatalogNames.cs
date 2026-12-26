namespace Rpg.Runtime
{
    /// <summary>
    /// English names for the map catalog's caches, shortcuts, story spots and
    /// ambient zones. The catalog keeps its Chinese names in code; their
    /// English names live in the UI string table as "map.name." + id, so a
    /// panel can show a place in the reader's language. The English names are
    /// provisional (L10N-ZH-ONLY-001).
    /// </summary>
    public static class RpgMapCatalogNames
    {
        public const string KeyPrefix = "map.name.";

        /// <summary>The English name for a catalog id, or empty when it has none.</summary>
        public static string English(string id)
        {
            if (string.IsNullOrEmpty(id))
                return string.Empty;
            string key = KeyPrefix + id;
            string value = RpgUiLocalization.Get(key, RpgUiLocalization.English);
            return value == key ? string.Empty : value;
        }
    }
}
