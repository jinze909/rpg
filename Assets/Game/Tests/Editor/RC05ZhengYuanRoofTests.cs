using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_RC05 三·与 RC-02 的交叉: once RC-02 is settled (Shi Leng's
    /// roof confession heard), the verified scout says he heard someone in
    /// Jingwan mended his mother's roof three times and doesn't know how to
    /// face "那个替我尽孝的人"; you tell him to go to Jingwan when he's ready.
    /// Before RC-02 he only speaks of his mother, as before.
    /// </summary>
    public sealed class RC05ZhengYuanRoofTests
    {
        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        [Test]
        public void AnswerTextsDifferOnlyByWhatHeHasHeard()
        {
            string before = RC05ThirdSquadView.MillAnswer(1, true, false, true);
            string after = RC05ThirdSquadView.MillAnswer(1, true, true, true);
            Assert.That(before, Does.Not.Contain("屋顶").And.Not.Contain("替我尽孝").And.Contain("再下山"));
            Assert.That(after, Does.Contain("连屋顶都修了三次").And.Contain("那个替我尽孝的人").And.Contain("再去镜湾"));
            Assert.That(after.Split('\n')[0], Is.EqualTo(before.Split('\n')[0]));
            Assert.That(after.Split('\n').Length, Is.EqualTo(before.Split('\n').Length));

            string en = RC05ThirdSquadView.MillAnswer(1, true, true, false);
            Assert.That(en, Does.Contain("roof three times").And.Contain("Go to Jingwan"));
            Assert.That(RC05ThirdSquadView.MillAnswer(1, false, true, true), Does.Not.Contain("替我尽孝"),
                "Unverified, he says nothing about it.");
        }

        [Test]
        public void HostHearsTheRoofOnlyAfterRc02IsSettled()
        {
            var root = new GameObject("RC05 roof");
            string previous = RpgUiLocalization.Language;
            var values = new Dictionary<string, int>();
            RC05ThirdSquadViewHostTests.SeedM08RosterCasesAvailable(values);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            RC05ThirdSquadHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                host = new RC05ThirdSquadHost(
                    root.transform, () => true, () => true, () => true,
                    () => true, () => true, () => false, read, write);
                Assert.That(host.HeardShiLengRoof(), Is.False);

                Assert.That(RC02ZhengYuanFacts.TryRecord(new RC02ZhengYuanRecord(
                    RC02IntakeChecks.All, true, RC02Resolution.AllowByException,
                    motherCalledShiLeng: false, shiLengConsented: false,
                    realZhengYuanFound: false), read, write), Is.True);
                Assert.That(host.HeardShiLengRoof(), Is.True);

                Assert.That(host.TryOpen(), Is.True);
                var view = host.ActiveView;
                view.ObserveRollCallButton.onClick.Invoke();
                view.DeliverSaltGrainButton.onClick.Invoke();
                Assert.That(host.Session.Stage, Is.EqualTo(RC05Stage.MillMeeting));
                view.VerifyZhengYuanButton.onClick.Invoke();
                Assert.That(host.Session.RealZhengYuanVerified, Is.True);
                Assert.That(view.Pager.FullText, Does.Contain("那个替我尽孝的人").And.Contain("再去镜湾"));
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
                RpgUiLocalization.SetLanguage(previous);
            }
        }
    }
}
