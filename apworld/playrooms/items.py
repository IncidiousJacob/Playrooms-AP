from BaseClasses import Item, ItemClassification

from .tables import (ALL_VENTS, FILLER, GAME, ITEM_GROUPS, ITEM_NAME_TO_ID, TRAPS, IC, item_table,
                     skill_item)


class PlayroomsItem(Item):
    game = GAME


def classification(name: str) -> ItemClassification:
    return ItemClassification(int(item_table[name].classification))
