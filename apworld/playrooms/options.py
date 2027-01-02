from dataclasses import dataclass

from Options import (Choice, DeathLink, DefaultOnToggle, OptionGroup, PerGameCommonOptions, Range, Toggle)


class Goal(Choice):
    """
    What you need to do to finish.
    final_pit: fill Ball Pit 8 (80,000), the game's own ending.
    all_pits: fill all eight ball pits. (Pits fill in order, so this ends at the same moment as final_pit.)
    pit_count: fill the first X ball pits, see Pits Required.
    ball_percentage: collect X% of all balls from the rooms, see Ball Percentage.
    rainbow_hunt: one ball in each of the seven rooms is replaced by a Rainbow Ball that slowly changes colour.
               Collect the number set in Rainbow Balls Required. Each Rainbow Ball is also a check.
    """
    display_name = "Goal"
    option_final_pit = 0
    option_all_pits = 1
    option_pit_count = 2
    option_ball_percentage = 3
    option_rainbow_hunt = 4
    alias_ball_hunt = 4
    default = 0


class PitsRequired(Range):
    """Number of ball pits that must be full for the pit_count goal."""
    display_name = "Pits Required"
    range_start = 1
    range_end = 8
    default = 6


class BallPercentage(Range):
    """Percentage of all balls (272,000) that must be collected from the rooms for the ball_percentage goal."""
    display_name = "Ball Percentage"
    range_start = 1
    range_end = 100
    default = 75


class RoomPercentStep(Range):
    """
    Each room sends a check every time this percentage of its balls has been collected.
    10 = checks at 10%, 20%, ... 100% (10 per room). 100 = one check per room at 100%.
    """
    display_name = "Room Percent Step"
    range_start = 1
    range_end = 100
    default = 10


class LogicDifficulty(Choice):
    """
    easy: big ball pits and the upper half of big rooms expect collection tools.
      Ball Pit 5 (20k): Push Broom or Hand Vacuum.
      Ball Pits 6-7 (40k): additionally Ball Vacuum and 2 levels of Big Pockets.
      Ball Pit 8 (80k): additionally Hand Vacuum, 2 Robot Vacuums and a Charging Station.
      Room checks above 50% in Backroom, Poolroom, School and Office: Push Broom or Hand Vacuum.
      Hotel checks above 50%: additionally Ball Vacuum.
    hard: only enough reachable balls are required.
    """
    display_name = "Logic Difficulty"
    option_easy = 0
    option_hard = 1
    default = 0


class FlashlightMode(Choice):
    """
    start_with: you start with the Flashlight and it is not in the item pool.
    randomized: the Flashlight is in the item pool (it is only needed for the Flashlight upgrades in skills.exe).
    """
    display_name = "Flashlight"
    option_start_with = 0
    option_randomized = 1
    default = 1


class Scaresanity(Choice):
    """
    Horror events send checks the first time they happen to you.
    off: no scare locations.
    jumpscares: the DeathScare checks, for being caught by the night monster (Grip, Fall and Behind variants), the Weeping Puppet and
    Susanne (hall monitor and office). 6 locations.
    horror_cues: the smaller horror events (faces, hands, footsteps, lights going dark...) and the eight
    ball pit watchers. 88 locations.
    both: all of the above.
    Scares never happen in the cozy game mode, so this option does nothing there.
    """
    display_name = "Scaresanity"
    option_off = 0
    option_jumpscares = 1
    option_horror_cues = 2
    option_both = 3
    default = 0


class ScareFrequency(Choice):
    """
    How often the smaller scares happen. Works with Scaresanity on or off, but never in the cozy game mode.
    normal: as in the game, up to 3 a day.
    more: about twice as many, with shorter waits in between.
    many: a new one whenever you are in the right place. Ball pit watchers show up every day.
    """
    display_name = "Scare Frequency"
    option_normal = 0
    option_more = 1
    option_many = 2
    default = 0


