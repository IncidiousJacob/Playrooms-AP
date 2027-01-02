import math
from typing import Any, Callable, Dict, List

from BaseClasses import CollectionState, Item, ItemClassification as IC, LocationProgressType, Region, Tutorial
from Options import OptionError
from worlds.AutoWorld import WebWorld, World

from .data import (ROOM_BY_NAME, PLAYROOM_DOORS, DOOR_ITEM_BY_KEY, CATEGORY_PIT, CATEGORY_TOOL, CLOCKS, FINDS, HORROR_CUES, KEY_BOARD, PIT_INDEX, PIT_WATCHERS, PITS,
                   SCARE_ANY_HOTEL_ROOM, SCARE_ANY_WAITING_HALLWAY, SCARE_AREAS, SCARE_CLASSROOMS, SCARE_HOTEL_ROOMS, SCARE_OPEN_DOOR,
                   ROOMS, SHOP, SKILLS, fixture_name, HOTEL_ROOMS, HOTEL_TV_ROOM, HOTEL_TOTAL_BALLS,
                   HOTEL_HALLWAY_BALLS, hotel_clean_location, hotel_key_item,
                   LEFT_POOL_UNLOCK, UPPER_HALLWAY_UNLOCK, OFFICE_ELEVATOR_UNLOCK, OFFICE_FRONT_UNLOCK, WAITING_LEFT_UNLOCK, WAITING_CENTRE_UNLOCK, WAITING_RIGHT_UNLOCK, BACKROOM_VENT_UNLOCK, BACKROOM_DOOR1_UNLOCK, BACKROOM_DOOR2_UNLOCK, BACKROOM_TOTAL_BALLS, AREA_LOCKS,
                   SCHOOL_CLASSROOMS, SCHOOL_TOTAL_BALLS, SCHOOL_HALLWAY_BALLS, school_clean_location, school_key_item,
                   SPARROWS, TOTAL_BALLS, VENTS, HOTEL_ITEMS, HOTEL_ITEM_ROOMS, pit_location)
from .tables import SCARE_TRAP, SUSANNE_TRAP, WEEPING_PUPPET_TRAP, BALLIE, RAINBOW_SCANNER, ROBO_RAVE, ROBO_RAVE_ROBOTS, rainbow_location
from .items import (ALL_VENTS, GAME, ITEM_GROUPS, ITEM_NAME_TO_ID, PlayroomsItem, classification, item_table,
                    skill_item)
from .locations import (LOCATION_GROUPS, LOCATION_NAME_TO_ID, PlayroomsLocation, location_table, room_pct_name,
                        room_pct_steps)
from .options import PlayroomsOptions, option_groups
from .palettes import PALETTES, random_colors, equipment_colors
from .tables import COLOR_ITEMS, LETTER_ITEMS, STARTER_SKILLS

BUFF_SKILLS = ("coffee_duration", "fruit_duration")
ROOM_TIME_ITEMS = (skill_item("Longer Days"), skill_item("Slow Blackout"))
ROOM_TIME_MAX = 5
CROUCH_FREE_PCT = 80
PIT_WATCHER_BY_REF = {"scare:" + cid: i for cid, _, i in PIT_WATCHERS}
CUE_NAMES = {cid: "Scare: " + name for cid, name, _ in HORROR_CUES}
PIT_CUMULATIVE = [sum(p[2] for p in PITS[:i + 1]) for i in range(len(PITS))]
BIG_ROOMS = {"Backroom", "Poolroom", "School", "Office"}
UNPLACED_ROOM_KEYS = [k[1] for k in KEY_BOARD]


HOTEL_CROUCH_FREE_PCT = 95
NO_CHECK_SKILL_CATEGORIES = ("coffee", "fruit")
CROUCH_FINDS = ("Find Television", "Find Three-Seat Couch")
PIT_SPARROWS: Dict[str, str] = {}
HOTEL_NUMBERS = {key: num for key, num, _ in HOTEL_ROOMS}
CLASSROOM_SPARROWS = {"Find Sparrow 15": "Projector Classroom"}
RAINBOW_SCANNER_ROOMS = ("Backroom", "Poolroom", "Office", "School", "Hotel")


class PlayroomsWeb(WebWorld):
    theme = "partyTime"
    option_groups = option_groups
    tutorials = [Tutorial("Multiworld Setup Guide", "Setting up Playrooms for Archipelago.", "English",
                          "setup_en.md", "setup/en", ["Playrooms AP"])]


