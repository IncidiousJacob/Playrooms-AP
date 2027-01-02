using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace PlayroomsAP;

public static class ScareHints
{
    public static readonly string[] Pages =
        { "Cleanroom", "Playroom", "Ball pits", "Waiting Area", "Backroom", "Poolroom", "School", "Office", "Hotel", "DeathScares" };
    static int _page;

    public static bool InSeed => !Christmas.On && ApClient.Locations.Keys.Any(k => k.StartsWith("scare:") || k.StartsWith("jump:"));

    static string PageOf(string gameRef)
    {
        if (gameRef.StartsWith("jump:")) return "DeathScares";
        string id = gameRef.Substring(6);
        if (id.StartsWith("pit_watcher_")) return "Ball pits";
        if (id.StartsWith("waiting")) return "Waiting Area";
        foreach (var p in Pages) if (id.StartsWith(p.ToLowerInvariant() + "_")) return p;
        return "";
    }

    static IEnumerable<string> On(string page) => ApClient.Locations.Keys.Where(k => (k.StartsWith("scare:") || k.StartsWith("jump:")) && PageOf(k) == page);

    public static void Turn(int by)
    {
        for (int i = 0; i < Pages.Length; i++)
        {
            _page = (_page + by + Pages.Length) % Pages.Length;
            if (On(Pages[_page]).Any()) return;
        }
    }

    public static void Show(TMPro.TMP_Text header, TMPro.TMP_Text left, TMPro.TMP_Text right)
    {
        if (!On(Pages[_page]).Any()) Turn(1);
        string page = Pages[_page];
        var all = On(page).ToList();
        var missing = all.Where(k => !ApClient.IsChecked(k)).OrderBy(k => ApClient.Locations[k]).ToList();
        header.text = $"<b>Scares: {page}</b>\n{all.Count - missing.Count} / {all.Count} found";
        if (missing.Count == 0)
        {
            left.text = "<color=#007A00>All found here.</color>";
            right.text = "";
            return;
        }
        var rows = missing.Select(k => $"<b>{Name(k)}</b>: {(Hints.TryGetValue(k.Substring(k.IndexOf(':') + 1), out var h) ? h : "no hint yet")}").ToList();
        int half = (rows.Count + 1) / 2;
        left.text = string.Join("\n", rows.Take(half));
        right.text = string.Join("\n", rows.Skip(half));
    }

    static string Name(string gameRef)
    {
        string id = gameRef.Substring(gameRef.IndexOf(':') + 1);
        if (id.StartsWith("pit_watcher_"))
        {
            int n = System.Array.IndexOf(PitOrder, id.Substring(12)) + 1;
            return n > 0 ? $"Ball Pit {n}" : id;
        }
        foreach (var cut in new[] { "waiting_area_", "waitingarea_", PageOf(gameRef).ToLowerInvariant() + "_" })
            if (id.StartsWith(cut)) { id = id.Substring(cut.Length); break; }
        var sb = new StringBuilder();
        foreach (var w in id.Split('_')) if (w.Length > 0) sb.Append(sb.Length > 0 ? " " : "").Append(char.ToUpperInvariant(w[0])).Append(w.Substring(1));
        return sb.ToString();
    }

    static readonly string[] PitOrder =
        { "BallPit_1500", "BallPit_2500", "BallPit_5000", "BallPit_10000", "BallPit_20000", "BallPit_40000_01", "BallPit_40000_02", "BallPit_80000_Final" };

    const string Watcher = "fill this pit, then look for a head in it on a later day", Echo = "you hear extra footsteps: turn around",
        Shoulder = "stand still, then turn around when a hand grabs you", Lamp = "watch for a lamp that flickers and goes dark",
        Edge = "he stands at the edge of your view and moves each time you look", Hang = "from day 3: look up, he hangs from the ceiling",
        Old = "walk away, then look back at where you stood", Behind = "open the door, he waits behind it";

