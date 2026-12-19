using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// RC-04 "四·杀兽" without A Yuan (docs/gameplay/STORY_ENCOUNTERS.md):
    /// the prepared decoy draws the voice mimic to the far side of Ding
    /// Yue's reef, and you and the two hands from Qi Que's boat who agreed
    /// to fight spring the ambush. Qi Que keeps the helm and the tide window
    /// home. While a claw still grips the rock the beast stays tucked behind
    /// it and blows count half; it lunges half a beat ahead of the voice it
    /// borrowed, the early reply you learned in the fog, so you can call it.
    /// ORK resolves the fight; winning only lets the reef's own decoy-ambush
    /// resolution be recorded (rc04_ding_yue = 杀兽). No experience, no other
    /// fact. A Yuan is not in it and nothing here sings for him.
    /// </summary>
    public sealed class RC04BeastFight : IDisposable
    {
        public const int You = 0, PoleHand = 1, Harpooner = 2;
        public const int Beast = 0, LeftClaw = 1, RightClaw = 2;

        public static RpgSkirmishRules CreateRules() => new RpgSkirmishRules(
            new[]
            {
                new RpgSkirmishAlly("rc04.beast_fight.unit.you", 13, 3, RpgSkirmishSpecial.CallOut),
                new RpgSkirmishAlly("rc04.beast_fight.unit.pole_hand", 15, 3, RpgSkirmishSpecial.Cover),
                new RpgSkirmishAlly("rc04.beast_fight.unit.harpooner", 9, 5, RpgSkirmishSpecial.CountOff)
            },
            new[]
            {
                // The beast opens with the lunge that would end the
                // harpooner, then goes for the pole and for you.
                new RpgSkirmishEnemy("rc04.beast_fight.unit.beast", 20,
                    RpgSkirmishBeat.Hit(Harpooner, 10), RpgSkirmishBeat.Hit(PoleHand, 5),
                    RpgSkirmishBeat.Hit(You, 6)),
                new RpgSkirmishEnemy("rc04.beast_fight.unit.left_claw", 9,
                    RpgSkirmishBeat.Hit(PoleHand, 4), RpgSkirmishBeat.Hit(You, 3)),
                new RpgSkirmishEnemy("rc04.beast_fight.unit.right_claw", 9,
                    RpgSkirmishBeat.Hit(Harpooner, 4), RpgSkirmishBeat.Hit(PoleHand, 3))
            },
            leader: Beast);

        public static RpgSkirmishCopy Copy => new RpgSkirmishCopy
        {
            TitleKey = "rc04.beast_fight.title",
            ObjectiveKey = "rc04.beast_fight.objective",
            WonKey = "rc04.beast_fight.won",
            LostKey = "rc04.beast_fight.lost",
            BackOffKey = "rc04.beast_fight.back_off"
        };

        private readonly Action<bool> finished;
        private bool disposed;

        public RpgSkirmishRunner Runner { get; }
        public RpgSkirmishView View { get; }
        /// <summary>The fight was fought and won (ORK ended it with the beast dead).</summary>
        public bool Won { get; private set; }
        public bool IsDisposed => disposed;

        /// <param name="finished">True after a won fight; false when the player fell back.</param>
        public RC04BeastFight(Transform uiParent, Action<bool> finished)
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
