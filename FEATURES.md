# Playrooms Archipelago: Items, Locations and Goals

## Item types

| Type | Items | What it does |
|---|---|---|
| **Room Access** | Waiting Area, Backroom, Poolroom, School, Office and Hotel Access | Opens that room's door. The key board in the Playroom sells nothing. With *Entrance Rando* on, these are named after the doors instead, such as 1st Door on the Right Unlock. |
| **Tools** | Flashlight, Push Broom, Ball Vacuum (up to 3), Hand Vacuum, Scanner, Charging Station (up to 3), Robot Vacuum (up to 8) | Gives you the tool, the same as buying it in shop.exe. |
| **Pit rewards** | Sprint, Coffee Machine, Crouch, Fruit Basket | The rewards the game normally gives for filling ball pits. Crouch is needed for Backroom checks above 80%, Hotel checks above 95%, the Television and Hotel room 16. |
| **Hotel Room Keys** | 56, named after the door number, such as Hotel Room 684 Key | Only with *Hotel Room Locks* on (default). Opens that hotel room's door. |
| **Classroom Keys** | Classroom Near Entrance Key, Classroom Near Ball Vent Key, Projector Classroom Key | Only with *School Classroom Locks* on (default). Opens that classroom's door. |
| **Poolroom unlocks** | Poolroom: Left Pool Unlock, Poolroom: Centre Pool Unlock, Poolroom: Upper Hallway Unlock | Only with *Poolroom Locks* on (default). Removes the invisible walls around that part of the Poolroom. |
| **Office unlocks** | Office: Front Cubicles Unlock, Office: Back Cubicles Unlock, Office: Elevator Hallway Unlock | Only with *Office Locks* on (default). Removes the invisible wall closing off that part of the Office. The back cubicles and elevator hallway sit past the front cubicles, so they need that unlock too. |
| **Waiting Area unlocks** | Waiting Area: Left Hallway Unlock, Waiting Area: Centre Hallway Unlock, Waiting Area: Right Hallway Unlock | Only with *Waiting Area Locks* on (default). Removes the invisible wall closing off that hallway of the Waiting Area. |
| **Backroom unlocks** | Backroom: Vent Area Unlock, Backroom: 1st Door Unlock, Backroom: 2nd Door Unlock | Only with *Backroom Locks* on (default). Removes the vent area's invisible wall, or unlocks that door. The 2nd door is past the 1st, so it needs both. |
| **Skill upgrades** | 44 *Progressive* skills, such as Progressive Ball Magnet or Progressive Hand Vacuum Suction Power | Each copy raises that skill by one level (214 levels in total). The coffee and fruit skills only come from these items. |
| **Ball Vents** | One per vent, such as Ball Vent (Backroom) or Ball Vent (Hotel 2) | Unlocks that vent. |
| **Day Clocks** | One per clock, such as Day Clock (School) | Unlocks that clock. |
| **Furniture** | 14 pieces, such as Toy Block or Telescope | Filler. No effect in game. |
| **Ballie** | Ballie | The mascot on the in-game computer. Until you receive him he doesn't appear at all: not on the desktop, not on the lock screen, and his Locker (costume program) is hidden. With *Ballie Required for Goal* on (default) he's progression and your goal is only sent once you have him; off, he's filler. |
| **Rainbow Scanner Mod** | Rainbow Scanner Mod | Only with the *rainbow_hunt* goal (progression). Once received, the scanner outlines Rainbow Balls in gold and plays the shop's purchase sound when its wave reaches one. Needed (with the Scanner) for the Rainbow Balls in the Backroom, Poolroom, School, Office and Hotel. |
| **Filler** | Cash Bundle (+250 cash), Bonus Balls (fills 10% of the empty space in your carried balls, rounded up; the hand vacuum tank is untouched), Coffee Break (coffee buff), Fruit Snack (random fruit buff), Ball Pick Up | A Ball Pick Up takes 20 balls from a random room and deposits them into the next ball pit. They count as if you deposited them yourself. |
| **Traps** | Butterfingers Trap, Lights Out Trap, Scare Trap, Susanne Trap, Weeping Puppet Trap | Butterfingers drops the balls you're carrying. Lights Out ends the day and makes night fall right away. Scare Trap makes one of the scares in the room you're in appear, preferring one you haven't seen yet; most wait until you look away or turn around (not in cozy mode). Susanne Trap: Susanne appears behind you and follows you for 20–30 seconds; for the first 3 seconds she only warns you to stop running, after that walk and she keeps her distance, sprint and she rushes and catches you (in cozy mode she only follows, keeping up with you). Weeping Puppet Trap: the Weeping Puppet appears at least 7 m away, in front of you if there's room, and stands still for 2 seconds, then hunts you for 20–30 seconds; it moves while you look away and catches you if it reaches you (in cozy mode it only follows). |

