from typing import Any, Callable, Dict, List

from BaseClasses import CollectionState, Item, ItemClassification as IC, Location, LocationProgressType, Region, Tutorial
from Options import OptionError
from worlds.AutoWorld import WebWorld, World

from .data import ADVENT_DOORS, CLOCKS, DECOR, GINGERBREAD, HIDDEN_DECOR, LEXI_DOOR, REPAIR_DOOR, REPAIRS, SECTIONS, SHOP, SKILLS, VENTS
from .options import ChristmasOptions, option_groups
from .palettes import PALETTES, equipment_colors, random_colors
from .tables import (BALLIE, BALLS, COLOR_ITEMS, LETTER_ITEMS, GAME, GIFT_GINGERBREAD, GINGERBREAD_ITEM, ITEM_GROUPS, ITEM_NAME_TO_ID, LOCATION_GROUPS, RAINBOW_SCANNER,
                     LOCATION_NAME_TO_ID, RESET_ITEM, STARTER_SKILLS, clean_name, clock_item, door_item, item_table,
                     location_table, MAX_RESET, pct_steps, repair_kit, skill_item, vent_item)

SCANNER_FROM = 2
RESET_QUOTA = 80
SANTA_DOOR = 24
EASY_PCT = 90
SANTA_REFS = {f"advent:{SANTA_DOOR}"} | {"decor:" + i for i, _, _, door in HIDDEN_DECOR if door == SANTA_DOOR}
ROBOT_SKILLS = {i for i, _, tool, _ in SKILLS if tool == "Robot Vacuum"}
Rule = Callable[[CollectionState], bool]


class ChristmasItem(Item):
    game = GAME


class ChristmasLocation(Location):
    game = GAME


class ChristmasWeb(WebWorld):
    theme = "ice"
    option_groups = option_groups
    tutorials = [Tutorial("Multiworld Setup Guide", "Setting up the Playrooms Christmas event for Archipelago.", "English",
                          "setup_en.md", "setup/en", ["Playrooms AP"])]


