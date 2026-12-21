using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_ST06 二·门槛那封信: at the welcome supper Xiaoman says
    /// "门槛那封信，是我写的。" after swapping the wine for tea, only when Tao
    /// Ji herself received that letter in M06. Otherwise the line is left out.
    /// </summary>
    public sealed class ST06DoorstepLetterTests
    {
        private static string SupperText(Func<bool> readTheLetter)
        {
            var root = new GameObject("ST06 doorstep letter");
            var values = new Dictionary<string, int>();
            ST06TaoJiHomecomingViewTests.SeedM07TaoJiRescued(values);
            Func<string, int> read = key => values.TryGetValue(key, out int value) ? value : 0;
            ST06TaoJiHomecomingView view = null;
            try
            {
                Assert.That(ST06TaoJiHomecomingSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = new ST06TaoJiHomecomingView(root.transform, session, _ => { }, readTheLetter);
                view.CoverUpButton.onClick.Invoke();
                view.RemediateCoverUpButton.onClick.Invoke();
                view.HoldWelcomeDinnerButton.onClick.Invoke();
                return view.Body.text;
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static string Copy(string key) => RpgUiLocalization.Get(key);

        [Test]
        public void XiaomanOwnsUpToTheLetterOnlyWhenTaoJiReadIt()
        {
            string body = Copy("st06.taoji_homecoming.supper.body");
            string letter = Copy("st06.taoji_homecoming.supper.doorstep_letter");
            string rollName = Copy("st06.taoji_homecoming.supper.roll_name");

            Assert.That(SupperText(() => true), Is.EqualTo(body + letter + rollName),
                "After the tea, before her father calls her name.");
            Assert.That(SupperText(() => false), Is.EqualTo(body + rollName));
            Assert.That(SupperText(null), Is.EqualTo(body + rollName),
                "Without the M06 reading nothing is assumed.");
        }

        [Test]
        public void TheSupperKeepsTheScriptsOrderInBothLanguages()
        {
            string zh = RpgUiLocalization.Get("st06.taoji_homecoming.supper.body", RpgUiLocalization.Chinese);
            Assert.That(zh, Does.EndWith("小满起身，给她换了一杯茶。"));
            Assert.That(RpgUiLocalization.Get("st06.taoji_homecoming.supper.doorstep_letter",
                    RpgUiLocalization.Chinese),
                Is.EqualTo("\n小满（坐回去，没看她）：“门槛那封信，是我写的。”"));
            Assert.That(RpgUiLocalization.Get("st06.taoji_homecoming.supper.roll_name",
                    RpgUiLocalization.Chinese),
                Does.StartWith("\n父亲清了清嗓子").And.EndWith("我一直想这么叫你一次。”"));
            Assert.That(RpgUiLocalization.Get("st06.taoji_homecoming.supper.doorstep_letter",
                    RpgUiLocalization.English),
                Does.Contain("The letter about the doorstep. I wrote it."));
        }
    }
}
