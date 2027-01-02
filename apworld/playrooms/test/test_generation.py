from BaseClasses import CollectionState
from . import PlayroomsTestBase


class TestDefault(PlayroomsTestBase):
    options = {}

    def test_access_gates_rooms(self) -> None:
        room = next(r for r in sorted(self.world.kept_rooms) if r != "Playroom")
        self.collect_by_name(["Flashlight"])
        self.assertFalse(self.can_reach_region(room))
        self.collect_by_name([f"{room} Access", "Progressive Longer Days", "Progressive Slow Blackout"])
        self.assertTrue(self.can_reach_region(room))

    def test_skill_needs_tool(self) -> None:
        self.assertFalse(self.can_reach_location("Skills: Hand Vacuum Tank Size Level 1"))


class TestHardAllSparrowsStep1(PlayroomsTestBase):
    options = {"logic_difficulty": "hard", "sparrowsanity": True, "room_percent_step": 1}


class TestStep100StartFlashlight(PlayroomsTestBase):
    options = {"room_percent_step": 100, "flashlight": "start_with", "robot_vacuum_count": 0,
               "ball_vacuum_count": 1, "charging_station_count": 1}

    def test_no_robot_skills_without_robots(self) -> None:
        self.assertFalse([l.name for l in self.multiworld.get_locations(self.player) if l.name.startswith("Skills: Robot ")])
        from ..data import SKILLS
        robot = {sk["name"] for sk in SKILLS if sk["category"] == "robot"}
        self.assertFalse([i.name for i in self.multiworld.itempool if any(n in i.name for n in robot)])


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


class TestStartWithVacuumCollect(PlayroomsTestBase):
    options = {"start_with_vacuum_collect": True}

    def test_only_vacuum_collect_is_given(self) -> None:
        name = "Progressive Vacuum Collect"
        self.assertEqual([i.name for i in self.multiworld.precollected_items[self.player]], [name])
        self.assertNotIn(name, [i.name for i in self.multiworld.itempool])
        self.assertIn("Skills: Vacuum Collect Level 1", {loc.name for loc in self.multiworld.get_locations(self.player)})


class TestStartWithVacuumCollectAndHandUpgrades(PlayroomsTestBase):
    options = {"start_with_vacuum_collect": True, "start_with_hand_upgrades": True}

    def test_given_once(self) -> None:
        start = [i.name for i in self.multiworld.precollected_items[self.player]]
        self.assertEqual(start.count("Progressive Vacuum Collect"), 1)
        self.assertEqual(len(start), 6)


class TestRandomizeColors(PlayroomsTestBase):
    options = {"randomize_colors": True}

    def test_all_colors_in_pool_as_useful(self) -> None:
        from BaseClasses import ItemClassification
        colors = [i for i in self.multiworld.itempool if i.name.endswith(" Color")]
        self.assertEqual(sorted(i.name for i in colors),
                         ["Blue Color", "Green Color", "Orange Color", "Purple Color", "Red Color", "Yellow Color"])
        self.assertTrue(all(i.classification == ItemClassification.useful for i in colors))


class TestRandomizeColorsSmallSeed(PlayroomsTestBase):
    options = {"randomize_colors": True, "goal": "pit_count", "pits_required": 1, "room_percent_step": 50}

    def test_all_colors_in_pool_as_useful(self) -> None:
        from BaseClasses import ItemClassification
        colors = [i for i in self.multiworld.itempool if i.name.endswith(" Color")]
        self.assertEqual(sorted(i.name for i in colors),
                         ["Blue Color", "Green Color", "Orange Color", "Purple Color", "Red Color", "Yellow Color"])
        self.assertTrue(all(i.classification == ItemClassification.useful for i in colors))


class TestRandomizeLetters(PlayroomsTestBase):
    options = {"randomize_letters": True}

    def test_every_letter_in_pool_as_useful(self) -> None:
        from BaseClasses import ItemClassification
        letters = [i for i in self.multiworld.itempool if i.name.startswith("Letter ")]
        self.assertEqual(sorted(i.name[-1] for i in letters), list("ABCDEFGHIJKLMNOPQRSTUVWXYZ"))
        self.assertTrue(all(i.classification == ItemClassification.useful for i in letters))


