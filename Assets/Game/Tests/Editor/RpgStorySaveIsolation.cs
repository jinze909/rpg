using System;
using System.IO;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using UnityEngine;

[assembly: Rpg.Tests.Editor.RpgStorySaveIsolationAction]

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Keeps the Makinom/ORK save files (persistentDataPath/savegame*.save)
    /// of the person running the tests out of the run and keeps one test's
    /// autosave from reaching the next test's title (TITLE-CONTINUE-001: the
    /// title offers Continue and Begin asks first whenever a file holds a
    /// voyage). State lives in files, so it survives play-mode domain reloads.
    /// </summary>
    public static class RpgStorySaveIsolation
    {
        private const string Pattern = "savegame*.save";

        private static string SaveDirectory => Application.persistentDataPath;
        private static string BackupDirectory =>
            Path.Combine(Path.GetFullPath("Library"), "RpgStorySaveIsolation");
        private static string Marker => Path.Combine(BackupDirectory, "isolating");

        public static bool Active => File.Exists(Marker);

        /// <summary>Moves the existing save files aside (once per run).</summary>
        public static void Begin()
        {
            if (Active)
                return;
            Directory.CreateDirectory(BackupDirectory);
            foreach (string file in Files(SaveDirectory))
            {
                string backup = Path.Combine(BackupDirectory, Path.GetFileName(file));
                if (File.Exists(backup))
                    File.Delete(backup);
                File.Move(file, backup);
            }
            File.WriteAllText(Marker, DateTime.UtcNow.ToString("o"));
        }

        /// <summary>Deletes save files a test wrote (never the moved-aside originals).</summary>
        public static void ClearTestSaves()
        {
            if (!Active)
                return;
            foreach (string file in Files(SaveDirectory))
                File.Delete(file);
        }

        /// <summary>Deletes test saves and puts the original files back.</summary>
        public static void End()
        {
            if (!Active)
                return;
            ClearTestSaves();
            foreach (string backup in Files(BackupDirectory))
                File.Move(backup, Path.Combine(SaveDirectory, Path.GetFileName(backup)));
            File.Delete(Marker);
        }

        private static string[] Files(string directory) =>
            Directory.Exists(directory) ? Directory.GetFiles(directory, Pattern) : Array.Empty<string>();
    }

    /// <summary>Deletes the save files each test wrote once it finishes.</summary>
    [AttributeUsage(AttributeTargets.Assembly)]
    public sealed class RpgStorySaveIsolationActionAttribute : Attribute, ITestAction
    {
        public ActionTargets Targets => ActionTargets.Test;

        public void BeforeTest(ITest test) => RpgStorySaveIsolation.Begin();

        public void AfterTest(ITest test) => RpgStorySaveIsolation.ClearTestSaves();
    }
}

/// <summary>Moves the tester's own save files aside for the whole run.</summary>
[SetUpFixture]
public sealed class RpgStorySaveIsolationSetup
{
    [OneTimeSetUp]
    public void MoveSavesAside() => Rpg.Tests.Editor.RpgStorySaveIsolation.Begin();

    [OneTimeTearDown]
    public void RestoreSaves() => Rpg.Tests.Editor.RpgStorySaveIsolation.End();
}
