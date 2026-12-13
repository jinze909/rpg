using System;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;
using Effect = Rpg.Runtime.S00TutorialBattleEffect;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Each resolved S00 bridgehead tutorial moment must start exactly its own
    /// existing effect on the figure it concerns, moments that are not wired
    /// must start nothing, and StopAll must return every effect to dormant
    /// without creating a host. All hosts are explicit; nothing here runs in
    /// Play Mode.
    /// </summary>
    public sealed class S00TutorialBattleEffectsTests
    {
        private const float Pixel = 1f / 16f;
        private const int FigureOrder = -2312;

        // Small coordinates keep float rounding far below the 1/16 grid.
        private static readonly Vector3 HeroCenter = new Vector3(12f, 20.75f, 0f);
        private static readonly Vector3[] EnemyCenters =
        {
            new Vector3(6f, 20.75f, 0f),
            new Vector3(4.5f, 21.0625f, 0f),
            new Vector3(3f, 21.375f, 0f),
        };

        private GameObject root;
        private RpgLiveCombatCriticalImpactStarburstOverhaul starburst;
        private RpgLiveCombatShieldParrySparkOverhaul shieldParry;
        private RpgLiveCombatArmorBreakShatterOverhaul armorBreak;
        private RpgLiveCombatEnemyTelegraphIndicatorOverhaul telegraph;
        private S00TutorialBattleEffects.Hosts hosts;
        private bool[] figureVisible;
        private Transform[] figureTransforms;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("S00 tutorial effects test root");
            starburst = Host<RpgLiveCombatCriticalImpactStarburstOverhaul>("Starburst host");
            shieldParry = Host<RpgLiveCombatShieldParrySparkOverhaul>("Shield parry host");
            armorBreak = Host<RpgLiveCombatArmorBreakShatterOverhaul>("Armor break host");
            telegraph = Host<RpgLiveCombatEnemyTelegraphIndicatorOverhaul>("Telegraph host");
            hosts = new S00TutorialBattleEffects.Hosts
            {
                Starburst = starburst,
                ShieldParry = shieldParry,
                ArmorBreak = armorBreak,
            };
            figureVisible = new[] { true, true, true, true };
            figureTransforms = new Transform[4];
            for (int i = 0; i < figureTransforms.Length; i++)
            {
                var figure = new GameObject("S00 fake figure " + (i - 1));
                figure.transform.SetParent(root.transform, false);
                figure.transform.position = i == 0 ? HeroCenter : EnemyCenters[i - 1];
                figureTransforms[i] = figure.transform;
            }
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            RpgLiveCombatCriticalImpactStarburstOverhaul.ReleaseCachedSprites();
            RpgLiveCombatShieldParrySparkOverhaul.ReleaseCachedSprites();
            RpgLiveCombatArmorBreakShatterOverhaul.ReleaseCachedSprites();
            RpgLiveCombatEnemyTelegraphIndicatorOverhaul.ReleaseCachedSprites();
        }

        [Test]
        public void ProceduralCombatEffectsUseTheSharedUnlitSpriteMaterial()
        {
            Material material = RpgLiveCombatEffectMaterial.UnlitSpriteMaterial;
            Assert.IsNotNull(material, "The unlit combat-effect material must be included in Resources.");
            Assert.IsNotNull(material.shader);
            Assert.AreEqual("Universal Render Pipeline/2D/Sprite-Unlit-Default", material.shader.name);

            // EditMode AddComponent does not invoke runtime Awake; trigger each
            // effect once so its pooled SpriteRenderers exist before inspection.
            starburst.TriggerCriticalImpact(Vector3.zero);
            shieldParry.TriggerShieldBlock(Vector3.zero);
            armorBreak.TriggerArmorBreak(Vector3.zero);

            AssertHostUsesMaterial(starburst, material);
            AssertHostUsesMaterial(shieldParry, material);
            AssertHostUsesMaterial(armorBreak, material);
        }

        [Test]
        public void AttackOnOffBalanceSpearman_PlaysOnlyTheBonusStarburstOnIt()
        {
            var effects = new S00TutorialBattleEffects(FakeAnchors, hosts);
            var turnStart = new S00TutorialState(2, 8, 5, 5, 5, 1 << 1, 0);

            Effect played = effects.PresentHeroAction(S00TutorialAction.Attack(1), turnStart);

            Assert.AreEqual(Effect.BonusStrike, played);
            Assert.IsTrue(starburst.IsBurstActive);
            Transform star = starburst.transform.Find("CritImpactStarburst");
            Assert.IsNotNull(star);
            AssertOnPixel(Quantize(EnemyCenters[1]), star.position);
            AssertOnly(Effect.BonusStrike);
        }

        [Test]
        public void PlainAttackShieldAndSteady_PlayNothingForTheHero()
        {
            var effects = new S00TutorialBattleEffects(FakeAnchors, hosts);
            var turnStart = new S00TutorialState(3, 8, 5, 5, 5, 1 << 1, 0);

            Assert.AreEqual(Effect.None, effects.PresentHeroAction(S00TutorialAction.Attack(0), turnStart),
                "A plain blow already has the hit feedback.");
            Assert.AreEqual(Effect.None, effects.PresentHeroAction(S00TutorialAction.Shield, turnStart));
            Assert.AreEqual(Effect.None, effects.PresentHeroAction(S00TutorialAction.Steady, turnStart));
            AssertOnly(Effect.None);
        }

        [Test]
        public void ShieldedThrust_PlaysGuardOnHeroAndBrokenGuardOnThruster()
        {
            var effects = new S00TutorialBattleEffects(FakeAnchors, hosts);

            Effect played = effects.PresentEnemyAction(0,
                new S00TutorialEnemyResolution(0, S00TutorialIntent.Thrust, 1, true, false));

            Assert.AreEqual(Effect.ShieldBlock | Effect.GuardBroken, played);
            Transform crest = shieldParry.transform.Find("GuardShieldWardCrest");
            Assert.IsNotNull(crest);
            // The crest is drawn 0.15 units above the anchored center.
            AssertOnPixel(Quantize(HeroCenter + new Vector3(0f, 0.15f, 0f)), crest.position);
            Transform left = armorBreak.transform.Find("ArmorBreakLeftHalf");
            Assert.IsNotNull(left);
            Assert.IsTrue(left.GetComponent<SpriteRenderer>().enabled);
            Assert.AreEqual(EnemyCenters[0].x, left.position.x + 0.04f, 0.07f,
                "The broken guard splits around the thruster, not the hero.");
            AssertOnly(Effect.ShieldBlock | Effect.GuardBroken);
        }

        [Test]
        public void ThreeShieldedSpearmenInOneEnemyPhase_KeepEveryGuardAndArmorBreakVisible()
        {
            var effects = new S00TutorialBattleEffects(FakeAnchors, hosts);

            for (int enemy = 0; enemy < S00TutorialState.EnemyCount; enemy++)
            {
                Effect played = effects.PresentEnemyAction(enemy,
                    new S00TutorialEnemyResolution(enemy, S00TutorialIntent.Thrust, 1, true, false));

                Assert.AreEqual(Effect.ShieldBlock | Effect.GuardBroken, played,
                    "Each shielded thrust must start feedback for the hero and the spearman.");
            }

            Assert.AreEqual(S00TutorialState.EnemyCount, shieldParry.ActiveGuardCount,
                "Later shield blocks must not replace earlier bursts.");
            Assert.AreEqual(S00TutorialState.EnemyCount, armorBreak.ActiveShatterCount,
                "All three spearmen must retain their own concurrent guard break.");

            for (int enemy = 0; enemy < S00TutorialState.EnemyCount; enemy++)
            {
                string suffix = enemy == 0 ? string.Empty : "_" + enemy;
                Transform crest = shieldParry.transform.Find("GuardShieldWardCrest" + suffix);
                Assert.IsNotNull(crest, "Missing shield burst slot " + enemy + ".");
                Assert.IsTrue(crest.GetComponent<SpriteRenderer>().enabled,
                    "Every shield burst must remain visible.");
                AssertOnPixel(Quantize(HeroCenter + new Vector3(0f, 0.15f, 0f)), crest.position);

                Transform left = armorBreak.transform.Find("ArmorBreakLeftHalf" + suffix);
                Assert.IsNotNull(left, "Missing armor-break slot " + enemy + ".");
                Assert.IsTrue(left.GetComponent<SpriteRenderer>().enabled,
                    "Every spearman's armor break must remain visible.");
                Assert.AreEqual(EnemyCenters[enemy].x, left.position.x + 0.04f, 0.07f,
                    "Each shatter must remain anchored to its own spearman.");
            }

            shieldParry.AdvanceGuard(0.12f);
            armorBreak.AdvanceShatter(0.12f);
            Assert.AreEqual(S00TutorialState.EnemyCount, shieldParry.ActiveGuardCount,
                "All shield bursts should survive the first animation interval.");
            Assert.AreEqual(S00TutorialState.EnemyCount, armorBreak.ActiveShatterCount,
                "All armor breaks should survive the first animation interval.");
        }

        [Test]
        public void ShieldedThrust_ArmorBreakFollowsTheSpearmanDuringDashBack()
        {
            var effects = new S00TutorialBattleEffects(FakeAnchors, hosts);
            Transform figure = figureTransforms[1];

            Effect played = effects.PresentEnemyAction(0,
                new S00TutorialEnemyResolution(0, S00TutorialIntent.Thrust, 1, true, false));

            Assert.AreEqual(Effect.ShieldBlock | Effect.GuardBroken, played);
            Transform left = armorBreak.transform.Find("ArmorBreakLeftHalf");
            Assert.IsNotNull(left);
            Vector3 before = left.position;
            Vector3 recoil = new Vector3(0.5f, 0.25f, 0f);
            figure.position += recoil;
            armorBreak.AdvanceShatter(0f);

            Assert.AreEqual(before.x + recoil.x, left.position.x, 1e-4f,
                "The split shield follows the visible spearman's horizontal recoil.");
            Assert.AreEqual(before.y + recoil.y, left.position.y, 1e-4f,
                "The split shield follows the visible spearman's vertical recoil.");
        }

        [Test]
        public void ShieldedHeavyThrust_PlaysTheSameGuardAndBrokenGuard()
        {
            var effects = new S00TutorialBattleEffects(FakeAnchors, hosts);

            Effect played = effects.PresentEnemyAction(2,
                new S00TutorialEnemyResolution(2, S00TutorialIntent.Heavy, 4, true, false));

            Assert.AreEqual(Effect.ShieldBlock | Effect.GuardBroken, played);
            AssertOnly(Effect.ShieldBlock | Effect.GuardBroken);
        }

        [Test]
        public void SteadiedSway_BreaksOnlyTheSwayersGuard()
        {
            var effects = new S00TutorialBattleEffects(FakeAnchors, hosts);

            Effect played = effects.PresentEnemyAction(1,
                new S00TutorialEnemyResolution(1, S00TutorialIntent.Sway, 0, true, false));

            Assert.AreEqual(Effect.GuardBroken, played, "Steady catches no spear, so no shield guard plays.");
            AssertOnly(Effect.GuardBroken);
        }

        [Test]
        public void WindUp_LeavesTheWarningToTheOverheadIntentPlate()
        {
            // The old amber ground ring and side "!" badge were almost
            // invisible on the night bridge (S00-FX-002). The heavy-thrust
            // warning is now the spearman's own overhead intent plate, so a
            // wind-up starts no separate effect, not even with a host present.
            var effects = new S00TutorialBattleEffects(FakeAnchors, hosts);

            Effect played = effects.PresentEnemyAction(2,
                new S00TutorialEnemyResolution(2, S00TutorialIntent.Brace, 0, false, true));

            Assert.AreEqual(Effect.None, played);
            Assert.AreEqual(0, telegraph.ActiveTelegraphCount, "No telegraph ring or badge on the bridge.");
            AssertOnly(Effect.None);
        }

        [Test]
        public void UnchangedResolutions_PlayNothing()
        {
            var effects = new S00TutorialBattleEffects(FakeAnchors, hosts);

            Assert.AreEqual(Effect.None, effects.PresentEnemyAction(0,
                new S00TutorialEnemyResolution(0, S00TutorialIntent.Advance, 1, false, false)));
            Assert.AreEqual(Effect.None, effects.PresentEnemyAction(0,
                new S00TutorialEnemyResolution(0, S00TutorialIntent.Thrust, 3, false, false)),
                "An unblocked thrust already has the hit feedback.");
            Assert.AreEqual(Effect.None, effects.PresentEnemyAction(1,
                new S00TutorialEnemyResolution(1, S00TutorialIntent.Sway, 10, false, false)));
            Assert.AreEqual(Effect.None, effects.PresentEnemyAction(2,
                new S00TutorialEnemyResolution(2, S00TutorialIntent.Heavy, 6, false, false)));
            AssertOnly(Effect.None);
        }

        [Test]
        public void HiddenFigure_SkipsOnlyItsOwnEffect()
        {
            var effects = new S00TutorialBattleEffects(FakeAnchors, hosts);
            figureVisible[1] = false; // enemy 0 has fallen

            Effect played = effects.PresentEnemyAction(0,
                new S00TutorialEnemyResolution(0, S00TutorialIntent.Thrust, 1, true, false));

            Assert.AreEqual(Effect.ShieldBlock, played, "The hero still blocks; no figure, no broken guard.");
            AssertOnly(Effect.ShieldBlock);
            Assert.AreEqual(Effect.None, effects.PresentHeroAction(S00TutorialAction.Attack(0),
                new S00TutorialState(2, 8, 5, 5, 5, 1, 0)));
            Assert.IsFalse(starburst.IsBurstActive);
        }

        [Test]
        public void WithoutHostsOutsidePlayMode_NoMomentCreatesOrStartsAnEffect()
        {
            Assert.IsFalse(Application.isPlaying);
            int before = HostCount();
            var effects = new S00TutorialBattleEffects(FakeAnchors);

            Assert.AreEqual(Effect.None, effects.PresentHeroAction(S00TutorialAction.Attack(0),
                new S00TutorialState(2, 8, 5, 5, 5, 1, 0)));
            Assert.AreEqual(Effect.None, effects.PresentEnemyAction(0,
                new S00TutorialEnemyResolution(0, S00TutorialIntent.Thrust, 1, true, false)));
            Assert.AreEqual(Effect.None, effects.PresentEnemyAction(2,
                new S00TutorialEnemyResolution(2, S00TutorialIntent.Brace, 0, false, true)));

            Assert.AreEqual(before, HostCount());
            AssertOnly(Effect.None);
        }

        [Test]
        public void StopAll_ReturnsEveryWiredEffectToDormantWithoutCreatingHosts()
        {
            var effects = new S00TutorialBattleEffects(FakeAnchors, hosts);
            effects.PresentHeroAction(S00TutorialAction.Attack(0), new S00TutorialState(2, 8, 5, 5, 5, 1, 0));
            effects.PresentEnemyAction(1, new S00TutorialEnemyResolution(1, S00TutorialIntent.Thrust, 1, true, false));
            effects.PresentEnemyAction(2, new S00TutorialEnemyResolution(2, S00TutorialIntent.Brace, 0, false, true));
            AssertOnly(Effect.BonusStrike | Effect.ShieldBlock | Effect.GuardBroken);
            int before = HostCount();

            S00TutorialBattleEffects.StopAll();

            Assert.AreEqual(before, HostCount(), "StopAll must only find hosts, never create them.");
            AssertOnly(Effect.None);
            foreach (SpriteRenderer renderer in root.GetComponentsInChildren<SpriteRenderer>(false))
                Assert.IsFalse(renderer.enabled, renderer.name + " must stop rendering.");

            Object.DestroyImmediate(root);
            root = new GameObject("S00 tutorial effects empty root");
            int without = HostCount();
            Assert.AreEqual(before - 4, without, "The test's four hosts are gone.");
            S00TutorialBattleEffects.StopAll();
            Assert.AreEqual(without, HostCount(), "Without the test hosts StopAll still creates none.");
        }

        [Test]
        public void AttachRoutesDirectorEventsAndDetachStopsRouting()
        {
            var director = new S00BridgeheadTutorial(
                new S00BridgeheadTutorialRules(S00BridgeheadTutorialTuning.Load()));
            var effects = new S00TutorialBattleEffects(FakeAnchors, hosts);

            effects.Attach(director);
            effects.Attach(director);
            Assert.IsTrue(effects.IsAttached);
            Assert.AreEqual(1, Handlers(director, "EnemyActed").Length, "Attach twice must not subscribe twice.");
            Assert.AreEqual(1, Handlers(director, "HeroActed").Length);

            Handlers(director, "EnemyActed")[0].DynamicInvoke(1,
                new S00TutorialEnemyResolution(1, S00TutorialIntent.Sway, 0, true, false));
            AssertOnly(Effect.GuardBroken);

            S00TutorialBattleEffects.StopAll();
            effects.Detach();
            Assert.IsFalse(effects.IsAttached);
            Assert.AreEqual(0, Handlers(director, "EnemyActed").Length);
            Assert.AreEqual(0, Handlers(director, "HeroActed").Length);
        }

        [Test]
        public void FigureAnchors_ReadTheCrossingWorldMirrorsOfTheBridgeFigures()
        {
            var art = RpgPixelArtManifest.LoadDefault();
            Assert.IsNotNull(art);
            var canvas = new GameObject("S00 Whitewater playable canvas", typeof(RectTransform), typeof(Canvas))
                .GetComponent<Canvas>();
            canvas.transform.SetParent(root.transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            NewImage(canvas.transform, S00TutorialBattleEffects.HeroFigureName, art.FerryGuideSideIdle,
                new Vector2(130f, 14f));
            var figures = new Image[S00TutorialState.EnemyCount];
            for (int i = 0; i < figures.Length; i++)
                figures[i] = NewImage(canvas.transform, WhitewaterPrelude.DefenseFigureName(i), art.BridgeGuardIdle,
                    new Vector2(28f - 25f * WhitewaterPrelude.DefenseFigureIndex(i), 15f));

            WhitewaterCrossingWorld world = null;
            try
            {
                world = WhitewaterCrossingWorld.Attach(root.transform, canvas);
                Assert.IsNotNull(world, "The crossing world assets must load.");
                world.Sync();

                for (int actor = S00TutorialBattleEffects.HeroActor; actor < S00TutorialState.EnemyCount; actor++)
                {
                    Transform mirror = world.WorldRoot.Find(S00TutorialBattleEffects.FigureMirrorName(actor));
                    Assert.IsNotNull(mirror, "The world must mirror the figure of actor " + actor + ".");
                    var renderer = mirror.GetComponent<SpriteRenderer>();
                    Assert.IsTrue(S00TutorialBattleEffects.TryGetFigureAnchor(world, actor, out var anchor));
                    Assert.AreEqual(renderer.bounds.center.x, anchor.Center.x, 1e-4f);
                    Assert.AreEqual(renderer.bounds.center.y, anchor.Center.y, 1e-4f);
                    Assert.AreEqual(renderer.bounds.max.y, anchor.Top.y, 1e-4f);
                    Assert.AreEqual(renderer.sortingOrder, anchor.SortingOrder);
                    Assert.AreSame(renderer.transform, anchor.FollowTarget);
                }

                figures[0].gameObject.SetActive(false);
                world.Sync();
                Assert.IsFalse(S00TutorialBattleEffects.TryGetFigureAnchor(world, 0, out _),
                    "A fallen spearman's hidden figure anchors nothing.");
                Assert.IsTrue(S00TutorialBattleEffects.TryGetFigureAnchor(world, 1, out _));
                Assert.IsFalse(S00TutorialBattleEffects.TryGetFigureAnchor(world, S00TutorialState.EnemyCount, out _));
                Assert.IsFalse(S00TutorialBattleEffects.TryGetFigureAnchor(null, 0, out _));
            }
            finally
            {
                // OnDestroy does not run in edit mode; release tiles and sprites.
                world?.Dispose();
            }
        }

        private static void AssertHostUsesMaterial(Component host, Material expected)
        {
            SpriteRenderer[] renderers = host.GetComponentsInChildren<SpriteRenderer>(true);
            Assert.IsNotEmpty(renderers);
            foreach (SpriteRenderer renderer in renderers)
                Assert.AreSame(expected, renderer.sharedMaterial, renderer.name);
        }

        private T Host<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            return go.AddComponent<T>();
        }

        private bool FakeAnchors(int actor, out S00TutorialFigureAnchor anchor)
        {
            anchor = default;
            if (!figureVisible[actor + 1])
                return false;
            Transform followTarget = figureTransforms[actor + 1];
            Vector3 center = followTarget.position;
            anchor = Anchor(center, followTarget);
            return true;
        }

        // A 16x24 figure: its top edge is 12 px above its center.
        private static S00TutorialFigureAnchor Anchor(Vector3 center, Transform followTarget = null) =>
            new S00TutorialFigureAnchor(center, center + new Vector3(0f, 12f * Pixel, 0f),
                0, FigureOrder, followTarget);

        private void AssertOnly(Effect expected)
        {
            Assert.AreEqual((expected & Effect.BonusStrike) != 0, starburst.IsBurstActive, "Bonus starburst");
            Assert.AreEqual((expected & Effect.ShieldBlock) != 0, shieldParry.IsGuardActive, "Shield guard");
            Assert.AreEqual((expected & Effect.GuardBroken) != 0, armorBreak.IsShatterActive, "Broken guard");
            Assert.AreEqual(0, telegraph.ActiveTelegraphCount, "S00 starts no telegraph ring or badge");
        }

        private static int HostCount() =>
            Count<RpgLiveCombatCriticalImpactStarburstOverhaul>() +
            Count<RpgLiveCombatShieldParrySparkOverhaul>() +
            Count<RpgLiveCombatArmorBreakShatterOverhaul>() +
            Count<RpgLiveCombatEnemyTelegraphIndicatorOverhaul>();

        private static int Count<T>() where T : Object =>
            Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

        private static Delegate[] Handlers(S00BridgeheadTutorial director, string eventName)
        {
            FieldInfo field = typeof(S00BridgeheadTutorial).GetField(eventName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, eventName + " must be a field-like event.");
            var handler = field.GetValue(director) as Delegate;
            return handler != null ? handler.GetInvocationList() : Array.Empty<Delegate>();
        }

        private static Image NewImage(Transform parent, string name, Sprite sprite, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.rectTransform.anchoredPosition = position;
            return image;
        }

        private static Vector3 Quantize(Vector3 position) => new Vector3(
            Mathf.Round(position.x / Pixel) * Pixel,
            Mathf.Round(position.y / Pixel) * Pixel,
            position.z);

        private static void AssertOnPixel(Vector3 expected, Vector3 actual)
        {
            Assert.AreEqual(expected.x, actual.x, 1e-4f);
            Assert.AreEqual(expected.y, actual.y, 1e-4f);
        }
    }
}
