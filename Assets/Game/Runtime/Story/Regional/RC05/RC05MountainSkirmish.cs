using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// RC-05's avoidable mountain-trail skirmish (docs/gameplay/STORY_ENCOUNTERS.md):
    /// the tax officer's bailiffs take the squad's stacked salt sacks for
    /// contraband, and you, Hao Lie and Zheng Yuan hold them off, blades
    /// sheathed. Driving back the lead bailiff makes the tax officer call a
    /// halt. ORK resolves the fight; winning only proves that the skirmish
    /// happened (rc05 "是否交战"). No experience, no other fact.
    /// </summary>
    public sealed class RC05MountainSkirmish : IDisposable
    {
        public const int You = 0, HaoLie = 1, ZhengYuan = 2;
        public const int LeadBailiff = 0, BailiffA = 1, BailiffB = 2;

        /// <summary>
        /// Numbers simulated for STORY_ENCOUNTERS.md (unvalidated by players).
        /// The lead's first swing takes Hao Lie out unless someone answers it;
        /// the next is for Zheng Yuan, so he never swings at empty air for good.
        /// </summary>
        public static RpgSkirmishRules CreateRules() => new RpgSkirmishRules(
            new[]
            {
                new RpgSkirmishAlly("rc05.skirmish.unit.you", 14, 4, RpgSkirmishSpecial.Cover),
                new RpgSkirmishAlly("rc05.skirmish.unit.hao_lie", 12, 3, RpgSkirmishSpecial.CountOff),
                new RpgSkirmishAlly("rc05.skirmish.unit.zheng_yuan", 9, 3, RpgSkirmishSpecial.CallOut)
            },
            new[]
            {
                new RpgSkirmishEnemy("rc05.skirmish.unit.lead_bailiff", 16,
                    RpgSkirmishBeat.Rally(), RpgSkirmishBeat.Hit(HaoLie, 12),
                    RpgSkirmishBeat.Rally(), RpgSkirmishBeat.Hit(ZhengYuan, 9)),
                new RpgSkirmishEnemy("rc05.skirmish.unit.bailiff_a", 7,
                    RpgSkirmishBeat.Hit(You, 3), RpgSkirmishBeat.Hit(ZhengYuan, 3)),
                new RpgSkirmishEnemy("rc05.skirmish.unit.bailiff_b", 7,
                    RpgSkirmishBeat.Hit(ZhengYuan, 3), RpgSkirmishBeat.Hit(HaoLie, 3))
            },
            leader: LeadBailiff);

        public static RpgSkirmishCopy Copy => new RpgSkirmishCopy
        {
            TitleKey = "rc05.skirmish.title",
            ObjectiveKey = "rc05.skirmish.objective",
            WonKey = "rc05.skirmish.won",
            LostKey = "rc05.skirmish.lost",
            BackOffKey = "rc05.skirmish.back_off"
        };

        private readonly Action<bool> finished;
        private bool disposed;

        public RpgSkirmishRunner Runner { get; }
        public RpgSkirmishView View { get; }
        /// <summary>The fight was fought and won (ORK ended it with every bailiff back).</summary>
        public bool Won { get; private set; }
        public bool IsDisposed => disposed;

        /// <param name="finished">True after a won fight; false when the player backed off.</param>
        public RC05MountainSkirmish(Transform uiParent, Action<bool> finished)
        {
            if (uiParent == null) throw new ArgumentNullException(nameof(uiParent));
            this.finished = finished ?? throw new ArgumentNullException(nameof(finished));
            RpgSkirmishRules rules = CreateRules();
            Runner = RpgSkirmishRunner.Begin(rules);
            try
            {
                View = new RpgSkirmishView(uiParent, Runner, Copy, HandleFinished);
            }
            catch
            {
                Runner.Stop();
                throw;
            }
        }

        private void HandleFinished(bool won)
        {
            if (disposed) return;
            Won = won && Runner != null && Runner.Phase == RpgSkirmishPhase.Won;
            Action<bool> report = finished;
            Dispose();
            report(Won);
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
