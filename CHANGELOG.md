# Changelog

## 3.2.1

### Fixed
- **Filling the storage did not reach every unloading dock.** The game creates the silo of a dust collector (where vehicles are unloaded) only when a vehicle is unloaded there for the first time. A dock that was never used was missing from the Storage page, so "Fill storage" left it empty. Such docks are now listed (Mk 1: 6,000 kg, Mk 2: 12,000 kg) and can be filled; the entry is written only once the dock holds something. Checked in the game.

## 3.2.0

Checked with Steam build 27529147: the save format is the same as in 1.1.1.

### Added
- New **Achievements** page: all 52 achievements with what they ask for and when you got them. Mark them one by one or all at once; filter by locked, marked and unlocked.
- The editor does not talk to Steam. The game keeps its own list of reached achievements next to its settings; the editor adds to that list, and the game reports them to Steam itself at its next start. Until then you can take them back.
- The old list is backed up in `EditorBackups\achievements` before every change. The page also works without a save game.
- Goals of the same kind belong together: marking "Collect 1,000 kg" also marks 10 kg and 100 kg, because the game would reach them anyway.
- Linux build: same page, through the registry file of the Proton prefix. Not tested on a real Linux system yet.

## 3.1.0

Checked with Moon Sweepers 1.1.1 (Steam build 27515146).

### Changed
- The **Research** page is now a tree like in the game's lab: one tab per material, lines from each project to what builds on it, and a panel with what a project unlocks, needs and leads to. Click a needed project to jump to it.

### Fixed
- **Belts stayed at their old Mark after finishing the belt research.** Research only lets you buy an upgrade; the belts also need "Belt Motors". Finishing research now sets all upgrades it unlocks (belts, jetpack, helmet lamp, tool belt, ...). This can be switched off. If the research was already finished, the project's panel says what is missing and sets it with one click.
- The same tool could be put into two hotbar slots. The game refuses such a save; a tool now moves to the new slot.
- Removing objects left references behind (rotation, things standing on them, "robot switched off"), which the game can refuse. They are removed as well.
- Projects finished in the editor are taken off the lab's automatic research queue.
- Tool containers have the levels 0 to 3; a tool without a container upgrade was shown as level 1.
- A tool in a hotbar slot that is still locked could not be used in the game. The Tool Belt is raised to match.
- The equipped tool is always the one in the active slot, as in the game.
- Worlds with several players: tools, container levels and upgrades can be lowered or removed again.

### Added
- Before writing, the editor checks the new save against rules the game uses when loading. If it would be refused, nothing is written.
- Linux build: same changes; passes the automated UI test but is not tested on a real Linux system yet.

## 3.0.0

Support for Moon Sweepers 1.1 (17 December 2026), backups that can always be restored, and a completely new design.

- **Saves of game version 1.1** can be opened and edited. The game now keeps its worlds in `slot-normal-N` / `slot-creative-N` and splits a save into sections with their own checksums, partly in separate files; version 2.2.0 did not find these worlds at all. Worlds are listed with the name you gave them. Old worlds (up to 1.0.7) are still listed and work as before.
- **Backups are complete now.** Most of the terrain is stored in separate files next to the save, and the game deletes the ones its current save no longer uses. Editor backups did not include them, so restoring an older backup could bring back a moon with missing terrain. A backup now contains everything that belongs to the save: terrain and data files (kept once per slot), player positions, robots, milestones, drawings and the world settings.
- Restoring checks first whether everything is there. Backups of older editor versions are marked "without terrain files"; the editor says how many files are gone and asks before restoring. Files still found in the game's own full backups are used. A backup that the game could not open is refused and the current save stays as it is.
- Restored files get the current date, so that Steam Cloud does not take them for outdated. An outdated `live.moon` (play time and positions) is no longer left next to an older save.
- If a save cannot be read, the Backups tab stays available.
- **New design**: dark HUD look with a sidebar instead of the tab row. Pages are split into titled sections with icons, colours and progress; levels are shown as segments you can click; upgrades and research projects come with the game's own explanation, and research shows which project is needed first.
- The window can be used down to 1140 × 680.
- New **Overview** page: how much of the moon is cleaned, research, upgrades and tools at a glance, plus one-click actions for the most common edits.
- Upgrades now have the names the game uses (for example "Wide Heads" instead of "Sweep width").
- New **Research** tab (1.1): all 47 research projects, one by one or all at once. Ticking a project also finishes the ones it needs. The world's difficulty (relaxed, standard, challenging) can be changed there too.
- New tools: Angle Vacuum, telescopic brush, hand vacuum Mk I and Mk II, Robot Controller. New upgrade nodes: belt motors, backpack, minimap. New vehicles: moon dirt bike, crater crawler and Leviathan (which has no upgrades). New building types are listed with their names on the Objects page (called World before).
- The upgrade tree knows the game's maximum of every node (the game lowers higher values when loading), with a new "All to max" button.
- Vehicles with certain upgrade levels (for example only Cruise Control as the last one installed) could make the whole vehicle list disappear from the Vehicles page. They were never removed from the save; the list is now read correctly. Should a list ever not be readable again, the tab says so.
- Removing objects from a world that was taken over from 1.0.7 also removes them from the game's list of old buildings. Without that the game refuses the save.
- The two "earned" statistics were named wrongly: they are kilograms (delivered and launched dust). The game does not load a save in which more is pending than was delivered, so the editor keeps these numbers consistent when saving.
- Paths are shown with `%USERPROFILE%` (Windows) or `~` (Linux) instead of the real user folder.
- Linux build: same changes; passes the automated UI test but is not tested on a real Linux system yet.

