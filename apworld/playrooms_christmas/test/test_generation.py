from BaseClasses import LocationProgressType

from . import ChristmasTestBase


class TestDefault(ChristmasTestBase):
    def test_resets_need_items(self) -> None:
        self.collect_all_but(["Progressive Reset", "Victory"])
        self.assertTrue(self.can_reach_region("Mall 0"))
        self.assertFalse(self.can_reach_region("Mall 1"))
        resets = self.get_items_by_name("Progressive Reset")
        self.assertEqual(len(resets), 5)
        for n, item in enumerate(resets, 1):
            self.assertBeatable(False)
            self.collect(item)
            self.assertTrue(self.can_reach_region(f"Mall {n}"))
        self.assertBeatable(True)

    def test_advent_doors(self) -> None:
        self.collect_all_but(["Advent Door 11 Unlock"])
        self.assertFalse(self.can_reach_location("Open Advent Door 11"))
        self.assertFalse(self.can_reach_location("Find Gingerbread Man 11"))
        self.assertTrue(self.can_reach_location("Open Advent Door 12"))
        self.collect_by_name(["Advent Door 11 Unlock"])
        self.assertTrue(self.can_reach_location("Find Gingerbread Man 11"))

    def test_nothing_past_the_goal(self) -> None:
        names = {loc.name for loc in self.multiworld.get_locations(self.player)}
        self.assertNotIn("Open Advent Door 13", names)
        self.assertNotIn("Reset 6: 10% Cleaned", names)
        self.assertIn("Reset 5: 80% Cleaned", names)
        self.assertNotIn("Reset 5: 90% Cleaned", names)

    def test_candy_shop(self) -> None:
        self.assertEqual(sum(name.startswith("Candy Shop: ") for name in self.world.location_names
                             if self.multiworld.regions.location_cache[self.player].get(name)), 37)

    def test_sprint_and_longer_days(self) -> None:
        self.collect_all_but(["Sprint", "Victory"])
        self.assertTrue(self.can_reach_region("Mall 1"))
        self.assertFalse(self.can_reach_region("Mall 2"))
        self.collect_by_name(["Sprint"])
        self.assertTrue(self.can_reach_region("Mall 5"))

    def test_missable_checks_hold_nothing_important(self) -> None:
        for loc in self.multiworld.get_locations(self.player):
            if "90%" in loc.name or "100%" in loc.name:
                self.assertEqual(loc.progress_type, LocationProgressType.EXCLUDED, loc.name)

    def test_twenty_gingerbread_men(self) -> None:
        self.assertEqual(len(self.get_items_by_name("Gingerbread Man")), 20)


class TestWholeMall(ChristmasTestBase):
    options = {"goal_reset": 8, "goal_percent": 95}


class TestLastUpgrades(ChristmasTestBase):
    options = {"goal_reset": 8}

    def test_reset_nine_upgrades_are_in(self) -> None:
        names = {loc.name for loc in self.multiworld.get_locations(self.player)}
        for name in ("Skills: More Valuable Balls Level 10", "Skills: Golden Balls Level 10", "Skills: Lucky Balls Level 10"):
            self.assertIn(name, names)
        self.assertEqual(sum(i.name == "Progressive Golden Balls" for i in self.multiworld.itempool), 10)
        self.assertLessEqual(max(self.world.money.values()), self.world.earned[-1])


class TestUpgradesNeedResetEight(ChristmasTestBase):
    options = {"goal_reset": 7}

    def test_left_out(self) -> None:
        names = {loc.name for loc in self.multiworld.get_locations(self.player)}
        self.assertNotIn("Skills: Golden Balls Level 1", names)


class TestStartWithVacuumCollect(ChristmasTestBase):
    options = {"start_with_vacuum_collect": True}

    def test_only_vacuum_collect_is_given(self) -> None:
        name = "Progressive Vacuum Collect"
        self.assertEqual([i.name for i in self.multiworld.precollected_items[self.player]], [name])
        self.assertNotIn(name, [i.name for i in self.multiworld.itempool])
        self.assertIn("Skills: Vacuum Collect Level 1", {loc.name for loc in self.multiworld.get_locations(self.player)})


class TestStartWithVacuumCollectAndHandUpgrades(ChristmasTestBase):
    options = {"start_with_vacuum_collect": True, "start_with_hand_upgrades": True}

    def test_given_once(self) -> None:
        start = [i.name for i in self.multiworld.precollected_items[self.player]]
        self.assertEqual(start.count("Progressive Vacuum Collect"), 1)
        self.assertEqual(len(start), 6)


class TestRandomizeColors(ChristmasTestBase):
    options = {"randomize_colors": True}

    def test_all_colors_in_pool_as_useful(self) -> None:
        from BaseClasses import ItemClassification
        colors = [i for i in self.multiworld.itempool if i.name.endswith(" Color")]
        self.assertEqual(sorted(i.name for i in colors),
                         ["Blue Color", "Green Color", "Orange Color", "Purple Color", "Red Color", "Yellow Color"])
        self.assertTrue(all(i.classification == ItemClassification.useful for i in colors))


