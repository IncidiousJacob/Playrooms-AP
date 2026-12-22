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


class TestBuffSkillsVanilla(PlayroomsTestBase):
    options = {"buff_duration_mode": "seconds"}

    def test_buff_skills_not_randomized(self) -> None:
        names = {loc.name for loc in self.multiworld.get_locations(self.player)}
        self.assertFalse(any("Coffee Strong Brew" in n or "Fruit Fresh Picked" in n for n in names))
        items = {i.name for i in self.multiworld.itempool if i.player == self.player}
        self.assertNotIn("Progressive Coffee Strong Brew", items)
        self.assertNotIn("Progressive Fruit Fresh Picked", items)


class TestBuffSkillsRandomized(PlayroomsTestBase):
    options = {"buff_duration_mode": "skills"}

    def test_buff_skills_randomized(self) -> None:
        items = [i.name for i in self.multiworld.itempool if i.player == self.player]
        self.assertEqual(items.count("Progressive Coffee Strong Brew"), 5)
        self.assertEqual(items.count("Progressive Fruit Fresh Picked"), 5)


class TestEarlySparrows(PlayroomsTestBase):
    options = {"sparrowsanity": True}

    def test_sparrows_reachable_from_start(self) -> None:
        state = self.multiworld.get_all_state(False)
        state = type(state)(self.multiworld)
        for name in ("Find Sparrow 04", "Find Sparrow 13"):
            self.assertTrue(self.multiworld.get_location(name, self.player).can_reach(state), name)


class TestBackroomCrouch(PlayroomsTestBase):
    options = {"goal": "all_pits"}

    def test_backroom_90_needs_crouch(self) -> None:
        if "Backroom" not in self.world.kept_rooms:
            return
        self.collect_all_but(["Crouch"])
        self.assertFalse(self.can_reach_location("Backroom 90% Collected"))
        self.assertTrue(self.can_reach_location("Backroom 80% Collected"))


class TestRoomTimeCopies(PlayroomsTestBase):
    options = {"goal": "all_pits"}

    def test_rooms_need_longer_days_and_slow_blackout(self) -> None:
        copies = self.world.room_time_copies
        order = list(copies)
        self.assertEqual(copies[order[0]], 1)
        self.assertEqual([copies[r] for r in order], [min(i + 1, 5) for i in range(len(order))])
        self.collect_all_but(["Progressive Longer Days"])
        self.assertFalse(self.can_reach_region(order[0]))


class TestBallHunt(PlayroomsTestBase):
    options = {"goal": "ball_hunt", "rainbow_balls_required": 5}

    def test_rainbow_locations(self) -> None:
        names = {loc.name for loc in self.multiworld.get_locations(self.player)}
        rainbows = sorted(n for n in names if n.endswith(" Rainbow Ball"))
        self.assertEqual(len(rainbows), 7)
        self.assertEqual(len(self.world.kept_rooms), 7)

    def test_backroom_rainbow_needs_crouch(self) -> None:
        self.collect_all_but(["Crouch"])
        self.assertFalse(self.can_reach_location("Backroom Rainbow Ball"))
        self.assertTrue(self.can_reach_location("Playroom Rainbow Ball"))

    def test_goal_needs_enough_rainbows(self) -> None:
        self.collect_all_but(["Ballie"])
        self.assertFalse(self.can_reach_location("Goal"))
        self.collect_by_name(["Ballie"])
        self.assertTrue(self.can_reach_location("Goal"))


class TestBallHuntNoBallie(PlayroomsTestBase):
    options = {"goal": "ball_hunt", "rainbow_balls_required": 7, "ballie_required": False}

    def test_goal_without_ballie(self) -> None:
        self.collect_all_but(["Ballie"])
        self.assertTrue(self.can_reach_location("Goal"))


class TestNoRainbowsOutsideBallHunt(PlayroomsTestBase):
    options = {"goal": "all_pits"}

    def test_no_rainbow_locations(self) -> None:
        names = {loc.name for loc in self.multiworld.get_locations(self.player)}
        self.assertFalse(any(n.endswith(" Rainbow Ball") for n in names))


class TestRainbowScanner(PlayroomsTestBase):
    options = {"goal": "ball_hunt", "rainbow_balls_required": 7}

    def test_item_in_pool(self) -> None:
        names = [i.name for i in self.multiworld.itempool if i.player == self.player]
        self.assertEqual(names.count("Rainbow Scanner Mod"), 1)

    def test_rooms_needing_the_mod(self) -> None:
        self.collect_all_but(["Rainbow Scanner Mod"])
        for room in ("Backroom", "Poolroom", "Office", "School", "Hotel"):
            self.assertFalse(self.can_reach_location(f"{room} Rainbow Ball"), room)
        for room in ("Playroom", "Waiting Area"):
            self.assertTrue(self.can_reach_location(f"{room} Rainbow Ball"), room)
        self.collect_by_name(["Rainbow Scanner Mod"])
        self.assertTrue(self.can_reach_location("Hotel Rainbow Ball"))