class ScareItems(Choice):
    """
    What scare locations may hold.
    filler_only: only filler and traps. Recommended.
    any_item: anything, including items other players need to progress.
    WARNING: scares happen at random. In a full playthrough a player may see only a small part of them,
    and some may never happen at all. With any_item, important items can end up locked behind scares that
    you can't make happen, which can leave you or other players stuck for a very long time or for good.
    """
    display_name = "Scare Items"
    option_filler_only = 0
    option_any_item = 1
    default = 0


class Sparrowsanity(Toggle):
    """Finding each of the 20 sparrows sends a check."""
    display_name = "Sparrowsanity"


class BallPalette(Choice):
    """Colours of the balls (cosmetic only).
    vanilla: the game's own colours.
    random_theme: one of the themes below, picked by the randomizer.
    random_colors: completely random colours.
    Or pick a theme by name."""
    display_name = "Ball Palette"
    option_vanilla = 0
    option_random_theme = 1
    option_random_colors = 2
    option_pastel = 3
    option_neon = 4
    option_sunset = 5
    option_ocean = 6
    option_forest = 7
    option_candy = 8
    option_monochrome = 9
    option_autumn = 10
    option_galaxy = 11
    option_retro = 12
    option_rainbow = 13
    option_ice = 14
    option_fire = 15
    option_halloween = 16
    option_festive = 17
    option_earth = 18
    option_royal = 19
    option_bubblegum = 20
    option_toxic = 21
    option_vaporwave = 22
    default = 1


class HotelRoomLocks(DefaultOnToggle):
    """Locks the door of each of the Hotel's 56 rooms. Each room has a key item named after its door number
    (Hotel Room 684 Key), and a "Hotel: Clean Room 684" check for picking up every ball in it. The hallways and
    lobby only need Hotel Access. The Abstract Sculpture and the 4 Hotel sparrows are each in a hotel room picked by
    the seed, and need that room's key."""
    display_name = "Hotel Room Locks"


class EntranceRando(Toggle):
    """Shuffles where the Playroom's six side doors lead, using portals: each door opens into a different room
    than usual, and that room's door leads back to it. The big front door isn't shuffled. Each door's key is
    named after the door instead of a room (1st Door on the Right Unlock, 2nd Door on the Left Unlock and so on),
    and logic follows where each door leads. You can always leave a room the way you came in."""
    display_name = "Entrance Rando"


class SchoolClassroomLocks(DefaultOnToggle):
    """Locks the doors of the School's three classrooms. Each has a key item (Classroom Near Entrance Key,
    Classroom Near Ball Vent Key, Projector Classroom Key) and a "School: Clean ..." check for picking up every
    ball in it. The hallways only need School Access."""
    display_name = "School Classroom Locks"


class OfficeLocks(DefaultOnToggle):
    """Closes off three parts of the Office with invisible walls until their item arrives: Office: Front Cubicles
    Unlock, Office: Back Cubicles Unlock and Office: Elevator Hallway Unlock. Off: the whole Office only needs
    Office Access."""
    display_name = "Office Locks"


class PoolroomLocks(DefaultOnToggle):
    """Closes off three parts of the Poolroom with invisible walls until their item arrives: Poolroom: Left Pool
    Unlock, Poolroom: Centre Pool Unlock and Poolroom: Upper Hallway Unlock. The slides don't work until the centre
    pool opens. Off: the whole Poolroom only needs Poolroom Access."""
    display_name = "Poolroom Locks"


class WaitingAreaLocks(DefaultOnToggle):
    """Closes off three hallways of the Waiting Area with invisible walls until their item arrives: Waiting Area:
    Left Hallway Unlock, Waiting Area: Centre Hallway Unlock and Waiting Area: Right Hallway Unlock. Off: the whole
    Waiting Area only needs Waiting Area Access."""
    display_name = "Waiting Area Locks"


class BackroomLocks(DefaultOnToggle):
    """Closes off the Backroom's vent area with an invisible wall and locks its two doors until their item arrives:
    Backroom: Vent Area Unlock, Backroom: 1st Door Unlock and Backroom: 2nd Door Unlock. Off: the whole Backroom only
    needs Backroom Access."""
    display_name = "Backroom Locks"


class RainbowBallsRequired(Range):
    """Rainbow Hunt goal: how many of the seven Rainbow Balls (one per room) you need to collect."""
    display_name = "Rainbow Balls Required"
    range_start = 1
    range_end = 7
    default = 5


