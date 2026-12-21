using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M10 三·开口: when the M00 roll call was answered on the
    /// third call (identity_reveal = 应声第3遍), Han Qiao speaks first in
    /// the back corridor: "你等了三遍。我数了。" Otherwise you speak first.
    /// </summary>
    public sealed class M10HanWaitedThreeTests
    {
        private static string CorridorText(bool waitedForThirdCall, bool passReader = true)
        {
            var root = new GameObject("M10 Han Qiao counted the calls");
            M10AssemblyView view = null;
            try
            {
                M10AssemblySession session = M10AssemblyViewLifecycleTests.CreateVerifiedSession();
                view = new M10AssemblyView(root.transform, session,
                    () => true, () => true, () => false, () => false, () => { },
                    waitedForThirdCall: passReader ? () => waitedForThirdCall : (System.Func<bool>)null);
                view.ObserveNoticeButton.onClick.Invoke();
                view.ReconcileRecordsButton.onClick.Invoke();
                Assert.That(session.Phase, Is.EqualTo(M10AssemblyPhase.HanQiaoConfrontation));
                return view.Body.text;
            }
            finally
            {
                view?.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HanQiaoSaysHeCountedOnlyWhenYouAnsweredOnTheThirdCall()
        {
            string waited = RpgUiLocalization.Get("m10.assembly.corridor.waited_three");
            string opening = RpgUiLocalization.Get("m10.assembly.corridor.opening");
            string carries = RpgUiLocalization.Get("m10.assembly.corridor.carries_copy");

            Assert.That(CorridorText(true), Is.EqualTo(opening + waited + carries),
                "He speaks first, then you lay out the copy.");
            Assert.That(CorridorText(false), Is.EqualTo(opening + carries));
            Assert.That(CorridorText(true, passReader: false), Is.EqualTo(opening + carries),
                "Without the M00 reading nothing is assumed.");
        }

        [Test]
        public void TheLineIsTheScriptsInBothLanguages()
        {
            Assert.That(RpgUiLocalization.Get("m10.assembly.corridor.waited_three", RpgUiLocalization.Chinese),
                Does.Contain("韩峤：“你等了三遍。我数了。”"));
            Assert.That(RpgUiLocalization.Get("m10.assembly.corridor.waited_three", RpgUiLocalization.English),
                Does.Contain("Han Qiao: \"You waited for the third call. I counted.\""));
        }
    }
}