class ChristmasWorld(World):
    game = GAME
    web = ChristmasWeb()
    options_dataclass = ChristmasOptions
    options: ChristmasOptions
    item_name_to_id = ITEM_NAME_TO_ID
    location_name_to_id = LOCATION_NAME_TO_ID
    item_name_groups = ITEM_GROUPS
    location_name_groups = LOCATION_GROUPS
    origin_region_name = "Mall 0"

    def generate_early(self) -> None:
        self.hunt = self.options.goal == self.options.goal.option_rainbow_hunt
        self.santa = not self.hunt and bool(self.options.santas_house) and self.options.goal_reset.value == MAX_RESET
        self.options.santas_house.value = int(self.santa)
        self.last = self.options.goal_reset.value
        self.doors = [(n, stage) for n, stage in ADVENT_DOORS if stage <= self.last and not (self.santa and n == SANTA_DOOR)]
        self.steps = pct_steps(self.options.clean_percent_step.value)
        self.goal_steps = [s for s in self.steps if self.hunt or s <= self.options.goal_percent.value]
        self.rainbows = [(f"{title} Rainbow Ball", stage) for _, title, stage, _ in SECTIONS if stage <= self.last] if self.hunt else []
        self.rainbows_required = min(self.options.rainbow_balls_required.value, len(self.rainbows))
        o = self.options
        most = {"Ball Vacuum": o.ball_vacuum_count, "Robot Vacuum": o.robot_vacuum_count,
                "Charging Station": o.charging_station_count}
        self.copies = {name: min([sum(1 for stage, _ in copies if stage <= self.last)]
                                 + ([most[name].value] if name in most else [])) for _, name, copies in SHOP}
        if self.hunt and self.last >= SCANNER_FROM:
            self.copies["Scanner"] = max(1, self.copies["Scanner"])
        self._choose_colors()
        self._choose_prices()
        if self.copies["Hand Vacuum"]:
            if o.early_hand_vacuum == o.early_hand_vacuum.option_early:
                self.multiworld.early_items[self.player]["Hand Vacuum"] = 1
            elif o.early_hand_vacuum == o.early_hand_vacuum.option_local_early:
                self.multiworld.local_early_items[self.player]["Hand Vacuum"] = 1

    def _choose_colors(self) -> None:
        opt = self.options.ball_palette
        if opt == opt.option_vanilla:
            self.palette_name, self.palette = "vanilla", []
        elif opt == opt.option_random_colors:
            self.palette_name, self.palette = "random colors", random_colors(self.random)
        else:
            self.palette_name = self.random.choice(sorted(PALETTES)) if opt == opt.option_random_theme else opt.current_key
            self.palette = list(PALETTES[self.palette_name])
        opt = self.options.equipment_colors
        if opt == opt.option_random_colors:
            self.equipment_colors = equipment_colors(self.random)
        else:
            self.equipment_colors = list(self.palette) if opt == opt.option_match_ball_palette else []
        self.robot_names: List[str] = []
        if self.options.robot_slot_names:
            others = [self.multiworld.player_name[p] for p in self.multiworld.player_ids if p != self.player]
            self.robot_names = self.random.sample(others, min(len(others), self.copies["Robot Vacuum"]))

    @property
    def no_robots(self) -> bool:
        return self.options.robot_vacuum_count.value == 0

    def _choose_prices(self) -> None:
        priced = sorted((d.stage, d.price, n) for n, d in location_table.items()
                        if d.price and d.kind != "candy" and self._enabled(n))
        self.earned = [sum(BALLS[i] * RESET_QUOTA // 100 for i in range(s + 1)) for s in range(self.last + 1)]
        scale = self.options.price_scale.value / 100
        cost = lambda price, sc: max(1, round(price * sc))
        for s in range(self.last + 1):
            while scale > 0.01 and sum(cost(p, scale) for st, p, _ in priced if st <= s) > self.earned[s]:
                scale *= 0.98
        self.price_multiplier = scale
        self.money: Dict[str, int] = {}
        running = 0
        for _, price, name in priced:
            running += cost(price, scale)
            self.money[name] = running

    def _enabled(self, name: str) -> bool:
        d = location_table[name]
        if d.stage > self.last:
            return False
        if d.kind == "skill" and self.no_robots and d.game_ref.split(":")[1] in ROBOT_SKILLS:
            return False
        if d.kind == "rainbow" and not self.hunt:
            return False
        if d.kind == "lexi" and not LEXI_DOOR:
            return False
        if self.santa and d.game_ref in SANTA_REFS:
            return False
        if d.kind == "clean":
            pct = int(d.game_ref.split(":")[2])
            return pct in (self.goal_steps if d.stage == self.last else self.steps)
        return True

    def _tools(self, state: CollectionState, reset: int) -> bool:
        p = self.player
        if reset >= 1 and not state.has_from_list([skill_item(s) for s in STARTER_SKILLS], p, 3):
            return False
        if self.options.logic_difficulty != self.options.logic_difficulty.option_easy or reset < 3:
            return True
        if not state.has_any(("Push Broom", "Hand Vacuum"), p):
            return False
        if reset >= 4 and not (state.has("Ball Vacuum", p) and state.has(skill_item("Big Pockets"), p, 2)):
            return False
        return reset < 5 or self.no_robots or state.has_all(("Robot Vacuum", "Charging Station"), p)

    def _at(self, state: CollectionState, reset: int) -> bool:
        p = self.player
        if reset >= 2 and self.options.logic_difficulty == self.options.logic_difficulty.option_easy:
            if not (state.has("Sprint", p) and state.has(skill_item("Longer Days"), p, min(reset // 2, 3))):
                return False
        return state.has(RESET_ITEM, p, reset) and all(self._tools(state, r) for r in range(reset))

    def _money(self, state: CollectionState) -> int:
        got = 0
        for r in range(self.last + 1):
            if not self._at(state, r):
                break
            if self._tools(state, r):
                got = self.earned[r]
            else:
                got = (self.earned[r - 1] if r else 0) + BALLS[r] // 5
        return got

    def create_regions(self) -> None:
        p, mw = self.player, self.multiworld
        malls = [Region(f"Mall {r}", p, mw) for r in range(self.last + 1)]
        mw.regions += malls
        for r in range(1, self.last + 1):
            malls[r - 1].connect(malls[r], f"Reset {r}", lambda s, n=r: self._at(s, n))
        for name, d in location_table.items():
            if not self._enabled(name):
                continue
            loc = ChristmasLocation(p, name, d.id, malls[d.stage])
            if d.kind == "gingerbread" and int(d.game_ref.split(":")[1]) in GIFT_GINGERBREAD:
                loc.progress_type = LocationProgressType.EXCLUDED
            if d.kind == "clean" and int(d.game_ref.split(":")[2]) > RESET_QUOTA:
                loc.progress_type = LocationProgressType.EXCLUDED
            malls[d.stage].locations.append(loc)
        end = malls[0 if self.hunt else self.last]
        goal = ChristmasLocation(p, "Goal", None, end)
        end.locations.append(goal)
        goal.place_locked_item(ChristmasItem("Victory", IC.progression, None, p))

    def create_item(self, name: str) -> Item:
        d = item_table[name]
        return ChristmasItem(name, d.classification, d.id, self.player)

    def create_items(self) -> None:
        last = self.last
        names: List[str] = [RESET_ITEM] * last + [GINGERBREAD_ITEM] * 20
        names += [door_item(n) for n, _ in self.doors]
        for name, count in self.copies.items():
            names += [name] * count
        names += [repair_kit(n) for n in range(1, REPAIRS + 1) if self._enabled(f"Repair Station {n}")]
        names += ["Sprint"]
        if last >= 2:
            names += ["Coffee Machine", "Crouch"]
        if last >= 4:
            names += ["Fruit Basket"]
        for i, name, _, levels in SKILLS:
            if not (self.no_robots and i in ROBOT_SKILLS):
                names += [skill_item(name)] * sum(1 for stage, _ in levels if stage <= last)
        names += [vent_item(stage) for _, stage, _ in VENTS if stage <= last]
        names += [clock_item(stage) for _, stage, _ in CLOCKS if stage <= last]
        start = ["Flashlight"] if self.options.flashlight == self.options.flashlight.option_start_with else []
        if self.options.start_with_hand_upgrades:
            start += [skill_item(s) for s in STARTER_SKILLS]
        elif self.options.start_with_vacuum_collect:
            start.append(skill_item("Vacuum Collect"))
        for name in start:
            names.remove(name)
            self.multiworld.push_precollected(self.create_item(name))
        if self.hunt and last >= SCANNER_FROM:
            names.append(RAINBOW_SCANNER)
        pool = [self.create_item(n) for n in names]
        ballie = self.create_item(BALLIE)
        if not self.options.ballie_required:
            ballie.classification = IC.filler
        pool.append(ballie)
        if self.options.randomize_colors:
            pool += [self.create_item(name) for name in COLOR_ITEMS]
        if self.options.randomize_letters:
            pool += [self.create_item(name) for name in LETTER_ITEMS]
        slots = len(self.multiworld.get_unfilled_locations(self.player))
        if len(pool) > slots:
            keep = {IC.filler: 0, IC.useful: 1}
            pool.sort(key=lambda i: (3 if i.name == BALLIE or i.name in COLOR_ITEMS + LETTER_ITEMS else keep.get(i.classification, 2), self.random.random()))
            drop = len(pool) - slots
            if pool[drop - 1].classification & IC.progression:
                raise OptionError("Playrooms Christmas: not enough locations; lower clean_percent_step.")
            pool = pool[drop:]
        while len(pool) < slots:
            pool.append(self.create_item(self.get_filler_item_name()))
        spare = [i for i in pool if i.classification == IC.useful and i.name not in COLOR_ITEMS + LETTER_ITEMS]
        self.random.shuffle(spare)
        excluded = sum(loc.progress_type == LocationProgressType.EXCLUDED
                       for loc in self.multiworld.get_unfilled_locations(self.player))
        short = excluded - sum(1 for i in pool if i.classification in (IC.filler, IC.trap))
        for item in spare[:max(0, short)]:
            pool.remove(item)
            pool.append(self.create_item(self.get_filler_item_name()))
        self.multiworld.itempool += pool

    def get_filler_item_name(self) -> str:
        o = self.options
        traps = {"Lights Out Trap": o.lights_out_trap_weight.value,
                 "Butterfingers Trap": o.butterfingers_trap_weight.value, "Elf Trap": o.elf_trap_weight.value}
        if any(traps.values()) and self.random.randint(1, 100) <= o.trap_percentage.value:
            return self.random.choices(list(traps), list(traps.values()))[0]
        weights = {"Free Candy": self.options.free_candy_weight.value, "Cash Bundle": self.options.cash_weight.value,
                   "Bonus Balls": self.options.bonus_balls_weight.value,
                   "Coffee Break": self.options.buff_weight.value / 2, "Fruit Snack": self.options.buff_weight.value / 2}
        if not any(weights.values()):
            return "Free Candy"
        return self.random.choices(list(weights), list(weights.values()))[0]

    def set_rules(self) -> None:
        p, mw = self.player, self.multiworld

        def need(name: str, rule: Rule) -> None:
            if not self._enabled(name):
                return
            loc = mw.get_location(name, p)
            old = loc.access_rule
            loc.access_rule = lambda s, a=old, b=rule: a(s) and b(s)

        for r in range(self.last + 1):
            for pct in self.steps:
                need(clean_name(r, pct), self._clean_rule(r, pct))
        for n, _ in ADVENT_DOORS:
            need(f"Open Advent Door {n}", lambda s, i=door_item(n): s.has(i, p))
        for n, _, door in GINGERBREAD:
            if door:
                need(f"Find Gingerbread Man {n}", lambda s, i=door_item(door): s.has(i, p))
        for _, name, _, door in HIDDEN_DECOR:
            need(f"Find the {name}", lambda s, i=door_item(door): s.has(i, p))
        if LEXI_DOOR:
            need("Find Lexi the cat", lambda s: s.has(door_item(LEXI_DOOR), p))
        for n in range(1, REPAIRS + 1):
            need(f"Repair Station {n}", lambda s, k=repair_kit(n): s.has_all((door_item(REPAIR_DOOR), k), p))
        for i, (_, name, _) in enumerate(DECOR):
            need(f"Candy Shop: {name}", lambda s, r=i * (self.last + 1) // len(DECOR): self._at(s, r))
        for n in GIFT_GINGERBREAD:
            need(f"Find Gingerbread Man {n}", lambda s: s.has(skill_item("Gifts"), p))
        vents = [vent_item(stage) for _, stage, _ in VENTS]
        for _, name, tool, levels in SKILLS:
            for lv in range(1, len(levels) + 1):
                loc = f"Skills: {name} Level {lv}"
                if tool == "@any_vent":
                    need(loc, lambda s: s.has_any(vents, p))
                elif tool:
                    need(loc, lambda s, t=tool: s.has(t, p))
        for name, amount in self.money.items():
            need(name, lambda s, m=amount: self._money(s) >= m)
        for name, stage in self.rainbows:
            if stage >= SCANNER_FROM:
                need(name, lambda s: s.has_all(("Scanner", RAINBOW_SCANNER), p))
        if self.hunt:
            balls = [mw.get_location(name, p) for name, _ in self.rainbows]
            base = lambda s: sum(loc.can_reach(s) for loc in balls) >= self.rainbows_required
        else:
            base = self._clean_rule(self.last, self.options.goal_percent.value)
        ballie = bool(self.options.ballie_required)
        mw.get_location("Goal", p).access_rule = lambda s: (not ballie or s.has(BALLIE, p)) and base(s)
        mw.completion_condition[p] = lambda s: s.has("Victory", p)

    def _clean_rule(self, reset: int, pct: int) -> Rule:
        p = self.player
        doors = [door_item(n) for n, stage in self.doors if stage <= reset]
        hidden = doors + (["Crouch"] if reset >= 2 else [])

        def rule(state: CollectionState) -> bool:
            if pct > 20 and not self._tools(state, reset):
                return False
            return pct <= EASY_PCT or state.has_all(hidden, p)
        return rule

    def fill_slot_data(self) -> Dict[str, Any]:
        enabled = sorted(loc.name for loc in self.multiworld.get_locations(self.player) if loc.address is not None)
        return {
            **self.options.as_dict("goal", "goal_reset", "goal_percent", "logic_difficulty", "candy_price_scale", "skill_progression", "buff_duration_mode", "buff_duration", "flashlight",
                                   "game_mode", "death_link", "randomize_colors", "randomize_letters"),
            "event": "xmas2026",
            "santas_house": self.santa,
            "rainbow_balls_required": self.rainbows_required,
            "ballie_required": bool(self.options.ballie_required),
            "ball_palette": self.palette,
            "ball_palette_name": self.palette_name,
            "equipment_colors": self.equipment_colors,
            "robot_names": self.robot_names,
            "skill_costs": {i: [price for _, price in levels] for i, _, _, levels in SKILLS},
            "clean_steps": self.steps,
            "price_multiplier": self.price_multiplier,
            "locations": {location_table[n].game_ref: location_table[n].id for n in enabled},
            "items": {str(d.id): d.game_ref for d in item_table.values()},
        }
