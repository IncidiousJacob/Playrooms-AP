from dataclasses import dataclass

from Options import Choice, DeathLink, DefaultOnToggle, OptionGroup, PerGameCommonOptions, Range, Toggle


class Goal(Choice):
    """
    What you need to do to finish.
    clean_mall: clean Goal Percent % of the open mall after reset number Goal Reset.
    rainbow_hunt: every section of the mall that opens by Goal Reset hides one Rainbow Ball that slowly changes colour.
    Collect the number set in Rainbow Balls Required. Each Rainbow Ball is also a check, and a found one stays found when
    the mall is reset. Past the Fountain Hall and the Concourse they need the Scanner and the Rainbow Scanner Mod, an
    item that makes the scanner mark them in gold. Goal Percent and Santa's House do nothing with this goal.
    """
    display_name = "Goal"
    option_clean_mall = 0
    option_rainbow_hunt = 1
    default = 0


class GoalReset(Range):
    """Which reset the goal is in. 0 is the mall before its first reset, 8 is the whole mall.
    The balls there are at each reset: 5,000 / 12,500 / 22,500 / 40,000 / 80,000 / 175,000 / 300,000 / 500,000 /
    1,000,000. Sections, advent doors and everything else that opens later leave the seed."""
    display_name = "Goal Reset"
    range_start = 1
    range_end = 8
    default = 5


class GoalPercent(Range):
    """How much of the open mall has to be cleaned after the Goal Reset to finish."""
    display_name = "Goal Percent"
    range_start = 10
    range_end = 95
    default = 80


class SantasHouse(Toggle):
    """The seed ends in Santa's house: cleaning Goal Percent of the mall after reset 8 opens advent door 24, and walking
    into the house behind it finishes the game. Only works with Goal Reset 8; with a lower one this is turned off."""
    display_name = "Santa's House"


class RainbowBallsRequired(Range):
    """Rainbow Hunt goal: how many Rainbow Balls you need to collect. There is one for each section that opens by Goal
    Reset: one more than the Goal Reset number. A higher number here is lowered to that."""
    display_name = "Rainbow Balls Required"
    range_start = 1
    range_end = 9
    default = 5


class BallieRequired(DefaultOnToggle):
    """Ballie, the mascot on the in-game computer, is an item and stays hidden until it is received.
    On: Ballie is a progression item and the goal is only sent once he has been received.
    Off: Ballie is a filler item and the goal does not need him."""
    display_name = "Ballie Required for Goal"


class CleanPercentStep(Range):
    """Every reset sends a check for each X% of the open mall you clean. The balls come back with each reset, so
    every reset has its own checks. Checks above 80% can be missed by resetting, so they only hold filler and traps."""
    display_name = "Clean Percent Step"
    range_start = 1
    range_end = 50
    default = 10


class LogicDifficulty(Choice):
    """easy: Sprint is expected from reset 2 on, and 1 / 2 / 3 Longer Days from reset 2 / 4 / 6 on. Cleaning a big mall
    expects tools. Reset 3 on: Push Broom or Hand Vacuum. Reset 4 on: additionally a Ball
    Vacuum and 2 levels of Big Pockets. Reset 5 on: additionally a Robot Vacuum and a Charging Station.
    hard: none of this is ever expected."""
    display_name = "Logic Difficulty"
    option_easy = 0
    option_hard = 1
    default = 0


class PriceScale(Range):
    """Percentage of the normal cash prices for skills, tools, ball vents and day clocks. Lowered automatically if a mall
    can't pay for everything it sells: with Goal Reset 8 the last upgrades bring every price down to about 4%. Candy
    has its own option."""
    display_name = "Price Scale"
    range_start = 25
    range_end = 200
    default = 50


class CandyPriceScale(Range):
    """Percentage of the candy shop's normal prices. At 100 everything together costs 10,965 candy."""
    display_name = "Candy Price Scale"
    range_start = 25
    range_end = 200
    default = 100


class SkillProgression(Choice):
    """vanilla: each skill level is as strong as in the normal event.
    boosted: every level adds all earlier levels' bonuses again."""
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


class FreeCandyWeight(Range):
    """Relative weight of Free Candy filler (200 candy)."""
    display_name = "Free Candy Weight"
    range_start = 0
    range_end = 100
    default = 40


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


class BuffWeight(Range):
    """Relative weight of Coffee Break / Fruit Snack buff filler."""
    display_name = "Buff Weight"
    range_start = 0
    range_end = 100
    default = 30


class TrapPercentage(Range):
    """Percentage of filler items that are replaced by traps: Lights Out, Butterfingers and Elf. In cozy mode the elf can
    only scare you."""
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


class ElfTrapWeight(Range):
    """Relative weight of Elf Traps, which send an elf after you. 0 leaves them out."""
    display_name = "Elf Trap Weight"
    range_start = 0
    range_end = 100
    default = 50


class GameMode(Choice):
    """cozy: no elves. normal: getting caught by an elf sends you back to your last save. Hardcore is not allowed."""
    display_name = "Game Mode"
    option_cozy = 0
    option_normal = 1
    default = 1


class FlashlightMode(Choice):
    """
    start_with: you start with the Flashlight and it is not in the item pool.
    randomized: the Flashlight is in the item pool (it is only needed for the Flashlight upgrades in skills.exe).
    """
    display_name = "Flashlight"
    option_start_with = 0
    option_randomized = 1
    default = 1