class BallieRequired(DefaultOnToggle):
    """Ballie, the mascot on the in-game computer, is an item and stays hidden until it is received.
    On: Ballie is a progression item and the goal is only sent once he has been received.
    Off: Ballie is a filler item and the goal does not need him."""
    display_name = "Ballie Required for Goal"


class RandomizeColors(Toggle):
    """The game starts in greyscale, and six useful items bring its colours back: Red, Orange, Yellow, Green, Blue and
    Purple. Pink comes back with Purple and brown with Orange. No check or goal needs a colour."""
    display_name = "Randomize Colors"


class RandomizeLetters(Toggle):
    """The letters A to Z are missing from the game's texts until you receive them: 26 useful items, Letter A to
    Letter Z. Numbers and symbols always show, and so do letters that are part of a picture. No check or goal needs a
    letter. Very small seeds drop some skill levels to make room."""
    display_name = "Randomize Letters"


class EquipmentColors(Choice):
    """Colours of the equipment: robot vacuums, charging stations, ball vacuums and the hand vacuum (cosmetic only).
    Every copy gets its own colour, and a seed always uses the same colours.
    vanilla: the game's own colours.
    random_colors: random colours.
    match_ball_palette: colours from the seed's ball palette (vanilla if the ball palette is vanilla)."""
    display_name = "Equipment Colors"
    option_vanilla = 0
    option_random_colors = 1
    option_match_ball_palette = 2
    default = 1


class EarlyHandVacuum(Choice):
    """Force the Hand Vacuum into the first sphere of the multiworld.
    off: placed normally.
    early: in sphere 1, in any player's world.
    local_early: in sphere 1, in your own world."""
    display_name = "Early Hand Vacuum"
    option_off = 0
    option_early = 1
    option_local_early = 2
    default = 0


class StartWithHandUpgrades(Toggle):
    """Start with level 1 of each hand upgrade: Quick Hands, Big Pockets, Quick Grab,
    Vacuum Collect, Long Arms and Ball Magnet. Those levels are removed from the item pool;
    the purchase checks for them stay in the game."""
    display_name = "Start With Hand Upgrades"


class StartWithVacuumCollect(Toggle):
    """Start with Vacuum Collect, which lets you hold the button to keep picking up balls. It is removed from the
    item pool; the purchase check for it stays in the game. Start With Hand Upgrades already includes it."""
    display_name = "Start With Vacuum Collect"


class BallVacuumCount(Range):
    """How many Ball Vacuums are placed in the item pool (vanilla: 3)."""
    display_name = "Ball Vacuum Count"
    range_start = 1
    range_end = 3
    default = 3


class RobotVacuumCount(Range):
    """How many Robot Vacuums are placed in the item pool (vanilla: 8).
    With 0 there are no robots, and the robot skills have no checks and no items."""
    display_name = "Robot Vacuum Count"
    range_start = 0
    range_end = 8
    default = 8


class ChargingStationCount(Range):
    """How many Charging Stations are placed in the item pool (vanilla: 3). Robots need at least one."""
    display_name = "Charging Station Count"
    range_start = 1
    range_end = 3
    default = 3


class PriceScale(Range):
    """
    Percentage of vanilla prices for everything bought in shop.exe, skills.exe, ball vents and wall clocks.
    Logic expects you to have collected enough balls to afford purchases. If the rooms in your seed don't
    hold enough balls to pay for everything at this scale, prices are lowered automatically until they do.
    """
    display_name = "Price Scale"
    range_start = 25
    range_end = 200
    default = 50


class TrapPercentage(Range):
    """Percentage of filler items that are replaced by traps."""
    display_name = "Trap Percentage"
    range_start = 0
    range_end = 100
    default = 10


class LightsOutTrapWeight(Range):
    """Relative weight of Lights Out Traps, which end the day and make night fall right away. 0 leaves them out. If all
    trap weights are 0 there are no traps, whatever Trap Percentage says."""
    display_name = "Lights Out Trap Weight"
    range_start = 0
    range_end = 100
    default = 50


