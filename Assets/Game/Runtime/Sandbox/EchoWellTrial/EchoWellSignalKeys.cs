namespace Rpg.Runtime
{
    // Values are persisted by Makinom. Keep numeric ordering stable for
    // previously saved scenes and the existing Play Mode replay tests.
    public enum BellSignal { Ready, Ringing, Wrapped, Searching }

    // One source of truth for the game's Makinom-owned scene signals.
    // These are not a second quest, item, combat or save authority.
    public static class EchoWellSignalKeys
    {
        public const string SignalKey = "rpg.trial.echo-well.bell";
        public const string CarryKey = "rpg.trial.echo-well.carrying-bell";
        public const string GateKey = "rpg.trial.echo-well.inner-gate";
        public const string SurveyorClueKey = "rpg.trial.echo-well.surveyor-route";
        public const string PlankSecuredKey = "rpg.trial.echo-well.upper-plank-secured";
        public const string LowerPlankBrokenKey = "rpg.trial.echo-well.lower-plank-broken";
        public const string EscortKey = "rpg.trial.echo-well.surveyor-escorted";
        public const string BeastContactKey = "rpg.trial.echo-well.player-caught-by-beast";
        public const string RescueKey = "rpg.trial.echo-well.surveyor-rescued";
        public const string FalseMarkerClearedKey = "rpg.trial.echo-well.false-route-corrected";
        public const string SafeRouteMarkedKey = "rpg.trial.echo-well.safe-route-marked";
        public const string RopeObservedKey = "rpg.trial.echo-well.rope-observed";
        public const string CartObservedKey = "rpg.trial.echo-well.cart-observed";
        public const string CartKitReclaimedKey = "rpg.trial.echo-well.cart-kit-reclaimed";
        public const string CartClueSharedKey = "rpg.trial.echo-well.cart-clue-shared";
        public const string RopeRecoveredKey = "rpg.trial.echo-well.rope-recovered";
        public const string EscortLineKey = "rpg.trial.echo-well.surveyor-guide-line";
        public const string ClawsObservedKey = "rpg.trial.echo-well.claws-observed";
        public const string RescueApproachKey = "rpg.trial.echo-well.rescue-approach";
        public const string DirectCombatStartedKey = "rpg.trial.echo-well.direct-combat-started";
        public const string DirectCombatCompleteKey = "rpg.trial.echo-well.direct-combat-complete";
        public const string EntryOutcomeKey = "rpg.trial.echo-well.last-return-outcome";
        public const string EntryOutcomeRecordedKey = "rpg.trial.echo-well.last-return-recorded";
        public const string EntryCartKitKey = "rpg.trial.echo-well.last-return-cart-kit";
        public const string EntrySafeRouteKey = "rpg.trial.echo-well.last-return-safe-route";
        public const string EntryBeastContactsKey = "rpg.trial.echo-well.last-return-beast-contacts";
        // One authoritative registry of scene-local keys reset on an explicit
        // retry. Return-summary keys are deliberately excluded; those facts
        // survive a repeat attempt and are owned by the entry flow.
        public static readonly string[] RetryResetKeys =
        {
            SignalKey, RescueApproachKey, DirectCombatStartedKey, DirectCombatCompleteKey,
            CarryKey, GateKey, SurveyorClueKey, PlankSecuredKey,
            LowerPlankBrokenKey, EscortKey, BeastContactKey, RescueKey,
            FalseMarkerClearedKey, SafeRouteMarkedKey, RopeObservedKey,
            CartObservedKey, CartKitReclaimedKey, CartClueSharedKey,
            RopeRecoveredKey, EscortLineKey, ClawsObservedKey
        };
    }
}
