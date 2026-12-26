using System;

namespace Rpg.Runtime
{
    /// <summary>
    /// SCENE_SCRIPT_ST04 四 / SCENE_SCRIPT_M15 五: before the anniversary the
    /// player may send the stele's stone order to Zhongling. Only a closed
    /// ST-04 whose own ending left a road open makes the question possible;
    /// with the haul road shut for good nobody can cart stone down.
    /// ST04EchoValleyFacts keeps the order and the delivery; nothing is
    /// stored here, and choosing the harbor's stone saves nothing.
    /// </summary>
    public static class M15QuarryStone
    {
        public const string HeadingKey = "m15.quarry.heading";
        public const string QuestionKey = "m15.quarry.question";
        public const string OrderKey = "m15.quarry.order";
        public const string HarborStoneKey = "m15.quarry.harbor_stone";
        public const string AcceptedLongRoadKey = "m15.quarry.accepted_long_road";
        public const string AcceptedShortRoadKey = "m15.quarry.accepted_short_road";
        public const string GoOnKey = "m15.quarry.go_on";

        /// <summary>A road is open and the stone has not been delivered yet.</summary>
        public static bool IsDue(Func<string, int> read) =>
            TryReadOpenRoad(read, out ST04EchoValleyOutcome valley) &&
            valley.Shipment != ST04StoneShipment.DeliveredToLinchao;

        /// <summary>An order was taken earlier but the story stopped before the carts came.</summary>
        public static bool OrderAlreadyAccepted(Func<string, int> read) =>
            TryReadOpenRoad(read, out ST04EchoValleyOutcome valley) &&
            valley.Shipment == ST04StoneShipment.OrderAccepted;

        public static string AcceptedKey(Func<string, int> read) =>
            TryReadOpenRoad(read, out ST04EchoValleyOutcome valley) && valley.Story.UsesFundedLongRoad
                ? AcceptedLongRoadKey
                : AcceptedShortRoadKey;

        public static bool TryOrder(Func<string, int> read, Action<string, int> write) =>
            IsDue(read) && ST04EchoValleyFacts.TryMarkStoneOrderAccepted(read, write);

        /// <summary>The carts reach Linchao: call as the player goes on to the anniversary.</summary>
        public static bool TryDeliver(Func<string, int> read, Action<string, int> write) =>
            OrderAlreadyAccepted(read) && ST04EchoValleyFacts.TryMarkStoneDelivered(read, write);

        private static bool TryReadOpenRoad(Func<string, int> read, out ST04EchoValleyOutcome valley)
        {
            valley = default;
            if (read == null || !ST04EchoValleyFacts.TryRead(read, out ST04EchoValleyOutcome? saved) ||
                !saved.HasValue || saved.Value.Story.OriginalTransportRoadPermanentlyClosed)
                return false;
            valley = saved.Value;
            return true;
        }
    }
}
