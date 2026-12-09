using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class CombatLockBreakDirectorLifecycleTests
    {
        private GameObject root;
        private CombatLockBreakRuntimeDirector director;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("CombatLockBreakDirectorLifecycleRoot");
            director = root.AddComponent<CombatLockBreakRuntimeDirector>();
        }

        [TearDown]
        public void TearDown()
        {
            if (director != null)
                director.DetachBattle();
            director = null;
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
        }

        [Test]
        public void HudView_IsDisposedReflectsExternalTeardownImmediately_AndIgnoresInvalidAspect()
        {
            var tracker = new EchoWellAcousticBreakTracker(startingMomentum: 1);
            var view = new CombatLockBreakHudView(root.transform, tracker);
            try
            {
                Vector3 initialScale = view.Panel.localScale;
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(float.NaN));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(float.PositiveInfinity));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(float.NegativeInfinity));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(0f));
                Assert.DoesNotThrow(() => view.LayoutForViewportAspect(-1.5f));
                Assert.That(view.Panel.localScale, Is.EqualTo(initialScale));

                Assert.That(view.IsDisposed, Is.False);
                UnityEngine.Object.DestroyImmediate(view.Panel.gameObject);
                Assert.That(view.IsDisposed, Is.True);
            }
            finally
            {
                view.Dispose();
            }
        }

        [Test]
        public void Director_ExternalHudTeardown_ClearsAttachedStateAndAllowsReattach()
        {
            Assert.That(director.AttachForBattle(BattleContextMode.EchoWellParty, startingMomentum: 1), Is.True);
            Assert.That(director.IsBattleAttached, Is.True);
            Assert.That(director.HudView, Is.Not.Null);

            UnityEngine.Object.DestroyImmediate(director.HudView.Panel.gameObject);

            Assert.That(director.IsBattleAttached, Is.False);
            Assert.That(director.HudView, Is.Null);
            Assert.That(director.Adapter, Is.Null);
            Assert.That(director.ObserveEchoWellAcousticAction(CombatLockKind.WetClothMuffle), Is.False);
            Assert.That(director.ObserveSnapshots(Array.Empty<OrkPartyBridge.BattleUnitSnapshot>()), Is.False);

            Assert.That(director.AttachForBattle(BattleContextMode.EchoWellParty, startingMomentum: 1), Is.True);
            Assert.That(director.IsBattleAttached, Is.True);
            Assert.That(director.HudView, Is.Not.Null);
            Assert.That(director.ActiveMode, Is.EqualTo(BattleContextMode.EchoWellParty));
        }

        [Test]
        public void Director_ManualHudDispose_ClearsAttachedStateCleanly()
        {
            Assert.That(director.AttachForBattle(BattleContextMode.EchoWellParty, startingMomentum: 1), Is.True);
            Assert.That(director.IsBattleAttached, Is.True);

            director.HudView.Dispose();

            Assert.That(director.IsBattleAttached, Is.False);
            Assert.That(director.HudView, Is.Null);
            Assert.That(director.Adapter, Is.Null);
            Assert.That(director.ObserveSnapshots(Array.Empty<OrkPartyBridge.BattleUnitSnapshot>()), Is.False);
        }

        [Test]
        public void Director_InvalidBattleContextMode_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                director.AttachForBattle((BattleContextMode)999));
            Assert.That(director.IsBattleAttached, Is.False);
            Assert.That(director.HudView, Is.Null);
        }
    }
}
