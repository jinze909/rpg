using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Explicit opt-in for Echo Well trial battle presentation. The trial's
    /// battle directors (<see cref="CombatLockBreakRuntimeDirector"/>,
    /// <see cref="BattleClashVfxDirector"/> and
    /// <see cref="BattleFeelAndTelegraphDirector"/>, created by the trial
    /// itself when it registers) use Echo Well behavior only for
    /// the single ORK party the Echo Well trial registers when its own gate
    /// encounter actually starts. Any other ORK battle, including a mainline
    /// party battle with three allies, stays in the neutral
    /// <see cref="BattleContextMode.Generic"/> mode.
    ///
    /// Owns no combat state: ORK remains the only authority for combatants,
    /// HP, turns and battle end. The scope only names which party's ORK
    /// battle may receive the trial presentation, and it never outlives that
    /// party: a destroyed owner (scene unload) reads as unregistered.
    /// </summary>
    public static class EchoWellBattlePresentationScope
    {
        private static OrkPartyBridge owner;

        /// <summary>The registered live party, or null when nothing is registered.</summary>
        public static OrkPartyBridge Owner
        {
            get
            {
                if (ReferenceEquals(owner, null))
                    return null;
                // Unity's overloaded == treats a destroyed component as null:
                // the trial scene has unloaded, so drop the stale reference.
                if (owner == null)
                {
                    owner = null;
                    return null;
                }
                return owner;
            }
        }

        public static bool IsRegistered => Owner != null;

        public static bool IsRegisteredFor(OrkPartyBridge party) =>
            party != null && ReferenceEquals(Owner, party);

        /// <summary>
        /// Called by the Echo Well trial once its own ORK encounter has been
        /// accepted. Replaces any earlier registration.
        /// </summary>
        public static void Register(OrkPartyBridge party)
        {
            if (party == null)
                throw new ArgumentNullException(nameof(party));
            if (ReferenceEquals(owner, party)) return;
            Clear(owner);
            owner = party;
            owner.EncounterReleasing += Release;
        }

        /// <summary>
        /// Clears the registration if <paramref name="party"/> owns it.
        /// Another party's reset can never clear a live trial registration.
        /// </summary>
        public static bool Clear(OrkPartyBridge party)
        {
            if (ReferenceEquals(owner, null) || !ReferenceEquals(owner, party))
                return false;
            owner.EncounterReleasing -= Release;
            owner = null;
            return true;
        }

        private static void Release(OrkPartyBridge party) => Clear(party);

        // Enter Play Mode without a domain reload keeps statics alive; never
        // let a previous session's trial registration leak into a new one.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForNewPlaySession()
        {
            Clear(owner);
        }
    }
}
