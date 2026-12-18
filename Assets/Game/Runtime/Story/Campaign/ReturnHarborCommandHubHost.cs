using System;
using UnityEngine;

namespace Rpg.Runtime
{
    public enum ReturnCommandHubMode
    {
        None = 0,
        StoryLedger = 1,
        RosterCase = 2,
        RegionalStory = 3,
        FinaleFlow = 4
    }

    /// <summary>
    /// Top-level scene-callable Linchao Harbor / World-Map command hub coordinator.
    /// Owns and enforces strict single-active-panel mutual exclusion across:
    /// - ReturnStoryLedgerHost (progress &amp; journal overlay),
    /// - ReturnRosterCasesHubHost (RC-01..RC-05),
    /// - ReturnRegionalStoriesHubHost (ST-01, ST-02, ST-03, ST-05, ST-06), and
    /// - ReturnFinaleFlowHost (M10-M16 Act-3 sequence).
    /// </summary>
    public sealed class ReturnHarborCommandHubHost : IDisposable
    {
        private readonly Transform uiParent;
        private readonly ReturnStoryLedgerHost ledgerHost;
        private readonly ReturnRosterCasesHubHost rosterHub;
        private readonly ReturnRegionalStoriesHubHost regionalHub;
        private readonly ReturnFinaleFlowHost finaleHub;
        private readonly Func<string, int> getInt;
        private bool disposed;
        private bool openingPanel;
        private bool openingCancelled;

        public ReturnStoryLedgerHost LedgerHost => ledgerHost;
        public ReturnRosterCasesHubHost RosterHub => rosterHub;
        public ReturnRegionalStoriesHubHost RegionalHub => regionalHub;
        public ReturnFinaleFlowHost FinaleHub => finaleHub;
        public bool IsDisposed => disposed;

        public ReturnCommandHubMode ActiveMode
        {
            get
            {
                if (disposed) return ReturnCommandHubMode.None;
                if (ledgerHost.IsOpen) return ReturnCommandHubMode.StoryLedger;
                if (rosterHub.HasActiveCase) return ReturnCommandHubMode.RosterCase;
                if (regionalHub.HasActiveStory) return ReturnCommandHubMode.RegionalStory;
                if (finaleHub.HasActiveHost) return ReturnCommandHubMode.FinaleFlow;
                return ReturnCommandHubMode.None;
            }
        }

        public bool HasAnyActivePanel => ActiveMode != ReturnCommandHubMode.None;

        public ReturnHarborCommandHubHost(
            Transform uiParent,
            Func<string, int> getInt,
            Action<string, int> setInt,
            ReturnRosterCasesHubContext rosterContext = null,
            ReturnRegionalStoriesHubContext regionalContext = null,
            ReturnFinaleFlowContext finaleContext = null)
        {
            if (uiParent == null) throw new ArgumentNullException(nameof(uiParent));
            this.uiParent = uiParent;
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            if (setInt == null) throw new ArgumentNullException(nameof(setInt));

            ledgerHost = new ReturnStoryLedgerHost(uiParent, getInt);
            rosterHub = new ReturnRosterCasesHubHost(
                uiParent, rosterContext ?? new ReturnRosterCasesHubContext(), getInt, setInt);
            regionalHub = new ReturnRegionalStoriesHubHost(
                uiParent, regionalContext ?? new ReturnRegionalStoriesHubContext(), getInt, setInt);
            finaleHub = new ReturnFinaleFlowHost(
                uiParent, finaleContext ?? new ReturnFinaleFlowContext(), getInt, setInt);
        }

        public bool TryBuildProgressSnapshot(out ReturnStoryProgressSnapshot snapshot)
        {
            snapshot = default;
            if (disposed)
                return false;
            return ReturnStoryLedger.TryBuildSnapshot(getInt, out snapshot);
        }

        public bool TryOpenStoryLedger(Action onClosed = null) =>
            TryOpenPanel(ReturnCommandHubMode.StoryLedger,
                () => ledgerHost.TryOpenOrRefresh(onClosed));

        public bool TryOpenRosterCase(ReturnRosterCaseId caseId) =>
            TryOpenPanel(ReturnCommandHubMode.RosterCase,
                () => rosterHub.TryOpenCase(caseId));

        public bool TryOpenRegionalStory(ReturnRegionalStoryId storyId) =>
            TryOpenPanel(ReturnCommandHubMode.RegionalStory,
                () => regionalHub.TryOpenStory(storyId));

        public bool TryOpenNextFinaleStage() =>
            TryOpenPanel(ReturnCommandHubMode.FinaleFlow, finaleHub.TryOpenNextStage);

        // Scene and fact callbacks can synchronously re-enter this hub before
        // the first child becomes visible to ActiveMode. Reserve the opening
        // slot until dispatch finishes, including any cancellation cleanup.
        private bool TryOpenPanel(ReturnCommandHubMode requested, Func<bool> open)
        {
            if (disposed || uiParent == null || openingPanel)
                return false;

            ReturnCommandHubMode active = ActiveMode;
            if (active != ReturnCommandHubMode.None && active != requested)
                return false;

            openingPanel = true;
            openingCancelled = false;
            try
            {
                bool opened = open();
                return opened && !openingCancelled && !disposed && uiParent != null;
            }
            finally
            {
                try
                {
                    // A child may only become active after a synchronous close
                    // or dispose callback returns. Retire that late child too.
                    if (openingCancelled || disposed || uiParent == null)
                        ClosePanels();
                }
                finally
                {
                    openingPanel = false;
                    openingCancelled = false;
                }
            }
        }

        public void CloseActivePanel()
        {
            if (disposed) return;
            if (openingPanel)
                openingCancelled = true;
            ClosePanels();
        }

        private void ClosePanels()
        {
            ledgerHost.Close();
            rosterHub.CloseActiveCase();
            regionalHub.CloseActiveStory();
            finaleHub.CloseActiveHost();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            ledgerHost.Dispose();
            rosterHub.Dispose();
            regionalHub.Dispose();
            finaleHub.Dispose();
        }
    }
}