class TestRandomizeLettersSmallSeed(PlayroomsTestBase):
    options = {"randomize_letters": True, "randomize_colors": True, "goal": "pit_count", "pits_required": 1, "room_percent_step": 50}

    def test_every_letter_in_pool_as_useful(self) -> None:
        from BaseClasses import ItemClassification
        letters = [i for i in self.multiworld.itempool if i.name.startswith("Letter ")]
        self.assertEqual(sorted(i.name[-1] for i in letters), list("ABCDEFGHIJKLMNOPQRSTUVWXYZ"))
        self.assertTrue(all(i.classification == ItemClassification.useful for i in letters))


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
                  if loc.name.startswith(("Scare: ", "DeathScare: "))]
        self.assertEqual(len(scares), 94)
        for loc in scares:
            self.assertEqual(loc.progress_type, LocationProgressType.EXCLUDED, loc.name)


class TestScaresAnyItem(PlayroomsTestBase):
    options = {"scaresanity": "horror_cues", "scare_items": "any_item"}

    def test_only_cues(self) -> None:
        names = {loc.name for loc in self.multiworld.get_locations(self.player)}
        self.assertFalse(any(n.startswith("DeathScare: ") for n in names))
        self.assertIn("Scare: Playroom Monitor Face", names)

    def test_start_room_scares_can_hold_anything(self) -> None:
        from BaseClasses import LocationProgressType
        loc = self.multiworld.get_location("Scare: Cleanroom Hang", self.player)
        self.assertEqual(loc.progress_type, LocationProgressType.DEFAULT)


class TestScaresBehindLocks(PlayroomsTestBase):
    options = {"goal": "all_pits", "scaresanity": "both", "scare_items": "any_item", "hotel_room_locks": True,
               "school_classroom_locks": True}

    def test_scares_wait_for_their_unlocks(self) -> None:
        from ..data import HORROR_CUES, SCARE_AREAS, SCARE_CLASSROOMS, SCARE_HOTEL_ROOMS, hotel_key_item, school_key_item
        if len(self.world.kept_rooms) < 7:
            return
        one_of = {cid: [hotel_key_item(n) for n in nums] for cid, nums in SCARE_HOTEL_ROOMS.items()}
        one_of.update({cid: [school_key_item(c) for c in rooms] for cid, rooms in SCARE_CLASSROOMS.items()})
        one_of["playroom_waitingarea_door_peek"] = ["Waiting Area Access"]
        needs = {cid: list(items) for cid, (_, items) in SCARE_AREAS.items()}
        names = {cid: "Scare: " + name for cid, name, _ in HORROR_CUES}
        for cid, items in {**needs, **one_of}.items():
            self.multiworld.state = CollectionState(self.multiworld)
            self.collect_all_but(items)
            self.assertFalse(self.can_reach_location(names[cid]), cid)
            self.collect_by_name(items[:1] if cid in one_of else items)
            self.assertTrue(self.can_reach_location(names[cid]), cid)

    def test_broken_scare_has_no_check(self) -> None:
        names = {loc.name for loc in self.multiworld.get_locations(self.player)}
        self.assertNotIn("Scare: Waiting Area Portal Sight", names)

    def test_pit_watcher_needs_its_full_pit(self) -> None:
        self.assertFalse(self.can_reach_location("Scare: Ball Pit 1 Watcher"))
        self.collect_all_but([])
        self.assertTrue(self.can_reach_location("Scare: Ball Pit 1 Watcher"))


class TestScaresCozy(PlayroomsTestBase):
    options = {"scaresanity": "both", "game_mode": "cozy"}

    def test_no_scares_in_cozy(self) -> None:
        names = {loc.name for loc in self.multiworld.get_locations(self.player)}
        self.assertFalse(any(n.startswith(("Scare: ", "DeathScare: ")) for n in names))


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
        self.assertTrue(self.multiworld.get_location("Find Sparrow 13", self.player).can_reach(state))
        self.assertTrue(self.multiworld.get_location("Find Sparrow 04", self.player).can_reach(state))


class TestCollectableRooms(PlayroomsTestBase):
    options = {"goal": "all_pits", "sparrowsanity": True}

    def test_collectables_need_their_rooms(self) -> None:
        from ..data import FINDS, SPARROWS
        for gid, name, room in FINDS:
            self.assertIsNotNone(room, name)
        for gid, room in SPARROWS:
            self.assertIsNotNone(room, gid)

    def test_sparrow_04_sphere_1(self) -> None:
        self.assertTrue(self.multiworld.get_location("Find Sparrow 04", self.player).can_reach(
            self.multiworld.state))


