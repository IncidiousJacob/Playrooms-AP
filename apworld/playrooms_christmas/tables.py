from typing import Dict, List, NamedTuple, Optional

from BaseClasses import ItemClassification as IC

from .data import ADVENT_DOORS, CLOCKS, DECOR, GINGERBREAD, HIDDEN_DECOR, LEXI_DOOR, REPAIR_DOOR, REPAIRS, SECTIONS, SHOP, SKILLS, VENTS

GAME = "Playrooms Christmas"
ITEM_BASE = 0x5043_0000
LOCATION_BASE = 0x5043_1000

MAX_RESET = 8
RESET_ITEM = "Progressive Reset"
GINGERBREAD_ITEM = "Gingerbread Man"
SECTION_TITLE = {stage: title for _, title, stage, _ in SECTIONS}
BALLS = [sum(s[3][i] for s in SECTIONS) for i in range(MAX_RESET + 1)]
STARTER_SKILLS = ("Quick Hands", "Big Pockets", "Quick Grab", "Vacuum Collect", "Long Arms", "Ball Magnet")
GIFT_GINGERBREAD = (17, 18, 19)


class ItemDef(NamedTuple):
    id: int
    classification: IC
    group: str
    game_ref: str


class LocDef(NamedTuple):
    id: int
    kind: str
    game_ref: str
    stage: int
    price: int


def skill_item(name: str) -> str:
    return f"Progressive {name}"


def door_item(number: int) -> str:
    return f"Advent Door {number} Unlock"


def vent_item(stage: int) -> str:
    return f"Ball Vent ({SECTION_TITLE[stage]})"


def clock_item(stage: int) -> str:
    return f"Day Clock ({SECTION_TITLE[stage]})"


def clean_name(reset: int, pct: int) -> str:
    return f"Reset {reset}: {pct}% Cleaned"


def pct_steps(step: int) -> List[int]:
    return list(range(step, 101, step)) if 100 % step == 0 else list(range(step, 100, step)) + [100]


item_table: Dict[str, ItemDef] = {}


def _item(name: str, cls: IC, group: str, ref: str) -> None:
    item_table[name] = ItemDef(ITEM_BASE + len(item_table), cls, group, ref)


_item(RESET_ITEM, IC.progression, "Resets", "mallreset")
_item(GINGERBREAD_ITEM, IC.useful, "Gingerbread Men", "gingerbread")
for _n, _ in ADVENT_DOORS:
    _item(door_item(_n), IC.progression, "Advent Doors", f"advent:{_n}")
for _stat, _name, _ in SHOP:
    _item(_name, IC.progression, "Tools", "tool:" + _stat)
_item("Coffee Machine", IC.progression, "Tools", "reward:ProgressionReward_Gift")
_item("Fruit Basket", IC.progression, "Tools", "reward:ProgressionReward_FruitBasket")
_item("Sprint", IC.progression, "Tools", "reward:ProgressionReward_Sprint")
_item("Crouch", IC.progression, "Tools", "reward:ProgressionReward_Crouch")
for _id, _name, _, _ in SKILLS:
    _item(skill_item(_name), IC.progression if _name in STARTER_SKILLS + ("Gifts", "Longer Days") else IC.useful, "Skills", "skill:" + _id)
for _id, _stage, _ in VENTS:
    _item(vent_item(_stage), IC.progression, "Ball Vents", "vent:" + _id)
for _id, _stage, _ in CLOCKS:
    _item(clock_item(_stage), IC.filler, "Day Clocks", "clock:" + _id)
_item("Free Candy", IC.filler, "Filler", "candy:200")
_item("Cash Bundle", IC.filler, "Filler", "cash:250")
_item("Bonus Balls", IC.filler, "Filler", "balls:100")
_item("Coffee Break", IC.filler, "Filler", "buff:StatusEffect_CoffeeBoost_Base")
_item("Fruit Snack", IC.filler, "Filler", "buff:fruit_random")
_item("Lights Out Trap", IC.trap, "Traps", "trap:lights_out")
_item("Butterfingers Trap", IC.trap, "Traps", "trap:drop_carried")
_item("Elf Trap", IC.trap, "Traps", "trap:elf")
BALLIE = "Ballie"
RAINBOW_SCANNER = "Rainbow Scanner Mod"
_item(BALLIE, IC.progression, "Ballie", "ballie")
_item(RAINBOW_SCANNER, IC.progression, "Rainbow Hunt", "rainbowscanner")
def repair_kit(number: int) -> str:
    return f"Station Repair Kit {number}"