class ButterfingersTrapWeight(Range):
    """Relative weight of Butterfingers Traps, which make you drop the balls you carry. 0 leaves them out."""
    display_name = "Butterfingers Trap Weight"
    range_start = 0
    range_end = 100
    default = 50


class ScareTrapWeight(Range):
    """Relative weight of Scare Traps, which play one of the scares in the room you are in. 0 leaves them out. There are
    never any in cozy mode, which has no scares."""
    display_name = "Scare Trap Weight"
    range_start = 0
    range_end = 100
    default = 50


class SusanneTrapWeight(Range):
    """Relative weight of Susanne Traps: Susanne follows you for a while and catches you if you sprint. In cozy mode she
    never catches you. 0 leaves them out."""
    display_name = "Susanne Trap Weight"
    range_start = 0
    range_end = 100
    default = 50


class WeepingPuppetTrapWeight(Range):
    """Relative weight of Weeping Puppet Traps: it hunts you while you look away. In cozy mode it never catches you. 0
    leaves them out."""
    display_name = "Weeping Puppet Trap Weight"
    range_start = 0
    range_end = 100
    default = 50


class CashWeight(Range):
    """Relative weight of Cash Bundle filler."""
    display_name = "Cash Bundle Weight"
    range_start = 0
    range_end = 100
    default = 40


class BonusBallsWeight(Range):
    """Relative weight of Bonus Balls filler (fills 10% of the empty space in your carried balls)."""
    display_name = "Bonus Balls Weight"
    range_start = 0
    range_end = 100
    default = 30


class SkillProgression(Choice):
    """
    How strong each skills.exe upgrade level from the multiworld is.
    vanilla: the same as the normal game (Big Pockets: 50 -> 100 -> 200 -> 350 ...).
    boosted: every level adds all earlier levels' bonuses again, so upgrades grow much faster
    (Big Pockets: 50 -> 100 -> 250 -> 550 ...). Applies to every randomized skill.
    """
    display_name = "Skill Progression"
    option_vanilla = 0
    option_boosted = 1
    default = 0


class BuffDurationMode(Choice):
    """
    How long Coffee Break and Fruit Snack buffs from the multiworld last.
    seconds: they wear off after Buff Duration seconds of play.
    end_of_day: they wear off when the in-game day ends.
    permanent: they never wear off.
    skills: like the coffee machine and fruit basket. Coffee lasts as long as your Coffee Strong Brew level allows
    (all day once maxed) and gets stronger with Coffee Special Blend; fruit lasts as long as your Fruit Fresh Picked
    level allows. These are the Progressive skills.exe items, so buffs grow as you receive them.
    In every mode except skills, Coffee Strong Brew and Fruit Fresh Picked are not randomized: they are not in the
    item pool, have no checks, and skills.exe sells them normally for the real coffee machine and fruit basket.
    """
    display_name = "Buff Duration Mode"
    option_seconds = 0
    option_end_of_day = 1
    option_permanent = 2
    option_skills = 3
    default = 0


class BuffDuration(Range):
    """With Buff Duration Mode set to seconds: how many seconds each buff lasts. Each buff has its own timer."""
    display_name = "Buff Duration"
    range_start = 10
    range_end = 1800
    default = 180


class BallPickUpWeight(Range):
    """Relative weight of Ball Pick Up filler: picks up 20 balls from a random room and deposits them
    into the ball pit the game would fill next (they pay out and count like a normal deposit)."""
    display_name = "Ball Pick Up Weight"
    range_start = 0
    range_end = 100
    default = 20


class BuffWeight(Range):
    """Relative weight of Coffee Break / Fruit Snack buff filler."""
    display_name = "Buff Weight"
    range_start = 0
    range_end = 100
    default = 30


class GameMode(Choice):
    """
    Game mode forced on the save. Hardcore is not allowed because a deleted save would lose randomizer progress.
    cozy: no horror; lights out ends the day.
    normal: getting caught restarts the day.
    """
    display_name = "Game Mode"
    option_cozy = 0
    option_normal = 1
    default = 1


