using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_ST05 一: the stuck-bed page says what each of them needs
    /// the separate room for (Yu He's oven, Cheng Wu's charts) and that they
    /// are not breaking up, before either of them speaks.
    /// </summary>
    public sealed class ST05TwoRoomsTests
    {
        [Test]
        public void ChineseStuckBedSaysWhyTwoRoomsAndThatTheyAreNotBreakingUp() =>
            AssertTwoRooms(RpgUiLocalization.Chinese,
                new[] { "各住一间", "随时能用的烤炉", "摊开大图纸", "擅自送来了这张床", "他们不是要分手", "证明相爱", "姨妈非说" });

        [Test]
        public void EnglishStuckBedSaysWhyTwoRoomsAndThatTheyAreNotBreakingUp() =>
            AssertTwoRooms(RpgUiLocalization.English,
                new[] { "one each", "an oven she can fire", "spread out big charts", "sent this bed unasked", "not breaking up", "prove their love", "My aunt insists" });

        private static void AssertTwoRooms(string language, string[] inOrder)
        {
            var root = new GameObject("ST05 two rooms");
            var values = new Dictionary<string, int>();
            Func<string, int> read = key => values.TryGetValue(key, out int value) ? value : 0;
            Action<string, int> write = (k, v) => values[k] = v;
            string previousLanguage = RpgUiLocalization.Language;
            ST05TwoDoorsHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                host = new ST05TwoDoorsHost(
                    root.transform, () => true, () => true, () => true,
                    () => true, () => true, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                string full = view.Pager.FullText;
                int last = -1;
                foreach (string line in inOrder)
                {
                    int at = full.IndexOf(line, StringComparison.Ordinal);
                    Assert.That(at, Is.GreaterThan(last), "In script order: " + line);
                    last = at;
                }
                Assert.That(values.Count, Is.Zero, "Reading the bed page writes nothing.");
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(previousLanguage);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