class TestSparrow04StaysWithoutPit6(PlayroomsTestBase):
    options = {"goal": "pit_count", "pits_required": 3, "sparrowsanity": True}

    def test_sparrow_04_kept(self) -> None:
        names = {l.name for l in self.multiworld.get_locations(self.player)}
        self.assertIn("Find Sparrow 04", names)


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
    options = {"goal": "rainbow_hunt", "rainbow_balls_required": 5}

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
    options = {"goal": "rainbow_hunt", "rainbow_balls_required": 7, "ballie_required": False}

    def test_goal_without_ballie(self) -> None:
        self.collect_all_but(["Ballie"])
        self.assertTrue(self.can_reach_location("Goal"))


class TestNoRainbowsOutsideBallHunt(PlayroomsTestBase):
    options = {"goal": "all_pits"}

    def test_no_rainbow_locations(self) -> None:
        names = {loc.name for loc in self.multiworld.get_locations(self.player)}
        self.assertFalse(any(n.endswith(" Rainbow Ball") for n in names))


class TestRainbowScanner(PlayroomsTestBase):
    options = {"goal": "rainbow_hunt", "rainbow_balls_required": 7}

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
    options = {"goal": "rainbow_hunt", "room_percent_step": 5}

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
    options = {"goal": "rainbow_hunt", "room_percent_step": 5}

    def test_keys_and_checks(self) -> None:
        names = [i.name for i in self.multiworld.itempool if i.player == self.player]
        self.assertEqual(sum(n.startswith("Hotel Room ") and n.endswith(" Key") for n in names), 56)
        locs = {l.name for l in self.multiworld.get_locations(self.player)}
        self.assertEqual(sum(n.startswith("Hotel: Clean Room ") for n in locs), 56)

    def test_clean_room_needs_its_key(self) -> None:
        self.collect_all_but(["Hotel Room 684 Key"])
        self.assertFalse(self.can_reach_location("Hotel: Clean Room 684"))
        self.assertTrue(self.can_reach_location("Hotel: Clean Room 541"))
        sec, item = self.world.rainbow_sections["Room_Hotel"]
        self.assertEqual(self.can_reach_location("Hotel Rainbow Ball"), item != "Hotel Room 684 Key")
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


class TestSchoolLocks(PlayroomsTestBase):
    options = {"goal": "rainbow_hunt", "room_percent_step": 5}

    def test_keys_and_checks(self) -> None:
        names = [i.name for i in self.multiworld.itempool if i.player == self.player]
        for key in ("Classroom Near Entrance Key", "Classroom Near Ball Vent Key", "Projector Classroom Key"):
            self.assertEqual(names.count(key), 1)

    def test_classroom_needs_key(self) -> None:
        self.collect_all_but(["Projector Classroom Key"])
        self.assertFalse(self.can_reach_location("School: Clean Projector Classroom"))
        self.assertTrue(self.can_reach_location("School: Clean Classroom Near Entrance"))
        sec, item = self.world.rainbow_sections["Room_School"]
        self.assertEqual(self.can_reach_location("School Rainbow Ball"), item != "Projector Classroom Key")
        self.assertFalse(self.can_reach_location("School 100% Collected"))
        self.collect_by_name(["Projector Classroom Key"])
        self.assertTrue(self.can_reach_location("School: Clean Projector Classroom"))
        self.assertTrue(self.can_reach_location("School 100% Collected"))

    def test_hallways_only(self) -> None:
        self.collect_all_but(["Classroom Near Entrance Key", "Classroom Near Ball Vent Key", "Projector Classroom Key"])
        self.assertTrue(self.can_reach_location("School 65% Collected"))
        self.assertFalse(self.can_reach_location("School 70% Collected"))


