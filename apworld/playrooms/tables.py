from typing import Dict, List, NamedTuple, Optional

from enum import IntFlag

from .data import CLOCKS, FINDS, HOTEL_ROOMS, SCHOOL_CLASSROOMS, school_clean_location, school_key_item, KEY_BOARD, SKILLS, VENTS, fixture_name, hotel_clean_location, hotel_key_item, LEFT_POOL_UNLOCK, CENTRE_POOL_UNLOCK, UPPER_HALLWAY_UNLOCK, OFFICE_BACK_UNLOCK, OFFICE_ELEVATOR_UNLOCK, OFFICE_FRONT_UNLOCK, WAITING_LEFT_UNLOCK, WAITING_CENTRE_UNLOCK, WAITING_RIGHT_UNLOCK, BACKROOM_VENT_UNLOCK, BACKROOM_DOOR1_UNLOCK, BACKROOM_DOOR2_UNLOCK, PLAYROOM_DOORS

GAME = "Playrooms"
ITEM_BASE = 0x504C_0000


class IC(IntFlag):
    filler = 0
    progression = 1
    useful = 2
    trap = 4


class ItemDef(NamedTuple):
    id: int
    classification: IC
    group: str
    game_ref: str


def skill_item(name: str) -> str:
    return f"Progressive {name}"


STARTER_SKILLS = ["ball_submit_speed", "ball_capacity", "ball_collect_interval",
                  "hold_collect", "interact_range", "multi_ball_collect"]
ROOM_TIME_SKILLS = ("day_duration", "light_transition_interval")
PROGRESSION_SKILLS = {"ball_capacity", "handvac_suction", "vacuum_speed", *ROOM_TIME_SKILLS, *STARTER_SKILLS}

item_table: Dict[str, ItemDef] = {}


def _add(name: str, cls: IC, group: str, ref: str) -> None:
    item_table[name] = ItemDef(ITEM_BASE + len(item_table), cls, group, ref)


for _gid, _kname, _, _ in KEY_BOARD:
    _add(_kname, IC.progression, "Keys", "key:" + _gid)
for _name, _ref, _cls in [
    ("Flashlight", "tool:tool_flashlight", IC.progression),
    ("Push Broom", "tool:tool_shovel", IC.progression),
    ("Ball Vacuum", "tool:tool_vacuum", IC.progression),
    ("Hand Vacuum", "tool:tool_handvac", IC.progression),
    ("Scanner", "tool:tool_scanner", IC.progression),
    ("Charging Station", "tool:tool_robot_station", IC.progression),
    ("Robot Vacuum", "tool:tool_robot", IC.progression),
    ("Coffee Machine", "reward:ProgressionReward_Gift", IC.progression),
    ("Fruit Basket", "reward:ProgressionReward_FruitBasket", IC.progression),
    ("Sprint", "reward:ProgressionReward_Sprint", IC.useful),
    ("Crouch", "reward:ProgressionReward_Crouch", IC.progression),
]:
    _add(_name, _cls, "Tools", _ref)
for s in SKILLS:
    _add(skill_item(s["name"]), IC.progression if s["id"] in PROGRESSION_SKILLS else IC.useful,
         "Skills", "skill:" + s["id"])
for gid, room, _ in VENTS:
    _add(fixture_name("Ball Vent", gid, room), IC.progression, "Ball Vents", "vent:" + gid)
for gid, room, _ in CLOCKS:
    _add(fixture_name("Day Clock", gid, room), IC.filler, "Day Clocks", "clock:" + gid)
for gid, name, _ in FINDS:
    _add(name, IC.filler, "Furniture", "find:" + gid)
FILLER = {
    "Cash Bundle": "cash:250",
    "Bonus Balls": "balls:100",
    "Coffee Break": "buff:StatusEffect_CoffeeBoost_Base",
    "Fruit Snack": "buff:fruit_random",
}
TRAPS = {
    "Lights Out Trap": "trap:lights_out",
    "Butterfingers Trap": "trap:drop_carried",
}
for _name, _ref in FILLER.items():
    _add(_name, IC.filler, "Filler", _ref)
