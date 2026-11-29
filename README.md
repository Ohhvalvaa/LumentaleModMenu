# LumentaleModMenu

In-game mod menu for **LumenTale: Memories of Trey** (Steam), made as a BepInEx 6 IL2CPP plugin.
Press **F9** to open and close it.

The menu is one scrolling window with collapsible sections, in the style of REFramework (Monster Hunter Rise / Wilds),
in a black / white / grey palette. Drag the bottom-right corner to resize it. **Font size** at the top (`<` / `>`, 10-28, 16 = normal)
makes everything inside bigger or smaller while the window keeps its size. Checkboxes show a white check when on and a grey X when off.

**Every game start is vanilla**: all options are off and all multipliers are x1. Tick **Always remember my changes**
at the top of the menu to keep your settings (and the window and font size) after restarting the game.

The idea is quality of life, not breaking the game: everything goes through the game's own functions and data,
so you never get impossible moves, abilities, types or test items.

## What's in it

The menu has 5 sections, grouped by context.

| Section | Options | How it stays "legal" |
|---|---|---|
| **Catching & Dex** | Sure catch (every Bilia catches); auto scan of the AniWiki; **always new cards** from card packs | Bilias are still used up; scanning uses the game's own `AniWikiInfo.Scan`; a duplicate card is swapped for one you don't have **from the same pool** (same pack, rarity slot and weights), Kickstarter pools untouched |
| **World → Exploration** | Walking speed x1 / x1.5 / x2 / x3; turn wild encounters off | Only Trey, never in battle; with encounters off you can still start battles yourself, story and event animon always work |
| **World → Time & weather** | Jump to the start of morning (06:00), day (10:00), evening (18:01) or night (21:01); pick the weather (the lit button is the weather now; click the game's own weather again to give it back to the game) | Times are the game's own phase boundaries; only the weathers the current map can really have, until you leave the map |
| **World → Spawns & Lost** | Lost chance: 0.01% (the game's own chance, 1 in 8.192, untouched) or 5-100%; pick which animon spawns: **the 134 animon of the dex**, one entry each, plus the regional forms (Felicis / Furor / Mestus / Horrens / Sereum) as separate entries; ability, mode and boss forms are left out; in dex order; respawn the wild animon around you | The game's own spawn areas, at the zone's level |
| **Battle** | Always escape; battle speed x1-x3; EXP x1-x10; money x1-x10 and item drops x1-x5 | Escape works like the "Way Out" ability, only where fleeing is allowed; battle speed only during battles; EXP, money and drops go through the game's own boost events (the same ones as the EXP / Money Boost / Drop Boost camp effects), level cap still applies, spending is never multiplied |
| **Party** | Heal the whole party or one animon; instant Anispace training; levels (+1 / +5 / +10, also past the story level cap, up to 100), affection, innate points, ability, hidden type, moves | The game's own full heal; levels through real EXP (moves and evolutions as usual); only what the species can have; only moves it can learn now |
| **Inventory** | Money (+10.000 / +50.000 / +100.000); sure crafting; unlock all recipes; add items; add furniture one by one or **x1 / x10 / x50 of every piece** | Key/quest and test items are never listed; furniture goes to the Anispace furniture storage with the game's own `AddFurniture` |

Changes apply right away. To keep them, save the game as usual.
Settings are stored in `BepInEx\plugins\LumentaleModMenu\impostazioni.txt` (only when "Always remember my changes" is on). F10 writes a read-only diagnostic file (`diagnosi.txt`).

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

- The game strips `GUI.TextField` and `GUI.BeginScrollView`, so the scrolling window, collapsible sections, search boxes and lists are drawn by hand.
- The game renders in linear colour space: UI colours are converted (`Color.linear`) so they look as intended.
- While the menu is open the game's input maps are disabled, so clicks don't throw the Holoken.
- Harmony hooks: catch rate and catch success, `GameEventMaster.OnExpGainCalculation` (EXP), `Battle.ProcessEscapeAction` (escape),
  `WildAnimonController.OnTriggerEnter` and the wild AI tasks `SeekPlayer` / `AttackPlayer` (encounters), `EntityController.get_SpeedMultiplier` (walking),
  `CraftingProjectData.GetSuccessRate` (crafting), `CardPoolData.EvaluateCardByPoolAndWeight` / `EvaluateCardByDropInfo` (card packs).
  Money and drops use the game's `Player.OnBeforeChangeMoney` / `OnBeforeEvaluateDrops` multiplier events. Everything else only changes data.
- `TrainingFacilityData.DecreaseTime` is deliberately NOT hooked: it is too small to hook safely and crashes the game.
- The live clock is `DaylightController.DayTime` (hours 0-24); `GameState.DayTime` is the saved one.
- Tested on the Steam build 25758599 (v1.0.1.2.1373). A game update can break it.

Not affiliated with Beehive Studios.