class TestHotelSparrowsWithLocks(PlayroomsTestBase):
    options = {"sparrowsanity": True, "hotel_room_locks": True, "goal": "all_pits"}

    def test_hotel_items_need_their_room(self) -> None:
        from ..data import HOTEL_ITEMS, HOTEL_ROOMS, HOTEL_TV_ROOM, hotel_key_item
        if "Hotel" not in self.world.kept_rooms:
            self.assertEqual(self.world.fill_slot_data()["hotel_items"], {})
            return
        numbers = {key: num for key, num, _ in HOTEL_ROOMS}
        items = self.world.fill_slot_data()["hotel_items"]
        self.assertEqual(set(items), set(HOTEL_ITEMS))
        self.assertEqual(len(set(items.values())), 5)
        self.assertNotIn(HOTEL_TV_ROOM, items.values())
        keys = {item: hotel_key_item(numbers[room]) for item, room in items.items()}
        self.collect_all_but(list(keys.values()))
        for item in items:
            self.assertFalse(self.can_reach_location(HOTEL_ITEMS[item]), item)
        for item in items:
            self.collect_by_name([keys[item]])
            self.assertTrue(self.can_reach_location(HOTEL_ITEMS[item]), item)


class TestHotelSparrowsWithoutLocks(PlayroomsTestBase):
    options = {"sparrowsanity": True, "hotel_room_locks": False}

    def test_hotel_sparrows_kept(self) -> None:
        if "Hotel" not in self.world.kept_rooms:
            return
        names = {l.name for l in self.multiworld.get_locations(self.player)}
        self.assertIn("Find Sparrow 20", names)


class TestNoCoffeeFruitSkillChecks(PlayroomsTestBase):
    options = {"goal": "all_pits"}

    def test_coffee_fruit_skill_locations_removed(self) -> None:
        names = {l.name for l in self.multiworld.get_locations(self.player)}
        for n in names:
            for skill in ("Coffee Strong Brew", "Coffee Special Blend", "Fruit Fresh Picked", "Fruit Mixed Basket"):
                self.assertFalse(n.startswith(f"Skills: {skill} "), n)
        items = {i.name for i in self.multiworld.itempool if i.player == self.player}
        self.assertTrue(any("Coffee" in i for i in items))


class TestLeftPoolLock(PlayroomsTestBase):
    options = {"goal": "all_pits"}

    def test_telescope_and_pool_need_unlock(self) -> None:
        if "Poolroom" not in self.world.kept_rooms:
            return
        from ..data import LEFT_POOL_UNLOCK
        self.assertIn(LEFT_POOL_UNLOCK, {i.name for i in self.multiworld.itempool if i.player == self.player})
        self.assertTrue(self.world.fill_slot_data()["left_pool_lock"])
        state = self.multiworld.get_all_state(False)
        tele = self.multiworld.get_location("Find Telescope", self.player)
        self.assertTrue(tele.can_reach(state))
        state.remove(next(i for i in self.multiworld.itempool if i.player == self.player and i.name == LEFT_POOL_UNLOCK))
        self.assertFalse(tele.can_reach(state))


class TestLeftPoolPercent(PlayroomsTestBase):
    options = {"goal": "all_pits", "room_percent_step": 10}

    def test_poolroom_90_needs_left_unlock(self) -> None:
        if "Poolroom" not in self.world.kept_rooms:
            return
        from ..data import LEFT_POOL_UNLOCK
        from ..locations import room_pct_name
        state = self.multiworld.get_all_state(False)
        state.remove(next(i for i in self.multiworld.itempool if i.player == self.player and i.name == LEFT_POOL_UNLOCK))
        self.assertTrue(self.multiworld.get_location(room_pct_name("Poolroom", 80), self.player).can_reach(state))
        self.assertFalse(self.multiworld.get_location(room_pct_name("Poolroom", 90), self.player).can_reach(state))

    def test_open_poolroom_share(self) -> None:
        if "Poolroom" not in self.world.kept_rooms:
            return
        from ..data import AREA_LOCKS
        POOL_AREAS = [(i, b) for i, _, b, _ in AREA_LOCKS[0][2]]
        from ..locations import room_pct_name
        state = self.multiworld.get_all_state(False)
        for item, _ in POOL_AREAS:
            state.remove(next(i for i in self.multiworld.itempool if i.player == self.player and i.name == item))
        self.assertTrue(self.multiworld.get_location(room_pct_name("Poolroom", 40), self.player).can_reach(state))
        self.assertFalse(self.multiworld.get_location(room_pct_name("Poolroom", 50), self.player).can_reach(state))