for _n in range(1, REPAIRS + 1):
    _item(repair_kit(_n), IC.progression, "Repair Kits", f"repairkit:{_n}")
COLOR_ITEMS = [f"{c} Color" for c in ("Red", "Orange", "Yellow", "Green", "Blue", "Purple")]
for _name in COLOR_ITEMS:
    _item(_name, IC.useful, "Colors", "color:" + _name.split()[0].lower())
LETTER_ITEMS = [f"Letter {c}" for c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ"]
for _name in LETTER_ITEMS:
    _item(_name, IC.useful, "Letters", "letter:" + _name[-1].lower())
TRAPS = [_k for _k, _v in item_table.items() if _v.group == "Traps"]

ITEM_NAME_TO_ID = {k: v.id for k, v in item_table.items()}
ITEM_GROUPS: Dict[str, set] = {}
for _k, _v in item_table.items():
    ITEM_GROUPS.setdefault(_v.group, set()).add(_k)

location_table: Dict[str, LocDef] = {}
for _r in range(MAX_RESET + 1):
    for _p in range(1, 101):
        location_table[clean_name(_r, _p)] = LocDef(LOCATION_BASE + _r * 100 + _p, "clean", f"mall:{_r}:{_p}", _r, 0)
_next = LOCATION_BASE + 1000


def _loc(name: str, kind: str, ref: str, stage: int, price: int = 0) -> None:
    global _next
    location_table[name] = LocDef(_next, kind, ref, stage, price)
    _next += 1


for _n, _stage in ADVENT_DOORS:
    _loc(f"Open Advent Door {_n}", "advent", f"advent:{_n}", _stage)
for _n in range(1, 21):
    _loc(f"Find Gingerbread Man {_n}", "gingerbread", f"gingerbread:{_n}",
         next((s for n, s, _ in GINGERBREAD if n == _n), 0))
for _id, _stage, _price in VENTS:
    _loc("Unlock " + vent_item(_stage), "vent", "vent:" + _id, _stage, _price)
for _id, _stage, _price in CLOCKS:
    _loc("Unlock " + clock_item(_stage), "clock", "clock:" + _id, _stage, _price)
for _stat, _name, _copies in SHOP:
    for _i, (_stage, _price) in enumerate(_copies, 1):
        _loc(f"Shop: {_name}" + (f" #{_i}" if len(_copies) > 1 else ""), "shop", f"shop:{_stat}:{_i}", _stage, _price)
for _id, _name, _, _levels in SKILLS:
    for _i, (_stage, _price) in enumerate(_levels, 1):
        _loc(f"Skills: {_name} Level {_i}", "skill", f"skill:{_id}:{_i}", _stage, _price)

for _id, _name, _stage, _ in HIDDEN_DECOR:
    _loc(f"Find the {_name}", "hidden", "decor:" + _id, _stage)
for _id, _name, _price in DECOR:
    _loc(f"Candy Shop: {_name}", "candy", "decor:" + _id, 0, _price)
_loc("Find Lexi the cat", "lexi", "lexi:find", next((s for n, s in ADVENT_DOORS if n == LEXI_DOOR), 0))
for _id, _title, _stage, _ in SECTIONS:
    _loc(f"{_title} Rainbow Ball", "rainbow", "rainbow:" + _id, _stage)
for _n in range(1, REPAIRS + 1):
    _loc(f"Repair Station {_n}", "dock", f"dock:{_n}", next(s for n, s in ADVENT_DOORS if n == REPAIR_DOOR))

LOCATION_NAME_TO_ID = {k: v.id for k, v in location_table.items()}
LOCATION_GROUPS: Dict[str, set] = {}
for _k, _v in location_table.items():
    LOCATION_GROUPS.setdefault(_v.kind.capitalize(), set()).add(_k)
