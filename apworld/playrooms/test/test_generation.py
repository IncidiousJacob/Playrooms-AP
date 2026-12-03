from . import PlayroomsTestBase


class TestDefault(PlayroomsTestBase):
    options = {}

    def test_access_gates_rooms(self) -> None:
        room = next(r for r in sorted(self.world.kept_rooms) if r != "Playroom")
        self.collect_by_name(["Flashlight"])
        self.assertFalse(self.can_reach_region(room))
        self.collect_by_name([f"{room} Access"])
        self.assertTrue(self.can_reach_region(room))

    def test_skill_needs_tool(self) -> None:
        self.assertFalse(self.can_reach_location("Skills: Hand Vacuum Tank Size Level 1"))


class TestHardAllSparrowsStep1(PlayroomsTestBase):
    options = {"logic_difficulty": "hard", "sparrowsanity": True, "room_percent_step": 1}


class TestStep100StartFlashlight(PlayroomsTestBase):
    options = {"room_percent_step": 100, "flashlight": "start_with", "robot_vacuum_count": 0,
               "ball_vacuum_count": 1, "charging_station_count": 1}


class TestPitCount(PlayroomsTestBase):
    options = {"goal": "pit_count", "pits_required": 3}


class TestBallPercentage(PlayroomsTestBase):
    options = {"goal": "ball_percentage", "ball_percentage": 100, "price_scale": 107}


class TestCheapPrices(PlayroomsTestBase):
    options = {"price_scale": 25, "trap_percentage": 100}


class TestStartWithHandUpgrades(PlayroomsTestBase):
    options = {"start_with_hand_upgrades": True}

    def test_starters_precollected(self) -> None:
        start = {i.name for i in self.multiworld.precollected_items[self.player]}
        for name in self.world.starter_items:
            self.assertIn(name, start)


class TestSmallSeedTrimsRooms(PlayroomsTestBase):
    options = {"goal": "pit_count", "pits_required": 2}

    def test_only_needed_rooms(self) -> None:
        kept = self.world.kept_rooms
        self.assertIn("Playroom", kept)
        self.assertLess(len(kept), 7)
        names = {loc.name for loc in self.multiworld.get_locations(self.player)}
        self.assertNotIn("Ball Pit 3", " ".join(n for n in names if n.startswith("Ball Pit")))
        self.assertFalse(any(n.startswith("Key Board") for n in names))
        pool = {i.name for i in self.multiworld.itempool if i.player == self.player}
        for _, disp, _, key in __import__("worlds.playrooms.data", fromlist=["ROOMS"]).ROOMS:
            if key and disp not in kept:
                self.assertNotIn(key, pool)


class TestScaresFillerOnly(PlayroomsTestBase):
    options = {"scaresanity": "both"}

    def test_scares_are_excluded(self) -> None:
        from BaseClasses import LocationProgressType
        scares = [loc for loc in self.multiworld.get_locations(self.player)
                  if loc.name.startswith(("Scare: ", "Jumpscare: "))]
        self.assertEqual(len(scares), 95)
        for loc in scares:
            self.assertEqual(loc.progress_type, LocationProgressType.EXCLUDED, loc.name)


class TestScaresAnyItem(PlayroomsTestBase):
    options = {"scaresanity": "horror_cues", "scare_items": "any_item"}

    def test_only_cues(self) -> None:
        names = {loc.name for loc in self.multiworld.get_locations(self.player)}
        self.assertFalse(any(n.startswith("Jumpscare: ") for n in names))
        self.assertIn("Scare: Playroom Monitor Face", names)


class TestScaresCozy(PlayroomsTestBase):
    options = {"scaresanity": "both", "game_mode": "cozy"}

    def test_no_scares_in_cozy(self) -> None:
        names = {loc.name for loc in self.multiworld.get_locations(self.player)}
        self.assertFalse(any(n.startswith(("Scare: ", "Jumpscare: ")) for n in names))
