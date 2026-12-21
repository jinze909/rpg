using System;
using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    // SCENE_SCRIPT_M04 section 4: after Lu Jun's contact says "人带回来，
    // 总要有归属", you stand at the gangway turning the word over.
    public sealed class M04DockBelongingTests
    {
        [Test]
        public void YouTurnTheWordOverAfterLuJunsContactLeaves()
        {
            foreach (M03VoyageChoice route in Enum.GetValues(typeof(M03VoyageChoice)))
            {
                string zh = M04DockPreflightCopy.Describe(M04DockPreflightStage.DawnSupply, route, true);
                string en = M04DockPreflightCopy.Describe(M04DockPreflightStage.DawnSupply, route, false);
                Assert.That(zh, Does.EndWith("在雾里一闪。\n你在跳板口站了一会儿。归属这两个字，你在心里翻过来又翻过去，像翻一块烙饼，翻不出哪一面是熟的。"),
                    route.ToString());
                Assert.That(en, Does.Contain("flashing once in the fog.\nYou stand at the gangway")
                    .And.Contain("which side is done"), route.ToString());
            }
        }

        [Test]
        public void TheThoughtStaysAtTheDawnSupplyPage()
        {
            foreach (M04DockPreflightStage stage in new[]
                { M04DockPreflightStage.VerifyVoyageRoute, M04DockPreflightStage.VerifyPhysicalReadiness })
            {
                Assert.That(M04DockPreflightCopy.Describe(stage, M03VoyageChoice.QiQueMerchant, true),
                    Does.Not.Contain("归属这两个字"), stage.ToString());
            }
        }
    }
}
