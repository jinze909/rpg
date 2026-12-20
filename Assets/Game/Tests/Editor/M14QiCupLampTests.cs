using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M14 C·识别灯: on the old-canal run the lead boat's lamp is
    /// shaded with Qi Que's black clay cup only when M04 recorded that you took
    /// it; otherwise the fleet's ordinary shaded lamp is used.
    /// </summary>
    public sealed class M14QiCupLampTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        [Test]
        public void TheCupShadesTheLampOnlyWhenItCameAlong()
        {
            AssertLamp(M13ApproachRoute.RouteCOldCanalNightRun, 1, true, "m14-canal-qi-cup-lamp");
            AssertLamp(M13ApproachRoute.RouteCOldCanalNightRun, 0, false, "m14-canal-plain-lamp");
            AssertLamp(M13ApproachRoute.RouteCOldCanalNightRun, 2, false, null);
            AssertLamp(M13ApproachRoute.RouteCOldCanalNightRun, 3, false, null);
            AssertLamp(M13ApproachRoute.RouteASupervisedCivilian, 1, false, null);
        }

        private static string Compact(string text) =>
            System.Text.RegularExpressions.Regex.Replace(text, @"\s+", "");

        private static void AssertLamp(M13ApproachRoute route, int cupRecorded, bool shaded, string capture)
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            Assert.That(M13DepartureRiskFacts.TryRecordDeparture(new M13DepartureRecord(
                route, true, false, false, false), read, write), Is.True);
            values[M04QiQueCupFacts.CupCarriedKey] = cupRecorded;
            Assert.That(M14FinalPassageSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            Assert.That(session.LeadLampShadedByQiCup, Is.EqualTo(shaded));
            if (route != M13ApproachRoute.RouteCOldCanalNightRun)
                return;

            var root = new GameObject("M14 Qi cup lamp");
            string language = RpgUiLocalization.Language;
            M14FinalPassageHost host = null;
            try
            {
                foreach (bool chinese in new[] { true, false })
                {
                    string locale = chinese ? "zh" : "en";
                    RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
                    host = new M14FinalPassageHost(root.transform,
                        () => true, () => false, () => false, () => false, () => false, () => false,
                        () => new M14CivilianCounts(12, 3, 2), read, write);
                    Assert.That(host.TryOpen(), Is.True);
                    var view = host.ActiveView;
                    var pager = view.Pager;
                    string body = Compact(pager.FullText);
                    string cup = chinese ? "黑泥丑杯挡住了" : "ugly black clay cup is set over the lamp";
                    string plain = chinese ? "灯遮去了大半" : "lamp is shaded";
                    if (chinese)
                        StringAssert.Contains("浅底船队一条接一条滑进旧运渠", body);
                    Assert.That(body.Contains(Compact(plain)), Is.EqualTo(!shaded));
                    Assert.That(body.Contains(Compact(cup)), Is.EqualTo(shaded));
                    if (capture != null)
                    {
                        var canvas = view.Body.GetComponentInParent<Canvas>();
                        pager.RevealPage();
                        Assert.That(pager.PageIndex, Is.Zero, "The lamp is described on the first page.");
                        Assert.That(Compact(pager.PageText.text),
                            Does.Contain(Compact(shaded ? cup : plain)));
                        Canvas.ForceUpdateCanvases();
                        RpgFrameCapture.CaptureStoryCanvas(canvas, capture + "-" + locale);
                    }
                    host.Dispose();
                    host = null;
                }
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
