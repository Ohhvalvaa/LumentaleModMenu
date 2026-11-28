# LumentaleModMenu

In-game mod menu for **LumenTale: Memories of Trey** (Steam), made as a BepInEx 6 IL2CPP plugin.
Press **F9** to open and close it.

The idea is quality of life, not breaking the game: everything goes through the game's own functions and data,
so you never get impossible moves, abilities, types or test items.

## What's in it

The menu has 5 tabs, grouped by context.

| Tab | Options | How it stays "legal" |
|---|---|---|
| **Catching & Dex** | Sure catch (every Bilia catches); auto scan of the AniWiki for animon you catch, evolve or own, plus every entry marked as caught | Bilias are still used up; scanning uses the game's own `AniWikiInfo.Scan` |
| **World → Wild encounters** | Turn wild encounters off: wild animon stop chasing/attacking you and touching them doesn't start a battle | You can still start a battle yourself (Holoken / Bilia); story and event animon always work |
| **World → Time & weather** | Jump to the start of morning (06:00), day (10:00), evening (18:01) or night (21:01); pick the weather | Times are the game's own phase boundaries; only the weathers the current map can really have are listed, and the choice ends when you leave the map |
| **World → Spawns & Lost** | Lost chance 0-100%; pick which animon spawns (list in dex order); respawn the wild animon around you | Only animon that are found in the wild, at the zone's level |
| **Battle** | Always escape; EXP multiplier x1 / x2 / x3 / x5 / x10 | Escape uses the same mechanism as the "Way Out" ability, only in battles you're allowed to flee; EXP goes through the game's own boost hook and the story level cap still applies |
| **Party** | Heal the whole party or one animon; levels, affection, innate points, ability, hidden type, moves | The game's own full heal; levels through real EXP; innate points 0-species max; abilities and hidden types only from the species' list; only moves it can learn right now (`CanLearn`); luck is fixed by the game and not editable |
| **Inventory** | Money (+10,000 / +50,000 / +100,000, max 9,999,999); remove or add items | Uses `Player.ChangeMoney`; key and quest items are never listed; no test/internal items; never above the bag maximum |

Changes apply right away. To keep them, save the game as usual.
Settings are stored in `BepInEx\plugins\LumentaleModMenu\impostazioni.txt`. F10 writes a read-only diagnostic file (`diagnosi.txt`).

## Install

1. Download **BepInEx Unity IL2CPP win-x64 6.0.0-be.755** from [builds.bepinex.dev](https://builds.bepinex.dev/projects/bepinex_be)
   and extract it into the game folder (the one with `LumenTale Memories of Trey.exe`).
2. Start the game once and close it. The first start is slow (about a minute) because BepInEx generates its files.
3. Put `LumentaleModMenu.dll` (from the [Releases](../../releases)) in `BepInEx\plugins\`.
4. Optional: hide BepInEx's black console window by setting `Enabled = false` under `[Logging.Console]` in `BepInEx\config\BepInEx.cfg`.

On Windows 11, if **Smart App Control** is on, it may block BepInEx because it isn't signed.

**Uninstall:** delete `BepInEx\plugins\LumentaleModMenu.dll` (or all of BepInEx: `BepInEx\`, `dotnet\`, `winhttp.dll`, `doorstop_config.ini`), or use *Verify integrity of game files* in Steam.

**Back up your save** before using any mod. Saves are in `%USERPROFILE%\AppData\LocalLow\Beehive Studios\LumenTale Memories of Trey\`.

## Build

`dotnet build -c Release` in `src` (needs the .NET 8 SDK and the game with BepInEx already started once, for the references in `BepInEx\interop`).
Set `GameDir` in `src\LumentaleModMenu.csproj` if your game is installed somewhere else.

## Technical notes

- The game strips `GUI.TextField` and `GUI.BeginScrollView`, so search and scrolling lists are drawn by hand.
- While the menu is open the game's input maps are disabled, so clicks don't throw the Holoken.
- Harmony hooks: catch rate and catch success, `GameEventMaster.OnExpGainCalculation` (EXP), `Battle.ProcessEscapeAction` (escape),
  `WildAnimonController.OnTriggerEnter` and the wild AI tasks `SeekPlayer` / `AttackPlayer` (encounters). Everything else only changes data.
- The live clock is `DaylightController.DayTime` (hours 0-24); `GameState.DayTime` is the saved one.
- Tested on the Steam build 25758599 (v1.0.1.2.1373). A game update can break it.

Not affiliated with Beehive Studios.
