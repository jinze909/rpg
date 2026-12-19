using System;
using UnityEngine;

namespace Rpg.Runtime
{
    // The passenger is the only new voyage fact. Walking to either pier still
    // uses its ordinary two-step landmark quest, even before taking the ferry.
    internal sealed class M05LastFerry : IDisposable
    {
        internal const string PassengerKey = "rpg.story.m05.last-ferry-passenger";
        private enum Passenger { None, Repairer, Mother }

        private readonly RpgMapExplorationHost host;
        private readonly Func<string, int> read;
        private readonly Action<string, int> write;
        private readonly bool english;
        private readonly RpgMapLandmarkMarker yard;
        private readonly RpgMapLandmarkMarker wall;
        private readonly RpgMapDecorRenderer decor;
        private readonly RpgMapActorVisualBinder repairer;
        private readonly RpgMapActorVisualBinder mother;
        private readonly RpgMapActorVisualBinder son;
        private readonly RpgMapDecor westCoil, eastCoil, ferry, shiftBoat, fishingBoat;

        internal M05LastFerry(RpgMapExplorationHost host, Func<string, int> read,
            Action<string, int> write, bool english)
        {
            this.host = host;
            this.read = read;
            this.write = write;
            this.english = english;
            if (!RpgWorldLandmarkCatalog.TryGetMarker(host.Layout.MapId, "rsh.repair-stall", out yard) ||
                !RpgWorldLandmarkCatalog.TryGetMarker(host.Layout.MapId, "rsh.se-breakwater", out wall))
                throw new InvalidOperationException("The M05 ferry needs both harbor landings.");

            Transform map = host.ChunkRenderer.RootObject.transform;
            Vector2Int quay = host.Layout.PlayerSpawn;
            westCoil = Prop("rope_coil", RpgMapLayout.WestPost, 1, 0);
            eastCoil = Prop("rope_coil", RpgMapLayout.EastPost, -1, 0);
            ferry = Prop("boat", quay, 0, -3);
            shiftBoat = Prop("boat", yard.Tile, -4, -2);
            fishingBoat = Prop("boat", wall.Tile, 4, -2);
            try
            {
                decor = RpgMapDecorRenderer.Build(map, new[] {
                    westCoil, eastCoil, ferry, shiftBoat, fishingBoat,
                    Prop("crate", yard.Tile, -5, 2), Prop("rope_coil", yard.Tile, 0, 2),
                    Prop("barrel", yard.Tile, 5, 2), Prop("warehouse", yard.Tile, -4, 5),
                    Prop("crate_stack", yard.Tile, 2, 5), Prop("sacks", yard.Tile, -1, 4),
                    Prop("fish_rack", wall.Tile, -5, 2), Prop("net_pile", wall.Tile, 0, 2),
                    Prop("bollard", wall.Tile, 5, 2), Prop("net_rack", wall.Tile, 3, 5),
                    Prop("house_c", wall.Tile, -5, 5), Prop("pot_0", wall.Tile, -3, 4)
                }, RpgStageAtlas.LinchaoTexturePath, RpgStageAtlas.LinchaoDataPath);
                // The shared small-map Y sort bottoms out above row 200.
                // At these piers (rows 500–670), a tie can draw the net over
                // the inspecting actor's face. Keep quay dressing below actors.
                foreach (var prop in decor.Renderers)
                    prop.sortingOrder = RpgMapDecorRenderer.BaseSortingOrder - 1;
                var art = RpgPixelArtManifest.LoadDefault();
                bool hasArt = art != null;
                repairer = new RpgMapActorVisualBinder(map, "Ferry repairer",
                    hasArt ? art.HarborRepairer : null);
                mother = new RpgMapActorVisualBinder(map, "Ferry mother",
                    hasArt ? art.MiningFamilySaltVendor : null);
                son = new RpgMapActorVisualBinder(map, "Returning fisherman",
                    hasArt ? art.OuterHarborFisher : null);
                SyncVisuals();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private static RpgMapDecor Prop(string sprite, Vector2Int origin, int x, int y) =>
            new RpgMapDecor(sprite, origin.x + x, origin.y + y, 0, 0);

        private void Show(RpgMapDecor prop, bool show)
        {
            if (decor.TryGetRenderer(prop, out var renderer))
                renderer.enabled = show;
        }

        private static void Stand(RpgMapActorVisualBinder actor, Vector2Int tile, bool faceLeft)
        {
            actor.Sync((Vector2)tile + Vector2.one * 0.5f, faceLeft ? Vector2Int.left : Vector2Int.right,
                RpgActorVisualState.Idle, 0f);
        }

        internal void SyncVisuals()
        {
            int lines = host.Tracker.GetQuestProgress(M05HarborSurvey.Mooring);
            Passenger passenger = (Passenger)read(PassengerKey);
            bool repaired = passenger == Passenger.Repairer && host.Tracker.GetQuestProgress(yard.LinkedQuestId) == 2;
            bool found = passenger == Passenger.Mother && host.Tracker.GetQuestProgress(wall.LinkedQuestId) == 2;
            Show(westCoil, lines == 0);
            Show(eastCoil, lines < 2);
            Show(ferry, passenger == Passenger.None);
            Show(shiftBoat, !repaired);
            Show(fishingBoat, found);
            repairer.ActorObject.SetActive(lines == 2);
            mother.ActorObject.SetActive(lines == 2);
            son.ActorObject.SetActive(found);
            // Keep both faces below the compass text in the first view from the quay.
            Stand(repairer, passenger == Passenger.Repairer ? yard.Tile + new Vector2Int(-2, 1)
                : RpgMapLayout.WestLamp + new Vector2Int(1, -1), false);
            Stand(mother, passenger == Passenger.Mother ? wall.Tile + new Vector2Int(2, 1)
                : RpgMapLayout.EastLamp + new Vector2Int(-1, -1), !found);
            Stand(son, wall.Tile + new Vector2Int(3, 1), true);
        }

        private bool Near(Vector2Int tile) =>
            (host.PlayerPosition - ((Vector2)tile + Vector2.one * 0.5f)).sqrMagnitude <= 1.35f * 1.35f;

        internal bool TryOffer(RpgMapLandmarkMarker marker, bool pressed, string key,
            out string hint, out bool changed)
        {
            changed = false;
            hint = null;
            if (marker.LinkedQuestId == M05HarborSurvey.Mooring)
            {
                hint = OfferRide(pressed, key, out changed);
                return true;
            }
            if (marker.Id != yard.Id && marker.Id != wall.Id)
                return false;

            int step = host.Tracker.GetQuestProgress(marker.LinkedQuestId);
            bool repair = marker.Id == yard.Id;
            bool assisted = read(PassengerKey) == (int)(repair ? Passenger.Repairer : Passenger.Mother);
            if (step >= 2)
            {
                hint = Outcome(repair, assisted);
                return true;
            }

            bool inspect = Near(marker.Tile + new Vector2Int(0, 2));
            bool west = Near(marker.Tile + new Vector2Int(-5, 2));
            bool east = Near(marker.Tile + new Vector2Int(5, 2));
            if (step == 0)
            {
                hint = repair
                    ? (inspect ? key + L("m05.last_ferry.repair.inspect")
                        : L("m05.last_ferry.repair.notice"))
                    : (inspect ? key + L("m05.last_ferry.mother.inspect")
                        : L("m05.last_ferry.mother.notice"));
                changed = pressed && inspect && host.TryInteractNearbyLandmarkQuest(1, out _);
                return true;
            }

            // The wrong tool or a borrowed voice gives a clue, never a second
            // step. No retry cost, no timer and no write to the story beats.
            if (!west && !east)
                hint = repair
                    ? L("m05.last_ferry.repair.clue")
                    : L("m05.last_ferry.mother.clue");
            else if (repair)
                hint = west ? key + L("m05.last_ferry.repair.take_dry")
                    : pressed ? L("m05.last_ferry.repair.oily_pressed")
                    : key + L("m05.last_ferry.repair.take_oily");
            else
                hint = east ? key + L("m05.last_ferry.mother.cast_signal")
                    : pressed ? L("m05.last_ferry.mother.echo_pressed")
                    : key + L("m05.last_ferry.mother.cast_voice");
            changed = pressed && (repair ? west : east) && host.TryInteractNearbyLandmarkQuest(1, out _);
            return true;
        }

        private string OfferRide(bool pressed, string key, out bool changed)
        {
            changed = false;
            var passenger = (Passenger)read(PassengerKey);
            if (passenger != Passenger.None && passenger != Passenger.Repairer && passenger != Passenger.Mother)
                return L("m05.last_ferry.log_unreadable");
            if (passenger != Passenger.None)
                return passenger == Passenger.Repairer
                    ? L("m05.last_ferry.sailed.repairer")
                    : L("m05.last_ferry.sailed.mother");

            bool west = Near(RpgMapLayout.WestLamp);
            if (!west && !Near(RpgMapLayout.EastLamp))
                return L("m05.last_ferry.offer.choose");

            // The crossing itself discovers the destination through the same
            // position update as walking. Never grant a beacon for a preview.
            if (pressed && host.TryPlaceAtWalkableTile(west ? yard.Tile : wall.Tile))
            {
                write(PassengerKey, (int)(west ? Passenger.Repairer : Passenger.Mother));
                changed = true;
            }
            return west
                ? L("m05.last_ferry.offer.repairer_line")
                    + key + L("m05.last_ferry.offer.repairer_action")
                : L("m05.last_ferry.offer.mother_line")
                    + key + L("m05.last_ferry.offer.mother_action");
        }

        private string Outcome(bool repair, bool assisted)
        {
            if (repair)
                return assisted
                    ? L("m05.last_ferry.outcome.repair_done")
                    : L("m05.last_ferry.outcome.repair_found");
            return assisted
                ? L("m05.last_ferry.outcome.mother_done")
                : L("m05.last_ferry.outcome.mother_caught");
        }

        // M9: copy lives in tools/localization/strings/m05_last_ferry.json and the saved
        // "Rpg UI" tables, read in the language this ferry was opened with.
        private string L(string key) =>
            RpgUiLocalization.Get(key, english ? RpgUiLocalization.English : RpgUiLocalization.Chinese);

        public void Dispose()
        {
            son?.Dispose();
            mother?.Dispose();
            repairer?.Dispose();
            decor?.Dispose();
        }
    }
}
