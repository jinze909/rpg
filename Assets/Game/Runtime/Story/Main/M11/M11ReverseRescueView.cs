using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Bottom-anchored safe-region UGUI panel for M11 ("这次轮到她来找你").
    /// Drives Huilan Pass three-bell entry, conscription observation (including
    /// RC-05 Hao Lie stance when enlisted), Shen Li's 3-call fog shallow-boat
    /// extraction (tracking Oulin vs shore boatman helm per N53) or fallback
    /// paid-artisan extraction when Shen Li is absent, and post-rescue pact
    /// confirmation with ZH/EN localization.
    /// </summary>
    public sealed class M11ReverseRescueView : IDisposable
    {
        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly RectTransform panelBorder;
        private readonly RectTransform panelBacking;
        private const float PhonePrimaryControlHeight = 136f;

        private bool narrowViewport;
        private bool shortViewport;
        private bool portraitEntry;
        private bool shortPortraitEntry;
        private readonly Text heading;
        private readonly Text body;
        private readonly Button[] choiceButtons = new Button[3];
        private readonly Text[] choiceLabels = new Text[3];
        private readonly M11ReverseRescueSession session;
        private Action onCommitRequested;
        private bool submitting;
        private bool disposed;
        private RpgDialoguePager pager;
        private string lastPagerPassageKey;
        private string completedPassageKey;
        private bool restoringFinishedPager;
        private AudioSource bellSource;
        private AudioClip entryBells;

        public M11ReverseRescueSession Session => session;
        public RectTransform Panel => panel;
        public Text Heading => heading;
        public Text Body => body;
        /// <summary>Reads the rescue's narration a page at a time at full size.</summary>
        public RpgDialoguePager Pager => pager;
        public Button LandGateButton => choiceButtons[0];
        public Button MerchantCaravanButton => choiceButtons[1];
        public Button ReliefPassButton => choiceButtons[2];
        public Button CoverReturneesButton => choiceButtons[0];
        public Button HaoLieRefuseButton => choiceButtons[0];
        public Button HaoLieEnforceButton => choiceButtons[1];
        public Button HearFogCallButton => choiceButtons[0];
        public Button AnswerPresentButton => choiceButtons[0];
        public Button FallbackArtisansButton => choiceButtons[0];
        public Button MutualDivisionButton => choiceButtons[0];
        public Button CallItEvenButton => choiceButtons[1];
        public Button ConfirmRescueButton => choiceButtons[0];
        public bool IsDisposed => disposed || CanvasDestroyed();

        public M11ReverseRescueView(
            Transform parent,
            M11ReverseRescueSession session,
            Action onCommitRequested)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.onCommitRequested = onCommitRequested ??
                throw new ArgumentNullException(nameof(onCommitRequested));

            canvasObject = RpgUiTheme.CreateScreenCanvas(parent, "M11 reverse rescue canvas", 152).gameObject;

            var holder = new GameObject("M11 reverse rescue bottom panel", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(904f, 256f);
            panel.anchoredPosition = new Vector2(0f, 138f);

            panelBorder = RpgUiTheme.CreatePanel(panel, "M11 reverse rescue border",
                new Vector2(904f, 256f), new Color(0.60f, 0.54f, 0.44f, 1f)).rectTransform;
            panelBacking = RpgUiTheme.CreatePanel(panel, "M11 reverse rescue backing",
                new Vector2(900f, 252f), new Color(0.06f, 0.09f, 0.11f, 0.97f)).rectTransform;
            Color ink = new Color(0.93f, 0.89f, 0.81f, 1f);

            heading = RpgUiTheme.CreateLabel(panel, 19,
                new Vector2(0f, 102f), new Vector2(842f, 28f), ink);
            heading.alignment = TextAnchor.MiddleLeft;

            body = RpgUiTheme.CreateLabel(panel, 15,
                new Vector2(0f, 22f), new Vector2(842f, 120f), ink);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;

            var positions = new[]
            {
                new Vector2(-282f, -72f),
                new Vector2(0f, -72f),
                new Vector2(282f, -72f)
            };
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                choiceButtons[i] = RpgUiTheme.CreateButton(
                    panel, "M11 reverse rescue choice " + i, positions[i],
                    new Vector2(272f, 38f), 13, out choiceLabels[i]);
                choiceButtons[i].onClick.AddListener(() => HandleChoiceClick(index));
            }

            // The rescue is read a page at a time at the body's own size
            // (no best-fit shrinking); the choices wait for the last page.
            // The heading names the place and turns to whoever speaks.
            pager = RpgDialoguePager.AttachScene(body, heading, null, () =>
            {
                if (!disposed && !restoringFinishedPager && !CanvasDestroyed())
                {
                    if (pager != null && !pager.IsReading)
                        completedPassageKey = CurrentPassageKey();
                    Refresh();
                }
            }, "Shen Li", "沈砾", "Oulin", "欧林", "Young man", "年轻人", "Guard", "守军");
            // Each spoken line gets its own page, so the nameplate turns
            // to the speaker while they talk.
            pager.SpeakerPages = true;
            // Keep the original readable height and reserve the lower gap
            // for the next control, without moving the choice row.
            pager.ReserveNextControlFooter = true;
            pager.HoldChoices(choiceButtons);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            Refresh();
            RpgUiLocalization.Changed += Refresh;
            if (Application.isPlaying && session.Phase == M11Phase.ThreeBellsAndEntry)
            {
                bellSource = canvasObject.AddComponent<AudioSource>();
                bellSource.playOnAwake = false;
                bellSource.loop = false;
                bellSource.spatialBlend = 0f;
                bellSource.volume = 0.25f;
                RpgAudioBus.Route(bellSource);
                entryBells = RpgAmbience.HuilanSignalBells();
                bellSource.clip = entryBells;
                bellSource.Play();
            }
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed || IsDestroyedExternally()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            bool sameRenderedPassage = lastPagerPassageKey != null &&
                string.Equals(lastPagerPassageKey, CurrentPassageKey(), StringComparison.Ordinal);
            bool wasFinishedBeforeLayout = sameRenderedPassage &&
                pager != null &&
                !pager.IsReading &&
                string.Equals(completedPassageKey, CurrentPassageKey(), StringComparison.Ordinal);
            narrowViewport = aspect <= 0.60f;
            shortViewport = narrowViewport && aspect >= 0.50f;
            if (ApplyEntryLayout())
            {
                if (sameRenderedPassage)
                {
                    SyncPagerPreservingFinishedState(preserveFinishedPager: wasFinishedBeforeLayout);
                    if (session.Phase != M11Phase.Completed && !submitting)
                        FocusFirstInteractable();
                }
                else
                {
                    pager.Sync();
                }
            }
        }

        private bool ApplyEntryLayout()
        {
            bool portrait = narrowViewport && session.Phase == M11Phase.ThreeBellsAndEntry;
            bool shortPortrait = portrait && shortViewport;
            if (portraitEntry == portrait && shortPortraitEntry == shortPortrait) return false;
            portraitEntry = portrait;
            shortPortraitEntry = shortPortrait;

            // Each portrait action grows by 48 units while the bottom margin stays fixed.
            // Short 16:9 phones (320x568) expand the pager footer and entry choices to 44px+.
            float addedHalf = portrait ? 90f : 0f;
            float height = shortPortrait ? 946f : portrait ? 690f + 2f * addedHalf : 256f;
            panel.sizeDelta = panelBorder.sizeDelta = new Vector2(904f, height);
            panelBacking.sizeDelta = new Vector2(900f, height - 4f);
            panel.anchoredPosition = new Vector2(0f, height / 2f + 10f);
            ApplyPrint(heading, shortPortrait ? 424f : portrait ? 296f + addedHalf : 102f,
                portrait ? 62f : 28f, portrait ? 32 : 19);
            // Short reading pages are preferable to shrinking the Three Bells
            // narrative under the adjacent ferry card's readable type size.
            ApplyPrint(body, shortPortrait ? 223f : portrait ? 125f + addedHalf : 22f,
                shortPortrait ? 328f : portrait ? 268f : 120f, portrait ? 34 : 15);

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                var rect = (RectTransform)choiceButtons[i].transform;
                rect.anchoredPosition = shortPortrait
                    ? new Vector2(0f, -62f - 150f * i)
                    : portrait ? new Vector2(0f, -152f + addedHalf - 146f * i) : new Vector2(-282f + 282f * i, -72f);
                rect.sizeDelta = shortPortrait
                    ? new Vector2(842f, PhonePrimaryControlHeight)
                    : portrait ? new Vector2(842f, 132f) : new Vector2(272f, 38f);
                // At 320px wide, this is a 44px touch row with the same gap. Match the
                // entry body's readable type scale instead of shrinking choices.
                SetType(choiceLabels[i], portrait ? 36 : 13);
            }

            var next = pager.NextButton;
            var nextRect = (RectTransform)next.transform;
            nextRect.pivot = shortPortrait ? new Vector2(1f, 1f) : portrait ? new Vector2(0.75f, 0.78f) : new Vector2(0.5f, 0.5f);
            nextRect.sizeDelta = shortPortrait
                ? new Vector2(200f, PhonePrimaryControlHeight)
                : portrait ? new Vector2(144f, 76f) : new Vector2(64f, 26f);
            var nextLabel = next.GetComponentInChildren<Text>(true);
            SetType(nextLabel, portrait ? 30 : 14);
            nextLabel.resizeTextForBestFit = !portrait;
            nextLabel.rectTransform.offsetMin = portrait ? new Vector2(6f, 1f) : new Vector2(10f, 2f);
            nextLabel.rectTransform.offsetMax = portrait ? new Vector2(-6f, -1f) : new Vector2(-10f, -2f);
            return true;
        }

        private static void ApplyPrint(Text label, float y, float height, int size)
        {
            label.rectTransform.anchoredPosition = new Vector2(0f, y);
            label.rectTransform.sizeDelta = new Vector2(842f, height);
            SetType(label, size);
        }

        private static void SetType(Text label, int size)
        {
            label.fontSize = size;
            label.resizeTextMaxSize = size;
        }

        private string CurrentPassageKey() =>
            $"{session.Phase}:{session.EntryMethod}:{session.RC05EnlistedInPass}:{session.ShenLiAccompanying}:{session.EchoCallsHeard}:{session.RescueProvider}:{session.DivisionPact}:{submitting}";

        private void SyncPagerPreservingFinishedState(bool preserveFinishedPager)
        {
            if (pager == null)
                return;
            string passageKey = CurrentPassageKey();
            bool samePassage = string.Equals(lastPagerPassageKey, passageKey, StringComparison.Ordinal);
            if (!samePassage)
                completedPassageKey = null;
            bool explicitlyCompleted = string.Equals(completedPassageKey, passageKey, StringComparison.Ordinal);
            bool restoreFinishedPager =
                samePassage &&
                (preserveFinishedPager || explicitlyCompleted);
            pager.Sync();
            if (restoreFinishedPager)
            {
                restoringFinishedPager = true;
                try
                {
                    pager.FinishAll();
                }
                finally
                {
                    restoringFinishedPager = false;
                }
            }
            lastPagerPassageKey = passageKey;
        }

        public void Refresh()
        {
            if (disposed || restoringFinishedPager || IsDestroyedExternally()) return;
            ApplyEntryLayout();

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = body.font = font;
            for (int i = 0; i < choiceLabels.Length; i++)
                choiceLabels[i].font = font;

            for (int i = 0; i < choiceButtons.Length; i++)
            {
                choiceButtons[i].gameObject.SetActive(false);
                choiceButtons[i].interactable = false;
            }

            switch (session.Phase)
            {
                case M11Phase.ThreeBellsAndEntry:
                    heading.text = Copy("m11.reverse_rescue.title.three_bells", zh);
                    body.text = (Copy("m11.reverse_rescue.entry.arrival", zh) +
                          (session.OulinParticipating ? Copy("m11.reverse_rescue.entry.arrival_oulin", zh) : string.Empty) +
                          Copy("m11.reverse_rescue.entry.arrival_end", zh)) +
                        (session.OulinParticipating
                            ? Copy("m11.reverse_rescue.entry.oulin_bell", zh)
                            : string.Empty) +
                        Copy("m11.reverse_rescue.entry.lamps_out", zh) +
                        (session.OulinParticipating
                            ? Copy("m11.reverse_rescue.entry.oulin_dawn", zh)
                            : string.Empty);
                    ShowChoice(0, Copy("m11.reverse_rescue.choice.talk_gate", zh));
                    ShowChoice(1, Copy("m11.reverse_rescue.choice.caravan", zh));
                    ShowChoice(2, Copy("m11.reverse_rescue.choice.relief_pass", zh));
                    break;

                case M11Phase.ConscriptionAndTrap:
                    heading.text = Copy("m11.reverse_rescue.title.tickets", zh);
                    string entryLine;
                    switch (session.EntryMethod)
                    {
                        case M11PassEntryMethod.MerchantCaravanSurvey:
                            entryLine = Copy("m11.reverse_rescue.tickets.caravan", zh);
                            break;
                        case M11PassEntryMethod.ReliefSupplyPass:
                            entryLine = Copy("m11.reverse_rescue.tickets.relief", zh);
                            break;
                        default:
                            entryLine = Copy("m11.reverse_rescue.tickets.gate", zh);
                            break;
                    }
                    string dock = Copy("m11.reverse_rescue.tickets.dock", zh);
                    if (session.RC05EnlistedInPass)
                    {
                        body.text = entryLine + dock + Copy("m11.reverse_rescue.tickets.hao_lie", zh);
                        ShowChoice(0, Copy("m11.reverse_rescue.choice.hao_lie_leave", zh));
                        ShowChoice(1, RpgChoiceConsequences.Label(Copy("m11.reverse_rescue.choice.stay_out", zh),
                                Copy("m11.reverse_rescue.choice.stay_out_cost", zh), zh));
                    }
                    else
                    {
                        body.text = entryLine + dock + Copy("m11.reverse_rescue.tickets.warehouse_chase", zh);
                        ShowChoice(0, Copy("m11.reverse_rescue.choice.run_warehouses", zh));
                    }
                    break;

                case M11Phase.FogExtraction:
                    heading.text = Copy("m11.reverse_rescue.title.fog_calls", zh);
                    string trapped = Copy("m11.reverse_rescue.fog.trapped", zh);
                    if (session.ShenLiAccompanying)
                    {
                        switch (session.EchoCallsHeard)
                        {
                            case 0:
                                body.text = trapped + Copy("m11.reverse_rescue.fog.voice", zh);
                                ShowChoice(0, Copy("m11.reverse_rescue.choice.listen", zh));
                                break;
                            case 1:
                                body.text = Copy("m11.reverse_rescue.fog.first_call", zh);
                                ShowChoice(0, Copy("m11.reverse_rescue.choice.keep_listening", zh));
                                break;
                            case 2:
                                body.text = Copy("m11.reverse_rescue.fog.second_call", zh);
                                ShowChoice(0, Copy("m11.reverse_rescue.choice.keep_listening", zh));
                                break;
                            default:
                                body.text = Copy("m11.reverse_rescue.fog.third_call", zh);
                                ShowChoice(0, Copy("m11.reverse_rescue.choice.here", zh));
                                break;
                        }
                    }
                    else
                    {
                        body.text = trapped + Copy("m11.reverse_rescue.fog.hired_boat", zh);
                        ShowChoice(0, RpgChoiceConsequences.Label(Copy("m11.reverse_rescue.choice.board_hired", zh),
                                Copy("m11.reverse_rescue.choice.board_hired_cost", zh), zh));
                    }
                    break;

                case M11Phase.PostRescuePact:
                    heading.text = Copy("m11.reverse_rescue.title.cove", zh);
                    if (session.RescueProvider == M11RescueProvider.ShenLiShallowBoat &&
                        session.DivisionPact == M11ShenDivisionPact.NoneShenAbsent)
                    {
                        body.text = Copy("m11.reverse_rescue.cove.shen_arrives", zh) +
                            (session.OulinParticipating
                                ? Copy("m11.reverse_rescue.cove.oulin_bow", zh)
                                : Copy("m11.reverse_rescue.cove.boatman", zh)) +
                            Copy("m11.reverse_rescue.cove.shen_hauls", zh) +
                            // SCENE_SCRIPT_M11 sections 3-4: her craft and her
                            // new friends got you out, then the landing in the cove.
                            Copy("m11.reverse_rescue.cove.her_friends", zh) +
                            Copy("m11.reverse_rescue.cove.landing", zh) +
                            (session.OulinParticipating
                                ? Copy("m11.reverse_rescue.cove.oulin_counts", zh)
                                : string.Empty) +
                            Copy("m11.reverse_rescue.cove.shen_talks", zh);
                        ShowChoice(0, Copy("m11.reverse_rescue.choice.take_lu_jun", zh));
                        ShowChoice(1, Copy("m11.reverse_rescue.choice.even", zh));
                    }
                    else
                    {
                        body.text = session.RescueProvider == M11RescueProvider.ShenLiShallowBoat
                            ? (Copy("m11.reverse_rescue.cove.shen_nods", zh) +
                          (session.OulinParticipating ? Copy("m11.reverse_rescue.cove.shen_nods_oulin", zh) : string.Empty) +
                          Copy("m11.reverse_rescue.cove.shen_nods_end", zh))
                            : Copy("m11.reverse_rescue.cove.hired_arrival", zh);
                        ShowChoice(0, Copy("m11.reverse_rescue.action.daybreak", zh), !submitting);
                    }
                    break;

                case M11Phase.Completed:
                    heading.text = Copy("m11.reverse_rescue.title.outside_pass", zh);
                    body.text = Copy("m11.reverse_rescue.outside.body", zh);
                    break;
            }
            SyncPagerPreservingFinishedState(preserveFinishedPager: false);
            if (session.Phase != M11Phase.Completed && !submitting)
                FocusFirstInteractable();
        }

        // M9: copy lives in tools/localization/strings/m11_reverse_rescue.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        private void ShowChoice(int index, string text, bool interactable = true)
        {
            choiceLabels[index].text = text;
            choiceButtons[index].gameObject.SetActive(true);
            choiceButtons[index].interactable = interactable;
        }

        // Read on before choosing: while the body has another page, the
        // pager's next control keeps keyboard/pad focus.
        private Button ReadingFocus(Button choice)
        {
            if (pager == null)
                return choice;
            return pager.IsReading && pager.NextButton != null &&
                pager.NextButton.gameObject.activeInHierarchy ? pager.NextButton : choice;
        }

        private void FocusFirstInteractable()
        {
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i].gameObject.activeSelf && choiceButtons[i].interactable)
                {
                    RpgInputAdapter.KeepDialogFocus(canvasObject.transform, ReadingFocus(choiceButtons[i]));
                    return;
                }
            }
        }

        private void HandleChoiceClick(int index)
        {
            if (disposed || IsDestroyedExternally() || index < 0 || index >= choiceButtons.Length)
                return;
            if (!choiceButtons[index].IsActive() || !choiceButtons[index].IsInteractable())
                return;

            switch (session.Phase)
            {
                case M11Phase.ThreeBellsAndEntry:
                    var method = (M11PassEntryMethod)(index + 1);
                    if (session.TryObserveThreeBellsAndEnter(method)) Refresh();
                    break;

                case M11Phase.ConscriptionAndTrap:
                    if (session.RC05EnlistedInPass)
                    {
                        var stance = index == 0
                            ? M11ThirdSquadConscriptionStance.RefusedForcedConscription
                            : M11ThirdSquadConscriptionStance.ParticipatedInEnforcement;
                        if (session.TryObserveConscriptionAndCoverReturnees(stance)) Refresh();
                    }
                    else if (index == 0 &&
                        session.TryObserveConscriptionAndCoverReturnees(
                            M11ThirdSquadConscriptionStance.NotInPass))
                    {
                        Refresh();
                    }
                    break;

                case M11Phase.FogExtraction:
                    if (session.ShenLiAccompanying)
                    {
                        if (session.EchoCallsHeard < 3)
                        {
                            if (index == 0 && session.TryHearShenLiFogCall()) Refresh();
                        }
                        else if (index == 0 && session.TryAnswerPresentForShenLiExtraction())
                        {
                            Refresh();
                        }
                    }
                    else if (index == 0 && session.TryExtractViaFallbackArtisans())
                    {
                        Refresh();
                    }
                    break;

                case M11Phase.PostRescuePact:
                    if (session.RescueProvider == M11RescueProvider.ShenLiShallowBoat &&
                        session.DivisionPact == M11ShenDivisionPact.NoneShenAbsent)
                    {
                        var pact = index == 0
                            ? M11ShenDivisionPact.MutualConsultAndDivision
                            : M11ShenDivisionPact.CallItEvenNextTime;
                        if (session.TryChooseDivisionPact(pact)) Refresh();
                    }
                    else if (index == 0 && !submitting)
                    {
                        submitting = true;
                        Refresh();
                        try
                        {
                            onCommitRequested?.Invoke();
                            if (session.IsCompleted)
                                onCommitRequested = null;
                        }
                        finally
                        {
                            submitting = false;
                            if (!disposed) Refresh();
                        }
                    }
                    break;
            }
        }

        private bool IsDestroyedExternally()
        {
            if (!CanvasDestroyed())
                return false;
            Dispose();
            return true;
        }

        private bool CanvasDestroyed()
        {
            if (canvasObject == null || panel == null || heading == null || body == null)
                return true;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] == null || choiceLabels[i] == null)
                    return true;
            }
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onCommitRequested = null;
            RpgUiLocalization.Changed -= Refresh;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                if (choiceButtons[i] != null)
                    choiceButtons[i].onClick.RemoveAllListeners();
            }
            if (bellSource != null)
            {
                bellSource.Stop();
                bellSource.clip = null;
            }
            if (entryBells != null)
            {
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(entryBells);
                else
                    UnityEngine.Object.DestroyImmediate(entryBells);
            }
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