class PlayroomsWorld(World):
    game = GAME
    web = PlayroomsWeb()
    options_dataclass = PlayroomsOptions
    options: PlayroomsOptions
    item_name_to_id = ITEM_NAME_TO_ID
    location_name_to_id = LOCATION_NAME_TO_ID
    item_name_groups = ITEM_GROUPS
    location_name_groups = LOCATION_GROUPS
    origin_region_name = "Desk"

    @staticmethod
    def interpret_slot_data(slot_data: Dict[str, Any]) -> Dict[str, Any]:
        return slot_data

    def generate_early(self) -> None:
        self.known = getattr(self.multiworld, "re_gen_passthrough", {}).get(GAME)
        for name, value in (self.known or {}).items():
            option = getattr(self.options, name, None)
            if option is not None and isinstance(value, int):
                option.value = int(value)
        self.room_steps = room_pct_steps(self.options.room_percent_step.value)
        self._choose_palette()
        self._choose_equipment_colors()
        early = self.options.early_hand_vacuum
        if early == early.option_early:
            self.multiworld.early_items[self.player]["Hand Vacuum"] = 1
        elif early == early.option_local_early:
            self.multiworld.local_early_items[self.player]["Hand Vacuum"] = 1
        self.robot_count = self.options.robot_vacuum_count.value
        self._choose_robot_names()
        self._choose_rooms()

        priced = [n for n, d in location_table.items() if d.price and self._location_enabled(n)]
        vanilla_total = sum(location_table[n].price for n in priced)
        scale = self.options.price_scale.value / 100
        if vanilla_total:
            scale = min(scale, self.kept_balls / vanilla_total)
            while scale > 0.001 and sum(max(1, int(round(location_table[n].price * scale))) for n in priced) \
                    > self.kept_balls:
                scale *= 0.98
        self.price_multiplier = scale
        self.price = lambda base: max(1, int(round(base * scale)))
        self.money_needed: Dict[str, int] = {}
        running = 0
        for n in sorted(priced, key=lambda n: (self.price(location_table[n].price), location_table[n].id)):
            running += self.price(location_table[n].price)
            self.money_needed[n] = running

    def _choose_palette(self) -> None:
        opt = self.options.ball_palette
        if opt == opt.option_vanilla:
            self.palette_name, self.palette = "vanilla", []
        elif opt == opt.option_random_colors:
            self.palette_name, self.palette = "random colors", random_colors(self.random)
        else:
            name = self.random.choice(sorted(PALETTES)) if opt == opt.option_random_theme else opt.current_key
            self.palette_name, self.palette = name, list(PALETTES[name])

    def _choose_equipment_colors(self) -> None:
        opt = self.options.equipment_colors
        if opt == opt.option_random_colors:
            self.equipment_colors = equipment_colors(self.random)
        elif opt == opt.option_match_ball_palette:
            self.equipment_colors = list(self.palette)
        else:
            self.equipment_colors = []

    def _choose_robot_names(self) -> None:
        self.robot_names = []
        if self.options.robot_slot_names:
            others = [self.multiworld.player_name[p] for p in self.multiworld.player_ids if p != self.player]
            self.robot_names = self.random.sample(others, min(len(others), self.robot_count))

    def _goal_balls(self) -> int:
        goal = self.options.goal
        if goal == goal.option_pit_count:
            return PIT_CUMULATIVE[self.options.pits_required.value - 1]
        if goal == goal.option_ball_percentage:
            return math.ceil(TOTAL_BALLS * self.options.ball_percentage.value / 100)
        if goal == goal.option_rainbow_hunt:
            return TOTAL_BALLS
        return PIT_CUMULATIVE[-1]

    def _choose_rooms(self) -> None:
        need = self._goal_balls()
        others = [r for r in ROOMS if r[1] != "Playroom"]
        weights = {r[1]: (len(others) - i) ** 2 for i, r in enumerate(others)}
        others.sort(key=lambda r: self.random.random() ** (1.0 / weights[r[1]]), reverse=True)
        kept = [next(r for r in ROOMS if r[1] == "Playroom")]
        while others and sum(r[2] for r in kept) < need:
            kept.append(others.pop(0))
        if others:
            kept.append(others.pop(0))
        if self.known:
            kept = [r for r in ROOMS if r[1] in self.known["kept_rooms"]]
        self.kept_rooms = {r[1] for r in kept}
        self._area_rooms = {disp: (total, areas) for disp, total, areas in self.area_locked_rooms()}
        self.rainbow_sections = {}
        if self.options.goal == self.options.goal.option_rainbow_hunt:
            for gid, disp, _, _ in ROOMS:
                if disp in self.kept_rooms:
                    choices = self.rainbow_section_choices(disp)
                    picked = self.known and self.known.get("rainbow_sections", {}).get(gid)
                    self.rainbow_sections[gid] = next((c for c in choices if c[0] == picked), None) or self.random.choice(choices)
        later = [r[1] for r in ROOMS if r[1] != "Playroom" and r[1] in self.kept_rooms]
        self.room_time_copies = {disp: min(i + 1, ROOM_TIME_MAX) for i, disp in enumerate(later)}
        self._choose_entrances()
        self.hotel_items: Dict[str, str] = {}
        if "Hotel" in self.kept_rooms:
            self.hotel_items = dict(zip(HOTEL_ITEMS, self.random.sample(HOTEL_ITEM_ROOMS, len(HOTEL_ITEMS))))
            if self.known:
                self.hotel_items = self.known.get("hotel_items") or self.hotel_items
        self.kept_balls = sum(r[2] for r in kept)
        self.cut_keys = {r[3] for r in ROOMS if r[3] and r[1] not in self.kept_rooms}
        goal = self.options.goal
        if goal == goal.option_pit_count:
            self.kept_pits = self.options.pits_required.value
        else:
            self.kept_pits = sum(1 for c in PIT_CUMULATIVE if c <= self.kept_balls)
        if goal in (goal.option_final_pit, goal.option_all_pits):
            self.kept_pits = len(PITS)
        self.pit_cut_locations = set()
        for sk in SKILLS:
            cat_pit = CATEGORY_PIT.get(sk["category"])
            if cat_pit and PIT_INDEX[cat_pit] >= self.kept_pits:
                self.pit_cut_locations |= {f"Skills: {sk['name']} Level {lv}" for lv in range(1, len(sk["levels"]) + 1)}
        if not any(room in self.kept_rooms for _, room, _ in VENTS):
            for sk in SKILLS:
                if CATEGORY_TOOL.get(sk["category"]) == "@any_vent":
                    self.pit_cut_locations |= {f"Skills: {sk['name']} Level {lv}"
                                               for lv in range(1, len(sk["levels"]) + 1)}
        if not self.robot_count:
            for sk in SKILLS:
                if CATEGORY_TOOL.get(sk["category"]) == "Robot Vacuum":
                    self.pit_cut_locations |= {f"Skills: {sk['name']} Level {lv}"
                                               for lv in range(1, len(sk["levels"]) + 1)}
        for sk in SKILLS:
            if sk["category"] in NO_CHECK_SKILL_CATEGORIES:
                self.pit_cut_locations |= {f"Skills: {sk['name']} Level {lv}" for lv in range(1, len(sk["levels"]) + 1)}
        for gid, item, prices, gates, req_item, pit_from in SHOP:
            if pit_from and PIT_INDEX[pit_from[1]] >= self.kept_pits:
                for n in range(pit_from[0] + 1, len(prices) + 1):
                    self.pit_cut_locations.add(f"Shop: {item}" if len(prices) == 1 else f"Shop: {item} #{n}")

    def _choose_entrances(self) -> None:
        self.entrances: Dict[str, str] = {}
        if self.known:
            self.options.entrance_rando.value = int(bool(self.known.get("entrances")))
            self.entrances = dict(self.known.get("entrances") or {})
            return
        if not self.options.entrance_rando:
            return
        doors = [room for _, _, room in PLAYROOM_DOORS if room in self.kept_rooms]
        if len(doors) < 2:
            return
        while True:
            dest = doors[:]
            self.random.shuffle(dest)
            if all(a != b for a, b in zip(doors, dest)):
                break
        self.entrances = dict(zip(doors, dest))

    def key_item(self, key: str) -> str:
        return DOOR_ITEM_BY_KEY.get(key, key) if self.options.entrance_rando else key

    def door_to(self, room: str) -> str:
        return next((d for d, dest in self.entrances.items() if dest == room), room)

    def room_gate(self, key: str) -> str:
        room = next(r[1] for r in ROOMS if r[3] == key)
        return self.key_item(ROOM_BY_NAME[self.door_to(room)][3])

    @property
    def vanilla_skills(self) -> List[str]:
        mode = self.options.buff_duration_mode
        return [] if mode == mode.option_skills else list(BUFF_SKILLS)

    def _location_enabled(self, name: str) -> bool:
        d = location_table[name]
        if d.kind == "skill" and d.game_ref.split(":")[1] in self.vanilla_skills:
            return False
        if d.kind in ("room", "key"):
            return False
        if d.kind == "hotelroom":
            return self.hotel_locks
        if d.kind == "schoolroom":
            return self.school_locks
        if d.kind == "event":
            return self.robot_count >= ROBO_RAVE_ROBOTS and not self.options.photosensitive_mode
        if d.kind == "lexi":
            return "Office" in self.kept_rooms
        if d.kind == "rainbow":
            return self.options.goal == self.options.goal.option_rainbow_hunt and d.room in self.kept_rooms
        if name in self.pit_cut_locations:
            return False
        if d.kind == "pit":
            return PIT_INDEX[d.game_ref[4:]] < self.kept_pits
        if d.kind == "sparrow" and not self.options.sparrowsanity:
            return False
        if name in PIT_SPARROWS and PIT_INDEX[PIT_SPARROWS[name]] >= self.kept_pits:
            return False
        if d.kind in ("scare", "jumpscare"):
            return self._scare_enabled(name, d)
        if d.kind in ("vent", "clock", "find", "sparrow"):
            return d.room in self.kept_rooms if d.room else not self.cut_keys
        return True

    def _scare_enabled(self, name: str, d) -> bool:
        o = self.options
        if o.game_mode == o.game_mode.option_cozy or o.scaresanity == o.scaresanity.option_off:
            return False
        want_jump = o.scaresanity in (o.scaresanity.option_jumpscares, o.scaresanity.option_both)
        want_cues = o.scaresanity in (o.scaresanity.option_horror_cues, o.scaresanity.option_both)
        if d.kind == "jumpscare":
            return want_jump and (d.room is None or d.room in self.kept_rooms)
        if not want_cues:
            return False
        watcher = PIT_WATCHER_BY_REF.get(d.game_ref)
        if watcher is not None:
            return watcher < self.kept_pits
        if SCARE_OPEN_DOOR.get(d.game_ref.split(":")[1], "Playroom") not in self.kept_rooms:
            return False
        return d.room is None or d.room in self.kept_rooms

    def _room_access(self, room: str) -> Callable[[CollectionState], bool]:
        door = self.door_to(room)
        key = ROOM_BY_NAME[door][3]
        reqs = [self.key_item(key)] if key else []
        n = self.room_time_copies.get(room, 0)
        p = self.player
        return lambda state: state.has_all(reqs, p) and all(state.has(t, p, n) for t in ROOM_TIME_ITEMS)

    @property
    def hotel_locks(self) -> bool:
        return bool(self.options.hotel_room_locks) and "Hotel" in self.kept_rooms

    def hotel_balls(self, state: CollectionState) -> int:
        if not self.hotel_locks:
            return HOTEL_TOTAL_BALLS
        held = [balls for _, num, balls in HOTEL_ROOMS if state.has(hotel_key_item(num), self.player)]
        if len(held) == len(HOTEL_ROOMS):
            return HOTEL_TOTAL_BALLS
        return HOTEL_HALLWAY_BALLS + sum(held)

    @property
    def pool_lock(self) -> bool:
        return self.area_lock("Poolroom")

    def rainbow_section_choices(self, disp: str):
        choices = [("open", None)]
        if disp in self._area_rooms:
            choices += [("area:" + ref, (item, parent) if parent else item)
                        for item, ref, _, parent in self._area_rooms[disp][1]]
        if disp == "School" and self.school_locks:
            choices += [("school:" + obj, school_key_item(name)) for obj, name, _ in SCHOOL_CLASSROOMS]
        if disp == "Hotel" and self.hotel_locks:
            choices += [(f"hotel:{num}", hotel_key_item(num)) for _, num, balls in HOTEL_ROOMS if balls > 0]
        return choices

    def area_lock(self, room: str) -> bool:
        o = self.options
        on = {"Office": o.office_locks, "Poolroom": o.poolroom_locks, "Waiting Area": o.waiting_area_locks,
              "Backroom": o.backroom_locks}
        return room in self.kept_rooms and bool(on[room])

    def area_locked_rooms(self):
        return [(disp, total, areas) for disp, total, areas in AREA_LOCKS if self.area_lock(disp)]

    def area_balls(self, disp: str, total: int, areas, state: CollectionState) -> int:
        balls = total - sum(balls for item, _, balls, parent in areas
                            if not state.has(item, self.player) or (parent and not state.has(parent, self.player)))
        if disp == "Backroom" and state.has(BACKROOM_DOOR1_UNLOCK, self.player) and not state.has("Crouch", self.player):
            balls -= BACKROOM_TOTAL_BALLS * (100 - CROUCH_FREE_PCT) // 100
        return balls

    @property
    def school_locks(self) -> bool:
        return bool(self.options.school_classroom_locks) and "School" in self.kept_rooms

    def school_balls(self, state: CollectionState) -> int:
        if not self.school_locks:
            return SCHOOL_TOTAL_BALLS
        held = [balls for _, name, balls in SCHOOL_CLASSROOMS if state.has(school_key_item(name), self.player)]
        if len(held) == len(SCHOOL_CLASSROOMS):
            return SCHOOL_TOTAL_BALLS
        return SCHOOL_HALLWAY_BALLS + sum(held)

    def reachable_balls(self, state: CollectionState) -> int:
        total = 0
        for _, disp, balls, _ in ROOMS:
            if not self._room_access(disp)(state):
                continue
            if disp in self._area_rooms:
                total_balls, areas = self._area_rooms[disp]
                balls = self.area_balls(disp, total_balls, areas, state)
            elif disp == "School" and self.school_locks:
                balls = self.school_balls(state)
            elif disp == "Backroom":
                if not state.has("Crouch", self.player):
                    balls = min(balls, BACKROOM_TOTAL_BALLS * CROUCH_FREE_PCT // 100)
            elif disp == "Hotel":
                if self.hotel_locks:
                    balls = self.hotel_balls(state)
                if not state.has("Crouch", self.player):
                    balls = min(balls, HOTEL_TOTAL_BALLS * HOTEL_CROUCH_FREE_PCT // 100)
            total += balls
        return total

    def _tier(self, state: CollectionState, tier: int) -> bool:
        if self.options.logic_difficulty != self.options.logic_difficulty.option_easy or tier <= 0:
            return True
        p = self.player
        ok = state.has_any(("Push Broom", "Hand Vacuum"), p)
        if tier >= 2:
            ok = ok and state.has("Ball Vacuum", p) and state.has(skill_item("Big Pockets"), p, 2)
        if tier >= 3:
            ok = ok and state.has("Hand Vacuum", p) and state.has("Charging Station", p) \
                 and state.has("Robot Vacuum", p, min(2, self.robot_count))
        return ok

    @staticmethod
    def _tier_for_balls(n: int) -> int:
        if n > PIT_CUMULATIVE[6]:
            return 3
        if n > PIT_CUMULATIVE[4]:
            return 2
        if n > PIT_CUMULATIVE[3]:
            return 1
        return 0

    @property
    def starter_items(self) -> List[str]:
        names = {sk["id"]: sk["name"] for sk in SKILLS}
        return [skill_item(names[i]) for i in STARTER_SKILLS]

    def _pit_rule(self, i: int) -> Callable[[CollectionState], bool]:
        need = PIT_CUMULATIVE[i]
        tier = {4: 1, 5: 2, 6: 2, 7: 3}.get(i, 0)
        starters = self.starter_items
        return lambda state: state.has_from_list(starters, self.player, 3) and self.reachable_balls(state) >= need \
            and self._tier(state, tier)

    def _money_rule(self, name: str) -> Callable[[CollectionState], bool]:
        need = self.money_needed[name]
        return lambda state: self.reachable_balls(state) >= need

    def create_regions(self) -> None:
        p = self.player
        desk = Region("Desk", p, self.multiworld)
        self.multiworld.regions.append(desk)
        regions = {}
        for _, disp, _, _ in ROOMS:
            reg = Region(disp, p, self.multiworld)
            self.multiworld.regions.append(reg)
            regions[disp] = reg
            desk.connect(reg, f"Desk -> {disp}", self._room_access(disp))
        late = Region("Late Game", p, self.multiworld)
        self.multiworld.regions.append(late)
        desk.connect(late, "Desk -> Late Game",
                     lambda s: all(self._room_access(r[1])(s) for r in ROOMS if r[1] in self.kept_rooms))
        self.regions_by_name = regions

        def add(region: Region, name: str) -> PlayroomsLocation:
            loc = PlayroomsLocation(p, name, location_table[name].id, region)
            region.locations.append(loc)
            return loc

        for _, disp, _, _ in ROOMS:
            if disp not in self.kept_rooms:
                continue
            for pct in self.room_steps:
                add(regions[disp], room_pct_name(disp, pct))
        for name, d in location_table.items():
            if d.kind == "room" or not self._location_enabled(name):
                continue
            region = desk if d.room is None and d.kind not in ("find", "sparrow") else \
                regions.get(d.room, late if d.kind in ("find", "sparrow") else desk)
            loc = add(region, name)
            if d.kind in ("scare", "jumpscare") and self.options.scare_items == self.options.scare_items.option_filler_only:
                loc.progress_type = LocationProgressType.EXCLUDED

        goal = PlayroomsLocation(p, "Goal", None, desk)
        desk.locations.append(goal)
        goal.place_locked_item(PlayroomsItem("Victory", IC.progression, None, p))

    def create_item(self, name: str) -> Item:
        return PlayroomsItem(name, classification(name), item_table[name].id, self.player)

    def create_items(self) -> None:
        pool: List[Item] = []
        for _, name, _, _ in KEY_BOARD:
            if name not in self.cut_keys:
                pool.append(self.create_item(self.key_item(name)))
        if self.options.flashlight == self.options.flashlight.option_randomized:
            pool.append(self.create_item("Flashlight"))
        else:
            self.multiworld.push_precollected(self.create_item("Flashlight"))
        for name in ("Push Broom", "Hand Vacuum", "Scanner", "Coffee Machine", "Fruit Basket", "Sprint", "Crouch"):
            pool.append(self.create_item(name))
        ballie = self.create_item(BALLIE)
        if not self.options.ballie_required:
            ballie.classification = IC.filler
        pool.append(ballie)
        if self.options.goal == self.options.goal.option_rainbow_hunt:
            pool.append(self.create_item(RAINBOW_SCANNER))
        if self.hotel_locks:
            pool += [self.create_item(hotel_key_item(num)) for _, num, _ in HOTEL_ROOMS]
        if self.school_locks:
            pool += [self.create_item(school_key_item(name)) for _, name, _ in SCHOOL_CLASSROOMS]
        for _, _, areas in self.area_locked_rooms():
            pool += [self.create_item(item) for item, _, _, _ in areas]
        pool += [self.create_item("Ball Vacuum") for _ in range(self.options.ball_vacuum_count.value)]
        pool += [self.create_item("Charging Station") for _ in range(self.options.charging_station_count.value)]
        pool += [self.create_item("Robot Vacuum") for _ in range(self.robot_count)]
        starters = set(self.starter_items) if self.options.start_with_hand_upgrades else set()
        if self.options.start_with_vacuum_collect:
            starters.add(skill_item("Vacuum Collect"))
        for name in sorted(starters):
            self.multiworld.push_precollected(self.create_item(name))
        for s in SKILLS:
            if not self.robot_count and CATEGORY_TOOL.get(s["category"]) == "Robot Vacuum":
                continue
            if s["id"] in self.vanilla_skills:
                continue
            copies = len(s["levels"]) - (1 if skill_item(s["name"]) in starters else 0)
            pool += [self.create_item(skill_item(s["name"])) for _ in range(copies)]
        for gid, room, _ in VENTS:
            if room in self.kept_rooms:
                pool.append(self.create_item(fixture_name("Ball Vent", gid, room)))
        for gid, room, _ in CLOCKS:
            if room in self.kept_rooms:
                pool.append(self.create_item(fixture_name("Day Clock", gid, room)))
        for gid, name, room in FINDS:
            if (room in self.kept_rooms) if room else not self.cut_keys:
                pool.append(self.create_item(name))

        if self.options.randomize_colors:
            pool += [self.create_item(name) for name in COLOR_ITEMS]
        if self.options.randomize_letters:
            pool += [self.create_item(name) for name in LETTER_ITEMS]

        slots = len(self.multiworld.get_unfilled_locations(self.player))
        if len(pool) > slots:
            drop = len(pool) - slots
            pool.sort(key=lambda i: (3 if i.name in (BALLIE, RAINBOW_SCANNER, *COLOR_ITEMS, *LETTER_ITEMS) else {IC.filler: 0, IC.useful: 1}.get(i.classification, 2),
                                     self.random.random()))
            if pool[drop - 1].classification & IC.progression:
                raise OptionError("Playrooms: not enough locations for the item pool; lower room_percent_step.")
            pool = pool[drop:]
        while len(pool) < slots:
            pool.append(self.create_item(self.get_filler_item_name()))
        self.multiworld.itempool += pool

    def get_filler_item_name(self) -> str:
        o = self.options
        traps = {"Lights Out Trap": o.lights_out_trap_weight.value,
                 "Butterfingers Trap": o.butterfingers_trap_weight.value,
                 SCARE_TRAP: 0 if o.game_mode == o.game_mode.option_cozy else o.scare_trap_weight.value,
                 SUSANNE_TRAP: o.susanne_trap_weight.value,
                 WEEPING_PUPPET_TRAP: o.weeping_puppet_trap_weight.value}
        if any(traps.values()) and self.random.randint(1, 100) <= o.trap_percentage.value:
            return self.random.choices(list(traps), list(traps.values()))[0]
        weights = {"Cash Bundle": self.options.cash_weight.value,
                   "Bonus Balls": self.options.bonus_balls_weight.value,
                   "Coffee Break": self.options.buff_weight.value / 2,
                   "Fruit Snack": self.options.buff_weight.value / 2,
                   "Ball Pick Up": self.options.ball_pick_up_weight.value}
        if not any(weights.values()):
            return "Cash Bundle"
        return self.random.choices(list(weights), list(weights.values()))[0]

    def set_rules(self) -> None:
        p = self.player
        mw = self.multiworld
        def set_(name: str, rule: Callable[[CollectionState], bool]) -> None:
            loc = mw.get_location(name, p)
            old = loc.access_rule
            loc.access_rule = lambda s, a=old, b=rule: a(s) and b(s)

        easy = self.options.logic_difficulty == self.options.logic_difficulty.option_easy
        for _, disp, _, _ in ROOMS:
            if disp not in self.kept_rooms:
                continue
            for pct in self.room_steps:
                if easy and pct > 50 and (disp in BIG_ROOMS or disp == "Hotel"):
                    tools = ("Push Broom", "Hand Vacuum")
                    if disp == "Hotel":
                        set_(room_pct_name(disp, pct),
                             lambda s, t=tools: s.has_any(t, p) and s.has("Ball Vacuum", p))
                    else:
                        set_(room_pct_name(disp, pct), lambda s, t=tools: s.has_any(t, p))
            room_vents = tuple(fixture_name("Ball Vent", gid, r) for gid, r, _ in VENTS if r == disp)
            if room_vents and 100 in self.room_steps:
                loc = mw.get_location(room_pct_name(disp, 100), p)
                old = loc.access_rule
                loc.access_rule = lambda s, a=old, v=room_vents: a(s) and s.has_all(v, p)
            if disp in self._area_rooms:
                total_balls, areas = self._area_rooms[disp]
                for pct in self.room_steps:
                    need = -(-total_balls * pct // 100)
                    set_(room_pct_name(disp, pct),
                         lambda s, n=need, d=disp, t=total_balls, a=areas: self.area_balls(d, t, a, s) >= n)
            if disp == "School" and self.school_locks:
                for pct in self.room_steps:
                    need = -(-SCHOOL_TOTAL_BALLS * pct // 100)
                    set_(room_pct_name(disp, pct), lambda s, n=need: self.school_balls(s) >= n)
            if disp == "Hotel" and self.hotel_locks:
                for pct in self.room_steps:
                    need = -(-HOTEL_TOTAL_BALLS * pct // 100)
                    set_(room_pct_name(disp, pct), lambda s, n=need: self.hotel_balls(s) >= n)
            if disp == "Hotel":
                for pct in self.room_steps:
                    if pct > HOTEL_CROUCH_FREE_PCT:
                        loc = mw.get_location(room_pct_name(disp, pct), p)
                        old = loc.access_rule
                        loc.access_rule = lambda s, a=old: a(s) and s.has("Crouch", p)
            if disp == "Backroom":
                for pct in self.room_steps:
                    if pct > CROUCH_FREE_PCT:
                        loc = mw.get_location(room_pct_name(disp, pct), p)
                        old = loc.access_rule
                        loc.access_rule = lambda s, a=old: a(s) and s.has("Crouch", p)

        for i in range(self.kept_pits):
            set_(pit_location(i), self._pit_rule(i))

        def pit_full(gid: str) -> Callable[[CollectionState], bool]:
            return self._pit_rule(PIT_INDEX[gid])

        chains = []

        for s in SKILLS:
            cat_tool = CATEGORY_TOOL.get(s["category"])
            cat_pit = CATEGORY_PIT.get(s["category"])
            for lv, (_, gate) in enumerate(s["levels"], 1):
                name = f"Skills: {s['name']} Level {lv}"
                if not self._location_enabled(name):
                    continue
                reqs = []
                if cat_tool and cat_tool != "@any_vent":
                    reqs.append(cat_tool)
                set_(name, lambda st, r=reqs: st.has_all(r, p))
                if cat_tool == "@any_vent":
                    set_(name, lambda st: st.has_any(ALL_VENTS, p))
                if cat_pit:
                    set_(name, pit_full(cat_pit))
                for pre_id, pre_lv in s["prereq"]:
                    pre_name = next(x["name"] for x in SKILLS if x["id"] == pre_id)
                    set_(name, lambda st, it=skill_item(pre_name), c=pre_lv: st.has(it, p, c))
                if lv > 1:
                    chains.append((f"Skills: {s['name']} Level {lv - 1}", name))

        for gid, item, prices, gates, req_item, pit_from in SHOP:
            for n in range(1, len(prices) + 1):
                name = f"Shop: {item}" if len(prices) == 1 else f"Shop: {item} #{n}"
                if not self._location_enabled(name):
                    continue
                reqs = [self.room_gate(gates[n - 1])] if gates[n - 1] and gates[n - 1] not in self.cut_keys else []
                if req_item:
                    reqs.append(req_item)
                set_(name, lambda st, r=reqs: st.has_all(r, p))
                if pit_from and n - 1 >= pit_from[0]:
                    set_(name, pit_full(pit_from[1]))
                if n > 1:
                    chains.append((f"Shop: {item} #{n - 1}", name))


        for name in [f"Find {n}" for _, n, r in FINDS if r is None] + \
                    [f"Find Sparrow {g[-2:]}" for g, r in SPARROWS if r is None]:
            if self._location_enabled(name):
                set_(name, lambda st, k=[self.key_item(x) for x in UNPLACED_ROOM_KEYS]: st.has_all(k, p))

        if self.hotel_locks:
            for key, num, _ in HOTEL_ROOMS:
                name = hotel_clean_location(num)
                if key == HOTEL_TV_ROOM:
                    set_(name, lambda s, k=hotel_key_item(num): s.has_all((k, "Crouch"), p))
                else:
                    set_(name, lambda s, k=hotel_key_item(num): s.has(k, p))

        if self.school_locks:
            for _, name, _ in SCHOOL_CLASSROOMS:
                set_(school_clean_location(name), lambda s, k=school_key_item(name): s.has(k, p))

        for name in CROUCH_FINDS:
            if self._location_enabled(name):
                set_(name, lambda st: st.has("Crouch", p))
        if self.hotel_locks and self._location_enabled("Find Television"):
            tv_key = hotel_key_item(next(num for key, num, _ in HOTEL_ROOMS if key == HOTEL_TV_ROOM))
            set_("Find Television", lambda st: st.has(tv_key, p))

        if self.pool_lock and self._location_enabled("Find Armchair"):
            set_("Find Armchair", lambda st: st.has(UPPER_HALLWAY_UNLOCK, p))

        if self.area_lock("Waiting Area") and self._location_enabled("Find Sparrow 16"):
            set_("Find Sparrow 16", lambda st: st.has(WAITING_LEFT_UNLOCK, p))

        if self.area_lock("Waiting Area"):
            for name in ("Find Sparrow 03", "Find Gramophone"):
                if name in location_table and self._location_enabled(name):
                    set_(name, lambda st: st.has(WAITING_CENTRE_UNLOCK, p))

        if self.area_lock("Waiting Area") and "Find Bookshelf" in location_table and self._location_enabled("Find Bookshelf"):
            set_("Find Bookshelf", lambda st: st.has(WAITING_RIGHT_UNLOCK, p))

        if self.area_lock("Backroom"):
            vent, door1 = (BACKROOM_VENT_UNLOCK,), (BACKROOM_DOOR1_UNLOCK,)
            fixtures = ["Unlock " + fixture_name(kind, gid, room) for kind, rows in (("Ball Vent", VENTS), ("Day Clock", CLOCKS))
                        for gid, room, _ in rows if room == "Backroom"]
            needs_by_name = {name: vent for name in ["Find Coffee Table", "Find Sparrow 10"] + fixtures}
            needs_by_name.update({name: door1 for name in ("Find Three-Seat Couch", "Find Sparrow 11")})
            needs_by_name["Find Sparrow 18"] = door1 + (BACKROOM_DOOR2_UNLOCK,)
            for name, needs in needs_by_name.items():
                if name in location_table and self._location_enabled(name):
                    set_(name, lambda st, k=needs: st.has_all(k, p))

        if self.area_lock("Office"):
            front = (OFFICE_FRONT_UNLOCK,)
            elevator = (OFFICE_FRONT_UNLOCK, OFFICE_ELEVATOR_UNLOCK)
            for name, needs in (("Find Feeding Bowl", front), ("Find Desk Plant", front),
                                ("Find Sparrow 07", front), ("Find Sparrow 08", front),
                                ("Find Lexi the cat", elevator), ("Pet Lexi the cat", elevator),
                                ("Find Tall Plant", elevator)):
                if name in location_table and self._location_enabled(name):
                    set_(name, lambda st, k=needs: st.has_all(k, p))

        if self._location_enabled(ROBO_RAVE):
            set_(ROBO_RAVE, lambda st: st.has("Robot Vacuum", p, ROBO_RAVE_ROBOTS))

        if self.pool_lock and self._location_enabled("Find Telescope"):
            set_("Find Telescope", lambda st: st.has(LEFT_POOL_UNLOCK, p))

        if self.hotel_locks:
            for item, key in self.hotel_items.items():
                if self._location_enabled(HOTEL_ITEMS[item]):
                    set_(HOTEL_ITEMS[item], lambda st, k=hotel_key_item(HOTEL_NUMBERS[key]): st.has(k, p))

        for name, gid in PIT_SPARROWS.items():
            if self._location_enabled(name):
                set_(name, pit_full(gid))
        if self.school_locks:
            for name, room in CLASSROOM_SPARROWS.items():
                if self._location_enabled(name):
                    set_(name, lambda st, k=school_key_item(room): st.has(k, p))

        for cid, (room, needs) in SCARE_AREAS.items():
            if self.area_lock(room) and self._location_enabled(CUE_NAMES[cid]):
                set_(CUE_NAMES[cid], lambda st, k=needs: st.has_all(k, p))
        scare_any = {}
        if self.hotel_locks:
            scare_any.update({cid: [hotel_key_item(n) for n in nums] for cid, nums in SCARE_HOTEL_ROOMS.items()})
            scare_any[SCARE_ANY_HOTEL_ROOM] = [hotel_key_item(n) for _, n, _ in HOTEL_ROOMS]
        if self.school_locks:
            scare_any.update({cid: [school_key_item(c) for c in rooms] for cid, rooms in SCARE_CLASSROOMS.items()})
        if self.area_lock("Waiting Area"):
            hallways = [WAITING_LEFT_UNLOCK, WAITING_CENTRE_UNLOCK, WAITING_RIGHT_UNLOCK]
            scare_any.update({cid: hallways for cid in SCARE_ANY_WAITING_HALLWAY})
        for cid, door in SCARE_OPEN_DOOR.items():
            scare_any[cid] = [self.key_item(ROOM_BY_NAME[door][3])]
        for cid, needs in scare_any.items():
            if self._location_enabled(CUE_NAMES[cid]):
                set_(CUE_NAMES[cid], lambda st, k=tuple(needs): st.has_any(k, p))

        for cid, name, i in PIT_WATCHERS:
            if self._location_enabled(f"Scare: {name}"):
                set_(f"Scare: {name}", self._pit_rule(i))

        for name in self.money_needed:
            set_(name, self._money_rule(name))

        enabled = {loc.name for loc in mw.get_locations(p)}
        for prev, nxt in chains:
            if prev not in enabled or nxt not in enabled:
                continue
            set_(nxt, mw.get_location(prev, p).access_rule)

        rainbow_locs = []
        if self.options.goal == self.options.goal.option_rainbow_hunt:
            for _, disp, _, _ in ROOMS:
                name = rainbow_location(disp)
                if name not in enabled:
                    continue
                if disp in ("Backroom", "Hotel"):
                    set_(name, lambda s: s.has("Crouch", p))
                gid = ROOM_BY_NAME[disp][0]
                section_item = self.rainbow_sections.get(gid, ("open", None))[1]
                if section_item:
                    needs = section_item if isinstance(section_item, tuple) else (section_item,)
                    set_(name, lambda s, k=needs: s.has_all(k, p))
                if disp in RAINBOW_SCANNER_ROOMS:
                    set_(name, lambda s: s.has_all(("Scanner", RAINBOW_SCANNER), p))
                rainbow_locs.append(mw.get_location(name, p))

        goal = self.options.goal
        if goal == goal.option_rainbow_hunt:
            need_rainbows = self.options.rainbow_balls_required.value
            goal_rule = lambda s: sum(1 for loc in rainbow_locs if loc.can_reach(s)) >= need_rainbows
        elif goal in (goal.option_final_pit, goal.option_all_pits):
            goal_rule = self._pit_rule(len(PITS) - 1)
        elif goal == goal.option_pit_count:
            goal_rule = self._pit_rule(self.options.pits_required.value - 1)
        else:
            need = math.ceil(TOTAL_BALLS * self.options.ball_percentage.value / 100)
            tier = self._tier_for_balls(need)
            goal_rule = lambda s: self.reachable_balls(s) >= need and self._tier(s, tier)
        if self.options.ballie_required:
            base_rule = goal_rule
            goal_rule = lambda s: s.has(BALLIE, p) and base_rule(s)
        set_("Goal", goal_rule)
        mw.completion_condition[p] = lambda s: s.has("Victory", p)

    def write_spoiler(self, spoiler_handle) -> None:
        name = self.multiworld.get_player_name(self.player)
        if self.hotel_items:
            spoiler_handle.write(f"\n\nPlayrooms hotel rooms ({name}):\n")
            for item, key in self.hotel_items.items():
                spoiler_handle.write(f"    {HOTEL_ITEMS[item][5:]}: Hotel Room {HOTEL_NUMBERS[key]}\n")
        if self.entrances:
            spoiler_handle.write(f"\n\nPlayrooms entrances ({name}):\n")
            for door, room in self.entrances.items():
                spoiler_handle.write(f"    The Playroom's {door} door -> {room}\n")

    def fill_slot_data(self) -> Dict[str, Any]:
        enabled = {loc.name for loc in self.multiworld.get_locations(self.player) if loc.address is not None}
        stat = {room: next(gid for gid, name, _, _ in KEY_BOARD if name == key) for _, room, _, key in ROOMS if key}
        return {
            **self.options.as_dict("goal", "pits_required", "ball_percentage", "room_percent_step",
                                   "logic_difficulty", "flashlight", "sparrowsanity", "scaresanity", "scare_items", "scare_frequency", "buff_duration_mode", "buff_duration", "skill_progression", "price_scale", "game_mode",
                                   "death_link", "randomize_colors", "randomize_letters"),
            "goal_balls": math.ceil(TOTAL_BALLS * self.options.ball_percentage.value / 100),
            "room_steps": self.room_steps,
            "kept_rooms": sorted(self.kept_rooms),
            "hotel_items": self.hotel_items,
            "entrances": self.entrances,
            "room_gates": {stat[room]: stat[door] for door, room in self.entrances.items()},
            "cut_gates": sorted(gid for gid, name, _, _ in KEY_BOARD if name in self.cut_keys),
            "price_multiplier": self.price_multiplier,
            "skill_room_gates": False,
            "vanilla_skills": self.vanilla_skills,
            "ball_palette": self.palette,
            "ball_palette_name": self.palette_name,
            "robot_names": self.robot_names,
            "equipment_colors": self.equipment_colors,
            "photosensitive_mode": bool(self.options.photosensitive_mode),
            "ballie_required": bool(self.options.ballie_required),
            "rainbow_balls_required": self.options.rainbow_balls_required.value,
            "rainbow_sections": {gid: sec for gid, (sec, _) in self.rainbow_sections.items()},
            "hotel_room_locks": self.hotel_locks,
            "school_classroom_locks": self.school_locks,
            "left_pool_lock": self.pool_lock,
            "area_locks": [ref for _, _, areas in self.area_locked_rooms() for _, ref, _, _ in areas],
            "locations": {location_table[n].game_ref: location_table[n].id for n in sorted(enabled)},
            "items": {str(d.id): d.game_ref for d in item_table.values()},
        }
