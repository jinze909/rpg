using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Scene integration for ST-01 White Reed. The level supplies
    /// cast/location presence; <see cref="TryOpen(Transform)"/> attaches the
    /// backstage view, which calls session methods only on real player
    /// interactions. Presence is checked again at save time, not just at
    /// opening. On the campaign road the cast are static PLACEHOLDER sprites
    /// standing by the stage, so their presence reduces to the player being
    /// at the troupe stop. <see cref="TryOpen()"/> opens a session without any UI.
    /// </summary>
    public sealed class ST01WhiteReedBackstageHost : IDisposable
    {
        private readonly Func<bool> atWhiteReedBackstage;
        private readonly Func<bool> liuLingPresent;
        private readonly Func<bool> liuManPresent;
        private readonly Func<bool> aShaoPerforming;
        private readonly Func<string, int> read;
        private readonly Action<string, int> write;
        private ST01WhiteReedBackstageView activeView;
        private bool disposed;

        public ST01WhiteReedBackstageHost(Func<bool> atWhiteReedBackstage,
            Func<bool> liuLingPresent, Func<bool> liuManPresent,
            Func<bool> aShaoPerforming, Func<string, int> read,
            Action<string, int> write)
        {
            this.atWhiteReedBackstage = atWhiteReedBackstage ??
                throw new ArgumentNullException(nameof(atWhiteReedBackstage));
            this.liuLingPresent = liuLingPresent ??
                throw new ArgumentNullException(nameof(liuLingPresent));
            this.liuManPresent = liuManPresent ??
                throw new ArgumentNullException(nameof(liuManPresent));
            this.aShaoPerforming = aShaoPerforming ??
                throw new ArgumentNullException(nameof(aShaoPerforming));
            this.read = read ?? throw new ArgumentNullException(nameof(read));
            this.write = write ?? throw new ArgumentNullException(nameof(write));
        }

        public ST01WhiteReedBackstageSession Session { get; private set; }
        public bool IsDisposed => disposed;
        public bool IsOpen => !disposed && Session != null;
        public ST01WhiteReedBackstageView ActiveView =>
            activeView != null && !activeView.IsDisposed ? activeView : null;

        private bool Present()
        {
            return atWhiteReedBackstage() &&
                liuLingPresent() && liuManPresent() && aShaoPerforming();
        }

        public bool TryOpen()
        {
            if (disposed || Session != null || !Present() ||
                !ST01WhiteReedBackstageSession.TryCreate(read, out var session))
                return false;
            Session = session;
            return true;
        }

        /// <summary>Opens the session and its backstage panel under
        /// <paramref name="parent"/>. Nothing is saved until the curtain.</summary>
        public bool TryOpen(Transform parent)
        {
            if (disposed || parent == null || ActiveView != null)
                return false;
            if (activeView != null)
            {
                // A panel closed from outside leaves no unsaved progress.
                activeView.Dispose();
                activeView = null;
                Session = null;
            }
            if (!TryOpen())
                return false;
            try
            {
                activeView = new ST01WhiteReedBackstageView(parent, Session, TrySaveAfterPerformance);
            }
            catch
            {
                Session = null;
                throw;
            }
            return true;
        }

        public bool TrySaveAfterPerformance()
        {
            return !disposed && Session != null && Present() &&
                Session.TryCommit(read, write);
        }

        public void Close()
        {
            activeView?.Dispose();
            activeView = null;
            Session = null;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            activeView?.Dispose();
            activeView = null;
            Session = null;
        }

        public bool HasRecordedDeparture =>
            ST01RegionalStoryFacts.TryRead(read, out ST01RegionalOutcome saved) &&
            saved.Departure.HasValue;
    }
}
