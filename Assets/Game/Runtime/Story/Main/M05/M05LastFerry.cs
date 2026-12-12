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
                repairer = new RpgMapActorVisualBinder(map, "Ferry repairer", art?.HarborRepairer);
                mother = new RpgMapActorVisualBinder(map, "Ferry mother", art?.MiningFamilySaltVendor);
                son = new RpgMapActorVisualBinder(map, "Returning fisherman", art?.OuterHarborFisher);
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
                    ? (inspect ? key + L("翻看绳圈里的借条", "Read the slip in the rope coil")
                        : L("夜班船漏水了。绳圈里露出半张借条。", "The night ferry leaks. A slip of paper sticks out of the coil."))
                    : (inspect ? key + L("解下渔网里的木牌", "Untie the tag caught in the net")
                        : L("雾里有人喊娘。岸上的湿网里挂着一块木牌。", "Someone calls for Mum in the fog. A tag hangs in the wet net."));
                changed = pressed && inspect && host.TryInteractNearbyLandmarkQuest(1, out _);
                return true;
            }

            // The wrong tool or a borrowed voice gives a clue, never a second
            // step. No retry cost, no timer and no write to the story beats.
            if (!west && !east)
                hint = repair
                    ? L("借条上写着，借走「税务官」拧螺母。\n底下补了一句，「监察员」还漏油，千万别拿错。",
                        "Borrow the Taxman for the nut.\nMind you, the Inspector still leaks oil.")
                    : L("木牌上刻着，娘，雾里我绝不喊你。\n听桨敲船帮，两短一长。",
                        "Mum, I never call out in fog.\nListen for my oar. Two short taps and a long one.");
            else if (repair)
                hint = west ? key + L("拿木箱里的干扳手", "Take the dry wrench from the crate")
                    : pressed ? L("油顺着袖口流到了胳肢窝。好个「监察员」。", "Oil all the way up your sleeve. Hello, Inspector.")
                    : key + L("拿桶边油亮的扳手", "Take the oily wrench by the barrel");
            else
                hint = east ? key + L("向两短一长的桨声抛缆", "Cast a line toward two short taps and a long one")
                    : pressed ? L("雾把你的「接住」原样喊了回来。缆绳空空的。", "The fog shouts your own “Catch!” back at you. The line comes up empty.")
                    : key + L("朝喊「娘」的地方抛缆", "Cast a line toward the voice calling for Mum");
            changed = pressed && (repair ? west : east) && host.TryInteractNearbyLandmarkQuest(1, out _);
            return true;
        }

        private string OfferRide(bool pressed, string key, out bool changed)
        {
            changed = false;
            var passenger = (Passenger)read(PassengerKey);
            if (passenger != Passenger.None && passenger != Passenger.Repairer && passenger != Passenger.Mother)
                return L("找不到这班船的记录，先走陆路吧。", "The ferry log is unreadable. Take the land route.");
            if (passenger != Passenger.None)
                return passenger == Passenger.Repairer
                    ? L("小艇送了修船匠。渔妇还在等下一班。\n可从日志的灯标页回修船摊。", "The mother waits for the next tide.\nUse Travel in the journal to return to the repair yard.")
                    : L("小艇送了渔妇。修船匠还在等下一班。\n可从日志的灯标页回防波堤。", "The repairer waits for the next tide.\nUse Travel in the journal to return to the breakwater.");

            bool west = Near(RpgMapLayout.WestLamp);
            if (!west && !Near(RpgMapLayout.EastLamp))
                return L("缆绳稳了。退潮前只够送一趟。\n西灯边的修船匠要救夜班船，东灯边的渔妇在找儿子。",
                    "Lines secure. One trip before low tide.\nWest lamp · fix the night ferry     East lamp · find her son");

            // The crossing itself discovers the destination through the same
            // position update as walking. Never grant a beacon for a preview.
            if (pressed && host.TryPlaceAtWalkableTile(west ? yard.Tile : wall.Tile))
            {
                write(PassengerKey, (int)(west ? Passenger.Repairer : Passenger.Mother));
                changed = true;
            }
            return west
                ? L("「再晚，夜班那帮人又得睡在工棚里。」\n", "“Any later and the night shift sleeps in the shed again.”\n")
                    + key + L("送他去修船摊，渔妇得等下一潮", "Sail to the yard. The mother must wait.")
                : L("「雾里有个声音一直叫我娘。」\n", "“Someone in the fog keeps calling me Mum.”\n")
                    + key + L("送她去防波堤，修船匠得等下一潮", "Sail to the breakwater. The repairer must wait.");
        }

        private string Outcome(bool repair, bool assisted)
        {
            if (repair)
                return assisted
                    ? L("「税务官」拧紧了最后一颗螺母。夜班船开了。\n船尾有人喊，给我留口热饭！",
                        "One last turn of the Taxman. The night ferry casts off.\n“Keep my supper hot!”")
                    : L("找到了「税务官」。漏水的船还得等修船匠。", "You found the Taxman. The leaking ferry still needs its repairer.");
            return assisted
                ? L("儿子攥着绳上了岸。娘俩谁也没说话。\n雾里又喊了一声，娘。",
                    "Her son comes ashore, clutching the rope. Both are silent.\nOut in the fog, a voice calls “Mum” again.")
                : L("有人接住了缆绳。你敲了两短一长，对面也敲了一遍。\n他还在等岸上有人认出这个暗号。",
                    "Someone catches the line and taps the same rhythm back.\nHe waits for someone who knows the signal.");
        }

        private string L(string chinese, string en) => english ? en : chinese;

        public void Dispose()
        {
            son?.Dispose();
            mother?.Dispose();
            repairer?.Dispose();
            decor?.Dispose();
        }
    }
}
