using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>How the M02 night warehouse fight ended.</summary>
    public enum M02WarehouseFightOutcome
    {
        /// <summary>ORK ended the fight with the thieves' lead driven off.</summary>
        Won = 1,
        /// <summary>After a loss the player let the thieves go.</summary>
        LetThemGo = 2,
        /// <summary>The fight could not run here (no ORK) and the night went on without it.</summary>
        Cancelled = 3
    }

    /// <summary>
    /// M02 night: when you come back to Qi Que's dock warehouse, three night
    /// thieves are prying at her stacked crates. You and Qi Que drive them off
    /// before the conversation (docs/gameplay/STORY_ENCOUNTERS.md, M02 row).
    /// This is a new beat, not in the scene script; it writes no story fact
    /// and changes nothing the conversation after it reads, win or lose.
    ///
    /// You can stand in front of Qi Que (Cover, the move the bridgehead
    /// taught); Qi Que knows her own aisles and calls where a blow comes
    /// from (CallOut). Tuned with a brute-force search
    /// (tools/gameplay/m02_warehouse_fight_sim.py; unvalidated by players):
    /// everyone striking the first thief they see loses on round 3; clearing
    /// the two thieves first or pressing the lead first both win in 5 with
    /// nobody driven off, but only with Qi Que's call on the lead's heavy swing.
    /// </summary>
    public sealed class M02WarehouseFight : IDisposable
    {
        public const int You = 0, QiQue = 1;
        public const int ThiefLead = 0, ThiefA = 1, ThiefB = 2;

        public static RpgSkirmishRules CreateRules() => new RpgSkirmishRules(
            new[]
            {
                new RpgSkirmishAlly("m02.warehouse_fight.unit.you", 12, 4, RpgSkirmishSpecial.Cover),
                new RpgSkirmishAlly("m02.warehouse_fight.unit.qi_que", 7, 2, RpgSkirmishSpecial.CallOut)
            },
            new[]
            {
                new RpgSkirmishEnemy("m02.warehouse_fight.unit.lead", 9,
                    RpgSkirmishBeat.Rally(), RpgSkirmishBeat.Hit(QiQue, 10)),
                new RpgSkirmishEnemy("m02.warehouse_fight.unit.thief_a", 5,
                    RpgSkirmishBeat.Hit(You, 4), RpgSkirmishBeat.Hit(QiQue, 4)),
                new RpgSkirmishEnemy("m02.warehouse_fight.unit.thief_b", 5,
                    RpgSkirmishBeat.Hit(You, 4), RpgSkirmishBeat.Hit(QiQue, 4))
            },
            leader: ThiefLead);

        public static RpgSkirmishCopy Copy => new RpgSkirmishCopy
        {
            TitleKey = "m02.warehouse_fight.title",
            ObjectiveKey = "m02.warehouse_fight.objective",
            WonKey = "m02.warehouse_fight.won",
            LostKey = "m02.warehouse_fight.lost",
            BackOffKey = "m02.warehouse_fight.let_them_go",
            CancelKey = "m02.warehouse_fight.cancel"
        };

        /// <summary>
        /// The warehouse floor as the fight band shows it: crates at the back.
        /// Placeholder sprites (production/KNOWN_ISSUES.md FUN-001).
        /// </summary>
        public static RpgSkirmishArena CreateArena(RpgPixelArtManifest art)
        {
            var arena = new RpgSkirmishArena
            {
                Sky = new Color(0.05f, 0.05f, 0.07f, 1f),
                Ground = new Color(0.27f, 0.21f, 0.15f, 1f),
                PropColor = new Color(0.62f, 0.48f, 0.32f, 1f),
                PropCount = 2
            };
            if (art == null)
                return arena;
            arena.AllySprites = new[] { art.S00PlayerReady, art.QiQue };
            arena.EnemySprites = new[] { art.BridgeGuardIdle, art.BridgeGuardIdle, art.BridgeGuardIdle };
            arena.Cover = art.M07CargoCoverCrateClosed;
            return arena;
        }

        private readonly Action<M02WarehouseFightOutcome> finished;
        private bool disposed;

        public RpgSkirmishRunner Runner { get; }
        public RpgSkirmishView View { get; }
        public bool IsDisposed => disposed;

        /// <summary>True while the fight can still be fought here (ORK found its assets).</summary>
        public bool IsAvailable => !disposed && Runner != null && Runner.Phase != RpgSkirmishPhase.Unavailable;

        /// <param name="finished">How the fight ended; never called after <see cref="Dispose"/>.</param>
        public M02WarehouseFight(Transform uiParent, Action<M02WarehouseFightOutcome> finished)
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

        private void HandleFinished(bool won)
        {
            if (disposed) return;
            M02WarehouseFightOutcome outcome;
            if (won && Runner != null && Runner.Phase == RpgSkirmishPhase.Won)
                outcome = M02WarehouseFightOutcome.Won;
            else if (Runner != null && Runner.Phase == RpgSkirmishPhase.Lost)
                outcome = M02WarehouseFightOutcome.LetThemGo;
            else
                outcome = M02WarehouseFightOutcome.Cancelled;
            Action<M02WarehouseFightOutcome> report = finished;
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