class TestRandomizeColorsSmallSeed(ChristmasTestBase):
    options = {"randomize_colors": True, "goal_reset": 1}

    def test_all_colors_in_pool_as_useful(self) -> None:
        from BaseClasses import ItemClassification
        colors = [i for i in self.multiworld.itempool if i.name.endswith(" Color")]
        self.assertEqual(sorted(i.name for i in colors),
                         ["Blue Color", "Green Color", "Orange Color", "Purple Color", "Red Color", "Yellow Color"])
        self.assertTrue(all(i.classification == ItemClassification.useful for i in colors))


class TestRandomizeLetters(ChristmasTestBase):
    options = {"randomize_letters": True}

    def test_every_letter_in_pool_as_useful(self) -> None:
        from BaseClasses import ItemClassification
        letters = [i for i in self.multiworld.itempool if i.name.startswith("Letter ")]
        self.assertEqual(sorted(i.name[-1] for i in letters), list("ABCDEFGHIJKLMNOPQRSTUVWXYZ"))
        self.assertTrue(all(i.classification == ItemClassification.useful for i in letters))


class TestRandomizeLettersSmallSeed(ChristmasTestBase):
    options = {"randomize_letters": True, "randomize_colors": True, "goal_reset": 1}

    def test_every_letter_in_pool_as_useful(self) -> None:
        from BaseClasses import ItemClassification
        letters = [i for i in self.multiworld.itempool if i.name.startswith("Letter ")]
        self.assertEqual(sorted(i.name[-1] for i in letters), list("ABCDEFGHIJKLMNOPQRSTUVWXYZ"))
        self.assertTrue(all(i.classification == ItemClassification.useful for i in letters))


class TestRepairs(ChristmasTestBase):
    options = {"goal_reset": 6}

    def test_each_station_needs_its_kit_and_the_door(self) -> None:
        for n in range(1, 5):
            kit = f"Station Repair Kit {n}"
            for missing in (kit, "Advent Door 16 Unlock"):
                state = self.multiworld.get_all_state(False)
                state.remove(self.get_item_by_name(missing))
                self.assertFalse(state.can_reach_location(f"Repair Station {n}", self.player))
            self.assertTrue(self.multiworld.get_all_state(False).can_reach_location(f"Repair Station {n}", self.player))


class TestNoRepairsBeforeTheDoor(ChristmasTestBase):
    options = {"goal_reset": 5}

    def test_left_out(self) -> None:
        names = {loc.name for loc in self.multiworld.get_locations(self.player)}
        self.assertNotIn("Repair Station 1", names)
        self.assertFalse(any("Repair Kit" in i.name for i in self.multiworld.itempool))


class TestShortHard(ChristmasTestBase):
    options = {"goal_reset": 1, "goal_percent": 10, "logic_difficulty": "hard"}


class TestFewChecks(ChristmasTestBase):
    options = {"goal_reset": 1, "clean_percent_step": 50, "price_scale": 200}


class TestManyChecks(ChristmasTestBase):
    options = {"goal_reset": 8, "clean_percent_step": 1, "price_scale": 25}


class TestSantasHouse(ChristmasTestBase):
    options = {"goal_reset": 8, "santas_house": True}

    def test_santa(self) -> None:
        names = {loc.name for loc in self.multiworld.get_locations(self.player)}
        self.assertIn("Reset 8: 80% Cleaned", names)
        self.assertNotIn("Open Advent Door 24", names)
        self.assertNotIn("Find the Wicked gingerbread", names)
        self.assertFalse(self.get_items_by_name("Advent Door 24 Unlock"))
        self.assertIn("Find Lexi the cat", names)


class TestSantaNeedsResetEight(ChristmasTestBase):
    options = {"goal_reset": 7, "santas_house": True}

    def test_turned_off(self) -> None:
        self.assertEqual(self.world.options.goal_reset.value, 7)
        self.assertFalse(self.world.fill_slot_data()["santas_house"])


class TestStartingItems(ChristmasTestBase):
    options = {"goal_reset": 8, "flashlight": "start_with", "start_with_hand_upgrades": True, "early_hand_vacuum": "local_early"}

    def test_start(self) -> None:
        start = {i.name for i in self.multiworld.precollected_items[self.player]}
        self.assertIn("Flashlight", start)
        self.assertIn("Progressive Big Pockets", start)
        self.assertEqual(len(start), 7)
        self.assertFalse([i for i in self.multiworld.itempool if i.name == "Flashlight"])
        self.assertEqual(self.multiworld.local_early_items[self.player], {"Hand Vacuum": 1})


class TestEarlyHandVacuumShortGoal(ChristmasTestBase):
    options = {"goal_reset": 2, "early_hand_vacuum": "early"}

    def test_ignored(self) -> None:
        self.assertFalse(self.multiworld.early_items[self.player])


