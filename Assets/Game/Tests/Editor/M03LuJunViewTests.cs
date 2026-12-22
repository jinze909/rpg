using System;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class M03LuJunViewTests
    {
        private GameObject root;
        private M03LuJunView view;
        private string priorLanguage;

        [SetUp]
        public void SetUp()
        {
            priorLanguage = RpgUiLocalization.Language;
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            root = new GameObject("M03 Lu Jun test root");
        }

        [TearDown]
        public void TearDown()
        {
            view?.Dispose();
            if (root != null) UnityEngine.Object.DestroyImmediate(root);
            RpgUiLocalization.SetLanguage(priorLanguage);
        }

        [Test]
        public void OptionalMinerInformantRevealsAlternateLandingWithoutSkippingThreeNames()
        {
            view = new M03LuJunView(root.transform, M02BridgeEvidence.None,
                false, _ => Assert.Fail("The contact must not book a voyage."));
            Assert.That(view.InformantButton.gameObject.activeSelf, Is.True);
            Assert.That(view.InformantVisited, Is.False);
            view.LayoutForViewportAspect(16f / 9f);
            var paper = (RectTransform)view.AuthoredPanel.Find("M03 Lu Jun camp canvas paper");
            foreach (var control in new[] { view.InformantButton, view.AdvanceButton })
            {
                var button = (RectTransform)control.transform;
                Assert.That(button.anchoredPosition.y + button.rect.yMin,
                    Is.GreaterThanOrEqualTo(paper.anchoredPosition.y + paper.rect.yMin + 16f));
            }
            view.InformantButton.onClick.Invoke();
            Assert.That(view.InformantVisited, Is.True);
            Assert.That(view.InformantButton.gameObject.activeSelf, Is.False);
            Assert.That(view.Dialogue.text, Does.Contain("only shows at low tide"));
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.VisitingVeterans));
            Assert.That(view.RollCallBeat, Is.Zero);
            Assert.That(view.AdvanceButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                Does.Contain("Return to the roll call"));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            Assert.That(view.Dialogue.text, Does.Contain("退潮才露出的石滩"));
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.RollCallBeat, Is.Zero,
                "Returning from the contact cannot silently skip the first missing name.");
            Assert.That(view.Dialogue.text, Does.Contain("Mind how you go"));
            for (int beat = 1; beat <= 3; beat++)
            {
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.RollCallBeat, Is.EqualTo(beat));
                Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.VisitingVeterans));
            }
            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingOpening));
            Assert.That(view.InformantButton.gameObject.activeSelf, Is.False);
            Assert.That(view.Encounter.Voyage, Is.Null);
        }

        [Test]
        public void MinerInformantLiveCanvasCapturesBilingualReportAndReturnsToRollCall()
        {
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            view = new M03LuJunView(root.transform, M02BridgeEvidence.None,
                false, _ => Assert.Fail("The optional informant cannot book passage."));
            Canvas canvas = root.GetComponentInChildren<Canvas>(true);
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.gameObject.name, Is.EqualTo("M03 Lu Jun camp canvas"));
            Assert.That(view.InformantButton.gameObject.activeInHierarchy, Is.True);
            Assert.That(view.InformantButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                Does.Contain("询问矿区线人"));
            Assert.That(view.Dialogue.resizeTextForBestFit, Is.False);
            Assert.That(view.Dialogue.fontSize, Is.EqualTo(19));
            Assert.That(view.Dialogue.rectTransform.rect.height, Is.EqualTo(240f).Within(0.1f));
            Assert.That(view.Dialogue.text.Split('\n').Length, Is.EqualTo(4));
            // Capture the real 960x540 runtime UGUI canvas, not a synthetic
            // text-only mock. The report and action row must remain legible.
            RpgFrameCapture.CaptureStoryCanvas(canvas, "m03-miner-informant-rollcall-zh");

            view.InformantButton.onClick.Invoke();
            Assert.That(view.InformantVisited, Is.True);
            Assert.That(view.RollCallBeat, Is.Zero);
            Assert.That(view.Dialogue.text, Does.Contain("退潮才露出的石滩"));
            Assert.That(view.AdvanceButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                Does.Contain("回到点名"));
            var manifest = RpgPixelArtManifest.LoadDefault();
            Assert.That(view.StageIcon.sprite, Is.SameAs(manifest.M03TidalChartOpen));
            Assert.That(System.Array.Exists(canvas.GetComponentsInChildren<UnityEngine.UI.Text>(),
                label => label.text == "破帐篷 · 矿区线人"), Is.True);
            RpgFrameCapture.CaptureStoryCanvas(canvas, "m03-miner-informant-report-zh");

            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            Assert.That(view.Dialogue.text, Does.Contain("only shows at low tide"));
            Assert.That(view.AdvanceButton.GetComponentInChildren<UnityEngine.UI.Text>().text,
                Does.Contain("Return to the roll call"));
            Assert.That(System.Array.Exists(canvas.GetComponentsInChildren<UnityEngine.UI.Text>(),
                label => label.text == "RAGGED TENT · MINE INFORMANT"), Is.True);
            RpgFrameCapture.CaptureStoryCanvas(canvas, "m03-miner-informant-report-en");

            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.RollCallBeat, Is.Zero);
            Assert.That(view.Encounter.Voyage, Is.Null);
            Assert.That(view.Dialogue.text, Does.Contain("Mind how you go"));
            Assert.That(view.StageIcon.sprite, Is.SameAs(manifest.M03CampCoals));
            RpgFrameCapture.CaptureStoryCanvas(canvas, "m03-miner-informant-return-en");
            for (int beat = 0; beat < 4; beat++)
                view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingOpening));
            Assert.That(view.Dialogue.resizeTextForBestFit, Is.True);
            Assert.That(view.Dialogue.rectTransform.rect.height, Is.EqualTo(151f).Within(0.1f));
        }

        [Test]
        public void AskingForShipNeverPromptsSecrecyAndOffersCivilianAlternative()
        {
            int callbacks = 0;
            M03LuJunEncounter result = null;
            view = new M03LuJunView(root.transform, M02BridgeEvidence.WarReportDraft,
                false, e => { callbacks++; result = e; });
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.VisitingVeterans));
            for (int beat = 1; beat <= 3; beat++)
            {
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.RollCallBeat, Is.EqualTo(beat));
                Assert.That(view.Dialogue.text, Does.Contain("Qian Mancang"));
                Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.VisitingVeterans),
                    "The player must hear all three unanswered calls before approaching.");
            }
            Assert.That(view.Dialogue.text, Does.Contain("thirty-seven nights"));
            Assert.That(view.Dialogue.text, Does.Contain("\n"),
                "Each roll call should be displayed as separate readable lines.");
            Assert.That(view.Dialogue.text, Does.Not.Contain("\\n"),
                "Do not print literal backslash-n characters to the player.");
            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingOpening));
            view.GetChoiceButton(2).onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingVoyage));
            Assert.That(view.Encounter.Secrecy, Is.EqualTo(M03SecrecyAnswer.NotTriggered));
            Assert.That(view.GetChoiceButton(2).gameObject.activeSelf, Is.True);
            Assert.That(view.GetChoiceButton(3).gameObject.activeSelf, Is.True);
            Assert.That(view.GetChoiceButton(2).interactable, Is.False);
            Assert.That(view.GetChoiceButton(3).interactable, Is.False);
            Assert.That(view.GetChoiceButton(2).GetComponentInChildren<UnityEngine.UI.Text>().text,
                Does.Contain("requires stamp"));
            Assert.That(view.GetChoiceButton(4).interactable, Is.True);
            view.GetChoiceButton(2).onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingVoyage));
            view.GetChoiceButton(4).onClick.Invoke();
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(callbacks, Is.EqualTo(1));
            Assert.That(result.VoyagePathValue, Is.EqualTo("混合"));
        }

        [Test]
        public void StampedOfficialRoutesAreEnabledButUnstampedRoutesStayVisibleAndLocked()
        {
            view = new M03LuJunView(root.transform, M02BridgeEvidence.None,
                true, _ => { });
            for (int i = 0; i < 4; i++) view.AdvanceButton.onClick.Invoke();
            view.GetChoiceButton(2).onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingVoyage));
            Assert.That(view.GetChoiceButton(2).interactable, Is.True);
            Assert.That(view.GetChoiceButton(3).interactable, Is.True);
            Assert.That(view.GetChoiceButton(4).interactable, Is.True);
            view.Dispose();
            view = null;

            var unstamped = new M03LuJunView(root.transform, M02BridgeEvidence.None,
                false, _ => Assert.Fail("A locked route cannot be selected."));
            try
            {
                for (int i = 0; i < 4; i++) unstamped.AdvanceButton.onClick.Invoke();
                unstamped.GetChoiceButton(2).onClick.Invoke();
                Assert.That(unstamped.GetChoiceButton(2).gameObject.activeSelf, Is.True);
                Assert.That(unstamped.GetChoiceButton(3).gameObject.activeSelf, Is.True);
                Assert.That(unstamped.GetChoiceButton(2).interactable, Is.False);
                Assert.That(unstamped.GetChoiceButton(3).interactable, Is.False);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(unstamped.GetChoiceButton(2).GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Does.Contain("须已盖印"));
                Assert.That(unstamped.GetChoiceButton(3).GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Does.Contain("须已盖印"));
                unstamped.GetChoiceButton(3).onClick.Invoke();
                Assert.That(unstamped.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingVoyage));
                Assert.That(unstamped.Encounter.Voyage, Is.Null);
                Assert.That(unstamped.GetChoiceButton(4).interactable, Is.True);
            }
            finally
            {
                unstamped.Dispose();
            }
        }

        [Test]
        public void ConfessionCardUsesFreeSpaceForReadableBilingualTextAndRestoresChoices()
        {
            view = new M03LuJunView(root.transform, M02BridgeEvidence.FerrymanLog,
                true, _ => Assert.Fail("Reading the confession must not book passage."));
            for (int beat = 0; beat < 4; beat++)
                view.AdvanceButton.onClick.Invoke();
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.RespondingToConfession));
            Canvas canvas = root.GetComponentInChildren<Canvas>(true);
            foreach (string language in new[] { RpgUiLocalization.English, RpgUiLocalization.Chinese })
            {
                RpgUiLocalization.SetLanguage(language);
                RectTransform body = view.Dialogue.rectTransform;
                Assert.That(body.rect.height, Is.EqualTo(300f).Within(0.1f));
                Assert.That(body.rect.width, Is.EqualTo(716f).Within(0.1f));
                Assert.That(view.Dialogue.fontSize, Is.InRange(16, 19));
                Assert.That(view.Dialogue.resizeTextForBestFit, Is.False,
                    "The confession should not shrink the Chinese body to tiny type.");
                var textSettings = view.Dialogue.GetGenerationSettings(body.rect.size);
                textSettings.verticalOverflow = VerticalWrapMode.Overflow;
                textSettings.scaleFactor = 1f;
                float fullHeight = new TextGenerator().GetPreferredHeight(view.Dialogue.text, textSettings);
                Assert.That(fullHeight, Is.LessThanOrEqualTo(body.rect.height + 0.5f),
                    "All confession lines must fit at the authored size in " + language);
                if (language == RpgUiLocalization.Chinese)
                {
                    Assert.That(view.Dialogue.horizontalOverflow, Is.EqualTo(HorizontalWrapMode.Overflow));
                    string source = M03LuJunCopy.Narration(view.Encounter, true);
                    Assert.That(view.Dialogue.text.Replace("\n", ""), Is.EqualTo(source.Replace("\n", "")));
                    var lines = view.Dialogue.text.Split('\n');
                    Assert.That(lines.Length, Is.GreaterThan(source.Split('\n').Length),
                        "Measure and explicitly wrap the actual long Chinese paragraph.");
                    int lineIndex = 0;
                    foreach (string paragraph in source.Split('\n'))
                    {
                        int length = 0;
                        do
                        {
                            string line = lines[lineIndex++];
                            Assert.That(paragraph.Substring(length, line.Length), Is.EqualTo(line));
                            length += line.Length;
                        } while (length < paragraph.Length);
                    }
                    Assert.That(lineIndex, Is.EqualTo(lines.Length));
                    var generator = new TextGenerator();
                    foreach (string line in lines)
                    {
                        if (line.Length == 0) continue;
                        Assert.That("，。！？、；：）】》〉」』〕］｝”’…—".IndexOf(line[0]), Is.LessThan(0),
                            "Closing punctuation must not begin a generated line: " + line);
                        Assert.That("（【《〈「『〔［｛“‘".IndexOf(line[line.Length - 1]), Is.LessThan(0),
                            "Opening punctuation must not end a generated line: " + line);
                        Assert.That(generator.GetPreferredWidth(line, textSettings),
                            Is.LessThanOrEqualTo(body.rect.width + 0.5f));
                    }
                }
                else
                    Assert.That(view.Dialogue.horizontalOverflow, Is.EqualTo(HorizontalWrapMode.Wrap));
                float bodyBottom = body.anchoredPosition.y + body.rect.yMin;
                var paper = (RectTransform)body.parent.Find("M03 Lu Jun camp canvas paper");
                Assert.That(paper, Is.Not.Null, "The fallback card must retain its paper panel.");
                float paperBottom = paper.anchoredPosition.y + paper.rect.yMin;
                for (int index = 0; index < 3; index++)
                {
                    var button = view.GetChoiceButton(index);
                    var rect = (RectTransform)button.transform;
                    Assert.That(button.gameObject.activeSelf, Is.True);
                    Assert.That(rect.anchoredPosition.y + rect.rect.yMax, Is.LessThan(bodyBottom));
                    Assert.That(rect.anchoredPosition.y + rect.rect.yMin,
                        Is.GreaterThanOrEqualTo(paperBottom + 8f),
                        "Confession answers must stay inside the gold card frame in " + language);
                }
                RpgFrameCapture.CaptureStoryCanvas(canvas,
                    language == RpgUiLocalization.Chinese ? "m03-confession-card-roomy-zh" : "m03-confession-card-roomy-en");
            }
            view.GetChoiceButton(1).onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ReplyingToSecrecyRequest));
            Assert.That(view.Dialogue.rectTransform.rect.height, Is.EqualTo(151f).Within(0.1f));
            Assert.That(view.Dialogue.fontSize, Is.EqualTo(19));
            Assert.That(view.Dialogue.horizontalOverflow, Is.EqualTo(HorizontalWrapMode.Wrap));
            Assert.That(((RectTransform)view.GetChoiceButton(0).transform).anchoredPosition.y,
                Is.EqualTo(-29f).Within(0.1f));
        }

        [Test]
        public void AskingBridgeRequiresExplicitSecrecyDecision()
        {
            int callbacks = 0;
            view = new M03LuJunView(root.transform, M02BridgeEvidence.FerrymanLog,
                true, _ => callbacks++);
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            for (int beat = 0; beat < 4; beat++)
                view.AdvanceButton.onClick.Invoke();
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(view.Dialogue.text, Does.Contain("总帅令"));
            Assert.That(view.Encounter.Confession, Is.EqualTo(M03LuConfession.AskedWithEvidence));
            view.GetChoiceButton(1).onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ReplyingToSecrecyRequest));
            Assert.That(view.Dialogue.text, Does.Contain("还在替他们决定"));
            view.GetChoiceButton(2).onClick.Invoke();
            Assert.That(view.Encounter.Secrecy, Is.EqualTo(M03SecrecyAnswer.RefuseSecrecy));
            Assert.That(view.Dialogue.text, Does.Contain("每一个名字后面"));
            view.GetChoiceButton(2).onClick.Invoke();
            Assert.That(callbacks, Is.EqualTo(1));
            Assert.That(view.Encounter.VoyagePathValue, Is.EqualTo("韩峤船坞"));
        }

        [Test]
        public void SuccessfulVoyageHandoffShowsCompletedCopyWithoutSceneUnload()
        {
            int recorded = 0;
            view = new M03LuJunView(root.transform, M02BridgeEvidence.None,
                false, _ => recorded++);
            for (int beat = 0; beat < 4; beat++)
                view.AdvanceButton.onClick.Invoke();

            // Asking for passage never reveals the unasked bridge confession.
            view.GetChoiceButton(2).onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingVoyage));
            Assert.That(view.Dialogue.text, Does.Contain("Official ships go by the harbor seal"));

            // The host can persist the accepted route without immediately
            // destroying this UGUI view; finished text must appear at once.
            view.GetChoiceButton(4).onClick.Invoke();
            Assert.That(recorded, Is.EqualTo(1));
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.Complete));
            Assert.That(view.Encounter.Voyage, Is.EqualTo(M03VoyageChoice.MixedWithCivilian));
            Assert.That(view.Dialogue.text, Does.Contain("still to be settled at the dock"));
            Assert.That(view.Dialogue.text, Does.Not.Contain("Official ships go by the harbor seal"));
            for (int index = 0; index < 5; index++)
                Assert.That(view.GetChoiceButton(index).gameObject.activeSelf, Is.False);
            Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.False);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            Assert.That(view.Dialogue.text, Does.Contain("到码头边上一样样落实"));
            view.GetChoiceButton(4).onClick.Invoke();
            Assert.That(recorded, Is.EqualTo(1), "The completed route cannot be delivered twice.");
        }

        [Test]
        public void InterruptedVoyageHostWriteKeepsRouteChoicesAndBlocksReentrantSubmit()
        {
            int attempts = 0;
            int persisted = 0;
            view = new M03LuJunView(root.transform, M02BridgeEvidence.FerrymanLog,
                false, completed =>
                {
                    attempts++;
                    Assert.That(completed.Stage, Is.EqualTo(M03LuJunStage.Complete));
                    Assert.That(completed.Voyage, Is.EqualTo(M03VoyageChoice.QiQueMerchant));
                    // A callback may induce another UGUI submit while writing.
                    view.GetChoiceButton(1).onClick.Invoke();
                    if (attempts == 1)
                        throw new InvalidOperationException("Interrupted Makinom route save");
                    persisted++;
                });

            for (int beat = 0; beat < 4; beat++)
                view.AdvanceButton.onClick.Invoke();
            view.GetChoiceButton(0).onClick.Invoke();
            view.GetChoiceButton(2).onClick.Invoke();
            // RefuseSecrecy is the third reply (index 2), not Undecided.
            view.GetChoiceButton(2).onClick.Invoke();
            view.GetChoiceButton(3).onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingVoyage));
            Assert.That(view.Encounter.Secrecy, Is.EqualTo(M03SecrecyAnswer.RefuseSecrecy));

            Assert.Throws<InvalidOperationException>(() =>
                view.GetChoiceButton(1).onClick.Invoke());
            Assert.That(attempts, Is.EqualTo(1));
            Assert.That(persisted, Is.Zero);
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingVoyage));
            Assert.That(view.Encounter.Voyage, Is.Null);
            Assert.That(view.GetChoiceButton(1).gameObject.activeSelf, Is.True);
            Assert.That(view.Encounter.Confession, Is.EqualTo(M03LuConfession.AskedWithEvidence));
            Assert.That(view.Encounter.Secrecy, Is.EqualTo(M03SecrecyAnswer.RefuseSecrecy));

            view.GetChoiceButton(1).onClick.Invoke();
            Assert.That(attempts, Is.EqualTo(2));
            Assert.That(persisted, Is.EqualTo(1));
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.Complete));
            Assert.That(view.Encounter.Voyage, Is.EqualTo(M03VoyageChoice.QiQueMerchant));
            Assert.That(view.GetChoiceButton(1).gameObject.activeSelf, Is.False);
            view.GetChoiceButton(1).onClick.Invoke();
            Assert.That(attempts, Is.EqualTo(2));
        }

        [Test]
        public void DestroyedCampCanvasCannotReceiveLayoutOrLocaleEventsOrFinishTheVoyage()
        {
            // Either an owner resize or a language change may be the first
            // callback after Unity destroys the M03 scene.
            foreach (bool layoutFirst in new[] { true, false })
            {
                var camp = new GameObject("Destroyed Lu Jun camp");
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                    int accepted = 0;
                    view = new M03LuJunView(camp.transform,
                        M02BridgeEvidence.WarReportDraft, false, _ => accepted++);
                    Assert.That(view.Encounter.Stage,
                        Is.EqualTo(M03LuJunStage.VisitingVeterans));

                    UnityEngine.Object.DestroyImmediate(camp);
                    camp = null;

                    if (layoutFirst)
                        Assert.DoesNotThrow(() => view.LayoutForViewportAspect(9f / 16f));
                    Assert.DoesNotThrow(() =>
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                    Assert.DoesNotThrow(() => view.LayoutForViewportAspect(32f / 9f));
                    Assert.DoesNotThrow(() => view.Refresh());
                    Assert.DoesNotThrow(() => view.Dispose());
                    Assert.DoesNotThrow(() => view.Dispose());
                    Assert.DoesNotThrow(() =>
                        RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
                    Assert.That(accepted, Is.Zero);
                    Assert.That(view.RollCallBeat, Is.Zero);
                    Assert.That(view.Encounter.Voyage, Is.Null,
                        "Unloading the camp must never invent a route choice.");
                }
                finally
                {
                    view?.Dispose();
                    if (camp != null)
                        UnityEngine.Object.DestroyImmediate(camp);
                }
            }
        }

        [Test]
        public void EnglishPortraitCampReflowsReadableDialogueWithoutLosingTheRollCallOrOpeningChoices()
        {
            PortraitCampReflowsReadableDialogueWithoutLosingTheRollCallOrOpeningChoices(false);
        }

        [Test]
        public void ChinesePortraitCampReflowsReadableDialogueWithoutLosingTheRollCallOrOpeningChoices()
        {
            PortraitCampReflowsReadableDialogueWithoutLosingTheRollCallOrOpeningChoices(true);
        }

        private void PortraitCampReflowsReadableDialogueWithoutLosingTheRollCallOrOpeningChoices(bool chinese)
        {
            RpgUiLocalization.SetLanguage(chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);
            view = new M03LuJunView(root.transform, M02BridgeEvidence.None,
                false, _ => Assert.Fail("Appearance and reading must not settle a voyage."), onLocation: true);
            Canvas canvas = root.GetComponentInChildren<Canvas>();
            string language = chinese ? "zh" : "en";
            view.LayoutForViewportAspect(16f / 9f);
            view.Pager.RevealPage();
            string source = view.Dialogue.text;
            RectTransform body = view.Dialogue.rectTransform;
            Vector2 originalPosition = body.anchoredPosition, originalSize = body.sizeDelta;
            Assert.That(view.Dialogue.fontSize, Is.EqualTo(18));
            RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                "m03-roll-call-320x800-original-" + language, 320, 800);

            view.LayoutForViewportAspect(320f / 800f);
            view.Pager.RevealPage();
            Assert.That(view.Dialogue.fontSize, Is.EqualTo(24));
            Assert.That(view.Dialogue.resizeTextMaxSize, Is.EqualTo(24));
            Assert.That(view.Pager.ReserveNextControlFooter, Is.True);
            var printed = view.Pager.PageText.rectTransform;
            Assert.That(printed.rect.height, Is.EqualTo(body.rect.height - 32f).Within(0.01f));
            Assert.That(view.Dialogue.text, Is.EqualTo(source));
            Assert.That(body.anchoredPosition, Is.EqualTo(originalPosition));
            Assert.That(body.sizeDelta, Is.EqualTo(originalSize));
            Assert.That(view.RollCallBeat, Is.Zero);
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.VisitingVeterans));
            RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                "m03-roll-call-320x800-readable-" + language, 320, 800);
            Assert.That(view.Pager.CurrentPage, Is.Not.Empty);
            int exercisedFooters = 0;
            void CheckVisibleFooter(RpgDialoguePager pager)
            {
                if (!pager.NextButton.gameObject.activeInHierarchy)
                    return;
                var next = (RectTransform)pager.NextButton.transform;
                Assert.That(next.parent, Is.SameAs(printed.parent));
                Assert.That(next.anchorMin, Is.EqualTo(printed.anchorMin));
                Assert.That(next.anchoredPosition.y + next.rect.height * (1f - next.pivot.y),
                    Is.LessThan(printed.anchoredPosition.y - printed.rect.height * printed.pivot.y),
                    "The actual portrait page button must not overlap the printed body.");
                var nextLabel = pager.NextButton.GetComponentInChildren<UnityEngine.UI.Text>(true);
                Assert.That(nextLabel, Is.Not.Null);
                Assert.That(nextLabel.fontSize, Is.EqualTo(24));
                Assert.That(nextLabel.resizeTextForBestFit, Is.False);
                Assert.That(next.rect.width, Is.GreaterThanOrEqualTo(124f));
                Assert.That(next.rect.height, Is.GreaterThanOrEqualTo(36f));
                exercisedFooters++;
            }
            for (int beat = 0; beat < 4; beat++)
            {
                RevealThroughLastCampPage(view.Pager, CheckVisibleFooter);
                Assert.That(view.AdvanceButton.gameObject.activeInHierarchy, Is.True);
                view.AdvanceButton.onClick.Invoke();
            }
            Assert.That(exercisedFooters, Is.GreaterThan(0), "At least one live footer must be tested in " + language);
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingOpening));
            RevealThroughLastCampPage(view.Pager);
            AssertPortraitChoiceTargets(3);
            Assert.That(view.AdvanceButton.gameObject.activeInHierarchy, Is.False);
            Assert.That(view.InformantButton.gameObject.activeInHierarchy, Is.False);
            RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                "m03-roll-call-320x800-choices-" + language, 320, 800);

            string lastSource = view.Dialogue.text;
            foreach (float aspect in new[] { 4f / 3f, 32f / 9f })
            {
                view.LayoutForViewportAspect(aspect);
                Assert.That(view.Dialogue.fontSize, Is.EqualTo(18));
                var desktopNextLabel = view.Pager.NextButton.GetComponentInChildren<UnityEngine.UI.Text>(true);
                Assert.That(desktopNextLabel.fontSize, Is.EqualTo(14));
                Assert.That(desktopNextLabel.resizeTextForBestFit, Is.True);
                Assert.That(view.Dialogue.text, Is.EqualTo(lastSource));
                Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingOpening));
                for (int i = 0; i < 3; i++)
                {
                    var choice = (RectTransform)view.GetChoiceButton(i).transform;
                    Assert.That(choice.rect.size, Is.EqualTo(RpgUiTheme.ChoiceSize));
                    Assert.That(choice.anchoredPosition, Is.EqualTo(RpgUiTheme.ChoicePosition(i, 3)));
                }
            }

            view.LayoutForViewportAspect(320f / 800f);
            var askForShip = view.GetChoiceButton(2);
            Assert.That(askForShip.IsInteractable(), Is.True);
            askForShip.onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingVoyage));
            Assert.That(view.Encounter.Voyage, Is.Null);
            RevealThroughLastCampPage(view.Pager);
            AssertPortraitChoiceTargets(5, voyage: true);
            Assert.That(view.GetChoiceButton(2).IsInteractable(), Is.False);
            Assert.That(view.GetChoiceButton(3).IsInteractable(), Is.False);
            for (int i = 2; i <= 3; i++)
            {
                var label = view.GetChoiceButton(i).GetComponentInChildren<UnityEngine.UI.Text>();
                StringAssert.EndsWith(chinese ? "\n（须已盖印）" : "\n(requires stamp)", label.text);
                var layout = label.GetGenerationSettings(label.rectTransform.rect.size);
                layout.fontSize = label.resizeTextMaxSize;
                layout.resizeTextForBestFit = false;
                layout.scaleFactor = 1f;
                layout.verticalOverflow = VerticalWrapMode.Overflow;
                using (var lines = new TextGenerator())
                {
                    Assert.That(lines.Populate(RpgCjkText.DrawnTextOf(label), layout), Is.True);
                    Assert.That(lines.lineCount, Is.EqualTo(2), "The stamp notice must fit as one complete line.");
                }
            }
            RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                "m03-roll-call-320x800-voyage-choices-" + language, 320, 800);
            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.Pager.ReserveNextControlFooter, Is.False);
            for (int i = 0; i < 5; i++)
            {
                var choice = (RectTransform)view.GetChoiceButton(i).transform;
                Assert.That(choice.rect.size, Is.EqualTo(RpgUiTheme.ChoiceSize));
                Assert.That(choice.anchoredPosition, Is.EqualTo(RpgUiTheme.ChoicePosition(i, 5)));
                Assert.That(view.GetChoiceButton(i).GetComponentInChildren<UnityEngine.UI.Text>().text,
                    Is.EqualTo(M03LuJunCopy.Choices(view.Encounter, chinese)[i]));
            }
        }

        private void AssertPortraitChoiceTargets(int count, bool voyage = false)
        {
            const float scale = 320f / RpgUiTheme.ReferenceWidth;
            float previousBottom = RpgUiTheme.LogicalCanvasSize(320f / 800f).y * 0.5f;
            for (int i = 0; i < count; i++)
            {
                var button = view.GetChoiceButton(i);
                var box = (RectTransform)button.transform;
                var label = button.GetComponentInChildren<UnityEngine.UI.Text>();
                float top = box.anchoredPosition.y + box.rect.height * 0.5f;
                float bottom = box.anchoredPosition.y - box.rect.height * 0.5f;
                Assert.That(button.gameObject.activeInHierarchy, Is.True);
                Assert.That(box.rect.height * scale, Is.GreaterThanOrEqualTo(32f));
                float expectedRight = RpgUiTheme.ChoiceColumnX + RpgUiTheme.ChoiceColumnWidth * 0.5f;
                Assert.That(box.anchoredPosition.x + box.rect.width * 0.5f, Is.EqualTo(expectedRight));
                Assert.That(box.rect.width, Is.EqualTo(voyage ? 444f : RpgUiTheme.ChoiceColumnWidth));
                Assert.That(label.resizeTextMinSize, Is.EqualTo(voyage ? 30 : 24));
                Assert.That(top, Is.LessThan(previousBottom));
                Assert.That(bottom, Is.GreaterThan(RpgUiTheme.DialogueBoxPosition.y +
                    RpgUiTheme.DialogueBoxSize.y * 0.5f));
                var area = label.rectTransform.rect.size;
                var layout = label.GetGenerationSettings(area);
                layout.fontSize = label.resizeTextMinSize;
                layout.resizeTextForBestFit = false;
                layout.scaleFactor = 1f;
                layout.verticalOverflow = VerticalWrapMode.Overflow;
                using (var lines = new TextGenerator())
                {
                    Assert.That(lines.GetPreferredHeight(label.text, layout), Is.LessThanOrEqualTo(area.y),
                        "The full label fits at the authored readability floor.");
                    if (voyage)
                    {
                        Assert.That(lines.Populate(RpgCjkText.DrawnTextOf(label), layout), Is.True);
                        Assert.That(lines.lineCount, Is.LessThanOrEqualTo(2),
                            "A ship option and its prerequisite fit on no more than two lines.");
                    }
                }
                previousBottom = bottom;
            }
        }

        private static void RevealThroughLastCampPage(RpgDialoguePager pager,
            System.Action<RpgDialoguePager> inspectPage = null)
        {
            int remaining = pager.PageCount + 1;
            pager.RevealPage();
            inspectPage?.Invoke(pager);
            while (pager.HasMorePages && remaining-- > 0)
            {
                pager.Continue();
                pager.RevealPage();
                inspectPage?.Invoke(pager);
            }
            Assert.That(pager.HasMorePages, Is.False);
        }

        [Test]
        public void DisposalDropsResultAndRespondsSafelyToLocaleSwitch()
        {
            int callbacks = 0;
            view = new M03LuJunView(root.transform, M02BridgeEvidence.None, false, _ => callbacks++);
            view.LayoutForViewportAspect(9f/16f);
            view.LayoutForViewportAspect(32f/9f);
            view.Dispose();
            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            view.AdvanceButton.onClick.Invoke();
            Assert.That(callbacks, Is.Zero);
        }

        [Test]
        public void OnLocationFinishedChoiceControlsStayVisibleAcrossLanguageAndAspectChanges()
        {
            view = new M03LuJunView(root.transform, M02BridgeEvidence.None,
                officialRegistrationEffective: true, _ => { }, onLocation: true);
            var panel = Array.Find(root.GetComponentsInChildren<UnityEngine.UI.Image>(true),
                image => image.gameObject.name == "M03 Lu Jun choice panel");
            Assert.That(panel, Is.Not.Null);
            Assert.That(view.Pager, Is.Not.Null);

            // Roll-call stage: finishing the pager keeps Advance + Informant visible across locale/aspect changes.
            view.Pager.FinishAll();
            AssertControlVisible(view.AdvanceButton);
            AssertControlVisible(view.InformantButton);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            view.LayoutForViewportAspect(320f / 800f);
            Assert.That(view.Pager.IsReading, Is.False);
            AssertControlVisible(view.AdvanceButton);
            AssertControlVisible(view.InformantButton);

            // Visiting the informant changes the passage key and resets paging to page 1.
            view.InformantButton.onClick.Invoke();
            Assert.That(view.Pager.PageIndex, Is.Zero);
            view.Pager.FinishAll();
            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            view.LayoutForViewportAspect(16f / 9f);
            Assert.That(view.Pager.IsReading, Is.False);
            AssertControlVisible(view.AdvanceButton);

            // Return to roll call and advance through beats 0..3 into ChoosingOpening.
            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Pager.PageIndex, Is.Zero);
            for (int step = 0; step < 4; step++)
            {
                view.Pager.FinishAll();
                view.AdvanceButton.onClick.Invoke();
            }
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingOpening));
            Assert.That(view.Pager.PageIndex, Is.Zero);
            view.Pager.FinishAll();
            AssertFinishedChoicesVisible(panel, 3);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            view.LayoutForViewportAspect(320f / 800f);
            AssertFinishedChoicesVisible(panel, 3);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            view.LayoutForViewportAspect(16f / 9f);
            AssertFinishedChoicesVisible(panel, 3);

            // Advance through confession and secrecy into ChoosingVoyage (5 choices).
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.RespondingToConfession));
            Assert.That(view.Pager.PageIndex, Is.Zero);
            view.Pager.FinishAll();
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ReplyingToSecrecyRequest));
            Assert.That(view.Pager.PageIndex, Is.Zero);
            view.Pager.FinishAll();
            view.GetChoiceButton(0).onClick.Invoke();
            Assert.That(view.Encounter.Stage, Is.EqualTo(M03LuJunStage.ChoosingVoyage));
            Assert.That(view.Pager.PageIndex, Is.Zero);
            view.Pager.FinishAll();
            AssertFinishedChoicesVisible(panel, 5);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
            view.LayoutForViewportAspect(320f / 800f);
            AssertFinishedChoicesVisible(panel, 5);

            RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
            view.LayoutForViewportAspect(16f / 9f);
            AssertFinishedChoicesVisible(panel, 5);
        }

        private void AssertFinishedChoicesVisible(UnityEngine.UI.Image panel, int count)
        {
            Assert.That(view.Pager.IsReading, Is.False);
            Assert.That(panel.gameObject.activeSelf, Is.True);
            for (int i = 0; i < count; i++)
                AssertControlVisible(view.GetChoiceButton(i));
        }

        private static void AssertControlVisible(UnityEngine.UI.Button button)
        {
            Assert.That(button.gameObject.activeSelf, Is.True);
            Assert.That(button.IsInteractable(), Is.True);
            var group = button.GetComponent<CanvasGroup>();
            if (group != null)
            {
                Assert.That(group.alpha, Is.EqualTo(1f));
                Assert.That(group.interactable, Is.True);
                Assert.That(group.blocksRaycasts, Is.True);
            }
        }
    }
}
