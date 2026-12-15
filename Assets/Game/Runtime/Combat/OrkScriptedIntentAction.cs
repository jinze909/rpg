using System.Collections.Generic;
using GamingIsLove.ORKFramework;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// The owner of a scripted encounter. ORK calls it once, while the
    /// action calculates, to apply the frozen resolution of that action.
    /// </summary>
    public interface IOrkScriptedIntentResolver
    {
        void Resolve(OrkScriptedIntentAction action);
    }

    /// <summary>
    /// An ORK battle action whose effect was decided before ORK ran it: one
    /// frozen S00 enemy intent (or the hero's tutorial command). ORK still
    /// owns the turn order, the action queue, the turn cost and the death
    /// check; the resolver only applies the already-previewed numbers,
    /// through <see cref="ApplyDamage"/>. Follows the OpenGateAction pattern
    /// in <see cref="OrkPartyBridge"/>: a <see cref="NoneAction"/> without
    /// the default "none" animation.
    /// </summary>
    public sealed class OrkScriptedIntentAction : NoneAction
    {
        /// <summary>Slot of the hero's own command; enemy slots are 0 and up.</summary>
        public const int HeroSlot = -1;

        private readonly IOrkScriptedIntentResolver resolver;
        private readonly string displayName;
        private bool resolved;

        public OrkScriptedIntentAction(Combatant user, IOrkScriptedIntentResolver resolver,
            int turn, int slot, string displayName)
            : base(user, false)
        {
            this.resolver = resolver;
            this.displayName = displayName;
            Turn = turn;
            Slot = slot;
        }

        /// <summary>0-based tutorial turn this action was frozen for.</summary>
        public int Turn { get; }

        /// <summary>Enemy index, or <see cref="HeroSlot"/>.</summary>
        public int Slot { get; }

        public bool IsHeroAction => Slot == HeroSlot;

        /// <summary>True once ORK has calculated (applied) this action.</summary>
        public bool Resolved => resolved;

        public override string GetName() => displayName ?? base.GetName();

        // The stage presents the exchange; skip ORK's "none" notification
        // and battle animation, as OpenGateAction does.
        protected override void ActionStartSetup() { }

        public override void Calculate(List<Combatant> targets, float damageFactor,
            ActionCalculationOptions options, GameObject flyingTextTarget, ActionCalculationFinished notify)
        {
            // A user that died before its turn never calculates (ORK checks
            // CanUse before Calculate); the guard keeps one result per action.
            if (!resolved && CanUse())
            {
                resolved = true;
                resolver?.Resolve(this);
            }
            base.Calculate(targets, damageFactor, options, flyingTextTarget, notify);
        }

        /// <summary>
        /// Removes <paramref name="damage"/> HP through ORK's own status
        /// pipeline: death check, flying text and change notifications.
        /// Damage limits and barriers are ignored so the previewed number is
        /// exactly the number dealt. Never post-patches HP with SetValue.
        /// </summary>
        public static void ApplyDamage(Combatant target, Combatant source, int damage, object origin)
        {
            if (target == null || damage <= 0 || target.Status.IsDead)
                return;
            target.Status[OrkPartyBridge.HealthStatusIndex].AddValueAccess(-damage,
                false, true, false, true, true, true, false,
                new StatusValueChangeSource(origin, source));
        }
    }
}
