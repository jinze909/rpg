using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>How the force-breakout pier battle ended for the extraction night.</summary>
    public enum M07PierBattleOutcome
    {
        /// <summary>ORK ended the fight with the escort down: the pier is taken.</summary>
        Won = 1,
        /// <summary>After a loss the player chose to give up the route for Yi Lei's handover.</summary>
        Handover = 2,
        /// <summary>The fight could not run (no ORK here) and the player stepped back to the night.</summary>
        Cancelled = 3
    }

    /// <summary>
    /// M07 「强行突围」 pier battle (docs/gameplay/STORY_ENCOUNTERS.md, M07 row):
    /// with the evacuation passage open and the miners who won't fight behind
    /// the cargo cover, you and two volunteer miners take the pier from Rus's
    /// three escort guards. Shen Li stays in cover with the miners and Oulin
    /// is in the tunnel; neither fights. ORK resolves every hit; the fight
    /// writes nothing. A win hands the night the plan's unchanged route; a
    /// loss offers Regroup or the existing handover, the player's choice.
    /// </summary>
    public sealed class M07PierBattle : IDisposable
    {
        public const int You = 0, VolunteerA = 1, VolunteerB = 2;
        public const int EscortLead = 0, EscortA = 1, EscortB = 2;

        /// <summary>
        /// Tuned with a brute-force search over every legal command
        /// (STORY_ENCOUNTERS.md, M07 section; unvalidated by players).
        /// Volunteer B stands on the gangway side: the escort lead's first
        /// heavy swing would drive him back outright, the next is for the
        /// other volunteer. No guard keeps swinging at one ally only: once that
        /// ally was down his swings hit nothing and the pier could not be lost.
        /// </summary>
        public static RpgSkirmishRules CreateRules() => new RpgSkirmishRules(
            new[]
            {
                new RpgSkirmishAlly("m07.pier_battle.unit.you", 13, 4, RpgSkirmishSpecial.Cover),
                new RpgSkirmishAlly("m07.pier_battle.unit.volunteer_a", 11, 3, RpgSkirmishSpecial.CountOff),
                new RpgSkirmishAlly("m07.pier_battle.unit.volunteer_b", 9, 3, RpgSkirmishSpecial.CallOut)
            },
            new[]
            {
                new RpgSkirmishEnemy("m07.pier_battle.unit.escort_lead", 16,
                    RpgSkirmishBeat.Rally(), RpgSkirmishBeat.Hit(VolunteerB, 9),
                    RpgSkirmishBeat.Rally(), RpgSkirmishBeat.Hit(VolunteerA, 7)),
                new RpgSkirmishEnemy("m07.pier_battle.unit.escort_a", 9,
                    RpgSkirmishBeat.Hit(VolunteerA, 4), RpgSkirmishBeat.Hit(You, 4)),
                new RpgSkirmishEnemy("m07.pier_battle.unit.escort_b", 8,
                    RpgSkirmishBeat.Hit(VolunteerB, 3), RpgSkirmishBeat.Hit(You, 3))
            },
            leader: EscortLead);

        public static RpgSkirmishCopy Copy => new RpgSkirmishCopy
        {
            TitleKey = "m07.pier_battle.title",
            ObjectiveKey = "m07.pier_battle.objective",
            WonKey = "m07.pier_battle.won",
            LostKey = "m07.pier_battle.lost",
            RetryKey = "m07.pier_battle.regroup",
            BackOffKey = "m07.pier_battle.handover",
            CancelKey = "m07.pier_battle.cancel"
        };

        /// <summary>
        /// The pier as the fight band shows it: the miners behind the cargo
        /// cover at the left, the gangway at the right. Placeholder sprites
        /// (production/KNOWN_ISSUES.md M07-PIERBATTLE-001).
        /// </summary>
        public static RpgSkirmishArena CreateArena(RpgPixelArtManifest art)
        {
            var arena = new RpgSkirmishArena
            {
                Sky = new Color(0.04f, 0.06f, 0.11f, 1f),
                Ground = new Color(0.33f, 0.33f, 0.32f, 1f),
                PropColor = new Color(0.86f, 0.84f, 0.78f, 1f),
                PropCount = 0
            };
            if (art == null)
                return arena;
            arena.AllySprites = new[] { art.S00PlayerReady, art.WhitewaterRescuerReady, art.RescueRiggerIdle };
            arena.EnemySprites = new[] { art.BridgeGuardIdle, art.BridgeGuardIdle, art.BridgeGuardIdle };
            arena.Sheltered = new[] { art.MiningFamilySaltVendor, art.WhitewaterRetreatCook };
            arena.Cover = art.M07CargoCoverCrateClosed;
            arena.Goal = art.M07BoardingGangwayLowered;
            return arena;
        }

        private readonly Action<M07PierBattleOutcome> finished;
        private bool disposed;

        public RpgSkirmishRunner Runner { get; }
        public RpgSkirmishView View { get; }
        public bool IsDisposed => disposed;

        /// <param name="finished">How the fight ended; never called after <see cref="Dispose"/>.</param>
        public M07PierBattle(Transform uiParent, Action<M07PierBattleOutcome> finished)
        {
            if (uiParent == null) throw new ArgumentNullException(nameof(uiParent));
            this.finished = finished ?? throw new ArgumentNullException(nameof(finished));
            Runner = RpgSkirmishRunner.Begin(CreateRules());
            try
            {
                View = new RpgSkirmishView(uiParent, Runner, Copy, HandleFinished,
                    CreateArena(RpgPixelArtManifest.LoadDefault()));
            }
            catch
            {
                Runner.Stop();
                throw;
            }
        }

        /// <summary>Lays the fight out for a screen shape (see RpgSkirmishView).</summary>
        public void LayoutForViewportAspect(float aspect)
        {
            if (!disposed && View != null)
                View.LayoutForViewportAspect(aspect);
        }

        // The shared panel reports true only for a won fight. False is
        // either the handover after a loss or stepping back when ORK could
        // not run the fight; the runner's phase tells them apart.
        private void HandleFinished(bool won)
        {
            if (disposed) return;
            M07PierBattleOutcome outcome;
            if (won && Runner != null && Runner.Phase == RpgSkirmishPhase.Won)
                outcome = M07PierBattleOutcome.Won;
            else if (Runner != null && Runner.Phase == RpgSkirmishPhase.Lost)
                outcome = M07PierBattleOutcome.Handover;
            else
                outcome = M07PierBattleOutcome.Cancelled;
            Action<M07PierBattleOutcome> report = finished;
            Dispose();
            report(outcome);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            View?.Dispose();
            if (Runner != null)
                Runner.Stop();
        }
    }
}
