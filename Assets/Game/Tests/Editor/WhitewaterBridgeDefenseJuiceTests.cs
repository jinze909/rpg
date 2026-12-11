using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class WhitewaterBridgeDefenseJuiceTests
    {
        private static object playModeDomainCookie;

        [UnityTest]
        public IEnumerator TwoPlayEntriesResetBridgeVfxCachesWithoutReloadingTheDomain()
        {
            var flags = BindingFlags.Static | BindingFlags.NonPublic;
            var director = typeof(WhitewaterBridgeDefenseJuiceDirector);
            string[] cacheNames = { "slashSprite", "ringSprite", "wardSprite", "sparkSprite" };
            var cachedSprites = new FieldInfo[cacheNames.Length];
            for (int i = 0; i < cacheNames.Length; i++)
            {
                cachedSprites[i] = director.GetField(cacheNames[i], flags);
                Assert.That(cachedSprites[i], Is.Not.Null, cacheNames[i]);
            }
            var overheadField = director.GetField("overheadIntentSprites", flags);
            Assert.That(overheadField, Is.Not.Null);

            bool oldEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            var oldOptions = EditorSettings.enterPlayModeOptions;
            var cookie = new object();
            playModeDomainCookie = cookie;
            Texture2D texture = null;
            Sprite sentinel = null;
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
                EditorSettings.enterPlayModeOptionsEnabled = true;

                for (int cycle = 0; cycle < 2; cycle++)
                {
                    texture = new Texture2D(4, 4) { hideFlags = HideFlags.HideAndDontSave };
                    sentinel = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f));
                    sentinel.hideFlags = HideFlags.HideAndDontSave;
                    Assert.That(sentinel != null, Is.True, "Seed a live sprite before each entry.");
                    foreach (FieldInfo cache in cachedSprites)
                    {
                        cache.SetValue(null, sentinel);
                        Assert.That(ReferenceEquals(cache.GetValue(null), sentinel), Is.True, cache.Name);
                    }
                    var overhead = (Sprite[])overheadField.GetValue(null);
                    for (int i = 0; i < overhead.Length; i++) overhead[i] = sentinel;

                    yield return new EnterPlayMode(expectDomainReload: false);
                    yield return null;
                    Assert.That(Application.isPlaying, Is.True);
                    Assert.That(playModeDomainCookie, Is.SameAs(cookie), "The test domain must survive.");
                    // Scene reload may destroy the native sprite but its managed
                    // wrapper survives. ReferenceEquals catches stale references
                    // even when Unity's overloaded equality reports fake null.
                    foreach (FieldInfo cache in cachedSprites)
                        Assert.That(ReferenceEquals(cache.GetValue(null), sentinel), Is.False, cache.Name);
                    foreach (Sprite slot in (Sprite[])overheadField.GetValue(null))
                        Assert.That(ReferenceEquals(slot, sentinel), Is.False, "Stale overhead sprite.");
                    var fresh = WhitewaterBridgeDefenseJuiceDirector.SlashSprite();
                    Assert.That(fresh != null && !ReferenceEquals(fresh, sentinel), Is.True);
                    Assert.That(fresh.texture.filterMode, Is.EqualTo(FilterMode.Point));
                    Assert.That(Object.FindObjectsByType<WhitewaterBridgeDefenseJuiceDirector>(
                        FindObjectsInactive.Include, FindObjectsSortMode.None).Length, Is.EqualTo(1));
                    yield return new ExitPlayMode();
                    if (sentinel != null) Object.DestroyImmediate(sentinel);
                    if (texture != null) Object.DestroyImmediate(texture);
                    sentinel = null;
                    texture = null;
                }
            }
            finally
            {
                EditorSettings.enterPlayModeOptions = oldOptions;
                EditorSettings.enterPlayModeOptionsEnabled = oldEnabled;
                playModeDomainCookie = null;
                foreach (FieldInfo cache in cachedSprites)
                    if (ReferenceEquals(cache.GetValue(null), sentinel)) cache.SetValue(null, null);
                var overhead = (Sprite[])overheadField.GetValue(null);
                for (int i = 0; i < overhead.Length; i++)
                    if (ReferenceEquals(overhead[i], sentinel)) overhead[i] = null;
                if (sentinel != null) Object.DestroyImmediate(sentinel);
                if (texture != null) Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void ProceduralBridgeVfxSpritesArePointFilteredReadableNonRectangles()
        {
            Sprite[] sprites =
            {
                WhitewaterBridgeDefenseJuiceDirector.SlashSprite(),
                WhitewaterBridgeDefenseJuiceDirector.RingSprite(),
                WhitewaterBridgeDefenseJuiceDirector.WardSprite(),
                WhitewaterBridgeDefenseJuiceDirector.SparkSprite(),
            };

            foreach (Sprite s in sprites)
            {
                Assert.That(s, Is.Not.Null);
                Assert.That(s.texture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(s.texture.GetPixel(0, 0).a, Is.EqualTo(0f));
            }
        }

        [Test]
        public void StrikeAndGuardBurstsAnimateSquashFlashAndRestoreExactFigureState()
        {
            var directorObj = new GameObject("BridgeJuiceTestDirector");
            var figureObj = new GameObject("MockBridgeHero",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var figure = figureObj.GetComponent<Image>();
            Vector3 restScale = new Vector3(-1.2f, 1.1f, 1f);
            Color restColor = new Color(0.88f, 0.86f, 0.90f, 1f);
            figure.rectTransform.localScale = restScale;
            figure.color = restColor;

            try
            {
                var director = directorObj.AddComponent<WhitewaterBridgeDefenseJuiceDirector>();
                director.EnsureOverlayForTest();
                director.TriggerStrikeBurst(new Vector2(120f, 10f), -26f, Color.yellow, figure);
                director.TriggerGuardWard(new Vector2(-120f, 10f));

                Assert.That(director.ActiveBurstCount, Is.EqualTo(2));
                Assert.That(director.ActiveFigureJuiceCount, Is.EqualTo(1));

                foreach (Graphic g in directorObj.GetComponentsInChildren<Graphic>(true))
                    Assert.That(g.raycastTarget, Is.False);

                // Mid-impact: figure flashes pure white and squashes along X / stretches along Y.
                director.StepEffects(0.03f, 0.03f);
                Assert.That(figure.color, Is.EqualTo(Color.white));
                Assert.That(Mathf.Abs(figure.rectTransform.localScale.x), Is.LessThan(Mathf.Abs(restScale.x)));
                Assert.That(figure.rectTransform.localScale.y, Is.GreaterThan(restScale.y));

                // Settlement: exact non-unit rest scale & color restored, zero leaked bursts.
                director.StepEffects(0.5f, 0.53f);
                Assert.That(director.ActiveBurstCount, Is.Zero);
                Assert.That(director.ActiveFigureJuiceCount, Is.Zero);
                Assert.That(figure.rectTransform.localScale, Is.EqualTo(restScale));
                Assert.That(figure.color, Is.EqualTo(restColor));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(directorObj);
                UnityEngine.Object.DestroyImmediate(figureObj);
            }
        }
    }
}
