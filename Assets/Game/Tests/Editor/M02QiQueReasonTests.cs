using NUnit.Framework;
using Rpg.Runtime;

namespace Rpg.Tests.Editor
{
    // SCENE_SCRIPT_M02 section 1: when Han Qiao reveals Qi Que's ship loan,
    // you only learn later why she kept quiet.
    public sealed class M02QiQueReasonTests
    {
        [Test]
        public void YouLearnLaterWhyQiQueKeptTheLoanQuiet()
        {
            string zh = RpgUiLocalization.Get("m02.harbor_desk.result.qi_que_ship", RpgUiLocalization.Chinese);
            string en = RpgUiLocalization.Get("m02.harbor_desk.result.qi_que_ship", RpgUiLocalization.English);
            Assert.That(zh, Does.EndWith("你没说话。她没告诉你。你后来才知道，她是怕你因此不找她，另找别人。"));
            Assert.That(en, Does.EndWith("go to someone else instead of her."));
        }
    }
}