## Location types

| Type | Count | How you send it |
|---|---|---|
| **Room %** | 10 per room by default (100 ÷ *Room Percent Step*) | Collect each step of a room's balls (10%, 20% … 100% by default). |
| **Ball pits** | Up to 8 | Fill a ball pit. |
| **shop.exe** | 18 | Buy each tool copy in the in-game shop. |
| **skills.exe** | Up to 214 | Buy each level of each skill. The four coffee and fruit skills (Coffee Strong Brew, Coffee Special Blend, Fruit Fresh Picked, Fruit Mixed Basket) have no checks. |
| **Ball vents** | 9 | Unlock a ball vent. |
| **Day clocks** | 9 | Unlock a day clock. |
| **Furniture finds** | 14 | Pick up a furniture collectable. |
| **Lexi the cat** | 2 | *Find Lexi the cat* (get close to her) and *Pet Lexi the cat*. She's in the Office's elevator hallway. |
| **Robo Rave** | 1 | Get taken to the robots' disco. Needs all 8 Robot Vacuums. Only with *Robot Vacuum Count* at 8 and *Photosensitive Mode* off. |
| **Hotel rooms** | 56 | *Hotel: Clean Room N*: pick up every ball in that hotel room. Needs its key. Only with *Hotel Room Locks* on. |
| **Classrooms** | 3 | *School: Clean [Classroom]*: pick up every ball in that classroom. Needs its key. Only with *School Classroom Locks* on. |
| **Rainbow Balls** | 7 | Pick up a room's Rainbow Ball. Only with the *rainbow_hunt* goal. The seed picks which part of each room it's in (the open part, one hotel room, one classroom, or one walled-off area). |
| **Sparrows** | 20 | Find a sparrow. Only with *Sparrowsanity* on. |
| **DeathScares** | 6 | Get caught by the night monster (Grip, Fall and Behind variants), the Weeping Puppet or Susanne (hall monitor, office). Only with *Scaresanity*. |
| **Horror cues** | 88 | The first time each smaller horror event happens (80 events plus 8 ball pit watchers). Only with *Scaresanity*. |

Each seed only includes the Playroom plus enough random rooms to reach the goal, then one extra room (earlier rooms
are picked more often). Each room after the Playroom needs one more copy of Progressive Longer Days and Progressive Slow
Blackout (1 to 5, in door order). Locations in
rooms that aren't in the seed are removed, along with ball pits beyond the goal. Prices scale down automatically so
the kept rooms can pay for everything.

## Goal options

| Goal | You win when… |
|---|---|
| **final_pit** *(default)* | You fill Ball Pit 8 (80,000 balls), the game's own ending. |
| **all_pits** | You fill all 8 ball pits. |
| **pit_count** | You fill the first *Pits Required* ball pits (1–8, default 6). |
| **ball_percentage** | You collect *Ball Percentage* % of all balls from the rooms (1–100, default 75). |
| **rainbow_hunt** | You pick up *Rainbow Balls Required* Rainbow Balls (1–7, default 5). One ball in each of the seven rooms is a Rainbow Ball that slowly cycles through colours; it uses the Christmas event's rainbow ball look, its spot is fixed per seed, and every room stays in the seed. A toast tells you when you enter a room whose Rainbow Ball you haven't found. Needs Playrooms 1.0.5 or newer. |

If *Ballie Required for Goal* is on, every goal also needs Ballie.

## Other yaml options

