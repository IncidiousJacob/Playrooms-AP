from BaseClasses import Location

from .tables import (LOCATION_GROUPS, LOCATION_NAME_TO_ID, location_table, room_pct_name,
                     room_pct_steps)
from .items import GAME


class PlayroomsLocation(Location):
    game = GAME
