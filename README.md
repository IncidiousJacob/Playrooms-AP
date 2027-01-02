# Playrooms-AP
An archipelago implementation for Playrooms, and for its Christmas event as a second game (Playrooms Christmas). The same mod plays both.

Made for Playrooms 1.0.11. The Rainbow Hunt goal needs 1.0.5 or newer.

Installing the mod

Unzip Playrooms_AP_0.5.5.zip straight into your Playrooms folder, the one with Playrooms.exe. Say yes if Windows asks to merge folders.
Start Playrooms. The first launch takes a few minutes and may look frozen; that's normal. A console window may open too; leave it open.

Setting up the multiworld

Put playrooms.apworld in Archipelago's custom_worlds folder (it must be named exactly playrooms.apworld). For Playrooms Christmas, put playrooms_christmas.apworld there too.
Put each player's yaml in the Players folder. Playrooms.yaml and Playrooms Christmas.yaml are samples to start from.
Generate and host as usual, then share the address and port.

Connecting

On the main menu, click Archipelago (or press F8).
Enter the server address and port (for example archipelago.gg:12345), your slot name, and the password if there is one. Press Enter.
Then pick Start new AP save, Play AP save, or Copy save N to bring an existing save into AP.
Your AP save is kept separate from the normal save slots, and normal saves stay vanilla. Next time, Continue reconnects and loads your AP save.

Ending the day early and clearing buffs

In the main game, press P while walking around to turn the lights out and start the night right away. In multiplayer it gets dark for everyone. It does nothing at the computer, at night, or in Playrooms Christmas.

Press O while walking around to clear your coffee and fruit buffs, in either game.

Playing together (up to 4 players)

Everyone needs to own Playrooms, be Steam friends with the host, and have the same version of the game and of this mod.
The host connects to Archipelago, loads their AP save, presses F7 and picks Host a game.
Everyone else starts Playrooms, presses F7 at the main menu and picks Join. They don't connect to Archipelago themselves.
If someone can't join, wait 30 seconds: the multiplayer window then says why. LogOutput.log has the details.
You all share the host's slot: balls, cash, items, checks, days and equipment. See FEATURES.md for the details.

Flashing lights

The robots' disco has flashing coloured lights. Set photosensitive_mode: true in the yaml before generating to stop it from ever happening. It doesn't change any other lights or effects in the game.

Updating from an earlier version

Delete the old PlayroomsAP_0xx.dll from BepInEx\plugins\PlayroomsAP before or after unzipping, so only PlayroomsAP_055.dll is left. Seeds made with an older apworld keep working, but new options (like the seeded hotel rooms, the Backroom unlocks, turning a room's locks off, Entrance Rando, Robo Rave, Photosensitive Mode or Robot Slot Names) need a seed generated with the matching apworld.
If you tested Playrooms Christmas before 0.1.0, replace both its apworld and your yaml: an older test yaml asks for a higher version number and won't generate.
Entrance Rando seeds made with Playrooms 0.5.2 or later need mod 0.5.4 or later: shop.exe waits for the door that leads to a room in your seed. Older Entrance Rando seeds keep waiting for the room's usual door.
Playrooms Christmas seeds made with 0.1.0 or 0.1.1 keep working. Rainbow Hunt, Ballie and the other options added in 0.1.1 need a new seed.
Playrooms Christmas 0.1.2 sells the event's reset 9 upgrades from reset 8. New seeds with Goal Reset 8 need mod 0.5.4 or later for that. Goal Percent goes up to 95 now, so a yaml that asks for more needs changing.
Seeds made with Playrooms 0.5.3 or Playrooms Christmas 0.1.3 need mod 0.5.5 for the new options (Randomize Colors, Randomize Letters, Scare Frequency, Start With Vacuum Collect) and the Christmas station repairs. Older seeds keep working with mod 0.5.5.
Coming from 0.4.1 or older: your AP saves are moved to the new AP save slots automatically the first time you reach the main menu. The old files are kept, renamed to *.ap-moved.

Crashes from video memory

If the game crashes when the lights change (often as night falls), open BepInEx\config\ap.playrooms.cfg after one launch and set LowVramLighting = true in the [Performance] section. If it still crashes, try RenderAtSetResolution = true as well.

Sending logs

If something goes wrong, close the game and send your LogOutput.log to Incidious along with what happened.
You'll find it in your Playrooms folder (the one with Playrooms.exe), under BepInEx\LogOutput.log. On Steam you can get to that folder by right-clicking Playrooms, then Manage > Browse local files.
The game starts a new LogOutput.log each time it launches, so send it before you start the game again.

Credits

Built on BepInEx 6.0.0-be.793 (bleeding edge build #793, IL2CPP x64: https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip) and Il2CppInterop (https://github.com/BepInEx/Il2CppInterop), with HarmonyX, Archipelago.MultiClient.Net and Newtonsoft.Json.
The release zip bundles these libraries under their own licenses. Il2CppInterop is patched for Unity 6000.6; the patch is in tools/Il2CppInterop-Unity6000.6.patch.
See THIRD-PARTY-NOTICES.txt for the full list, licenses and source links.
Playrooms is a game by Two Pixels. This is a fan-made mod and isn't affiliated with or endorsed by its developers.
