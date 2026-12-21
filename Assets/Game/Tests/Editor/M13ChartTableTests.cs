using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M13 二 (新增细节): at Qi Que's chart table the lantern
    /// sways overhead and four weights hold the chart; once all six
    /// preparations are checked, the lantern oil has burned down a notch.
    /// </summary>
    public sealed class M13ChartTableTests
    {
        [Test]
        public void ChartTableShowsTheLanternAndTheFourWeights()
        {
            var root = new GameObject("M13 chart table");
            string language = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                var session = new M13DepartureRiskSession();
                using (var view = new M13DepartureRiskView(root.transform, session, _ => { }))
                {
                    view.Refresh();
                    string zh = view.Summary.text;
                    StringAssert.Contains("海图上压着四块镇纸：一块石头，一只茶杯，一把扳手，还有一本账册。", zh);
                    StringAssert.Contains("海图上，钟楼的信号绳", zh);
                    Assert.That(zh, Does.Not.Contain("风灯里的油下去了一截"));
                    Assert.That(zh.IndexOf("四块镇纸", System.StringComparison.Ordinal),
                        Is.LessThan(zh.IndexOf("海图上，钟楼的信号绳", System.StringComparison.Ordinal)));

                    Assert.That(session.TryConfirmSafetyPreparation(true), Is.True);
                    view.Refresh();
                    zh = view.Summary.text;
                    StringAssert.Contains("风灯里的油下去了一截。六项准备都核完了。", zh);

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    view.Refresh();
                    StringAssert.Contains("Four weights hold the chart flat", view.Summary.text);
                    StringAssert.Contains("The oil in the lantern has burned down a notch. All six preparations are checked.",
                        view.Summary.text);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
                Object.DestroyImmediate(root);
            }
        }
    }
}