| Option | Choices |
|---|---|
| Room Percent Step | 1–100 (default 10) |
| Sparrowsanity | on / off |
| Hotel Room Locks | on (default) / off. Locks the Hotel's 56 room doors behind key items and adds a Clean Room check per room. |
| School Classroom Locks | on (default) / off. Locks the School's 3 classroom doors behind key items and adds a Clean check per classroom. |
| Office Locks | on (default) / off. Closes off three parts of the Office until their items arrive. |
| Poolroom Locks | on (default) / off. Closes off three parts of the Poolroom until their items arrive. |
| Waiting Area Locks | on (default) / off. Closes off three hallways of the Waiting Area until their items arrive. |
| Backroom Locks | on (default) / off. Closes off the Backroom's vent area and its two doors until their items arrive. |
| Entrance Rando | on / off (default). The Playroom's six side doors lead to different rooms than usual. |
| Scaresanity | off / jumpscares / horror_cues / both (never in cozy mode) |
| Scare Frequency | normal (default, up to 3 a day) / more / many |
| Scare Items | filler_only / any_item. Scares are random, so any_item can leave players stuck. |
| Skill Progression | vanilla (normal strength) / boosted (each level re-adds all earlier levels) |
| Buff Duration Mode | seconds / end_of_day / permanent / skills (Coffee Strong Brew and Fruit Fresh Picked are only randomized with skills) |
| Buff Duration | 10–1800 seconds (default 180) |
| Logic Difficulty | easy / hard |
| Flashlight | start_with / randomized |
| Start With Hand Upgrades | on / off |
| Randomize Colors | on / off. The game starts in greyscale; six useful items bring the colours back |
| Randomize Letters | on / off. Letters are missing from all texts; 26 useful items bring them back. The F7 and F8 windows stay readable |
| Start With Vacuum Collect | on / off (only that one upgrade) |
| Early Hand Vacuum | off / early / local_early |
| Price Scale | 25–200% (default 50) |
| Ball Vacuum / Robot Vacuum / Charging Station Count | How many of each are in the item pool. With 0 Robot Vacuums, the robot skills have no checks or items. |
| Trap Percentage | 0–100 (default 10) |
| Lights Out, Butterfingers, Scare, Susanne and Weeping Puppet Trap Weight | 0–100 each (default 50): how often each kind is picked when there is a trap. 0 leaves a kind out |
| Filler weights | Cash Bundle, Bonus Balls, Buff, Ball Pick Up |
| Game Mode | cozy / normal |
| Death Link | on / off. A death from another player turns the lights out (like the Lights Out Trap). You send one when you get caught in normal mode, or in cozy mode when you are locked out of the office at night and sent back (once per night). |
| Ball Palette | vanilla, random_theme, random_colors, or one of 20 named themes |
| Equipment Colors | vanilla / random_colors / match_ball_palette. Recolours every robot vacuum, charging station, ball vacuum and the hand vacuum; each copy gets its own colour, fixed per seed. |
| Robot Slot Names | on / off (default). Robot Vacuums carry other slots' names. Their voices are recordings, so lines that say a renamed robot's name have no sound. |
| Photosensitive Mode | on / off (default). Stops the robots' disco, which has flashing lights, from ever happening and removes Robo Rave. Doesn't change any other lights or effects. |
| Ballie Required for Goal | on / off (default on) |

## Logic details

- A room's 100% check needs every Ball Vent in that room (Waiting Area 1, Backroom 1, Poolroom 1, School 1, Office 1, Hotel 4).
- Crouch is needed for Backroom checks above 80%, Hotel checks above 95%, the Television, and Hotel room 16 (which holds it).
- With Hotel Room Locks, about a third of the Hotel's balls are in hallways and the lobby and only need Hotel Access;
  Hotel % checks above that need keys to rooms holding enough balls. The Abstract Sculpture and Sparrows 1, 5, 9
  and 20 each need the key of the hotel room they're in.
- With School Classroom Locks, School % checks past the hallways need classroom keys, and Sparrow 15 needs the
  Projector Classroom Key.
- Rainbow Hunt: each room's Rainbow Ball needs the key or unlock of the part of the room the seed put it in.
- The Poolroom's open part holds 13,135 of its 30,000 balls; the left pool (5,066 balls, the Telescope), centre pool
  (2,843) and upper hallway (8,956, the Armchair) each need their unlock. Poolroom % checks count balls the same way.
- The Office's open strip holds 7,558 of its 50,000 balls. The front cubicles (26,920 balls, the Feeding Bowl, Desk
  Plant and Sparrows 7 and 8) need their unlock; the back cubicles (9,215) and elevator hallway (6,307, Lexi and the
  Tall Plant) need theirs plus the front cubicles one.
- The Backroom's open part holds 7,458 of its 35,000 balls. The vent area (6,159 balls, the Ball Vent, the Day Clock, the
  Coffee Table and Sparrow 10) and the 1st door (12,401 balls, the Three-Seat Couch and Sparrow 11) need their unlocks; the
  2nd door (8,982 balls and Sparrow 18) needs both door unlocks.
