using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using Unity.Profiling;

namespace Rpg.Tests.Editor
{
    // Modernization M10 (profiling): the per-frame hot paths carry named
    // Profiler markers, so a Profiler capture shows where a frame went
    // without Deep Profiling. Names are "Rpg.<Class>.<Method>"; see
    // docs/technical/MODERN_2D_RPG_STACK.md for the list.
    public sealed class ProfilerMarkerHotPathTests
    {
        private static readonly (Type Owner, string Field, string Name)[] Expected =
        {
            (typeof(RpgLargeMapChunkRenderer), "UpdateStreamingFocusMarker", "Rpg.RpgLargeMapChunkRenderer.UpdateStreamingFocus"),
            (typeof(RpgLargeMapChunkRenderer), "LoadChunkMarker", "Rpg.RpgLargeMapChunkRenderer.LoadChunk"),
            (typeof(RpgStageWorld), "LateUpdateMarker", "Rpg.RpgStageWorld.LateUpdate"),
            (typeof(RpgStageWorld), "SyncMarker", "Rpg.RpgStageWorld.Sync"),
            (typeof(RpgStageWorld), "AnimateMarker", "Rpg.RpgStageWorld.Animate"),
            (typeof(LinchaoSquareWorld), "AnimateSceneMarker", "Rpg.LinchaoSquareWorld.AnimateScene"),
            (typeof(LinchaoSquareWorld), "DecorativeWindowBatchMarker", "Rpg.LinchaoSquareWorld.BuildDecorativeWindowBatch"),
            (typeof(LinchaoSquareWorld), "SetTimeOfDayMarker", "Rpg.LinchaoSquareWorld.SetTimeOfDay"),
            (typeof(RpgLargeMapExplorerController), "StepMovementMarker", "Rpg.RpgLargeMapExplorerController.StepMovement"),
            (typeof(RpgDialoguePager), "SyncMarker", "Rpg.RpgDialoguePager.Sync"),
            (typeof(RpgDialoguePager), "PaginateMarker", "Rpg.RpgDialoguePager.Paginate"),
            (typeof(RpgMapPlayModeController), "StepWorldFrameMarker", "Rpg.RpgMapPlayModeController.StepWorldFrame"),
            (typeof(RpgMapPlayModeController), "RefreshExplorationHudMarker", "Rpg.RpgMapPlayModeController.RefreshExplorationHud"),
            (typeof(RpgMapStatusOverlayHud), "ReadCompletionSummaryMarker", "Rpg.RpgMapStatusOverlayHud.ReadCompletionSummary"),
            (typeof(RpgMapMinimapHud), "UpdatePlayerAndCompassMarker", "Rpg.RpgMapMinimapHud.UpdatePlayerAndCompass"),
            (typeof(RpgMapMinimapHud), "RefreshLandmarkPinsMarker", "Rpg.RpgMapMinimapHud.RefreshLandmarkPins"),
        };

        [Test]
        public void HotPathMarkersAreStaticReadonlyAndNamedAfterTheirMethod()
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (owner, fieldName, name) in Expected)
            {
                FieldInfo field = owner.GetField(fieldName,
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                Assert.That(field, Is.Not.Null, owner.Name + "." + fieldName + " is missing.");
                Assert.That(field.FieldType, Is.EqualTo(typeof(ProfilerMarker)), fieldName);
                Assert.That(field.IsInitOnly, Is.True, fieldName + " must be static readonly.");
                var marker = (ProfilerMarker)field.GetValue(null);
                Assert.That(marker.Handle, Is.Not.EqualTo(IntPtr.Zero), name + " was never created.");

                Assert.That(name, Does.StartWith("Rpg." + owner.Name + "."), name);
                Assert.That(names.Add(name), Is.True, "Duplicate marker name " + name);

                // The marker string itself is the contract the Profiler shows.
                string source = File.ReadAllText(Directory.GetFiles("Assets/Game/Runtime", owner.Name + ".cs", SearchOption.AllDirectories)[0]);
                Assert.That(source, Does.Contain("new ProfilerMarker(\"" + name + "\")"),
                    owner.Name + " must declare the marker " + name);
                Assert.That(source, Does.Contain(fieldName + ".Auto()"),
                    owner.Name + " must open " + fieldName + " around its hot path.");
            }
        }
    }
}
