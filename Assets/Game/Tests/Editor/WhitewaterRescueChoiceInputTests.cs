using System.Collections;
using System.IO;
using System.Reflection;
using GamingIsLove.ORKFramework;
using GamingIsLove.Makinom;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Tilemaps;
using UnityEngine.TestTools;

namespace Rpg.Tests.Editor
{
    // The main S00 input regression follows Shen Li's rope. These two routes
    // must also require physical movement and a fresh gameplay interaction:
    // neither the authored choice nor a timer may automatically rescue Han Qiao.
    public sealed class WhitewaterRescueChoiceInputTests
    {
        private static void AssertAuthoredSprite(Image image, Sprite expected, int width, int height)
        {
            Assert.That(image, Is.Not.Null);
            Assert.That(expected, Is.Not.Null);
            Assert.That(image.sprite, Is.SameAs(expected));
            Assert.That(image.sprite.rect.width, Is.EqualTo(width));
            Assert.That(image.sprite.rect.height, Is.EqualTo(height));
            Assert.That(image.sprite.pixelsPerUnit, Is.EqualTo(16f));
            Assert.That(image.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(image.sprite.texture.mipmapCount, Is.EqualTo(1));
            Assert.That(AssetDatabase.GetAssetPath(image.sprite), Does.StartWith("Assets/Game/Art/"));
        }

        [Test]
        public void S00NightBackdropHidesEntryScreenAtAnyCanvasAspect()
        {
            var root = new GameObject("S00 night backdrop test canvas",
                typeof(RectTransform), typeof(Canvas));
            try
            {
                RectTransform canvas = root.GetComponent<RectTransform>();
                var creator = typeof(WhitewaterPrelude).GetMethod(
                    "CreateFullCanvasNightBackdrop",
                    System.Reflection.BindingFlags.Static |
                    System.Reflection.BindingFlags.NonPublic);
                Assert.That(creator, Is.Not.Null);
                var backdrop = (Image)creator.Invoke(null,
                    new object[] { canvas });
                Assert.That(backdrop.gameObject.name, Is.EqualTo("S00 night backdrop"));
                Assert.That(backdrop.raycastTarget, Is.False,
                    "Night scenery cannot intercept player movement or dialogue.");
                Assert.That(backdrop.color,
                    Is.EqualTo(new Color(0.045f, 0.070f, 0.095f)));
                RectTransform bounds = backdrop.rectTransform;
                Assert.That(bounds.anchorMin, Is.EqualTo(Vector2.zero));
                Assert.That(bounds.anchorMax, Is.EqualTo(Vector2.one));
                Assert.That(bounds.offsetMin, Is.EqualTo(Vector2.zero));
                Assert.That(bounds.offsetMax, Is.EqualTo(Vector2.zero));
                foreach (Vector2 viewport in new[]
                {
                    new Vector2(320f, 720f),
                    new Vector2(960f, 540f),
                    new Vector2(1600f, 540f)
                })
                {
                    canvas.sizeDelta = viewport;
                    Canvas.ForceUpdateCanvases();
                    Assert.That(bounds.rect.width,
                        Is.EqualTo(viewport.x).Within(0.01f));
                    Assert.That(bounds.rect.height,
                        Is.EqualTo(viewport.y).Within(0.01f));
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void S00ThirdBellBlackoutCoversAnyCanvasAspectWithoutBlockingReturn()
        {
            var root = new GameObject("S00 blackout canvas", typeof(RectTransform),
                typeof(Canvas));
            try
            {
                var canvas = root.GetComponent<RectTransform>();
                var creator = typeof(WhitewaterPrelude).GetMethod(
                    "CreateFullCanvasBlackout",
                    System.Reflection.BindingFlags.Static |
                    System.Reflection.BindingFlags.NonPublic);
                Assert.That(creator, Is.Not.Null);
                var image = (Image)creator.Invoke(null, new object[] { canvas });
                Assert.That(image.gameObject.name,
                    Is.EqualTo("S00 blackout after bridge collapse"));
                Assert.That(image.color, Is.EqualTo(Color.clear));
                Assert.That(image.raycastTarget, Is.False,
                    "The black frame cannot block the return-to-entry UGUI button.");
                RectTransform cover = image.rectTransform;
                Assert.That(cover.anchorMin, Is.EqualTo(Vector2.zero));
                Assert.That(cover.anchorMax, Is.EqualTo(Vector2.one));
                Assert.That(cover.offsetMin, Is.EqualTo(Vector2.zero));
                Assert.That(cover.offsetMax, Is.EqualTo(Vector2.zero));
                // A stretch-anchored overlay adapts to either extreme viewport
                // without another animation, camera or gameplay branch.
                foreach (Vector2 viewport in new[]
                {
                    new Vector2(1200f, 540f), new Vector2(320f, 720f)
                })
                {
                    canvas.sizeDelta = viewport;
                    Canvas.ForceUpdateCanvases();
                    Assert.That(cover.rect.width, Is.EqualTo(viewport.x).Within(0.01f));
                    Assert.That(cover.rect.height, Is.EqualTo(viewport.y).Within(0.01f));
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void S00EndingTitleStaysWithinPortraitAndUltrawideCanvas()
        {
            var root = new GameObject("S00 epilogue canvas",
                typeof(RectTransform), typeof(Canvas));
            try
            {
                var canvas = root.GetComponent<RectTransform>();
                var creator = typeof(WhitewaterPrelude).GetMethod(
                    "CreateResponsiveEpilogueCard",
                    System.Reflection.BindingFlags.Static |
                    System.Reflection.BindingFlags.NonPublic);
                Assert.That(creator, Is.Not.Null);
                var card = (Text)creator.Invoke(null,
                    new object[] { canvas, "TWELVE YEARS LATER" });
                Assert.That(card.gameObject.name, Is.EqualTo("S00 twelve years later"));
                Assert.That(card.text, Is.EqualTo("TWELVE YEARS LATER"));
                Assert.That(card.horizontalOverflow, Is.EqualTo(HorizontalWrapMode.Wrap));
                Assert.That(card.resizeTextForBestFit, Is.True);
                Assert.That(card.resizeTextMinSize, Is.LessThanOrEqualTo(12));
                var rect = card.rectTransform;
                Assert.That(rect.anchorMin, Is.EqualTo(new Vector2(0f, 0.5f)));
                Assert.That(rect.anchorMax, Is.EqualTo(new Vector2(1f, 0.5f)));
                foreach (Vector2 viewport in new[]
                {
                    new Vector2(320f, 720f), new Vector2(1200f, 540f)
                })
                {
                    canvas.sizeDelta = viewport;
                    Canvas.ForceUpdateCanvases();
                    Assert.That(rect.rect.width,
                        Is.EqualTo(viewport.x - 40f).Within(0.01f));
                    Assert.That(rect.rect.height, Is.EqualTo(95f).Within(0.01f));
                    Assert.That(rect.anchoredPosition.x, Is.EqualTo(0f));
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void S00TwoQuestionWrenchChoicesStayCenteredAtExtremeAspects()
        {
            var layout = typeof(WhitewaterPrelude).GetMethod("TwoChoiceLayoutSlots",
                System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic);
            Assert.That(layout, Is.Not.Null);
            foreach (float aspect in new[] { 9f / 16f, 0.95f, 16f / 9f, 32f / 9f, 5f })
            {
                var slots = (Vector2[])layout.Invoke(null, new object[] { aspect });
                Assert.That(slots.Length, Is.EqualTo(2));
                float halfWidth = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect).x;
                float halfHeight = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect).y;
                foreach (Vector2 position in slots)
                {
                    Assert.That(Mathf.Abs(position.x) + 116f,
                        Is.LessThanOrEqualTo(halfWidth - 6f),
                        "Both authored questions must remain fully clickable.");
                    Assert.That(Mathf.Abs(position.y) + 25f,
                        Is.LessThanOrEqualTo(halfHeight - 5f),
                        "Both authored questions must remain inside the viewport.");
                }

                if (aspect <= 0.95f)
                {
                    Assert.That(slots[0].x, Is.EqualTo(0f));
                    Assert.That(slots[1].x, Is.EqualTo(0f));
                    Assert.That(slots[0].y, Is.GreaterThan(slots[1].y),
                        "Portrait must stack the two questions in authored order.");
                }
                else if (aspect < 2.55f)
                {
                    // Landscape: the right-hand choice column of every
                    // on-location scene, first question on top.
                    Assert.That(slots[0].x, Is.EqualTo(slots[1].x));
                    Assert.That(slots[0].x, Is.GreaterThan(0f));
                    Assert.That(slots[0].y, Is.GreaterThan(slots[1].y));
                }
                else
                {
                    Assert.That(slots[0].x, Is.LessThan(0f));
                    Assert.That(slots[1].x, Is.GreaterThan(0f));
                    Assert.That(slots[0].y, Is.EqualTo(slots[1].y));
                }
            }
        }

        [Test]
        public void S00WalkerPresentationSnapsToWholePixelsWithoutSnappingMovementMotor()
        {
            // The underlying movement/reach motor remains subpixel-precise;
            // only the rendered 16px avatar is snapped to Canvas pixels.
            var method = typeof(WhitewaterPrelude).GetMethod(
                "PixelSnappedWalkerPosition",
                System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            Vector2 motorA = new Vector2(-245.49f, 0.49f);
            Vector2 visualA = (Vector2)method.Invoke(null, new object[] { motorA });
            Assert.That(visualA, Is.EqualTo(new Vector2(-245f, 12f)));
            Assert.That(motorA, Is.EqualTo(new Vector2(-245.49f, 0.49f)),
                "Rendering must never round the movement motor or station reach checks.");

            Vector2 motorB = new Vector2(-245.51f, 0.51f);
            Vector2 visualB = (Vector2)method.Invoke(null, new object[] { motorB });
            Assert.That(visualB, Is.EqualTo(new Vector2(-246f, 13f)));
            Assert.That(visualA.x, Is.EqualTo(Mathf.Round(visualA.x)));
            Assert.That(visualB.y, Is.EqualTo(Mathf.Round(visualB.y)));
        }


        [Test]
        public void S00EvacueePickupCueFollowsRealReachAndLocaleWithoutRescuing()
        {
            var root = new GameObject("S00 live civilian pickup cue");
            var civilianObject = new GameObject("S00 civilian", typeof(RectTransform));
            var promptObject = new GameObject("S00 instructions", typeof(RectTransform),
                typeof(Text));
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                civilianObject.transform.SetParent(root.transform, false);
                promptObject.transform.SetParent(root.transform, false);
                var stage = root.AddComponent<WhitewaterPrelude>();
                var civilian = civilianObject.GetComponent<RectTransform>();
                civilian.anchoredPosition = new Vector2(-72f, 12f);
                var prompt = promptObject.GetComponent<Text>();
                var flags = System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic;
                var owner = typeof(WhitewaterPrelude);
                var phase = owner.GetField("phase", flags);
                var walker = owner.GetField("walker", flags);
                var evacuee = owner.GetField("evacuee", flags);
                var instructions = owner.GetField("instructions", flags);
                var refresh = owner.GetMethod("RefreshEvacueePickupReachCue", flags);
                Assert.That(phase, Is.Not.Null);
                Assert.That(walker, Is.Not.Null);
                Assert.That(evacuee, Is.Not.Null);
                Assert.That(instructions, Is.Not.Null);
                Assert.That(refresh, Is.Not.Null);
                phase.SetValue(stage, 9);
                evacuee.SetValue(stage, civilian);
                instructions.SetValue(stage, prompt);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);

                walker.SetValue(stage, new Vector2(40f, 0f));
                refresh.Invoke(stage, null);
                Assert.That(stage.CanHelpEvacuee, Is.False);
                Assert.That(prompt.text, Does.Contain("Walk beside the amber evacuee"));

                // Both states are unreachable; switching lanes still needs
                // a different hint, even though the readiness bool is false.
                walker.SetValue(stage, new Vector2(40f, -32f));
                refresh.Invoke(stage, null);
                Assert.That(stage.CanHelpEvacuee, Is.False);
                Assert.That(prompt.text, Does.Contain("Return to the bridge lane"));
                walker.SetValue(stage, new Vector2(40f, 0f));
                refresh.Invoke(stage, null);
                Assert.That(stage.CanHelpEvacuee, Is.False);
                Assert.That(prompt.text, Does.Contain("Walk beside the amber evacuee"));
                Assert.That(stage.Phase, Is.EqualTo(9));

                walker.SetValue(stage, new Vector2(-45f, 0f));
                refresh.Invoke(stage, null);
                Assert.That(stage.CanHelpEvacuee, Is.True);
                Assert.That(prompt.text, Does.Contain("Beside the amber evacuee"));
                Assert.That(stage.Phase, Is.EqualTo(9),
                    "A readiness cue must not start the escort or earn any rescue.");
                prompt.text = "unchanged cached cue";
                refresh.Invoke(stage, null);
                Assert.That(prompt.text, Is.EqualTo("unchanged cached cue"),
                    "An unchanged physical/locale state must not rewrite UI each frame.");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                refresh.Invoke(stage, null);
                Assert.That(prompt.text, Does.Contain("已到金色伤者身旁"));
                walker.SetValue(stage, new Vector2(-45f, -32f));
                refresh.Invoke(stage, null);
                Assert.That(stage.CanHelpEvacuee, Is.False);
                Assert.That(prompt.text, Does.Contain("桥面通道"));
                Assert.That(stage.Phase, Is.EqualTo(9));

                // Language also changes the unreachable warning, not just
                // the nearby action. Never leak a phase-9 prompt into escort.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                refresh.Invoke(stage, null);
                Assert.That(prompt.text, Does.Contain("Return to the bridge lane"));
                phase.SetValue(stage, 10);
                prompt.text = "Escort underway — do not replace this prompt";
                refresh.Invoke(stage, null);
                Assert.That(prompt.text, Is.EqualTo("Escort underway — do not replace this prompt"));
                Assert.That(stage.CanHelpEvacuee, Is.False);
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void S00StationBindingLabelsCacheUntilEffectiveControlsChange()
        {
            var root = new GameObject("S00 binding prompt cache test");
            try
            {
                var stage = root.AddComponent<WhitewaterPrelude>();
                var owner = typeof(WhitewaterPrelude);
                var flags = System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic;
                var signature = owner.GetMethod("StationPromptBindingSignature", flags);
                var notify = owner.GetMethod("OnStationActionChanged", flags);
                var cache = owner.GetField("cachedStationBindings", flags);
                Assert.That(signature, Is.Not.Null);
                Assert.That(notify, Is.Not.Null);
                Assert.That(cache, Is.Not.Null);

                string first = (string)signature.Invoke(stage, null);
                Assert.That(cache.GetValue(stage), Is.EqualTo(first));
                // A normal gameplay action must not re-query all five labels.
                cache.SetValue(stage, "cached S00 bindings");
                notify.Invoke(stage, new object[] { null, InputActionChange.ActionStarted });
                Assert.That(signature.Invoke(stage, null), Is.EqualTo("cached S00 bindings"));
                // An effective rebind must invalidate the cache and restore
                // the actual Input System labels before the next cue frame.
                notify.Invoke(stage, new object[] { null,
                    InputActionChange.BoundControlsChanged });
                Assert.That(signature.Invoke(stage, null), Is.EqualTo(first));
                Assert.That(cache.GetValue(stage), Is.EqualTo(first));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void S00OrkRetryConsumesOnlyOneRealRetryOffer()
        {
            // Duplicate Submit and stale UI callbacks must not start two
            // StartEncounter coroutines or reset the new ORK battle twice.
            var root = new GameObject("S00 ORK retry one-shot guard");
            try
            {
                var defense = root.AddComponent<WhitewaterDefenseEncounter>();
                var flags = System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic;
                var type = typeof(WhitewaterDefenseEncounter);
                var active = type.GetField("active", flags);
                var armed = type.GetField("retryArmed", flags);
                var claim = type.GetMethod("TryClaimRetry", flags);
                Assert.That(active, Is.Not.Null);
                Assert.That(armed, Is.Not.Null);
                Assert.That(claim, Is.Not.Null);

                active.SetValue(defense, true);
                armed.SetValue(defense, true);
                Assert.That(claim.Invoke(defense, new object[] { false }),
                    Is.EqualTo(false), "ORK must be ready before retry consumes the offer.");
                Assert.That((bool)armed.GetValue(defense), Is.True);
                Assert.That(claim.Invoke(defense, new object[] { true }),
                    Is.EqualTo(true), "The first real retry is accepted.");
                Assert.That(claim.Invoke(defense, new object[] { true }),
                    Is.EqualTo(false), "Double Submit cannot start a second ORK battle.");
                Assert.That((bool)armed.GetValue(defense), Is.False);

                armed.SetValue(defense, true);
                active.SetValue(defense, false);
                Assert.That(claim.Invoke(defense, new object[] { true }),
                    Is.EqualTo(false), "An abandoned encounter cannot restart.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void UnwonOrkEncounterCannotAdvanceS00ViaStaleContinueCallback()
        {
            // The Continue button is displayed only after ORK victory, but a
            // stale or direct callback must still be denied by the owner.
            var root = new GameObject("unwon S00 ORK defence");
            try
            {
                var party = root.AddComponent<OrkPartyBridge>();
                var defence = root.AddComponent<WhitewaterDefenseEncounter>();
                var flags = System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic;
                var type = typeof(WhitewaterDefenseEncounter);
                var partyField = type.GetField("party", flags);
                var activeField = type.GetField("active", flags);
                var callbackField = type.GetField("onCompleted", flags);
                var continueMethod = type.GetMethod("Continue", flags);
                var retreatMethod = type.GetMethod("Retreat", flags);
                Assert.That(partyField, Is.Not.Null);
                Assert.That(activeField, Is.Not.Null);
                Assert.That(callbackField, Is.Not.Null);
                Assert.That(continueMethod, Is.Not.Null);
                Assert.That(retreatMethod, Is.Not.Null);
                partyField.SetValue(defence, party);
                activeField.SetValue(defence, true);
                int result = -1;
                callbackField.SetValue(defence,
                    new System.Action<bool>(won => result = won ? 1 : 0));

                Assert.That(party.EncounterWon, Is.False);
                continueMethod.Invoke(defence, null);
                Assert.That(result, Is.EqualTo(-1),
                    "Without an actual ORK win, Continue cannot grant the third bell.");
                Assert.That(defence.IsActive, Is.True,
                    "Rejecting a stale Continue must not silently end the encounter.");

                retreatMethod.Invoke(defence, null);
                Assert.That(result, Is.Zero,
                    "The existing voluntary retreat must remain available.");
                Assert.That(defence.IsActive, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WhitewaterPreludeManifestProvidesImportedVisualStates()
        {
            var art = RpgPixelArtManifest.LoadDefault();
            Assert.That(art, Is.Not.Null);
            Sprite[] poses =
            {
                art.FerryGuideIdle, art.FerryGuideWalk1, art.FerryGuideWalk2,
                art.ShenLiBridgeIdle, art.ShenLiBridgeWrench, art.ShenLiTurnClamp,
                art.ShenLiBraceCable, art.HanQiaoInWater, art.HanQiaoBeingHauled,
                art.HanQiaoOnShore, art.WhitewaterRescuerReady, art.WhitewaterRescuerHauling,
                art.WhitewaterRetreatCook, art.WhitewaterYoungShieldBearer
            };
            Assert.That(poses.Distinct().Count(), Is.EqualTo(poses.Length));
            foreach (Sprite pose in poses)
            {
                Assert.That(pose, Is.Not.Null);
                string path = AssetDatabase.GetAssetPath(pose);
                Assert.That(path, Does.StartWith("Assets/Game/Art/"));
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                Assert.That(importer, Is.Not.Null);
                Assert.That(importer.alphaIsTransparency, Is.True);
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(pose.rect.size, Is.EqualTo(new Vector2(16f, 24f)));
            }
        }

        [Test]
        public void EvacueePickupRequiresOverlappingPixelFootprints()
        {
            // A clamp tool can reach 44px, but two 32px-wide actors cannot
            // start a physical escort while there is still a visible gap.
            var root = new GameObject("S00 evacuee contact check");
            var civilianObject = new GameObject("S00 wounded civilian", typeof(RectTransform));
            try
            {
                civilianObject.transform.SetParent(root.transform, false);
                var prelude = root.AddComponent<WhitewaterPrelude>();
                var civilian = civilianObject.GetComponent<RectTransform>();
                civilian.anchoredPosition = new Vector2(-72f, 12f);
                var flags = System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic;
                var type = typeof(WhitewaterPrelude);
                var phaseField = type.GetField("phase", flags);
                var walkerField = type.GetField("walker", flags);
                var evacueeField = type.GetField("evacuee", flags);
                Assert.That(phaseField, Is.Not.Null);
                Assert.That(walkerField, Is.Not.Null);
                Assert.That(evacueeField, Is.Not.Null);
                evacueeField.SetValue(prelude, civilian);
                phaseField.SetValue(prelude, 9);

                walkerField.SetValue(prelude, new Vector2(-72f + 44f, 0f));
                Assert.That(prelude.CanHelpEvacuee, Is.False,
                    "The wider cable-repair radius cannot pick up a distant civilian.");
                walkerField.SetValue(prelude, new Vector2(-72f + 32f, 0f));
                Assert.That(prelude.CanHelpEvacuee, Is.False,
                    "Two 32px bodies that only touch at their edges are not overlapping.");
                walkerField.SetValue(prelude, new Vector2(-72f + 31f, 0f));
                Assert.That(prelude.CanHelpEvacuee, Is.True,
                    "One pixel of body overlap on the bridge lane allows the escort.");
                walkerField.SetValue(prelude, new Vector2(-72f + 31f, -28f));
                Assert.That(prelude.CanHelpEvacuee, Is.False,
                    "X contact and a valid lane position cannot rescue across a visible vertical gap.");
                walkerField.SetValue(prelude, new Vector2(-72f + 31f, -16f));
                Assert.That(prelude.CanHelpEvacuee, Is.True,
                    "The actual actor footprints overlap vertically at the 28px edge.");
                walkerField.SetValue(prelude, new Vector2(-72f + 31f, 29f));
                Assert.That(prelude.CanHelpEvacuee, Is.False,
                    "Horizontal contact from below the walkable lane is insufficient.");
                phaseField.SetValue(prelude, 8);
                walkerField.SetValue(prelude, new Vector2(-72f, 0f));
                Assert.That(prelude.CanHelpEvacuee, Is.False,
                    "Boarding Han Qiao cannot prematurely start the next rescue.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [UnityTest]
        public IEnumerator ThirdBellRequiresAnEarnedDefenseCompletionAndEndsAtTwelveYearsLater()
        {
            // Isolate the visual callback while the separate S00 full-path
            // test proves the real ORK battle starts and accepts actions.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);

            var input = new InputTestFixture();
            input.Setup();
            WhitewaterPrelude stage = null;
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                InputSystem.AddDevice<Keyboard>();
                InputSystem.AddDevice<Gamepad>();
                stage = new GameObject("S00 third bell regression")
                    .AddComponent<WhitewaterPrelude>();
                stage.Begin(() => RpgInputAdapter.SetEntryContext());
                yield return null;

                var flags = System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic;
                var type = typeof(WhitewaterPrelude);
                var completion = type.GetMethod("OnWhitewaterDefenseCompleted", flags);
                var phaseField = type.GetField("phase", flags);
                var defenseStarted = type.GetField("defenseStarted", flags);
                var beginDefense = type.GetMethod("BeginWhitewaterDefense", flags);
                Assert.That(beginDefense, Is.Not.Null);
                Assert.That(completion, Is.Not.Null);
                Assert.That(phaseField, Is.Not.Null);
                Assert.That(defenseStarted, Is.Not.Null);
                var bell = stage.GetComponentInChildren<AudioSource>(true);
                Assert.That(bell, Is.Not.Null);

                completion.Invoke(stage, new object[] { true });
                Assert.That(stage.Phase, Is.Zero,
                    "A callback cannot skip roll call, rescue, and the ORK encounter.");
                Assert.That(stage.ThirdBellStarted, Is.False);
                phaseField.SetValue(stage, 16);
                beginDefense.Invoke(stage, null);
                Assert.That(stage.CurrentInstructions, Does.Not.Contain("ORK"),
                    "Missing battle setup must not expose engine internals in playable copy.");
                Assert.That(stage.CurrentInstructions, Does.Contain("Return to the entrance"));
                completion.Invoke(stage, new object[] { true });
                Assert.That(stage.ThirdBellStarted, Is.False,
                    "Holding Shen Li's cable without the live ORK encounter cannot ring the third bell.");
                Assert.That(bell.clip, Is.Null);

                defenseStarted.SetValue(stage, true);
                completion.Invoke(stage, new object[] { true });
                Assert.That(stage.Phase, Is.EqualTo(17));
                Assert.That(stage.ThirdBellStarted, Is.True);
                Assert.That(stage.CurrentInstructions, Does.Not.Contain("ORK"),
                    "Engine-specific acceptance language is not playable P0 dialogue.");
                Assert.That(bell.clip, Is.Not.Null);
                Assert.That(bell.clip.name, Does.Contain("third warning bell"));
                Assert.That(bell.outputAudioMixerGroup, Is.Not.Null,
                    "The scripted third bell must use the existing saved M6 SFX bus.");
                Assert.That(bell.outputAudioMixerGroup.name, Is.EqualTo("SFX"));
                Assert.That(bell.clip.length, Is.InRange(1.25f, 1.35f));

                var walkway = stage.transform.Find(
                    "S00 Whitewater playable canvas/S00 bridge walkway") as RectTransform;
                Assert.That(walkway, Is.Not.Null);
                float deadline = Time.realtimeSinceStartup + 8f;
                while (stage.Phase != 18 && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(stage.Phase, Is.EqualTo(18),
                    "Only the earned win should reach the final blackout and historical title.");
                Assert.That(walkway.sizeDelta.x, Is.LessThan(400f),
                    "The far span must visibly fall, not merely change a caption.");
                Assert.That(walkway.anchoredPosition.y, Is.EqualTo(12f),
                    "The connected near span must stay beside the clamp as only the far span sinks.");
                var farSpan = stage.transform.Find(
                    "S00 Whitewater playable canvas/S00 sinking far span") as RectTransform;
                Assert.That(farSpan, Is.Not.Null);
                Assert.That(farSpan.anchoredPosition.y, Is.LessThan(-20f));
                Assert.That(farSpan.gameObject.activeSelf, Is.False);
                var art = RpgPixelArtManifest.LoadDefault();
                AssertAuthoredSprite(farSpan.GetComponent<Image>(), art.SinkingFarBridge, 16, 16);
                var torches = stage.GetComponentsInChildren<Image>(true)
                    .Where(image => image.gameObject.name ==
                        "S00 encircling torch light").ToArray();
                Assert.That(torches.Length, Is.EqualTo(4),
                    "The historical encirclement must show four existing lights.");
                var torchSprite = torches[0].sprite;
                AssertAuthoredSprite(torches[0], art.HarborTiles[(int)HarborTileKind.Brazier], 16, 16);
                foreach (var torch in torches)
                {
                    Assert.That(torch.sprite, Is.SameAs(torchSprite),
                        "The four lights must share the authored harbor brazier sprite.");
                    Assert.That(torch.raycastTarget, Is.False,
                        "Scenery cannot steal the final Exit button's input.");
                    Assert.That(torch.rectTransform.sizeDelta,
                        Is.EqualTo(new Vector2(32f, 32f)),
                        "The S00 canvas must show each torch at exact 2x pixel scale.");
                }
                var blackout = stage.transform.Find(
                    "S00 Whitewater playable canvas/S00 blackout after bridge collapse");
                Assert.That(blackout, Is.Not.Null);
                Assert.That(blackout.GetComponent<Image>().color.a,
                    Is.GreaterThan(0.99f));
                var card = stage.transform.Find(
                    "S00 Whitewater playable canvas/S00 twelve years later");
                Assert.That(card, Is.Not.Null);
                Assert.That(card.GetComponent<Text>().text,
                    Is.EqualTo("TWELVE YEARS LATER"));
                var exit = FindButton(stage, "S00 return to Bootstrap");
                Assert.That(exit.gameObject.activeInHierarchy, Is.True,
                    "The final title cannot trap players in an unimplemented M00.");
                Assert.That(exit.GetComponentInChildren<Text>(true).text,
                    Is.EqualTo(RpgUiLocalization.Get("s00.button.epilogue_continue")),
                    "After the third bell the button goes on; it must not read Back to entry.");
                Assert.That(exit.navigation.mode, Is.EqualTo(Navigation.Mode.None),
                    "The walking stick must never move focus onto Back to entry.");

                completion.Invoke(stage, new object[] { true });
                yield return null;
                Assert.That(stage.Phase, Is.EqualTo(18),
                    "An old duplicate victory callback must not restart the third bell.");
                var sharedTorchTexture = torchSprite.texture;
                stage.Close();
                yield return null;
                Assert.That(stage == null, Is.True,
                    "Closing the finished S00 must destroy its scene-owned presentation.");
                Assert.That(sharedTorchTexture != null, Is.True,
                    "Closing the S00 must preserve the shared imported harbor texture.");
                Assert.That(AssetDatabase.GetAssetPath(torchSprite),
                    Is.EqualTo("Assets/Game/Art/Harbor/whitewater_harbor_tileset.png"));
                stage = null;
            }
            finally
            {
                if (stage != null)
                    stage.Close();
                RpgUiLocalization.SetLanguage(originalLanguage);
                RpgInputAdapter.SetUiContext();
                input.TearDown();
            }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator CompletedS00ReplayCanSkipToM00OnlyAfterTheEarnedThirdBell()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);

            var input = new InputTestFixture();
            input.Setup();
            RpgTitleEntrance entry = null;
            WhitewaterPrelude stage = null;
            string originalLanguage = RpgUiLocalization.Language;
            int originalThirdBell = 0;
            bool savedThirdBell = false;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                InputSystem.AddDevice<Keyboard>();
                InputSystem.AddDevice<Gamepad>();
                EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/Game/Scenes/Bootstrap.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                float deadline = Time.realtimeSinceStartup + 10f;
                while (Time.realtimeSinceStartup < deadline &&
                    (entry == null || !Maki.Initialized || Maki.Game?.Variables == null))
                {
                    yield return null;
                    entry = UnityEngine.Object.FindAnyObjectByType<RpgTitleEntrance>();
                }
                Assert.That(entry, Is.Not.Null);
                Assert.That(Maki.Initialized && Maki.Game?.Variables != null, Is.True,
                    "The replay gate must read the real Makinom progress owner.");
                originalThirdBell = Maki.Game.Variables.GetInt(WhitewaterPrelude.ThirdBellKey);
                savedThirdBell = true;

                Maki.Game.Variables.Set(WhitewaterPrelude.ThirdBellKey, 0);
                entry.OpenPrelude();
                yield return null;
                stage = entry.GetComponentInChildren<WhitewaterPrelude>(true);
                Assert.That(stage, Is.Not.Null);
                Button skip = FindButton(stage, "S00 skip completed prologue");
                Assert.That(skip.gameObject.activeInHierarchy, Is.False,
                    "A first playthrough cannot bypass the earned S00 sequence.");
                stage.Close();
                stage = null;
                yield return null;

                Maki.Game.Variables.Set(WhitewaterPrelude.ThirdBellKey, 1);
                entry.OpenPrelude();
                yield return null;
                stage = entry.GetComponentInChildren<WhitewaterPrelude>(true);
                Assert.That(stage, Is.Not.Null);
                skip = FindButton(stage, "S00 skip completed prologue");
                Assert.That(skip.gameObject.activeInHierarchy, Is.True,
                    "Only a saved third-bell completion may expose the replay skip.");
                Text label = skip.GetComponentInChildren<Text>(true);
                Assert.That(label.text, Is.EqualTo("Skip to Memorial Day"));
                CaptureReplayCornerControls(stage, "en");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                // The pager synchronizes its rendered page in LateUpdate and
                // the roll-call choices localize in the stage Update.
                yield return null;
                Assert.That(label.text, Is.EqualTo("跳到临潮纪念日"),
                    "The skip control must follow the live saved language.");
                // Same live stage: changing language must not reopen the
                // prologue or spend any story choice to update the copy.
                Assert.That(entry.GetComponentInChildren<WhitewaterPrelude>(true), Is.SameAs(stage));
                Assert.That(stage.Phase, Is.Zero);
                Assert.That(stage.CurrentNarration,
                    Is.EqualTo(RpgUiLocalization.Get("s00.rollcall.narration", RpgUiLocalization.Chinese)));
                Assert.That(stage.GetComponentsInChildren<Text>(true).Any(
                    text => text.text == RpgUiLocalization.Get("s00.title", RpgUiLocalization.Chinese)), Is.True);
                Assert.That(stage.GetComponentsInChildren<Text>(true).Any(
                    text => text.text == RpgUiLocalization.Get("s00.rollcall.prompt", RpgUiLocalization.Chinese)), Is.True);
                Assert.That(skip.gameObject.activeInHierarchy, Is.True);
                Assert.That(stage.Pager.PageIndex, Is.Zero);
                Assert.That(stage.Pager.CurrentPage, Does.StartWith("夜。"));
                Assert.That(stage.Pager.CurrentSpeaker, Is.Null);
                Assert.That(stage.Pager.Nameplate.text,
                    Is.EqualTo(RpgUiLocalization.Get("s00.speaker_plate", RpgUiLocalization.Chinese)),
                    "The live narration nameplate must not stay in English.");
                CaptureReplayCornerControls(stage, "zh");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                yield return null;
                Assert.That(stage.CurrentNarration,
                    Is.EqualTo(RpgUiLocalization.Get("s00.rollcall.narration", RpgUiLocalization.English)));
                stage.Pager.RevealPage();
                Assert.That(stage.Pager.PageIndex, Is.Zero);
                Assert.That(stage.Pager.PageText.text, Does.StartWith("Night."));
                Assert.That(stage.Pager.CurrentSpeaker, Is.Null);
                Assert.That(stage.Pager.Nameplate.text,
                    Is.EqualTo(RpgUiLocalization.Get("s00.speaker_plate", RpgUiLocalization.English)),
                    "Returning to English must update the same live nameplate.");
                Assert.That(label.text, Is.EqualTo("Skip to Memorial Day"));
                Assert.That(stage.Phase, Is.Zero,
                    "The replay skip is available before the player starts the roll call.");

                CapturePhoneRollCallAnswers(stage, "en");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                yield return null;
                Assert.That(stage.Pager.IsReading, Is.False);
                CapturePhoneRollCallAnswers(stage, "zh");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                yield return null;
                Assert.That(stage.Pager.IsReading, Is.False);
                Assert.That(stage.Phase, Is.Zero);

                skip.onClick.Invoke();
                Assert.That(stage.ThirdBellStarted, Is.True);
                Assert.That(entry.MemorialSquareOpen, Is.True,
                    "The skip must use the normal entry-owned transition into M00.");
                Assert.That(Maki.Game.Variables.GetInt(WhitewaterPrelude.ThirdBellKey),
                    Is.EqualTo(1), "Skipping must preserve, not re-award, the earned third bell.");
                yield return null;
                Assert.That(entry.MemorialSquareOpen, Is.True);
                Assert.That(UnityEngine.Object.FindAnyObjectByType<M00MemorialSquare>(), Is.Not.Null);
            }
            finally
            {
                if (stage != null)
                    stage.Close();
                if (savedThirdBell && Maki.Initialized && Maki.Game?.Variables != null)
                    Maki.Game.Variables.Set(WhitewaterPrelude.ThirdBellKey, originalThirdBell);
                RpgUiLocalization.SetLanguage(originalLanguage);
                RpgInputAdapter.SetUiContext();
                input.TearDown();
            }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator OpenS00ChoicesFollowLocaleWithoutAdvancingOrChangingSelection()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);

            var input = new InputTestFixture();
            input.Setup();
            WhitewaterPrelude stage = null;
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                InputSystem.AddDevice<Keyboard>();
                InputSystem.AddDevice<Gamepad>();
                stage = new GameObject("S00 choice translation regression")
                    .AddComponent<WhitewaterPrelude>();
                stage.Begin(() => RpgInputAdapter.SetEntryContext());
                yield return null;

                Button first = FindButton(stage, "S00 choice 0");
                Button second = FindButton(stage, "S00 choice 1");
                Button delayed = FindButton(stage, "S00 choice 2");
                Assert.That(first.GetComponentInChildren<Text>(true).text, Is.EqualTo("Here."));
                Assert.That(second.GetComponentInChildren<Text>(true).text,
                    Is.EqualTo("Here. Has she fixed that nut?"));
                Assert.That(delayed.GetComponentInChildren<Text>(true).text,
                    Is.EqualTo("(Stay quiet) ...Here."));
                Assert.That(stage.Phase, Is.Zero);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                yield return null;
                Assert.That(first.GetComponentInChildren<Text>(true).text, Is.EqualTo("在。"));
                Assert.That(second.GetComponentInChildren<Text>(true).text,
                    Is.EqualTo("在。——她那个螺母，修好了吗？"));
                Assert.That(delayed.GetComponentInChildren<Text>(true).text,
                    Is.EqualTo("（先沉默）……在。"));
                Assert.That(stage.Phase, Is.Zero,
                    "Changing language cannot answer the roll call for the player.");

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                yield return null;
                Assert.That(first.GetComponentInChildren<Text>(true).text, Is.EqualTo("Here."));
                Assert.That(stage.Phase, Is.Zero);
                second.onClick.Invoke();
                Assert.That(stage.Phase, Is.EqualTo(1),
                    "The original choice remains operable after both locale changes.");
                Assert.That(stage.CurrentNarration, Does.Contain("Two alive."),
                    "The v1.2 question about Shen Li's nut must earn its specific reply.");
            }
            finally
            {
                if (stage != null)
                    stage.Close();
                RpgUiLocalization.SetLanguage(originalLanguage);
                RpgInputAdapter.SetUiContext();
                input.TearDown();
            }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator BackDuringCableRepairPausesWithoutDroppingTheWalk()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);

            var input = new InputTestFixture();
            input.Setup();
            WhitewaterPrelude stage = null;
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                var keyboard = InputSystem.AddDevice<Keyboard>();
                var pad = InputSystem.AddDevice<Gamepad>();
                int exits = 0;
                stage = new GameObject("S00 repair pause regression").AddComponent<WhitewaterPrelude>();
                stage.Begin(() => exits++);
                yield return null;
                FindButton(stage, "S00 choice 0").onClick.Invoke();
                Assert.That(stage.Phase, Is.EqualTo(1));
                string wrenchPrompt = stage.CurrentInstructions;
                Assert.That(wrenchPrompt, Is.EqualTo(RpgUiLocalization.Get("s00.wrench.prompt",
                    RpgUiLocalization.English)));
                Vector2 beforeLocaleChange = stage.WalkerPosition;
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(stage.CurrentInstructions, Is.EqualTo(RpgUiLocalization.Get("s00.wrench.prompt",
                    RpgUiLocalization.Chinese)).And.Not.EqualTo(wrenchPrompt));
                Assert.That(stage.Phase, Is.EqualTo(1));
                Assert.That(stage.WalkerPosition, Is.EqualTo(beforeLocaleChange));
                Assert.That(exits, Is.Zero);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(stage.CurrentInstructions, Is.EqualTo(wrenchPrompt));
                FindButton(stage, "S00 choice 0").onClick.Invoke();
                Assert.That(stage.Phase, Is.EqualTo(1));
                Assert.That(stage.CurrentInstructions, Does.Contain("pause"));

                Vector2 initial = stage.WalkerPosition;
                input.Press(keyboard.dKey);
                float deadline = Time.realtimeSinceStartup + 2f;
                while (stage.WalkerPosition.x <= initial.x + 5f && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(stage.WalkerPosition.x, Is.GreaterThan(initial.x + 5f));
                input.Press(keyboard.escapeKey);
                yield return null;
                input.Release(keyboard.escapeKey);
                Vector2 pausedAt = stage.WalkerPosition;
                yield return null;
                Assert.That(stage.WalkerPosition, Is.EqualTo(pausedAt), "Held movement must not leak through the pause.");
                input.Release(keyboard.dKey);
                Assert.That(exits, Is.Zero);
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                var resume = FindButton(stage, "Story pause continue");
                Assert.That(resume.gameObject.activeInHierarchy, Is.True);
                Canvas pauseCanvas = resume.GetComponentInParent<Canvas>();
                var scrim = pauseCanvas.transform.Find("Pause scrim").GetComponent<Image>();
                Assert.That(scrim.raycastTarget, Is.True);
                Assert.That(scrim.rectTransform.anchorMin, Is.EqualTo(Vector2.zero));
                Assert.That(scrim.rectTransform.anchorMax, Is.EqualTo(Vector2.one));
                Assert.That(scrim.rectTransform.offsetMin, Is.EqualTo(Vector2.zero));
                Assert.That(scrim.rectTransform.offsetMax, Is.EqualTo(Vector2.zero));
                Assert.That(scrim.transform.GetSiblingIndex(),
                    Is.LessThan(pauseCanvas.transform.Find("Story pause canvas panel").GetSiblingIndex()));
                RpgFrameCapture.CaptureStoryCanvas(pauseCanvas, "s00-cable-repair-paused");
                RpgFrameCapture.CaptureWorldWithCanvas(stage.CrossingWorld, pauseCanvas,
                    "s00-cable-repair-paused-21x9", 1260, 540);
                resume.onClick.Invoke();
                yield return null;
                Assert.That(stage.WalkerPosition, Is.EqualTo(pausedAt));
                Assert.That(stage.Phase, Is.EqualTo(1));
                Assert.That(RpgInputAdapter.IsUiContextActive, Is.False);

                input.Press(pad.buttonEast);
                yield return null;
                input.Release(pad.buttonEast);
                yield return null;
                var leave = FindButton(stage, "Story pause return");
                leave.onClick.Invoke();
                Assert.That(exits, Is.Zero, "One press on Return is only a confirmation prompt.");
                yield return null;
                leave.onClick.Invoke();
                Assert.That(exits, Is.EqualTo(1));
                yield return null;
                Assert.That(stage == null, Is.True);
            }
            finally
            {
                if (stage != null)
                    stage.Close();
                RpgUiLocalization.SetLanguage(originalLanguage);
                RpgInputAdapter.SetUiContext();
                input.TearDown();
            }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator V12RollCallAndTaxCollectorDialogueKeepTheirFullAuthoredCopy()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);

            var input = new InputTestFixture();
            input.Setup();
            WhitewaterPrelude stage = null;
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                InputSystem.AddDevice<Keyboard>();
                InputSystem.AddDevice<Gamepad>();
                foreach (string language in new[]
                {
                    RpgUiLocalization.Chinese,
                    RpgUiLocalization.English
                })
                {
                    bool chinese = language == RpgUiLocalization.Chinese;
                    RpgUiLocalization.SetLanguage(language);
                    stage = new GameObject("v1.2 P0 rollcall and Tax Collector dialogue")
                        .AddComponent<WhitewaterPrelude>();
                    stage.Begin(() => RpgInputAdapter.SetEntryContext());
                    yield return null;
                    Assert.That(stage.Phase, Is.Zero);
                    ClickChoice(stage, 2);
                    Assert.That(stage.Phase, Is.EqualTo(1),
                        "The delayed answer records the roll call before the wrench questions.");
                    Assert.That(RpgInputAdapter.IsUiContextActive, Is.True,
                        "The player must answer the authored wrench questions before walking.");

                    if (chinese)
                    {
                        Assert.That(stage.CurrentNarration, Does.Contain("抬头又念了一遍你的名字"));
                        Assert.That(stage.CurrentNarration, Does.Contain("别走神，待会儿过桥紧着点。"));
                        Assert.That(stage.CurrentNarration, Does.Contain("草丛里有人提着裤子冲出来"));
                        Assert.That(stage.CurrentNarration, Does.Contain("三遍没人答，你就是死人了，知道吗？"));
                        Assert.That(stage.CurrentNarration, Does.Contain("下回拉肚子也先应一声！"));
                        Assert.That(stage.CurrentNarration, Does.Contain("周围有人笑"));
                        Assert.That(stage.CurrentNarration, Does.Contain("税务官"));
                        Assert.That(FindButton(stage, "S00 choice 0").GetComponentInChildren<Text>(true).text,
                            Is.EqualTo("为什么叫这个？"));
                        Assert.That(FindButton(stage, "S00 choice 1").GetComponentInChildren<Text>(true).text,
                            Is.EqualTo("你手里那把也有名字吗？"));
                    }
                    else
                    {
                        Assert.That(stage.CurrentNarration, Does.Contain("Keep close when we cross the bridge."));
                        Assert.That(stage.CurrentNarration, Does.Contain("pulling up his trousers"));
                        Assert.That(stage.CurrentNarration, Does.Contain("you're marked dead, understand?"));
                        Assert.That(stage.CurrentNarration, Does.Contain("I'll answer first!"));
                        Assert.That(stage.CurrentNarration, Does.Contain("The others laugh."));
                        Assert.That(stage.CurrentNarration, Does.Contain("Tax Collector"));
                        Assert.That(FindButton(stage, "S00 choice 0").GetComponentInChildren<Text>(true).text,
                            Is.EqualTo("Why call it that?"));
                        Assert.That(FindButton(stage, "S00 choice 1").GetComponentInChildren<Text>(true).text,
                            Is.EqualTo("Does your wrench have a name?"));
                    }

                    Assert.That(FindButton(stage, "S00 choice 0").gameObject.activeSelf, Is.True);
                    Assert.That(FindButton(stage, "S00 choice 1").gameObject.activeSelf, Is.True);
                    Assert.That(FindButton(stage, "S00 choice 2").gameObject.activeSelf, Is.False,
                        "The two authored questions must not invent a third response.");
                    ClickChoice(stage, chinese ? 0 : 1);
                    Assert.That(stage.Phase, Is.EqualTo(1));
                    Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True,
                        "Movement begins only after the player has chosen a wrench question.");
                    Assert.That(stage.CurrentNarration, Does.Contain(
                        chinese ? "敲两下才肯听话。试试。" : "Knock twice and it will listen. Try it."));
                    stage.Close();
                    yield return null;
                    stage = null;
                }
            }
            finally
            {
                if (stage != null)
                    stage.Close();
                RpgUiLocalization.SetLanguage(originalLanguage);
                RpgInputAdapter.SetUiContext();
                input.TearDown();
            }
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator PlayerAndSoldierRescuesBothRequireAnEarnedStationInteraction()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);

            var input = new InputTestFixture();
            input.Setup();
            WhitewaterPrelude activePrelude = null;
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Keyboard keys = InputSystem.AddDevice<Keyboard>();
                Gamepad pad = InputSystem.AddDevice<Gamepad>();
                EditorSceneManager.LoadSceneInPlayMode(
                    "Assets/Game/Scenes/Bootstrap.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                float entranceDeadline = Time.realtimeSinceStartup + 5f;
                var entrance = UnityEngine.Object.FindFirstObjectByType<RpgTitleEntrance>();
                while (entrance == null && Time.realtimeSinceStartup < entranceDeadline)
                {
                    yield return null;
                    entrance = UnityEngine.Object.FindFirstObjectByType<RpgTitleEntrance>();
                }
                Assert.That(entrance, Is.Not.Null,
                    "The Bootstrap scene must expose the S00 entry after the input fixture is ready.");
                var defense = entrance.GetComponent<WhitewaterDefenseEncounter>();
                Assert.That(defense, Is.Not.Null,
                    "The Bootstrap entrance must own the S00 ORK defence.");
                Assert.That(RpgInputAdapter.IsEntryContextActive, Is.True,
                    "The Bootstrap entry must initialise the shared input adapter after fixture setup.");
                foreach (int rescueChoice in new[] { 0, 1, 2 })
                {
                    entrance.OpenPrelude();
                    yield return null;
                    activePrelude = entrance.GetComponentInChildren<WhitewaterPrelude>(true);
                    Assert.That(activePrelude, Is.Not.Null,
                        "Opening S00 must create its playable stage.");
                    var root = activePrelude.gameObject;

                    ClickChoice(activePrelude, 0); // Earn the roll-call answer.
                    Assert.That(activePrelude.Phase, Is.EqualTo(1));
                    Assert.That(RpgInputAdapter.IsUiContextActive, Is.True,
                        "The v1.2 wrench questions still require an authored answer.");
                    Assert.That(FindButton(activePrelude, "S00 choice 0")
                        .GetComponentInChildren<Text>(true).text,
                        Is.EqualTo("Why call it that?"));
                    ClickChoice(activePrelude, 0); // Ask Shen Li about Tax Collector.
                    Assert.That(activePrelude.Phase, Is.EqualTo(1));
                    Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True,
                        "Only the answered wrench question returns movement to Gameplay.");
                    input.Press(keys.dKey);
                    float repairDeadline = Time.realtimeSinceStartup + 6f;
                    while (!activePrelude.CanRepair && Time.realtimeSinceStartup < repairDeadline)
                        yield return null;
                    input.Release(keys.dKey);
                    yield return null;
                    Assert.That(activePrelude.CanRepair, Is.True,
                        $"The player must physically reach the clamp before repairing (walker={activePrelude.WalkerPosition}, gameplay={RpgInputAdapter.IsGameplayContextActive}).");
                    input.Press(keys.eKey);
                    yield return null;
                    input.Release(keys.eKey);
                    yield return null;
                    Assert.That(activePrelude.Phase, Is.EqualTo(1),
                        "One knock cannot complete the v1.2 wrench interaction.");
                    input.Press(keys.eKey);
                    yield return null;
                    input.Release(keys.eKey);
                    yield return null;
                    Assert.That(activePrelude.Phase, Is.EqualTo(2),
                        "Two separate earned knocks must open the repair choices.");
                    ClickChoice(activePrelude, 0); // Brace the plate together.
                    Assert.That(activePrelude.Phase, Is.EqualTo(3));

                    Button workshop = FindButton(activePrelude, "S00 continue to workshop");
                    float cartDeadline = Time.realtimeSinceStartup + 4f;
                    while (!workshop.gameObject.activeInHierarchy &&
                           Time.realtimeSinceStartup < cartDeadline)
                        yield return null;
                    Assert.That(workshop.gameObject.activeInHierarchy, Is.True);
                    workshop.onClick.Invoke();
                    Assert.That(activePrelude.Phase, Is.EqualTo(4));
                    ClickChoice(activePrelude, 1); // The v1.2 'maybe later' workshop answer.
                    Assert.That(activePrelude.Phase, Is.EqualTo(5));
                    Assert.That(activePrelude.CurrentNarration, Does.Contain("save you a chair"),
                        "The noncommittal P0 answer cannot become a binding promise.");
                    FindButton(activePrelude, "S00 continue to last boat").onClick.Invoke();
                    Assert.That(activePrelude.Phase, Is.EqualTo(6));

                    var inWater = activePrelude.transform.Find(
                        "S00 Whitewater playable canvas/S00 Han Qiao in water") as RectTransform;
                    Assert.That(inWater, Is.Not.Null);
                    var art = RpgPixelArtManifest.LoadDefault();
                    Assert.That(art, Is.Not.Null);
                    Image passenger = inWater.GetComponent<Image>();
                    AssertAuthoredSprite(passenger, art.HanQiaoInWater, 16, 24);
                    AssertAuthoredSprite(activePrelude.transform.Find(
                        "S00 Whitewater playable canvas/S00 ferry water").GetComponent<Image>(),
                        art.HarborTiles[(int)HarborTileKind.WaterCalm], 16, 16);
                    AssertAuthoredSprite(activePrelude.transform.Find(
                        "S00 Whitewater playable canvas/S00 bridge walkway").GetComponent<Image>(),
                        art.HarborTiles[(int)HarborTileKind.BridgePlank], 16, 16);
                    if (rescueChoice == 0)
                        RpgFrameCapture.CaptureWhitewater(activePrelude, "s00-whitewater-rescue");
                    float riverStartX = inWater.anchoredPosition.x;
                    var station = activePrelude.transform.Find(
                        "S00 Whitewater playable canvas/S00 rescue station") as RectTransform;
                    Assert.That(station, Is.Not.Null);
                    Assert.That(station.gameObject.activeInHierarchy, Is.False);
                    var soldierHelper = activePrelude.transform.Find(
                        "S00 Whitewater playable canvas/S00 soldier rescue helper") as RectTransform;
                    Assert.That(soldierHelper, Is.Not.Null);
                    Assert.That(soldierHelper.gameObject.activeInHierarchy, Is.False,
                        "The soldier should not appear before a rescue plan is chosen.");
                    var soldierGraphic = soldierHelper.GetComponent<Image>();
                    Assert.That(soldierGraphic, Is.Not.Null);
                    Assert.That(soldierGraphic.raycastTarget, Is.False,
                        "The soldier cannot intercept the player's real rescue input.");
                    AssertAuthoredSprite(soldierGraphic, art.WhitewaterRescuerReady, 16, 24);
                    var shenLiLine = activePrelude.transform.Find(
                        "S00 Whitewater playable canvas/S00 Shen Li thrown rescue line") as RectTransform;
                    Assert.That(shenLiLine, Is.Not.Null);
                    Assert.That(shenLiLine.gameObject.activeInHierarchy, Is.False,
                        "Shen Li cannot throw the rope before the choice is made.");
                    var ropeGraphic = shenLiLine.GetComponent<Image>();
                    AssertAuthoredSprite(ropeGraphic, art.WhitewaterBraidedLine, 16, 4);
                    Assert.That(ropeGraphic.raycastTarget, Is.False,
                        "The rescue line must not steal clicks or gamepad focus.");
                    Assert.That(ropeGraphic.type, Is.EqualTo(Image.Type.Tiled));
                    Assert.That(ropeGraphic.pixelsPerUnit * ropeGraphic.pixelsPerUnitMultiplier,
                        Is.EqualTo(1f).Within(0.001f),
                        "Every rope pixel must repeat at the same size along the span.");

                    // The first choice is merely a plan. Back must return
                    // to the rescuer menu, not exit S00 or silently save a rescue.
                    int abandonedChoice = rescueChoice == 0 ? 2 : rescueChoice == 1 ? 1 : 0;
                    ClickChoice(activePrelude, abandonedChoice);
                    Assert.That(activePrelude.Phase, Is.EqualTo(7));
                    Assert.That(station.gameObject.activeInHierarchy, Is.True);
                    Assert.That(station.anchoredPosition.x,
                        Is.EqualTo(abandonedChoice == 0 ? 60f :
                            abandonedChoice == 1 ? 178f : -70f));
                    Assert.That(shenLiLine.gameObject.activeInHierarchy,
                        Is.EqualTo(abandonedChoice == 1),
                        "Only Shen Li's rope choice should draw the line over the water.");
                    Assert.That(soldierHelper.gameObject.activeInHierarchy,
                        Is.EqualTo(abandonedChoice == 2),
                        "A bridge soldier should arrive only for the soldier-assisted plan.");
                    if (rescueChoice == 0)
                        input.Press(keys.escapeKey);
                    else
                        input.Press(pad.buttonEast);
                    yield return null;
                    if (rescueChoice == 0)
                        input.Release(keys.escapeKey);
                    else
                        input.Release(pad.buttonEast);
                    yield return null;
                    Assert.That(activePrelude, Is.Not.Null,
                        "Cancelling a rescue plan must not destroy the whole S00 stage.");
                    Assert.That(activePrelude.Phase, Is.EqualTo(6));
                    Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                    Assert.That(station.gameObject.activeInHierarchy, Is.False,
                        "The abandoned rescue station must disappear.");
                    Assert.That(shenLiLine.gameObject.activeInHierarchy, Is.False,
                        "Pad B must retract a cancelled Shen Li rope without rescuing anyone.");
                    Assert.That(soldierHelper.gameObject.activeInHierarchy, Is.False,
                        "Cancelling a plan must also dismiss an uncommitted soldier helper.");
                    Assert.That(activePrelude.CanRescue, Is.False);
                    Assert.That(inWater.anchoredPosition.x, Is.EqualTo(riverStartX),
                        "Cancelling a plan cannot begin moving Han Qiao to the boat.");
                    Assert.That(FindButton(activePrelude, "S00 choice 0").gameObject.activeInHierarchy,
                        Is.True, "Rescuer choices must be available again.");
                    Assert.That(activePrelude.Pager.IsReading, Is.False,
                        "Returning to an uncommitted choice must not replay dialogue that was already read.");
                    Assert.That(UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject?.name,
                        Is.EqualTo("S00 choice 0"), "The returned UGUI menu needs keyboard/gamepad focus.");

                    // Choosing a different rescuer is still an uncommitted
                    // plan until the player reaches that station and presses E.
                    ClickChoice(activePrelude, rescueChoice);
                    Assert.That(activePrelude.Phase, Is.EqualTo(7));
                    Assert.That(inWater.anchoredPosition.x, Is.EqualTo(riverStartX),
                        "Choosing a rescuer cannot instantly board Han Qiao.");
                    Assert.That(activePrelude.CanRescue, Is.EqualTo(rescueChoice == 1),
                        "The Shen Li station is at the previously reached clamp; the other rescues require travel.");
                    Assert.That(station.anchoredPosition.x,
                        Is.EqualTo(rescueChoice == 0 ? 60f : rescueChoice == 1 ? 178f : -70f),
                        "Each authored rescue method must point to its own visible station.");
                    Assert.That(shenLiLine.gameObject.activeInHierarchy,
                        Is.EqualTo(rescueChoice == 1),
                        "The thrown rope must appear only for the selected Shen Li method.");
                    Assert.That(soldierHelper.gameObject.activeInHierarchy,
                        Is.EqualTo(rescueChoice == 2),
                        "Only the soldier-assisted rescue gets an arriving pixel helper.");
                    if (rescueChoice == 2)
                    {
                        Assert.That(soldierHelper.anchoredPosition.x, Is.EqualTo(-108f));
                        Assert.That(soldierGraphic.sprite, Is.SameAs(art.WhitewaterRescuerReady),
                            "The soldier cannot animate a successful haul before the player's E / Pad A.");
                    }
                    if (rescueChoice == 1)
                    {
                        // Shen Li's station starts horizontally within reach.
                        // Stepping off the narrow bridge lane cannot rescue
                        // Han Qiao from below the decking, even after the
                        // player explicitly presses the real interact key.
                        input.Press(keys.sKey);
                        float offLaneDeadline = Time.realtimeSinceStartup + 2f;
                        while (activePrelude.CanRescue && Time.realtimeSinceStartup < offLaneDeadline)
                            yield return null;
                        input.Release(keys.sKey);
                        yield return null;
                        Assert.That(activePrelude.CanRescue, Is.False,
                            "The player must be on the bridge lane to reach the visible rescue station.");
                        input.Press(keys.eKey);
                        yield return null;
                        input.Release(keys.eKey);
                        yield return null;
                        Assert.That(activePrelude.Phase, Is.EqualTo(7),
                            "An off-lane E press must not board Han Qiao.");
                        Assert.That(activePrelude.CurrentInstructions,
                            Does.Contain("Not at the gold rescue station"),
                            "The player needs a usable return-to-station hint.");
                        input.Press(keys.wKey);
                        offLaneDeadline = Time.realtimeSinceStartup + 2f;
                        while (!activePrelude.CanRescue && Time.realtimeSinceStartup < offLaneDeadline)
                            yield return null;
                        input.Release(keys.wKey);
                        yield return null;
                        Assert.That(activePrelude.CanRescue, Is.True,
                            "Returning to Shen Li's bridge lane must restore the rescue interaction.");
                        Assert.That(activePrelude.Phase, Is.EqualTo(7),
                            "Walking back never earns a rescue without a fresh E.");
                    }
                    if (rescueChoice == 1)
                    {
                        Assert.That(shenLiLine.sizeDelta.x, Is.GreaterThan(300f),
                            "The rope should actually span the water to Han Qiao.");
                        Assert.That(activePrelude.Phase, Is.EqualTo(7),
                            "Already standing at Shen Li's clamp cannot auto-complete the rescue.");
                    }

                    // The soldier-assisted branch must be playable with the
                    // physical gamepad alone after the Pad B plan cancellation.
                    // A premature Pad A press away from the station cannot
                    // convert a mere dialogue choice into an earned rescue.
                    if (rescueChoice == 2)
                    {
                        input.Press(pad.buttonSouth);
                        yield return null;
                        input.Release(pad.buttonSouth);
                        yield return null;
                        Assert.That(activePrelude.Phase, Is.EqualTo(7),
                            "Pad A outside the soldier's station must not board Han Qiao.");
                        Assert.That(inWater.anchoredPosition.x, Is.EqualTo(riverStartX));
                        Assert.That(activePrelude.CurrentInstructions,
                            Does.Contain("Not at the gold rescue station"),
                            "An out-of-range Pad A press must explain the actual station, not fail silently.");
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        yield return null;
                        Assert.That(activePrelude.CurrentInstructions, Does.Contain("尚未到金色救援点"),
                            "The saved Chinese S00 locale needs the same recovery cue.");
                        Assert.That(activePrelude.CurrentInstructions, Does.Contain("手柄 A"));
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        yield return null;
                        yield return AssertStationCueTracksLiveRebind(activePrelude);
                        input.Set(pad.leftStick, Vector2.left);
                    }
                    else if (rescueChoice == 0)
                        input.Press(keys.aKey);
                    float rescueDeadline = Time.realtimeSinceStartup + 5f;
                    while (!activePrelude.CanRescue &&
                           Time.realtimeSinceStartup < rescueDeadline)
                        yield return null;
                    if (rescueChoice == 2)
                        input.Set(pad.leftStick, Vector2.zero);
                    else if (rescueChoice == 0)
                        input.Release(keys.aKey);
                    yield return null;
                    Assert.That(activePrelude.CanRescue, Is.True,
                        "The player must physically arrive at the selected rescue station.");
                    Assert.That(activePrelude.CurrentInstructions,
                        Does.Contain("At the gold rescue station"),
                        "Crossing into true station reach must show the fresh, available haul control.");
                    Assert.That(activePrelude.CurrentInstructions, Does.Contain("press"),
                        "The action must still need an explicit fresh E / Pad A.");
                    Assert.That(activePrelude.Phase, Is.EqualTo(7),
                        "Arriving alone must not grant rescue before the action.");
                    if (rescueChoice == 2)
                        input.Press(pad.buttonSouth);
                    else
                        input.Press(keys.eKey);
                    yield return null;
                    if (rescueChoice == 2)
                        input.Release(pad.buttonSouth);
                    else
                        input.Release(keys.eKey);
                    yield return null;
                    Assert.That(activePrelude.Phase, Is.EqualTo(8),
                        "Fresh gamepad South or E at the station must perform the actual rescue.");
                    AssertAuthoredSprite(passenger, art.HanQiaoBeingHauled, 16, 24);
                    Assert.That(shenLiLine.gameObject.activeInHierarchy, Is.False,
                        "The rope retracts after the real action; it cannot stay over the boat.");
                    Assert.That(soldierHelper.gameObject.activeInHierarchy,
                        Is.EqualTo(rescueChoice == 2));
                    if (rescueChoice == 2)
                        Assert.That(soldierGraphic.sprite, Is.SameAs(art.WhitewaterRescuerHauling),
                            "The helper's raised-arm sprite is earned only when the real rescue succeeds.");
                    Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                    Assert.That(activePrelude.CurrentNarration, Does.Contain(
                        rescueChoice == 0 ? "You heave Han Qiao" :
                        rescueChoice == 1 ? "Shen Li's rope holds" : "The soldiers lift"));
                    Assert.That(activePrelude.CurrentNarration, Does.Contain("Before the third watch"),
                        "The earned rescue must deliver Han Qiao's v1.2 third-watch warning before the last boat.");
                    Assert.That(activePrelude.CurrentNarration, Does.Contain("Not yet"),
                        "The bridge has not finished crossing when Han Qiao is rescued.");
                    Assert.That(inWater.anchoredPosition.x, Is.GreaterThan(riverStartX),
                        "The officer must begin visibly moving only after the actual rescue.");
                    Assert.That(inWater.anchoredPosition.x,
                        Is.EqualTo(Mathf.Round(inWater.anchoredPosition.x)).Within(0.001f),
                        "The first earned rescue frame must move on whole canvas pixels.");

                    if (rescueChoice == 0)
                    {
                        // Leaving the bridge's walkable lane, not simply
                        // following the ordinary east/west route, must stop
                        // the escort and make recovery visible to the player.
                        // The reusable Continue button is renamed only when
                        // the real boat-arrival coroutine completes.
                        Button retreat = activePrelude.GetComponentsInChildren<Button>(true)
                            .Single(button => button.gameObject.name == "S00 continue to last boat" ||
                                button.gameObject.name == "S00 continue to final retreat");
                        float boatDeadline = Time.realtimeSinceStartup + 5f;
                        while (!retreat.gameObject.activeInHierarchy && Time.realtimeSinceStartup < boatDeadline)
                            yield return null;
                        Assert.That(retreat.gameObject.activeInHierarchy, Is.True);
                        Assert.That(retreat.gameObject.name, Is.EqualTo("S00 continue to final retreat"),
                            "Only the completed boat animation may unlock the final retreat.");
                        var departingBoat = activePrelude.transform.Find(
                            "S00 Whitewater playable canvas/S00 last boat") as RectTransform;
                        Assert.That(departingBoat, Is.Not.Null);
                        var boatImage = departingBoat.GetComponent<Image>();
                        AssertAuthoredSprite(boatImage, art.WhitewaterFerryDeck, 48, 32);
                        Assert.That(boatImage.raycastTarget, Is.False,
                            "The boat must not intercept rescue or menu input.");
                        Assert.That(departingBoat.sizeDelta, Is.EqualTo(new Vector2(96f, 64f)),
                            "The boat must render every source pixel at an exact 2x scale.");
                        AssertAuthoredSprite(passenger, art.HanQiaoOnShore, 16, 24);
                        Assert.That(departingBoat.gameObject.activeInHierarchy, Is.True);
                        float boatDockX = departingBoat.anchoredPosition.x;
                        float passengerDockX = inWater.anchoredPosition.x;
                        retreat.onClick.Invoke();
                        Assert.That(activePrelude.Phase, Is.EqualTo(9));
                        Assert.That(activePrelude.CurrentNarration, Does.Contain("cooking pot"),
                            "The first physical evacuation must introduce the pot-carrying cook from v1.2.");
                        var cookFigure = activePrelude.transform.Find(
                            "S00 Whitewater playable canvas/S00 last evacuee")?.GetComponent<Image>();
                        Assert.That(cookFigure, Is.Not.Null);
                        AssertAuthoredSprite(cookFigure, art.WhitewaterRetreatCook, 16, 24);
                        Assert.That(soldierHelper.gameObject.activeInHierarchy, Is.False,
                            "The soldier must leave the rescue lane as the last boat departs.");
                        float departureDeadline = Time.realtimeSinceStartup + 3f;
                        while (departingBoat.gameObject.activeInHierarchy &&
                               Time.realtimeSinceStartup < departureDeadline)
                        {
                            yield return null;
                            Assert.That(departingBoat.anchoredPosition.x,
                                Is.EqualTo(Mathf.Round(departingBoat.anchoredPosition.x))
                                    .Within(0.001f),
                                "The 2x point-filtered ferry must not shimmer between canvas pixels.");
                            Assert.That(inWater.anchoredPosition.x - passengerDockX,
                                Is.EqualTo(departingBoat.anchoredPosition.x - boatDockX)
                                    .Within(0.01f),
                                "Pixel snapping cannot separate the passenger from the ferry.");
                        }
                        Assert.That(departingBoat.gameObject.activeInHierarchy, Is.False,
                            "The last boat must actually leave after Han Qiao is aboard.");
                        Assert.That(inWater.gameObject.activeInHierarchy, Is.False,
                            "Han Qiao must depart with the boat rather than remaining in the river.");
                        float boatTravel = departingBoat.anchoredPosition.x - boatDockX;
                        Assert.That(boatTravel, Is.GreaterThan(300f),
                            "The boat has to move off the visible ferry route.");
                        Assert.That(inWater.anchoredPosition.x - passengerDockX,
                            Is.EqualTo(boatTravel).Within(0.1f),
                            "The rescued passenger cannot drift away from the moving boat.");

                        // Back after the earned boat departure must pause,
                        // not take away the rescue or advance the civilian escort.
                        Vector2 retreatPosition = activePrelude.WalkerPosition;
                        input.Press(keys.escapeKey);
                        yield return null;
                        input.Release(keys.escapeKey);
                        yield return null;
                        Assert.That(activePrelude == null, Is.False);
                        Assert.That(activePrelude.Phase, Is.EqualTo(9));
                        Assert.That(activePrelude.WalkerPosition, Is.EqualTo(retreatPosition));
                        Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                        var pauseContinue = FindButton(activePrelude, "Story pause continue");
                        var pauseExit = FindButton(activePrelude, "Story pause return");
                        pauseExit.onClick.Invoke();
                        yield return null;
                        Assert.That(pauseContinue.GetComponentInChildren<Text>().text, Is.EqualTo("Cancel"));
                        RpgFrameCapture.CaptureWorldWithCanvas(activePrelude.CrossingWorld,
                            pauseContinue.GetComponentInParent<Canvas>(), "s00-final-retreat-pause-confirm");
                        pauseContinue.onClick.Invoke();
                        Assert.That(pauseContinue.GetComponentInChildren<Text>().text, Is.EqualTo("Continue"));
                        Assert.That(RpgInputAdapter.IsUiContextActive, Is.True,
                            "Cancel returns to the pause menu rather than consuming the retreat.");
                        pauseContinue.onClick.Invoke();
                        yield return null;
                        Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
                        Assert.That(activePrelude.Phase, Is.EqualTo(9));
                        Assert.That(activePrelude.WalkerPosition, Is.EqualTo(retreatPosition));
                        Assert.That(departingBoat.gameObject.activeInHierarchy, Is.False);

                        // The first two rescue stations leave the player far
                        // from the last civilian. A real premature E must
                        // explain proximity instead of silently doing nothing
                        // or skipping the earned approach.
                        if (!activePrelude.CanHelpEvacuee)
                        {
                            input.Press(keys.eKey);
                            yield return null;
                            input.Release(keys.eKey);
                            yield return null;
                            Assert.That(activePrelude.Phase, Is.EqualTo(9),
                                "An out-of-range interaction cannot start an escort.");
                            Assert.That(activePrelude.CurrentInstructions,
                                Does.Contain("Too far from the amber evacuee"),
                                "The actual keyboard action must explain the failed reach check.");
                        }
                        input.Press(keys.aKey);
                        float reachDeadline = Time.realtimeSinceStartup + 4f;
                        while (!activePrelude.CanHelpEvacuee && Time.realtimeSinceStartup < reachDeadline)
                            yield return null;
                        input.Release(keys.aKey);
                        yield return null;
                        Assert.That(activePrelude.CanHelpEvacuee, Is.True);
                        // A player horizontally beside the civilian but off the
                        // bridge's narrow walkable lane cannot begin the escort.
                        // The same real E action must explain how to get back.
                        input.Press(keys.sKey);
                        float laneDeadline = Time.realtimeSinceStartup + 2f;
                        while (activePrelude.CanHelpEvacuee &&
                               Time.realtimeSinceStartup < laneDeadline)
                            yield return null;
                        input.Release(keys.sKey);
                        yield return null;
                        Assert.That(activePrelude.CanHelpEvacuee, Is.False,
                            "Vertical separation cannot count as touching the wounded civilian.");
                        input.Press(keys.eKey);
                        yield return null;
                        input.Release(keys.eKey);
                        yield return null;
                        Assert.That(activePrelude.Phase, Is.EqualTo(9),
                            "An off-lane E press cannot start an unearned rescue.");
                        Assert.That(activePrelude.CurrentInstructions, Does.Contain("bridge lane"),
                            "The physical contact failure should give a usable recovery hint.");
                        input.Press(keys.wKey);
                        laneDeadline = Time.realtimeSinceStartup + 2f;
                        while (!activePrelude.CanHelpEvacuee &&
                               Time.realtimeSinceStartup < laneDeadline)
                            yield return null;
                        input.Release(keys.wKey);
                        yield return null;
                        Assert.That(activePrelude.CanHelpEvacuee, Is.True,
                            "Returning to the bridge beside the same civilian restores contact.");
                        input.Press(keys.eKey);
                        yield return null;
                        input.Release(keys.eKey);
                        yield return null;
                        Assert.That(activePrelude.Phase, Is.EqualTo(10));
                        Assert.That(activePrelude.CurrentNarration, Does.Contain("pull the cook to his feet"),
                            "The v1.2 cook must be helped only after a real, in-reach E action.");
                        var follower = activePrelude.transform.Find(
                            "S00 Whitewater playable canvas/S00 last evacuee").GetComponent<Image>();
                        var escortStatus = follower.transform.Find("S00 evacuee escort status")
                            ?.GetComponent<Text>();
                        Assert.That(escortStatus, Is.Not.Null);
                        Assert.That(escortStatus.gameObject.activeInHierarchy, Is.True);
                        Assert.That(escortStatus.raycastTarget, Is.False,
                            "The on-actor text cannot block rescue input.");
                        Assert.That(escortStatus.text, Is.EqualTo("FOLLOW"),
                            "Escort readiness must not rely on color alone.");
                        Assert.That(follower.color.g, Is.GreaterThan(follower.color.r),
                            "Green indicates a follower is connected to the escort.");

                        // An early confirmation must never skip the walk or
                        // silently ignore the player's actual input.
                        input.Press(keys.eKey);
                        yield return null;
                        input.Release(keys.eKey);
                        yield return null;
                        Assert.That(activePrelude.Phase, Is.EqualTo(10),
                            "A premature handoff must not complete the evacuation.");
                        Assert.That(activePrelude.CurrentInstructions,
                            Does.Contain("Not at the green safe line"),
                            "The player needs a clear recovery action after early E.");

                        input.Press(keys.sKey);
                        float separationDeadline = Time.realtimeSinceStartup + 4f;
                        while (follower.color.r <= follower.color.g && Time.realtimeSinceStartup < separationDeadline)
                            yield return null;
                        input.Release(keys.sKey);
                        yield return null;
                        Assert.That(follower.color.r, Is.GreaterThan(follower.color.g),
                            "Walking away from the bridge lane must visibly stop the wounded follower.");
                        Assert.That(activePrelude.CanDeliverEvacuee, Is.False,
                            "A separated follower cannot be delivered without returning to the bridge lane.");
                        Assert.That(activePrelude.CurrentInstructions, Does.Contain("bridge lane"),
                            "A player who stepped off the bridge needs a lane-specific recovery hint.");
                        Assert.That(escortStatus.text, Is.EqualTo("WAIT"),
                            "Off-lane separation must show readable state beside the follower.");

                        // Switching locale without moving must refresh the
                        // recovery instruction and readable follower status.
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        yield return null;
                        Assert.That(activePrelude.CurrentInstructions, Does.Contain("桥面通道"),
                            "A stranded player must see the lane recovery in the selected language.");
                        Assert.That(escortStatus.text, Is.EqualTo("等待"));
                        Assert.That(activePrelude.Phase, Is.EqualTo(10));
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        yield return null;
                        Assert.That(activePrelude.CurrentInstructions, Does.Contain("bridge lane"));
                        Assert.That(escortStatus.text, Is.EqualTo("WAIT"));

                        input.Press(keys.wKey);
                        float regroupDeadline = Time.realtimeSinceStartup + 3f;
                        while ((follower.color.g <= follower.color.r ||
                                Mathf.Abs(activePrelude.WalkerPosition.y) > 8f) &&
                               Time.realtimeSinceStartup < regroupDeadline)
                            yield return null;
                        input.Release(keys.wKey);
                        yield return null;
                        Assert.That(follower.color.g, Is.GreaterThan(follower.color.r),
                            "Returning to the follower must restore a visible green escort state.");
                        Assert.That(Mathf.Abs(activePrelude.WalkerPosition.y), Is.LessThanOrEqualTo(8f),
                            "A safe-line handoff must also return the player to the survivor's actual bridge lane.");
                        Assert.That(activePrelude.CurrentInstructions, Does.Contain("Green: following"),
                            "Regrouping must replace the previous amber recovery hint.");
                        Assert.That(escortStatus.text, Is.EqualTo("FOLLOW"),
                            "Returning to the lane must restore readable follower state.");

                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                        yield return null;
                        Assert.That(activePrelude.CurrentInstructions, Does.Contain("绿色"),
                            "The connected-escort guidance must update in place with the locale.");
                        Assert.That(escortStatus.text, Is.EqualTo("跟随"));
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                        yield return null;
                        Assert.That(activePrelude.CurrentInstructions, Does.Contain("Green: following"));
                        Assert.That(escortStatus.text, Is.EqualTo("FOLLOW"));
                        Assert.That(activePrelude.Phase, Is.EqualTo(10),
                            "Regrouping never skips the physical safe-line confirmation.");

                        // Carry one real S00 route through the already earned
                        // evacuation and two bells. The next sighting must
                        // require an actual player step to the lookout and a
                        // fresh E press; the scripted bell cannot spot troops.
                        input.Press(keys.aKey);
                        float safeDeadline = Time.realtimeSinceStartup + 6f;
                        while (!activePrelude.CanDeliverEvacuee &&
                               Time.realtimeSinceStartup < safeDeadline)
                            yield return null;
                        input.Release(keys.aKey);
                        yield return null;
                        Assert.That(activePrelude.CanDeliverEvacuee, Is.True);
                        Assert.That(activePrelude.CurrentInstructions,
                            Does.Contain("At the green safe line"),
                            "The handoff hint must become affirmative only when both bodies arrive.");
                        input.Press(keys.eKey);
                        yield return null;
                        input.Release(keys.eKey);
                        yield return null;
                        Assert.That(activePrelude.Phase, Is.EqualTo(9),
                            "The first cook handoff cannot skip the two later v1.2 rescues.");
                        Assert.That(activePrelude.EvacueesRescued, Is.EqualTo(1));
                        Assert.That(escortStatus.gameObject.activeSelf, Is.False,
                            "The old follower status must disappear after safe arrival.");
                        for (int person = 1; person < 3; person++)
                        {
                            Assert.That(activePrelude.CanHelpEvacuee, Is.False,
                                "A new evacuee cannot be collected at the old safe line.");
                            Image actor = activePrelude.transform.Find(
                                "S00 Whitewater playable canvas/S00 last evacuee")
                                .GetComponent<Image>();
                            AssertAuthoredSprite(actor, person == 1
                                ? art.WhitewaterRescuerReady : art.WhitewaterYoungShieldBearer, 16, 24);
                            input.Press(keys.dKey);
                            float personDeadline = Time.realtimeSinceStartup + 6f;
                            while (!activePrelude.CanHelpEvacuee &&
                                   Time.realtimeSinceStartup < personDeadline)
                                yield return null;
                            input.Release(keys.dKey);
                            yield return null;
                            Assert.That(activePrelude.CanHelpEvacuee, Is.True);
                            input.Press(keys.eKey);
                            yield return null;
                            input.Release(keys.eKey);
                            yield return null;
                            Assert.That(activePrelude.Phase, Is.EqualTo(10));
                            Assert.That(activePrelude.CurrentNarration,
                                person == 1 ? Does.Contain("onto your back")
                                : Does.Contain("shield"),
                                "Each separate rescue must play its v1.2 physical response.");
                            input.Press(keys.aKey);
                            float personSafeDeadline = Time.realtimeSinceStartup + 7f;
                            while (!activePrelude.CanDeliverEvacuee &&
                                   Time.realtimeSinceStartup < personSafeDeadline)
                                yield return null;
                            input.Release(keys.aKey);
                            yield return null;
                            Assert.That(activePrelude.CanDeliverEvacuee, Is.True,
                                "The next survivor must physically reach the safe line.");
                            input.Press(keys.eKey);
                            yield return null;
                            input.Release(keys.eKey);
                            yield return null;
                            Assert.That(activePrelude.EvacueesRescued, Is.EqualTo(person + 1));
                            Assert.That(activePrelude.Phase,
                                Is.EqualTo(person == 1 ? 9 : 11));
                        }
                        var coil = activePrelude.transform.Find(
                            "S00 Whitewater playable canvas/S00 spare rope at clamp");
                        Assert.That(coil, Is.Not.Null);
                        Assert.That(coil.gameObject.activeInHierarchy, Is.False,
                            "The rope must not appear before the earned call after a safe escort.");
                        FindButton(activePrelude, "S00 call for spare rope").onClick.Invoke();
                        Assert.That(activePrelude.Phase, Is.EqualTo(12));
                        Assert.That(coil.gameObject.activeInHierarchy, Is.True);
                        var coilImage = coil.GetComponent<Image>();
                        AssertAuthoredSprite(coilImage, art.SpareRescueRope, 16, 16);
                        Assert.That(((RectTransform)coil).sizeDelta, Is.EqualTo(new Vector2(32f, 32f)),
                            "The coil must retain exact 2x pixel scaling in the existing UGUI scene.");
                        Assert.That(coilImage.raycastTarget, Is.False,
                            "A travelling rope cannot steal UI choice clicks or gamepad focus.");

                        input.Press(keys.dKey);
                        float postDeadline = Time.realtimeSinceStartup + 6f;
                        while (!activePrelude.CanTakeBridgePost &&
                               Time.realtimeSinceStartup < postDeadline)
                            yield return null;
                        input.Release(keys.dKey);
                        yield return null;
                        Assert.That(activePrelude.CanTakeBridgePost, Is.True);
                        Assert.That(activePrelude.CurrentInstructions, Does.Contain("left stick"),
                            "The bridge post must advertise movement when gameplay control returns.");
                        yield return AssertStationCueTracksLiveRebind(activePrelude);
                        yield return AssertBridgeStationNeedsVisibleContact(input, keys,
                            activePrelude, candidate => candidate.CanTakeBridgePost, 12);
                        input.Press(keys.eKey);
                        yield return null;
                        input.Release(keys.eKey);
                        yield return null;
                        Assert.That(activePrelude.Phase, Is.EqualTo(13));
                        Assert.That(activePrelude.CurrentNarration, Does.Contain(
                            "cook, wounded soldier and young shield-bearer"),
                            "Three real evacuations must not be retold as one generic survivor.");

                        var watch = FindButton(activePrelude, "S00 watch opposite bank");
                        watch.onClick.Invoke();
                        Assert.That(activePrelude.Phase, Is.EqualTo(14));
                        Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True);
                        Assert.That(activePrelude.CanWarnFarBank, Is.False,
                            "The second bell must not automatically reveal the enemy approach.");
                        var lookout = activePrelude.transform.Find(
                            "S00 Whitewater playable canvas/S00 forward lookout");
                        Assert.That(lookout, Is.Not.Null);
                        Assert.That(lookout.gameObject.activeInHierarchy, Is.True);
                        var approaching = activePrelude.transform.Find(
                            "S00 Whitewater playable canvas/S00 far-bank approaching figure 0");
                        Assert.That(approaching, Is.Not.Null);
                        Assert.That(approaching.gameObject.activeInHierarchy, Is.False);
                        // Capture the authored spawn position before the warning starts its
                        // coroutine. The first observed warning frame already moves the guard.
                        float threatSpawnX = ((RectTransform)approaching).anchoredPosition.x;
                        var approachingImage = approaching.GetComponent<Image>();
                        var playerImage = activePrelude.transform.Find(
                            "S00 Whitewater playable canvas/S00 player")
                            .GetComponent<Image>();
                        Assert.That(approachingImage.sprite, Is.Not.SameAs(playerImage.sprite),
                            "The far-bank spear guard must be visually distinct from the player.");
                        AssertAuthoredSprite(approachingImage, art.BridgeGuardIdle, 16, 24);
                        AssertAuthoredSprite(playerImage, art.FerryGuideIdle, 16, 24);
                        Assert.That(approachingImage.rectTransform.sizeDelta,
                            Is.EqualTo(new Vector2(32f, 48f)),
                            "The spear guard must use exact 2x pixel scaling.");
                        Assert.That(approachingImage.raycastTarget, Is.False,
                            "Distant guards cannot steal gamepad or mouse interaction.");
                        Sprite guardIdle = approachingImage.sprite;
                        Assert.That(guardIdle, Is.Not.SameAs(art.BridgeGuardAdvance));

                        input.Press(keys.aKey);
                        float sightlineDeadline = Time.realtimeSinceStartup + 4f;
                        while (!activePrelude.CanWarnFarBank &&
                               Time.realtimeSinceStartup < sightlineDeadline)
                            yield return null;
                        input.Release(keys.aKey);
                        yield return null;
                        Assert.That(activePrelude.CanWarnFarBank, Is.True,
                            "The player must move to the physical forward lookout.");
                        Assert.That(activePrelude.CurrentInstructions, Does.Contain("left stick"),
                            "The lookout needs movement instructions after the second bell.");
                        Assert.That(activePrelude.Phase, Is.EqualTo(14),
                            "Walking into view without E does not discover troops.");
                        yield return AssertBridgeStationNeedsVisibleContact(input, keys,
                            activePrelude, candidate => candidate.CanWarnFarBank, 14);
                        input.Press(keys.eKey);
                        yield return null;
                        input.Release(keys.eKey);
                        yield return null;
                        Assert.That(activePrelude.Phase, Is.EqualTo(15));
                        Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.True,
                            "Warning the crew returns control for the physical cable hold.");
                        Assert.That(activePrelude.CanHoldCable, Is.False,
                            "Spotting troops does not magically return the player to Shen Li.");
                        Assert.That(lookout.GetComponent<Image>().color.g,
                            Is.GreaterThan(0.8f));
                        Assert.That(approaching.gameObject.activeInHierarchy, Is.True,
                            "Spotting must reveal the actual far-bank figures.");
                        float threatStartX = ((RectTransform)approaching).anchoredPosition.x;
                        Assert.That(activePrelude.CurrentNarration,
                            Does.Contain("Three armed silhouettes"));
                        var bell = activePrelude.GetComponentInChildren<AudioSource>(true);
                        Assert.That(bell.clip.name, Does.Contain("second warning bell"),
                            "The lookout warning must not invent the scripted third bell.");
                        Assert.That(bell.outputAudioMixerGroup.name, Is.EqualTo("SFX"),
                            "S00 warning bells must still use the saved player mute and volume bus.");
                        Assert.That(bell.clip.length, Is.InRange(1.25f, 1.35f),
                            "The distant bell should decay naturally instead of cutting off as a short beep.");
                        var bellSamples = new float[bell.clip.samples];
                        Assert.That(bell.clip.GetData(bellSamples, 0), Is.True);
                        int tailStart = Mathf.RoundToInt(0.96f * bell.clip.frequency);
                        Assert.That(bellSamples.Skip(tailStart).Any(sample =>
                            Mathf.Abs(sample) > 0.0003f), Is.True,
                            "The warning bell must still ring audibly after its initial strike.");
                        Assert.That(bellSamples.All(sample => Mathf.Abs(sample) < 0.5f), Is.True,
                            "The authored inharmonic bell must not clip or overpower gameplay audio.");

                        var post = activePrelude.transform.Find(
                            "S00 Whitewater playable canvas/S00 bridge defence post");
                        Assert.That(post, Is.Not.Null);
                        Assert.That(post.GetComponent<Image>().color.r,
                            Is.GreaterThan(post.GetComponent<Image>().color.g),
                            "The cable needs help again only after a genuine warning.");
                        input.Press(keys.dKey);
                        float returnDeadline = Time.realtimeSinceStartup + 4f;
                        bool observedMarchFrame = false;
                        while (!activePrelude.CanHoldCable &&
                               Time.realtimeSinceStartup < returnDeadline)
                        {
                            observedMarchFrame |= approachingImage.sprite == art.BridgeGuardAdvance;
                            yield return null;
                            Assert.That(((RectTransform)approaching).anchoredPosition.x,
                                Is.EqualTo(Mathf.Round(
                                    ((RectTransform)approaching).anchoredPosition.x)).Within(0.001f),
                                "The marching 16px guard must stay on whole canvas pixels.");
                        }
                        observedMarchFrame |= approachingImage.sprite == art.BridgeGuardAdvance;
                        input.Release(keys.dKey);
                        yield return null;
                        Assert.That(activePrelude.CanHoldCable, Is.True,
                            "The player must actually return to Shen Li's post.");
                        Assert.That(activePrelude.CurrentInstructions, Does.Contain("left stick"),
                            "The cable return must advertise the active movement controls.");
                        yield return AssertBridgeStationNeedsVisibleContact(input, keys,
                            activePrelude, candidate => candidate.CanHoldCable, 15);
                        Assert.That(observedMarchFrame, Is.True,
                            "The far-bank soldiers must show a distinct pixel footfall while advancing.");
                        Assert.That(approachingImage.sprite.texture.filterMode,
                            Is.EqualTo(FilterMode.Point));
                        Assert.That(approachingImage.rectTransform.sizeDelta,
                            Is.EqualTo(new Vector2(32f, 48f)));
                        float threatAfterReturnX = ((RectTransform)approaching).anchoredPosition.x;
                        Assert.That(threatAfterReturnX, Is.GreaterThan(threatStartX + 4f),
                            "The silhouettes must approach during the player-controlled return, rather than standing still.");
                        Assert.That(threatAfterReturnX, Is.LessThan(-100f),
                            "A visual threat must not teleport into a fake ORK battle.");
                        Assert.That(activePrelude.Phase, Is.EqualTo(15),
                            "Reaching the clamp is not itself an interaction.");
                        Vector2 coilBeforeHold = ((RectTransform)coil).anchoredPosition;
                        Assert.That(coilBeforeHold.y, Is.GreaterThan(40f),
                            "The spare rope must remain at the handoff point until the player braces the cable.");
                        var shenLiSprite = activePrelude.transform.Find(
                            "S00 Whitewater playable canvas/S00 Shen Li")
                            .GetComponent<Image>();
                        Sprite beforeHoldPose = shenLiSprite.sprite;
                        Assert.That(beforeHoldPose, Is.SameAs(art.ShenLiTurnClamp),
                            "Shen Li must not brace the cable before the earned interaction.");
                        input.Press(keys.eKey);
                        yield return null;
                        input.Release(keys.eKey);
                        yield return null;
                        Assert.That(activePrelude.Phase, Is.EqualTo(16));
                        Assert.That(shenLiSprite.sprite, Is.Not.SameAs(beforeHoldPose),
                            "Shen Li must visibly raise the wrench only on the actual cable hold.");
                        AssertAuthoredSprite(shenLiSprite, art.ShenLiBraceCable, 16, 24);
                        Assert.That(shenLiSprite.rectTransform.sizeDelta,
                            Is.EqualTo(new Vector2(32f, 48f)),
                            "The bracing pose must retain exact 2x pixel scaling.");
                        RpgFrameCapture.CaptureWhitewater(activePrelude, "s00-whitewater-braced-cable");
                        Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                        Assert.That(post.GetComponent<Image>().color.g, Is.GreaterThan(0.8f),
                            "The actual held post must change visibly after E / Pad A.");
                        var cable = activePrelude.transform.Find(
                            "S00 Whitewater playable canvas/Loose cable clamp");
                        Assert.That(cable, Is.Not.Null);
                        Assert.That(cable.GetComponent<Image>().color.r, Is.GreaterThan(0.9f),
                            "Shen Li's strained cable must show the physical hold.");
                        Assert.That(activePrelude.CurrentNarration, Does.Contain("For a moment it holds"));
                        Assert.That(activePrelude.CurrentInstructions, Does.Contain("about to begin"),
                            "Bracing the cable must prepare players for the earned ORK battle, not tell them to leave.");
                        Assert.That(activePrelude.CurrentInstructions, Does.Contain("Attack or Guard"));
                        Assert.That(activePrelude.CurrentInstructions, Does.Not.Contain("ORK"),
                            "An earned bridgehead battle may not expose its internal RPG engine.");
                        Assert.That(activePrelude.CurrentInstructions, Does.Not.Contain("Return to entry"),
                            "The upcoming bridgehead encounter must not be described as a completed dead end.");
                        Assert.That(approaching.gameObject.activeInHierarchy, Is.True);
                        Assert.That(bell.clip.name, Does.Contain("second warning bell"),
                            "Holding the cable must not invent a third bell or a fake ORK victory.");

                        // The held clamp buys time but cannot freeze the
                        // spotted enemy. Only the actual cable interaction
                        // permits this last visible approach; no combat or
                        // historical third-bell result is issued by the view.
                        // CI can spend part of this realtime window on
                        // Unity Editor player-loop/editor transitions while
                        // the authored figures still move at 24 units per
                        // rendered second. Await the same physical target,
                        // not a fixed number of frames or a shortened timer.
                        float pressureDeadline = Time.realtimeSinceStartup + 8f;
                        // Pixel-snapped motion can land exactly on this
                        // whole-pixel threshold. Wait until the strict
                        // assertion below is true, not until it first equals
                        // the threshold (the old float motor overshot it).
                        while (((RectTransform)approaching).anchoredPosition.x <=
                               threatStartX + 70f &&
                               Time.realtimeSinceStartup < pressureDeadline)
                            yield return null;
                        float afterHoldX = ((RectTransform)approaching).anchoredPosition.x;
                        Assert.That(afterHoldX, Is.GreaterThan(threatStartX + 70f),
                            "The same soldiers must keep closing in after the player actually holds the cable.");
                        Assert.That(afterHoldX, Is.LessThan(-180f),
                            "The staging silhouettes must remain distant and cannot fake an ORK battle.");
                        float marchEndDeadline = Time.realtimeSinceStartup + 6f;
                        while (((RectTransform)approaching).anchoredPosition.x <
                               threatSpawnX + 77.99f &&
                               Time.realtimeSinceStartup < marchEndDeadline)
                            yield return null;
                        Assert.That(((RectTransform)approaching).anchoredPosition.x,
                            Is.EqualTo(threatSpawnX + 78f).Within(0.02f),
                            "The scene-only patrol must stop at the already authored distance.");
                        Assert.That(approachingImage.sprite, Is.SameAs(guardIdle),
                            "The soldiers must return to their original standing pixels after stopping.");
                        Vector2 braceTarget = ((RectTransform)cable).anchoredPosition +
                            new Vector2(-3f, 18f);
                        Vector2 coilAfterHold = ((RectTransform)coil).anchoredPosition;
                        Assert.That(Vector2.Distance(coilAfterHold, braceTarget),
                            Is.LessThan(0.01f),
                            "The actual hand-delivered rope must move onto the cable clamp after E / Pad A.");
                        Assert.That(Vector2.Distance(coilBeforeHold, coilAfterHold),
                            Is.GreaterThan(20f),
                            "A changed caption alone is not a visible cable-brace action.");
                        Assert.That(coilAfterHold.x % 1f, Is.EqualTo(0f));
                        Assert.That(coilAfterHold.y % 1f, Is.EqualTo(0f),
                            "The 16px rope must land on whole canvas pixels.");
                        Assert.That(activePrelude.Phase, Is.EqualTo(16),
                            "Visual pressure must not skip into an unimplemented third-bell break.");
                        Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                        Assert.That(bell.clip.name, Does.Contain("second warning bell"));

                        float battleDeadline = Time.realtimeSinceStartup + 35f;
                        while (!defense.BattleInProgress &&
                               Time.realtimeSinceStartup < battleDeadline)
                            yield return null;
                        Assert.That(defense.IsReady, Is.True,
                            "The S00 ORK party must register before the bridgehead encounter.");
                        Assert.That(defense.BattleInProgress, Is.True,
                            "The bridgehead must enter a live ORK encounter.");
                        yield return null;
                        yield return AssertSoloBridgeBattle(entrance, activePrelude, input, pad);
                    }

                    bool earnedThirdBell = activePrelude.ThirdBellStarted;
                    activePrelude.Close();
                    yield return null;
                    Assert.That(root == null, Is.True,
                        "Replaying an alternate S00 path must release its earlier stage.");
                    activePrelude = null;
                    Assert.That(entrance.MemorialSquareOpen, Is.EqualTo(earnedThirdBell),
                        "Only an earned third bell may hand off into M00.");
                    if (earnedThirdBell)
                    {
                        var memorial = entrance.GetComponentInChildren<M00MemorialSquare>(true);
                        Assert.That(memorial, Is.Not.Null);
                        // Return to the entry before opening another independent rescue replay.
                        memorial.Close();
                        yield return null;
                        Assert.That(entrance.MemorialSquareOpen, Is.False);
                        Assert.That(RpgInputAdapter.IsEntryContextActive, Is.True);
                    }
                }
            }
            finally
            {
                if (activePrelude != null)
                    activePrelude.Close();
                RpgUiLocalization.SetLanguage(originalLanguage);
                RpgInputAdapter.SetUiContext();
                input.TearDown();
            }
            yield return new ExitPlayMode();
        }


        private static IEnumerator AssertSoloBridgeBattle(RpgTitleEntrance entrance,
            WhitewaterPrelude stage, InputTestFixture input, Gamepad pad)
        {
            var defence = entrance.GetComponent<WhitewaterDefenseEncounter>();
            var party = entrance.GetComponent<OrkPartyBridge>();
            var hero = party.Members[0];
            Assert.That(party.Enemies.Count, Is.EqualTo(3), "The bridgehead fields three real ORK spearmen.");
            Combatant[] enemies = party.Enemies.ToArray();
            CollectionAssert.AreEquivalent(new[] { hero }.Concat(enemies), ORK.Game.Combatants.GetInBattle(),
                "The visible fight must have only the hero and the three spearmen in ORK.");
            S00BridgeheadTutorial tutorial = defence.Tutorial;
            Assert.That(tutorial, Is.Not.Null, "The bridgehead runs the scripted tutorial.");
            S00BridgeheadTutorialRules rules = tutorial.Rules;
            var hud = entrance.GetComponentsInChildren<Canvas>(true)
                .Single(canvas => canvas.name == "S00 ORK bridgehead defence HUD");
            var bridge = stage.GetComponentsInChildren<Canvas>(true)
                .Single(canvas => canvas.name == "S00 Whitewater playable canvas");
            var player = bridge.transform.Find("S00 player").GetComponent<Image>();
            var shenLi = bridge.transform.Find("S00 Shen Li").GetComponent<Image>();
            Image[] spears = Enumerable.Range(0, 3).Select(i =>
                bridge.transform.Find(WhitewaterPrelude.DefenseFigureName(i)).GetComponent<Image>()).ToArray();
            var readout = hud.transform.Find("S00 bridge defence readout").GetComponent<Text>();
            var shout = hud.transform.Find("S00 tutorial shout").GetComponent<Text>();
            Assert.That(player.isActiveAndEnabled && shenLi.isActiveAndEnabled && spears.All(s => s.isActiveAndEnabled),
                Is.True, "The hero, Shen Li and all three spearmen must remain visible during battle.");
            Assert.That(hud.transform.Find("S00 enemy health"), Is.Null,
                "The single SPEARMEN card is replaced by one card per spearman.");
            Assert.That(hud.transform.Find("S00 hero health").GetComponentInChildren<Text>().text,
                Does.Contain("YOU"));

            var attack = hud.transform.Find("S00 ORK attack").GetComponent<Button>();
            var shield = hud.transform.Find("S00 ORK shield").GetComponent<Button>();
            var steady = hud.transform.Find("S00 ORK steady").GetComponent<Button>();
            var retry = hud.transform.Find("S00 ORK retry").GetComponent<Button>();
            Text CardName(int i) => hud.transform.Find("S00 enemy card " + i + "/S00 enemy card " + i + " name")
                .GetComponent<Text>();
            Text CardIntent(int i) => hud.transform.Find("S00 enemy card " + i + "/S00 enemy card " + i + " intent")
                .GetComponent<Text>();
            int HpOf(Combatant combatant) => combatant.Status.IsDead
                ? 0 : combatant.Status[OrkPartyBridge.HealthStatusIndex].GetValue();
            int[] EnemyHp() => enemies.Select(HpOf).ToArray();

            Assert.That(hero.Status[OrkPartyBridge.HealthStatusIndex].GetMaxValue(), Is.EqualTo(rules.HeroMaxHp));
            CollectionAssert.AreEqual(new[] { 7, 7, 7 }, EnemyHp(), "Each spearman starts with its own ORK HP.");

            yield return WaitForTutorialCommand(() => defence.CanAttack, "T1 attack");
            Assert.That(readout.text, Is.EqualTo(RpgUiLocalization.Get("s00.tutorial.hint.t1")));
            Assert.That(readout.text, Does.Not.Contain("\n").And.Not.Contain("ORK"),
                "The banner is one hint line, never a battle readout.");
            for (int i = 0; i < 3; i++)
            {
                Assert.That(CardName(i).text, Does.Contain("Spear " + (i + 1)));
                Assert.That(CardIntent(i).text, Is.EqualTo(RpgUiLocalization.Get("s00.tutorial.intent.advance")));
            }
            Assert.That(shield.gameObject.activeSelf || steady.gameObject.activeSelf, Is.False,
                "Shield and Steady are introduced on their own turns.");
            AssertIntentPlatesMatchCards(defence, hud);
            for (int i = 0; i < 3; i++)
                Assert.That(defence.IntentMarkers.Label(i).text, Is.EqualTo(CardIntent(i).text),
                    "Each spearman's plate shows his card's intent.");
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            yield return null;
            yield return null;
            Assert.That(CardName(0).text, Does.Contain("矛兵1"));
            Assert.That(CardIntent(0).text, Is.EqualTo("逼近"));
            Assert.That(attack.GetComponentInChildren<Text>().text, Does.Contain("攻击"));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            yield return null;

            // A gamepad picks the target with left / right on Attack.
            EventSystem.current.SetSelectedGameObject(attack.gameObject);
            Assert.That(defence.AttackTarget, Is.EqualTo(0));
            Assert.That(player.rectTransform.localScale.x, Is.LessThan(0f),
                "The last walk to Shen Li must not leave the hero facing away from the fight.");
            Vector3 battleFocus = stage.CrossingWorld.CameraFocus.localPosition;
            AssertBridgeLighting(stage.CrossingWorld, inBattle: true);
            yield return TapPad(input, pad.dpad.right);
            Assert.That(defence.AttackTarget, Is.EqualTo(1), "D-pad right moves the attack target.");
            AssertBridgeCursor(defence, hud, 1);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(attack.gameObject),
                "Picking a target keeps the cursor on Attack.");
            PickBridgeFigure(defence, stage, hud, 2);
            Assert.That(tutorial.HasCommitted, Is.False);
            Assert.That(tutorial.History, Is.Empty);
            CollectionAssert.AreEqual(new[] { 7, 7, 7 }, EnemyHp());
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(attack.gameObject));
            yield return CaptureBridgeBattleInBothLanguages(stage, bridge, hud, "s00-tutorial-pick-rear");
            PickBridgeFigure(defence, stage, hud, 1);
            yield return TapPad(input, pad.dpad.left);
            Assert.That(defence.AttackTarget, Is.EqualTo(0), "D-pad left moves the attack target back.");
            AssertBridgeCursor(defence, hud, 0);
            yield return CaptureBridgeBattleInBothLanguages(stage, bridge, hud, "s00-tutorial-t1-intents");

            int record = 0;
            // T1: attack spearman 1.
            yield return SubmitTutorialCommand(input, pad, attack, false);
            System.Func<bool> popupShown = () => hud.GetComponentsInChildren<Text>(true).Any(label =>
                label.gameObject.name == "S00 damage popup" && label.text.StartsWith("-"));
            var poses = RpgPixelArtManifest.LoadDefault();
            bool sawSlash = false, sawSpearReel = false;
            float deadline = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (!sawSlash && player.sprite == poses.S00PlayerSlash)
                {
                    stage.CrossingWorld.Sync();
                    Assert.That(stage.CrossingWorld.CameraFocus.localPosition, Is.EqualTo(battleFocus),
                        "The camera must not chase the hero across the bridge on each attack.");
                    Assert.That(player.rectTransform.anchoredPosition.x - spears[0].rectTransform.anchoredPosition.x,
                        Is.InRange(16f, 25f), "The slash reaches the front spearman even as he recoils.");
                }
                sawSlash |= player.sprite == poses.S00PlayerSlash;
                sawSpearReel |= spears[0].sprite == poses.BridgeGuardHurt;
                if (popupShown())
                    break;
                yield return null;
            }
            Assert.That(popupShown(), Is.True, "A landed thrust must show the damage it did.");
            sawSpearReel |= spears[0].sprite == poses.BridgeGuardHurt;
            Assert.That(sawSlash, Is.True, "An Attack must show the hero's slash frame, not a walk frame.");
            Assert.That(sawSpearReel, Is.True, "The spearman who takes the blow must reel in his hurt frame.");
            CaptureEnemyDamageRising(defence, stage, bridge, hud, "s00-tutorial-enemy-damage-rising");
            yield return CaptureEnemyActingCue(defence, stage, bridge, hud, "s00-tutorial-enemy-acting");
            yield return AssertTutorialTurn(tutorial, record++, 0, S00TutorialAction.Attack(0));
            CollectionAssert.AreEqual(new[] { 5, 7, 7 }, EnemyHp(), "Only the chosen spearman is hit.");

            // T2: the Shield is new and a spear is aimed at the hero.
            yield return WaitForTutorialCommand(() => defence.CanShield, "T2 shield");
            Assert.That(readout.text, Is.EqualTo(RpgUiLocalization.Get("s00.tutorial.hint.t2")));
            Assert.That(shield.gameObject.activeInHierarchy && shield.IsInteractable(), Is.True);
            Assert.That(steady.gameObject.activeSelf, Is.False);
            EventSystem.current.SetSelectedGameObject(shield.gameObject);
            yield return null;
            yield return null;
            Assert.That(CardIntent(0).text, Is.EqualTo("Thrust 0"),
                "With Shield focused the thrust card shows what lands: 2 - 5, so nothing.");
            Assert.That(defence.IsNewBadgeShown(S00TutorialActionKind.Shield), Is.True,
                "The Shield command wears its NEW tag on the turn it unlocks.");
            Assert.That(defence.IsNewBadgeShown(S00TutorialActionKind.Steady), Is.False);
            AssertIntentPlatesMatchCards(defence, hud);
            Color previousActionBorder = new Color(1f, 0.96f, 0.84f, 1f);
            defence.RefreshIntentMarkers();
            for (int i = 0; i < 3; i++)
            {
                Transform card = hud.transform.Find("S00 enemy card " + i);
                Transform plate = hud.transform.Find(WhitewaterDefenseIntentMarkers.PlateNamePrefix + i);
                Assert.That(card.GetComponent<Outline>().effectColor, Is.Not.EqualTo(previousActionBorder),
                    "Once Shield is a real choice, no status card may still mark the previous actor.");
                Assert.That(plate.GetComponent<Outline>().effectColor, Is.Not.EqualTo(previousActionBorder),
                    "The overhead intent must also return to next-command prediction.");
            }
            yield return CaptureBridgeBattleInBothLanguages(stage, bridge, hud, "s00-tutorial-t2-shield-new");
            yield return SubmitTutorialCommand(input, pad, shield, false);
            var art = RpgPixelArtManifest.LoadDefault();
            deadline = Time.realtimeSinceStartup + 4f;
            while (player.sprite != art.S00PlayerHold && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(player.sprite, Is.SameAs(art.S00PlayerHold),
                "A real Shield command should raise the hero's visible defence pose.");
            Assert.That(player.rectTransform.localScale.x, Is.LessThan(0f));
            Assert.That(hud.transform.Find(WhitewaterDefenseIntentMarkers.CursorName).gameObject.activeSelf, Is.False);
            // The thrust lands on the raised shield: the guard flashes on the
            // hero and the thruster's guard breaks (S00TutorialBattleEffects).
            Assert.That(stage.CrossingWorld != null && stage.CrossingWorld.Presents(bridge), Is.True,
                "The tutorial effects anchor on the crossing world's figures.");
            TutorialShatterSample firstShatterFrame = default;
            yield return CaptureTutorialEffect(stage, bridge, hud, "s00-tutorial-fx-shield-block-en",
                () => AnyEffect<RpgLiveCombatShieldParrySparkOverhaul>(e => e.IsGuardActive) &&
                      AnyEffect<RpgLiveCombatArmorBreakShatterOverhaul>(e => e.IsShatterActive),
                () => MaxEffect<RpgLiveCombatShieldParrySparkOverhaul>(e => e.IsGuardActive ? e.GuardElapsed : -1f),
                0.1f, observeCapture: () => { TrySampleTutorialShatter(stage.CrossingWorld, out firstShatterFrame); },
                captureFollow: () => CaptureTutorialShatterFollow(stage, bridge, hud, firstShatterFrame));
            yield return AssertTutorialTurn(tutorial, record++, 1, S00TutorialAction.Shield);

            // T3: the shielded spearman is off balance; one blow drops him.
            yield return WaitForTutorialCommand(() => defence.CanAttackTarget(0), "T3 attack");
            Assert.That(readout.text, Is.EqualTo(RpgUiLocalization.Get("s00.tutorial.hint.t3")));
            Assert.That(CardIntent(0).text, Is.EqualTo(RpgUiLocalization.Get("s00.tutorial.intent.off_balance")));
            Assert.That(defence.IsNewBadgeShown(S00TutorialActionKind.Shield), Is.False,
                "The NEW tag lasts only the unlock turn.");
            AssertIntentPlatesMatchCards(defence, hud);
            Assert.That(defence.AttackTarget, Is.EqualTo(0));
            yield return SubmitTutorialCommand(input, pad, attack, false);
            // The blow on the off-balance spearman bursts on his figure.
            yield return CaptureTutorialEffect(stage, bridge, hud, "s00-tutorial-fx-bonus-strike-en",
                () => AnyEffect<RpgLiveCombatCriticalImpactStarburstOverhaul>(e => e.IsBurstActive),
                () => MaxEffect<RpgLiveCombatCriticalImpactStarburstOverhaul>(e => e.IsBurstActive ? e.BurstElapsed : -1f),
                0.1f);
            yield return AssertTutorialTurn(tutorial, record++, 2, S00TutorialAction.Attack(0));
            Assert.That(enemies[0].Status.IsDead, Is.True, "The off-balance blow drops spearman 1.");
            Assert.That(enemies[1].Status.IsDead || enemies[2].Status.IsDead, Is.False);

            // T4 starts with one spearman down; his figure falls alone.
            yield return WaitForTutorialCommand(() => defence.CanSteady, "T4 steady");
            deadline = Time.realtimeSinceStartup + 2f;
            while (spears[0].gameObject.activeSelf && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(spears[0].gameObject.activeSelf, Is.False, "The fallen spearman's figure falls.");
            Assert.That(spears[1].gameObject.activeSelf && spears[2].gameObject.activeSelf, Is.True,
                "The other spearmen keep standing.");
            Assert.That(CardIntent(0).text, Is.EqualTo(RpgUiLocalization.Get("s00.tutorial.intent.down")));
            Assert.That(defence.AttackTarget, Is.EqualTo(1), "The target moves off the fallen spearman.");
            Assert.That(readout.text, Is.EqualTo(RpgUiLocalization.Get("s00.tutorial.hint.t4")));
            Assert.That(shout.text, Is.EqualTo(RpgUiLocalization.Get(rules.ShenLiTurn4ShoutKey)),
                "Shen Li shouts with the T4 hint.");
            Assert.That(defence.IsNewBadgeShown(S00TutorialActionKind.Steady), Is.True,
                "The Steady command wears its NEW tag on T4.");
            Assert.That(defence.IntentMarkers.TryGetPlateRect(0, out _), Is.False, "No plate over a fallen spearman.");
            AssertIntentPlatesMatchCards(defence, hud);
            Assert.That(hud.transform.Find(WhitewaterDefenseIntentMarkers.PickNamePrefix + 0).gameObject.activeSelf,
                Is.False, "The fallen spearman must not keep an invisible click target.");

            // Steady would take the sway's whole weight.
            EventSystem.current.SetSelectedGameObject(steady.gameObject);
            yield return null;
            yield return null;
            Assert.That(CardIntent(1).text, Is.EqualTo("Sway 0"), "Steady takes the sway's whole weight.");
            AssertIntentPlatesMatchCards(defence, hud);
            yield return CaptureBridgeBattleInBothLanguages(stage, bridge, hud, "s00-tutorial-t4-steady-sway");
            AssertBridgeForecast(hud, 10, 0, "s00.tutorial.forecast.safe");

            // Attacking through the sway costs 6 but no longer knocks the hero
            // off the bridge: take it this time, to land a blow on spearman 2.
            EventSystem.current.SetSelectedGameObject(attack.gameObject);
            yield return null;
            yield return null;
            yield return CaptureBridgeBattleInBothLanguages(stage, bridge, hud, "s00-tutorial-one-enemy-down");
            AssertBridgeForecast(hud, 10, 6, "s00.tutorial.help.preview");
            Text[] beforeSway = hud.GetComponentsInChildren<Text>(false);
            yield return SubmitTutorialCommand(input, pad, attack, false);
            deadline = Time.realtimeSinceStartup + 10f;
            Text FindSwayDamage() => hud.GetComponentsInChildren<Text>(false).FirstOrDefault(label =>
                label.name == "S00 damage popup" && label.text == "-6" && !beforeSway.Contains(label));
            Text swayDamage = FindSwayDamage();
            while (swayDamage == null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                swayDamage = FindSwayDamage();
            }
            Assert.That(swayDamage, Is.Not.Null, "The unsteadied sway must show the hero's 6 damage.");
            yield return AssertTutorialTurn(tutorial, record++, 3, S00TutorialAction.Attack(1));
            Assert.That(HpOf(hero), Is.EqualTo(4), "The sway lands in full: 10 - 6.");
            CollectionAssert.AreEqual(new[] { 0, 5, 7 }, EnemyHp());
            Assert.That(party.EncounterFailed, Is.False, "Taking the sway is survivable.");

            // T5: nobody strikes; spearman 3 winds up. Steady has no sway to answer.
            yield return WaitForTutorialCommand(() => defence.CanAttackTarget(1), "T5 attack");
            Assert.That(readout.text, Is.EqualTo(RpgUiLocalization.Get("s00.tutorial.hint.fallback.quiet")));
            Assert.That(steady.gameObject.activeSelf && !steady.IsInteractable(), Is.True,
                "Steady stays in the list but is disabled without a sway.");
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.Not.SameAs(steady.gameObject),
                "Focus never rests on a disabled command.");
            Assert.That(shout.text, Is.Empty);
            Assert.That(defence.AttackTarget, Is.EqualTo(1));
            Assert.That(defence.IsNewBadgeShown(S00TutorialActionKind.Steady), Is.False);
            // Spearman 3 winds up this turn: his overhead plate turns amber
            // with a "!", the warning the old ground ring failed to give.
            Assert.That(CardIntent(2).text, Is.EqualTo(RpgUiLocalization.Get("s00.tutorial.intent.brace")));
            AssertIntentPlatesMatchCards(defence, hud);
            Assert.That(hud.transform.Find(WhitewaterDefenseIntentMarkers.PlateNamePrefix + "2")
                .Find(WhitewaterDefenseIntentMarkers.PlateNamePrefix + "2 warning")
                .gameObject.activeInHierarchy, Is.True, "Winding up shows the amber warning plate.");
            yield return CaptureBridgeBattleInBothLanguages(stage, bridge, hud, "s00-tutorial-t5-windup");
            yield return SubmitTutorialCommand(input, pad, attack, false);
            // The first rank is now empty. Inspect the second hit before
            // the chooser can advance.
            deadline = Time.realtimeSinceStartup + 2f;
            while (player.sprite != poses.S00PlayerSlash && tutorial.History.Count <= record &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            if (player.sprite == poses.S00PlayerSlash)
            {
                Assert.That(player.rectTransform.anchoredPosition.x - spears[1].rectTransform.anchoredPosition.x,
                    Is.InRange(16f, 25f), "The blow reaches rank two instead of the empty front post.");
                CaptureBridgeBattle(stage, bridge, hud, "s00-tutorial-second-strike-en");
            }
            yield return AssertTutorialTurn(tutorial, record++, 4, S00TutorialAction.Attack(1));
            Assert.That(enemies[1].Status.IsDead, Is.False, "A plain blow leaves spearman 2 on 3.");
            CollectionAssert.AreEqual(new[] { 0, 3, 7 }, EnemyHp());

            // T6: the wound-up heavy thrust, with the hero on 4.
            yield return WaitForTutorialCommand(() => defence.CanShield, "T6 shield");
            Assert.That(readout.text, Is.EqualTo(RpgUiLocalization.Get("s00.tutorial.hint.t6")));
            EventSystem.current.SetSelectedGameObject(attack.gameObject);
            yield return null;
            yield return null;
            yield return CaptureBridgeBattleInBothLanguages(stage, bridge, hud, "s00-tutorial-t6-attack");
            AssertBridgeForecast(hud, 4, 6, "s00.tutorial.forecast.fatal");
            EventSystem.current.SetSelectedGameObject(shield.gameObject);
            yield return null;
            yield return null;
            Assert.That(CardIntent(2).text, Is.EqualTo("Heavy 1"), "Shield takes 5 off the heavy 6.");
            AssertIntentPlatesMatchCards(defence, hud);
            Assert.That(defence.IntentMarkers.Label(2).text, Is.EqualTo("Heavy 1"),
                "The plate over the heavy thrust shows the same damage ORK will resolve.");
            Assert.That(hud.transform.Find(WhitewaterDefenseIntentMarkers.PlateNamePrefix + "2")
                .Find(WhitewaterDefenseIntentMarkers.PlateNamePrefix + "2 warning")
                .gameObject.activeInHierarchy, Is.True);
            yield return CaptureBridgeBattleInBothLanguages(stage, bridge, hud, "s00-tutorial-t6-heavy");
            AssertBridgeForecast(hud, 4, 1, "s00.tutorial.help.preview");
            Assert.That(HpOf(hero), Is.EqualTo(4), "Inspecting two choices must not apply either hit.");

            // Lose on purpose: attacking into the heavy thrust knocks the hero
            // off the bridge. Retry restores the start of this turn in ORK.
            S00TutorialState turnStart = tutorial.State;
            int[] hpAtTurnStart = EnemyHp();
            int heroHpAtTurnStart = HpOf(hero);
            Text[] preAttackLabels = hud.GetComponentsInChildren<Text>(false);
            yield return SubmitTutorialCommand(input, pad, attack, false);
            deadline = Time.realtimeSinceStartup + 10f;
            Text FindNewHeroDamage() => hud.GetComponentsInChildren<Text>(false).FirstOrDefault(label =>
                label.name == "S00 damage popup" && label.color.g < 0.7f && !preAttackLabels.Contains(label));
            Text heroDamage = FindNewHeroDamage();
            while (heroDamage == null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                heroDamage = FindNewHeroDamage();
            }
            Assert.That(heroDamage, Is.Not.Null, "The actual unshielded heavy thrust must show hero damage.");
            AssertLiveDamageFollowsReflow(defence, heroDamage, attack);
            deadline = Time.realtimeSinceStartup + 10f;
            while (!(retry.gameObject.activeInHierarchy && retry.IsInteractable()) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(retry.gameObject.activeInHierarchy && retry.IsInteractable(), Is.True,
                $"A defeat must offer Retry. Failed={party.EncounterFailed}, Won={party.EncounterWon}.");
            Assert.That(party.EncounterFailed, Is.True, "ORK owns the defeat.");
            AssertNoBridgePicks(defence, hud);
            yield return AssertTutorialTurn(tutorial, record++, 5, S00TutorialAction.Attack(1));
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(retry.gameObject));
            Assert.That(attack.gameObject.activeSelf || shield.gameObject.activeSelf || steady.gameObject.activeSelf,
                Is.False, "Battle commands leave the list while Retry is offered.");
            // The battle loop has stopped presenting the exchange. A language
            // switch must still re-render the cards and the help line in the
            // same call, before any frame (or screenshot) can show them stale.
            Text heroLabel = hud.transform.Find("S00 hero health").GetComponentInChildren<Text>();
            Text help = hud.transform.Find("S00 battle command hint").GetComponent<Text>();
            Assert.That(HpOf(hero), Is.Zero, "The defeated hero must be at zero ORK HP.");
            // Model a same-frame refresh with a damage trail that has not yet decayed.
            // A delayed screenshot alone could miss a false living bar.
            object defeatedHeroCard = typeof(WhitewaterDefenseEncounter)
                .GetField("heroCard", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(defence);
            FieldInfo lagFraction = defeatedHeroCard.GetType().GetField("LagFraction");
            var lagRect = (RectTransform)defeatedHeroCard.GetType().GetField("Lag").GetValue(defeatedHeroCard);
            lagFraction.SetValue(defeatedHeroCard, 0.25f);
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            Assert.That(lagRect.sizeDelta.x, Is.Zero,
                "A defeated hero must show no stale health trail while Retry is offered.");
            Assert.That((float)lagFraction.GetValue(defeatedHeroCard), Is.Zero);
            Assert.That(CardName(0).text, Does.StartWith("矛兵1"), "Cards re-localize after a defeat.");
            Assert.That(CardName(1).text, Does.StartWith("矛兵2"));
            Assert.That(CardIntent(0).text, Is.EqualTo(RpgUiLocalization.Get("s00.tutorial.intent.down",
                RpgUiLocalization.Chinese)));
            Assert.That(heroLabel.text, Does.StartWith("你"));
            Assert.That(help.text, Is.EqualTo(RpgUiLocalization.Get("s00.tutorial.help.retry",
                RpgUiLocalization.Chinese)), "The help line follows the language at once.");
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            Assert.That(CardName(0).text, Does.StartWith("Spear 1"));
            Assert.That(CardIntent(0).text, Is.EqualTo("Down"));
            Assert.That(heroLabel.text, Does.StartWith("YOU"));
            Assert.That(help.text, Is.EqualTo(RpgUiLocalization.Get("s00.tutorial.help.retry",
                RpgUiLocalization.English)));
            yield return CaptureBridgeBattleInBothLanguages(stage, bridge, hud, "s00-tutorial-defeat-retry");
            Assert.That(hud.transform.Find(ForecastPath).gameObject.activeSelf, Is.False);
            yield return SubmitTutorialCommand(input, pad, retry, false);
            yield return WaitForTutorialCommand(() => defence.CanShield, "T6 after retry");
            Assert.That(tutorial.State, Is.EqualTo(turnStart), "Retry returns to the start of the lost turn.");
            Assert.That(HpOf(hero), Is.EqualTo(heroHpAtTurnStart), "Retry restores the hero's ORK HP.");
            CollectionAssert.AreEqual(hpAtTurnStart, EnemyHp(), "Retry restores every spearman's ORK HP.");
            Assert.That(enemies[0].Status.IsDead, Is.True, "A spearman down at the turn start stays down.");
            CollectionAssert.AreEquivalent(new[] { hero, enemies[1], enemies[2] }, ORK.Game.Combatants.GetInBattle(),
                "The retried ORK battle has only the standing spearmen.");

            // T6 again: raise the shield against the heavy thrust.
            Text[] beforeBrace = hud.GetComponentsInChildren<Text>(false);
            yield return SubmitTutorialCommand(input, pad, shield, false);
            string englishBrace = RpgUiLocalization.Get("battle.s00.braced", RpgUiLocalization.English) + " -1";
            Text FindHeavyBrace() => hud.GetComponentsInChildren<Text>(false).FirstOrDefault(label =>
                label.name == "S00 damage popup" && label.text == englishBrace && !beforeBrace.Contains(label));
            deadline = Time.realtimeSinceStartup + 10f;
            Text bracedDamage = FindHeavyBrace();
            while (bracedDamage == null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                bracedDamage = FindHeavyBrace();
            }
            Assert.That(bracedDamage, Is.Not.Null, "T6 must show the 1 damage that gets past the shield.");
            AssertLiveBraceCaptionFollowsLocale(defence, bracedDamage, stage, bridge, hud);
            yield return AssertTutorialTurn(tutorial, record++, 5, S00TutorialAction.Shield);
            Assert.That(HpOf(hero), Is.EqualTo(3), "Only 1 of the heavy thrust lands: 4 - 1.");

            // T7: the shielded spearman 3 reels. Only the situation is described now.
            yield return WaitForTutorialCommand(() => defence.CanAttackTarget(2), "T7 attack");
            Assert.That(readout.text, Is.EqualTo(RpgUiLocalization.Get("s00.tutorial.hint.fallback.open")));
            Assert.That(CardIntent(2).text, Is.EqualTo(RpgUiLocalization.Get("s00.tutorial.intent.off_balance")));
            Assert.That(defence.AttackTarget, Is.EqualTo(1), "The target stays on spearman 2 until the player moves it.");
            defence.CycleAttackTarget(1);
            Assert.That(defence.AttackTarget, Is.EqualTo(2), "The player moves the target to the reeling spearman.");
            Assert.That(tutorial.HasCommitted, Is.False, "Changing target must not use a turn.");
            yield return SubmitTutorialCommand(input, pad, attack, false);
            yield return AssertTutorialTurn(tutorial, record++, 6, S00TutorialAction.Attack(2));
            Assert.That(enemies[2].Status.IsDead, Is.True, "The reeling spearman drops in one blow.");
            CollectionAssert.AreEqual(new[] { 0, 3, 0 }, EnemyHp());

            // T8: the last spearman thrusts.
            yield return WaitForTutorialCommand(() => defence.CanShield, "T8 shield");
            Assert.That(readout.text, Is.EqualTo(RpgUiLocalization.Get("s00.tutorial.hint.fallback.thrust")));
            Assert.That(defence.AttackTarget, Is.EqualTo(1));
            yield return SubmitTutorialCommand(input, pad, shield, false);
            yield return AssertTutorialTurn(tutorial, record++, 7, S00TutorialAction.Shield);
            Assert.That(HpOf(hero), Is.EqualTo(3), "The shield stops a plain thrust: 2 - 5.");

            // T9: the last spearman reels. Hold the final Submit through the victory.
            yield return WaitForTutorialCommand(() => defence.CanAttackTarget(1), "T9 attack");
            Assert.That(readout.text, Is.EqualTo(RpgUiLocalization.Get("s00.tutorial.hint.fallback.open")));
            Assert.That(defence.AttackTarget, Is.EqualTo(1));
            Assert.That(stage.ThirdBellStarted, Is.False,
                "The cable must wait for the player to confirm a real ORK victory.");
            yield return SubmitTutorialCommand(input, pad, attack, true);
            yield return AssertTutorialTurn(tutorial, record++, 8, S00TutorialAction.Attack(1));
            Assert.That(tutorial.History.Count, Is.EqualTo(record));
            Assert.That(tutorial.FallbackCount, Is.Zero, "Every spearman ran its scripted intent.");
            Assert.That(tutorial.DesyncCount, Is.Zero, "ORK and the tutorial rules agree on every turn.");

            Assert.That(hud != null, Is.True, "The final combat Submit must not retire the HUD.");
            var continueButton = hud.transform.Find("S00 ORK continue").GetComponent<Button>();
            deadline = Time.realtimeSinceStartup + 6f;
            // Keep the final Attack's real gamepad Submit held until the victory offer appears.
            while (continueButton != null && !continueButton.gameObject.activeInHierarchy &&
                   Time.realtimeSinceStartup < deadline)
            {
                Assert.That(defence.IsActive && hud != null, Is.True,
                    $"A held final Attack must not invoke a stale retreat callback. Stop={defence.LastStopReason ?? "none"}.");
                yield return null;
            }
            Assert.That(defence.IsActive && hud != null, Is.True,
                $"The battle HUD must survive the terminal ORK result. Stop={defence.LastStopReason ?? "none"}, " +
                $"Active={defence.IsActive}, HUD={hud != null}, PadHeld={pad.buttonSouth.isPressed}, " +
                $"BattleStarted={party.BattleStarted}, InProgress={party.BattleInProgress}.");
            Assert.That(party.EncounterWon, Is.True,
                $"Native ORK victory must resolve before offering Continue. InProgress={party.BattleInProgress}, " +
                $"Failed={party.EncounterFailed}, EnemiesDead={string.Join(",", enemies.Select(e => e.Status.IsDead))}.");
            Assert.That(entrance.isActiveAndEnabled && enemies.All(e => e.GameObject != null), Is.True,
                "Native victory must retain the Bootstrap scene owner and the spearmen's scene objects.");
            Assert.That(continueButton != null && continueButton.gameObject.activeInHierarchy, Is.True,
                "Victory must retain its HUD until a separate player confirmation.");
            Assert.That(continueButton.IsInteractable(), Is.False,
                "A held combat Submit cannot immediately confirm victory.");
            var retreatButton = hud.transform.Find("S00 ORK retreat").GetComponent<Button>();
            Assert.That(retreatButton.IsInteractable(), Is.False,
                "A held combat Submit cannot retreat from an earned victory.");
            Assert.That(stage.ThirdBellStarted, Is.False);
            input.Release(pad.buttonSouth);
            deadline = Time.realtimeSinceStartup + 6f;
            while (continueButton != null && !continueButton.IsInteractable() &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(continueButton != null && continueButton.IsInteractable(), Is.True,
                "A released Submit must arm the real victory confirmation.");
            Assert.That(stage.ThirdBellStarted, Is.False);
            Assert.That(retreatButton.IsInteractable(), Is.True,
                "Releasing the held Submit restores the voluntary leave option.");
            yield return CaptureBridgeBattleInBothLanguages(stage, bridge, hud, "s00-tutorial-victory");
            Assert.That(hud.transform.Find(ForecastPath).gameObject.activeSelf, Is.False);
            AssertNoBridgePicks(defence, hud);
            EventSystem.current.SetSelectedGameObject(continueButton.gameObject);
            input.Press(pad.buttonSouth);
            yield return null;
            input.Release(pad.buttonSouth);
            deadline = Time.realtimeSinceStartup + 5f;
            while (!stage.ThirdBellStarted && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(stage.ThirdBellStarted, Is.True);
            AssertBridgeLighting(stage.CrossingWorld, inBattle: false);
            Assert.That(party.PlayerGroup.GetBattle().Count, Is.EqualTo(3),
                "The solo encounter must restore the native party roster when it leaves.");
            Assert.That(hero.Status[OrkPartyBridge.HealthStatusIndex].GetMaxValue(), Is.EqualTo(1),
                "The S00 health override is scoped to the bridge encounter.");
            Assert.That(party.Enemies.Count, Is.EqualTo(1), "The extra spearmen leave ORK with the encounter.");
            // The retried battle ran with enemy 0 down (a narrowed enemy
            // battle group); leaving restores the saved one-spearman group.
            CollectionAssert.AreEqual(new[] { party.Beast }, party.EnemyGroup.GetBattle(),
                "The enemy battle group is the saved spearman again.");
            Assert.That(party.EnemyGroup.GetGroup().Count, Is.EqualTo(1));
            foreach (Combatant combatant in new[] { hero }.Concat(enemies.Take(1)))
                Assert.That(combatant.Variables.GetBoolKeys().Any(key => key != null &&
                    key.StartsWith(S00BridgeheadTutorial.VariablePrefix)), Is.False,
                    "No rpg.combat.s00.* variable survives the encounter.");
        }

        private const string ForecastPath = "S00 battle command bar/S00 command forecast";

        private static void AssertBridgeForecast(Canvas hud, int before, int damage, string key)
        {
            Transform preview = hud.transform.Find(ForecastPath);
            Assert.That(preview.gameObject.activeInHierarchy, Is.True);
            Assert.That(preview.GetComponentsInChildren<Graphic>().Any(g => g.raycastTarget), Is.False);
            Assert.That(preview.Find("S00 forecast pose").GetComponent<Image>().sprite, Is.Not.Null);
            int after = Mathf.Max(0, before - damage);
            var loss = (RectTransform)preview.Find("S00 forecast meter/S00 forecast loss");
            var kept = (RectTransform)preview.Find("S00 forecast meter/S00 forecast health");
            Assert.That(kept.anchorMax.x, Is.EqualTo(after / 10f).Within(0.001f));
            Assert.That(loss.anchorMin.x, Is.EqualTo(kept.anchorMax.x));
            Assert.That(loss.anchorMax.x, Is.EqualTo(before / 10f).Within(0.001f));
            string language = RpgUiLocalization.Language;
            string Line(string name) => preview.Find("S00 forecast " + name).GetComponent<Text>().text;
            try
            {
                foreach (string locale in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(locale);
                    Assert.That(Line("current"), Is.EqualTo(
                        string.Format(RpgUiLocalization.Get("s00.tutorial.forecast.hp"), before)));
                    Assert.That(Line("remaining"), Is.EqualTo(after.ToString()));
                    Assert.That(Line("damage"), Is.EqualTo(string.Format(RpgUiLocalization.Get(key), damage)));
                    foreach (Text text in preview.GetComponentsInChildren<Text>())
                    {
                        Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(text.rectTransform.rect.width + 1), text.text);
                        Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(text.rectTransform.rect.height + 1), text.text);
                    }
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
            }
        }

        private static void AssertBridgeLighting(WhitewaterCrossingWorld world, bool inBattle)
        {
            var properties = new MaterialPropertyBlock();
            Vector4 ReadTint(string name)
            {
                var actor = world.WorldRoot.Find("S00 world " + name).GetComponent<SpriteRenderer>();
                actor.GetPropertyBlock(properties);
                return properties.GetVector("_Color");
            }

            Vector4 player = ReadTint("S00 player");
            Assert.That(player.y, Is.LessThanOrEqualTo(1f), "Leave the player's lantern lighting alone.");
            for (int i = 0; i < WhitewaterPrelude.DefenseFigureCount; i++)
            {
                Vector4 guard = ReadTint(WhitewaterPrelude.DefenseFigureName(i));
                if (inBattle)
                {
                    Assert.That(Mathf.Min(guard.x, guard.y, guard.z), Is.GreaterThan(1f));
                    Assert.That(guard.w, Is.EqualTo(1f), "Keep the stage's opacity.");
                }
                else
                    Assert.That(guard, Is.EqualTo(player), "Remove the battle fill at the third bell.");
            }
        }

        private static void PickBridgeFigure(WhitewaterDefenseEncounter defence, WhitewaterPrelude stage,
            Canvas hud, int index)
        {
            defence.RefreshIntentMarkers();
            Canvas.ForceUpdateCanvases();
            Assert.That(S00TutorialBattleEffects.TryGetFigureAnchor(stage.CrossingWorld, index, out var figure),
                Is.True);
            var click = new PointerEventData(EventSystem.current)
            {
                position = stage.CrossingWorld.WorldCamera.WorldToScreenPoint(figure.Center),
                button = PointerEventData.InputButton.Left
            };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            hud.GetComponent<GraphicRaycaster>().Raycast(click, hits);
            Assert.That(hits, Is.Not.Empty, "The visible spearman must be selectable on the bridge.");
            Assert.That(hits[0].gameObject.name, Is.EqualTo(WhitewaterDefenseIntentMarkers.PickNamePrefix + index));
            ExecuteEvents.Execute(hits[0].gameObject, click, ExecuteEvents.pointerClickHandler);
            Assert.That(defence.AttackTarget, Is.EqualTo(index));
            AssertBridgeCursor(defence, hud, index);
        }

        private static void AssertBridgeCursor(WhitewaterDefenseEncounter defence, Canvas hud, int index)
        {
            defence.RefreshIntentMarkers();
            var arrow = (RectTransform)hud.transform.Find(WhitewaterDefenseIntentMarkers.CursorName);
            var body = (RectTransform)hud.transform.Find(WhitewaterDefenseIntentMarkers.PickNamePrefix + index);
            Assert.That(arrow.gameObject.activeSelf && body.gameObject.activeSelf, Is.True);
            Assert.That(arrow.GetComponent<Image>().raycastTarget, Is.False);
            Assert.That(arrow.anchoredPosition.x, Is.EqualTo(body.anchoredPosition.x).Within(1f));
            Assert.That(arrow.anchoredPosition.y, Is.LessThan(body.anchoredPosition.y - body.rect.height * 0.5f));
        }

        private static void AssertNoBridgePicks(WhitewaterDefenseEncounter defence, Canvas hud)
        {
            defence.RefreshIntentMarkers();
            Assert.That(hud.transform.Find(WhitewaterDefenseIntentMarkers.CursorName).gameObject.activeSelf, Is.False);
            for (int i = 0; i < WhitewaterPrelude.DefenseFigureCount; i++)
                Assert.That(hud.transform.Find(WhitewaterDefenseIntentMarkers.PickNamePrefix + i).gameObject.activeSelf,
                    Is.False, "No selection on defeat or victory.");
        }

        private static IEnumerator WaitForTutorialCommand(System.Func<bool> ready, string context)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!ready() && Time.realtimeSinceStartup < deadline)
                yield return null;
            // One more frame: the HUD refreshes its hint, cards and focus
            // in the frame after ORK opens the hero's chooser.
            yield return null;
            Assert.That(ready(), Is.True, $"The hero must get the live tutorial command: {context}.");
        }

        private static IEnumerator TapPad(InputTestFixture input, UnityEngine.InputSystem.Controls.ButtonControl button)
        {
            input.Press(button);
            yield return null;
            input.Release(button);
            yield return null;
        }

        // Real gamepad input: focus the command and press South (A).
        private static IEnumerator SubmitTutorialCommand(InputTestFixture input, Gamepad pad, Button command,
            bool holdSubmit)
        {
            Assert.That(command.gameObject.activeInHierarchy && command.IsInteractable(), Is.True,
                command.name + " must be live before it is pressed.");
            EventSystem.current.SetSelectedGameObject(command.gameObject);
            input.Press(pad.buttonSouth);
            yield return null;
            if (!holdSubmit)
                input.Release(pad.buttonSouth);
        }

        // The turn the tutorial previewed is the turn ORK played: the hero
        // lost exactly the previewed HP and each spearman the expected HP.
        private static IEnumerator AssertTutorialTurn(S00BridgeheadTutorial tutorial, int record, int turn,
            S00TutorialAction action)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (tutorial.History.Count <= record && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(tutorial.History.Count, Is.GreaterThan(record), $"T{turn + 1} must finish in ORK.");
            S00TutorialTurnRecord played = tutorial.History[record];
            string context = played.LogLine;
            Assert.That(played.Turn, Is.EqualTo(turn), context);
            Assert.That(played.Action, Is.EqualTo(action.ToString()), context);
            // A lethal preview sums every hit, so it may exceed the HP the hero had left.
            if (played.Outcome == S00TutorialOutcome.Defeat)
                Assert.That(played.Preview, Is.GreaterThanOrEqualTo(played.HeroDelta), context);
            else
                Assert.That(played.HeroDelta, Is.EqualTo(played.Preview), "Preview == ORK hero delta: " + context);
            Assert.That(played.HeroDelta, Is.EqualTo(played.ExpectedHeroDelta), context);
            CollectionAssert.AreEqual(played.ExpectedEnemyDeltas, played.EnemyDeltas,
                "Rules == ORK enemy deltas: " + context);
        }

        // Captures one effect mid-flight. Effects start when ORK resolves the
        // action, a few frames after the Submit. The frame waits for the
        // effect to start, then lets it develop up to `settleSeconds` into
        // its run (the starburst lasts 0.42 s, the shield guard 0.48 s, the
        // broken guard 0.62 s, the telegraph 1.15 s), yielding one more frame
        // only while the last frame was short enough not to overshoot.
        // `elapsed` reads the effect's own clock; null uses real time.
        private static IEnumerator CaptureTutorialEffect(WhitewaterPrelude stage, Canvas bridge, Canvas hud,
            string name, System.Func<bool> active, System.Func<float> elapsed, float settleSeconds,
            System.Action<WhitewaterPrelude, Canvas, Canvas, string> captureControl = null,
            System.Action observeCapture = null, System.Func<IEnumerator> captureFollow = null)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            float longestFrame = Time.unscaledDeltaTime;
            while (!active() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                longestFrame = Mathf.Max(longestFrame, Time.unscaledDeltaTime);
            }
            if (!active() && longestFrame >= 0.4f)
            {
                // A frame longer than the shortest effect (0.42 s) can hide its
                // whole life between polls; the router's EditMode tests cover the
                // wiring, so treat this as a missed capture, not a failure.
                Debug.LogWarning($"RPG_S00_FX_CAPTURE_MISSED {name}: a {longestFrame:0.00}s frame outlasted the effect.");
                yield break;
            }
            Assert.That(active(), Is.True, $"The effect for {name} must start once ORK resolves the action.");
            float startedAt = Time.realtimeSinceStartup;
            System.Func<float> clock = elapsed ?? (() => Time.realtimeSinceStartup - startedAt);
            while (clock() < settleSeconds && Time.unscaledDeltaTime < 0.1f &&
                   Time.realtimeSinceStartup - startedAt < 1f)
            {
                yield return null;
                if (!active())
                    break;
            }
            // A slow CI frame can outlast a sub-second effect; that is a capture
            // timing artifact, not a wiring failure (which the start check above
            // catches), so log it for frame review instead of failing the walk.
            if (!active())
            {
                Debug.LogWarning($"RPG_S00_FX_CAPTURE_MISSED {name}: the effect ended before the capture frame.");
                yield break;
            }
            CaptureBridgeBattle(stage, bridge, hud, name, observeCapture: observeCapture);
            captureControl?.Invoke(stage, bridge, hud, name);
            if (captureFollow != null)
                yield return captureFollow();
        }

        private readonly struct TutorialShatterSample
        {
            public readonly RpgLiveCombatArmorBreakShatterOverhaul Host;
            public readonly Transform Actor;
            public readonly SpriteRenderer Left, Right;
            public readonly float ActorX, ActorTransformX, MidX, Elapsed;
            public readonly int Frame;

            public TutorialShatterSample(RpgLiveCombatArmorBreakShatterOverhaul host, Transform actor,
                SpriteRenderer left, SpriteRenderer right, float actorX)
            {
                Host = host;
                Actor = actor;
                Left = left;
                Right = right;
                ActorX = actorX;
                ActorTransformX = actor.position.x;
                MidX = (left.transform.position.x + right.transform.position.x) * 0.5f;
                Elapsed = host.ShatterElapsed;
                Frame = Time.frameCount;
            }

            public bool FollowsActor => Host != null && Mathf.Abs(MidX - ActorX) <= 1f / 16f + 0.001f;
        }

        private static bool TrySampleTutorialShatter(RpgStageWorld world, out TutorialShatterSample sample)
        {
            sample = default;
            if (!S00TutorialBattleEffects.TryGetFigureAnchor(world, 0, out var anchor) ||
                anchor.FollowTarget == null)
                return false;

            var hosts = Object.FindObjectsByType<RpgLiveCombatArmorBreakShatterOverhaul>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(effect => effect.ActiveShatterCount == 1).Take(2).ToArray();
            if (hosts.Length != 1)
                return false;
            var halves = hosts[0].GetComponentsInChildren<SpriteRenderer>().Where(r => r.enabled).ToArray();
            SpriteRenderer UniqueHalf(string prefix)
            {
                var found = halves.Where(r => r.name.StartsWith(prefix, System.StringComparison.Ordinal))
                    .Take(2).ToArray();
                return found.Length == 1 ? found[0] : null;
            }

            var left = UniqueHalf("ArmorBreakLeftHalf");
            var right = UniqueHalf("ArmorBreakRightHalf");
            if (left == null || right == null)
                return false;
            sample = new TutorialShatterSample(hosts[0], anchor.FollowTarget, left, right, anchor.Center.x);
            return true;
        }

        private static bool IsLaterTutorialShatterSample(TutorialShatterSample first, TutorialShatterSample sample)
        {
            // Bounds can shift when the sprite changes pose even if the actor does not move.
            float actorStep = sample.ActorTransformX - first.ActorTransformX;
            float fragmentStep = sample.MidX - first.MidX;
            return sample.FollowsActor && sample.Host == first.Host && sample.Actor == first.Actor &&
                sample.Left == first.Left && sample.Right == first.Right &&
                sample.Frame > first.Frame && sample.Elapsed > first.Elapsed &&
                Mathf.Abs(actorStep) >= 2f / 16f && Mathf.Abs(fragmentStep) >= 1f / 16f &&
                Mathf.Sign(actorStep) == Mathf.Sign(fragmentStep) &&
                Mathf.Abs(actorStep - fragmentStep) <= 2f / 16f + 0.001f;
        }

        private static IEnumerator CaptureTutorialShatterFollow(WhitewaterPrelude stage, Canvas bridge, Canvas hud,
            TutorialShatterSample first)
        {
            if (!first.FollowsActor)
            {
                Debug.LogWarning("RPG_S00_SHATTER_FOLLOW_MISSED: no matching world sample in the original shield frame.");
                yield break;
            }
            float deadline = Time.realtimeSinceStartup + 0.7f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (first.Host == null || first.Host.ActiveShatterCount != 1 || first.Host.ShatterElapsed < first.Elapsed)
                    break;
                if (!TrySampleTutorialShatter(stage.CrossingWorld, out var next) ||
                    !IsLaterTutorialShatterSample(first, next))
                    continue;

                TutorialShatterSample captured = default;
                CaptureBridgeBattle(stage, bridge, hud, "s00-tutorial-fx-shield-block-en-follow",
                    observeCapture: () => { TrySampleTutorialShatter(stage.CrossingWorld, out captured); });
                if (captured.Frame == next.Frame && IsLaterTutorialShatterSample(first, captured))
                {
                    Debug.Log(System.FormattableString.Invariant(
                        $"RPG_S00_SHATTER_FOLLOW_PAIR target=Spear1 first={first.Frame}:{first.Elapsed:R}:{first.ActorTransformX:R}:{first.ActorX:R}:{first.MidX:R} follow={captured.Frame}:{captured.Elapsed:R}:{captured.ActorTransformX:R}:{captured.ActorX:R}:{captured.MidX:R}"));
                    yield break;
                }

                // An image without this paired sample is not evidence of moving shatter.
                break;
            }
            Debug.LogWarning("RPG_S00_SHATTER_FOLLOW_MISSED: no second verified natural frame of the same T2 shatter.");
        }

        private static bool AnyEffect<T>(System.Func<T, bool> test) where T : Object =>
            Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(test);

        private static float MaxEffect<T>(System.Func<T, float> value) where T : Object =>
            Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(value).DefaultIfEmpty(-1f).Max();

        // The struck spearman's number while it rises beside his HP bar, in
        // both languages, at 16:9 and on an upright 320x800 phone. The live
        // popup is pinned to 0.3 s of its 0.9 s rise so every frame shows the
        // same mid-rise moment (no frame passes between the four captures),
        // and each frame checks it clears the name, the intent and the bar.
        private static void CaptureEnemyDamageRising(WhitewaterDefenseEncounter defence, WhitewaterPrelude stage,
            Canvas bridge, Canvas hud, string name)
        {
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var popups = (IEnumerable)typeof(WhitewaterDefenseEncounter).GetField("popups", flags).GetValue(defence);
            object record = popups.Cast<object>().FirstOrDefault(item =>
                !(bool)item.GetType().GetField("IsHero").GetValue(item) &&
                item.GetType().GetField("Label").GetValue(item) is Text label && label != null);
            Assert.That(record, Is.Not.Null, "The struck spearman's card must show the damage it took.");
            record.GetType().GetField("BornAt").SetValue(record, Time.unscaledTime - 0.3f);
            var popup = (Text)record.GetType().GetField("Label").GetValue(record);
            Transform card = popup.transform.parent;
            string cardName = card.name;
            Rect WorldBox(Transform t)
            {
                var corners = new Vector3[4];
                ((RectTransform)t).GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }
            void AssertClear(string frame)
            {
                Rect number = WorldBox(popup.transform);
                Rect nameBox = WorldBox(card.Find(cardName + " name"));
                Rect intentBox = WorldBox(card.Find(cardName + " intent"));
                Rect barBox = WorldBox(card.Find(cardName + " track"));
                Rect portraitBox = WorldBox(card.Find(cardName + " portrait"));
                Rect cardBox = WorldBox(card);
                float tolerance = 0.01f * cardBox.height;
                Assert.That(popup.gameObject.activeInHierarchy && popup.color.a > 0.99f, Is.True,
                    $"The damage number is fully shown in {frame}.");
                Assert.That(number.xMin + tolerance >= Mathf.Max(intentBox.xMax, barBox.xMax, portraitBox.xMax) &&
                            number.yMax <= nameBox.yMin + tolerance &&
                            number.xMax <= cardBox.xMax + tolerance && number.yMin >= cardBox.yMin - tolerance,
                    Is.True, $"In {frame} the number ({number}) rises beside the HP bar ({barBox}), " +
                             $"under the name ({nameBox}), clear of the intent ({intentBox}), inside the card ({cardBox}).");
            }

            string language = RpgUiLocalization.Language;
            try
            {
                foreach (string code in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(code);
                    string suffix = code == RpgUiLocalization.Chinese ? "-zh" : "-en";
                    CaptureBridgeBattle(stage, bridge, hud, name + suffix,
                        observeCapture: () => AssertClear(name + suffix));
                    CaptureBridgeBattle(stage, bridge, hud, name + suffix + "-portrait", 960, 2400,
                        observeCapture: () => AssertClear(name + suffix + "-portrait"));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
            }
        }

        // Capture the short-lived active-enemy frame during the real ORK turn,
        // not only the stable player-command state. The same frame must highlight
        // that enemy's status card and the matching overhead intent plate.
        private static IEnumerator CaptureEnemyActingCue(WhitewaterDefenseEncounter defence,
            WhitewaterPrelude stage, Canvas bridge, Canvas hud, string name)
        {
            Color actingBorder = new Color(1f, 0.96f, 0.84f, 1f);
            float deadline = Time.realtimeSinceStartup + 10f;
            int actingIndex = -1;
            while (actingIndex < 0 && Time.realtimeSinceStartup < deadline)
            {
                for (int i = 0; i < 3; i++)
                {
                    Transform card = hud.transform.Find("S00 enemy card " + i);
                    Outline border = card != null ? card.GetComponent<Outline>() : null;
                    if (border != null && border.effectColor == actingBorder)
                    {
                        actingIndex = i;
                        break;
                    }
                }
                if (actingIndex < 0)
                    yield return null;
            }

            Assert.That(actingIndex, Is.InRange(0, 2),
                "An actual ORK enemy action must light its own status card.");
            string language = RpgUiLocalization.Language;
            try
            {
                foreach (string code in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
                {
                    RpgUiLocalization.SetLanguage(code);
                    string suffix = code == RpgUiLocalization.Chinese ? "-zh" : "-en";
                    CaptureBridgeBattle(stage, bridge, hud,
                        name + "-enemy-" + (actingIndex + 1) + suffix,
                        observeCapture: () => AssertEnemyActingCue(defence, hud, actingIndex, actingBorder));
                    CaptureBridgeBattle(stage, bridge, hud,
                        name + "-enemy-" + (actingIndex + 1) + suffix + "-portrait", 960, 2400,
                        observeCapture: () => AssertEnemyActingCue(defence, hud, actingIndex, actingBorder));
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
            }
        }

        private static void AssertEnemyActingCue(WhitewaterDefenseEncounter defence, Canvas hud,
            int enemyIndex, Color actingBorder)
        {
            Transform card = hud.transform.Find("S00 enemy card " + enemyIndex);
            Assert.That(card != null && card.gameObject.activeInHierarchy, Is.True,
                "The acting spearman's status card remains visible.");
            Outline cardBorder = card.GetComponent<Outline>();
            Assert.That(cardBorder.effectColor, Is.EqualTo(actingBorder));
            Assert.That(cardBorder.effectDistance, Is.EqualTo(new Vector2(2f, -2f)));

            defence.RefreshIntentMarkers();
            Transform plate = hud.transform.Find(WhitewaterDefenseIntentMarkers.PlateNamePrefix + enemyIndex);
            Assert.That(plate != null && plate.gameObject.activeInHierarchy, Is.True,
                "The acting spearman keeps his matching overhead intent plate.");
            Outline plateBorder = plate.GetComponent<Outline>();
            Assert.That(plateBorder.effectColor, Is.EqualTo(actingBorder));
            Assert.That(plateBorder.effectDistance, Is.EqualTo(new Vector2(2f, -2f)));
        }

        private static IEnumerator CaptureBridgeBattleInBothLanguages(WhitewaterPrelude stage, Canvas bridge,
            Canvas hud, string name)
        {
            string language = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                yield return null;
                yield return null;
                CaptureBridgeBattle(stage, bridge, hud, name + "-zh");
                // The same moment on an upright 320x800 phone (its 960x2400
                // logical canvas: the HUD lays out and scales for that shape).
                CaptureBridgeBattle(stage, bridge, hud, name + "-zh-portrait", 960, 2400);
                float chineseShortLens = float.NaN;
                if (NeedsShortPortraitBattleEvidence(name))
                    yield return CaptureShortPortraitBattle(stage, bridge, hud, name + "-zh-320x568",
                        lens => chineseShortLens = lens);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                yield return null;
                yield return null;
                CaptureBridgeBattle(stage, bridge, hud, name + "-en");
                CaptureBridgeBattle(stage, bridge, hud, name + "-en-portrait", 960, 2400);
                if (NeedsShortPortraitBattleEvidence(name))
                {
                    float englishShortLens = float.NaN;
                    yield return CaptureShortPortraitBattle(stage, bridge, hud, name + "-en-320x568",
                        lens => englishShortLens = lens);
                    if (!float.IsNaN(chineseShortLens))
                        Assert.That(englishShortLens, Is.EqualTo(chineseShortLens).Within(0.01f),
                            "A language change must not alter the live 320x568 battle camera lens.");
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(language);
            }
        }

        private static bool NeedsShortPortraitBattleEvidence(string stage) =>
            stage == "s00-tutorial-t1-intents" || stage == "s00-tutorial-t4-steady-sway" ||
            stage == "s00-tutorial-defeat-retry";

        private static IEnumerator CaptureShortPortraitBattle(WhitewaterPrelude stage, Canvas bridge, Canvas hud,
            string name, global::System.Action<float> receiveLens)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                yield break;
            const int width = 320;
            const int height = 568;
            RpgStageWorld world = stage.CrossingWorld;
            Assert.That(world != null && world.Presents(bridge), Is.True,
                "The short frame must come from the live combat world, not the fallback canvas.");
            var defence = hud.GetComponentInParent<WhitewaterDefenseEncounter>();
            Assert.That(defence, Is.Not.Null);
            var layout = typeof(WhitewaterDefenseEncounter).GetMethod("LayoutForViewportAspect",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(layout, Is.Not.Null);
            Camera camera = world.WorldCamera;
            var brain = camera.GetComponent<CinemachineBrain>();
            Assert.That(brain, Is.Not.Null);
            RenderTexture previousTarget = camera.targetTexture;
            Rect previousRect = camera.rect;
            Vector3 previousPosition = camera.transform.position;
            Quaternion previousRotation = camera.transform.rotation;
            float previousLens = camera.orthographicSize;
            CinemachineBrain.UpdateMethods previousUpdateMethod = brain.UpdateMethod;
            var portraitTarget = RenderTexture.GetTemporary(width, height, 24);
            try
            {
                // The runner window stays 640x480. Give the actual camera rig
                // its native destination before it computes its lens and pan,
                // then tick the live brain rather than retaining the previous
                // landscape capture's lens or overriding Pixel Perfect.
                camera.targetTexture = portraitTarget;
                camera.ResetAspect();
                layout.Invoke(defence, new object[] { (float)width / height });
                world.CutCameraToFocus();
                // Cinemachine requires manual mode for an explicit camera tick.
                // Scope it to the off-screen probe so normal game timing is unchanged.
                brain.UpdateMethod = CinemachineBrain.UpdateMethods.ManualUpdate;
                var pixelPerfect = camera.GetComponent<UnityEngine.Rendering.Universal.PixelPerfectCamera>();
                Assert.That(pixelPerfect != null && pixelPerfect.enabled, Is.True);
                // The URP component refreshes its cached target dimensions during rendering.
                // Warm the real portrait target before Cinemachine corrects the virtual lens;
                // otherwise the manual tick can use the preceding 640x480 Game view's size.
                camera.Render();
                Debug.Log($"S00 portrait pixel warm-up {name}: target={width}x{height}, " +
                    $"pixelLens={pixelPerfect.orthographicSize:R}, reference={pixelPerfect.refResolutionX}x{pixelPerfect.refResolutionY}");
                int warmedFrame = Time.frameCount;
                // A camera already evaluated by Cinemachine this frame will
                // retain its previous state even if the target has changed.
                // Keep the probe target alive, then tick on the next frame.
                yield return null;
                Assert.That(Time.frameCount, Is.GreaterThan(warmedFrame));
                layout.Invoke(defence, new object[] { (float)width / height });
                world.CutCameraToFocus();
                // The live frame can restore the 640x480 view between the
                // first warm-up and this tick. Rebuild the URP pixel state
                // after restoring portrait framing, in the same frame as
                // the brain will read it, not before yielding.
                Assert.That(camera.targetTexture, Is.SameAs(portraitTarget));
                Assert.That(world.PortraitBattleContentWidth, Is.EqualTo(240));
                camera.Render();
                float expectedLens = height / (2f * RpgCameraRig.PixelsPerUnit);
                Debug.Log($"S00 short before tick {name}: target={camera.targetTexture.width}x{camera.targetTexture.height}, " +
                    $"pixelLens={pixelPerfect.orthographicSize:R}, " +
                    $"reference={pixelPerfect.refResolutionX}x{pixelPerfect.refResolutionY}, crop={pixelPerfect.cropFrame}");
                Assert.That(pixelPerfect.orthographicSize, Is.EqualTo(expectedLens).Within(0.0625f),
                    "The pixel camera must be warmed after reapplying the portrait layout on the tick frame.");
                brain.ManualUpdate();
                var activeCamera = brain.ActiveVirtualCamera;
                float stateLens = activeCamera != null ? activeCamera.State.Lens.OrthographicSize : float.NaN;
                Debug.Log($"S00 short probe {name}: warmFrame={warmedFrame}, tickFrame={Time.frameCount}, " +
                    $"virtualLens={stateLens:R}, lens={camera.orthographicSize:R}, position={camera.transform.position}");
                defence.RefreshIntentMarkers();
                float evidenceLens = float.NaN;
                RpgFrameCapture.CaptureWorldWithNativePixelCrop(world, name, width, height,
                    requirePictureAtVerticalEdges: true, inspectRenderedCamera: captured =>
                    {
                        Assert.That(captured.pixelRect.width, Is.GreaterThanOrEqualTo(width - 2));
                        Assert.That(captured.pixelRect.height, Is.GreaterThanOrEqualTo(height - 2));
                        evidenceLens = captured.orthographicSize;
                        // At 320 wide the configured 240px content budget implies zoom 1.
                        Assert.That(evidenceLens, Is.EqualTo(height / (2f * RpgCameraRig.PixelsPerUnit)).Within(0.0625f),
                            "The rendered lens must use the portrait battle integer zoom, not the walking lens.");
                        var figures = new Rect[4];
                        int count = defence.IntentMarkers.CopyFigureRects(figures);
                        Assert.That(count, Is.GreaterThanOrEqualTo(1), "The hero must have a live battle anchor.");
                        Vector2 canvasSize = RpgUiTheme.LogicalCanvasSize((float)width / height);
                        Rect bounds = new Rect(-canvasSize * 0.5f, canvasSize);
                        for (int i = 0; i < count; i++)
                            Assert.That(bounds.Contains(figures[i].min) && bounds.Contains(figures[i].max),
                                Is.True, $"Figure {i} leaves native capture {name}: {figures[i]}.");
                        if (name.StartsWith("s00-tutorial-defeat-retry", global::System.StringComparison.Ordinal))
                        {
                            var retry = hud.transform.Find("S00 ORK retry").GetComponent<Button>();
                            Assert.That(retry.gameObject.activeInHierarchy && retry.IsInteractable(), Is.True,
                                "Defeat must still offer Retry at native short height.");
                            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(retry.gameObject));
                            var label = retry.GetComponentInChildren<Text>();
                            Assert.That(label.text, Is.EqualTo(RpgUiLocalization.Get("s00.bridgehead.command.retry")));
                            Assert.That(label.preferredWidth,
                                Is.LessThanOrEqualTo(label.rectTransform.rect.width + 1f));
                            RectTransform retryRect = (RectTransform)retry.transform;
                            var leave = hud.transform.Find("S00 ORK retreat").GetComponent<Button>();
                            RectTransform leaveRect = (RectTransform)leave.transform;
                            float pixelsPerCanvasUnit = width / canvasSize.x;
                            float retryHeight = retryRect.rect.height * retryRect.localScale.y;
                            float leaveHeight = leaveRect.rect.height * leaveRect.localScale.y;
                            Assert.That(retryHeight * pixelsPerCanvasUnit, Is.GreaterThanOrEqualTo(44f));
                            Assert.That(leaveHeight * pixelsPerCanvasUnit, Is.GreaterThanOrEqualTo(44f));
                            float gap = retryRect.anchoredPosition.y - leaveRect.anchoredPosition.y -
                                (retryHeight + leaveHeight) * 0.5f;
                            Assert.That(gap * pixelsPerCanvasUnit, Is.GreaterThanOrEqualTo(2f),
                                "Retry's expanded tap area must not touch Leave.");
                            var corners = new Vector3[4];
                            retryRect.GetWorldCorners(corners);
                            foreach (Vector3 corner in corners)
                                Assert.That(bounds.Contains((Vector2)hud.transform.InverseTransformPoint(corner)), Is.True,
                                    "The whole focused Retry target must be inside the 320×568 HUD.");
                        }
                        if (name.StartsWith("s00-tutorial-t1-intents", global::System.StringComparison.Ordinal) ||
                            name.StartsWith("s00-tutorial-t4-steady-sway", global::System.StringComparison.Ordinal))
                        {
                            var attack = hud.transform.Find("S00 ORK attack").GetComponent<Button>();
                            var leave = hud.transform.Find("S00 ORK retreat").GetComponent<Button>();
                            var attackRect = (RectTransform)attack.transform;
                            var leaveRect = (RectTransform)leave.transform;
                            float pixelsPerCanvasUnit = width / canvasSize.x;
                            float attackHeight = attackRect.rect.height * attackRect.localScale.y;
                            float leaveHeight = leaveRect.rect.height * leaveRect.localScale.y;
                            bool opening = name.StartsWith("s00-tutorial-t1", global::System.StringComparison.Ordinal);
                            if (opening)
                            {
                                Assert.That(attack.gameObject.activeInHierarchy && leave.gameObject.activeInHierarchy, Is.True);
                                Assert.That(attackHeight * pixelsPerCanvasUnit, Is.GreaterThanOrEqualTo(44f));
                                Assert.That(leaveHeight * pixelsPerCanvasUnit, Is.GreaterThanOrEqualTo(44f));
                                float gap = attackRect.anchoredPosition.y - leaveRect.anchoredPosition.y -
                                    (attackHeight + leaveHeight) * 0.5f;
                                Assert.That(gap * pixelsPerCanvasUnit, Is.GreaterThanOrEqualTo(2f));
                                var corners = new Vector3[4];
                                foreach (var rect in new[] { attackRect, leaveRect })
                                {
                                    rect.GetWorldCorners(corners);
                                    foreach (var corner in corners)
                                        Assert.That(bounds.Contains((Vector2)hud.transform.InverseTransformPoint(corner)), Is.True);
                                }
                            }
                            else
                            {
                                Assert.That(attackRect.rect.height, Is.EqualTo(34f).Within(0.01f));
                                Assert.That(leaveRect.rect.height, Is.EqualTo(34f).Within(0.01f));
                            }
                        }
                        AssertIntentPlatesInFrame(defence, hud, width, height);
                        for (int i = 0; i < defence.IntentMarkers.Count; i++)
                        {
                            if (!defence.IntentMarkers.TryGetPlateRect(i, out _))
                                continue;
                            var label = defence.IntentMarkers.Label(i);
                            float nativeFontPixels = label.fontSize * label.transform.parent.localScale.x *
                                hud.scaleFactor;
                            Assert.That(nativeFontPixels,
                                Is.GreaterThanOrEqualTo(WhitewaterDefenseIntentMarkers.PortraitMinFontPixels - 0.01f),
                                $"Plate {i} is too small at native size in {name}.");
                        }
                    }, overlayCanvas: hud);
                receiveLens(evidenceLens);
            }
            finally
            {
                brain.UpdateMethod = previousUpdateMethod;
                camera.targetTexture = previousTarget;
                camera.rect = previousRect;
                camera.ResetAspect();
                layout.Invoke(defence, new object[] { 960f / 2400f });
                camera.transform.SetPositionAndRotation(previousPosition, previousRotation);
                camera.orthographicSize = previousLens;
                RenderTexture.ReleaseTemporary(portraitTarget);
            }
        }

        private static void AssertLiveBraceCaptionFollowsLocale(WhitewaterDefenseEncounter defence,
            Text popup, WhitewaterPrelude stage, Canvas bridge, Canvas hud)
        {
            string oldLanguage = RpgUiLocalization.Language;
            string english = popup.text;
            Color tint = popup.color;
            Vector2 position = popup.rectTransform.anchoredPosition;
            var popups = (IEnumerable)typeof(WhitewaterDefenseEncounter)
                .GetField("popups", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(defence);
            object record = popups.Cast<object>().Single(item =>
                (Text)item.GetType().GetField("Label").GetValue(item) == popup);
            var birth = record.GetType().GetField("BornAt");
            float bornAt = (float)birth.GetValue(record);
            void AssertNotRestarted()
            {
                Assert.That(popup.gameObject.activeInHierarchy, Is.True);
                Assert.That(popups.Cast<object>().Any(item => ReferenceEquals(item, record)), Is.True);
                Assert.That((float)birth.GetValue(record), Is.EqualTo(bornAt));
                Assert.That(popup.color, Is.EqualTo(tint));
                Assert.That(popup.rectTransform.anchoredPosition, Is.EqualTo(position));
            }
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(popup.text, Is.EqualTo("防住 -1"));
                AssertNotRestarted();
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(popup.text, Is.EqualTo(english));
                AssertNotRestarted();

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                CaptureBridgeBattle(stage, bridge, hud, "s00-tutorial-live-braced-zh");
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                CaptureBridgeBattle(stage, bridge, hud, "s00-tutorial-live-braced-en");
            }
            finally
            {
                RpgUiLocalization.SetLanguage(oldLanguage);
            }
        }

        private static void AssertLiveDamageFollowsReflow(WhitewaterDefenseEncounter defence, Text popup, Button command)
        {
            var layout = typeof(WhitewaterDefenseEncounter).GetMethod("LayoutForViewportAspect",
                BindingFlags.Instance | BindingFlags.NonPublic);
            var layoutAspect = typeof(WhitewaterDefenseEncounter).GetField("layoutAspect",
                BindingFlags.Instance | BindingFlags.NonPublic);
            float originalAspect = (float)layoutAspect.GetValue(defence);
            var hero = typeof(WhitewaterDefenseEncounter).GetField("heroCard",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(defence);
            var home = hero.GetType().GetField("Home");
            string text = popup.text;
            Color tint = popup.color;
            bool commandActive = command.gameObject.activeSelf;
            bool commandInteractable = command.IsInteractable();
            try
            {
                layout.Invoke(defence, new object[] { 16f / 10f });
                Vector2 oldHome = (Vector2)home.GetValue(hero);
                Vector2 oldPopup = popup.rectTransform.anchoredPosition;
                Vector2 oldCommand = ((RectTransform)command.transform).anchoredPosition;
                layout.Invoke(defence, new object[] { 16f / 9f });
                Vector2 movedHome = (Vector2)home.GetValue(hero);
                Vector2 cardDelta = movedHome - oldHome;
                Assert.That(cardDelta.y, Is.EqualTo(30f).Within(0.1f));
                Vector2 movedPopup = popup.rectTransform.anchoredPosition;
                Assert.That(Vector2.Distance(movedPopup - oldPopup, cardDelta), Is.LessThan(0.1f),
                    "Active damage follows the HP card in the same layout call before the next animation tick.");
                // Landscape: the hero card is as tall as the command panel and
                // the damage rises inside it, above the name line (whose top is
                // 27 above the centre) and below the card's top edge.
                float heroHeight = (float)typeof(WhitewaterDefenseEncounter).GetField("heroCardHeight",
                    BindingFlags.Instance | BindingFlags.NonPublic).GetValue(defence);
                Assert.That(heroHeight, Is.GreaterThanOrEqualTo(100f));
                Assert.That(movedPopup.y - movedHome.y,
                    Is.GreaterThanOrEqualTo(30f).And.LessThanOrEqualTo(heroHeight * 0.5f));
                Assert.That(((RectTransform)command.transform).anchoredPosition.y - oldCommand.y,
                    Is.EqualTo(30f).Within(0.1f));
                Assert.That(popup.text, Is.EqualTo(text));
                Assert.That(popup.color, Is.EqualTo(tint));
                Assert.That(command.gameObject.activeSelf, Is.EqualTo(commandActive));
                Assert.That(command.IsInteractable(), Is.EqualTo(commandInteractable));
            }
            finally
            {
                layout.Invoke(defence, new object[] { originalAspect });
            }
        }

        // Every live plate shows exactly its spearman's card intent; a down
        // spearman (or a hidden card) has none.
        private static void AssertIntentPlatesMatchCards(WhitewaterDefenseEncounter defence, Canvas hud)
        {
            defence.RefreshIntentMarkers();
            for (int i = 0; i < 3; i++)
            {
                Transform card = hud.transform.Find("S00 enemy card " + i);
                Text intent = card.Find("S00 enemy card " + i + " intent").GetComponent<Text>();
                bool down = intent.text == RpgUiLocalization.Get("s00.tutorial.intent.down");
                bool shown = defence.IntentMarkers.TryGetPlateRect(i, out _);
                Assert.That(shown, Is.EqualTo(card.gameObject.activeSelf && !down),
                    $"Spearman {i + 1} has a plate exactly while his card shows a live intent ('{intent.text}').");
                if (shown)
                    Assert.That(defence.IntentMarkers.Label(i).text, Is.EqualTo(intent.text),
                        $"Spearman {i + 1}'s plate and card agree.");
            }
        }

        // In the captured frame: plates on no figure, on no other plate, on
        // no HUD panel, and, in the 960x540 frame, below the far railing
        // (72-80 px down, canvas y 198..190).
        private static void AssertIntentPlatesInFrame(WhitewaterDefenseEncounter defence, Canvas hud,
            int width, int height)
        {
            var figures = new Rect[4];
            int figureCount = defence.IntentMarkers.CopyFigureRects(figures);
            var placed = new System.Collections.Generic.List<Rect>();
            for (int i = 0; i < 3; i++)
            {
                if (!defence.IntentMarkers.TryGetPlateRect(i, out Rect plate))
                    continue;
                for (int f = 0; f < figureCount; f++)
                    Assert.That(plate.Overlaps(figures[f]), Is.False,
                        $"Plate {i} covers a figure in the {width}x{height} frame ({plate}, {figures[f]}).");
                foreach (Rect other in placed)
                    Assert.That(plate.Overlaps(other), Is.False, $"Plates touch in the {width}x{height} frame.");
                placed.Add(plate);
                if (width == 960 && height == 540)
                    Assert.That(plate.yMax, Is.LessThanOrEqualTo(270f - 82f),
                        $"Plate {i} must stay below the far railing ({plate}).");
                foreach (string part in HudPanelsOverTheWorld)
                {
                    var rect = (RectTransform)hud.transform.Find(part);
                    if (!rect.gameObject.activeSelf)
                        continue;
                    Vector2 size = Vector2.Scale(rect.sizeDelta, rect.localScale);
                    var panel = new Rect(rect.anchoredPosition - size * 0.5f, size);
                    Assert.That(plate.Overlaps(panel), Is.False,
                        $"Plate {i} runs under {part} in the {width}x{height} frame ({plate}, {panel}).");
                }
            }
            // The reserved bands never cover a figure on the bridge.
            for (int f = 0; f < figureCount; f++)
                foreach (string band in new[] { "S00 battle top band", "S00 battle bottom band" })
                {
                    var rect = (RectTransform)hud.transform.Find(band);
                    Assert.That(rect, Is.Not.Null, band);
                    var box = new Rect(rect.anchoredPosition - rect.sizeDelta * 0.5f, rect.sizeDelta);
                    Assert.That(figures[f].Overlaps(box), Is.False,
                        $"Figure {f} runs under {band} in the {width}x{height} frame ({figures[f]}, {box}).");
                }
        }

        // Everything the HUD draws edge to edge or as a card, for the
        // checks that plates and figures stay in the open world between.
        private static readonly string[] HudPanelsOverTheWorld =
        {
            "S00 bridgehead objective", "S00 enemy card 0", "S00 enemy card 1", "S00 enemy card 2",
            "S00 hero health", "S00 battle command bar", "S00 battle top band", "S00 battle bottom band",
        };

        /// <summary>
        /// The shared capture frames the 320x180 view; a portrait battle
        /// fills the screen instead (RpgCameraRig with the pixel camera on).
        /// Frame the capture the way the player's portrait screen does: the
        /// battle's own focus shift and the largest whole zoom that keeps
        /// its content width.
        /// </summary>
        private static void FramePortraitBattleCapture(RpgStageWorld world, int width, int height)
        {
            int content = world.PortraitBattleContentWidth;
            Assert.That(content, Is.EqualTo(WhitewaterDefenseEncounter.PortraitBattleContentWidth),
                "A portrait battle frames the world for the fight, not the 320x180 view.");
            world.SnapCameraToFocus();
            int zoom = Mathf.Max(1, Mathf.Min(width / content, height / RpgCameraRig.ReferenceHeight));
            world.WorldCamera.orthographicSize = height / (2f * RpgCameraRig.PixelsPerUnit * zoom);
        }

        private static void AssertPortraitBattleFraming(WhitewaterDefenseEncounter defence, RpgStageWorld world,
            Canvas hud, int width, int height)
        {
            Camera camera = world.WorldCamera;
            // 960 px wide shows 240 art pixels: every world pixel is 4x4.
            Assert.That(camera.orthographicSize * 2f * RpgCameraRig.PixelsPerUnit,
                Is.LessThanOrEqualTo(height / 4f + 0.01f), $"The {width}x{height} battle must draw the world at 4x.");
            // The view stays on the map, so the live rig (which clamps to the
            // map) frames the same spot as this capture.
            Tilemap ground = world.GroundTilemap;
            Vector3 mapMin = ground.CellToWorld(Vector3Int.zero);
            Vector3 mapMax = ground.CellToWorld(new Vector3Int(world.Map.Width, world.Map.Height, 0));
            Vector3 eye = camera.transform.position;
            float halfHeight = camera.orthographicSize;
            float halfWidth = halfHeight * width / height;
            Assert.That(eye.x - halfWidth, Is.GreaterThanOrEqualTo(mapMin.x + 0.12f), "Portrait view leaves the map (left).");
            Assert.That(eye.x + halfWidth, Is.LessThanOrEqualTo(mapMax.x - 0.12f), "Portrait view leaves the map (right).");
            Assert.That(eye.y - halfHeight, Is.GreaterThanOrEqualTo(mapMin.y + 0.12f), "Portrait view leaves the map (bottom).");
            Assert.That(eye.y + halfHeight, Is.LessThanOrEqualTo(mapMax.y - 0.12f), "Portrait view leaves the map (top).");

            // Every figure is whole on screen and clear of the HUD.
            Vector2 canvasSize = RpgUiTheme.LogicalCanvasSize((float)width / height);
            var frame = new Rect(-canvasSize * 0.5f, canvasSize);
            var figures = new Rect[4];
            int figureCount = defence.IntentMarkers.CopyFigureRects(figures);
            Assert.That(figureCount, Is.GreaterThanOrEqualTo(1), "The portrait battle shows the player.");
            for (int f = 0; f < figureCount; f++)
            {
                Rect figure = figures[f];
                Assert.That(figure.xMin >= frame.xMin + 8f && figure.xMax <= frame.xMax - 8f &&
                    figure.yMin >= frame.yMin && figure.yMax <= frame.yMax, Is.True,
                    $"Figure {f} leaves the {width}x{height} frame ({figure}).");
                foreach (string part in HudPanelsOverTheWorld)
                {
                    var rect = (RectTransform)hud.transform.Find(part);
                    if (!rect.gameObject.activeSelf)
                        continue;
                    Vector2 size = Vector2.Scale(rect.sizeDelta, rect.localScale);
                    var panel = new Rect(rect.anchoredPosition - size * 0.5f, size);
                    Assert.That(figure.Overlaps(panel), Is.False,
                        $"Figure {f} runs under {part} in the {width}x{height} frame ({figure}, {panel}).");
                }
            }
        }

        private static void CaptureBridgeBattle(WhitewaterPrelude stage, Canvas bridge, Canvas hud, string name,
            int width = 960, int height = 540, System.Action observeCapture = null)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            // The duel plays on the tile-map crossing: capture the world
            // camera with the HUD, as the player sees it, not the culled
            // stage canvas over black.
            if (stage != null && stage.CrossingWorld != null && stage.CrossingWorld.Presents(bridge))
            {
                // The capture is 16:9; lay the HUD out for that frame, not
                // for the test runner's window (LateUpdate restores it).
                var defence = hud.GetComponentInParent<WhitewaterDefenseEncounter>();
                typeof(WhitewaterDefenseEncounter).GetMethod("LayoutForViewportAspect",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    ?.Invoke(defence, new object[] { (float)width / height });
                // The plates follow the capture camera's framing.
                RpgStageWorld world = stage.CrossingWorld;
                RpgFrameCapture.CaptureWorldWithCanvas(world, hud, name, width, height, (w, h) =>
                {
                    bool portrait = h > w;
                    if (portrait)
                        FramePortraitBattleCapture(world, w, h);
                    else
                    {
                        // Landscape keeps the normal follow framing.
                        Assert.That(world.PortraitBattleContentWidth, Is.Zero);
                        Assert.That(world.CameraRig.FramingBias, Is.EqualTo(Vector2.zero));
                    }
                    defence.RefreshIntentMarkers();
                    AssertIntentPlatesInFrame(defence, hud, w, h);
                    if (portrait)
                        AssertPortraitBattleFraming(defence, world, hud, w, h);
                    observeCapture?.Invoke();
                });
                return;
            }

            const int fallbackWidth = 960;
            const int fallbackHeight = 540;
            var cameraObject = new GameObject("S00 bridge battle evidence", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.cullingMask = (1 << bridge.gameObject.layer) | (1 << hud.gameObject.layer);
            var target = RenderTexture.GetTemporary(fallbackWidth, fallbackHeight, 24);
            var oldTarget = RenderTexture.active;
            var frame = new Texture2D(fallbackWidth, fallbackHeight, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                foreach (Canvas canvas in new[] { bridge, hud })
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                }
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, fallbackWidth, fallbackHeight), 0, 0);
                frame.Apply();
                Assert.That(frame.GetPixels32().Where((_, index) => index % 173 == 0)
                    .Distinct().Take(7).Count(), Is.EqualTo(7), "The live bridge capture must render.");
                const string folder = "artifacts/p0/story";
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), frame.EncodeToPNG());
            }
            finally
            {
                foreach (Canvas canvas in new[] { bridge, hud })
                {
                    canvas.worldCamera = null;
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                camera.targetTexture = null;
                RenderTexture.active = oldTarget;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(frame);
                Object.Destroy(cameraObject);
            }
        }

        // Rebinding does not move a character or change locale. The station
        // hint must still refresh on the NEXT real input frame, then return
        // to the original caption once the binding is restored. This runs
        // within the existing S00 gameplay test; no fake rescue or ORK turn.
        private static IEnumerator AssertStationCueTracksLiveRebind(WhitewaterPrelude stage)
        {
            var actionAsset = Resources.Load<InputActionAsset>("Input/RpgControls");
            Assert.That(actionAsset, Is.Not.Null);
            InputAction ring = actionAsset.FindActionMap("Gameplay", true)
                .FindAction("Ring", true);
            int keyIndex = -1;
            for (int i = 0; i < ring.bindings.Count; i++)
                if (ring.bindings[i].path == "<Keyboard>/e")
                {
                    keyIndex = i;
                    break;
                }
            Assert.That(keyIndex, Is.GreaterThanOrEqualTo(0));
            string originalOverride = ring.bindings[keyIndex].overridePath;
            string originalText = stage.CurrentInstructions;
            int phase = stage.Phase;
            try
            {
                ring.ApplyBindingOverride(keyIndex, "<Keyboard>/h");
                string activeKey = RpgInputAdapter.GameplayKeyboardInteractionLabel();
                Assert.That(activeKey, Is.Not.Empty);
                yield return null;
                Assert.That(stage.CurrentInstructions,
                    Does.Contain(activeKey + " / Pad"),
                    "Rebinding Gameplay/Ring must update the already-visible station cue.");
                Assert.That(stage.CurrentInstructions, Is.Not.EqualTo(originalText),
                    "A reachable station cannot leave its old input label cached.");
                Assert.That(stage.Phase, Is.EqualTo(phase),
                    "A binding change is not an earned interaction.");
            }
            finally
            {
                if (originalOverride == null)
                    ring.RemoveBindingOverride(keyIndex);
                else
                    ring.ApplyBindingOverride(keyIndex, originalOverride);
            }
            yield return null;
            Assert.That(stage.CurrentInstructions, Is.EqualTo(originalText),
                "Restoring the original binding must also restore the station cue.");
            Assert.That(stage.Phase, Is.EqualTo(phase));
        }

        // Real keyboard movement and Ring presses through the shipping Input
        // System: standing above the bridge's visible marker must not count
        // as taking a post, spotting troops, or holding Shen Li's cable.
        private static IEnumerator AssertBridgeStationNeedsVisibleContact(
            InputTestFixture input, Keyboard keys, WhitewaterPrelude stage,
            System.Func<WhitewaterPrelude, bool> canUse, int phase)
        {
            Assert.That(canUse(stage), Is.True,
                "The player must first be horizontally in reach of the real station.");
            input.Press(keys.wKey);
            float deadline = Time.realtimeSinceStartup + 3f;
            while (stage.WalkerPosition.y < 38f && Time.realtimeSinceStartup < deadline)
                yield return null;
            input.Release(keys.wKey);
            yield return null;
            Assert.That(stage.WalkerPosition.y, Is.GreaterThan(35f),
                "The player must actually move outside the station's visible vertical reach.");
            Assert.That(canUse(stage), Is.False,
                "The old loose station radius gave interaction credit off the bridge.");
            Assert.That(stage.CurrentInstructions, Does.Contain(
                phase == 15 ? "Return" : "Reach"),
                "Walking off the amber marker must restore the phase-correct approach cue.");
            input.Press(keys.eKey);
            yield return null;
            input.Release(keys.eKey);
            yield return null;
            Assert.That(stage.Phase, Is.EqualTo(phase),
                "A real off-bridge interaction press cannot advance S00 or award a false warning.");
            Assert.That(stage.CurrentInstructions, Does.Contain(
                phase == 14 ? "amber lookout" : phase == 15 ? "amber cable post" : "amber bridge post"),
                "A rejected real E press must identify the correct reachable marker.");
            Assert.That(stage.CurrentInstructions, Does.Contain("left stick"),
                "The rejected action must still explain the playable movement control.");
            // Both languages must offer a reachable action instead of a
            // silent miss; localization cannot advance the phase on its own.
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            input.Press(keys.eKey);
            yield return null;
            input.Release(keys.eKey);
            yield return null;
            Assert.That(stage.Phase, Is.EqualTo(phase));
            Assert.That(stage.CurrentInstructions, Does.Contain(
                phase == 14 ? "瞭望点" : phase == 15 ? "缆桩" : "桥头守位"));
            Assert.That(stage.CurrentInstructions, Does.Contain("左摇杆"));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            input.Press(keys.sKey);
            deadline = Time.realtimeSinceStartup + 3f;
            while (stage.WalkerPosition.y > 9f && Time.realtimeSinceStartup < deadline)
                yield return null;
            input.Release(keys.sKey);
            yield return null;
            Assert.That(stage.WalkerPosition.y, Is.LessThanOrEqualTo(12f));
            Assert.That(canUse(stage), Is.True,
                "Returning to the same visible marker must restore the earned interaction.");
            Assert.That(stage.Phase, Is.EqualTo(phase),
                "Proximity feedback cannot grant the post, warning or cable hold.");
            Assert.That(stage.CurrentInstructions, Does.Contain("At "),
                "Returning into real station reach must switch to a ready-to-interact cue.");
            Assert.That(stage.CurrentInstructions, Does.Contain("press "),
                "A ready station must tell the player which input to use before pressing it.");
        }

        // On a replay the way back and the skip share the real top-right
        // corner of the screen (landscape) and never cover each other; both
        // speak the live language. Portrait keeps the way back at the foot
        // of its column and the skip in the corner.
        private static void CaptureReplayCornerControls(WhitewaterPrelude stage, string language)
        {
            // The live UI skin frames buttons and cards within 0.15 s of a
            // scene opening; apply it now so the frames show what a player
            // sees, not the bare panels of the first frame.
            RpgLiveUiArtSkinOverhaul.SkinActiveSceneUi();
            Button exit = FindButton(stage, "S00 return to Bootstrap");
            Button skip = FindButton(stage, "S00 skip completed prologue");
            Text exitText = exit.GetComponentInChildren<Text>(true);
            Text skipText = skip.GetComponentInChildren<Text>(true);
            bool chinese = language == "zh";
            Assert.That(exitText.text, Is.EqualTo(chinese ? "返回入口" : "Back to entry"),
                "The way back follows the live language like the skip beside it.");
            Assert.That(skipText.text, Is.EqualTo(chinese ? "跳到临潮纪念日" : "Skip to Memorial Day"));
            var canvas = (RectTransform)stage.transform.Find("S00 Whitewater playable canvas");
            Assert.That(canvas, Is.Not.Null);
            foreach (var shape in new[]
            {
                (Width: 960, Height: 540, Name: "16x9"), (Width: 1280, Height: 540, Name: "21x9"),
                (Width: 960, Height: 720, Name: "4x3"), (Width: 960, Height: 2400, Name: "portrait"),
            })
            {
                float aspect = (float)shape.Width / shape.Height;
                stage.LayoutForAspect(aspect);
                Vector2 half = 0.5f * RpgUiTheme.LogicalCanvasSize(aspect);
                Rect exitRect = CenteredRect((RectTransform)exit.transform, half);
                Rect skipRect = CenteredRect((RectTransform)skip.transform, half);
                Assert.That(exitRect.Overlaps(skipRect), Is.False,
                    "The replay skip must not cover the way back: " + shape.Name);
                foreach (Rect r in new[] { exitRect, skipRect })
                    Assert.That(r.xMin >= -half.x && r.xMax <= half.x &&
                        r.yMin >= -half.y && r.yMax <= half.y, Is.True,
                        "Corner controls stay on screen: " + shape.Name);
                Assert.That(half.x - skipRect.xMax, Is.InRange(6f, 16f), shape.Name);
                Assert.That(exitRect.yMin - skipRect.yMax, Is.InRange(4f, 16f),
                    "The skip stands right under the way back: " + shape.Name);
                // One frame on the chapter card: its fill stays inside its border.
                var card = (RectTransform)canvas.Find("S00 chapter card");
                var cardFill = (RectTransform)card.Find("S00 chapter card fill");
                Assert.That(cardFill.sizeDelta.x < card.sizeDelta.x && cardFill.sizeDelta.y < card.sizeDelta.y,
                    Is.True, "The chapter card fill keeps inside its border: " + shape.Name);
                // On a phone every line here reads at 30pt (10px at 320x800).
                int expected = WhitewaterPrelude.NarrowPortrait(aspect) ? WhitewaterPrelude.NarrowPortraitTextSize : 0;
                if (expected > 0)
                {
                    Assert.That(exitText.fontSize, Is.EqualTo(expected), shape.Name);
                    Assert.That(skipText.fontSize, Is.EqualTo(expected), shape.Name);
                    Assert.That(stage.Pager.PageText.fontSize, Is.EqualTo(expected),
                        "The dialogue body reads at 30pt on a phone.");
                    Button next = stage.Pager.NextButton;
                    if (next != null && next.gameObject.activeInHierarchy)
                    {
                        // The page-turn control shows its "▼ 1/5", not an
                        // empty bar: a truncated 30pt line draws nothing.
                        Text nextText = next.GetComponentInChildren<Text>(true);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(nextText.fontSize, Is.EqualTo(expected), shape.Name);
                        Assert.That(nextText.cachedTextGenerator.characterCountVisible, Is.GreaterThan(0),
                            "The next control draws its label on a phone: " + shape.Name);
                    }
                }
                else
                {
                    Assert.That(exitText.fontSize, Is.EqualTo(14), shape.Name);
                    Assert.That(stage.Pager.PageText.fontSize, Is.EqualTo(18), shape.Name);
                }
                Assert.That(half.x - exitRect.xMax, Is.InRange(6f, 16f),
                    "The way back keeps to the right edge: " + shape.Name);
                Assert.That(half.y - exitRect.yMax, Is.InRange(5f, 16f),
                    "The way back keeps to the top edge: " + shape.Name);
                // Deliberately capture the same focused state in both languages,
                // since the old ornament covered the first glyph on the next button.
                Button pageTurn = stage.Pager.NextButton;
                Assert.That(pageTurn.gameObject.activeInHierarchy, Is.True, shape.Name);
                EventSystem current = EventSystem.current;
                Assert.That(current, Is.Not.Null);
                current.SetSelectedGameObject(null);
                current.SetSelectedGameObject(pageTurn.gameObject);
                Assert.That(current.currentSelectedGameObject, Is.SameAs(pageTurn.gameObject));
                Image rim = pageTurn.transform.Find(RpgLiveUiArtSkinOverhaul.FocusGlowName).GetComponent<Image>();
                Image cursor = pageTurn.transform.Find(RpgLiveUiArtSkinOverhaul.FocusCursorName).GetComponent<Image>();
                Assert.That(rim.enabled && !rim.raycastTarget, Is.True, shape.Name);
                Assert.That(cursor.enabled, Is.False, "The focus chevron must not cover the next-page arrow.");
                Text pageLabel = pageTurn.GetComponentInChildren<Text>(true);
                Assert.That(pageLabel.text, Does.StartWith("▼ "), shape.Name);
                RpgFrameCapture.CaptureWhitewaterAt(stage,
                    "s00-replay-corner-controls-" + language + "-" + shape.Name, shape.Width, shape.Height);
            }

            stage.LayoutForAspect(0f);
        }

        private static void CapturePhoneRollCallAnswers(WhitewaterPrelude stage, string language)
        {
            bool chinese = language == "zh";
            var canvas = (RectTransform)stage.transform.Find("S00 Whitewater playable canvas");
            Assert.That(canvas, Is.Not.Null);

            // Read the roll call through to its answers on a phone: the
            // body, the nameplate, the hint and the three answers all at
            // 30pt, the answers in their column above the dialogue box.
            stage.LayoutForAspect(320f / 800f);
            for (int i = 0; i < 24 && stage.Pager.IsReading; i++)
                stage.Pager.Continue();
            stage.Pager.RevealPage();
            Canvas.ForceUpdateCanvases();
            Assert.That(stage.Pager.IsReading, Is.False, "The roll call reads through to its answers.");
            Button[] rollCallButtons = Enumerable.Range(0, 3)
                .Select(i => FindButton(stage, "S00 choice " + i)).ToArray();
            Button[] answers = rollCallButtons
                .Where(button => button.gameObject.activeInHierarchy).ToArray();
            Assert.That(answers.Length, Is.GreaterThanOrEqualTo(2), "The roll call offers its answers.");
            var box = (RectTransform)canvas.Find("S00 dialogue box");
            Assert.That(box, Is.Not.Null);
            Vector2 phoneHalf = 0.5f * RpgUiTheme.LogicalCanvasSize(320f / 800f);
            Rect boxRect = CenteredRect(box, phoneHalf);
            string[] choiceKeys =
            {
                "s00.rollcall.choice.here", "s00.rollcall.choice.nut", "s00.rollcall.choice.second_call"
            };
            foreach (Button answer in answers)
            {
                int choiceIndex = System.Array.IndexOf(rollCallButtons, answer);
                Assert.That(choiceIndex, Is.InRange(0, choiceKeys.Length - 1));
                Text answerText = answer.GetComponentInChildren<Text>(true);
                Assert.That(answerText.text, Is.EqualTo(RpgUiLocalization.Get(choiceKeys[choiceIndex],
                    chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English)));
                Assert.That(answerText.fontSize, Is.EqualTo(WhitewaterPrelude.NarrowPortraitTextSize));
                Assert.That(CenteredRect((RectTransform)answer.transform, phoneHalf).Overlaps(boxRect), Is.False,
                    "An answer never covers the dialogue box on a phone.");
            }
            Assert.That(stage.Pager.PageText.fontSize, Is.EqualTo(WhitewaterPrelude.NarrowPortraitTextSize));
            Assert.That(stage.Pager.PageText.text, Does.Contain(chinese ? "名字" : "name."));
            RpgFrameCapture.CaptureWhitewaterAt(stage, "s00-phone-roll-call-answers-" + language, 960, 2400);
            stage.LayoutForAspect(0f);
        }

        // A control's rect in canvas units, measured from the canvas centre
        // for a canvas of the given half size, whatever its anchors.
        private static Rect CenteredRect(RectTransform rect, Vector2 half)
        {
            var anchor = new Vector2(
                Mathf.Lerp(-half.x, half.x, rect.anchorMin.x),
                Mathf.Lerp(-half.y, half.y, rect.anchorMin.y));
            Vector2 center = anchor + rect.anchoredPosition +
                Vector2.Scale(new Vector2(0.5f, 0.5f) - rect.pivot, rect.sizeDelta);
            return new Rect(center - 0.5f * rect.sizeDelta, rect.sizeDelta);
        }

        private static Button FindButton(WhitewaterPrelude stage, string name)
        {
            return stage.GetComponentsInChildren<Button>(true)
                .Single(button => button.gameObject.name == name);
        }

        private static void ClickChoice(WhitewaterPrelude stage, int index)
        {
            FindButton(stage, "S00 choice " + index).onClick.Invoke();
        }
    }
}
