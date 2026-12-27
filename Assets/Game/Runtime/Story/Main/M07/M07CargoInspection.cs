using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// M07 「货运掩护」 crate inspection (docs/gameplay/STORY_ENCOUNTERS.md,
    /// M07 货运掩护 row; 暂定，待 John 确认): the salt crates with people
    /// inside are on the dock when a lead inspector and two guards come to
    /// pry the lids. You and the carrier's boatman keep them off. The scene
    /// script has no fight here; this one writes nothing. A win hands the
    /// night the plan's unchanged route; a loss offers another try or the
    /// existing handover, the player's choice.
    /// </summary>
    public sealed class M07CargoInspection : IDisposable
    {
        public const int You = 0, Boatman = 1;
        // The two guards stand in front; the lead inspector is at the back, so
        // the cards and the dock read left to right as guard, guard, lead.
        public const int GuardA = 0, GuardB = 1, InspectorLead = 2;

        /// <summary>
        /// Tuned with tools/gameplay/m07_cargo_inspection_sim.py (brute force
        /// over every legal command; unvalidated by players). Both going straight
        /// for the screened lead loses in round 3; strikes alone cannot keep both
        /// of you standing; covering the boatman, calling out a guard's move,
        /// or both, wins in 5 rounds. Random play wins about 15% of games.
        /// </summary>
        public static RpgSkirmishRules CreateRules() => new RpgSkirmishRules(
            new[]
            {
                new RpgSkirmishAlly("m07.cargo_inspection.unit.you", 12, 4, RpgSkirmishSpecial.Cover),
                new RpgSkirmishAlly("m07.cargo_inspection.unit.boatman", 8, 3, RpgSkirmishSpecial.CallOut)
            },
            new[]
            {
                new RpgSkirmishEnemy("m07.cargo_inspection.unit.guard_a", 6,
                    RpgSkirmishBeat.Hit(You, 4), RpgSkirmishBeat.Hit(Boatman, 4)),
                new RpgSkirmishEnemy("m07.cargo_inspection.unit.guard_b", 5,
                    RpgSkirmishBeat.Hit(Boatman, 3), RpgSkirmishBeat.Hit(You, 3)),
                new RpgSkirmishEnemy("m07.cargo_inspection.unit.inspector", 11,
                    RpgSkirmishBeat.Rally(), RpgSkirmishBeat.Hit(Boatman, 8), RpgSkirmishBeat.Hit(You, 4))
            },
            leader: InspectorLead);

        public static RpgSkirmishCopy Copy => new RpgSkirmishCopy
        {
            TitleKey = "m07.cargo_inspection.title",
            ObjectiveKey = "m07.cargo_inspection.objective",
            WonKey = "m07.cargo_inspection.won",
            LostKey = "m07.cargo_inspection.lost",
            RetryKey = "m07.cargo_inspection.regroup",
            BackOffKey = "m07.cargo_inspection.handover",
            CancelKey = "m07.cargo_inspection.cancel"
        };

        /// <summary>
        /// The Red Salt dock at night from art already in the project: the
        /// whitewater night sheet's deck planks, sea mist, lantern post,
        /// barrel and rowboat, the M07 salt crates with people inside, and
        /// the existing cast. No inspector art exists: the lead is the dock
        /// hand with the bar (unarmoured, unlike his two spear guards); the
        /// guards borrow the standing and advancing guard poses
        /// (production/KNOWN_ISSUES.md FUN-001).
        /// </summary>
        public static RpgSkirmishArena CreateArena(RpgPixelArtManifest art, RpgStageAtlas night = null)
        {
            var arena = new RpgSkirmishArena
            {
                Sky = new Color(0.03f, 0.05f, 0.09f, 1f),
                Ground = new Color(0.22f, 0.19f, 0.15f, 1f),
                PropColor = new Color(0.62f, 0.52f, 0.38f, 1f),
                PropCount = 2,
                Ambient = new Color(0.62f, 0.68f, 0.90f, 1f)
            };
            if (night != null)
            {
                arena.BackWall = night.Get("mist_0");
                arena.GroundTile = night.Get("deck_0");
                arena.PropSprites = new[] { night.Get("lantern_post"), night.Get("barrel") };
                arena.Goal = night.Get("rowboat");
            }
            if (art == null)
                return arena;
            arena.AllySprites = new[] { art.S00PlayerReady, art.FerryGuideIdle };
            arena.EnemySprites = new[] { art.BridgeGuardIdle, art.BridgeGuardAdvance, art.HarborRepairer };
            arena.Sheltered = new[] { art.M07CargoCoverCrateClosed, art.M07CargoCoverCrateClosed };
            arena.Cover = night?.Get("crate") ?? art.M07CargoCoverCrateClosed;
            return arena;
        }

        private readonly RpgStageAtlas night;
        private readonly Action<M07PierBattleOutcome> finished;
        private bool disposed;

        public RpgSkirmishRunner Runner { get; }
        public RpgSkirmishView View { get; }
        public bool IsDisposed => disposed;

        /// <param name="finished">How the inspection ended; never called after <see cref="Dispose"/>.</param>
        public M07CargoInspection(Transform uiParent, Action<M07PierBattleOutcome> finished)
        {
            if (uiParent == null) throw new ArgumentNullException(nameof(uiParent));
            this.finished = finished ?? throw new ArgumentNullException(nameof(finished));
            Runner = RpgSkirmishRunner.Begin(CreateRules());
            try
            {
                night = RpgStageAtlas.Load(RpgStageAtlas.TexturePath, RpgStageAtlas.DataPath);
                View = new RpgSkirmishView(uiParent, Runner, Copy, HandleFinished,
                    CreateArena(RpgPixelArtManifest.LoadDefault(), night));
            }
            catch
            {
                Runner.Stop();
                night?.Dispose();
                throw;
            }
        }

        /// <summary>Lays the fight out for a screen shape (see RpgSkirmishView).</summary>
        public void LayoutForViewportAspect(float aspect)
        {
            if (!disposed && View != null)
                View.LayoutForViewportAspect(aspect);
        }

        // As the pier battle: true only for a won fight; after a loss the
        // handover; otherwise ORK could not run the fight here.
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
            night?.Dispose();
        }
    }
}
