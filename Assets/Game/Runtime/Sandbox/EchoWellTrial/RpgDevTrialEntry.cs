using System;
using GamingIsLove.Makinom;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rpg.Runtime
{
    /// <summary>
    /// Developer / CI entry into the Echo Well signal trial sandbox. The trial
    /// is a development play sample, not part of the story: the title never
    /// shows a button, prompt or shortcut for it. Editor sessions (tests,
    /// smoke, CI) and players started with <see cref="DevTrialArgument"/> may
    /// open it from a live title through <see cref="OpenDevTrial"/> /
    /// <see cref="OpenTrial"/>. The dependency points from this sandbox to
    /// the title, never the other way round.
    /// </summary>
    public static class RpgDevTrialEntry
    {
        public const string SceneName = "EchoWellTrial";
        public const string DevTrialArgument = "-rpg-dev-trial";
        private static bool? devTrialArgumentPresent;

        public static bool DevTrialEntryEnabled
        {
            get
            {
                if (Application.isEditor)
                    return true;
                devTrialArgumentPresent ??= HasDevTrialArgument(Environment.GetCommandLineArgs());
                return devTrialArgumentPresent.Value;
            }
        }

        // Exact, case-sensitive match only: a prefix, a value or a similar
        // switch never unlocks the developer entry in a player build.
        public static bool HasDevTrialArgument(string[] args)
        {
            if (args == null)
                return false;
            foreach (string arg in args)
                if (string.Equals(arg, DevTrialArgument, StringComparison.Ordinal))
                    return true;
            return false;
        }

        // The developer role encounter applies only to the next loaded
        // EchoWell scene. Otherwise a later prototype comparison or reload
        // can silently inherit the previous battle mode.
        public static bool RoleEncounterRequested { get; private set; }

        internal static bool ConsumeRoleEncounterRequest()
        {
            if (!RoleEncounterRequested) return false;
            RoleEncounterRequested = false;
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            devTrialArgumentPresent = null;
            RoleEncounterRequested = false;
            SceneManager.sceneLoaded -= ClearRequestOutsideTrial;
            SceneManager.sceneLoaded += ClearRequestOutsideTrial;
        }

        // Any other single-mode scene load (the Bootstrap title in particular) drops a request
        // that was never consumed by an EchoWell load.
        private static void ClearRequestOutsideTrial(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single && scene.name != SceneName)
                RoleEncounterRequested = false;
        }

        // The title shows a type-neutral return summary line; only developer
        // sessions supply the trial's last exit. Players never reach the trial,
        // so their title line stays exactly as before: empty.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterReturnSummary()
        {
            if (DevTrialEntryEnabled)
                RpgTitleEntrance.ReturnSummarySource = BuildReturnSummary;
        }

        // Developer / CI entry into the EchoWell role encounter (the former
        // title "Enter the trial" button). Not reachable from any title
        // control or shortcut; see DevTrialEntryEnabled.
        public static AsyncOperation OpenDevTrial(this RpgTitleEntrance entrance)
        {
            if (entrance == null)
                throw new ArgumentNullException(nameof(entrance));
            if (!DevTrialEntryEnabled || !entrance.CanLeaveTitle)
                return entrance.PendingSceneLoad;
            RoleEncounterRequested = true;
            AsyncOperation load = entrance.OpenTrial();
            if (load == null)
                RoleEncounterRequested = false;
            return load;
        }

        // Developer / CI entry into the original movement/formation prototype
        // (fixed formation is chosen in code: OrkPartyBridge.SetPreferredFixedFormation).
        public static AsyncOperation OpenTrial(this RpgTitleEntrance entrance)
        {
            if (entrance == null)
                throw new ArgumentNullException(nameof(entrance));
            if (!DevTrialEntryEnabled)
                return entrance.PendingSceneLoad;
            return entrance.LeaveForScene(SceneName);
        }

        // ------------------------------------------------ last trial exit
        // TrialFlowController.ReturnToBootstrap records these Makinom facts.

        private static VariableHandler Variables => Maki.Initialized ? Maki.Game?.Variables : null;

        public static int LastReturnOutcome =>
            Variables?.GetInt(EchoWellSignalKeys.EntryOutcomeKey) ?? 0;

        public static bool LastReturnOutcomeRecorded =>
            (Variables?.GetInt(EchoWellSignalKeys.EntryOutcomeRecordedKey) ?? 0) != 0;

        public static bool LastReturnCartKitRecovered => LastReturnOutcome == 2 &&
            (Variables?.GetInt(EchoWellSignalKeys.EntryCartKitKey) ?? 0) != 0;

        public static bool LastReturnSafeRouteMarked => LastReturnCartKitRecovered &&
            (Variables?.GetInt(EchoWellSignalKeys.EntrySafeRouteKey) ?? 0) != 0;

        public static int LastReturnBeastContacts =>
            Mathf.Clamp(Variables?.GetInt(EchoWellSignalKeys.EntryBeastContactsKey) ?? 0, 0, 999);

        public static string BuildReturnSummary()
        {
            if (Variables == null)
                return string.Empty;
            return FormatReturnSummary(LastReturnOutcome, LastReturnOutcomeRecorded,
                LastReturnCartKitRecovered, LastReturnSafeRouteMarked, LastReturnBeastContacts);
        }

        // Without any recorded exit (every player session) the line is empty
        // and no string table is consulted.
        public static string FormatReturnSummary(int result, bool outcomeRecorded,
            bool cartKitRecovered, bool safeRouteMarked, int contacts)
        {
            string encounterReport = contacts > 0
                ? string.Format(RpgUiLocalization.Get("entry.contacts"), contacts)
                : result > 0 ? RpgUiLocalization.Get("entry.clean_evasion") : "";
            return result == 2
                ? RpgUiLocalization.Get("entry.safe_corrected") +
                    (cartKitRecovered ? RpgUiLocalization.Get("entry.kit_recovered") : "") +
                    (safeRouteMarked ? RpgUiLocalization.Get("entry.route_posted") : "") +
                    encounterReport
                : result == 1 ? RpgUiLocalization.Get("entry.safe_pending") +
                    encounterReport
                : contacts > 0 || outcomeRecorded
                    ? string.Format(RpgUiLocalization.Get("entry.withdrawn"), contacts)
                    : "";
        }
    }
}
