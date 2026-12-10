using System.Collections.Generic;

namespace Rpg.Runtime
{
    /// <summary>
    /// The lines the reader has been shown this session, newest last, for
    /// the pause menu's dialogue log. Presentation only: it is not saved and
    /// never decides anything in the story.
    /// </summary>
    public static class RpgDialogueLog
    {
        public const int Capacity = 80;

        public readonly struct Entry
        {
            public Entry(string speaker, string text)
            {
                Speaker = speaker ?? string.Empty;
                Text = text ?? string.Empty;
            }

            /// <summary>Who spoke ("" for narration).</summary>
            public string Speaker { get; }
            public string Text { get; }
        }

        private static readonly List<Entry> entries = new List<Entry>();

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            entries.Clear();
        }

        public static IReadOnlyList<Entry> Entries => entries;

        /// <summary>Add a line the reader has just been shown (repeats of the last line are skipped).</summary>
        public static void Record(string speaker, string text)
        {
            text = text?.Trim();
            if (string.IsNullOrEmpty(text))
                return;
            speaker = speaker?.Trim() ?? string.Empty;
            if (entries.Count > 0)
            {
                Entry last = entries[entries.Count - 1];
                if (last.Text == text && last.Speaker == speaker)
                    return;
            }
            entries.Add(new Entry(speaker, text));
            if (entries.Count > Capacity)
                entries.RemoveRange(0, entries.Count - Capacity);
        }

        public static void Clear() => entries.Clear();
    }
}