class TestOfficeBackCubicles(PlayroomsTestBase):
    options = {"goal": "all_pits"}

    def test_office_unlock_in_pool_and_slot_data(self) -> None:
        if "Office" not in self.world.kept_rooms:
            return
        from ..data import OFFICE_BACK_UNLOCK
        self.assertIn(OFFICE_BACK_UNLOCK, {i.name for i in self.multiworld.itempool if i.player == self.player})
        self.assertIn("arealock:office_back", self.world.fill_slot_data()["area_locks"])


class TestRainbowSections(PlayroomsTestBase):
    options = {"goal": "rainbow_hunt", "hotel_room_locks": True, "school_classroom_locks": True}

    def test_sections_chosen_and_gated(self) -> None:
        from ..data import ROOM_BY_NAME
        from ..tables import rainbow_location
        sd = self.world.fill_slot_data()["rainbow_sections"]
        for disp in self.world.kept_rooms:
            gid = ROOM_BY_NAME[disp][0]
            self.assertIn(gid, sd)
            sec, item = self.world.rainbow_sections[gid]
            self.assertIn((sec, item), self.world.rainbow_section_choices(disp))
            loc = self.multiworld.get_location(rainbow_location(disp), self.player)
            state = self.multiworld.get_all_state(False)
            self.assertTrue(loc.can_reach(state))
            if item:
                first = item[0] if isinstance(item, tuple) else item
                state.remove(next(i for i in self.multiworld.itempool if i.player == self.player and i.name == first))
                self.assertFalse(loc.can_reach(state), (disp, sec))

    def test_hotel_choices_cover_rooms(self) -> None:
        choices = self.world.rainbow_section_choices("Hotel")
        self.assertEqual(choices[0], ("open", None))
        self.assertGreater(len(choices), 50)


class TestRoboRave(PlayroomsTestBase):
    options = {"goal": "all_pits"}

    def test_needs_all_robots(self) -> None:
        robots = self.get_items_by_name("Robot Vacuum")
        self.assertEqual(len(robots), 8)
        self.collect_all_but(["Robot Vacuum"])
        self.collect(robots[:7])
        self.assertFalse(self.can_reach_location("Robo Rave"))
        self.collect(robots[7])
        self.assertTrue(self.can_reach_location("Robo Rave"))
        self.assertFalse(self.world.fill_slot_data()["photosensitive_mode"])


class TestPhotosensitiveMode(PlayroomsTestBase):
    options = {"photosensitive_mode": True}

    def test_no_rave(self) -> None:
        self.assertNotIn("Robo Rave", [l.name for l in self.multiworld.get_locations(self.player)])
        slot = self.world.fill_slot_data()
        self.assertTrue(slot["photosensitive_mode"])
        self.assertNotIn("event:robo_rave", slot["locations"])


class TestRobotNames(PlayroomsTestBase):
    options = {"robot_slot_names": True}

    def test_alone_keeps_names(self) -> None:
        self.assertEqual(self.world.fill_slot_data()["robot_names"], [])

    def test_other_slots(self) -> None:
        mw, w = self.multiworld, self.world
        ids, names = type(mw).player_ids, dict(mw.player_name)
        try:
            type(mw).player_ids = property(lambda _: tuple(range(1, 13)))
            mw.player_name = {i: f"Slot{i}" for i in range(1, 13)}
            w._choose_robot_names()
        finally:
            type(mw).player_ids, mw.player_name = ids, names
        self.assertEqual(len(set(w.robot_names)), 8)
        self.assertNotIn(f"Slot{self.player}", w.robot_names)


class TestSevenRobots(PlayroomsTestBase):
    options = {"robot_vacuum_count": 7}

    def test_no_rave(self) -> None:
        self.assertNotIn("Robo Rave", [l.name for l in self.multiworld.get_locations(self.player)])


class TestLexi(PlayroomsTestBase):
    options = {"goal": "all_pits"}

    def test_lexi_needs_elevator_hallway(self) -> None:
        if "Office" not in self.world.kept_rooms:
            return
        self.collect_all_but(["Office: Elevator Hallway Unlock", "Office: Front Cubicles Unlock"])
        self.assertFalse(self.can_reach_location("Find Lexi the cat"))
        self.assertFalse(self.can_reach_location("Pet Lexi the cat"))
        self.assertFalse(self.can_reach_location("Find Tall Plant"))
        self.collect_by_name(["Office: Elevator Hallway Unlock"])
        self.assertFalse(self.can_reach_location("Find Lexi the cat"))
        self.assertTrue(self.can_reach_location("Find Desk Plant") is False)
        self.collect_by_name(["Office: Front Cubicles Unlock"])
        self.assertTrue(self.can_reach_location("Find Desk Plant"))
        self.assertTrue(self.can_reach_location("Find Lexi the cat"))
        self.assertTrue(self.can_reach_location("Pet Lexi the cat"))


