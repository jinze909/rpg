using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class LinchaoDistrictBadgeLiveLocaleTests
    {
        [Test]
        public void DistrictBadgeRefreshesImmediatelyWhenLanguageChanges()
        {
            var root = new GameObject("Linchao district badge live locale test");
            LinchaoTownWalk walk = null;
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                walk = LinchaoTownWalk.Begin(root.transform, "District walk", "player_start", "harbor_archive_door",
                    "Reach the archive", "前往档案室", () => Assert.Fail("A district badge cannot finish the walk."));
                Assert.That(walk, Is.Not.Null);
                var badge = walk.GetComponentsInChildren<Image>(true)
                    .Single(image => image.name == "Linchao district badge");
                var label = badge.GetComponentInChildren<Text>(true);
                var refresh = typeof(LinchaoTownWalk).GetMethod("RefreshDistrictBadge",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(refresh, Is.Not.Null);

                Assert.That(walk.PlaceAtCell(new Vector2Int(112, 17)), Is.True);
                refresh.Invoke(walk, null);
                Assert.That(badge.gameObject.activeSelf, Is.True);
                Assert.That(label.text, Is.EqualTo("Fishing Village"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(label.text,
                    Is.EqualTo(RpgUiLocalization.Get("world.linchao.district.fishing_village", RpgUiLocalization.Chinese)));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(label.text, Is.EqualTo("Fishing Village"));

                walk.Release();
                walk = null;
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
            }
            finally
            {
                walk?.Release();
                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(root);
            }
        }
    }
}
