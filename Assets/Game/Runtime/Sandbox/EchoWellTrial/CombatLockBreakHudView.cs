using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Runtime
{
    /// <summary>
    /// Reusable, visual-only UGUI HUD bar for rendering an active combat host's
    /// EnemyLockBar, MomentumGauge (0..3) and EchoWell acoustic-break status
    /// in the top safe margin.
    /// Strictly presentation-only: owns no ORK HP, damage, turn, or win state,
    /// has no GraphicRaycaster (never blocks UGUI input), and renders only
    /// host-supplied authoritative tracker state.
    /// </summary>
    public sealed class CombatLockBreakHudView : IDisposable
    {
        private const float NarrowPortraitAspect = 0.60f;

        private readonly GameObject canvasObject;
        private readonly RectTransform panel;
        private readonly Image borderImage;
        private readonly RectTransform backingRect;
        private readonly Text objectiveLabel;
        private readonly Text locksLabel;
        private readonly Text momentumLabel;
        private EchoWellAcousticBreakTracker echoWellTracker;
        private bool portraitLayout;
        private bool disposed;

        public RectTransform Panel => panel;
        public Text ObjectiveLabel => objectiveLabel;
        public Text LocksLabel => locksLabel;
        public Text MomentumLabel => momentumLabel;
        public bool IsDisposed => disposed || CanvasDestroyed();

        public CombatLockBreakHudView(Transform parent,
            EchoWellAcousticBreakTracker echoWellTracker)
        {
            // Validate before creating any canvas or subscribing to locale changes.
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.echoWellTracker = echoWellTracker ??
                throw new ArgumentNullException(nameof(echoWellTracker));

            // Pure visual HUD overlay (no GraphicRaycaster) so it never blocks clicks.
            canvasObject = new GameObject("Combat lock-break HUD canvas",
                typeof(RectTransform), typeof(Canvas));
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 124;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(
                RpgUiTheme.ReferenceWidth, RpgUiTheme.ReferenceHeight);
            RpgUiTheme.FitReferenceArea(scaler);

            var holder = new GameObject("Combat lock-break top strip", typeof(RectTransform));
            holder.transform.SetParent(canvasObject.transform, false);
            panel = (RectTransform)holder.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 1f);
            panel.sizeDelta = new Vector2(780f, 58f);
            panel.anchoredPosition = new Vector2(0f, -44f);

            borderImage = RpgUiTheme.CreatePanel(panel, "Lock-break border",
                new Vector2(780f, 58f), new Color(0.68f, 0.58f, 0.40f, 0.92f));
            backingRect = RpgUiTheme.CreatePanel(panel, "Lock-break backing",
                new Vector2(776f, 54f), new Color(0.06f, 0.08f, 0.11f, 0.92f)).rectTransform;

            Color ink = new Color(0.94f, 0.90f, 0.82f, 1f);
            objectiveLabel = RpgUiTheme.CreateLabel(panel, 14,
                new Vector2(-120f, 13f), new Vector2(510f, 22f), ink);
            objectiveLabel.alignment = TextAnchor.MiddleLeft;
            objectiveLabel.horizontalOverflow = HorizontalWrapMode.Wrap;

            momentumLabel = RpgUiTheme.CreateLabel(panel, 14,
                new Vector2(260f, 13f), new Vector2(220f, 22f), new Color(0.96f, 0.80f, 0.42f, 1f));
            momentumLabel.alignment = TextAnchor.MiddleRight;
            momentumLabel.horizontalOverflow = HorizontalWrapMode.Wrap;

            locksLabel = RpgUiTheme.CreateLabel(panel, 13,
                new Vector2(0f, -13f), new Vector2(746f, 22f), ink);
            locksLabel.alignment = TextAnchor.MiddleLeft;
            locksLabel.horizontalOverflow = HorizontalWrapMode.Wrap;

            LayoutForViewportAspect((float)Mathf.Max(1, Screen.width) /
                Mathf.Max(1, Screen.height));
            RpgUiLocalization.Changed += Refresh;
            Refresh();
        }

        public void LayoutForViewportAspect(float aspect)
        {
            if (disposed) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0f)
                return;
            RpgUiTheme.ApplyViewportAspectScale(panel, aspect);
            ApplyLayout(aspect <= NarrowPortraitAspect);
        }

        private void ApplyLayout(bool portrait)
        {
            if (portrait == portraitLayout)
                return;
            portraitLayout = portrait;

            RectTransform borderRect = borderImage.rectTransform;
            if (portrait)
            {
                panel.sizeDelta = new Vector2(920f, 248f);
                panel.anchoredPosition = new Vector2(0f, -146f);
                borderRect.sizeDelta = new Vector2(920f, 248f);
                backingRect.sizeDelta = new Vector2(914f, 242f);

                SetRect(momentumLabel.rectTransform, new Vector2(0f, 84f), new Vector2(864f, 44f));
                momentumLabel.alignment = TextAnchor.MiddleLeft;
                SetType(momentumLabel, 30, false);

                SetRect(objectiveLabel.rectTransform, new Vector2(0f, 14f), new Vector2(864f, 80f));
                objectiveLabel.alignment = TextAnchor.MiddleLeft;
                SetType(objectiveLabel, 29, false);

                SetRect(locksLabel.rectTransform, new Vector2(0f, -72f), new Vector2(864f, 76f));
                locksLabel.alignment = TextAnchor.MiddleLeft;
                SetType(locksLabel, 28, false);
                return;
            }

            panel.sizeDelta = new Vector2(780f, 58f);
            panel.anchoredPosition = new Vector2(0f, -44f);
            borderRect.sizeDelta = new Vector2(780f, 58f);
            backingRect.sizeDelta = new Vector2(776f, 54f);

            SetRect(objectiveLabel.rectTransform, new Vector2(-120f, 13f), new Vector2(510f, 22f));
            objectiveLabel.alignment = TextAnchor.MiddleLeft;
            SetType(objectiveLabel, 14, true);

            SetRect(momentumLabel.rectTransform, new Vector2(260f, 13f), new Vector2(220f, 22f));
            momentumLabel.alignment = TextAnchor.MiddleRight;
            SetType(momentumLabel, 14, true);

            SetRect(locksLabel.rectTransform, new Vector2(0f, -13f), new Vector2(746f, 22f));
            locksLabel.alignment = TextAnchor.MiddleLeft;
            SetType(locksLabel, 13, true);
        }

        private static void SetRect(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void SetType(Text label, int size, bool bestFit)
        {
            label.fontSize = size;
            label.resizeTextForBestFit = bestFit;
            label.resizeTextMaxSize = size;
        }

        public void Refresh()
        {
            if (disposed) return;
            if (CanvasDestroyed())
            {
                Dispose();
                return;
            }

            bool zh = RpgUiLocalization.Language == RpgUiLocalization.Chinese;
            Font font = RpgUiLocalization.ResolveUiTextFont();
            objectiveLabel.font = locksLabel.font = momentumLabel.font = font;

            if (echoWellTracker != null)
            {
                objectiveLabel.text = FormatEchoWellObjective(echoWellTracker, zh);
                momentumLabel.text = FormatMomentum(echoWellTracker.Momentum, zh);
                locksLabel.text = FormatLockBar(echoWellTracker.AcousticLocks, zh);
                borderImage.color = echoWellTracker.IsBeastBroken
                    ? new Color(0.42f, 0.78f, 0.92f, 0.95f)
                    : new Color(0.84f, 0.64f, 0.32f, 0.92f);
            }
        }

        public static string FormatMomentum(MomentumGauge gauge, bool zh)
        {
            if (gauge == null) return string.Empty;
            var sb = new StringBuilder();
            sb.Append(zh ? "稳势 " : "Momentum ");
            for (int i = 0; i < MomentumGauge.MaxPoints; i++)
                sb.Append(i < gauge.Current ? "◆" : "◇");
            sb.Append(" (").Append(gauge.Current).Append('/').Append(MomentumGauge.MaxPoints).Append(')');
            return sb.ToString();
        }

        public static string FormatEchoWellObjective(EchoWellAcousticBreakTracker tracker, bool zh)
        {
            if (tracker == null) return string.Empty;
            if (tracker.IsBeastBroken)
                return zh
                    ? "借声兽已破防（BREAK）· 可趁机集火或安全脱身"
                    : "BEAST BROKEN · Punish via ORK or Disengage Safely";
            return zh
                ? "听觉护甲剩余 " + tracker.AcousticLocks.RemainingLocks + "/" + tracker.AcousticLocks.TotalLocks
                : "Acoustic Armor " + tracker.AcousticLocks.RemainingLocks + "/" + tracker.AcousticLocks.TotalLocks;
        }

        public static string FormatLockBar(EnemyLockBar bar, bool zh)
        {
            if (bar == null) return string.Empty;
            if (bar.IsBroken)
                return zh ? "[已破锁 BREAK · 威胁取消]" : "[LOCKS BROKEN · CANCELLED]";

            var sb = new StringBuilder();
            sb.Append(zh ? "破锁需求：" : "Locks: ");
            bool first = true;
            foreach (CombatLockKind kind in new[]
            {
                CombatLockKind.WetClothMuffle,
                CombatLockKind.DecoyBellRing
            })
            {
                if (!bar.HasRemainingLock(kind)) continue;
                if (!first) sb.Append(" + ");
                sb.Append('[').Append(LockName(kind, zh)).Append(']');
                first = false;
            }
            if (bar.ThreatMitigationPercent > 0)
                sb.Append(zh ? " (已减威 " : " (-").Append(bar.ThreatMitigationPercent).Append("%)");
            return sb.ToString();
        }

        private static string LockName(CombatLockKind kind, bool zh)
        {
            switch (kind)
            {
                case CombatLockKind.WetClothMuffle:
                    return zh ? "湿布消音" : "Wet Cloth";
                case CombatLockKind.DecoyBellRing:
                    return zh ? "铜铃诱敌" : "Decoy Bell";
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        private bool CanvasDestroyed()
        {
            return canvasObject == null || panel == null || borderImage == null ||
                backingRect == null || objectiveLabel == null ||
                locksLabel == null || momentumLabel == null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            echoWellTracker = null;
            RpgUiLocalization.Changed -= Refresh;
            RpgUiTheme.SafeDestroyCanvas(canvasObject);
        }
    }
}