class TestWaitingLeftHallway(PlayroomsTestBase):
    options = {"goal": "all_pits", "sparrowsanity": True}

    def test_sparrow_16_needs_unlock(self) -> None:
        if "Waiting Area" not in self.world.kept_rooms:
            return
        self.assertIn("arealock:waiting_left", self.world.fill_slot_data()["area_locks"])
        self.collect_all_but(["Waiting Area: Left Hallway Unlock"])
        self.assertFalse(self.can_reach_location("Find Sparrow 16"))
        self.collect_by_name(["Waiting Area: Left Hallway Unlock"])
        self.assertTrue(self.can_reach_location("Find Sparrow 16"))


class TestBackroomLocks(PlayroomsTestBase):
    options = {"goal": "all_pits", "sparrowsanity": True, "scaresanity": "both"}

    def test_backroom_locks(self) -> None:
        if "Backroom" not in self.world.kept_rooms:
            return
        from ..locations import room_pct_name
        vent, door1, door2 = ("Backroom: Vent Area Unlock", "Backroom: 1st Door Unlock", "Backroom: 2nd Door Unlock")
        self.collect_all_but([vent, door1, door2])
        for name in ("Find Coffee Table", "Find Sparrow 10", "Find Sparrow 11", "Find Sparrow 18", "Find Three-Seat Couch"):
            self.assertFalse(self.can_reach_location(name), name)
        self.assertTrue(self.can_reach_location(room_pct_name("Backroom", 20)))
        self.assertFalse(self.can_reach_location(room_pct_name("Backroom", 30)))
        self.collect_by_name([vent])
        self.assertTrue(self.can_reach_location("Find Coffee Table"))
        self.assertTrue(self.can_reach_location("Find Sparrow 10"))
        self.collect_by_name([door2])
        self.assertFalse(self.can_reach_location("Find Sparrow 18"))
        self.collect_by_name([door1])
        for name in ("Find Sparrow 11", "Find Sparrow 18", "Find Three-Seat Couch", room_pct_name("Backroom", 100)):
            self.assertTrue(self.can_reach_location(name), name)


class TestAreaLocksOff(PlayroomsTestBase):
    options = {"goal": "all_pits", "sparrowsanity": True, "scaresanity": "both", "office_locks": False,
               "poolroom_locks": False, "waiting_area_locks": False, "backroom_locks": False}

    def test_no_area_locks(self) -> None:
        from ..data import AREA_LOCKS
        items = {item for _, _, areas in AREA_LOCKS for item, _, _, _ in areas}
        self.assertFalse(items & {i.name for i in self.multiworld.itempool})
        slot = self.world.fill_slot_data()
        self.assertEqual(slot["area_locks"], [])
        self.assertFalse(slot["left_pool_lock"])
        self.collect_all_but([])
        for loc in self.multiworld.get_locations(self.player):
            self.assertTrue(loc.can_reach(self.multiworld.state), loc.name)


class TestOnlyBackroomLocks(PlayroomsTestBase):
    options = {"goal": "all_pits", "office_locks": False, "poolroom_locks": False, "waiting_area_locks": False}

    def test_only_backroom(self) -> None:
        self.assertEqual({r.split("_")[0] for r in self.world.fill_slot_data()["area_locks"]}, {"arealock:backroom"})


