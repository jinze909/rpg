using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class CombatLockBreakHudConstructorLeakTests
    {
        [Test]
        public void NullTrackerConstructorsThrowBeforeCreatingCanvasOrSubscribingLocalization()
        {
            var root = new GameObject("LockBreakHudCtorLeakRoot");
            string prevLang = RpgUiLocalization.Language;
            try
            {
                Assert.Throws<ArgumentNullException>(() =>
                    new CombatLockBreakHudView(root.transform, (S00BridgeheadCableTracker)null));
                Assert.That(root.transform.childCount, Is.Zero,
                    "Failed S00 constructor must not leak an orphaned HUD canvas.");

                Assert.Throws<ArgumentNullException>(() =>
                    new CombatLockBreakHudView(root.transform, (EchoWellAcousticBreakTracker)null));
                Assert.That(root.transform.childCount, Is.Zero,
                    "Failed EchoWell constructor must not leak an orphaned HUD canvas.");

                // Switching localization after failed constructions must stay clean.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(root.transform.childCount, Is.Zero);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(prevLang);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
