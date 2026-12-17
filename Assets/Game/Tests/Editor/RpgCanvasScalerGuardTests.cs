using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    // DISPLAY-001: Runtime canvases fit their authored reference area via
    // RpgUiTheme.FitReferenceArea / CreateScreenCanvas (ScreenMatchMode.Expand)
    // so ultra-wide, 4:3, and portrait viewports never clip or shrink the
    // reference area under MatchWidthOrHeight.
    public sealed class RpgCanvasScalerGuardTests
    {
        private const string RuntimeSources = "Assets/Game/Runtime";
        private const string ForbiddenMatchMode = "MatchWidthOrHeight";

        [Test]
        public void RuntimeCanvasScalersDoNotUseMatchWidthOrHeight()
        {
            Assert.That(Directory.Exists(RuntimeSources), Is.True, RuntimeSources);
            var offenders = new List<string>();
            foreach (string file in Directory.GetFiles(RuntimeSources, "*.cs", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                if (File.ReadAllText(file).Contains(ForbiddenMatchMode))
                    offenders.Add(path);
            }

            offenders.Sort(StringComparer.Ordinal);
            Assert.That(offenders, Is.Empty,
                "Configure runtime CanvasScalers via RpgUiTheme.FitReferenceArea (ScreenMatchMode.Expand) " +
                "instead of " + ForbiddenMatchMode + ": " + string.Join(", ", offenders));
        }

        [Test]
        public void FitReferenceAreaConfiguresExpandModeWithRequestedReferenceResolution()
        {
            var host = new GameObject("CanvasScaler guard check", typeof(Canvas), typeof(CanvasScaler));
            try
            {
                var scaler = host.GetComponent<CanvasScaler>();
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;

                RpgUiTheme.FitReferenceArea(scaler, new Vector2(320f, 180f));
                Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(scaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
                Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(320f, 180f)));

                RpgUiTheme.FitReferenceArea(scaler, new Vector2(1920f, 1080f));
                Assert.That(scaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
                Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(1920f, 1080f)));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }
    }
}
