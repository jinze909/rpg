using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgMapPlayabilityMaintenanceGateTests
    {
        [Test]
        public void PlayabilityMaintenanceGate_PassesAllFourRegionsWithZeroLeaks()
        {
            // Warm up one-time UGUI/font caches before steady-state leak baseline.
            RpgMapPlayabilityGateReport warmup = RpgMapPlayabilityMaintenanceGate.RunFullAudit();
            Assert.IsTrue(warmup.Passed, string.Join("\n", warmup.Issues));

            int texBefore = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
            int spriteBefore = Resources.FindObjectsOfTypeAll<Sprite>().Length;

            RpgMapPlayabilityGateReport report = RpgMapPlayabilityMaintenanceGate.RunFullAudit();
            Assert.IsTrue(report.Passed, string.Join("\n", report.Issues));
            Assert.Greater(report.TotalChecks, 123);
            Assert.AreEqual(report.TotalChecks, report.PassedChecks);
            Assert.AreEqual(0, report.Issues.Count);
            Assert.IsTrue(report.FormattedReportZh.Contains("通过"));

            Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Texture2D>().Length, texBefore);
            Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<Sprite>().Length, spriteBefore);
        }
    }
}