class RobotSlotNames(Toggle):
    """
    The Robot Vacuums carry the names of other slots in the multiworld instead of their own. The names are picked at
    random and stay the same for the whole seed. With fewer than 8 other slots, the last robots keep their own names.
    The robots' voices are recordings, so lines that say a renamed robot's name are shown without sound.
    """
    display_name = "Robot Slot Names"


class PhotosensitiveMode(Toggle):
    """
    Stops the robot party from ever happening. Normally, once you own all 8 Robot Vacuums they can gather and take
    you to a disco with flashing coloured lights. With this on they never do, and the Robo Rave location is not in
    the seed. It does not change any other lights or effects in the game.
    """
    display_name = "Photosensitive Mode"


@dataclass
class PlayroomsOptions(PerGameCommonOptions):
    goal: Goal
    ballie_required: BallieRequired
    rainbow_balls_required: RainbowBallsRequired
    pits_required: PitsRequired
    ball_percentage: BallPercentage
    room_percent_step: RoomPercentStep
    logic_difficulty: LogicDifficulty
    flashlight: FlashlightMode
    start_with_hand_upgrades: StartWithHandUpgrades
    start_with_vacuum_collect: StartWithVacuumCollect
    early_hand_vacuum: EarlyHandVacuum
    ball_palette: BallPalette
    equipment_colors: EquipmentColors
    randomize_colors: RandomizeColors
    randomize_letters: RandomizeLetters
    sparrowsanity: Sparrowsanity
    hotel_room_locks: HotelRoomLocks
    school_classroom_locks: SchoolClassroomLocks
    office_locks: OfficeLocks
    poolroom_locks: PoolroomLocks
    waiting_area_locks: WaitingAreaLocks
    backroom_locks: BackroomLocks
    entrance_rando: EntranceRando
    scaresanity: Scaresanity
    scare_items: ScareItems
    scare_frequency: ScareFrequency
    ball_vacuum_count: BallVacuumCount
    robot_vacuum_count: RobotVacuumCount
    charging_station_count: ChargingStationCount
    price_scale: PriceScale
    trap_percentage: TrapPercentage
    lights_out_trap_weight: LightsOutTrapWeight
    butterfingers_trap_weight: ButterfingersTrapWeight
    scare_trap_weight: ScareTrapWeight
    susanne_trap_weight: SusanneTrapWeight
    weeping_puppet_trap_weight: WeepingPuppetTrapWeight
    cash_weight: CashWeight
    bonus_balls_weight: BonusBallsWeight
    buff_weight: BuffWeight
    ball_pick_up_weight: BallPickUpWeight
    skill_progression: SkillProgression
    buff_duration_mode: BuffDurationMode
    buff_duration: BuffDuration
    game_mode: GameMode
    photosensitive_mode: PhotosensitiveMode
    robot_slot_names: RobotSlotNames
    death_link: DeathLink


option_groups = [
    OptionGroup("Goal", [Goal, PitsRequired, BallPercentage, RainbowBallsRequired, BallieRequired]),
    OptionGroup("Locations", [RoomPercentStep, Sparrowsanity, Scaresanity, ScareItems, ScareFrequency, HotelRoomLocks, SchoolClassroomLocks,
                              OfficeLocks, PoolroomLocks, WaitingAreaLocks, BackroomLocks]),
    OptionGroup("Logic", [LogicDifficulty, FlashlightMode, StartWithHandUpgrades, StartWithVacuumCollect, EarlyHandVacuum,
                          PriceScale, SkillProgression, EntranceRando]),
    OptionGroup("Item Pool", [BallVacuumCount, RobotVacuumCount, ChargingStationCount,
                              CashWeight, BonusBallsWeight, BuffWeight, BallPickUpWeight]),
    OptionGroup("Traps", [TrapPercentage, LightsOutTrapWeight, ButterfingersTrapWeight, ScareTrapWeight,
                          SusanneTrapWeight, WeepingPuppetTrapWeight]),
    OptionGroup("Game", [GameMode, PhotosensitiveMode, DeathLink, BallPalette, EquipmentColors, RandomizeColors, RandomizeLetters, RobotSlotNames,
                         BuffDurationMode, BuffDuration]),
]