for _name, _ref in TRAPS.items():
    _add(_name, IC.trap, "Traps", _ref)
FILLER["Ball Pick Up"] = "pickup:20"
_add("Ball Pick Up", IC.filler, "Filler", "pickup:20")
SCARE_TRAP = "Scare Trap"
_add(SCARE_TRAP, IC.trap, "Traps", "trap:scare")
BALLIE = "Ballie"
_add(BALLIE, IC.progression, "Ballie", "ballie")
RAINBOW_SCANNER = "Rainbow Scanner Mod"
_add(RAINBOW_SCANNER, IC.progression, "Rainbow Hunt", "rainbowscanner")
for _key, _num, _ in HOTEL_ROOMS:
    _add(hotel_key_item(_num), IC.progression, "Hotel Room Keys", "hotelkey:" + _key)
for _obj, _name, _ in SCHOOL_CLASSROOMS:
    _add(school_key_item(_name), IC.progression, "Classroom Keys", "schoolkey:" + _obj)

_add(LEFT_POOL_UNLOCK, IC.progression, "Poolroom", "poollock:left")
_add(CENTRE_POOL_UNLOCK, IC.progression, "Poolroom", "poollock:centre")
_add(UPPER_HALLWAY_UNLOCK, IC.progression, "Poolroom", "poollock:upper")
_add(OFFICE_BACK_UNLOCK, IC.progression, "Office", "arealock:office_back")
_add(OFFICE_ELEVATOR_UNLOCK, IC.progression, "Office", "arealock:office_elevator")
_add(OFFICE_FRONT_UNLOCK, IC.progression, "Office", "arealock:office_front")
_add(WAITING_LEFT_UNLOCK, IC.progression, "Waiting Area", "arealock:waiting_left")

SUSANNE_TRAP = "Susanne Trap"
_add(SUSANNE_TRAP, IC.trap, "Traps", "trap:susanne")

_add(WAITING_CENTRE_UNLOCK, IC.progression, "Waiting Area", "arealock:waiting_centre")

_add(WAITING_RIGHT_UNLOCK, IC.progression, "Waiting Area", "arealock:waiting_right")

WEEPING_PUPPET_TRAP = "Weeping Puppet Trap"
_add(WEEPING_PUPPET_TRAP, IC.trap, "Traps", "trap:puppet")

_add(BACKROOM_VENT_UNLOCK, IC.progression, "Backroom", "arealock:backroom_vent")
_add(BACKROOM_DOOR1_UNLOCK, IC.progression, "Backroom", "arealock:backroom_door1")
_add(BACKROOM_DOOR2_UNLOCK, IC.progression, "Backroom", "arealock:backroom_door2")

for _gid, _dname, _ in PLAYROOM_DOORS:
    _add(_dname, IC.progression, "Doors", "key:" + _gid)

COLOR_ITEMS = [f"{c} Color" for c in ("Red", "Orange", "Yellow", "Green", "Blue", "Purple")]
for _name in COLOR_ITEMS:
    _add(_name, IC.useful, "Colors", "color:" + _name.split()[0].lower())
