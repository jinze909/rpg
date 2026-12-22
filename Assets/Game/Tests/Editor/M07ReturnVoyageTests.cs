using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// M07 section 四 (SCENE_SCRIPT_M07): the voyage home after the dock roll
    /// call. The extraction record commits at the roll call; four advance-only
    /// pages follow over a fog-sea card, and closing the roster marks
    /// M07ExtractionFacts.ReturnVoyageKey (1 without Tao Ji, 2 on the player's vessel,
    /// 3 on the outer-harbor receiver vessel).
    /// </summary>
    public sealed class M07ReturnVoyageTests
    {
        private static readonly Type PauseType = typeof(RpgDialogueLog).Assembly.GetType(
            "Rpg.Runtime.RpgStoryPauseView", throwOnError: true);
        private static readonly FieldInfo OpenedFrameField = PauseType.GetField(
            "openedFrame", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo ConfirmFrameField = PauseType.GetField(
            "confirmFrame", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo HostPauseField = typeof(M06MineCampSceneHost).GetField(
            "pause", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly string[] ScriptSpeakers = { "沈砾", "陶霁", "欧林", "小七" };

        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;

        // A verified M04 departure, M05 landing (A Yuan sailed it) and Seran
        // letter packet, Tao Ji's letter handed over in M06 when requested,
        // and a settled M06 rescue plan.
        private static Dictionary<string, int> SeedVerifiedM06(
            M06RescuePlan plan, bool taoJiLetterDelivered = true,
            int returneesToBook = 8, int readyRescueBerths = 10,
            int receiverVesselReadyBerths = 0)
        {
            var values = new Dictionary<string, int>();
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            var manifest = new M04DepartureManifest(
                M03VoyageChoice.QiQueMerchant,
                "Confirmed hull", "A Yuan", 4, "Shallow tender",
                true, 16, returneesToBook, "Named receiver", false, false);
            Assert.That(manifest.ConfirmDeparture(), Is.True);
            Assert.That(M04DepartureFacts.TryRecord(manifest, write), Is.True);
            Assert.That(M04DepartureFacts.TryMarkSailed(read, write), Is.True);

            var fog = new FogListeningSession(
                new[] { new FogListeningCue(FogBearing.Ahead, FogCueKind.ClearWater, 80) },
                maxListenFocus: 1, maxHullIntegrity: 2);
            fog.ApplyHelmAction(FogHelmAction.HoldCourse);
            Assert.That(FogListeningFacts.TryRecord(fog, write), Is.True);
            Assert.That(M05LandingFacts.TryRecord(
                new M05LandingReport(3, readyRescueBerths, true, true,
                    receiverVesselReadyBerths), read, write), Is.True);
            Assert.That(M05LettersFacts.TryRecord(
                M05LetterDecision.TakePacket, read, write), Is.True);
            var recipients = new List<M06FamilyLetterRecipient>
            {
                M06FamilyLetterRecipient.LedgerMiner,
                M06FamilyLetterRecipient.PendingMiner
            };
            if (taoJiLetterDelivered)
                recipients.Insert(0, M06FamilyLetterRecipient.TaoJi);
            foreach (M06FamilyLetterRecipient recipient in recipients)
                Assert.That(M06FamilyLetterDeliveryFacts.TryRecord(recipient, read, write), Is.True);
            Assert.That(M06RescuePlanFacts.TryRecord(
                new M06ReunionRecord(
                    plan, true, M06LetterDeliveryOutcome.DeliveredWithPending, true),
                read, write), Is.True);
            return values;
        }

        private static void AdvanceToDockRollCall(M07ExtractionNightView view)
        {
            view.ExecutePlanButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            view.ArrestRusButton.onClick.Invoke();
            view.AdvanceButton.onClick.Invoke();
            Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
        }

        private static Button LiangButton(M07ExtractionNightView view, M07LiangChoice liang) =>
            liang == M07LiangChoice.StayOnIsland ? view.LiangStayButton :
            liang == M07LiangChoice.PersuadedToLeave ? view.LiangPersuadeButton :
            view.LiangForceButton;

        private static void ReadCurrentDialogue(M07ExtractionNightView view)
        {
            int attempts = 0;
            while (view.Pager.IsReading && attempts++ < 32)
                view.Pager.NextButton.onClick.Invoke();
            Assert.That(view.Pager.IsReading, Is.False, "The current M07 dialogue should finish within 32 pages.");
        }

        // Roll call, then turn to the requested page of the voyage home.
        private static void SailTo(M07ExtractionNightView view, M07ReturnVoyagePage page,
            M07LiangChoice liang = M07LiangChoice.StayOnIsland)
        {
            AdvanceToDockRollCall(view);
            ReadCurrentDialogue(view);
            if (liang == M07LiangChoice.ForcedToBoard)
            {
                view.LiangForceButton.onClick.Invoke();
                ReadCurrentDialogue(view);
                view.LiangForcePersistButton.onClick.Invoke();
                ReadCurrentDialogue(view);
                view.AdvanceButton.onClick.Invoke();
            }
            else
            {
                LiangButton(view, liang).onClick.Invoke();
            }
            Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
            Assert.That(view.Session.VoyagePage, Is.EqualTo(M07ReturnVoyagePage.CastOff));
            while (view.Session.VoyagePage != page)
                view.AdvanceButton.onClick.Invoke();
        }

        // A view driven straight by its session (no host), as the authored
        // previews are: the callbacks save through the same session API.
        private static M07ExtractionNightView OpenSessionView(Transform parent,
            M07ExtractionNightSession session, Func<string, int> read,
            Action<string, int> write, bool taoJiRescued)
        {
            M07ExtractionNightView view = null;
            view = new M07ExtractionNightView(parent, session,
                (liang, yida) => Assert.That(session.TryCompleteDockRollCall(
                    liang, yida, taoJiRescued, read, write,
                    view.SelectedTaoJiVesselAssignment), Is.True),
                taoJiRescuedInScene: () => taoJiRescued,
                onReturnVoyageFinished: () =>
                    Assert.That(session.TryCompleteReturnVoyage(read, write), Is.True));
            return view;
        }

        private static string PageText(M07ExtractionNightView view, string language)
        {
            RpgUiLocalization.SetLanguage(language);
            return view.Body.text;
        }

        private static bool HasCjk(string text) => text.Any(c =>
            (c >= '　' && c <= '〿') || (c >= '一' && c <= '鿿') ||
            (c >= '＀' && c <= '￯'));

        private static bool HasNamedChild(GameObject root, string name) =>
            root.GetComponentsInChildren<Transform>(true).Any(t => t.name == name);

        // ---------------------------------------------------------- script

        // SCENE_SCRIPT_M07 三·幕末 and 四, by page. Speech ("沈砾：…") is
        // shown in quotes so the nameplate can name the speaker; nested
        // quotes become single quotes inside them.
        private static Dictionary<M07ReturnVoyagePage, List<string>> ReadScriptVoyageLines()
        {
            string path = Path.Combine(Directory.GetCurrentDirectory(),
                "docs", "narrative", "SCENE_SCRIPT_M07.md");
            Assert.That(File.Exists(path), Is.True, path);
            string[] lines = File.ReadAllLines(path);

            IEnumerable<string> Section(string opener)
            {
                int start = Array.IndexOf(lines, opener);
                Assert.That(start, Is.GreaterThanOrEqualTo(0), opener);
                for (int i = start + 1; i < lines.Length && lines[i].Trim() != "---"; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length > 0 && !line.StartsWith("#", StringComparison.Ordinal))
                        yield return line;
                }
            }

            var pages = new Dictionary<M07ReturnVoyagePage, List<string>>();
            foreach (M07ReturnVoyagePage page in Enum.GetValues(typeof(M07ReturnVoyagePage)))
                pages[page] = new List<string>();
            M07ReturnVoyagePage current = M07ReturnVoyagePage.CastOff;
            foreach (string line in Section("**幕末**").Concat(Section("## 四、回航：船舵榫与三类名册")))
            {
                if (line.StartsWith("船行到一半", StringComparison.Ordinal))
                    current = M07ReturnVoyagePage.RudderTenon;
                else if (line.StartsWith("午后起了雾", StringComparison.Ordinal))
                    current = M07ReturnVoyagePage.Fog;
                else if (line.StartsWith("你翻开名册", StringComparison.Ordinal))
                    current = M07ReturnVoyagePage.Roster;
                pages[current].Add(AsShown(line));
            }
            return pages;
        }

        private static string AsShown(string scriptLine)
        {
            foreach (string speaker in ScriptSpeakers)
            {
                string prefix = speaker + "：";
                if (scriptLine.StartsWith(prefix, StringComparison.Ordinal))
                {
                    string said = scriptLine.Substring(prefix.Length)
                        .Replace('“', '‘').Replace('”', '’');
                    return prefix + "“" + said + "”";
                }
            }
            return scriptLine;
        }

        [Test]
        public void VoyagePagesKeepEveryScriptLineVerbatimAndHaveTheirOwnEnglish()
        {
            Dictionary<M07ReturnVoyagePage, List<string>> script = ReadScriptVoyageLines();
            Assert.That(script[M07ReturnVoyagePage.CastOff].Any(l => l.Contains("下一班我来接")), Is.True);
            Assert.That(script[M07ReturnVoyagePage.CastOff].Any(l => l.Contains("这里的盐比临潮的苦")), Is.True);
            Assert.That(script[M07ReturnVoyagePage.RudderTenon].Count, Is.GreaterThanOrEqualTo(9));
            Assert.That(script[M07ReturnVoyagePage.Fog].Any(l => l.Contains("阿鸢")), Is.True);
            Assert.That(script[M07ReturnVoyagePage.Roster].Last(),
                Is.EqualTo("你把册子合上，抬头看海。下一班船要接谁，这本册子都记着。"));

            var root = new GameObject("M07 voyage verbatim");
            Dictionary<string, int> values = SeedVerifiedM06(
                M06RescuePlan.MinerShutdown, returneesToBook: 16, readyRescueBerths: 10);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string language = RpgUiLocalization.Language;
            M07ExtractionNightHost host = null;
            try
            {
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                host = new M07ExtractionNightHost(root.transform, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                M07ExtractionNightView view = host.ActiveView;
                Assert.That(view.Session.AYuanAboard, Is.True);
                SailTo(view, M07ReturnVoyagePage.CastOff);
                Assert.That(view.Session.TaoJiAboard, Is.True);

                foreach (M07ReturnVoyagePage page in new[]
                {
                    M07ReturnVoyagePage.CastOff, M07ReturnVoyagePage.RudderTenon,
                    M07ReturnVoyagePage.Fog, M07ReturnVoyagePage.Roster
                })
                {
                    Assert.That(view.Session.VoyagePage, Is.EqualTo(page));
                    string zh = PageText(view, RpgUiLocalization.Chinese);
                    foreach (string line in script[page])
                        Assert.That(zh, Does.Contain(line), $"{page} must keep the script line verbatim.");
                    // The old one-line cast-off summary is gone.
                    Assert.That(zh, Does.Not.Contain("船离了码头"), page.ToString());
                    Assert.That(zh, Does.Not.Contain("易达"), page.ToString());

                    string en = PageText(view, RpgUiLocalization.English);
                    Assert.That(en.Trim(), Is.Not.Empty, page.ToString());
                    Assert.That(HasCjk(en), Is.False, $"{page} English must not show Chinese text.");
                    Assert.That(en, Is.Not.EqualTo(zh), page.ToString());
                    Assert.That(en, Does.Not.Contain("Yida"), page.ToString());
                    Assert.That(HasCjk(view.Heading.text), Is.False, page.ToString());
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    view.AdvanceButton.onClick.Invoke();
                }
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(view.IsDisposed, Is.True);
            }
            finally
            {
                host?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void NextBoatPromiseAndWaiterRosterRequireVerifiedBerthShortfall()
        {
            string previousLanguage = RpgUiLocalization.Language;
            try
            {
                foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                foreach (bool hasWaiters in new[] { false, true })
                {
                    var root = new GameObject("M07 next-boat promise " + language + " " + hasWaiters);
                    Dictionary<string, int> values = SeedVerifiedM06(
                        M06RescuePlan.OfficialHandover,
                        returneesToBook: hasWaiters ? 16 : 8,
                        readyRescueBerths: 10);
                    Func<string, int> read = Reader(values);
                    Action<string, int> write = (k, v) => values[k] = v;
                    M07ExtractionNightHost host = null;
                    try
                    {
                        RpgUiLocalization.SetLanguage(language);
                        host = new M07ExtractionNightHost(root.transform, () => true, () => true, read, write);
                        Assert.That(host.TryOpen(), Is.True);
                        M07ExtractionNightView view = host.ActiveView;
                        Assert.That(view.Session.HasVerifiedNextBoatWaiters, Is.EqualTo(hasWaiters));

                        SailTo(view, M07ReturnVoyagePage.CastOff);
                        string castOff = PageText(view, language);
                        if (language == RpgUiLocalization.Chinese)
                        {
                            Assert.That(castOff.Contains("下一班我来接"), Is.EqualTo(hasWaiters));
                            Assert.That(castOff.Contains("岸上还有人在等"), Is.EqualTo(hasWaiters));
                        }
                        else
                        {
                            Assert.That(castOff.Contains("I'll come back for you on the next run."), Is.EqualTo(hasWaiters));
                            Assert.That(castOff.Contains("People are still waiting on shore"), Is.EqualTo(hasWaiters));
                        }

                        string locale = language == RpgUiLocalization.Chinese ? "zh" : "en";
                        string state = hasWaiters ? "shortfall" : "all-boarded";
                        string frame = "m07-next-boat-" + state + "-" + locale;
                        CaptureNextBoatBeat(view, frame + "-castoff", includeShortPortrait: true);
                        for (int step = 0; step < 3 && view.Session.VoyagePage != M07ReturnVoyagePage.Roster; step++)
                        {
                            ReadCurrentDialogue(view);
                            view.AdvanceButton.onClick.Invoke();
                        }
                        Assert.That(view.Session.VoyagePage, Is.EqualTo(M07ReturnVoyagePage.Roster));
                        string roster = PageText(view, language);
                        Assert.That(
                            language == RpgUiLocalization.Chinese
                                ? roster.Contains("愿意走、等下一班的")
                                : roster.Contains("waiting for the next boat"),
                            Is.EqualTo(hasWaiters));
                        CaptureNextBoatBeat(view, frame + "-roster", includeShortPortrait: true);
                    }
                    finally
                    {
                        host?.Dispose();
                        UnityEngine.Object.DestroyImmediate(root);
                    }
                }

                // An authored preview has no verified M04/M05 capacity snapshot,
                // so it must not invent a waiting group from facts it never read.
                var previewRoot = new GameObject("M07 next-boat unknown preview");
                Dictionary<string, int> previewValues = SeedVerifiedM06(
                    M06RescuePlan.OfficialHandover,
                    returneesToBook: 16, readyRescueBerths: 10);
                Func<string, int> previewRead = Reader(previewValues);
                Action<string, int> previewWrite = (k, v) => previewValues[k] = v;
                M07ExtractionNightView preview = null;
                try
                {
                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    Assert.That(M06RescuePlanFacts.TryRead(previewRead, out M06ReunionRecord? m06), Is.True);
                    var previewSession = new M07ExtractionNightSession(m06.Value);
                    Assert.That(previewSession.HasVerifiedNextBoatWaiters, Is.False);
                    preview = OpenSessionView(
                        previewRoot.transform, previewSession, previewRead, previewWrite, taoJiRescued: false);
                    SailTo(preview, M07ReturnVoyagePage.CastOff);
                    Assert.That(preview.Body.text, Does.Not.Contain("下一班我来接"));
                    Assert.That(preview.Body.text, Does.Not.Contain("岸上还有人在等"));
                    CaptureNextBoatBeat(preview, "m07-next-boat-unknown-zh-castoff");
                }
                finally
                {
                    preview?.Dispose();
                    UnityEngine.Object.DestroyImmediate(previewRoot);
                }
            }
            finally
            {
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }

        private static void CaptureNextBoatBeat(M07ExtractionNightView view, string filename,
            int height = 800, bool includeShortPortrait = false)
        {
            var canvas = view.Body.GetComponentInParent<Canvas>();
            Assert.That(canvas, Is.Not.Null);
            const int width = 320;
            view.LayoutForViewportAspect((float)width / height);
            Canvas.ForceUpdateCanvases();
            for (int i = 0; i < 16; i++)
            {
                view.Pager.RevealPage();
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, filename + "-" + (i + 1), width, height);
                bool more = view.Pager.HasMorePages;
                if (includeShortPortrait)
                {
                    var beforePage = view.Session.VoyagePage;
                    int beforeParagraph = view.Pager.PageIndex;
                    view.LayoutForViewportAspect(width / 568f);
                    Canvas.ForceUpdateCanvases();
                    // The pager keeps the button active so its size can be
                    // laid out, but its CanvasGroup suppresses pointer input.
                    var advance = view.AdvanceButton;
                    var group = advance.GetComponent<CanvasGroup>();
                    Assert.That(group, Is.Not.Null);
                    Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.EqualTo(more));
                    Assert.That(group.blocksRaycasts, Is.EqualTo(!more),
                        "Only the pager may receive pointer input until the current passage ends.");
                    if (more)
                    {
                        Assert.That(group.alpha, Is.Zero);
                    }
                    else
                    {
                        Assert.That(advance.gameObject.activeInHierarchy && advance.IsInteractable(), Is.True);
                        Assert.That(group.alpha, Is.EqualTo(1f));
                        var target = (RectTransform)advance.transform;
                        Assert.That(target.rect.height * width / RpgUiTheme.ReferenceWidth, Is.GreaterThanOrEqualTo(44f));
                    }
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, filename + "-320x568-" + (i + 1), width, 568);
                    view.LayoutForViewportAspect((float)width / height);
                    Assert.That(view.Session.VoyagePage, Is.EqualTo(beforePage));
                    Assert.That(view.Pager.PageIndex, Is.EqualTo(beforeParagraph));
                }
                if (!more)
                    return;
                view.Pager.NextButton.onClick.Invoke();
            }
            Assert.Fail("The native portrait comparison must capture every page of the voyage beat.");
        }

        [Test]
        public void ForcedLiangConfrontationPlaysAtThePierAndCommitsOnlyAfterThePlayerPersists()
        {
            string previousLanguage = RpgUiLocalization.Language;
            foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
            {
                bool chinese = language == RpgUiLocalization.Chinese;
                var root = new GameObject("M07 Liang force confrontation " + language);
                Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.CargoCover);
                Func<string, int> read = Reader(values);
                Action<string, int> write = (k, v) => values[k] = v;
                M07ExtractionNightView view = null;
                try
                {
                    RpgUiLocalization.SetLanguage(language);
                    Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out M07ExtractionNightSession session), Is.True);
                    view = OpenSessionView(root.transform, session, read, write, taoJiRescued: false);
                    AdvanceToDockRollCall(view);
                    ReadCurrentDialogue(view);

                    view.LiangForceButton.onClick.Invoke();
                    Assert.That(view.IsLiangForceConfrontationVisible, Is.True);
                    ReadCurrentDialogue(view);
                    string confrontation = view.Body.text;
                    StringAssert.Contains(chinese ? "沈砾一步跨过来" : "Shen Li steps across", confrontation);
                    StringAssert.Contains(chinese ? "他答了‘在’，走不走由他自己定。" : "He answered 'Here.' Whether he goes is his decision.", confrontation);
                    Assert.That(read(M07ExtractionFacts.ConfirmedKey), Is.Zero, "Shen Li's objection is played before the extraction record commits.");

                    view.LiangForceBackDownButton.onClick.Invoke();
                    Assert.That(view.IsLiangForceConfrontationVisible, Is.False);
                    Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
                    Assert.That(read(M07ExtractionFacts.ConfirmedKey), Is.Zero, "Backing down leaves the roll call open and does not save a forced outcome.");

                    ReadCurrentDialogue(view);
                    view.LiangForceButton.onClick.Invoke();
                    ReadCurrentDialogue(view);
                    view.LiangForcePersistButton.onClick.Invoke();
                    Assert.That(view.IsLiangForceResultVisible, Is.True);
                    ReadCurrentDialogue(view);
                    string result = view.Body.text;
                    StringAssert.Contains(chinese ? "沈砾在他的名字旁写下“本人不愿，被强带”" : "Shen Li writes \"Unwilling, taken aboard by force\" beside his name", result);
                    Assert.That(read(M07ExtractionFacts.ConfirmedKey), Is.Zero, "The boarding consequence is read before the roll-call commit.");

                    view.AdvanceButton.onClick.Invoke();
                    Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
                    Assert.That(read(M07ExtractionFacts.ConfirmedKey), Is.EqualTo(1));
                    Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                    Assert.That(saved.HasValue, Is.True);
                    Assert.That(saved.Value.LiangChoice, Is.EqualTo(M07LiangChoice.ForcedToBoard));

                    ReadCurrentDialogue(view);
                    string castOff = view.Body.text;
                    StringAssert.DoesNotContain(chinese ? "沈砾一步跨过来" : "Shen Li steps across", castOff, "The confrontation belongs to the dock roll call, not the later voyage page.");
                }
                finally
                {
                    view?.Dispose();
                    RpgUiLocalization.SetLanguage(previousLanguage);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }
        [Test]
        public void CaptureForcedLiangAtThePierInBothLanguagesBeforeAnyRecordIsWritten()
        {
            string previousLanguage = RpgUiLocalization.Language;
            foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
            {
                var root = new GameObject("M07 Liang native portrait evidence");
                Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.CargoCover);
                Func<string, int> read = Reader(values);
                M07ExtractionNightView view = null;
                try
                {
                    RpgUiLocalization.SetLanguage(language);
                    Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out M07ExtractionNightSession session), Is.True);
                    view = OpenSessionView(root.transform, session, read, (key, value) => values[key] = value, taoJiRescued: false);
                    view.LayoutForViewportAspect(320f / 800f);
                    AdvanceToDockRollCall(view);
                    ReadCurrentDialogue(view);
                    string locale = language == RpgUiLocalization.Chinese ? "zh" : "en";

                    view.LiangForceButton.onClick.Invoke();
                    Assert.That(view.IsLiangForceConfrontationVisible, Is.True);
                    CaptureNextBoatBeat(view, "m07-liang-objection-portrait-" + locale);
                    Assert.That(view.LiangForceBackDownButton.IsInteractable(), Is.True);
                    Assert.That(view.LiangForcePersistButton.IsInteractable(), Is.True);
                    Assert.That(read(M07ExtractionFacts.ConfirmedKey), Is.Zero);

                    view.LiangForceBackDownButton.onClick.Invoke();
                    Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.DockRollCall));
                    Assert.That(read(M07ExtractionFacts.ConfirmedKey), Is.Zero);
                    ReadCurrentDialogue(view);

                    view.LiangForceButton.onClick.Invoke();
                    ReadCurrentDialogue(view);
                    view.LiangForcePersistButton.onClick.Invoke();
                    Assert.That(view.IsLiangForceResultVisible, Is.True);
                    CaptureNextBoatBeat(view, "m07-liang-result-portrait-" + locale);
                    Assert.That(view.AdvanceButton.IsInteractable(), Is.True);
                    Assert.That(read(M07ExtractionFacts.ConfirmedKey), Is.Zero);
                    CaptureNextBoatBeat(view, "m07-liang-result-short-portrait-" + locale, height: 568);
                    Assert.That(view.IsLiangForceResultVisible, Is.True);
                    Assert.That(view.AdvanceButton.IsInteractable(), Is.True);
                    Assert.That(read(M07ExtractionFacts.ConfirmedKey), Is.Zero,
                        "Changing the viewport and reading the consequence must not settle the roll call.");
                    Assert.That(view.AdvanceButton.GetComponentInChildren<Text>(true).fontSize, Is.EqualTo(36));
                    view.AdvanceButton.onClick.Invoke();
                    Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
                    Assert.That(read(M07ExtractionFacts.ConfirmedKey), Is.EqualTo(1));
                }
                finally
                {
                    view?.Dispose();
                    RpgUiLocalization.SetLanguage(previousLanguage);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        // ---------------------------------------------------------- order

        [Test]
        public void RollCallCommitsTheRecordThenFourVoyagePagesPrecedeTheVoyageMark()
        {
            var root = new GameObject("M07 voyage order");
            Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M07ExtractionNightHost host = null;
            try
            {
                host = new M07ExtractionNightHost(root.transform, () => true, () => true, read, write);
                Assert.That(host.TryOpen(), Is.True);
                M07ExtractionNightView view = host.ActiveView;
                AdvanceToDockRollCall(view);
                Assert.That(M07ExtractionFacts.HasAnyPersistedFacts(read), Is.False);

                view.LiangStayButton.onClick.Invoke();
                // The record is committed at the roll call, before the voyage.
                Assert.That(host.IsCompleted, Is.True);
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.HasValue && saved.Value.TaoJiRescued, Is.True);
                Assert.That(host.ActiveView, Is.SameAs(view), "The view stays open for the voyage home.");
                Assert.That(view.IsDisposed, Is.False);

                var seen = new List<M07ReturnVoyagePage>();
                while (view.Session.Stage == M07ExtractionStage.ReturnVoyage)
                {
                    seen.Add(view.Session.VoyagePage);
                    Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.Zero,
                        $"Nothing marks the voyage before its roster closes ({view.Session.VoyagePage}).");
                    Assert.That(host.IsReturnVoyageCompleted, Is.False);
                    Assert.That(view.AdvanceButton.gameObject.activeSelf, Is.True);
                    Assert.That(view.AdvanceButton.IsInteractable(), Is.True);
                    Assert.That(seen.Count, Is.LessThanOrEqualTo(4));
                    view.AdvanceButton.onClick.Invoke();
                }
                Assert.That(seen, Is.EqualTo(new[]
                {
                    M07ReturnVoyagePage.CastOff, M07ReturnVoyagePage.RudderTenon,
                    M07ReturnVoyagePage.Fog, M07ReturnVoyagePage.Roster
                }));
                Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.Completed));
                Assert.That(view.Session.ReturnVoyageOutcome,
                    Is.EqualTo(M07ReturnVoyageOutcome.PlayedWithTaoJiAtRudder));
                Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.EqualTo(2));
                Assert.That(host.IsReturnVoyageCompleted, Is.True);
                Assert.That(host.ActiveView, Is.Null);
                Assert.That(view.IsDisposed, Is.True);
                Assert.That(HasNamedChild(root, "M07 extraction night canvas"), Is.False);
            }
            finally
            {
                host?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // ---------------------------------------------------------- pages

        [Test]
        public void RudderPageFollowsTheSavedRollCallNotTheLiveSceneCallback()
        {
            foreach (bool rescuedAtRollCall in new[] { true, false })
            {
                var root = new GameObject("M07 voyage rudder " + rescuedAtRollCall);
                Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.CargoCover);
                Func<string, int> read = Reader(values);
                Action<string, int> write = (k, v) => values[k] = v;
                string language = RpgUiLocalization.Language;
                bool liveTaoJi = rescuedAtRollCall;
                M07ExtractionNightHost host = null;
                try
                {
                    host = new M07ExtractionNightHost(root.transform, () => true, () => liveTaoJi, read, write);
                    Assert.That(host.TryOpen(), Is.True);
                    M07ExtractionNightView view = host.ActiveView;
                    SailTo(view, M07ReturnVoyagePage.CastOff);
                    // The scene changes its mind after the roll call: the
                    // voyage still follows what was saved.
                    liveTaoJi = !rescuedAtRollCall;
                    view.AdvanceButton.onClick.Invoke();
                    Assert.That(view.Session.VoyagePage, Is.EqualTo(M07ReturnVoyagePage.RudderTenon));
                    Assert.That(view.Session.TaoJiAboard, Is.EqualTo(rescuedAtRollCall));

                    string zh = PageText(view, RpgUiLocalization.Chinese);
                    string en = PageText(view, RpgUiLocalization.English);
                    Assert.That(zh, Does.Contain("舵手忽然骂了一声"));
                    if (rescuedAtRollCall)
                    {
                        Assert.That(zh, Does.Contain("陶霁：“家里缺个会修东西的人。”"));
                        Assert.That(zh, Does.Contain("三遍，一遍比一遍轻"));
                        Assert.That(zh, Does.Contain("陶霁：“这舵榫我又紧了一遍。”"));
                        Assert.That(zh, Does.Contain("沈砾：“……手艺行。”"));
                        Assert.That(en, Does.Contain("Tao Ji: \"Home's short of someone who can fix things.\""));
                        Assert.That(en, Does.Contain("Shen Li: \"...Decent work.\""));
                    }
                    else
                    {
                        foreach (string absent in new[] { "陶霁", "家里缺个", "舵榫我又紧", "手艺行" })
                            Assert.That(zh, Does.Not.Contain(absent));
                        Assert.That(zh, Does.Contain("船工"));
                        Assert.That(en, Does.Not.Contain("Tao Ji"));
                        Assert.That(en, Does.Contain("deckhand"));
                    }

                    view.AdvanceButton.onClick.Invoke();
                    view.AdvanceButton.onClick.Invoke();
                    view.AdvanceButton.onClick.Invoke();
                    Assert.That(host.ActiveView, Is.Null);
                    Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.EqualTo(rescuedAtRollCall
                        ? (int)M07ReturnVoyageOutcome.PlayedWithTaoJiAtRudder
                        : (int)M07ReturnVoyageOutcome.PlayedWithoutTaoJi));
                    Assert.That(M07ExtractionFacts.TryReadReturnVoyage(read, out M07ReturnVoyageOutcome outcome), Is.True);
                    Assert.That(outcome, Is.EqualTo(rescuedAtRollCall
                        ? M07ReturnVoyageOutcome.PlayedWithTaoJiAtRudder
                        : M07ReturnVoyageOutcome.PlayedWithoutTaoJi));
                }
                finally
                {
                    host?.Dispose();
                    RpgUiLocalization.SetLanguage(language);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void FogPageSingsWithAYuanOnlyWhenTheM05LandingReads()
        {
            foreach (bool fromSaves in new[] { true, false })
            {
                var root = new GameObject("M07 voyage fog " + fromSaves);
                Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.OfficialHandover);
                Func<string, int> read = Reader(values);
                Action<string, int> write = (k, v) => values[k] = v;
                string language = RpgUiLocalization.Language;
                M07ExtractionNightView view = null;
                try
                {
                    M07ExtractionNightSession session;
                    if (fromSaves)
                    {
                        Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out session), Is.True);
                    }
                    else
                    {
                        // An authored preview has no M05 landing to read.
                        Assert.That(M06RescuePlanFacts.TryRead(read, out M06ReunionRecord? m06), Is.True);
                        session = new M07ExtractionNightSession(m06.Value);
                    }
                    Assert.That(session.AYuanAboard, Is.EqualTo(fromSaves));
                    view = OpenSessionView(root.transform, session, read, write, taoJiRescued: true);
                    SailTo(view, M07ReturnVoyagePage.Fog);

                    string zh = PageText(view, RpgUiLocalization.Chinese);
                    string en = PageText(view, RpgUiLocalization.English);
                    Assert.That(zh, Does.Contain("欧林：“别叫我的名字。”"));
                    Assert.That(zh, Does.Contain("沈砾：“我叫的是‘老欧’。”"));
                    Assert.That(zh, Does.Contain("小七：“海没有边，天也没有边，那它们是怎么分开的？”"));
                    Assert.That(zh, Does.Contain("没有人答得上来。"));
                    Assert.That(en, Does.Contain("Old Ou"));
                    Assert.That(en, Does.Contain("No one can answer him."));
                    if (fromSaves)
                    {
                        Assert.That(zh, Does.Contain(
                            "没有人答得上来。船尾传来弦声，阿鸢在唱那首歌，又是一个新的版本，这一回的词你一句也没听过。"));
                        Assert.That(en, Does.Contain("A Yuan is singing that song again"));
                    }
                    else
                    {
                        Assert.That(zh, Does.Not.Contain("阿鸢"));
                        Assert.That(zh, Does.Not.Contain("弦声"));
                        Assert.That(en, Does.Not.Contain("A Yuan"));
                    }
                }
                finally
                {
                    view?.Dispose();
                    RpgUiLocalization.SetLanguage(language);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void RosterPageRecordsUncleLiangAndTheUpperLevelOnlyAsTheyHappened()
        {
            var cases = new[]
            {
                (Plan: M06RescuePlan.MinerShutdown, Liang: M07LiangChoice.StayOnIsland),
                (Plan: M06RescuePlan.OfficialHandover, Liang: M07LiangChoice.PersuadedToLeave),
                (Plan: M06RescuePlan.CargoCover, Liang: M07LiangChoice.ForcedToBoard)
            };
            const string ledger = "已经离岛的人，一个一个注上航次；在海上的，记作在途，等靠了岸再补上去了哪里。";
            const string closing = "你把册子合上，抬头看海。下一班船要接谁，这本册子都记着。";
            foreach (var c in cases)
            {
                var root = new GameObject("M07 voyage roster " + c.Liang);
                // CargoCover defaults Yida to TakeAlong when no official handover is available.
                // Reserve two verified spare berths so this roster case can also board Liang.
                int readyPlayerBerths = c.Liang == M07LiangChoice.ForcedToBoard ? 11 : 10;
                Dictionary<string, int> values = SeedVerifiedM06(
                    c.Plan, returneesToBook: 16, readyRescueBerths: readyPlayerBerths,
                    receiverVesselReadyBerths: c.Liang == M07LiangChoice.StayOnIsland ? 0 : 7);
                Func<string, int> read = Reader(values);
                Action<string, int> write = (k, v) => values[k] = v;
                string language = RpgUiLocalization.Language;
                M07ExtractionNightView view = null;
                try
                {
                    Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                    view = OpenSessionView(root.transform, session, read, write, taoJiRescued: false);
                    SailTo(view, M07ReturnVoyagePage.Roster, c.Liang);
                    Assert.That(session.CompletedRecord.Value.LiangChoice, Is.EqualTo(c.Liang));

                    string zh = PageText(view, RpgUiLocalization.Chinese);
                    string en = PageText(view, RpgUiLocalization.English);
                    Assert.That(zh, Does.StartWith("你翻开名册。"));
                    Assert.That(zh, Does.Contain(ledger));
                    Assert.That(zh, Does.Contain("这一班 300 人离岛，记作在途。"));
                    Assert.That(en, Does.Contain("This run takes 300 people off the island, all marked in transit."));
                    Assert.That(zh.TrimEnd(), Does.EndWith(closing));
                    Assert.That(zh, Does.Not.Contain("易达"));
                    Assert.That(en, Does.Not.Contain("Yida"));
                    Assert.That(zh, Does.Contain("欧林：随本船回航，已登船。"));
                    Assert.That(zh, Does.Contain("小七（七十二）：随本船回航，已登船。"));
                    Assert.That(zh, Does.Contain("沈砾：随本船回航。"));
                    Assert.That(zh, Does.Contain("阿鸢：随本船回航。"));
                    Assert.That(en, Does.Contain("Oulin: aboard the player's vessel"));
                    Assert.That(en, Does.Contain("Shen Li: aboard the player's vessel"));
                    Assert.That(en, Does.Contain("A Yuan: aboard the player's vessel."));
                    Assert.That(zh, Does.Contain("陶霁：未在跳板前找到，保留最后一次核实的线索。"));
                    Assert.That(en, Does.Contain("Tao Ji: not found at the gangway"));

                    bool upperLevel = c.Plan == M06RescuePlan.MinerShutdown;
                    Assert.That(zh.Contains("撤到上层的五百人另记一页。"), Is.EqualTo(upperLevel));
                    Assert.That(en.Contains("The five hundred moved up to the upper level"), Is.EqualTo(upperLevel));

                    switch (c.Liang)
                    {
                        case M07LiangChoice.StayOnIsland:
                            Assert.That(zh, Does.Contain(
                                "还在岛上的人分开记：梁伯那样自己愿意留下的；愿意走、等下一班的；身在别的营区、这一回没能碰上的。还有几行，你只写得出最后一次有人见到他们的地方。"));
                            Assert.That(zh, Does.Contain("本人愿留"));
                            Assert.That(en, Does.Contain("like Uncle Liang"));
                            break;
                        case M07LiangChoice.PersuadedToLeave:
                            Assert.That(zh, Does.Not.Contain("梁伯那样自己愿意留下的"));
                            Assert.That(zh, Does.Contain("梁伯那一行写着：本人点头，上了船。"));
                            Assert.That(en, Does.Not.Contain("like Uncle Liang"));
                            Assert.That(en, Does.Contain("Willing, went aboard."));
                            break;
                        default:
                            Assert.That(zh, Does.Not.Contain("梁伯那样自己愿意留下的"));
                            Assert.That(zh, Does.Contain("沈砾写的那行“本人不愿，被强带”还在；他坐在船尾，一路没同你说话"));
                            Assert.That(en, Does.Contain("Unwilling, taken aboard by force"));
                            break;
                    }

                    RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                    view.AdvanceButton.onClick.Invoke();
                    Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.Completed));
                    Assert.That(read(M07ExtractionFacts.ReturnVoyageKey),
                        Is.EqualTo((int)M07ReturnVoyageOutcome.PlayedWithoutTaoJi));
                }
                finally
                {
                    view?.Dispose();
                    RpgUiLocalization.SetLanguage(language);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void NamedRescueManifestKeepsIndividualConsentAndVesselDestinations()
        {
            var receiverVessel = new M07ExtractionRecord(
                M07ExecutedRoute.CargoCover,
                M07PumpShutdownState.KeptRunning,
                M07RouteCostFlags.FreightCapacityLoss,
                boardedFirstBatchCount: 200,
                lowerLevelEvacuatedCount: 0,
                M07RusFate.Fled,
                M07LedgerState.Preserved,
                M07LiangChoice.ForcedToBoard,
                M07YidaChoice.HandToInspector,
                taoJiRescued: true,
                M07TaoJiVesselAssignment.ReceiverVessel);

            M07NamedRescueManifestEntry[] entries =
                M07NamedRescueManifest.Build(receiverVessel, aYuanAboard: true);
            Assert.That(entries.Select(e => e.Person), Is.EqualTo(new[]
            {
                M07ManifestPerson.Liang,
                M07ManifestPerson.Oulin,
                M07ManifestPerson.TaoJi,
                M07ManifestPerson.XiaoqiSeventyTwo,
                M07ManifestPerson.ShenLi,
                M07ManifestPerson.AYuan
            }));

            M07NamedRescueManifestEntry liang = entries.Single(
                e => e.Person == M07ManifestPerson.Liang);
            Assert.That(liang.Status, Is.EqualTo(M07ManifestStatus.Aboard));
            Assert.That(liang.Destination, Is.EqualTo(M07ManifestDestination.PlayerVessel));
            Assert.That(liang.WasTakenAgainstWill, Is.True);

            M07NamedRescueManifestEntry taoJi = entries.Single(
                e => e.Person == M07ManifestPerson.TaoJi);
            Assert.That(taoJi.Status, Is.EqualTo(M07ManifestStatus.Aboard));
            Assert.That(taoJi.Destination, Is.EqualTo(M07ManifestDestination.ReceiverVessel));

            Assert.That(M07NamedRescueManifest.Build(receiverVessel, aYuanAboard: false)
                .Any(e => e.Person == M07ManifestPerson.AYuan), Is.False);

            var waitingNextRun = new M07ExtractionRecord(
                M07ExecutedRoute.CargoCover,
                M07PumpShutdownState.KeptRunning,
                M07RouteCostFlags.FreightCapacityLoss,
                boardedFirstBatchCount: 200,
                lowerLevelEvacuatedCount: 0,
                M07RusFate.Fled,
                M07LedgerState.Preserved,
                M07LiangChoice.PersuadedToLeave,
                M07YidaChoice.LeaveBehind,
                taoJiRescued: false,
                M07TaoJiVesselAssignment.WaitingNextRun);
            M07NamedRescueManifestEntry[] waiting =
                M07NamedRescueManifest.Build(waitingNextRun, aYuanAboard: false);
            Assert.That(waiting.Single(e => e.Person == M07ManifestPerson.Liang).Status,
                Is.EqualTo(M07ManifestStatus.Aboard));
            Assert.That(waiting.Single(e => e.Person == M07ManifestPerson.TaoJi).Status,
                Is.EqualTo(M07ManifestStatus.WaitingNextRun));
            Assert.That(waiting.Single(e => e.Person == M07ManifestPerson.TaoJi).Destination,
                Is.EqualTo(M07ManifestDestination.NextRun));

            var notFound = new M07ExtractionRecord(
                M07ExecutedRoute.CargoCover,
                M07PumpShutdownState.KeptRunning,
                M07RouteCostFlags.FreightCapacityLoss,
                boardedFirstBatchCount: 200,
                lowerLevelEvacuatedCount: 0,
                M07RusFate.Fled,
                M07LedgerState.Preserved,
                M07LiangChoice.StayOnIsland,
                M07YidaChoice.LeaveBehind,
                taoJiRescued: false,
                M07TaoJiVesselAssignment.NotBoarded);
            M07NamedRescueManifestEntry taoJiNotFound = M07NamedRescueManifest.Build(
                notFound, aYuanAboard: false).Single(e => e.Person == M07ManifestPerson.TaoJi);
            Assert.That(taoJiNotFound.Status, Is.EqualTo(M07ManifestStatus.NotFound));
            Assert.That(taoJiNotFound.Destination, Is.EqualTo(M07ManifestDestination.Unknown));
        }

        // ---------------------------------------------------------- facts

        [Test]
        public void VoyageMarkIsIdempotentBoundToTheSavedVoyageAndRefusesAnotherValue()
        {
            // Commit-then-throw retry: the identical mark is accepted
            // without writing it again.
            {
                Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.OfficialHandover);
                Func<string, int> read = Reader(values);
                int markWrites = 0;
                Action<string, int> write = (k, v) =>
                {
                    if (k == M07ExtractionFacts.ReturnVoyageKey) markWrites++;
                    values[k] = v;
                };
                M07ExtractionNightSession session = SessionAtRoster(read, write, taoJiRescued: true);
                values[M07ExtractionFacts.ReturnVoyageKey] = 2;
                Assert.That(session.TryCompleteReturnVoyage(read, write), Is.True);
                Assert.That(markWrites, Is.Zero);
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.Completed));
            }

            // Another stored value is never overwritten or acknowledged.
            {
                Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.OfficialHandover);
                Func<string, int> read = Reader(values);
                Action<string, int> write = (k, v) => values[k] = v;
                M07ExtractionNightSession session = SessionAtRoster(read, write, taoJiRescued: true);
                values[M07ExtractionFacts.ReturnVoyageKey] = 1;
                Assert.That(session.TryCompleteReturnVoyage(read, write), Is.False);
                Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.EqualTo(1));
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
            }

            // A new arrival after the roll call: the old voyage cannot mark it.
            {
                Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.OfficialHandover);
                Func<string, int> read = Reader(values);
                Action<string, int> write = (k, v) => values[k] = v;
                M07ExtractionNightSession session = SessionAtRoster(read, write, taoJiRescued: false);
                values[M05LandingFacts.ArrivalSequenceKey] = read(M05LandingFacts.ArrivalSequenceKey) + 1;
                Assert.That(session.TryCompleteReturnVoyage(read, write), Is.False);
                Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.Zero);
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
            }

            // The roster closes only on the roster page.
            {
                Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.OfficialHandover);
                Func<string, int> read = Reader(values);
                Action<string, int> write = (k, v) => values[k] = v;
                Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                Assert.Throws<InvalidOperationException>(() => session.AdvanceReturnVoyagePage());
                CompleteNight(session, read, write, taoJiRescued: true);
                Assert.Throws<InvalidOperationException>(() => session.TryCompleteReturnVoyage(read, write));
                session.AdvanceReturnVoyagePage();
                session.AdvanceReturnVoyagePage();
                session.AdvanceReturnVoyagePage();
                Assert.Throws<InvalidOperationException>(() => session.AdvanceReturnVoyagePage());
                Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.Zero);
            }
        }

        private static void CompleteNight(M07ExtractionNightSession session,
            Func<string, int> read, Action<string, int> write, bool taoJiRescued)
        {
            session.ExecuteRoute(blockedInField: false, boardedFirstBatchCount: 300);
            session.AdvanceTunnelOpening();
            session.ResolveRusConfrontation(M07RusFate.Arrested, M07LedgerState.Preserved);
            session.AdvanceReturnLettersCheck();
            Assert.That(session.TryCompleteDockRollCall(M07LiangChoice.StayOnIsland,
                M07YidaChoice.HandToInspector, taoJiRescued, read, write), Is.True);
            Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
        }

        private static M07ExtractionNightSession SessionAtRoster(
            Func<string, int> read, Action<string, int> write, bool taoJiRescued)
        {
            Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);
            CompleteNight(session, read, write, taoJiRescued);
            session.AdvanceReturnVoyagePage();
            session.AdvanceReturnVoyagePage();
            session.AdvanceReturnVoyagePage();
            Assert.That(session.VoyagePage, Is.EqualTo(M07ReturnVoyagePage.Roster));
            return session;
        }

        [Test]
        public void InterruptedVoyageMarkKeepsTheRosterOpenForTheSameRetry()
        {
            foreach (bool commitBeforeThrow in new[] { false, true })
            {
                var root = new GameObject("M07 voyage mark retry " + commitBeforeThrow);
                Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.MinerShutdown);
                Func<string, int> read = Reader(values);
                int failures = 0, markWrites = 0;
                Action<string, int> unstable = (k, v) =>
                {
                    bool mark = k == M07ExtractionFacts.ReturnVoyageKey;
                    if (mark && !commitBeforeThrow && failures++ == 0)
                        throw new InvalidOperationException("Interrupted voyage save");
                    values[k] = v;
                    if (mark) markWrites++;
                    if (mark && commitBeforeThrow && failures++ == 0)
                        throw new InvalidOperationException("Lost ack after the voyage mark");
                };
                M07ExtractionNightHost host = null;
                try
                {
                    host = new M07ExtractionNightHost(root.transform, () => true, () => true, read, unstable);
                    Assert.That(host.TryOpen(), Is.True);
                    M07ExtractionNightView view = host.ActiveView;
                    SailTo(view, M07ReturnVoyagePage.Roster);

                    Assert.Throws<InvalidOperationException>(() => view.AdvanceButton.onClick.Invoke());
                    Assert.That(host.ActiveView, Is.SameAs(view));
                    Assert.That(view.IsDisposed, Is.False);
                    Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
                    Assert.That(view.Session.VoyagePage, Is.EqualTo(M07ReturnVoyagePage.Roster));
                    Assert.That(view.AdvanceButton.IsInteractable(), Is.True,
                        "The roster can be closed again after a failed save.");
                    Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.EqualTo(commitBeforeThrow ? 2 : 0));

                    view.AdvanceButton.onClick.Invoke();
                    Assert.That(host.ActiveView, Is.Null);
                    Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.Completed));
                    Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.EqualTo(2));
                    Assert.That(markWrites, Is.EqualTo(1), "The mark is written once.");
                }
                finally
                {
                    host?.Dispose();
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void NewVoyageResetsClearTheMarkAndAnOrphanedMarkCountsAsPersisted()
        {
            Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;

            M07ExtractionNightSession session = SessionAtRoster(read, write, taoJiRescued: false);
            Assert.That(M07ExtractionFacts.TryReadReturnVoyage(read, out M07ReturnVoyageOutcome before), Is.True);
            Assert.That(before, Is.EqualTo(M07ReturnVoyageOutcome.NotPlayed),
                "A save from before the voyage reads as not played.");
            Assert.That(session.TryCompleteReturnVoyage(read, write), Is.True);
            Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.EqualTo(1));

            // Tao Ji at the rudder is only valid when the roll call rescued her.
            values[M07ExtractionFacts.ReturnVoyageKey] = 2;
            Assert.That(M07ExtractionFacts.TryReadReturnVoyage(read, out _), Is.False);
            values[M07ExtractionFacts.ReturnVoyageKey] = 3;
            Assert.That(M07ExtractionFacts.TryReadReturnVoyage(read, out _), Is.False);
            values[M07ExtractionFacts.ReturnVoyageKey] = 1;
            Assert.That(M07ExtractionFacts.TryReadReturnVoyage(read, out M07ReturnVoyageOutcome played), Is.True);
            Assert.That(played, Is.EqualTo(M07ReturnVoyageOutcome.PlayedWithoutTaoJi));

            // Both new-voyage resets clear it through M07ExtractionFacts.
            Assert.That(ReturnStoryLedger.TryResetAllDownstreamVoyageFacts(write), Is.True);
            Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.Zero);
            values[M07ExtractionFacts.ReturnVoyageKey] = 2;
            Assert.That(ReturnOpeningContinuation.TryResetPreviousOutboundFacts(write), Is.True);
            Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.Zero);

            // A mark left by a torn reset (no confirmed extraction) is
            // persisted M07 state: it blocks a fresh M06/M07 settlement until
            // an explicit reset, and is never read as played.
            values[M07ExtractionFacts.ReturnVoyageKey] = 1;
            Assert.That(M07ExtractionFacts.HasAnyPersistedFacts(read), Is.True);
            Assert.That(M06RescuePlanFacts.HasOrphanedDownstreamFacts(read), Is.True);
            Assert.That(M07ExtractionFacts.TryReadReturnVoyage(read, out _), Is.False);
            Assert.That(M07ExtractionFacts.TryRecordReturnVoyage(read, write), Is.False);
            Assert.That(M07ExtractionFacts.TryResetForNewVoyage(write), Is.True);
            Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.Zero);
            Assert.That(M07ExtractionFacts.HasAnyPersistedFacts(read), Is.False);
        }

        // ---------------------------------------------------- M06 backdrop

        private static Camera CreateCamera(GameObject root)
        {
            var cameraGo = new GameObject("M07 voyage camera", typeof(Camera));
            cameraGo.transform.SetParent(root.transform, false);
            var camera = cameraGo.GetComponent<Camera>();
            camera.orthographic = true;
            return camera;
        }

        private static M07ExtractionNightView OpenM07FromPump(M06MineCampSceneHost sceneHost)
        {
            Assert.That(sceneHost.Exploration.TryPlaceAtWalkableTile(new Vector2Int(54, 35)), Is.True);
            Assert.That(sceneHost.Exploration.TryInteractAtCurrentPosition(), Is.True);
            Assert.That(sceneHost.ActiveExtractionNight?.ActiveView, Is.Not.Null);
            return sceneHost.ActiveExtractionNight.ActiveView;
        }

        [Test]
        public void VoyageHidesTheFrozenCampBehindTheFogSeaAndHandsOffOnlyAfterTheRoster()
        {
            var root = new GameObject("M07 voyage backdrop");
            Camera camera = CreateCamera(root);
            Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M06MineCampSceneHost sceneHost = null;
            try
            {
                int exits = 0;
                sceneHost = new M06MineCampSceneHost(root.transform, camera, read, write, () => exits++);
                M07ExtractionNightView view = OpenM07FromPump(sceneHost);
                M06MineCampExplorationHost camp = sceneHost.Exploration;
                Assert.That(view.VoyageSea, Is.Null, "No sea while the night is on the camp.");
                Assert.That(camp.ChunkRenderer.RootObject.activeInHierarchy, Is.True);

                AdvanceToDockRollCall(view);
                view.LiangStayButton.onClick.Invoke();
                sceneHost.Tick(0.016f);

                // The camp is hidden (not disposed) and its HUD stays off.
                Assert.That(sceneHost.IsCampHiddenForVoyage, Is.True);
                Assert.That(sceneHost.Exploration, Is.SameAs(camp));
                Assert.That(camp.IsDisposed, Is.False);
                Assert.That(sceneHost.CameraRig, Is.Not.Null);
                Assert.That(camp.ChunkRenderer.RootObject.activeInHierarchy, Is.False);
                Assert.That(camp.HeroVisual.ActorObject.activeInHierarchy, Is.False);
                Assert.That(camp.DistrictBanner.gameObject.activeInHierarchy, Is.False);
                Assert.That(camp.PromptBanner.gameObject.activeInHierarchy, Is.False);
                Assert.That(camp.MinimapHud.Panel.gameObject.activeInHierarchy, Is.False);

                // The boat sails on the sea card with no crossing to listen through.
                FogSeaStage sea = view.VoyageSea;
                Assert.That(sea, Is.Not.Null);
                Assert.That(sea.Root.gameObject.activeInHierarchy, Is.True);
                Assert.That(sea.Ship.gameObject.activeInHierarchy, Is.EqualTo(sea.Ship.sprite != null));
                Assert.That(sea.FaintSound.gameObject.activeSelf, Is.False);
                Assert.That(sea.ReefSurf == null || !sea.ReefSurf.gameObject.activeSelf, Is.True);
                Assert.That(sea.ShipLamp.gameObject.activeSelf, Is.False);
                Assert.That(view.VoyageBackdrop.gameObject.activeInHierarchy, Is.True);
                Assert.That(HasNamedChild(root, "Fog listening canvas"), Is.False);
                Assert.That(root.GetComponentsInChildren<FogSeaMotion>(true).Length, Is.EqualTo(1));
                // One title on screen: the M07 heading. No other canvas
                // (camp HUD, minimap) shows any text.
                Assert.That(root.GetComponentsInChildren<Canvas>(false)
                    .Where(c => c.isActiveAndEnabled && c.isRootCanvas &&
                        c.GetComponentsInChildren<Text>(false).Any(t => t.isActiveAndEnabled))
                    .Select(c => c.name), Is.EquivalentTo(new[] { "M07 extraction night canvas" }));

                var densities = new List<float>();
                while (view.Session.Stage == M07ExtractionStage.ReturnVoyage)
                {
                    sceneHost.Tick(0.016f);
                    Assert.That(sceneHost.ActiveCampaignEntry, Is.Null,
                        "M08 waits until the roster closes.");
                    Assert.That(sceneHost.Exploration, Is.SameAs(camp));
                    densities.Add(sea.FogDensity);
                    Assert.That(sea.FogDensity, Is.EqualTo(
                        M07ExtractionNightView.VoyageFogDensity(view.Session.VoyagePage)));
                    Assert.That(sea.FaintSound.gameObject.activeSelf, Is.False);
                    Assert.That(sea.ShipLamp.gameObject.activeSelf, Is.False);
                    view.AdvanceButton.onClick.Invoke();
                }
                Assert.That(densities, Is.EqualTo(new[] { 0f, 0f, 0.5f, 0f }));
                Assert.That(sceneHost.ActiveExtractionNight.ActiveView, Is.Null);
                Assert.That(sceneHost.Exploration, Is.SameAs(camp), "The camp ends with M07, on the next tick.");

                sceneHost.Tick(0.016f);
                Assert.That(sceneHost.ActiveExtractionNight, Is.Null);
                Assert.That(camp.IsDisposed, Is.True);
                Assert.That(sceneHost.Exploration, Is.Null);
                Assert.That(sceneHost.CameraRig, Is.Null);
                Assert.That(sceneHost.IsCampHiddenForVoyage, Is.False);
                Assert.That(HasNamedChild(root, "M06 Red Salt Mine Camp chunks"), Is.False);
                Assert.That(HasNamedChild(root, "M07 extraction night canvas"), Is.False);
                Assert.That(sceneHost.ActiveCampaignEntry, Is.Not.Null);
                Assert.That(sceneHost.ActiveCampaignEntry.MidgameHub.CurrentStage,
                    Is.EqualTo(ReturnMidgameStage.M08WorkshopOrder));
                Assert.That(exits, Is.Zero);
            }
            finally
            {
                sceneHost?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void BackdatePauseFrames(M06MineCampSceneHost sceneHost)
        {
            object pause = HostPauseField.GetValue(sceneHost);
            Assert.That(pause, Is.Not.Null);
            OpenedFrameField.SetValue(pause, Time.frameCount - 2);
            ConfirmFrameField.SetValue(pause, Time.frameCount - 2);
        }

        private static Button PauseButton(GameObject root, string name) =>
            root.GetComponentsInChildren<Canvas>(true)
                .Single(c => c.name == "Story pause canvas")
                .GetComponentsInChildren<Button>(true)
                .Single(b => b.name == name);

        [Test]
        public void PauseOnEveryVoyagePageResumesOnThatPageWithoutWriting()
        {
            var root = new GameObject("M07 voyage pause");
            Camera camera = CreateCamera(root);
            Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M06MineCampSceneHost sceneHost = null;
            try
            {
                int exits = 0;
                sceneHost = new M06MineCampSceneHost(root.transform, camera, read, write, () => exits++);
                M07ExtractionNightView view = OpenM07FromPump(sceneHost);
                AdvanceToDockRollCall(view);
                view.LiangStayButton.onClick.Invoke();
                sceneHost.Tick(0.016f);

                for (int i = 0; i < 4; i++)
                {
                    M07ReturnVoyagePage page = view.Session.VoyagePage;
                    var saved = new Dictionary<string, int>(values);
                    Assert.That(sceneHost.OpenPause(), Is.True, page.ToString());
                    Assert.That(sceneHost.IsPaused, Is.True);
                    BackdatePauseFrames(sceneHost);
                    PauseButton(root, "Story pause continue").onClick.Invoke();

                    Assert.That(sceneHost.IsPaused, Is.False);
                    Assert.That(RpgInputAdapter.IsUiContextActive, Is.True);
                    Assert.That(RpgInputAdapter.IsGameplayContextActive, Is.False);
                    Assert.That(sceneHost.ActiveExtractionNight.ActiveView, Is.SameAs(view));
                    Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
                    Assert.That(view.Session.VoyagePage, Is.EqualTo(page));
                    Assert.That(view.AdvanceButton.IsInteractable(), Is.True);
                    Assert.That(values, Is.EquivalentTo(saved), "Pausing writes nothing.");
                    view.AdvanceButton.onClick.Invoke();
                }
                Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.EqualTo(2));
                Assert.That(exits, Is.Zero);
            }
            finally
            {
                sceneHost?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void QuitMidVoyageKeepsTheRollCallRecordLeavesTheVoyageUnplayedAndExitsOnce()
        {
            var root = new GameObject("M07 voyage quit");
            Camera camera = CreateCamera(root);
            Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M06MineCampSceneHost sceneHost = null;
            try
            {
                int exits = 0;
                sceneHost = new M06MineCampSceneHost(root.transform, camera, read, write, () => exits++);
                M07ExtractionNightView view = OpenM07FromPump(sceneHost);
                M06MineCampExplorationHost camp = sceneHost.Exploration;
                SailTo(view, M07ReturnVoyagePage.RudderTenon);
                sceneHost.Tick(0.016f);
                Assert.That(sceneHost.IsCampHiddenForVoyage, Is.True);

                Assert.That(sceneHost.OpenPause(), Is.True);
                BackdatePauseFrames(sceneHost);
                Button quit = PauseButton(root, "Story pause return");
                quit.onClick.Invoke();
                Assert.That(exits, Is.Zero, "The first press asks to confirm.");
                BackdatePauseFrames(sceneHost);
                quit.onClick.Invoke();

                Assert.That(exits, Is.EqualTo(1));
                Assert.That(sceneHost.IsDisposed, Is.True);
                Assert.That(camp.IsDisposed, Is.True);
                Assert.That(view.IsDisposed, Is.True);
                Assert.That(sceneHost.ActiveCampaignEntry, Is.Null);
                Assert.That(HasNamedChild(root, "M07 extraction night canvas"), Is.False);
                Assert.That(M07ExtractionFacts.TryRead(read, out M07ExtractionRecord? saved), Is.True);
                Assert.That(saved.HasValue, Is.True, "The roll call record stays committed.");
                Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.Zero);
                Assert.That(M07ExtractionFacts.TryReadReturnVoyage(read, out M07ReturnVoyageOutcome outcome), Is.True);
                Assert.That(outcome, Is.EqualTo(M07ReturnVoyageOutcome.NotPlayed));

                sceneHost.Tick(0.016f);
                Assert.That(exits, Is.EqualTo(1));
            }
            finally
            {
                sceneHost?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ViewClosedMidVoyageExitsLikeAnAbandonedM07()
        {
            var root = new GameObject("M07 voyage view closed");
            Camera camera = CreateCamera(root);
            Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M06MineCampSceneHost sceneHost = null;
            try
            {
                int exits = 0;
                sceneHost = new M06MineCampSceneHost(root.transform, camera, read, write, () => exits++);
                M07ExtractionNightView view = OpenM07FromPump(sceneHost);
                SailTo(view, M07ReturnVoyagePage.Fog);
                view.Dispose();
                sceneHost.Tick(0.016f);
                sceneHost.Tick(0.016f);
                Assert.That(exits, Is.EqualTo(1));
                Assert.That(sceneHost.IsDisposed, Is.True);
                Assert.That(sceneHost.ActiveCampaignEntry, Is.Null,
                    "An unfinished voyage does not hand off into M08.");
                Assert.That(read(M07ExtractionFacts.ConfirmedKey), Is.EqualTo(1));
                Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.Zero);
            }
            finally
            {
                sceneHost?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // ----------------------------------------------------------- layout

        [Test]
        public void SeaCardStaysInTheFreeBandAboveThePanelOnEveryScreenShape()
        {
            var root = new GameObject("M07 voyage sea layout");
            Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.OfficialHandover);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            M07ExtractionNightView view = null;
            try
            {
                Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = OpenSessionView(root.transform, session, read, write, taoJiRescued: true);
                SailTo(view, M07ReturnVoyagePage.RudderTenon);
                RectTransform sea = view.VoyageSea.Root;

                var shapes = new[]
                {
                    (Name: "960x540", Aspect: 960f / 540f, PanelTop: 274f),
                    (Name: "320x800", Aspect: 320f / 800f, PanelTop: 854f),
                    (Name: "1080x1920", Aspect: 1080f / 1920f, PanelTop: 1178f),
                    (Name: "4:3", Aspect: 4f / 3f, PanelTop: 274f),
                    (Name: "21:9", Aspect: 21f / 9f, PanelTop: 274f),
                    (Name: "32:9", Aspect: 32f / 9f, PanelTop: 274f)
                };
                foreach (var shape in shapes)
                {
                    view.LayoutForViewportAspect(shape.Aspect);
                    Vector2 canvas = RpgUiTheme.LogicalCanvasSize(shape.Aspect);
                    Assert.That(view.PanelTop, Is.EqualTo(shape.PanelTop).Within(0.5f), shape.Name);
                    Assert.That(sea.anchorMin, Is.EqualTo(new Vector2(0.5f, 0f)), shape.Name);
                    Assert.That(sea.anchorMax, Is.EqualTo(new Vector2(0.5f, 0f)), shape.Name);
                    float scale = sea.localScale.x;
                    Assert.That(sea.localScale.y, Is.EqualTo(scale), shape.Name);
                    float halfWidth = FogSeaStage.Size.x * scale * 0.5f;
                    float halfHeight = FogSeaStage.Size.y * scale * 0.5f;
                    float bottom = sea.anchoredPosition.y - halfHeight;
                    float top = sea.anchoredPosition.y + halfHeight;
                    Assert.That(bottom, Is.GreaterThanOrEqualTo(view.PanelTop + 1f),
                        $"{shape.Name}: the sea card must not cover the bottom panel.");
                    Assert.That(top, Is.LessThanOrEqualTo(canvas.y),
                        $"{shape.Name}: the sea card must stay on screen.");
                    if (shape.Aspect > M07ExtractionNightView.PortraitAspectLimit)
                        Assert.That(top, Is.LessThanOrEqualTo(RpgUiTheme.ReferenceHeight),
                            $"{shape.Name}: the card stays inside the 960x540 area every landscape screen shows.");
                    Assert.That(Mathf.Abs(sea.anchoredPosition.x) + halfWidth,
                        Is.LessThanOrEqualTo(canvas.x * 0.5f), shape.Name);
                    Assert.That(scale, Is.GreaterThanOrEqualTo(0.75f),
                        $"{shape.Name}: the boat must stay readable.");
                }

                // The panel itself keeps its bottom-anchored safe area.
                view.LayoutForViewportAspect(16f / 9f);
                Assert.That(view.Panel.anchorMin.y, Is.EqualTo(0f));
                Assert.That(view.Panel.sizeDelta.y, Is.EqualTo(264f));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CapturesTheVoyageHomeInLandscapeAndPortraitInBothLanguages()
        {
            var root = new GameObject("M07 voyage captures");
            Dictionary<string, int> values = SeedVerifiedM06(M06RescuePlan.MinerShutdown);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (k, v) => values[k] = v;
            string language = RpgUiLocalization.Language;
            M07ExtractionNightView view = null;
            try
            {
                Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(read, out var session), Is.True);
                view = OpenSessionView(root.transform, session, read, write, taoJiRescued: true);
                view.LayoutForViewportAspect(320f / 800f);
                Assert.That(session.Stage, Is.Not.EqualTo(M07ExtractionStage.ReturnVoyage));
                var dockNext = (RectTransform)view.Pager.NextButton.transform;
                var dockCaption = view.Pager.NextButton.GetComponentInChildren<Text>(true);
                Assert.That(dockNext.sizeDelta, Is.EqualTo(new Vector2(144f, 76f)));
                Assert.That(dockNext.pivot, Is.EqualTo(new Vector2(0.75f, 0.78f)));
                Assert.That(dockCaption.fontSize, Is.EqualTo(30));
                Assert.That(dockCaption.resizeTextMaxSize, Is.EqualTo(30));
                Assert.That(dockCaption.resizeTextForBestFit, Is.False);
                Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(29), "Earlier dock text remains unchanged.");
                view.LayoutForViewportAspect(960f / 540f);
                SailTo(view, M07ReturnVoyagePage.RudderTenon);
                Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
                Assert.That(canvas.name, Is.EqualTo("M07 extraction night canvas"));
                Assert.That(view.VoyageSea.Root.IsChildOf(canvas.transform), Is.True);

                foreach (string lang in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                {
                    RpgUiLocalization.SetLanguage(lang);
                    string suffix = lang == RpgUiLocalization.Chinese ? "-zh" : "-en";
                    view.LayoutForViewportAspect(960f / 540f);
                    Canvas.ForceUpdateCanvases();
                    Button next = view.Pager.NextButton;
                    Text caption = next.GetComponentInChildren<Text>(true);
                    Assert.That(caption.fontSize, Is.EqualTo(14));
                    Assert.That(caption.rectTransform.rect.size, Is.EqualTo(new Vector2(44f, 22f)));
                    Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(15), "Keep landscape text unchanged.");
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m07-return-voyage-p2-taoji" + suffix, 960, 540);
                    view.LayoutForViewportAspect(320f / 800f);
                    Canvas.ForceUpdateCanvases();
                    view.Pager.RevealPage();
                    Assert.That(view.Pager.PageIndex, Is.Zero,
                        "Capture the same first authored rudder text in both languages.");
                    Assert.That(view.Pager.PageText.fontSize, Is.EqualTo(36));
                    Assert.That(view.Pager.PageText.rectTransform.rect.width,
                        Is.EqualTo(864f).Within(0.1f));
                    Assert.That(view.Pager.PageText.rectTransform.rect.height,
                        Is.EqualTo(448f).Within(0.1f),
                        "The 480-unit portrait body keeps its 32-unit pager footer reserved.");
                    StringAssert.Contains(lang == RpgUiLocalization.Chinese
                        ? "然后她小声对自己说了一句" : "Then she says something quietly, to herself:",
                        view.Pager.CurrentPage, "Larger type must not strand the narration lead-in on another page.");
                    Assert.That(view.Pager.HasMorePages, Is.True);
                    Assert.That(next.IsActive() && next.IsInteractable(), Is.True);
                    var advanceGroup = view.AdvanceButton.GetComponent<CanvasGroup>();
                    Assert.That(advanceGroup, Is.Not.Null);
                    Assert.That(advanceGroup.alpha, Is.Zero, "The separate sailing action is hidden during reading.");
                    Assert.That(advanceGroup.blocksRaycasts, Is.False, "The hidden sailing action cannot receive pointer hits.");
                    Assert.That(((RectTransform)next.transform).rect.size, Is.EqualTo(new Vector2(144f, 76f)));
                    Assert.That(caption.rectTransform.rect.size, Is.EqualTo(new Vector2(124f, 76f)));
                    Assert.That(caption.fontSize, Is.EqualTo(27));
                    Assert.That(caption.raycastTarget, Is.False);
                    var settings = caption.GetGenerationSettings(caption.rectTransform.rect.size);
                    settings.fontSize = 27;
                    settings.resizeTextForBestFit = false;
                    settings.scaleFactor = 1f;
                    settings.horizontalOverflow = HorizontalWrapMode.Overflow;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    using (var generator = new TextGenerator())
                    {
                        Assert.That(generator.GetPreferredWidth(caption.text, settings),
                            Is.LessThanOrEqualTo(caption.rectTransform.rect.width + 0.5f));
                        Assert.That(generator.GetPreferredHeight(caption.text, settings),
                            Is.LessThanOrEqualTo(caption.rectTransform.rect.height + 0.5f));
                    }
                    Bounds labelBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
                        view.Panel, caption.rectTransform);
                    Bounds pageBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
                        view.Panel, view.Pager.PageText.rectTransform);
                    Bounds targetBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
                        view.Panel, (RectTransform)next.transform);
                    Bounds advanceBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
                        view.Panel, (RectTransform)view.AdvanceButton.transform);
                    Assert.That(labelBounds.max.y, Is.LessThan(pageBounds.min.y));
                    Assert.That(targetBounds.max.y + 1f, Is.LessThanOrEqualTo(pageBounds.min.y));
                    Assert.That(targetBounds.min.y, Is.GreaterThan(advanceBounds.max.y));
                    Assert.That(view.Panel.rect.Contains(targetBounds.min, true) &&
                        view.Panel.rect.Contains(targetBounds.max, true), Is.True);
                    Assert.That(view.Panel.rect.Contains(labelBounds.min, true) &&
                        view.Panel.rect.Contains(labelBounds.max, true), Is.True);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "m07-return-voyage-p2-taoji-portrait" + suffix, 320, 800);
                    int beforePage = view.Pager.PageIndex;
                    string fullText = view.Pager.FullText;
                    var beforeFacts = new Dictionary<string, int>(values);
                    // Retain the tall portrait raycast, then switch to the shortest
                    // supported portrait while the same rudder passage is still open.
                    bool native = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
                    if (native)
                        ProbePortraitRudderNextEdges(canvas, root, next, view.AdvanceButton, 800, click: false);
                    view.LayoutForViewportAspect(320f / 568f);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(view.Pager.PageIndex, Is.EqualTo(beforePage));
                    Assert.That(view.Pager.FullText, Is.EqualTo(fullText));
                    Assert.That(values, Is.EquivalentTo(beforeFacts));
                    Assert.That(advanceGroup.blocksRaycasts, Is.False);
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "m07-return-voyage-p2-taoji-short-before-next" + suffix, 320, 568);
                    if (native)
                        ProbePortraitRudderNextEdges(canvas, root, next, view.AdvanceButton, 568, click: true);
                    else
                        next.onClick.Invoke();
                    Assert.That(view.Pager.PageIndex, Is.EqualTo(beforePage + 1));
                    Assert.That(view.Pager.FullText, Is.EqualTo(fullText));
                    Assert.That(view.Session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
                    Assert.That(view.Session.VoyagePage, Is.EqualTo(M07ReturnVoyagePage.RudderTenon));
                    Assert.That(read(M07ExtractionFacts.ReturnVoyageKey), Is.Zero);
                    Assert.That(values, Is.EquivalentTo(beforeFacts));
                    view.Pager.RevealPage();
                    Assert.That(view.Pager.PageIndex, Is.EqualTo(beforePage + 1));
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "m07-return-voyage-p2-taoji-short-after-next" + suffix, 320, 568);
                    view.LayoutForViewportAspect(320f / 800f);
                    Assert.That(view.Pager.PageIndex, Is.EqualTo(beforePage + 1));
                    Assert.That(values, Is.EquivalentTo(beforeFacts));
                    RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                        "m07-return-voyage-p2-taoji-after-next-portrait" + suffix, 320, 800);
                    view.LayoutForViewportAspect(960f / 540f);
                    Assert.That(((RectTransform)next.transform).sizeDelta,
                        Is.EqualTo(new Vector2(64f, 26f)));
                    Assert.That(((RectTransform)next.transform).pivot,
                        Is.EqualTo(new Vector2(0.5f, 0.5f)));
                    Assert.That(view.Pager.FullText, Is.EqualTo(fullText));
                    Assert.That(values, Is.EquivalentTo(beforeFacts));
                }

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                view.LayoutForViewportAspect(960f / 540f);
                view.Pager.FinishAll();
                Assert.That(view.Pager.NextButton.gameObject.activeInHierarchy, Is.False);
                Assert.That(view.AdvanceButton.IsActive() && view.AdvanceButton.IsInteractable(), Is.True,
                    "Sailing becomes reachable after the last reading page.");
                Assert.That(view.AdvanceButton.GetComponent<CanvasGroup>().blocksRaycasts, Is.True);
                view.AdvanceButton.onClick.Invoke();
                view.Pager.FinishAll();
                view.AdvanceButton.onClick.Invoke();
                Assert.That(view.Session.VoyagePage, Is.EqualTo(M07ReturnVoyagePage.Roster));
                Canvas.ForceUpdateCanvases();
                RpgFrameCapture.CaptureOverlayCanvasAt(canvas, "m07-return-voyage-p4-zh", 960, 540);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(language);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
        private static void ProbePortraitRudderNextEdges(Canvas canvas, GameObject root,
            Button next, Button advance, int height, bool click)
        {
            const int width = 320;
            var cameraObject = new GameObject("M07 rudder pager raycast", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            var target = RenderTexture.GetTemporary(width, height, 0);
            var scaler = canvas.GetComponent<CanvasScaler>();
            var raycaster = canvas.GetComponent<GraphicRaycaster>();
            var events = EventSystem.current ?? root.AddComponent<EventSystem>();
            RenderMode oldMode = canvas.renderMode;
            Camera oldCamera = canvas.worldCamera;
            float oldPlane = canvas.planeDistance;
            float oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            try
            {
                camera.enabled = false;
                camera.orthographic = true;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Min(width / scaler.referenceResolution.x, height / scaler.referenceResolution.y);
                Canvas.ForceUpdateCanvases();
                var corners = new Vector3[4];
                ((RectTransform)next.transform).GetWorldCorners(corners);
                Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                Assert.That(high.y - low.y, Is.GreaterThanOrEqualTo(24f - 0.001f));
                Assert.That(low.x, Is.GreaterThanOrEqualTo(-0.001f));
                Assert.That(low.y, Is.GreaterThanOrEqualTo(-0.001f));
                Assert.That(high.x, Is.LessThanOrEqualTo(width + 0.001f));
                Assert.That(high.y, Is.LessThanOrEqualTo(height + 0.001f));
                var pointer = new PointerEventData(events) { button = PointerEventData.InputButton.Left };
                var hits = new List<RaycastResult>();
                GameObject Handler(RaycastResult hit) =>
                    ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject);
                var belowLowerEdge = new Vector2((low.x + high.x) * 0.5f, low.y - 1f);
                foreach (Vector2 point in new[]
                {
                    belowLowerEdge,
                    new Vector2(low.x - 1f, (low.y + high.y) * 0.5f)
                })
                {
                    Assert.That(new Rect(0, 0, width, height).Contains(point), Is.True,
                        "Outside-button probes must be inside the viewport.");
                    hits.Clear();
                    pointer.position = point;
                    raycaster.Raycast(pointer, hits);
                    Assert.That(hits.Any(hit => Handler(hit) == next.gameObject ||
                        Handler(hit) == advance.gameObject), Is.False,
                        "Adjacent screen space belongs to neither the pager nor the hidden sailing button.");
                }
                GameObject clickTarget = null;
                foreach (Vector2 point in new[]
                {
                    new Vector2((low.x + high.x) * 0.5f, high.y - 1f),
                    new Vector2(high.x - 1f, low.y + 1f),
                    new Vector2(low.x + 1f, low.y + 1f)
                })
                {
                    hits.Clear();
                    pointer.position = point;
                    raycaster.Raycast(pointer, hits);
                    Assert.That(hits.Count, Is.GreaterThan(0));
                    clickTarget = Handler(hits[0]);
                    Assert.That(clickTarget, Is.SameAs(next.gameObject));
                    Assert.That(hits.Any(hit => Handler(hit) == advance.gameObject), Is.False);
                }
                if (click)
                    Assert.That(ExecuteEvents.Execute(clickTarget, pointer, ExecuteEvents.pointerClickHandler), Is.True);
            }
            finally
            {
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldPlane;
                canvas.scaleFactor = oldScale;
                scaler.enabled = oldScaler;
                camera.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(cameraObject);
                RenderTexture.ReleaseTemporary(target);
            }
        }
        [Test]
        public void TaoJiCanBoardTheReceiverVesselWithoutPlayingThePlayersRudderScene()
        {
            var root = new GameObject("M07 Tao Ji receiver vessel");
            Dictionary<string, int> values = SeedVerifiedM06(
                M06RescuePlan.CargoCover, receiverVesselReadyBerths: 3);
            Func<string, int> read = Reader(values);
            Action<string, int> write = (key, value) => values[key] = value;
            M07ExtractionNightView view = null;
            try
            {
                Assert.That(M07ExtractionNightSession.TryCreateFromSavedFacts(
                    read, out M07ExtractionNightSession session), Is.True);
                view = OpenSessionView(root.transform, session, read, write, taoJiRescued: true);
                AdvanceToDockRollCall(view);
                ReadCurrentDialogue(view);

                Assert.That(view.TaoJiVesselButton.gameObject.activeInHierarchy, Is.True);
                Assert.That(view.SelectedTaoJiVesselAssignment,
                    Is.EqualTo(M07TaoJiVesselAssignment.PlayerVessel));
                view.TaoJiVesselButton.onClick.Invoke();
                Assert.That(view.SelectedTaoJiVesselAssignment,
                    Is.EqualTo(M07TaoJiVesselAssignment.ReceiverVessel));

                view.LiangStayButton.onClick.Invoke();
                Assert.That(session.Stage, Is.EqualTo(M07ExtractionStage.ReturnVoyage));
                Assert.That(session.TaoJiRescued, Is.True);
                Assert.That(session.TaoJiAboard, Is.False);
                Assert.That(session.TaoJiVesselAssignment,
                    Is.EqualTo(M07TaoJiVesselAssignment.ReceiverVessel));
                Assert.That(M07ExtractionFacts.ReturnVoyageOutcomeFor(
                    session.CompletedRecord.Value),
                    Is.EqualTo(M07ReturnVoyageOutcome.PlayedWithTaoJiOnReceiverVessel));

                session.AdvanceReturnVoyagePage();
                session.AdvanceReturnVoyagePage();
                session.AdvanceReturnVoyagePage();
                Assert.That(session.TryCompleteReturnVoyage(read, write), Is.True);
                Assert.That(read(M07ExtractionFacts.ReturnVoyageKey),
                    Is.EqualTo((int)M07ReturnVoyageOutcome.PlayedWithTaoJiOnReceiverVessel));
            }
            finally
            {
                view?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

    }
}