## 2.2.0

Vehicle upgrades, removing vehicles and objects placed in the world.

- New **Vehicles** tab: every vehicle you own (push sweeper, ride-on sweeper, crew transport, lunar sweeper, mega vacuum rover) with its own 7 upgrades: Tuned Motors, Big Hopper, Turbo Kit, Cruise Control, Suction Control, Quick Release and Floodlights. Set each level with − / +, or "All to max" per vehicle or for all vehicles. Upgrades a vehicle doesn't have (the crew transport has no hopper) are greyed out.
- Only the upgrade levels are changed; position, odometer and everything else of the vehicle stays as it is. Vehicles themselves are still bought in the game.
- Vehicles can be removed: tick "Remove vehicle when saving" on its card. The vehicle and its hopper contents are taken out of the save (no refund).
- New **World** tab: everything placed in the world (J.O.O.N.A.S., robot vacuums, packagers, solar panels, presses, …) with type and position. Mark objects and they are removed when saving; the editor asks before it saves and makes a backup first. For now J.O.O.N.A.S., robot vacuums Mk I/II and packagers can be removed, together with their storage and robot position (`robot_poses.moon`, which is now also backed up and restored). Other types are listed but locked until their save data is fully known.
- The storage type "Garage storage" is now called "Vehicle hopper" (that's what it is).
- Tested in the game on Windows 11 (vehicle levels and removed J.O.O.N.A.S. load correctly).
- Linux build: same changes; passes the automated UI test but is not tested on a real Linux system yet. Reports are welcome through the "Linux test report" issue form or the Posts tab on Nexus.

## 2.1.0

Saves from modded games, the Mars Sweepers mod, and belts with bends.

- **Mars Sweepers** (Nexus mod 148): Mars save slots are listed below the Moon slots as "Mars · Slot N" and can be edited like Moon saves. Editor backups for them go to `EditorBackups\mars-slot-N`. The mod's `mars-production.json` is linked to the new save automatically (otherwise the mod rejects it with "production file does not match this save") and is backed up and restored together with it.
- Saves with conveyor belts that have bends could not be opened ("Player data not found", reading stopped in section "rotations"). Since the 16 November update each belt stores a list of extra points, which is empty for straight belts; the editor now reads that list.
- Saves that contain tools or upgrades added by mods could not be opened ("Player data not found"). The editor now accepts mod ids with upper case, several dots, `:` or `-`.
- Entries from mods are kept as they are: their levels are only changed when you change them yourself, and "Unlock all" / "All to max level" / the "All …" tree buttons only touch the game's own tools and upgrades.
- Tools and upgrades added by mods carry a yellow **MOD** tag (with a tooltip) in the Tools and Upgrade tree tabs, and are marked "· Mod" in the hotbar lists.
- If a save still cannot be read, the error now names the section where reading stopped, so it can be reported.
- Tested on Windows 11 with Mars Sweepers 0.1.1, Belt Overdrive 1.0.1 and Titan Broom 1.0.0 (edited saves load in the game), see the README.
- Linux build: same changes; passes the automated UI test but is **not tested on a real Linux system yet**. Reports are welcome through the new "Linux test report" issue form.

## 2.0.1

Fix for the Moon Sweepers update of 16 November 2026 (Steam build 26682829).

- Saves written by the new game version could not be opened ("Player data not found"). The game now stores 2 more bytes per conveyor; the editor reads both the old and the new layout.
- Windows and Linux build

## 2.0.0 – Linux build

Separate Linux build of 2.0, made on request of a user. Not tested on Linux at release; Linux players have since reported that it works. The Windows build is unchanged.

- Avalonia UI with the same tabs and functions as the Windows build
- Finds the save in the Proton prefix of every Steam library (normal, Flatpak, Snap); otherwise "Choose save folder …"
- Detects the running game under Proton
- Single self-contained file for x86-64 (`MoonSweeperEditor-linux-x64.tar.gz`)

## 2.0.0

Rewrite. 1.0 could only change the money; 2.0 reads the whole player block of the save.

### New

- **Tools**: own any tool, set tool levels (1–3), equipped tool, hotbar slots and active slot
- **Upgrade tree**: all 22 nodes, single steps or all at once
- **Storage & robots**: contents of silo, garage storage, robots, robot docks and dust catchers, with filter and fill/empty
- **Money**: other accounts, pending kilograms and lifetime statistics besides the team balance
- **Backups tab**: list of all backups, restore any of them (not just the latest), manual backup
- **Advanced tab**: export the decompressed save as `.bin` and import an edited one (size and SHA256 are recalculated)
- Warning banner and save lock while the game is running
- Refuses to overwrite a save the game wrote after the editor loaded it
- New icon, new dark layout with tabs and a dark Windows title bar
- Command-line options `--root`, `--lang`, `--mask-user`, `--snapshot`

### Changed

- English is now always the default language; German stays available through the flags and is remembered
- The exe is now `MoonSweeperEditor.exe` (was `MoonSaveEditor.exe`)
- The save is parsed structurally and only written if the result parses again; unknown data is copied byte for byte
- The lifetime statistics in front of the wallet are recognised in both layouts the game uses (with and without per-player entries)
- Settings are stored in `%APPDATA%\MoonSweeperEditor\settings.json`

### Unchanged

- Backups still go to `MoonSweepers\EditorBackups\slot-N\`, so backups made by 1.0 can be restored
- `slot.json` (main-menu preview) is still updated with the new balance

## 1.0.0

- Lists all save slots and changes the team balance
- Recalculates SHA256 and size so the game accepts the file
- Automatic backup before every change, restore of the latest backup
- Dark theme, German/English UI
