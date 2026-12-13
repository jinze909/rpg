using System;
using System.Collections.Generic;
using GamingIsLove.ORKFramework;
using UnityEngine;

namespace Rpg.Runtime
{
    // A scene may supply its own roster. Other callers configure the disabled
    // bridge explicitly before Start. Combatants and actions always live in ORK.
    public interface IOrkPartyRosterProvider
    {
        OrkPartyRoster CreateRoster(RpgPartyMovementConfig movement);
    }

    public readonly struct OrkBattleSeat
    {
        public readonly string Name;
        public readonly Vector2 Offset;
        public readonly CombatantAsset Prototype;
        public readonly bool Reserve;

        // The first seat on each side uses its saved scene anchor. Later
        // seats use offsets relative to that anchor in the local 2D plane.
        public OrkBattleSeat(string name, Vector2 offset = default,
            CombatantAsset prototype = null, bool reserve = false)
        {
            Name = name;
            Offset = offset;
            Prototype = prototype; // null uses the scene's saved ORK asset
            Reserve = reserve;
        }
    }

    public sealed class OrkPartyRoster
    {
        // The current 2D formation renders one leader and up to two followers.
        public const int MaxPartySize = 3;
        public const int MaxEnemySize = 3;
        public IReadOnlyList<OrkBattleSeat> Allies { get; }
        public IReadOnlyList<OrkBattleSeat> Enemies { get; }
        public bool DeferExtraEnemies { get; }

        public OrkPartyRoster(OrkBattleSeat[] allies, OrkBattleSeat[] enemies,
            bool deferExtraEnemies = false)
        {
            Allies = Copy(allies, MaxPartySize, nameof(allies));
            Enemies = Copy(enemies, MaxEnemySize, nameof(enemies));
            if (Allies[0].Reserve)
                throw new ArgumentException("The party leader must participate.", nameof(allies));
            foreach (var enemy in Enemies)
                if (enemy.Reserve)
                    throw new ArgumentException("Only companions may be held in reserve.", nameof(enemies));
            DeferExtraEnemies = deferExtraEnemies;
        }

        private static IReadOnlyList<OrkBattleSeat> Copy(OrkBattleSeat[] seats, int capacity, string side)
        {
            if (seats == null || seats.Length < 1 || seats.Length > capacity)
                throw new ArgumentOutOfRangeException(side);
            foreach (var seat in seats)
                if (string.IsNullOrWhiteSpace(seat.Name) || float.IsNaN(seat.Offset.sqrMagnitude) ||
                    float.IsInfinity(seat.Offset.sqrMagnitude))
                    throw new ArgumentException("Every unit requires a name and finite formation offset.", side);
            return Array.AsReadOnly((OrkBattleSeat[])seats.Clone());
        }
    }
}
