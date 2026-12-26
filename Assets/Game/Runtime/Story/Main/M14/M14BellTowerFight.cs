using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>How the fight on the bell-tower stairs ended.</summary>
    public enum M14BellTowerFightOutcome
    {
        /// <summary>ORK ended the fight with the garrison down: the stairs are open.</summary>
        Won = 1,
        /// <summary>After a loss the player called the outer-channel crew up to help.</summary>
        Relieved = 2,
        /// <summary>The fight could not run (no ORK here); the night goes on as written.</summary>
        Cancelled = 3
    }

    /// <summary>
    /// M14 route B, 「夜里夺钟楼」 (docs/gameplay/STORY_ENCOUNTERS.md, M14):
    /// you and two boatyard hands against the three soldiers who hold the
    /// stairs below the bell. ORK resolves every hit and the fight writes
    /// nothing: whichever way it ends, the bell, the choice whether to pursue
    /// and A Yuan's last choice follow unchanged. Whoever M13 seated is at the
    /// foot of the gate with the winch, so no named companion fights here.
    /// </summary>
    public sealed class M14BellTowerFight : IDisposable
    {
        public const int You = 0, Boatman = 1, Lookout = 2;
        public const int GarrisonLead = 0, SoldierA = 1, SoldierB = 2;

        /// <summary>
        /// Tuned with a search over every legal command (STORY_ENCOUNTERS.md,
        /// M14 section; unvalidated by players). The lead swings at whoever
        /// would ring the bell, so this time you are the one who needs cover.
        /// </summary>
        public static RpgSkirmishRules CreateRules() => new RpgSkirmishRules(
            new[]
            {
                new RpgSkirmishAlly("m14.tower_fight.unit.you", 14, 4, RpgSkirmishSpecial.CountOff),
                new RpgSkirmishAlly("m14.tower_fight.unit.boatman", 12, 3, RpgSkirmishSpecial.Cover),
                new RpgSkirmishAlly("m14.tower_fight.unit.lookout", 9, 3, RpgSkirmishSpecial.CallOut)
            },
            new[]
            {
                new RpgSkirmishEnemy("m14.tower_fight.unit.lead", 14,
                    RpgSkirmishBeat.Rally(), RpgSkirmishBeat.Hit(You, 11),
                    RpgSkirmishBeat.Rally(), RpgSkirmishBeat.Hit(Lookout, 10)),
                new RpgSkirmishEnemy("m14.tower_fight.unit.soldier_a", 8,
                    RpgSkirmishBeat.Hit(Boatman, 3), RpgSkirmishBeat.Hit(Lookout, 3)),
                new RpgSkirmishEnemy("m14.tower_fight.unit.soldier_b", 9,
                    RpgSkirmishBeat.Hit(You, 3), RpgSkirmishBeat.Hit(Boatman, 3))
            },
            leader: GarrisonLead);

        public static RpgSkirmishCopy Copy => new RpgSkirmishCopy
        {
            TitleKey = "m14.tower_fight.title",
            ObjectiveKey = "m14.tower_fight.objective",
            WonKey = "m14.tower_fight.won",
            LostKey = "m14.tower_fight.lost",
            RetryKey = "m14.tower_fight.retry",
            BackOffKey = "m14.tower_fight.relief",
            CancelKey = "m14.tower_fight.cancel"
        };

        /// <summary>
        /// The stair landing: the signal-rope gear at the left, the bell at
        /// the right. Placeholder sprites (KNOWN_ISSUES M14-TOWERFIGHT-001).
        /// </summary>
        public static RpgSkirmishArena CreateArena(RpgPixelArtManifest art)
        {
            var arena = new RpgSkirmishArena
            {
                Sky = new Color(0.05f, 0.06f, 0.10f, 1f),
                Ground = new Color(0.29f, 0.24f, 0.20f, 1f),
                PropCount = 0
            };
            if (art == null)
                return arena;
            arena.AllySprites = new[] { art.S00PlayerReady, art.HarborRepairer, art.OuterHarborFisher };
            arena.EnemySprites = new[] { art.BridgeGuardIdle, art.BridgeGuardIdle, art.BridgeGuardIdle };
            arena.Sheltered = new[] { art.SpareRescueRope };
            arena.Cover = art.EchoWellGateLever;
            arena.Goal = art.EchoWellCopperBell;
            return arena;
        }

        private readonly Action<M14BellTowerFightOutcome> finished;
        private bool disposed;

        public RpgSkirmishRunner Runner { get; }
        public RpgSkirmishView View { get; }
        public bool IsDisposed => disposed;

        /// <param name="finished">How the fight ended; never called after <see cref="Dispose"/>.</param>
        public M14BellTowerFight(Transform uiParent, Action<M14BellTowerFightOutcome> finished)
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
            M14BellTowerFightOutcome outcome;
            if (won && Runner != null && Runner.Phase == RpgSkirmishPhase.Won)
                outcome = M14BellTowerFightOutcome.Won;
            else if (Runner != null && Runner.Phase == RpgSkirmishPhase.Lost)
                outcome = M14BellTowerFightOutcome.Relieved;
            else
                outcome = M14BellTowerFightOutcome.Cancelled;
            Action<M14BellTowerFightOutcome> report = finished;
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
