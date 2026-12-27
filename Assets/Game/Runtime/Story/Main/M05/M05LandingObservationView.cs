using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Lets the player record what is actually visible at Red Salt after the
    /// fog crossing. Departure limits are ceilings, never pre-filled arrival
    /// facts; the Makinom landing record is written only by the host callback.
    /// </summary>
    public sealed class M05LandingObservationView : IDisposable
    {
        private const float PhonePrimaryControlHeight = 136f;

        private readonly GameObject canvasObject;
        private readonly RectTransform backdrop;
        private readonly RectTransform authored;
        private readonly RectTransform paper;
        private readonly M04DepartureRecord departure;
        private readonly Func<string, int> getInt;
        private Action<M05LandingReport> onConfirmed;
        private readonly Text heading;
        private readonly Text instructions;
        private readonly Text crewLabel;
        private readonly Text crewValue;
        private readonly Text tenderLabel;
        private readonly Text receiverLabel;
        private readonly Text berthLabel;
        private readonly Text berthValue;
        private readonly Text status;
        private readonly Text crewMinusLabel;
        private readonly Text crewPlusLabel;
        private readonly Text tenderButtonLabel;
        private readonly Text receiverButtonLabel;
        private readonly Text berthMinusLabel;
        private readonly Text berthPlusLabel;
        private readonly Text confirmLabel;
        private readonly Button crewMinus;
        private readonly Button crewPlus;
        private readonly Button tenderButton;
        private readonly Button receiverButton;
        private readonly Button berthMinus;
        private readonly Button berthPlus;
        private readonly Button confirmButton;
        private int crewArrived;
        private int readyRescueBerths;
        // Provisional (2026-12-26, 暂定，待 John 确认): a hull scraped in the
        // fog flooded the bottom tier, so fewer berths can be counted here.
        private readonly bool hullScraped;
        private readonly int berthCap;

        /// <summary>Berths a scrape in the fog takes off the arrival check.</summary>
        public const int ScrapedHullBerthLoss = 2;
        private bool tenderArrived;
        private bool receiverMet;
        private bool delivered;
        private bool disposed;
        private bool? portraitLayout;
        private bool shortPortraitLayout;

        public int CrewArrived => crewArrived;
        public int ReadyRescueBerths => readyRescueBerths;
        /// <summary>The fog leg left the hull scraped.</summary>
        public bool HullScraped => hullScraped;
        /// <summary>The most rescue berths this arrival can count.</summary>
        public int BerthCap => berthCap;
        public bool TenderArrived => tenderArrived;
        public bool ReceiverMet => receiverMet;
        public M05LandingReport Report => new M05LandingReport(
            crewArrived, readyRescueBerths, tenderArrived, receiverMet);
        public bool CanConfirm => CanConfirmCurrentReport();
        public Text Heading => heading;
        public Text Instructions => instructions;
        public Text CrewLabel => crewLabel;
        public Text TenderLabel => tenderLabel;
        public Text ReceiverLabel => receiverLabel;
        public Text BerthLabel => berthLabel;
        public Text Status => status;
        public Text CrewValue => crewValue;
        public Text BerthValue => berthValue;
        public Button CrewMinusButton => crewMinus;
        public Button CrewPlusButton => crewPlus;
        public Button TenderButton => tenderButton;
        public Button ReceiverButton => receiverButton;
        public Button BerthMinusButton => berthMinus;
        public Button BerthPlusButton => berthPlus;
        public Button ConfirmButton => confirmButton;
        // Never recommend a disabled control as the fallback navigation target.
        // This matters when the observed crew reaches the manifest maximum.
        public Button PreferredFocusButton =>
            confirmButton.IsActive() && confirmButton.IsInteractable() ? confirmButton :
            crewPlus.IsActive() && crewPlus.IsInteractable() ? crewPlus :
            tenderButton.IsActive() && tenderButton.IsInteractable() ? tenderButton :
            receiverButton.IsActive() && receiverButton.IsInteractable() ? receiverButton :
            berthPlus.IsActive() && berthPlus.IsInteractable() ? berthPlus :
            crewMinus.IsActive() && crewMinus.IsInteractable() ? crewMinus :
            berthMinus.IsActive() && berthMinus.IsInteractable() ? berthMinus : null;
        public RectTransform AuthoredPanel => authored;
        public bool IsDisposed => disposed || IsCanvasDestroyed();

        public M05LandingObservationView(
            Transform parent,
            M04DepartureRecord departure,
            Func<string, int> getInt,
            Action<M05LandingReport> onConfirmed)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (getInt == null) throw new ArgumentNullException(nameof(getInt));
            if (onConfirmed == null) throw new ArgumentNullException(nameof(onConfirmed));
            if (!Enum.IsDefined(typeof(M03VoyageChoice), departure.Route) ||
                departure.AssignedCrew <= 0 || departure.AvailableBerths <= 0)
                throw new ArgumentOutOfRangeException(nameof(departure));

            this.departure = departure;
            this.getInt = getInt;
            this.onConfirmed = onConfirmed;
            hullScraped = FogListeningFacts.TryRead(getInt, out FogListeningRecord? fog) &&
                fog.HasValue && fog.Value.Succeeded &&
                fog.Value.HullIntegrity < ReturnOpeningContinuation.SailedFogLegHull;
            berthCap = hullScraped
                ? Math.Max(1, departure.AvailableBerths - ScrapedHullBerthLoss)
                : departure.AvailableBerths;
            canvasObject = RpgUiTheme.CreateOverlayCanvas(
                parent, "M05 actual arrival observation canvas", 131,
                out authored);
            backdrop = canvasObject.transform.Find(
                "M05 actual arrival observation canvas backdrop") as RectTransform;
            paper = authored.Find(
                "M05 actual arrival observation canvas paper") as RectTransform;

            heading = RpgUiTheme.CreateLabel(authored, 24,
                new Vector2(0f, 214f), new Vector2(840f, 42f));
            instructions = RpgUiTheme.CreateLabel(authored, 16,
                new Vector2(0f, 163f), new Vector2(840f, 52f));
            instructions.alignment = TextAnchor.MiddleCenter;
            RpgCjkText.FollowTextSize(instructions);

            crewLabel = RpgUiTheme.CreateLabel(authored, 18,
                new Vector2(-285f, 91f), new Vector2(310f, 38f));
            crewLabel.alignment = TextAnchor.MiddleLeft;
            crewValue = RpgUiTheme.CreateLabel(authored, 20,
                new Vector2(-20f, 91f), new Vector2(110f, 38f));
            crewValue.alignment = TextAnchor.MiddleCenter;
            crewMinus = RpgUiTheme.CreateButton(authored,
                "M05 observed crew decrease", new Vector2(100f, 91f),
                new Vector2(52f, 40f), 20, out crewMinusLabel);
            crewPlus = RpgUiTheme.CreateButton(authored,
                "M05 observed crew increase", new Vector2(160f, 91f),
                new Vector2(52f, 40f), 20, out crewPlusLabel);

            tenderLabel = RpgUiTheme.CreateLabel(authored, 18,
                new Vector2(-285f, 31f), new Vector2(310f, 38f));
            tenderLabel.alignment = TextAnchor.MiddleLeft;
            tenderButton = RpgUiTheme.CreateButton(authored,
                "M05 observed tender toggle", new Vector2(145f, 31f),
                new Vector2(220f, 40f), 16, out tenderButtonLabel);

            receiverLabel = RpgUiTheme.CreateLabel(authored, 18,
                new Vector2(-285f, -29f), new Vector2(310f, 38f));
            receiverLabel.alignment = TextAnchor.MiddleLeft;
            receiverButton = RpgUiTheme.CreateButton(authored,
                "M05 observed receiver toggle", new Vector2(145f, -29f),
                new Vector2(220f, 40f), 16, out receiverButtonLabel);

            berthLabel = RpgUiTheme.CreateLabel(authored, 18,
                new Vector2(-285f, -89f), new Vector2(310f, 38f));
            berthLabel.alignment = TextAnchor.MiddleLeft;
            berthValue = RpgUiTheme.CreateLabel(authored, 20,
                new Vector2(-20f, -89f), new Vector2(110f, 38f));
            berthValue.alignment = TextAnchor.MiddleCenter;
            berthMinus = RpgUiTheme.CreateButton(authored,
                "M05 observed berths decrease", new Vector2(100f, -89f),
                new Vector2(52f, 40f), 20, out berthMinusLabel);
            berthPlus = RpgUiTheme.CreateButton(authored,
                "M05 observed berths increase", new Vector2(160f, -89f),
                new Vector2(52f, 40f), 20, out berthPlusLabel);

            status = RpgUiTheme.CreateLabel(authored, 15,
                new Vector2(0f, -145f), new Vector2(840f, 34f));
            status.alignment = TextAnchor.MiddleCenter;
            RpgCjkText.FollowTextSize(status);
            confirmButton = RpgUiTheme.CreateButton(authored,
                "M05 confirm actual arrival", new Vector2(0f, -207f),
                new Vector2(300f, 44f), 18, out confirmLabel);

            crewMinus.onClick.AddListener(DecreaseCrew);
            crewPlus.onClick.AddListener(IncreaseCrew);
            tenderButton.onClick.AddListener(ToggleTender);
            receiverButton.onClick.AddListener(ToggleReceiver);
            berthMinus.onClick.AddListener(DecreaseBerths);
            berthPlus.onClick.AddListener(IncreaseBerths);
            confirmButton.onClick.AddListener(Confirm);

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            RpgUiLocalization.Changed += Refresh;
            Refresh();
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (!HasLiveUi()) return;
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f) return;
            RpgUiTheme.ApplyViewportAspectScale(authored, aspect);
            bool portrait = aspect <= 0.60f;
            bool shortPortrait = portrait && aspect >= 0.50f;
            if (portraitLayout == portrait && shortPortraitLayout == shortPortrait)
                return;
            portraitLayout = portrait;
            shortPortraitLayout = shortPortrait;

            if (backdrop != null)
                backdrop.sizeDelta = new Vector2(950f, portrait ? 1660f : 530f);
            authored.sizeDelta = new Vector2(960f, portrait ? 1620f : 540f);
            if (paper != null)
                paper.sizeDelta = new Vector2(920f, portrait ? 1580f : 515f);

            SetRect(heading.rectTransform, 0f, portrait ? (shortPortrait ? 706f : 700f) : 214f,
                840f, portrait ? (shortPortrait ? 116f : 120f) : 42f);
            SetType(heading, portrait ? 40 : 24, !portrait);

            SetRect(instructions.rectTransform, 0f, portrait ? (shortPortrait ? 548f : 524f) : 163f,
                840f, portrait ? (shortPortrait ? 188f : 200f) : 52f);
            SetType(instructions, portrait ? 35 : 16, !portrait);

            SetRect(crewLabel.rectTransform, portrait ? 0f : -285f,
                portrait ? (shortPortrait ? 418f : 368f) : 91f,
                portrait ? 840f : 310f, portrait ? (shortPortrait ? 56f : 68f) : 38f);
            SetType(crewLabel, portrait ? 34 : 18, !portrait);
            SetRect(crewValue.rectTransform, portrait ? -260f : -20f,
                portrait ? (shortPortrait ? 318f : 286f) : 91f,
                portrait ? 320f : 110f, portrait ? 76f : 38f);
            SetType(crewValue, portrait ? 36 : 20, !portrait);
            float adjusterHeight = portrait ? (shortPortrait ? PhonePrimaryControlHeight : 90f) : 40f;
            SetRect((RectTransform)crewMinus.transform, portrait ? 80f : 100f,
                portrait ? (shortPortrait ? 318f : 279f) : 91f,
                portrait ? 150f : 52f, adjusterHeight);
            SetType(crewMinusLabel, portrait ? 36 : 20, !portrait);
            SetRect((RectTransform)crewPlus.transform, portrait ? 270f : 160f,
                portrait ? (shortPortrait ? 318f : 279f) : 91f,
                portrait ? 150f : 52f, adjusterHeight);
            SetType(crewPlusLabel, portrait ? 36 : 20, !portrait);

            float toggleHeight = portrait ? (shortPortrait ? PhonePrimaryControlHeight : 76f) : 40f;
            SetRect(tenderLabel.rectTransform, portrait ? 0f : -285f,
                portrait ? (shortPortrait ? 208f : 194f) : 31f,
                portrait ? 840f : 310f, portrait ? (shortPortrait ? 56f : 68f) : 38f);
            SetType(tenderLabel, portrait ? 34 : 18, !portrait);
            SetRect((RectTransform)tenderButton.transform, portrait ? 0f : 145f,
                portrait ? (shortPortrait ? 108f : 112f) : 31f,
                portrait ? 840f : 220f, toggleHeight);
            SetType(tenderButtonLabel, portrait ? 34 : 16, !portrait);

            SetRect(receiverLabel.rectTransform, portrait ? 0f : -285f,
                portrait ? (shortPortrait ? -2f : 20f) : -29f,
                portrait ? 840f : 310f, portrait ? (shortPortrait ? 56f : 68f) : 38f);
            SetType(receiverLabel, portrait ? 34 : 18, !portrait);
            SetRect((RectTransform)receiverButton.transform, portrait ? 0f : 145f,
                portrait ? (shortPortrait ? -102f : -62f) : -29f,
                portrait ? 840f : 220f, toggleHeight);
            SetType(receiverButtonLabel, portrait ? 34 : 16, !portrait);

            SetRect(berthLabel.rectTransform, portrait ? 0f : -285f,
                portrait ? (shortPortrait ? -212f : -154f) : -89f,
                portrait ? 840f : 310f, portrait ? (shortPortrait ? 56f : 68f) : 38f);
            SetType(berthLabel, portrait ? 34 : 18, !portrait);
            SetRect(berthValue.rectTransform, portrait ? -260f : -20f,
                portrait ? (shortPortrait ? -312f : -236f) : -89f,
                portrait ? 320f : 110f, portrait ? 76f : 38f);
            SetType(berthValue, portrait ? 36 : 20, !portrait);
            SetRect((RectTransform)berthMinus.transform, portrait ? 80f : 100f,
                portrait ? (shortPortrait ? -312f : -243f) : -89f,
                portrait ? 150f : 52f, adjusterHeight);
            SetType(berthMinusLabel, portrait ? 36 : 20, !portrait);
            SetRect((RectTransform)berthPlus.transform, portrait ? 270f : 160f,
                portrait ? (shortPortrait ? -312f : -243f) : -89f,
                portrait ? 150f : 52f, adjusterHeight);
            SetType(berthPlusLabel, portrait ? 36 : 20, !portrait);

            SetRect(status.rectTransform, 0f, portrait ? (shortPortrait ? -482f : -400f) : -145f,
                840f, portrait ? (shortPortrait ? 180f : 200f) : 34f);
            SetType(status, portrait ? 33 : 15, !portrait);

            SetRect((RectTransform)confirmButton.transform, 0f,
                portrait ? (shortPortrait ? -666f : -600f) : -207f,
                portrait ? 840f : 300f, portrait ? (shortPortrait ? PhonePrimaryControlHeight : 88f) : 44f);
            SetType(confirmLabel, portrait ? 36 : 18, !portrait);
        }

        private static void SetRect(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void SetType(Text label, int size, bool bestFit)
        {
            label.resizeTextForBestFit = bestFit;
            label.fontSize = size;
            label.resizeTextMaxSize = size;
        }

        private bool CanConfirmCurrentReport()
        {
            if (disposed || delivered || crewArrived <= 0 ||
                !M05LandingFacts.TryRead(getInt, out M05LandingReport? saved))
                return false;
            if (saved.HasValue)
                return SameLanding(saved.Value, Report);
            return M05LandingFacts.CanRecord(Report, getInt);
        }

        private static bool SameLanding(M05LandingReport a, M05LandingReport b)
        {
            return a.CrewArrived == b.CrewArrived &&
                a.ReadyRescueBerths == b.ReadyRescueBerths &&
                a.TenderArrived == b.TenderArrived &&
                a.ReceiverMet == b.ReceiverMet;
        }

        public void Refresh()
        {
            if (!HasLiveUi()) return;
            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            heading.font = instructions.font = crewLabel.font = crewValue.font =
                tenderLabel.font = receiverLabel.font = berthLabel.font =
                berthValue.font = status.font = crewMinusLabel.font =
                crewPlusLabel.font = tenderButtonLabel.font =
                receiverButtonLabel.font = berthMinusLabel.font =
                berthPlusLabel.font = confirmLabel.font = font;

            heading.text = M05LandingObservationCopy.Title(departure.Route, zh);
            instructions.text = M05LandingObservationCopy.Instructions(zh);
            crewLabel.text = M05LandingObservationCopy.CrewLabel(
                departure.AssignedCrew, zh);
            crewValue.text = crewArrived + " / " + departure.AssignedCrew;
            crewMinusLabel.text = "−";
            crewPlusLabel.text = "+";
            tenderLabel.text = RpgUiLocalization.Get("m05.landing_observation.tender.label");
            tenderButtonLabel.text = tenderArrived
                ? RpgUiLocalization.Get("m05.landing_observation.tender.arrived")
                : RpgUiLocalization.Get("m05.landing_observation.tender.not_arrived");
            receiverLabel.text = RpgUiLocalization.Get("m05.landing_observation.receiver.label");
            receiverButtonLabel.text = receiverMet
                ? RpgUiLocalization.Get("m05.landing_observation.receiver.met")
                : RpgUiLocalization.Get("m05.landing_observation.receiver.not_met");
            berthLabel.text = M05LandingObservationCopy.BerthLabel(berthCap, zh);
            berthValue.text = readyRescueBerths + " / " + berthCap;
            berthMinusLabel.text = "−";
            berthPlusLabel.text = "+";
            confirmLabel.text = RpgUiLocalization.Get("m05.landing_observation.action.confirm");

            bool active = !delivered;
            crewMinus.interactable = active && crewArrived > 0;
            crewPlus.interactable = active && crewArrived < departure.AssignedCrew;
            tenderButton.interactable = active;
            receiverButton.interactable = active;
            bool capacityCanBeObserved = tenderArrived && receiverMet;
            berthMinus.interactable = active && capacityCanBeObserved &&
                readyRescueBerths > 0;
            berthPlus.interactable = active && capacityCanBeObserved &&
                readyRescueBerths < berthCap;
            confirmButton.interactable = active && CanConfirmCurrentReport();
            status.text = M05LandingObservationCopy.Status(
                crewArrived, readyRescueBerths, tenderArrived, receiverMet, zh);
            if (hullScraped)
                status.text = RpgUiLocalization.Get("m05.landing_observation.status.hull_scraped") +
                    (zh ? string.Empty : " ") + status.text;

            if (active)
                KeepArrivalFocus();
        }

        private void KeepArrivalFocus()
        {
            EventSystem events = EventSystem.current;
            if (Application.isPlaying && events != null && !events.alreadySelecting)
            {
                GameObject selected = events.currentSelectedGameObject;
                if (selected != null && selected.transform.IsChildOf(canvasObject.transform))
                {
                    Selectable control = selected.GetComponent<Selectable>();
                    if (control == null || !control.IsActive() || !control.IsInteractable())
                        events.SetSelectedGameObject(null);
                }
            }
            RpgInputAdapter.KeepDialogFocus(canvasObject.transform, PreferredFocusButton);
        }

        private void DecreaseCrew()
        {
            if (!HasLiveUi() || delivered || crewArrived <= 0) return;
            crewArrived--;
            Refresh();
        }

        private void IncreaseCrew()
        {
            if (!HasLiveUi() || delivered || crewArrived >= departure.AssignedCrew) return;
            crewArrived++;
            Refresh();
        }

        private void ToggleTender()
        {
            if (!HasLiveUi() || delivered) return;
            tenderArrived = !tenderArrived;
            if (!tenderArrived) readyRescueBerths = 0;
            Refresh();
        }

        private void ToggleReceiver()
        {
            if (!HasLiveUi() || delivered) return;
            receiverMet = !receiverMet;
            if (!receiverMet) readyRescueBerths = 0;
            Refresh();
        }

        private void DecreaseBerths()
        {
            if (!HasLiveUi() || delivered || !tenderArrived || !receiverMet ||
                readyRescueBerths <= 0) return;
            readyRescueBerths--;
            Refresh();
        }

        private void IncreaseBerths()
        {
            if (!HasLiveUi() || delivered || !tenderArrived || !receiverMet ||
                readyRescueBerths >= berthCap) return;
            readyRescueBerths++;
            Refresh();
        }

        private void Confirm()
        {
            if (!HasLiveUi() || delivered || !CanConfirmCurrentReport())
                return;
            delivered = true;
            Refresh();
            try
            {
                onConfirmed?.Invoke(Report);
                onConfirmed = null;
            }
            catch
            {
                delivered = false;
                if (!disposed) Refresh();
                throw;
            }
        }

        private bool IsCanvasDestroyed()
        {
            return canvasObject == null || authored == null || heading == null ||
                instructions == null || crewLabel == null || crewValue == null ||
                tenderLabel == null || receiverLabel == null || berthLabel == null ||
                berthValue == null || status == null || crewMinus == null ||
                crewPlus == null || tenderButton == null || receiverButton == null ||
                berthMinus == null || berthPlus == null || confirmButton == null ||
                crewMinusLabel == null || crewPlusLabel == null ||
                tenderButtonLabel == null || receiverButtonLabel == null ||
                berthMinusLabel == null || berthPlusLabel == null || confirmLabel == null;
        }

        private bool HasLiveUi()
        {
            if (disposed) return false;
            if (!IsCanvasDestroyed()) return true;
            Dispose();
            return false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            onConfirmed = null;
            RpgUiLocalization.Changed -= Refresh;
            if (crewMinus != null) crewMinus.onClick.RemoveAllListeners();
            if (crewPlus != null) crewPlus.onClick.RemoveAllListeners();
            if (tenderButton != null) tenderButton.onClick.RemoveAllListeners();
            if (receiverButton != null) receiverButton.onClick.RemoveAllListeners();
            if (berthMinus != null) berthMinus.onClick.RemoveAllListeners();
            if (berthPlus != null) berthPlus.onClick.RemoveAllListeners();
            if (confirmButton != null) confirmButton.onClick.RemoveAllListeners();
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }

    public static class M05LandingObservationCopy
    {
        // M9: copy lives in tools/localization/strings/m05_landing_observation.json and the saved
        // "Rpg UI" tables. Callers pass the language so tests can read either one.
        private static string Copy(string key, bool chinese) =>
            RpgUiLocalization.Get(key, chinese ? RpgUiLocalization.Chinese : RpgUiLocalization.English);

        public static string Title(M03VoyageChoice route, bool zh)
        {
            string routeName = RouteName(route, zh);
            return string.Format(Copy("m05.landing_observation.title", zh), routeName);
        }

        public static string Instructions(bool zh)
        {
            return Copy("m05.landing_observation.instructions", zh);
        }

        public static string CrewLabel(int maximum, bool zh)
        {
            return string.Format(Copy("m05.landing_observation.crew_label", zh), maximum);
        }

        public static string BerthLabel(int maximum, bool zh)
        {
            return string.Format(Copy("m05.landing_observation.berth_label", zh), maximum);
        }

        public static string Status(int crew, int berths, bool tender,
            bool receiver, bool zh)
        {
            if (crew <= 0)
                return Copy("m05.landing_observation.status.count_crew", zh);
            if (!tender || !receiver)
                return Copy("m05.landing_observation.status.no_berths", zh);
            return string.Format(Copy("m05.landing_observation.status.observed", zh), crew, berths);
        }

        private static string RouteName(M03VoyageChoice route, bool zh)
        {
            switch (route)
            {
                case M03VoyageChoice.LuJunEscort:
                    return Copy("m05.landing_observation.route.lu_jun_escort", zh);
                case M03VoyageChoice.QiQueMerchant:
                    return Copy("m05.landing_observation.route.qi_que_merchant", zh);
                case M03VoyageChoice.HanQiaoOfficial:
                    return Copy("m05.landing_observation.route.han_qiao_official", zh);
                case M03VoyageChoice.MixedWithOfficial:
                    return Copy("m05.landing_observation.route.mixed_official", zh);
                case M03VoyageChoice.MixedWithCivilian:
                    return Copy("m05.landing_observation.route.mixed_civilian", zh);
                default:
                    throw new ArgumentOutOfRangeException(nameof(route));
            }
        }
    }
}