    static readonly Dictionary<string, string> Hints = new()
    {
        ["cleanroom_door_behind"] = Behind, ["cleanroom_doorframe_peek"] = "leave the door to the Playroom open and look at it",
        ["cleanroom_hang"] = Hang, ["cleanroom_lamp_dark"] = Lamp, ["cleanroom_shoulder_hand"] = Shoulder,

        ["playroom_ball_wake"] = "balls on the floor fly up and come closer; needs loose balls",
        ["playroom_door_behind"] = Behind, ["playroom_hang"] = Hang, ["playroom_lamp_dark"] = Lamp,
        ["playroom_monitor_face"] = "look at the monitors above the ball pits", ["playroom_periphery"] = Edge,
        ["playroom_pit_deposit"] = "put balls into a pit that is partly full and watch it",
        ["playroom_pit_hand_catch"] = "put balls into a pit; a hand may reach out",
        ["playroom_pit_lunge"] = "he crouches behind a ball pit: look at him", ["playroom_pit_rim"] = "look along the rims of the ball pits",
        ["playroom_platform_wave"] = "look at the platform at the far end", ["playroom_shoulder_hand"] = Shoulder,
        ["playroom_waitingarea_door_peek"] = "leave the Waiting Area's usual door open and look at it from a distance",

        ["pit_watcher_BallPit_1500"] = Watcher, ["pit_watcher_BallPit_2500"] = Watcher, ["pit_watcher_BallPit_5000"] = Watcher,
        ["pit_watcher_BallPit_10000"] = Watcher, ["pit_watcher_BallPit_20000"] = Watcher, ["pit_watcher_BallPit_40000_01"] = Watcher,
        ["pit_watcher_BallPit_40000_02"] = Watcher, ["pit_watcher_BallPit_80000_Final"] = Watcher,

        ["waiting_area_column_lunge"] = "look at the columns, he hides behind one", ["waiting_area_echo_steps"] = Echo,
        ["waiting_area_hang"] = Hang, ["waiting_area_shoulder_hand"] = Shoulder,
        ["waitingarea_ball_rain"] = "stand where many balls lie; needs loose balls",
        ["waitingarea_ceiling"] = "left hallway: look at the ceiling far down it",
        ["waitingarea_corridor_end"] = "centre hallway: someone faces the wall at the end, walk up",
        ["waitingarea_portal_knock"] = "in the hallways: open the door you hear knocking on",
        ["waitingarea_sitter"] = "right hallway: walk up to whoever sits at the end",

        ["backroom_ceiling_head"] = "near the entrance: look for a head in the ceiling", ["backroom_door_behind"] = Behind,
        ["backroom_door_fingers"] = "walk towards a door that is slightly open", ["backroom_echo_steps"] = Echo,
        ["backroom_floor_crawler"] = "vent area: look down the room with the coffee table and wait", ["backroom_hang"] = Hang,
        ["backroom_lamp_dark"] = Lamp, ["backroom_periphery"] = Edge, ["backroom_where_you_were"] = Old,

        ["poolroom_echo_steps"] = Echo, ["poolroom_edge_sitter"] = "centre pool: walk up to whoever sits on the edge",
        ["poolroom_head_in_balls"] = "left pool: look for a head across the pool", ["poolroom_periphery"] = Edge,
        ["poolroom_pillar_lunge"] = "look at the pillars, he hides behind one", ["poolroom_pillar_stalker"] = "he peeks from behind a pillar: look at him",
        ["poolroom_slide_crawl"] = "go down one of the slides", ["poolroom_slide_mouth"] = "look into the bottom of the slide near the centre pool",
        ["poolroom_where_you_were"] = Old,

        ["school_detention"] = "classroom near the vent: walk up to the one in the corner",
        ["school_detention_monster"] = "classroom near the vent: Susanne is teaching someone",
        ["school_detention_player"] = "classroom near the vent: after Detention Monster, sit in the front chair",
        ["school_door_window"] = "look at the windows in the classroom doors", ["school_echo_steps"] = Echo, ["school_lamp_dark"] = Lamp,
        ["school_locker_wave"] = "look along the lockers in the hallway",
        ["school_projector_shadow"] = "projector classroom: walk to the screen, then turn around",
        ["school_stairwell_climb"] = "walk into the stairwell", ["school_susanne_vent"] = "walk down the hallway to the ball vent",

        ["office_chair_swivel"] = "go into the room with the swivel chairs", ["office_couch_lunge"] = "near the entrance: look behind the couches",
        ["office_door_behind"] = "open the door to the swivel chairs", ["office_echo_steps"] = Echo,
        ["office_elevator_ding"] = "elevator hallway: turn to the elevator that rings",
        ["office_glass_palms"] = "near the entrance: look at the glass wall", ["office_lamp_dark"] = Lamp,
        ["office_partition"] = "look over the cubicle walls", ["office_periphery"] = Edge, ["office_shoulder_hand"] = Shoulder,
        ["office_typing"] = "front cubicles: walk towards the typing",

        ["hotel_abyss_climb"] = "room 838: look down", ["hotel_angel_camera"] = "room 638: go to the camera, look down, then up at the statue",
        ["hotel_bed_sitter"] = "room 125: walk up to the bed", ["hotel_ceiling_steps"] = "room 338: wait for steps above, then look up",
        ["hotel_door_wave"] = "look down a hallway with at least three closed doors",
        ["hotel_escape_door_peek"] = "look for a room door that is slightly open",
        ["hotel_goes_to_room"] = "someone walks between rooms: follow him", ["hotel_knock_moved"] = "go to the knocking, then look at the door across",
        ["hotel_room_000"] = "open a room door whose number reads 000", ["hotel_room_service"] = "walk up to a trolley in the hallway",
        ["hotel_suite_tv"] = "by the entrance: look at the TV", ["hotel_upside_ceiling"] = "room 280, 289 or 395: walk in, then look back",
        ["hotel_vent_eyes"] = "walk up to a ball vent", ["hotel_window_watcher"] = "room 5: walk up to whoever stands at the window",

        ["night_grip"] = "get caught at night after every light is out", ["night_fall"] = "get caught while the lights are still going out",
        ["night_behind"] = "get caught at night; it may need to be your first time", ["weeping_puppet"] = "Office: let the phone ring, then look away from the puppet",
        ["susanne_hall_monitor"] = "School: sprint where the hall monitor can see you", ["susanne_office"] = "School: get caught by Susanne in the office",
    };
}