class TestCounts(ChristmasTestBase):
    options = {"goal_reset": 8, "ball_vacuum_count": 1, "robot_vacuum_count": 3, "charging_station_count": 2}

    def test_counts(self) -> None:
        for name, count in (("Ball Vacuum", 1), ("Robot Vacuum", 3), ("Charging Station", 2)):
            self.assertEqual(len(self.get_items_by_name(name)), count, name)


class TestNoRobots(ChristmasTestBase):
    options = {"goal_reset": 8, "robot_vacuum_count": 0}

    def test_none(self) -> None:
        names = {loc.name for loc in self.multiworld.get_locations(self.player)}
        self.assertFalse(self.get_items_by_name("Robot Vacuum"))
        self.assertNotIn("Skills: Robot Turbo Motor Level 1", names)
        self.assertNotIn("Skills: Wide Suction Level 1", names)
        self.assertFalse(self.get_items_by_name("Progressive Robot Turbo Motor"))


class TestColors(ChristmasTestBase):
    options = {"ball_palette": "ocean", "equipment_colors": "match_ball_palette", "buff_duration_mode": "skills"}

    def test_slot_data(self) -> None:
        data = self.world.fill_slot_data()
        self.assertEqual(data["ball_palette_name"], "ocean")
        self.assertEqual(data["equipment_colors"], data["ball_palette"])
        self.assertEqual(data["buff_duration_mode"], 3)


class TestBallie(ChristmasTestBase):
    def test_needed(self) -> None:
        self.collect_all_but(["Ballie", "Victory"])
        self.assertBeatable(False)
        self.collect_by_name(["Ballie"])
        self.assertBeatable(True)


class TestBallieNotNeeded(ChristmasTestBase):
    options = {"ballie_required": False}

    def test_not_needed(self) -> None:
        self.collect_all_but(["Ballie", "Victory"])
        self.assertBeatable(True)
        self.assertEqual(len(self.get_items_by_name("Ballie")), 1)


class TestRainbowHunt(ChristmasTestBase):
    options = {"goal": "rainbow_hunt", "goal_reset": 3, "rainbow_balls_required": 9, "santas_house": True}

    def test_balls(self) -> None:
        names = {loc.name for loc in self.multiworld.get_locations(self.player) if loc.name.endswith("Rainbow Ball")}
        self.assertEqual(names, {"Fountain Hall Rainbow Ball", "Concourse Rainbow Ball", "Slide Hall Rainbow Ball",
                                 "Concourse, 1st Floor Rainbow Ball"})
        self.assertEqual(self.world.fill_slot_data()["rainbow_balls_required"], 4)

    def test_scanner(self) -> None:
        self.assertEqual(len(self.get_items_by_name("Scanner")), 1)
        self.collect_all_but(["Scanner", "Victory"])
        self.assertTrue(self.can_reach_location("Concourse Rainbow Ball"))
        self.assertFalse(self.can_reach_location("Slide Hall Rainbow Ball"))
        self.assertBeatable(False)
        self.collect_by_name(["Scanner"])
        self.assertBeatable(True)


class TestRainbowHuntWholeMall(ChristmasTestBase):
    options = {"goal": "rainbow_hunt", "goal_reset": 8, "santas_house": True}

    def test_no_santa(self) -> None:
        self.assertFalse(self.world.fill_slot_data()["santas_house"])
        self.assertEqual(len(self.get_items_by_name("Rainbow Scanner Mod")), 1)


class TestNoHunt(ChristmasTestBase):
    def test_none(self) -> None:
        self.assertFalse(self.get_items_by_name("Rainbow Scanner Mod"))
        self.assertFalse([n for n in self.multiworld.regions.location_cache[self.player] if n.endswith("Rainbow Ball")])


class TestTrapWeightsOne(ChristmasTestBase):
    options = {"trap_percentage": 100, "lights_out_trap_weight": 0, "butterfingers_trap_weight": 0}

    def test_only_one_kind(self) -> None:
        names = {i.name for i in self.multiworld.itempool if i.name.endswith(" Trap")}
        self.assertEqual(names, {"Elf Trap"})


class TestTrapWeightsZero(ChristmasTestBase):
    options = {"trap_percentage": 100, "lights_out_trap_weight": 0, "butterfingers_trap_weight": 0, "elf_trap_weight": 0}

    def test_no_traps(self) -> None:
        self.assertFalse([i for i in self.multiworld.itempool if i.name.endswith(" Trap")])


class TestTrapWeightsShare(ChristmasTestBase):
    options = {"trap_percentage": 100, "lights_out_trap_weight": 100, "butterfingers_trap_weight": 10}

    def test_share(self) -> None:
        from collections import Counter
        got = Counter(self.world.get_filler_item_name() for _ in range(3000))
        self.assertEqual(set(got), {'Lights Out Trap', 'Butterfingers Trap', 'Elf Trap'})
        self.assertGreater(got["Lights Out Trap"], 4 * got["Butterfingers Trap"])