LETTER_ITEMS = [f"Letter {c}" for c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ"]
for _name in LETTER_ITEMS:
    _add(_name, IC.useful, "Letters", "letter:" + _name[-1].lower())

ITEM_NAME_TO_ID = {k: v.id for k, v in item_table.items()}
ITEM_GROUPS: Dict[str, set] = {}
for _k, _v in item_table.items():
    ITEM_GROUPS.setdefault(_v.group, set()).add(_k)
ITEM_GROUPS["Ball Vent"] = set(ITEM_GROUPS["Ball Vents"])
ALL_VENTS: List[str] = sorted(ITEM_GROUPS["Ball Vents"])


from .data import (BROKEN_CUES, CLOCKS, FINDS, HORROR_CUES, JUMPSCARES, KEY_BOARD, PIT_WATCHERS, PITS, ROOMS, SHOP, SKILLS,
                   SPARROWS, VENTS, fixture_name, pit_location)

LOCATION_BASE = 0x504C_1000


class LocDef(NamedTuple):
    id: int
    kind: str
    game_ref: str
    room: Optional[str]
    price: int


location_table: Dict[str, LocDef] = {}


def rainbow_location(room: str) -> str:
    return f"{room} Rainbow Ball"


def room_pct_name(room: str, pct: int) -> str:
    return f"{room} {pct}% Collected"


for ri, (gid, disp, _, _) in enumerate(ROOMS):
    for pct in range(1, 101):
        location_table[room_pct_name(disp, pct)] = LocDef(LOCATION_BASE + ri * 100 + pct, "room",
                                                          f"room:{gid}:{pct}", disp, 0)

_next = LOCATION_BASE + 1000


def _add(name: str, kind: str, ref: str, room: Optional[str], price: int) -> None:
    global _next
    location_table[name] = LocDef(_next, kind, ref, room, price)
    _next += 1


for i, (gid, _, _, _) in enumerate(PITS):
    _add(pit_location(i), "pit", "pit:" + gid, None, 0)
for s in SKILLS:
    for lv, (price, _) in enumerate(s["levels"], 1):
        _add(f"Skills: {s['name']} Level {lv}", "skill", f"skill:{s['id']}:{lv}", None, price)
for gid, item, prices, _, _, _ in SHOP:
    for n, price in enumerate(prices, 1):
        name = f"Shop: {item}" if len(prices) == 1 else f"Shop: {item} #{n}"
        _add(name, "shop", f"shop:{gid}:{n}", None, price)
for gid, item, price, _ in KEY_BOARD:
    _add(f"Key Board: {item}", "key", "key:" + gid, None, price)
for gid, room, price in VENTS:
    _add("Unlock " + fixture_name("Ball Vent", gid, room), "vent", "vent:" + gid, room, price)
for gid, room, price in CLOCKS:
    _add("Unlock " + fixture_name("Day Clock", gid, room), "clock", "clock:" + gid, room, price)
for gid, name, room in FINDS:
    _add(f"Find {name}", "find", "find:" + gid, room, 0)
for gid, room in SPARROWS:
    _add(f"Find Sparrow {gid[-2:]}", "sparrow", "find:" + gid, room, 0)
for cid, name, room in HORROR_CUES:
    if cid in BROKEN_CUES:
        _next += 1
        continue
    _add(f"Scare: {name}", "scare", "scare:" + cid, room, 0)
for cid, name, _ in PIT_WATCHERS:
    _add(f"Scare: {name}", "scare", "scare:" + cid, None, 0)
for jid, name, room in JUMPSCARES:
    _add(f"DeathScare: {name}", "jumpscare", "jump:" + jid, room, 0)
for gid, disp, _, _ in ROOMS:
    _add(rainbow_location(disp), "rainbow", "rainbow:" + gid, disp, 0)
for _key, _num, _ in HOTEL_ROOMS:
    _add(hotel_clean_location(_num), "hotelroom", "hotelroom:" + _key, "Hotel", 0)
for _obj, _name, _ in SCHOOL_CLASSROOMS:
    _add(school_clean_location(_name), "schoolroom", "schoolroom:" + _obj, "School", 0)

_add("Find Lexi the cat", "lexi", "lexi:find", "Office", 0)
_add("Pet Lexi the cat", "lexi", "lexi:pet", "Office", 0)

ROBO_RAVE = "Robo Rave"
ROBO_RAVE_ROBOTS = 8
_add(ROBO_RAVE, "event", "event:robo_rave", None, 0)

LOCATION_NAME_TO_ID = {k: v.id for k, v in location_table.items()}


def room_pct_steps(step: int) -> List[int]:
    return list(range(step, 101, step)) if 100 % step == 0 else list(range(step, 100, step)) + [100]


LOCATION_GROUPS: Dict[str, set] = {}
for _k, _v in location_table.items():
    LOCATION_GROUPS.setdefault(_v.kind.capitalize(), set()).add(_k)
