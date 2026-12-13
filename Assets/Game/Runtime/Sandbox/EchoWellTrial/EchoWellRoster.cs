namespace Rpg.Runtime
{
    internal static class EchoWellRoster
    {
        internal const int Rescuers = 3;

        internal static OrkPartyRoster Create(RpgPartyMovementConfig movement) =>
            new OrkPartyRoster(new[]
            {
                new OrkBattleSeat("EchoWell Rescuer 1"),
                new OrkBattleSeat("EchoWell Rescuer 2", movement.SecondFollowerOffset),
                new OrkBattleSeat("EchoWell Rescuer 3", movement.ThirdFollowerOffset)
            }, new[] { new OrkBattleSeat("EchoWell Beast") });
    }
}
