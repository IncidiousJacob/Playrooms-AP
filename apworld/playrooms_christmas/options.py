from dataclasses import dataclass

from Options import Choice, DeathLink, OptionGroup, PerGameCommonOptions, Range, Toggle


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
    range_end = 100
    default = 80


class SantasHouse(Toggle):
    """The seed ends in Santa's house: cleaning Goal Percent of the mall after reset 8 opens advent door 24, and walking
    into the house behind it finishes the game. Only works with Goal Reset 8; with a lower one this is turned off."""
    display_name = "Santa's House"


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
    can't pay for everything it sells. Candy has its own option."""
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


class BuffDuration(Range):
    """How many seconds Coffee Break and Fruit Snack last."""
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


class GameMode(Choice):
    """cozy: no elves. normal: getting caught by an elf sends you back to your last save. Hardcore is not allowed."""
    display_name = "Game Mode"
    option_cozy = 0
    option_normal = 1
    default = 1


@dataclass
class ChristmasOptions(PerGameCommonOptions):
    goal_reset: GoalReset
    goal_percent: GoalPercent
    santas_house: SantasHouse
    clean_percent_step: CleanPercentStep
    logic_difficulty: LogicDifficulty
    price_scale: PriceScale
    candy_price_scale: CandyPriceScale
    skill_progression: SkillProgression
    buff_duration: BuffDuration
    free_candy_weight: FreeCandyWeight
    cash_weight: CashWeight
    bonus_balls_weight: BonusBallsWeight
    buff_weight: BuffWeight
    trap_percentage: TrapPercentage
    game_mode: GameMode
    death_link: DeathLink


option_groups = [
    OptionGroup("Goal", [GoalReset, GoalPercent, SantasHouse]),
    OptionGroup("Locations and Logic", [CleanPercentStep, LogicDifficulty, PriceScale, CandyPriceScale]),
    OptionGroup("Items", [SkillProgression, BuffDuration, FreeCandyWeight, CashWeight, BonusBallsWeight, BuffWeight,
                          TrapPercentage]),
    OptionGroup("Game", [GameMode, DeathLink]),
]
