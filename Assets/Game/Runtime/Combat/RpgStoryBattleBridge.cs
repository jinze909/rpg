namespace Rpg.Runtime
{
    /// <summary>
    /// A party bridge spawned at runtime for one story skirmish. It borrows
    /// the scene bridge's saved ORK assets and draws nothing in the world:
    /// the skirmish panel presents the fight.
    /// </summary>
    public sealed class RpgStoryBattleBridge : OrkPartyBridge
    {
        protected override bool CustomFormationActive => true;
    }
}