class TestNoRainbowScannerOutsideBallHunt(PlayroomsTestBase):
    options = {"goal": "final_pit"}

    def test_item_not_in_pool(self) -> None:
        names = [i.name for i in self.multiworld.itempool if i.player == self.player]
        self.assertNotIn("Rainbow Scanner Mod", names)


class TestRoomVentsFor100(PlayroomsTestBase):
    options = {"goal": "all_pits", "room_percent_step": 25}

    def test_hotel_100_needs_all_vents(self) -> None:
        vents = ["Ball Vent (Hotel 1)", "Ball Vent (Hotel 2)", "Ball Vent (Hotel 3)", "Ball Vent (Hotel 4)"]
        self.collect_all_but(vents)
        self.assertFalse(self.can_reach_location("Hotel 100% Collected"))
        self.assertTrue(self.can_reach_location("Hotel 75% Collected"))
        self.collect_by_name(vents[:3])
        self.assertFalse(self.can_reach_location("Hotel 100% Collected"))
        self.collect_by_name(vents[3:])
        self.assertTrue(self.can_reach_location("Hotel 100% Collected"))

    def test_playroom_has_no_vents(self) -> None:
        self.collect_all_but([n for n in self.world.item_name_to_id if n.startswith("Ball Vent")])
        self.assertTrue(self.can_reach_location("Playroom 100% Collected"))


class TestHotelCrouch(PlayroomsTestBase):
    options = {"goal": "ball_hunt", "room_percent_step": 5}

    def test_hotel_above_95_needs_crouch(self) -> None:
        self.collect_all_but(["Crouch"])
        self.assertTrue(self.can_reach_location("Hotel 95% Collected"))
        self.assertFalse(self.can_reach_location("Hotel 100% Collected"))
        self.assertFalse(self.can_reach_location("Hotel Rainbow Ball"))
        self.collect_by_name(["Crouch"])
        self.assertTrue(self.can_reach_location("Hotel 100% Collected"))
        self.assertTrue(self.can_reach_location("Hotel Rainbow Ball"))


class TestTelevisionCrouch(PlayroomsTestBase):
    options = {"goal": "all_pits"}

    def test_television_needs_crouch(self) -> None:
        self.collect_all_but(["Crouch"])
        self.assertFalse(self.can_reach_location("Find Television"))
        self.collect_by_name(["Crouch"])
        self.assertTrue(self.can_reach_location("Find Television"))


class TestHotelLocks(PlayroomsTestBase):
    options = {"goal": "ball_hunt", "room_percent_step": 5}

    def test_keys_and_checks(self) -> None:
        names = [i.name for i in self.multiworld.itempool if i.player == self.player]
        self.assertEqual(sum(n.startswith("Hotel Room ") and n.endswith(" Key") for n in names), 56)
        locs = {l.name for l in self.multiworld.get_locations(self.player)}
        self.assertEqual(sum(n.startswith("Hotel: Clean Room ") for n in locs), 56)

    def test_clean_room_needs_its_key(self) -> None:
        self.collect_all_but(["Hotel Room 684 Key"])
        self.assertFalse(self.can_reach_location("Hotel: Clean Room 684"))
        self.assertTrue(self.can_reach_location("Hotel: Clean Room 541"))
        self.assertFalse(self.can_reach_location("Hotel Rainbow Ball"))
        self.assertFalse(self.can_reach_location("Hotel 100% Collected"))
        self.collect_by_name(["Hotel Room 684 Key"])
        self.assertTrue(self.can_reach_location("Hotel: Clean Room 684"))
        self.assertTrue(self.can_reach_location("Hotel 100% Collected"))

    def test_tv_room(self) -> None:
        self.collect_all_but(["Crouch"])
        self.assertFalse(self.can_reach_location("Hotel: Clean Room 16"))
        self.assertFalse(self.can_reach_location("Find Television"))
        self.collect_by_name(["Crouch"])
        self.assertTrue(self.can_reach_location("Hotel: Clean Room 16"))
        self.assertTrue(self.can_reach_location("Find Television"))

    def test_hallways_only(self) -> None:
        keys = [n for n in self.world.item_name_to_id if n.startswith("Hotel Room ") and n.endswith(" Key")]
        self.collect_all_but(keys)
        self.assertTrue(self.can_reach_location("Hotel 30% Collected"))
        self.assertFalse(self.can_reach_location("Hotel 35% Collected"))


class TestHotelLocksOff(PlayroomsTestBase):
    options = {"hotel_room_locks": False}

    def test_no_keys(self) -> None:
        names = [i.name for i in self.multiworld.itempool if i.player == self.player]
        self.assertFalse(any(n.startswith("Hotel Room ") for n in names))