- With a room's locks off, everything in it only needs the room itself (and Crouch where noted).
- Scares in one spot need its key or unlock when that lock is on: Hotel rooms 838, 638, 125, 338, 5 and one of 280, 289 or 395,
  the Projector Classroom, the Classroom Near Ball Vent (the three detention scares), and the Backroom, Poolroom, Office and
  Waiting Area parts the scare happens in. Ball Pit Watchers need their pit to be full.
- Playroom Ball Wake, Waiting Area Ball Rain, Playroom Pit Deposit and Pit Hand Catch come sooner than other scares. Once they
  can't happen any more (the room is 95% clean, or every pit is full), their check is sent.
- Robo Rave needs all 8 Robot Vacuums.
- Every collectable needs its room. The Three-Seat Couch (Backroom) needs Crouch, and the Weeping Puppet DeathScare needs the Office. Sparrow 4 has no requirements.

## Hotel Room Locks

Each of the Hotel's 56 rooms has its own door. With *Hotel Room Locks* on, those doors stay shut until their key
arrives; a locked door rattles and shows which key it needs. The Hotel swaps its rooms every morning, and the door
number, the lock and the room's balls all move together, so a key always opens the same room. archipelago.exe shows
how many hotel keys you have and how many hotel rooms you've cleaned.

With the locks on or off, a hotel room's number plaque is crossed out by itself once the room's last ball is picked up.
You can still click a plaque to change it.

Every seed puts the Abstract Sculpture and Sparrows 1, 5, 9 and 20 in five hotel rooms of its own, with or without the
locks. They stay in that room when the Hotel swaps its rooms, and the spoiler log lists the room numbers.

## School Classroom Locks

The School's three classrooms (near the entrance, near the ball vent, and the projector classroom) each have a door.
With *School Classroom Locks* on, those doors stay shut until their key arrives, and a locked door rattles and shows
which key it needs. archipelago.exe lists the classroom keys you have and the classrooms you've cleaned.

## Walled-off areas

Invisible walls close off the Poolroom's left pool, centre pool and upper hallway, the Office's front cubicles,
back cubicles and elevator hallway, the Waiting Area's left, centre and right hallways, and the Backroom's vent area. The Backroom's two inner
doors are locked as well. Each opens when its unlock item arrives, and each room's locks can be turned off in the yaml. The walls stop balls as well as you, and Ball Pick Up skips balls in closed areas. The
Poolroom's slides don't work until the centre pool is unlocked, so you can't slide into it and get stuck.

## Entrance Rando

Each of the Playroom's six side doors leads to a different room than usual, and that room's own door leads back to it. The big front door isn't
shuffled. Logic follows where each door leads, and the spoiler log lists them.

## Robo Rave

Leave all 8 Robot Vacuums out in the same room, close together and with open floor around them, when the day ends. The next
morning they stand in a circle and scatter when they notice you. Do it again, and on a later morning they take you to
their disco.

## Lights out key

In the main game, **P** ends the day and starts the lights out sequence right away. In multiplayer any player can press it, and
it gets dark for everyone. It works once the first day has started, and not at the computer or in Playrooms Christmas.

## Clear buffs key

**O** takes off all your coffee and fruit buffs at once: the ones from *Coffee Break* and *Fruit Snack* items and the ones from the
coffee machine and fruit basket. Cleared buffs don't come back, even with *Buff Duration Mode* on permanent, but you can get new
ones as usual. It works in both games, not at the computer, and in multiplayer it only clears your own.

## Multiplayer

Up to four people can play one slot together over Steam (F7). Only the host connects to Archipelago.

- Shared: balls, ball pits, cash, items, checks, robots, charging stations and ball vacuums.
- Day and night are the same for everyone: a new day or nightfall for one player happens for all.
- Most traps hit one random player. The Lights Out Trap and incoming Death Links hit everyone.
- If anyone is caught in normal mode, everyone goes back to the host's last save and one Death Link is sent.
- Everyone needs the same version of the game and of the mod, and has to be Steam friends with the host.

## Playrooms Christmas

The Christmas event's mall is its own Archipelago game, with its own apworld (`playrooms_christmas.apworld`) and yaml. The
mod notices which game your slot is for. It uses its own AP saves, candy and decorations, so your own event progress is
never touched.

- **Goal clean_mall** *(default)*: clean *Goal Percent* % (default 80) of the open mall after reset *Goal Reset* (1–8,
  default 5). With *Santa's House* on and *Goal Reset* 8, that opens advent door 24, and you finish by walking into the
  house behind it.
