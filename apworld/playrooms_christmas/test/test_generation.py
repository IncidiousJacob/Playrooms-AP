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
    options = {"goal_reset": 8, "goal_percent": 100}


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
