using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// RC-04's fight with the voice mimic at the edge of the reef, the one
    /// way either kill branch of the scene script can happen ("须有安全返航与
    /// 实际战斗能力"; "只有确实杀死借声兽才记杀兽"). You and the two hands
    /// who agreed to fight take on the beast in the fog.
    ///
    /// With A Yuan singing in the bow the beast cannot copy the song and
    /// fights alone. Without him the beast chases the decoy, but two echoes
    /// it throws back screen it, so blows on it count half until they are
    /// gone. ORK resolves the fight; winning only proves the beast is dead.
    /// Nothing is written here: the reef panel saves the case.
    /// </summary>
    public sealed class RC04ReefSkirmish : IDisposable
    {
        public const int You = 0, OldHand = 1, YoungHand = 2;
        public const int Beast = 0, LeftEcho = 1, RightEcho = 2;

        public static RpgSkirmishRules CreateRules(bool ayuanSinging)
        {
            var allies = new[]
            {
                // You learned to listen in the fog: call where it will strike.
                new RpgSkirmishAlly("rc04.beast.unit.you", 14, 4, RpgSkirmishSpecial.CallOut),
                new RpgSkirmishAlly("rc04.beast.unit.old_hand", 12, 4, RpgSkirmishSpecial.Cover),
                new RpgSkirmishAlly("rc04.beast.unit.young_hand", 10, 3, RpgSkirmishSpecial.CountOff)
            };
            if (ayuanSinging)
                return new RpgSkirmishRules(allies, new[]
                {
                    new RpgSkirmishEnemy("rc04.beast.unit.beast", 26,
                        RpgSkirmishBeat.Hit(YoungHand, 4), RpgSkirmishBeat.Rally(), RpgSkirmishBeat.Hit(You, 10))
                }, leader: Beast);
            return new RpgSkirmishRules(allies, new[]
            {
                new RpgSkirmishEnemy("rc04.beast.unit.beast", 24,
                    RpgSkirmishBeat.Rally(), RpgSkirmishBeat.Hit(OldHand, 10)),
                new RpgSkirmishEnemy("rc04.beast.unit.left_echo", 7,
                    RpgSkirmishBeat.Hit(You, 4), RpgSkirmishBeat.Hit(YoungHand, 4)),
                new RpgSkirmishEnemy("rc04.beast.unit.right_echo", 7,
                    RpgSkirmishBeat.Hit(YoungHand, 4), RpgSkirmishBeat.Hit(You, 4))
            }, leader: Beast);
        }

        public static RpgSkirmishCopy CopyFor(bool ayuanSinging) => new RpgSkirmishCopy
        {
            TitleKey = "rc04.beast.fight.title",
            ObjectiveKey = ayuanSinging ? "rc04.beast.fight.objective.song" : "rc04.beast.fight.objective.decoy",
            WonKey = ayuanSinging ? "rc04.beast.fight.won.song" : "rc04.beast.fight.won.decoy",
            LostKey = "rc04.beast.fight.lost",
            BackOffKey = "rc04.beast.fight.back_off"
        };

        private readonly Action<bool> finished;
        private bool disposed;

        public bool AyuanSinging { get; }
        public RpgSkirmishRunner Runner { get; }
        public RpgSkirmishView View { get; }
        /// <summary>The fight was fought and won (ORK ended it with the beast down).</summary>
        public bool Won { get; private set; }
        public bool IsDisposed => disposed;

        /// <param name="finished">True after a won fight; false when the player backed off.</param>
        public RC04ReefSkirmish(Transform uiParent, bool ayuanSinging, Action<bool> finished)
        {
            if (uiParent == null) throw new ArgumentNullException(nameof(uiParent));
            this.finished = finished ?? throw new ArgumentNullException(nameof(finished));
            AyuanSinging = ayuanSinging;
            Runner = RpgSkirmishRunner.Begin(CreateRules(ayuanSinging));
            try
            {
                View = new RpgSkirmishView(uiParent, Runner, CopyFor(ayuanSinging), HandleFinished);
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