- **Goal rainbow_hunt:** every section that opens by *Goal Reset* hides one Rainbow Ball. Find *Rainbow Balls Required* of
  them (1–9, default 5, lowered to what the seed has). Each is a check and stays found after a reset. Past the Fountain
  Hall and the Concourse they need the Scanner and the Rainbow Scanner Mod. The Mall's own rainbow-coloured ball behind an
  advent door doesn't count.
- **Ballie** works as in the main game: he stays hidden until you receive him, and with *Ballie Required for Goal* on
  (default) either goal is only sent once you have him.
- **Randomize Colors** and **Randomize Letters** work as in the main game.
- **Station repairs:** with *Goal Reset* 6 or more, the four broken charging stations behind advent door 16 are checks. Each
  needs its own *Station Repair Kit* instead of cash and a later reset. Once repaired, the station and its robot work.
- **Resets:** each one needs 80% of the open mall cleaned and the next *Progressive Reset* item. There are none after
  *Goal Reset*.
- **Items:** Progressive Resets, an unlock for each advent door, 20 Gingerbread Men, tools, Sprint, Crouch, the coffee
  machine, the fruit basket, skill levels, ball vents, day clocks, and filler: Free Candy (200 candy), Cash Bundle, Bonus
  Balls and buffs. *Ball Vacuum*, *Robot Vacuum* and *Charging Station Count* limit how many there are, and you can start
  with the Flashlight, the first hand upgrades or only Vacuum Collect, or get the Hand Vacuum early.
- **Locations:** mall cleaning steps after each reset, advent doors, gingerbread men, the four hidden decorations, Lexi,
  everything in the candy shop, and the skills, tools, ball vents and day clocks you buy. Cleaning checks above 80% can
  be missed by resetting, so they only hold filler and traps.
- **Traps:** Lights Out, Butterfingers and Elf, each with its own weight (0 leaves it out).
- **Prices:** *Price Scale* sets cash prices and *Candy Price Scale* sets candy prices.
- **Looks and buffs:** *Ball Palette*, *Equipment Colors*, *Robot Slot Names* and *Buff Duration Mode* work as in the main
  game. Coffee Strong Brew and Fruit Fresh Picked are always items and checks here.
- **archipelago.exe** shows your goal, the mall's sections, advent doors, equipment and skills.
- **Multiplayer:** works as in the main game. Resets, advent doors, candy and decorations are shared, and a reset at night
  starts a new day for everyone. All players see the same elves, and each elf goes after whoever is nearest. An Elf
  Trap's elf is seen by everyone but only hunts the player it was meant for.

## Dying with items on the way

If you die in normal mode, the game goes back to its last save. Items that arrived after that save are given to you
again when you respawn, so nothing from the multiworld is lost. Traps aren't repeated, since they already went off.

## Performance settings

The mod's BepInEx config (`BepInEx\config\ap.playrooms.cfg`, section `[Performance]`) has optional settings for PCs
that run out of video memory, all off by default: `LowVramLighting` (caps lightmap memory at `LightmapBudgetMB`, 768 MB
by default, and frees old lightmaps right after each lighting change), `RenderAtSetResolution`, `NoVolumetricFog`,
`LowerShadows` and `HalfTextures`.

The flashlight is 10% dimmer than in the base game, at every brightness level.

## archipelago.exe

While you're connected on an AP save, the in-game computer has an **archipelago.exe** program (desktop icon and
Start menu entry). Its tabs show:

- **Goal:** your goal, a progress bar, items received, locations checked, Ballie and (for Rainbow Hunt) which rooms'
  Rainbow Balls you've found.
- **Rooms:** which rooms you have access to and how much of each is cleaned, plus hotel and classroom keys.
- **Equipment:** tools and upgrades received, plus how many vents, clocks and furniture pieces you have.
- **Skills:** levels received for every randomized skill.
- **Scares** (only with *Scaresanity*): the scares still missing in each room, with a hint for each. *Back* and *Next* switch rooms.

## AP saves

Each seed + slot gets its own save file, separate from the game's normal save slots (AP saves use slot 10000 and
up, so they never collide with the normal slots or the seasonal event runs). Use the **Archipelago** button on the
main menu to connect and then play, start, or copy in an AP save. While you're on a normal save the mod stays
completely vanilla: it doesn't connect and doesn't send checks.