class StartWithHandUpgrades(Toggle):
    """Start with level 1 of each hand upgrade: Quick Hands, Big Pockets, Quick Grab,
    Vacuum Collect, Long Arms and Ball Magnet. Those levels are removed from the item pool;
    the purchase checks for them stay in the game."""
    display_name = "Start With Hand Upgrades"


class StartWithVacuumCollect(Toggle):
    """Start with Vacuum Collect, which lets you hold the button to keep picking up balls. It is removed from the
    item pool; the purchase check for it stays in the game. Start With Hand Upgrades already includes it."""
    display_name = "Start With Vacuum Collect"


class EarlyHandVacuum(Choice):
    """Force the Hand Vacuum into the first sphere of the multiworld.
    off: placed normally.
    early: in sphere 1, in any player's world.
    local_early: in sphere 1, in your own world.
    The Hand Vacuum is only in the item pool with Goal Reset 5 or higher; below that this does nothing."""
    display_name = "Early Hand Vacuum"
    option_off = 0
    option_early = 1
    option_local_early = 2
    default = 0


class BallVacuumCount(Range):
    """How many Ball Vacuums are placed in the item pool at most (vanilla: 3). A short goal has fewer: one from
    Goal Reset 2, two from 4, three from 6."""
    display_name = "Ball Vacuum Count"
    range_start = 1
    range_end = 3
    default = 3


class RobotVacuumCount(Range):
    """How many Robot Vacuums are placed in the item pool at most (vanilla: 8). A short goal has fewer: two from
    Goal Reset 3, three from 5, five from 6, six from 7, all eight at 8.
    With 0 there are none in the pool, and the robot skills have no checks and no items. From Goal Reset 6 on, the four
    broken stations behind advent door 16 still give a robot each once you repair them."""
    display_name = "Robot Vacuum Count"
    range_start = 0
    range_end = 8
    default = 8


class ChargingStationCount(Range):
    """How many Charging Stations are placed in the item pool at most (vanilla: 3). A short goal has fewer: one from
    Goal Reset 3, two from 6, three from 7. Robots need at least one."""
    display_name = "Charging Station Count"
    range_start = 1
    range_end = 3
    default = 3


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


class RobotSlotNames(Toggle):
    """
    The Robot Vacuums carry the names of other slots in the multiworld instead of their own. The names are picked at
    random and stay the same for the whole seed. With fewer than 8 other slots, the last robots keep their own names.
    The robots' voices are recordings, so lines that say a renamed robot's name are shown without sound.
    """
    display_name = "Robot Slot Names"


@dataclass
class ChristmasOptions(PerGameCommonOptions):
    goal: Goal
    goal_reset: GoalReset
    goal_percent: GoalPercent
    santas_house: SantasHouse
    rainbow_balls_required: RainbowBallsRequired
    ballie_required: BallieRequired
    clean_percent_step: CleanPercentStep
    logic_difficulty: LogicDifficulty
    flashlight: FlashlightMode
    start_with_hand_upgrades: StartWithHandUpgrades
    start_with_vacuum_collect: StartWithVacuumCollect
    early_hand_vacuum: EarlyHandVacuum
    price_scale: PriceScale
    candy_price_scale: CandyPriceScale
    ball_vacuum_count: BallVacuumCount
    robot_vacuum_count: RobotVacuumCount
    charging_station_count: ChargingStationCount
    skill_progression: SkillProgression
    buff_duration_mode: BuffDurationMode
    buff_duration: BuffDuration
    free_candy_weight: FreeCandyWeight
    cash_weight: CashWeight
    bonus_balls_weight: BonusBallsWeight
    buff_weight: BuffWeight
    trap_percentage: TrapPercentage
    lights_out_trap_weight: LightsOutTrapWeight
    butterfingers_trap_weight: ButterfingersTrapWeight
    elf_trap_weight: ElfTrapWeight
    game_mode: GameMode
    ball_palette: BallPalette
    equipment_colors: EquipmentColors
    randomize_colors: RandomizeColors
    randomize_letters: RandomizeLetters
    robot_slot_names: RobotSlotNames
    death_link: DeathLink


option_groups = [
    OptionGroup("Goal", [Goal, GoalReset, GoalPercent, SantasHouse, RainbowBallsRequired, BallieRequired]),
    OptionGroup("Locations and Logic", [CleanPercentStep, LogicDifficulty, FlashlightMode, StartWithHandUpgrades,
                                        StartWithVacuumCollect, EarlyHandVacuum, PriceScale, CandyPriceScale, SkillProgression]),
    OptionGroup("Item Pool", [BallVacuumCount, RobotVacuumCount, ChargingStationCount, FreeCandyWeight, CashWeight,
                              BonusBallsWeight, BuffWeight]),
    OptionGroup("Traps", [TrapPercentage, LightsOutTrapWeight, ButterfingersTrapWeight, ElfTrapWeight]),
    OptionGroup("Game", [GameMode, DeathLink, BallPalette, EquipmentColors, RandomizeColors, RandomizeLetters, RobotSlotNames,
                         BuffDurationMode, BuffDuration]),
]
