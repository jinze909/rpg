using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    // UI text fonts resolve through RpgUiLocalization.ResolveUiTextFont().
    // Files still carrying their own built-in fallback are listed below and
    // migrate in later steps; the list may only shrink.
    public sealed class RpgUiTextFontGuardTests
    {
        private const string RuntimeSources = "Assets/Game/Runtime";
        private const string BuiltinFontCall = "GetBuiltinResource<Font>";
        private const string FontOwner = "Assets/Game/Runtime/Core/Localization/RpgUiLocalization.cs";

        private static readonly string[] PendingBuiltinFontFiles =
        {
        };

        [Test]
        public void BuiltinFontLookupStaysInTheLocalizationOwnerAndShrinkingAllowlist()
        {
            Assert.That(Directory.Exists(RuntimeSources), Is.True, RuntimeSources);
            Assert.That(PendingBuiltinFontFiles,
                Is.EqualTo(PendingBuiltinFontFiles.OrderBy(path => path, StringComparer.Ordinal).ToArray()),
                "Keep the pending allowlist sorted.");
            Assert.That(PendingBuiltinFontFiles.Distinct().Count(), Is.EqualTo(PendingBuiltinFontFiles.Length),
                "The pending allowlist must not repeat a file.");

            var pending = new HashSet<string>(PendingBuiltinFontFiles, StringComparer.Ordinal);
            var offenders = new List<string>();
            var found = new HashSet<string>(StringComparer.Ordinal);
            foreach (string file in Directory.GetFiles(RuntimeSources, "*.cs", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                if (!File.ReadAllText(file).Contains(BuiltinFontCall))
                    continue;
                found.Add(path);
                if (path != FontOwner && !pending.Contains(path))
                    offenders.Add(path);
            }

            Assert.That(found.Contains(FontOwner), Is.True,
                FontOwner + " should own the built-in fallback font lookup.");
            Assert.That(offenders, Is.Empty,
                "Resolve UI text fonts with RpgUiLocalization.ResolveUiTextFont() instead of " +
                BuiltinFontCall + ": " + string.Join(", ", offenders));
            string[] stale = PendingBuiltinFontFiles.Where(path => !found.Contains(path)).ToArray();
            Assert.That(stale, Is.Empty,
                "These files no longer look up the built-in font; remove them from the allowlist: " +
                string.Join(", ", stale));
        }

        [Test]
        public void ResolveUiTextFontReturnsThePinnedUiFontInEnglishAndChinese()
        {
            Font pinned = Resources.Load<Font>("Fonts/RpgCjk");
            Assert.That(pinned, Is.Not.Null, "The pinned UI font Fonts/RpgCjk must exist.");
            var importer = (UnityEditor.TrueTypeFontImporter)UnityEditor.AssetImporter.GetAtPath(
                UnityEditor.AssetDatabase.GetAssetPath(pinned));
            Assert.That(importer.fontRenderingMode, Is.EqualTo(UnityEditor.FontRenderingMode.HintedSmooth));
            Assert.That(pinned.dynamic, Is.True, "UGUI needs the outline font at the actual screen size.");
            var previousFiltering = QualitySettings.anisotropicFiltering;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(RpgUiLocalization.ResolveUiTextFont(), Is.SameAs(pinned),
                    "English UI text uses the pinned UI font.");
                pinned.RequestCharactersInTexture("Attack 2 10/10", 14);
                Assert.That(pinned.material.mainTexture.anisoLevel, Is.Zero);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(RpgUiLocalization.ResolveUiTextFont(), Is.SameAs(pinned),
                    "Chinese UI text uses the pinned UI font.");
                pinned.RequestCharactersInTexture("桥身在晃，举盾，沈砾呢？", 17);
                Assert.That(pinned.material.mainTexture.anisoLevel, Is.Zero);
                Assert.That(QualitySettings.anisotropicFiltering, Is.EqualTo(previousFiltering),
                    "UI font sampling must not change how the world is rendered.");
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }
    }
}
