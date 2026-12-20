using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>The two shapes of the ST-04 adult-beast fight.</summary>
    public enum ST04BeastFightKind
    {
        /// <summary>Bring both adults down (ST04BeastHandling.Slain).</summary>
        Hunt = 1,
        /// <summary>Drive both adults off their mark so they follow the
        /// half-muffled bell away (LedBackToOldHabitat or
        /// ContainedAwayFromClosedRoad).</summary>
        DriveOff = 2
    }

    /// <summary>
    /// ST-04's story battle after the drain is opened
    /// (docs/gameplay/STORY_ENCOUNTERS.md): the two adult echo beasts are
    /// still in the valley, and the player has chosen how to deal with them.
    /// You, Sang Jing and Meng Hui fight it out in ORK. Winning only proves
    /// the handling the player chose; the session writes that handling
    /// exactly as it always did. No experience, no other fact.
    /// </summary>
    public sealed class ST04BeastFight : IDisposable
    {
        public const int You = 0, SangJing = 1, MengHui = 2;
        public const int LargerBeast = 0, SmallerBeast = 1;

        public static ST04BeastFightKind KindFor(ST04BeastHandling handling) =>
            handling == ST04BeastHandling.Slain ? ST04BeastFightKind.Hunt : ST04BeastFightKind.DriveOff;

        // You read the echoes (you verified the sound rules) and call where
        // a lunge comes from; Sang Jing stands in front of whoever it is
        // aimed at; Meng Hui only throws stones, and the beasts go for her.
        private static RpgSkirmishAlly[] Party() => new[]
        {
            new RpgSkirmishAlly("st04.beast_fight.unit.you", 14, 4, RpgSkirmishSpecial.CallOut),
            new RpgSkirmishAlly("st04.beast_fight.unit.sang_jing", 13, 5, RpgSkirmishSpecial.Cover),
            new RpgSkirmishAlly("st04.beast_fight.unit.meng_hui", 8, 2, RpgSkirmishSpecial.None)
        };

        public static RpgSkirmishRules CreateRules(ST04BeastFightKind kind)
        {
            if (kind == ST04BeastFightKind.Hunt)
                return new RpgSkirmishRules(Party(), new[]
                {
                    new RpgSkirmishEnemy("st04.beast_fight.unit.larger", 22,
                        RpgSkirmishBeat.Hit(MengHui, 9), RpgSkirmishBeat.Hit(SangJing, 6),
                        RpgSkirmishBeat.Hit(You, 5)),
                    new RpgSkirmishEnemy("st04.beast_fight.unit.smaller", 16,
                        RpgSkirmishBeat.Hit(SangJing, 6), RpgSkirmishBeat.Hit(MengHui, 6))
                }, leader: -1);
            if (kind == ST04BeastFightKind.DriveOff)
                return new RpgSkirmishRules(Party(), new[]
                {
                    new RpgSkirmishEnemy("st04.beast_fight.unit.larger", 16,
                        RpgSkirmishBeat.Hit(MengHui, 10), RpgSkirmishBeat.Hit(You, 6)),
                    new RpgSkirmishEnemy("st04.beast_fight.unit.smaller", 12,
                        RpgSkirmishBeat.Hit(MengHui, 7), RpgSkirmishBeat.Hit(SangJing, 5))
                }, leader: -1);
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        public static RpgSkirmishCopy CopyFor(ST04BeastFightKind kind)
        {
            string id = kind == ST04BeastFightKind.Hunt ? "hunt" : "drive_off";
            return new RpgSkirmishCopy
            {
                TitleKey = "st04.beast_fight." + id + ".title",
                ObjectiveKey = "st04.beast_fight." + id + ".objective",
                WonKey = "st04.beast_fight." + id + ".won",
                LostKey = "st04.beast_fight." + id + ".lost",
                BackOffKey = "st04.beast_fight.back_off"
            };
        }

        private readonly Action<bool> finished;
        private bool disposed;

        public ST04BeastHandling Handling { get; }
        public ST04BeastFightKind Kind { get; }
        public RpgSkirmishRunner Runner { get; }
        public RpgSkirmishView View { get; }
        /// <summary>The fight was fought and won (ORK ended it with both adults down).</summary>
        public bool Won { get; private set; }
        public bool IsDisposed => disposed;

        /// <param name="finished">True after a won fight; false when the party fell back.</param>
        public ST04BeastFight(Transform uiParent, ST04BeastHandling handling, Action<bool> finished)
        {
            if (uiParent == null) throw new ArgumentNullException(nameof(uiParent));
            if (!Enum.IsDefined(typeof(ST04BeastHandling), handling))
                throw new ArgumentOutOfRangeException(nameof(handling));
            this.finished = finished ?? throw new ArgumentNullException(nameof(finished));
            Handling = handling;
            Kind = KindFor(handling);
            Runner = RpgSkirmishRunner.Begin(CreateRules(Kind));
            try
            {
                View = new RpgSkirmishView(uiParent, Runner, CopyFor(Kind), HandleFinished);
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
