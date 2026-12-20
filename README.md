# Moon Sweepers Savegame Editor

Save game editor for **Moon Sweepers** (DragDropGames, Unity IL2CPP, Steam app 5335510). Edits money, tools, the upgrade tree, vehicle upgrades and storage contents, removes vehicles and placed objects, unlocks achievements, and writes the save so the game accepts it. One self-contained exe with a dark theme, English and German UI.

Unofficial fan tool, not affiliated with DragDropGames.

[![Latest release](https://badgen.net/github/tag/Yukitus86/moon-sweepers-save-editor?label=release&color=blue)](../../releases/latest)
[![Downloads](https://img.shields.io/github/downloads/Yukitus86/moon-sweepers-save-editor/total)](../../releases)
![Windows x64](https://img.shields.io/badge/Windows-x64-0078D6)
![Linux x64](https://img.shields.io/badge/Linux-x64-FCC624)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)

> [!TIP]
> **✔ Update 3.2.1: unloading docks**
> Unloading docks that were never used can now be filled too. Before, "Fill storage" skipped them. See [3.2.1](../../releases/tag/v3.2.1).
>
> **3.2.0: achievements**
> New **Achievements** page: see all 52 achievements and mark the ones you want. The game unlocks them at its next start. See [3.2.0](../../releases/tag/v3.2.0).
>
> **3.1.0: research tree, and belts up to Mk 8**
> The **Research** page is a tree like in the game's lab. Finishing research now also sets the upgrades that go with it: before, conveyor belts stayed at their old Mark (e.g. Mk 4) even with all research done. Also fixes edits that could make the game refuse a save. See [3.1.0](../../releases/tag/v3.1.0).
> Checked in the game with Moon Sweepers 1.1.1 (Steam build 27515146). Version 2.2.0 and older do not see 1.1 worlds.

> [!NOTE]
> **🐧 Linux players: does 3.2.1 work for you?**
> I can't test Linux myself. Please fill in the short [Linux test report](../../issues/new?template=linux-test-report.yml), **also when everything works**. Then I can mark it as tested in the [Linux](#linux) section. Thanks!

![Overview page](docs/overview.png)

## Features

| Page | What you can change |
|------|---------------------|
| **Overview** | Your world at a glance: cleaned share of the moon, research, upgrades, tools, vehicles, storage; quick actions for the most common edits |
| **Money** | Team balance with quick buttons, other accounts, pending kilograms, delivered and launched dust |
| **Tools** | Own any tool (unlock all), container levels 0–3, equipped tool, the 6 hotbar slots and the active slot; tools added by mods are shown too |
| **Upgrades** | All 25 nodes of the upgrade tree (cleaning, economy, gear, suit, logistics), one by one or all at once, up to the game's maximum; nodes added by mods are shown too |
| **Research** | The research tree of version 1.1 with all 47 projects: what each one unlocks, needs and leads to; finish them one by one (with the projects they need and the matching upgrades) or all at once; the world's difficulty |
| **Vehicles** | Upgrade levels of every owned vehicle (Tuned Motors, Big Hopper, Turbo Kit, Cruise Control, Suction Control, Quick Release, Floodlights), all to max, remove a vehicle |
| **Objects** | Everything placed in the world with type and position; remove J.O.O.N.A.S., robot vacuums Mk I/II and packagers together with their storage |
| **Storage** | Contents of the unloading docks, vehicle hoppers, robots, robot docks and dust catchers; filter, fill, empty |
| **Achievements** | All 52 achievements with description and date; mark one or all, the game unlocks them at its next start |
| **Backups** | Automatic, complete backup before every save (terrain files included), manual backup, restore any backup |
| **Raw data** | Export the decompressed save as `.bin` (hex editing) and import it again |

Also:

- Lists every save slot with balance, regions, play time and last played date, including the slots of the [Mars Sweepers](https://www.nexusmods.com/moonsweepers/mods/148) mod
- Size and SHA256 checksum are recalculated, so the game does not fall back to `session.moon.bak`
- Only writes a save if the edited data parses again and passes rules the game checks when loading; anything the editor does not understand is copied byte for byte
- Refuses to save while the game is running, or when the game wrote the save after the editor loaded it
- English (default) and German, switchable with EN / DE at the top right
- Single exe, no installation, no .NET runtime needed

| Research | Upgrades | Tools |
|----------|----------|-------|
| ![Research page](docs/research.png) | ![Upgrades page](docs/upgrades.png) | ![Tools page](docs/tools.png) |

| Vehicles | Objects | Storage |
|----------|---------|---------|
| ![Vehicles page](docs/vehicles.png) | ![Objects page](docs/objects.png) | ![Storage page](docs/storage.png) |

![Achievements page](docs/achievements.png)

German UI: [docs/overview-de.png](docs/overview-de.png)

## Mods

Saves from modded games can be edited. The tests below were made with editor 2.1.0 before game version 1.1 and have not been repeated since; a mod may first need an update for 1.1. Version 2.1.0 was tested with these mods (Windows 11, Moon Sweepers Steam build 26682829 from 16 November 2026, BepInEx 6.0.0-be.791 with the [MoonSweepers BepInEx Patcher](https://www.nexusmods.com/moonsweepers/mods/9) 1.0.2):

| Mod | Test | Result |
|-----|------|--------|
| [Mars Sweepers](https://www.nexusmods.com/moonsweepers/mods/148) 0.1.1 | Mars slots listed as "Mars · Slot N", values changed in the editor, save loaded in the game | ✅ works |
| [Belt Overdrive](https://www.nexusmods.com/moonsweepers/mods/35) 1.0.1 | Upgrade `mod.belt.speed` shown with the MOD tag, level changed in the editor, new belt speed active in the game | ✅ works |
| [Titan Broom](https://www.nexusmods.com/moonsweepers/mods/92) 1.0.0 | Tool `titan_broom` bought in the game, shown with the MOD tag, removed in the editor, gone in the game | ✅ works |

How mods are handled:

- Tools and upgrades that a mod adds get a yellow **MOD** tag. Their id is shown as the name, because the editor cannot know the mod's display name.
- Their levels stay exactly as saved unless you change them yourself. "Unlock all", "All to max level" and the "All …" buttons on the Upgrades page only touch the game's own tools and nodes; the maximum level of a mod upgrade is set by the mod.
- **Mars Sweepers** links its `mars-production.json` to the SHA256 of the save and refuses a save that does not match ("production file does not match this save"). The editor updates that link when it saves, and backs up and restores the file together with the save. Backups of Mars slots go to `EditorBackups\mars-slot-N`.
- Other mods should work as long as they store their data like the game does. If a save cannot be opened, the error names the section where reading stopped; please [open an issue](../../issues) with that line and the list of your mods.

## Usage

1. Download `MoonSweeperEditor.exe` from the [latest release](../../releases/latest) (Windows 10/11 x64). If your antivirus deletes it, see [Antivirus deleted or blocked the exe](#antivirus-deleted-or-blocked-the-exe).
2. Close the game.
3. Start the editor, pick your world at the top, change what you want, click **Save** (top right).

Before every save the editor copies the slot to `%USERPROFILE%\AppData\LocalLow\DragDropGames\MoonSweepers\EditorBackups\`. The **Backups** page restores any of them.

The game keeps most of the terrain in separate files and deletes those its current save no longer uses. Since 3.0.0 a backup contains them (once per slot, in the folder `chunks`; keep that folder together with the backups). Backups of older editor versions are listed as "without terrain files"; before restoring one, the editor checks how many files are gone and asks.

Notes:

- Container levels of tools go from 0 to 3. Research only allows buying an upgrade in the game; the editor sets the matching upgrades together with the research (switch on the Research page). Each upgrade node goes up to the game's own maximum; the game lowers anything above when loading.
- Vehicles are bought in the game; the editor only changes their upgrade levels or removes them (no refund).
- Other placed objects (solar panels, presses, pressure chambers, capsule catchers, garages) are listed on the Objects page but locked, because they have more save data that is not fully known yet.
- Achievements are not part of a save. The game keeps its own list of reached ones (Windows registry, under Proton in `user.reg` of the prefix) and reports what Steam does not have yet right after it starts. The editor only changes that list, with the game closed; it never connects to Steam. Marked achievements can be taken back until the game starts, after that they stay on your Steam profile.
- `slot.json` is only the main-menu preview. The editor updates its `dollars`; play time there is overwritten by the game.

## Antivirus deleted or blocked the exe

Some antivirus programs quarantine or delete `MoonSweeperEditor.exe` right after the download or on the first start. This is a **false positive**. Typical names are `Trojan:Win32/Wacatac.B!ml`, `IDP.Generic` or `Gen:Variant…`; the `!ml` / `Generic` part means a machine-learning guess, not a known virus.

Why it happens:

- The exe is not code-signed (a certificate costs money every year).
- It is a new file with few downloads, so it has no "reputation" yet.
- It is a self-contained single-file .NET app with compressed contents. To a heuristic scanner that looks similar to a packed program.

Check it yourself:

- [VirusTotal scan of `MoonSweeperEditor.exe` v2.0.0](https://www.virustotal.com/gui/file/c067c3b687ac149f83a447c4c69465a7338470590b0f1a633d0c6b96ae8a375c/detection): 0 of 69 scanners flagged it (November 2026).
- Compare the SHA256 with the one in the [release notes](../../releases/latest). In PowerShell: `Get-FileHash .\MoonSweeperEditor.exe`
- Or don't trust the exe at all and [build it yourself](#build) from this source code.

Get the file back:

- **Windows Defender:** Windows Security → Virus & threat protection → **Protection history** → click the entry → Actions → **Restore**. To stop it from happening again: Virus & threat protection settings → **Exclusions** → Add an exclusion → Folder → pick the editor's folder.
- **Other antivirus (Avast, AVG, Norton, Bitdefender, Kaspersky …):** open its quarantine (sometimes called "virus chest"), restore the file and add an exception for it or its folder.
- **"Windows protected your PC"** (SmartScreen, blue window): click **More info → Run anyway**. That is only a warning, nothing is deleted.

Only exclude this one file or folder. Do not turn your antivirus off.

You can help: report the false positive to your antivirus vendor, for Windows Defender at <https://www.microsoft.com/en-us/wdsi/filesubmission> ("Incorrectly detected as malware"). Every report makes it less likely for the next user.

<details>
<summary>🇩🇪 Deutsch: Antivirus hat die exe gelöscht oder blockiert</summary>

Manche Virenscanner löschen `MoonSweeperEditor.exe` direkt nach dem Download oder beim ersten Start oder schieben sie in die Quarantäne. Das ist ein **Fehlalarm**: Die exe ist nicht signiert, noch neu (wenig Downloads) und eine gepackte .NET-Einzeldatei. Bei [VirusTotal](https://www.virustotal.com/gui/file/c067c3b687ac149f83a447c4c69465a7338470590b0f1a633d0c6b96ae8a375c/detection) meldet keiner der 69 Scanner etwas.

- **Windows Defender:** Windows-Sicherheit → Viren- & Bedrohungsschutz → **Schutzverlauf** → Eintrag anklicken → Aktionen → **Wiederherstellen**. Danach unter Einstellungen für Viren- & Bedrohungsschutz → **Ausschlüsse** → Ausschluss hinzufügen → Ordner → den Ordner des Editors wählen.
- **Andere Virenscanner:** Quarantäne öffnen, Datei wiederherstellen, Ausnahme für die Datei oder den Ordner anlegen.
- **„Der Computer wurde durch Windows geschützt“:** **Weitere Informationen → Trotzdem ausführen**.

Nur diese eine Datei bzw. diesen Ordner ausnehmen, den Virenschutz nicht ausschalten. Wer der exe nicht traut, kann sie aus dem Quellcode selbst bauen (siehe [Build](#build)).

</details>

## Linux

A separate Linux build, made on request of a user. The automatic backups work the same way as on Windows.

| Version | Linux status |
|---------|--------------|
| 3.2.1, 3.2.0, 3.1.0, 3.0.0 | ☐ **not tested yet**: same code as the tested Windows build and the automated Linux UI test passes, but nobody has tried it on a real Linux system |
| 2.2.0, 2.1.0 | ☐ not tested yet |
| 2.0.1 | ☑ works, reported by Linux players on Steam |

**Please report back.** If you use the editor on Linux (or a Steam Deck), [fill in the short Linux test report](../../issues/new?template=linux-test-report.yml), also when everything works. Once a report confirms 3.2.1, the box above gets ticked.

1. Download `MoonSweeperEditor-linux-x64.tar.gz` from the [latest release](../../releases/latest).
2. Close the game, then:
   ```
   tar -xzf MoonSweeperEditor-linux-x64.tar.gz
   ./MoonSweeperEditor
   ```

- x86-64 desktop Linux (X11 or XWayland); the Steam Deck in desktop mode should work too. Uses the usual desktop libraries (fontconfig, ICU).
- Moon Sweepers is a Windows game, so on Linux it runs through Steam Play (Proton) and saves into its Wine prefix. The editor searches every Steam library (normal, Flatpak and Snap Steam) for
  `steamapps/compatdata/5335510/pfx/drive_c/users/steamuser/AppData/LocalLow/DragDropGames/MoonSweepers`.
  If it finds nothing, click the folder button with the plus at the top and select the `MoonSweepers` folder; the choice is remembered.
- Same pages and functions as the Windows build. The UI is made with Avalonia instead of WPF, so it looks slightly different.
- Settings are stored in `~/.config/MoonSweeperEditor/settings.json`.

## Save format

Saves live in `%USERPROFILE%\AppData\LocalLow\DragDropGames\MoonSweepers\MoonSessions\slot-N\<account hash>\session.moon` (Mars Sweepers mod: `...\MoonSweepers\MarsSweepers\Release\saves\slot-N\<account hash>\session.moon`, same format):

```
"1PCM" | uint32 rawSize | byte 0x40 | 64 hex chars = SHA256(raw) | gzip(raw)
```

Since game version 1.1 the worlds are in `slot-normal-N` and `slot-creative-N`, and the decompressed data is a directory of sections:

```
int32 49, string identity, int32 seed, string settings JSON, int32 regions,
int32 n × (int32 id, int32 schema, byte flags, byte codec, int64 revision, int32 plain size, int32 stored size,
           32 bytes SHA256(stored bytes), stored bytes unless external),
32 bytes SHA256(everything before)

flags  1 required, 2 external: stored in chunk_group_<sha256>.moon next to the session
codec  0 plain, 1 gzip
ids    10 statistics, wallet, inventories · 11 piles · 12 buildings · 13 hotbars, canisters · 14 conveyors · 15 rotations
       16 tool levels, tree, players · 17 machines · 18 scores, radio, vehicles · 19 packs, creative, difficulty
       21 research · 41 buildings taken over from 1.0.7 · 100–107 terrain
```

Sections 10–18 joined in this order have the layout described below, with small additions to conveyors and rotations. A finished research project is the tree node `research.<project>` of player `local` ([Core/Manifest.cs](src/MoonSweeperEditor/Core/Manifest.cs), [Core/ResearchState.cs](src/MoonSweeperEditor/Core/ResearchState.cs)).

The decompressed data of older saves is written with .NET `BinaryWriter` (7-bit length-prefixed UTF-8 strings, decimals as lo/mid/hi/flags). After the terrain and region data comes the player block the editor works on:

```
stats        bool 1, double delivered kg, int32 n × (string player, double carried kg), double launched kg
wallet       int32 n × (string owner, decimal dollars, decimal pendingKilograms)
inventories  int32 n × (string owner, int32, int32 m × (string tool, int32))
piles        int32 nextId, int32 n × (int32, string, 57 bytes)
buildings    int32 nextId, int32 n × (int32 id, string owner, 3 × float pos, float yaw, 12 bytes, int32 kind)
hotbars      int32 n × (string owner, int32 selected, int32 m × string tool)
canisters    int32 n × (string key, double amount, double capacity)
conveyors    int32 nextId, int32 n × (int32, string, 48 bytes, byte k, k × 24 bytes, byte)
             k = extra points of a belt with bends (0 for straight belts); before the game update of 2026-11-16 only the 48 bytes
rotations    int32 n × 24 bytes, int32, int32
tool levels  int32 n × (string owner, string equipped, int32 m × (string tool, int32 level, double))   sorted by tool id
tree         int32 n × (string owner, int32 m × (string node, int32 level))
```

Further behind the block (found by its exact layout) is the vehicle list:

```
vehicles     int32 n × (int32 garage, byte kind, string owner, string ownerName, byte, string driver,
                        3 × float position, 4 × float rotation, double odometer, byte m, m × byte level)
             kind 0 push sweeper, 1 ride-on sweeper, 3 dirt bike, 4 crew transport, 9 crater crawler, 20 lunar sweeper,
                  21 mega vacuum rover, 22 Leviathan (no upgrades)
             levels in this order (max): motor 3, hopper 3, turbo 2, cruise 1, suction 3, unload 2, lights 2
```

Building kinds are constants from the game code, e.g. 10 packager, 91/92 robot vacuum Mk I/II, 93–95 solar post/twin/tracker, 96 pressure chamber, 97 stone press, 98 garage, 99 J.O.O.N.A.S., 100 capsule catcher. A robot home (91, 92, 99) also owns the canisters `robot/<id>` and `robotdock/<id>` and an entry in `robot_poses.moon` next to `session.moon`:

```
"RPOS" | int32 1 | int32 n × (int32 id, 6 × float)
```

Tool and node ids are short ASCII names: the game uses e.g. `nailbrush` or `logi.transfer`, mods add their own such as `titan_broom` or `mod.belt.speed`. Everything before and after the block (terrain, robots, scores, landmarks) is kept unchanged, except for the vehicle levels and removed vehicles. Offsets move between saves, so the block is located through the `team` wallet entry, and a match only counts if it re-serializes byte for byte ([Core/SessionData.cs](src/MoonSweeperEditor/Core/SessionData.cs)). The ids of tools and upgrade nodes come from the string literals in `global-metadata.dat` ([Core/GameData.cs](src/MoonSweeperEditor/Core/GameData.cs)).

## Build

```
cd src/MoonSweeperEditor
dotnet publish -c Release -o ../../publish
```

Self-test, read-only on the given folders (parse, byte-identical round trip, edit + re-encode in memory):

```
cd tests/SelfTest
dotnet run -c Release -- "%USERPROFILE%\AppData\LocalLow\DragDropGames\MoonSweepers"
```

`dotnet run -c Release -- --e2e <folder>` exercises the write path (backup, write, stale-save check, restore), and `--restore <folder>` restores a backup after every file it needs was deleted, as the game does it. Only run them on a **copy** of the save folder. `--achievements` lists the achievements as the editor sees them and changes nothing.

Linux build (single file, self-contained):

```
dotnet publish src/MoonSweeperEditor.Linux -c Release -r linux-x64 -o publish/linux
```

Without `-r` it builds for the current OS, so the Linux UI can be tried on Windows too. `tests/LinuxUiTest` drives that UI headless on a **copy** of the save folder (edit, save, check the file): `dotnet run -- <copy of the MoonSweepers folder>`.

Command-line options of the editor, mainly for testing and screenshots:

| Option | Effect |
|--------|--------|
| `--root <folder>` | Use another MoonSweepers data folder (e.g. a copy) |
| `--lang en\|de` | Language for this run |
| `--mask-user` | Hide the Windows user name, the account folder and the player name (for screenshots) |
| `--snapshot <folder>` | Render every page to PNG and exit |

## Layout

| Path | Purpose |
|------|---------|
| `src/MoonSweeperEditor/Core/MoonContainer.cs` | Read/write the 1PCM container |
| `src/MoonSweeperEditor/Core/Manifest.cs` | Sections and external files of 1.1 saves |
| `src/MoonSweeperEditor/Core/SessionData.cs`, `ResearchState.cs` | Locate, parse and rebuild the player block |
| `src/MoonSweeperEditor/Core/SaveSlot.cs`, `SaveStore.cs` | Slots, `slot.json`, backups, safe writing |
| `src/MoonSweeperEditor/Core/GameData.cs`, `GameArt.cs`, `Loc.cs` | Tool/node ids and names, icons and colours, English/German texts |
| `src/MoonSweeperEditor/Core/Achievements.cs`, `GamePrefs.cs` | The game's list of achievements and where it is stored |
| `src/MoonSweeperEditor/MainWindow.xaml` | UI; `Themes/Hud.xaml` holds the dark theme, `Ui/` the custom controls (cards, icons, level bars, moon gauge) and dialogs |
| `src/MoonSweeperEditor.Linux` | Linux build (Avalonia UI, save folder search under Proton); uses the same `Core/` |
| `tests/SelfTest` | Parser and write-path checks |
| `tests/LinuxUiTest` | Headless test of the Linux UI on a save copy |

See [CHANGELOG.md](CHANGELOG.md) for what changed since 1.0.

## License

MIT, see [LICENSE](LICENSE).