class TestEntranceRando(PlayroomsTestBase):
    options = {"entrance_rando": True, "goal": "all_pits"}

    def test_shop_waits_for_the_door_that_leads_there(self) -> None:
        from ..data import PLAYROOM_DOORS
        item_of = {room: name for _, name, room in PLAYROOM_DOORS}
        stat_of = {room: gid for gid, _, room in PLAYROOM_DOORS}
        door_of = {room: door for door, room in self.world.entrances.items()}
        gates = self.world.fill_slot_data()["room_gates"]
        for shop, room in (("Shop: Push Broom", "Waiting Area"), ("Shop: Ball Vacuum #1", "Backroom"),
                           ("Shop: Charging Station #1", "Poolroom"), ("Shop: Hand Vacuum", "School")):
            self.assertEqual(gates[stat_of[room]], stat_of[door_of[room]])
            rule = self.multiworld.get_location(shop, self.player)
            needed = []
            for item in item_of.values():
                state = self.multiworld.get_all_state(False)
                state.remove(self.get_item_by_name(item))
                if not rule.access_rule(state):
                    needed.append(item)
            self.assertIn(item_of[door_of[room]], needed)
            self.assertNotEqual(item_of[room], item_of[door_of[room]])

    def test_doors_shuffled(self) -> None:
        ents = self.world.entrances
        if len(ents) < 2:
            return
        self.assertTrue(all(door != room for door, room in ents.items()))
        self.assertEqual(sorted(ents), sorted(ents.values()))

    def test_door_items_replace_room_keys(self) -> None:
        from ..data import DOOR_ITEM_BY_KEY
        names = {i.name for i in self.multiworld.itempool if i.player == self.player}
        for key, door in DOOR_ITEM_BY_KEY.items():
            self.assertNotIn(key, names)

    def test_room_needs_its_door(self) -> None:
        from ..data import PLAYROOM_DOORS
        door_item = {room: name for _, name, room in PLAYROOM_DOORS}
        for door, room in self.world.entrances.items():
            self.collect_all_but([door_item[door]])
            self.assertFalse(self.can_reach_region(room))
            break


class TestSparrowNeedsItsDoor(PlayroomsTestBase):
    options = {"entrance_rando": True, "goal": "all_pits", "sparrowsanity": True}

    def test_sparrow_11(self) -> None:
        from ..data import PLAYROOM_DOORS
        item_of = {room: name for _, name, room in PLAYROOM_DOORS}
        door = self.world.door_to("Backroom")
        self.assertNotEqual(door, "Backroom")
        self.collect_all_but([item_of[door]])
        self.assertFalse(self.can_reach_location("Find Sparrow 11"))
        self.collect_by_name([item_of[door]])
        self.assertTrue(self.can_reach_location("Find Sparrow 11"))
        self.remove_by_name([item_of["Backroom"]])
        self.assertTrue(self.can_reach_location("Find Sparrow 11"))


class TestNoEntranceRando(PlayroomsTestBase):
    def test_gates_unchanged(self) -> None:
        self.assertEqual(self.world.fill_slot_data()["room_gates"], {})


class TestTrapWeightsOne(PlayroomsTestBase):
    options = {"trap_percentage": 100, "lights_out_trap_weight": 0, "butterfingers_trap_weight": 0, "scare_trap_weight": 0, "weeping_puppet_trap_weight": 0}

    def test_only_one_kind(self) -> None:
        names = {i.name for i in self.multiworld.itempool if i.name.endswith(" Trap")}
        self.assertEqual(names, {"Susanne Trap"})


class TestTrapWeightsZero(PlayroomsTestBase):
    options = {"trap_percentage": 100, "lights_out_trap_weight": 0, "butterfingers_trap_weight": 0, "scare_trap_weight": 0, "susanne_trap_weight": 0, "weeping_puppet_trap_weight": 0}

    def test_no_traps(self) -> None:
        self.assertFalse([i for i in self.multiworld.itempool if i.name.endswith(" Trap")])


class TestTrapWeightsShare(PlayroomsTestBase):
    options = {"trap_percentage": 100, "lights_out_trap_weight": 100, "butterfingers_trap_weight": 10}

    def test_share(self) -> None:
        from collections import Counter
        got = Counter(self.world.get_filler_item_name() for _ in range(3000))
        self.assertEqual(set(got), {'Lights Out Trap', 'Butterfingers Trap', 'Scare Trap', 'Susanne Trap', 'Weeping Puppet Trap'})
        self.assertGreater(got["Lights Out Trap"], 4 * got["Butterfingers Trap"])


class TestTrapWeightsCozy(PlayroomsTestBase):
    options = {"trap_percentage": 100, "game_mode": "cozy", "scare_trap_weight": 100, "lights_out_trap_weight": 0,
               "butterfingers_trap_weight": 0, "susanne_trap_weight": 0, "weeping_puppet_trap_weight": 0}

    def test_no_scare_traps(self) -> None:
        self.assertFalse([i for i in self.multiworld.itempool if i.name.endswith(" Trap")])
