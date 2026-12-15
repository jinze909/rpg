#if RPG_TEST_PROFILE && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    internal sealed class RpgPortraitSmoke : MonoBehaviour
    {
        private const int Width = 320;
        private const int Height = 800;
        private string screenshot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-rpg-portrait-hud");
            if (index < 0 || index + 1 >= args.Length)
                return;

            Application.runInBackground = true;
            Screen.SetResolution(Width, Height, FullScreenMode.Windowed);
            var root = new GameObject("EchoWell portrait regression");
            DontDestroyOnLoad(root);
            root.AddComponent<RpgPortraitSmoke>().screenshot = args[index + 1];
        }

        private IEnumerator Start()
        {
            yield return WaitFor(() => Screen.width == Width && Screen.height == Height);
            if (Screen.width != Width || Screen.height != Height)
            {
                Fail($"Expected {Width}x{Height}, got {Screen.width}x{Screen.height}.");
                yield break;
            }
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            var atmosphere = RpgTitleScreenAtmosphereDirector.Instance;
            yield return WaitFor(() => atmosphere != null && atmosphere.IsAtmosphereActive);
            if (GameObject.Find("Enter EchoWell button") != null ||
                GameObject.Find("EchoWell formation toggle") != null)
            {
                Fail("The title must not show the developer trial or formation controls.");
                yield break;
            }
            var storyButton = GameObject.Find("S00 Whitewater prologue button");
            var entryCanvas = storyButton != null ? storyButton.GetComponentInParent<Canvas>() : null;
            if (atmosphere == null || !atmosphere.IsAtmosphereActive ||
                atmosphere.ActiveMoteCount <= 0 || entryCanvas == null ||
                atmosphere.AtmosphereCanvas.sortingOrder >= entryCanvas.sortingOrder ||
                atmosphere.AtmosphereCanvas.GetComponent<UnityEngine.UI.GraphicRaycaster>() != null)
            {
                Fail("The title atmosphere must be visible behind the real menu and not block it.");
                yield break;
            }
            var backdrop = GameObject.Find("EchoWell entry backdrop")?.GetComponent<Canvas>();
            if (backdrop == null || backdrop.sortingOrder >= atmosphere.AtmosphereCanvas.sortingOrder)
            {
                Fail("The opaque backdrop must not cover the title atmosphere.");
                yield break;
            }
            // A correct object/layer can still be completely covered. Compare
            // the actual pixels in the glow band, outside the menu and boat.
            atmosphere.AtmosphereCanvas.enabled = false;
            yield return new WaitForEndOfFrame();
            float unlitRed = SampleTitleSkyRed();
            atmosphere.AtmosphereCanvas.enabled = true;
            yield return new WaitForEndOfFrame();
            if (SampleTitleSkyRed() <= unlitRed + 0.01f)
            {
                Fail("The visible title sky did not receive the new atmosphere layer.");
                yield break;
            }
            if (!HasReadableTitleControls(storyButton))
            {
                Fail("The story action must stay in bounds, have a tall touch target, and win the UI raycast.");
                yield break;
            }
            Debug.Log("RPG_PORTRAIT_TITLE_CONTROLS_VALIDATED");
            Capture(Path.ChangeExtension(screenshot, "title.png"));
            // Developer entry (the launcher passes -rpg-dev-trial); no title control.
            if (!RpgDevTrialEntry.DevTrialEntryEnabled)
            {
                Fail("The portrait regression must be launched with " + RpgDevTrialEntry.DevTrialArgument + ".");
                yield break;
            }
            yield return FindFirstObjectByType<RpgTitleEntrance>().OpenTrial();
            // Verify the real scene-load event and rendered banner, not a
            // manually triggered overlay or the exploration title elsewhere.
            var arrival = FindFirstObjectByType<RpgLiveSceneTransitionCurtainAndAreaCrestOverhaul>();
            string expectedTitle = RpgUiLocalization.Get("hud.title");
            yield return WaitFor(() => arrival != null && arrival.PlaqueAlpha >= 0.9f);
            var plaque = GameObject.Find("AreaArrivalPlaque");
            var label = plaque == null ? null : plaque.GetComponentInChildren<UnityEngine.UI.Text>();
            if (GameObject.Find("ArrivalBannerPanel") != null)
            {
                Fail("The older area banner must not draw a second EchoWell arrival title.");
                yield break;
            }
            if (arrival == null || arrival.PlaqueAlpha < 0.9f ||
                arrival.CurrentAreaLabel != expectedTitle || label == null ||
                label.text != expectedTitle || label.font == null ||
                !FitScreen(label.rectTransform, out _))
            {
                Fail("The actual EchoWell arrival plaque must show the localized title inside the portrait viewport.");
                yield break;
            }
            yield return new WaitForEndOfFrame();
            Capture(Path.ChangeExtension(screenshot, "arrival.png"));
            Debug.Log("RPG_PORTRAIT_ARRIVAL_PLAQUE_VALIDATED");

            string arrivalLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                yield return new WaitForEndOfFrame();
                // Keep the exact frame even if the plaque kept its previous locale.
                Capture(Path.ChangeExtension(screenshot, "arrival-zh.png"));
                string chineseTitle = RpgUiLocalization.Get("hud.title");
                if (arrival.PlaqueAlpha < 0.9f || chineseTitle == expectedTitle ||
                    arrival.CurrentAreaLabel != chineseTitle || label.text != chineseTitle ||
                    label.font == null || !label.font.HasCharacter('声') ||
                    !FitScreen(label.rectTransform, out _))
                {
                    Fail("Switching to Chinese must update the already-visible arrival plaque without restarting it.");
                    yield break;
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(arrivalLanguage);
            }
            if (arrival.CurrentAreaLabel != expectedTitle || label.text != expectedTitle)
            {
                Fail("The still-visible arrival plaque must restore its original language.");
                yield break;
            }
            Debug.Log("RPG_PORTRAIT_ARRIVAL_PLAQUE_LIVE_LOCALE_VALIDATED");

            yield return WaitFor(() => FindFirstObjectByType<OrkPartyBridge>()?.IsReady == true &&
                FindFirstObjectByType<EchoWellTrial>()?.IsReady == true);
            var trial = FindFirstObjectByType<EchoWellTrial>();
            var party = FindFirstObjectByType<OrkPartyBridge>();
            if (trial == null || !trial.IsReady || party == null || !party.IsReady)
            {
                Fail("The trial party did not initialize.");
                yield break;
            }
            yield return null;
            if (atmosphere.IsAtmosphereActive)
            {
                Fail("The title atmosphere leaked into the actual trial.");
                yield break;
            }
            Debug.Log("RPG_TITLE_ATMOSPHERE_VALIDATED");
            if (!CanHitBackButton())
            {
                Fail("The exploration Back button is outside the viewport or blocked.");
                yield break;
            }
            if (!ControlsAreNearTrialImage())
            {
                Fail("The exploration commands are too far below the windowboxed trial.");
                yield break;
            }
            var prompt = RpgInteractPromptBubbleDirector.Instance;
            if (prompt == null || prompt.IsPromptVisible)
            {
                Fail("The bell prompt must not be shown from the spawn point.");
                yield break;
            }
            var ring = GameObject.Find("EchoWell Ring button")?.GetComponent<UnityEngine.UI.Button>();
            var back = GameObject.Find("EchoWell Back button");
            var events = EventSystem.current;
            if (ring == null || back == null || events == null)
            {
                Fail("Visible portrait navigation targets are missing.");
                yield break;
            }
            // Ring is deliberately disabled until the player reaches the
            // bell. Exercise the real eligibility rule instead of forcing
            // focus onto a disabled button or bypassing the control.
            trial.PlayerActor.GetComponent<Rigidbody2D>().position = trial.BellPosition + Vector2.up * 0.35f;
            Physics2D.SyncTransforms();
            trial.ApplyInput(Vector2.zero, false, false, false, false, false);
            yield return WaitFor(() => ring.IsInteractable());
            if (!ring.IsInteractable())
            {
                Fail("The Ring action did not become available at the bell.");
                yield break;
            }
            if (!HasReadableExplorationActions() || !CanHitButton(ring) || !CanHitBackButton())
            {
                Fail("Portrait exploration commands must fit below the map and have readable, reachable touch targets.");
                yield break;
            }
            yield return new WaitForEndOfFrame();
            // Retain the exact presented frame even if the independent gate fails.
            Capture(Path.ChangeExtension(screenshot, "context-hint.png"));
            if (!HasReadablePortraitContextHint(trial.TrialCamera, out string contextFailure))
            {
                Fail("The portrait bell hint does not preserve readable text below the world and above the commands: " +
                    contextFailure);
                yield break;
            }
            Debug.Log("RPG_PORTRAIT_CONTEXT_HINT_VALIDATED");

            // Exercise the shipped locale switch on the exact same live
            // bell pose, then restore the original setting for the rest.
            string originalLanguage = RpgUiLocalization.Language;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                yield return null;
                yield return new WaitForEndOfFrame();
                Capture(Path.ChangeExtension(screenshot, "context-hint-zh.png"));
                if (!HasReadablePortraitContextHint(trial.TrialCamera, out string zhFailure, true) ||
                    !HasReadableExplorationActions() || !CanHitButton(ring) || !CanHitBackButton())
                {
                    Fail("Chinese portrait bell hint or shared action targets regressed: " + zhFailure);
                    yield break;
                }
                Debug.Log("RPG_PORTRAIT_CONTEXT_HINT_ZH_VALIDATED");
            }
            finally
            {
                RpgUiLocalization.SetLanguage(originalLanguage);
            }
            yield return null;
            yield return new WaitForEndOfFrame();
            if (!HasReadablePortraitContextHint(trial.TrialCamera, out string restoredHintFailure))
            {
                Fail("The portrait bell hint did not recover after restoring English: " + restoredHintFailure);
                yield break;
            }
            Debug.Log("RPG_PORTRAIT_EXPLORATION_TARGETS_VALIDATED");
            var ringRect = (RectTransform)ring.transform;
            events.SetSelectedGameObject(ring.gameObject);
            // The cursor can already be visible at a previously selected button.
            // Measure the start only after it reaches Ring, not on the first visible frame.
            yield return WaitFor(() => CursorAtButton(ringRect, out _));
            yield return new WaitForEndOfFrame();
            if (!CursorAtButton(ringRect, out Vector2 ringPointer))
            {
                Fail("The portrait focus cursor did not reach Ring. " +
                    DescribeCursor(events, ringRect, ringPointer));
                yield break;
            }
            var backRect = (RectTransform)back.transform;
            events.SetSelectedGameObject(back);
            yield return WaitFor(() => CursorHasReachedBack(backRect, ringPointer.x));
            yield return new WaitForEndOfFrame();
            if (!CursorHasReachedBack(backRect, ringPointer.x))
            {
                TryReadVisibleCursor(out Vector2 backPointer);
                Fail("The portrait focus cursor did not settle next to the selected Back button. " +
                    $"Ring pointer: {ringPointer}. " + DescribeCursor(events, backRect, backPointer));
                yield break;
            }
            if (!prompt.IsPromptVisible || prompt.CurrentKind != InteractPromptKind.RingBell ||
                string.IsNullOrEmpty(prompt.CurrentLabel))
            {
                Fail("The real bell did not show its localized overhead prompt when in reach.");
                yield break;
            }
            var shadows = FindFirstObjectByType<RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul>();
            yield return WaitFor(() => shadows != null && shadows.IsExplorationActive);
            if (shadows == null || !shadows.IsExplorationActive || shadows.CloudCount !=
                RpgLiveSkyCloudShadowsAndCoastalDriftOverhaul.CloudShadowCount)
            {
                Fail("Cloud shadows did not activate during actual EchoWell exploration.");
                yield break;
            }
            yield return new WaitForEndOfFrame();
            if (!TryRecordNativeWorldProjection(trial.TrialCamera, "exploration"))
            {
                Fail("The actual portrait exploration camera has no valid screen projection.");
                yield break;
            }
            Capture(Path.ChangeExtension(screenshot, "explore.png"));
            events.SetSelectedGameObject(null);

            // Exercise automatic detection with the actual trial leader and
            // authored floor. Do not call SpawnRipple or add a fake puddle.
            var body = trial.PlayerActor.GetComponent<Rigidbody2D>();
            var ripple = FindFirstObjectByType<RpgLiveFootstepWaterRippleOverhaul>();
            var stepMover = FindFirstObjectByType<PartyMovement2D>();
            var puddle = new Vector2(-1.5f, 1f);
            if (body == null || ripple == null || stepMover == null ||
                stepMover.gameObject.scene != trial.gameObject.scene || party.Leader != body.transform)
            {
                Fail("The actual player body is not bound to the native water-ripple probe.");
                yield break;
            }
            body.position = puddle + new Vector2(-0.9f, 0.18f);
            Physics2D.SyncTransforms();
            trial.ApplyInput(Vector2.zero, false, false, false, false, false);
            // Wait for actor and wet bounds discovery, independently of the
            // order in which the live components were initialized.
            yield return new WaitForSecondsRealtime(0.55f);
            ripple.ClearActiveRipples();
            body.position = puddle + new Vector2(0f, 0.18f);
            Physics2D.SyncTransforms();
            trial.ApplyInput(Vector2.zero, false, false, false, false, false);
            float rippleDeadline = Time.realtimeSinceStartup + 1.25f;
            SpriteRenderer wetPrint = null;
            while (wetPrint == null && Time.realtimeSinceStartup < rippleDeadline)
            {
                wetPrint = FindRenderedFootstep(ripple, puddle);
                if (wetPrint == null)
                    yield return null;
            }
            yield return new WaitForEndOfFrame();
            if (wetPrint == null || !wetPrint.enabled || !wetPrint.isVisible || wetPrint.color.a < 0.15f)
            {
                Fail("The actual wet footstep did not produce a visible ripple at the authored puddle.");
                yield break;
            }
            Capture(Path.ChangeExtension(screenshot, "wet-footstep.png"));
            Debug.Log("RPG_PORTRAIT_WET_FOOTSTEP_VALIDATED");

            body.position = new Vector2(-0.55f, 0f);
            Physics2D.SyncTransforms();
            trial.ApplyInput(Vector2.zero, false, false, false, false, true);
            yield return WaitFor(() => party.BattleInProgress);
            if (!party.BattleInProgress)
            {
                Fail("The gate interaction did not start the ORK encounter.");
                yield break;
            }

            yield return new WaitForEndOfFrame();
            if (prompt.IsPromptVisible)
            {
                Fail("The bell prompt leaked into the ORK encounter.");
                yield break;
            }
            yield return WaitFor(() => !shadows.IsExplorationActive);
            var mover = FindFirstObjectByType<PartyMovement2D>();
            if (mover == null || mover.gameObject.scene != trial.gameObject.scene ||
                !trial.DirectCombatStarted || trial.DirectCombatComplete || shadows.IsExplorationActive)
            {
                Fail("The actual encounter must hide cloud shadows while the scene retains its mover.");
                yield break;
            }
            foreach (var cloud in shadows.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (cloud.enabled)
                {
                    Fail("An exploration cloud renderer remained visible in actual EchoWell combat.");
                    yield break;
                }
            }
            Debug.Log("RPG_CLOUD_SHADOW_COMBAT_HANDOFF_VALIDATED");
            // Capture the real gate handoff before the old arrival hold
            // duration can expire; no gold area plaque should mask combat.
            if (arrival == null || arrival.PlaqueAlpha > 0.001f || arrival.CurtainAlpha > 0.001f)
            {
                Fail("Arrival plaque or curtain remains visible during actual direct EchoWell combat.");
                yield break;
            }
            Debug.Log("RPG_DIRECT_BATTLE_ARRIVAL_CLEARED");
            Debug.Log("RPG_BELL_PROMPT_VALIDATED");
            var readout = GameObject.Find("EchoWell ORK battle readout")
                ?.GetComponent<UnityEngine.UI.Text>();
            if (readout == null || string.IsNullOrEmpty(readout.text) ||
                !FitScreen(readout.rectTransform, out _) || !CanHitBackButton())
            {
                Fail("The battle readout or Retreat button is outside the viewport.");
                yield break;
            }
            if (!ControlsAreNearTrialImage())
            {
                Fail("The battle commands are too far below the windowboxed trial.");
                yield break;
            }
            if (!TryRecordNativeWorldProjection(trial.TrialCamera, "battle"))
            {
                Fail("The actual portrait battle camera has no valid screen projection.");
                yield break;
            }
            Capture(screenshot);
            Debug.Log("RPG_PORTRAIT_HUD_VALIDATED");
            Application.Quit(0);
        }

        private static SpriteRenderer FindRenderedFootstep(RpgLiveFootstepWaterRippleOverhaul ripple, Vector2 tile)
        {
            foreach (var renderer in ripple.GetComponentsInChildren<SpriteRenderer>())
            {
                if (renderer.enabled && renderer.isVisible && renderer.color.a >= 0.18f &&
                    renderer.sortingOrder == RpgLiveFootstepWaterRippleOverhaul.RippleSortingOrder &&
                    renderer.sprite != null && renderer.sprite.texture.filterMode == FilterMode.Point &&
                    Vector2.Distance(renderer.transform.position, tile) < 0.15f)
                    return renderer;
            }
            return null;
        }

        private static bool CursorHasReachedBack(RectTransform back, float startX) =>
            CursorAtButton(back, out Vector2 pointer) && pointer.x >= startX + 45f;

        private static bool CursorAtButton(RectTransform button, out Vector2 pointer)
        {
            if (!TryReadVisibleCursor(out pointer))
                return false;

            var corners = new Vector3[4];
            button.GetWorldCorners(corners);
            float targetY = (corners[0].y + corners[1].y) * 0.5f;
            // In a narrow window the small pointer belongs inside the
            // selected button, not in the adjacent button's footprint.
            float inset = pointer.x - corners[0].x;
            return Mathf.Abs(pointer.y - targetY) < 4f && inset >= 4f && inset <= 9f;
        }

        private static string DescribeCursor(EventSystem events, RectTransform button, Vector2 pointer)
        {
            var corners = new Vector3[4];
            button.GetWorldCorners(corners);
            return $"Selected: {events.currentSelectedGameObject?.name}; pointer: {pointer}; " +
                $"expected button lower-left: {corners[0]}, upper-right: {corners[2]}.";
        }

        private static bool TryReadVisibleCursor(out Vector2 center)
        {
            center = Vector2.zero;
            var pointer = GameObject.Find("PixelSelectionPointer")?.GetComponent<RectTransform>();
            return pointer != null && FitScreen(pointer, out center);
        }

        private static bool HasReadablePortraitContextHint(Camera world, out string failure, bool chinese = false)
        {
            failure = "missing game object, empty text, or a raycastable label";
            var hint = GameObject.Find("EchoWell trial hint")?.GetComponent<UnityEngine.UI.Text>();
            var ring = GameObject.Find("EchoWell Ring button")?.GetComponent<RectTransform>();
            var guidance = GameObject.Find("EchoWell exploration control hint")?.GetComponent<RectTransform>();
            if (hint == null || ring == null || guidance == null || world == null ||
                string.IsNullOrWhiteSpace(hint.text) || hint.raycastTarget)
                return false;
            Canvas.ForceUpdateCanvases();
            var panel = (RectTransform)hint.transform.parent;
            var plate = panel.GetComponent<UnityEngine.UI.Image>();
            bool panelFits = FitScreen(panel, out _);
            bool plateInteractive = plate != null && plate.raycastTarget;

            var h = new Vector3[4];
            var b = new Vector3[4];
            var g = new Vector3[4];
            panel.GetWorldCorners(h);
            ring.GetWorldCorners(b);
            guidance.GetWorldCorners(g);
            float bottom = RectTransformUtility.WorldToScreenPoint(null, h[0]).y;
            float top = RectTransformUtility.WorldToScreenPoint(null, h[2]).y;
            float buttonTop = RectTransformUtility.WorldToScreenPoint(null, b[2]).y;
            float guidanceBottom = RectTransformUtility.WorldToScreenPoint(null, g[0]).y;
            var actual = hint.cachedTextGenerator;
            int bestFit = actual.fontSizeUsedForBestFit;
            int visible = actual.characterCountVisible;
            var settings = hint.GetGenerationSettings(hint.rectTransform.rect.size);
            string[] rows = hint.text.Split('\n');
            string ringHint = chinese ? "[E / 手柄 A] 摇铃" : "[E / Pad A] Ring the bell";
            string wrapHint = chinese ? "[Q / 手柄 X] 用湿布包铃" : "[Q / Pad X] Wrap with the wet cloth";
            string liftHint = chinese ? "[F / LB] 拿起" : "[F / LB] Lift";
            bool expectedBellRows = rows.Length == 2 && actual.lineCount == 2 &&
                rows[0].IndexOf(ringHint, StringComparison.Ordinal) >= 0 &&
                rows[1].IndexOf(wrapHint, StringComparison.Ordinal) >= 0 &&
                rows[1].IndexOf(liftHint, StringComparison.Ordinal) >= 0;
            var canvas = hint.canvas;
            int fullVisible = -1;
            bool fullGenerated = false;
            if (settings.scaleFactor > 0f && bestFit > 0)
            {
                settings.resizeTextForBestFit = false;
                settings.fontSize = Mathf.RoundToInt(bestFit / settings.scaleFactor);
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                using (var complete = new TextGenerator())
                {
                    fullGenerated = complete.Populate(hint.text, settings);
                    fullVisible = complete.characterCountVisible;
                }
            }
            Debug.Log(FormattableString.Invariant(
                $"RPG_PORTRAIT_CONTEXT_HINT_METRICS locale={RpgUiLocalization.Language} frame={Screen.width}x{Screen.height} scale={canvas?.scaleFactor:F4} canvas={canvas?.pixelRect} world={world.pixelRect} panelY={bottom:F2}..{top:F2} ringTop={buttonTop:F2} guidanceBottom={guidanceBottom:F2} panelFits={panelFits} platePresent={plate != null} plateInteractive={plateInteractive} labelRect={hint.rectTransform.rect.size} font={hint.font?.name} authoredFont={hint.fontSize} bestFitMin={hint.resizeTextMinSize} bestFitMax={hint.resizeTextMaxSize} reportedBestFit={bestFit} expectedBellRows={expectedBellRows} textScale={settings.scaleFactor:F4} visible={visible} lines={actual.lineCount} fullGenerated={fullGenerated} fullVisible={fullVisible} textLength={hint.text.Length}"));
            failure = plate == null || plateInteractive || !panelFits ? "panel outside screen or rail intercepts input" :
                bottom < buttonTop || top > guidanceBottom || top > world.pixelRect.yMin ? "panel crosses a recorded row boundary" :
                bestFit < 8 || visible == 0 ? "reported best-fit size below eight or no visible characters" :
                !expectedBellRows ? "the two authored bell rows or their actual wrap/lift hints are missing" :
                settings.scaleFactor <= 0f ? "invalid generation scale" :
                !fullGenerated || fullVisible != visible ? "unclipped reference differs from visible glyph count" :
                null;
            return failure == null;
        }

        private static bool HasReadableExplorationActions()
        {
            Canvas.ForceUpdateCanvases();
            float worldBottom = (Height - RpgCameraRig.ReferenceHeight) * 0.5f;
            var occupied = new List<Rect>(6);
            foreach (string action in new[] { "Ring", "Wrap", "Retry", "Back", "Carry", "Gate" })
            {
                var button = GameObject.Find("EchoWell " + action + " button")
                    ?.GetComponent<UnityEngine.UI.Button>();
                if (button == null || !FitScreen((RectTransform)button.transform, out _))
                    return false;

                var corners = new Vector3[4];
                ((RectTransform)button.transform).GetWorldCorners(corners);
                var bounds = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
                var label = button.GetComponentInChildren<UnityEngine.UI.Text>();
                var canvas = button.GetComponentInParent<Canvas>();
                if (bounds.height < 24f || bounds.width < 88f || bounds.yMax >= worldBottom ||
                    label == null || canvas == null || label.resizeTextMinSize * canvas.scaleFactor < 8f)
                    return false;

                foreach (Rect previous in occupied)
                    if (bounds.Overlaps(previous))
                        return false;
                occupied.Add(bounds);
            }
            return true;
        }

        private static bool ControlsAreNearTrialImage()
        {
            var back = GameObject.Find("EchoWell Back button");
            if (back == null || !FitScreen((RectTransform)back.transform, out Vector2 center))
                return false;
            // This exact native test has one 320x180 reference image centered
            // in an 800px-high window. Leave room for the HUD rows while
            // requiring the commands in the top half of the lower black bar.
            float worldBottom = (Height - RpgCameraRig.ReferenceHeight) * 0.5f;
            return center.y > worldBottom * 0.5f && center.y < worldBottom;
        }

        // Capture projection diagnostics from the real standalone window at
        // end of frame, without assigning a RenderTexture or changing the camera.
        // WorldToScreenPoint can describe an intermediate projection rather
        // than URP's final blit; compare these values with the native PNG
        // captured immediately afterward, not with a forced aspect ratio.
        private static bool TryRecordNativeWorldProjection(Camera camera, string stage)
        {
            if (camera == null || !camera.isActiveAndEnabled ||
                !camera.orthographic || camera.targetTexture != null)
                return false;

            Rect viewport = camera.pixelRect;
            Vector3 origin = camera.transform.position + camera.transform.forward * 10f;
            Vector3 center = camera.WorldToScreenPoint(origin);
            Vector3 horizontal = camera.WorldToScreenPoint(origin + camera.transform.right);
            Vector3 vertical = camera.WorldToScreenPoint(origin + camera.transform.up);
            float xPixels = Vector2.Distance((Vector2)center, (Vector2)horizontal);
            float yPixels = Vector2.Distance((Vector2)center, (Vector2)vertical);
            float ratio = xPixels / yPixels;
            Debug.Log(FormattableString.Invariant(
                $"RPG_PORTRAIT_WORLD_PROJECTION stage={stage} screen={Screen.width}x{Screen.height} viewport={viewport.x:F2},{viewport.y:F2},{viewport.width:F2},{viewport.height:F2} aspect={camera.aspect:F5} ortho={camera.orthographicSize:F5} xPixelsPerUnit={xPixels:F5} yPixelsPerUnit={yPixels:F5} ratio={ratio:F5}"));
            return viewport.width > 0f && viewport.height > 0f &&
                center.z > 0f && xPixels > 0f && yPixels > 0f &&
                ratio > 0f && !float.IsInfinity(ratio) &&
                !float.IsInfinity(xPixels) && !float.IsInfinity(yPixels);
        }

        private static float SampleTitleSkyRed()
        {
            const int extent = 24;
            var patch = new Texture2D(extent, extent, TextureFormat.RGB24, false);
            patch.ReadPixels(new Rect(24f, Screen.height - 48f, extent, extent), 0, 0);
            patch.Apply(false);
            Color32[] pixels = patch.GetPixels32();
            float sum = 0f;
            foreach (Color32 pixel in pixels)
                sum += pixel.r;
            Destroy(patch);
            return sum / (255f * pixels.Length);
        }

        private static void Capture(string path)
        {
            // The player runtime is built with a restricted Unity module set.
            // Read back the presented frame without referencing ScreenCapture.
            var image = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0f, 0f, Screen.width, Screen.height), 0, 0);
            image.Apply(false);
            File.WriteAllBytes(path, image.EncodeToPNG());
            Destroy(image);
        }

        private static bool HasReadableTitleControls(GameObject story)
        {
            if (story == null)
                return false;
            Canvas.ForceUpdateCanvases();
            foreach (GameObject action in new[] { story })
            {
                var rect = (RectTransform)action.transform;
                var corners = new Vector3[4];
                rect.GetWorldCorners(corners);
                // Assert physical pixels, not the unscaled authored rect.
                if (corners[2].x - corners[0].x < 180f || corners[2].y - corners[0].y < 30f ||
                    !CanHitButton(action.GetComponent<UnityEngine.UI.Button>()))
                    return false;
            }
            return true;
        }

        private static bool CanHitBackButton() =>
            CanHitButton(GameObject.Find("EchoWell Back button")?.GetComponent<UnityEngine.UI.Button>());

        private static bool CanHitButton(UnityEngine.UI.Button button)
        {
            var input = EventSystem.current;
            if (button == null || !button.interactable || input == null ||
                !FitScreen((RectTransform)button.transform, out Vector2 center))
                return false;
            var hits = new List<RaycastResult>();
            input.RaycastAll(new PointerEventData(input) { position = center }, hits);
            return hits.Count > 0 && hits[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>() == button;
        }

        private static bool FitScreen(RectTransform rect, out Vector2 center)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            center = (corners[0] + corners[2]) * 0.5f;
            return corners[0].x >= 0f && corners[0].y >= 0f &&
                corners[2].x <= Screen.width && corners[2].y <= Screen.height;
        }

        private static IEnumerator WaitFor(Func<bool> ready)
        {
            float deadline = Time.realtimeSinceStartup + 15f;
            while (!ready() && Time.realtimeSinceStartup < deadline)
                yield return null;
        }

        private static void Fail(string reason)
        {
            Debug.LogError("EchoWell portrait regression failed. " + reason);
            Application.Quit(2);
        }
    }
}
#endif
