# Mars 2080

**Build a colony. Hold the ice. Win the red planet.**

Mars 2080 is a real-time strategy game for Windows, with an experimental Linux version, in the spirit of the classic base-building RTS games.
Two factions build colonies on Mars, mine ice, iron and silicon, research new technology and fight for
the planet, against the AI or against friends on the local network.

![A colony at dawn](Docs/screenshots/colony.jpg)

> **Status:** version 1.0.0, the first final release. The Linux version is still experimental.

## Features

- **Two factions** with their own look and strengths
  - *Tharsis Consortium*: economy and drones, with the Drone Swarm and the four-legged Security Mech
  - *Solar Union*: fortifications and heavy vehicles, with the Siege Tank and the Mobile Outpost
- **A living colony:** colonists visibly drill, carry and build. Buildings need power from Solar Arrays,
  reactors or geothermal plants, and people need oxygen from electrolysed ice
- **Fifteen unit types** with clear counters: colonists, Riflemen, Rocket Troopers, Snipers, rovers, drones, mechs and tanks.
  Formations (line, block, wedge), stances and attack-move are available, and transports and Shelters carry troops
- **Research tree** in four branches with visible upgrades on the models
- **Four ways to win**, each switchable: destroy the enemy, finish and hold the Terraforming Tower,
  hold the ice fields, or lead on points when time runs out
- **Mars as an opponent:** day and night, sandstorms that roll across the map as a wall, and solar storms
  that ground drones and silence turrets
- **AI opponent** in three levels (Easy, Normal, Hard) and three personalities (aggressive, economic,
  fortress builder). It plays by your rules, without extra resources or sight through the fog of war
- **Up to eight players** on the local network (LAN) or offline against up to seven AIs, mixing humans and AI seats, with alliances
  set before the match or offered during it, a shared view and a shared victory
- **Randomly generated maps**: small for two players, large with four corners for three or four, and huge with a ring of eight bases for five to eight
- **Tutorial** on its own practice map, plus a Field Guide that explains every unit, building and research
- **Generated audio:** music and sound effects are synthesised in code
- Save and load, autosave, three graphics levels, adjustable game speed

| | |
|---|---|
| ![Title screen](Docs/screenshots/title.jpg) | ![Ice mining](Docs/screenshots/ice-mining.jpg) |
| ![An army on the march](Docs/screenshots/army.jpg) | ![The colony at night](Docs/screenshots/night.jpg) |
| ![A sandstorm rolls in](Docs/screenshots/sandstorm.jpg) | ![Commanding an army](Docs/screenshots/in-play.jpg) |

## Installing and playing

Download the package for your system from the [Releases](../../releases) page.

### Windows

1. Download `Mars 2080 <version> Windows.zip`.
2. Unpack it anywhere, for example to `C:\Games`.
3. Start `Mars 2080\Mars 2080.exe`.

The game is not code-signed, so Windows SmartScreen may warn about an unknown publisher on the first start.
Choose *More info* and then *Run anyway*. To uninstall, delete the folder. Settings and saved games are kept in
`%USERPROFILE%\AppData\LocalLow\MarsGame\Mars 2080`.

**System requirements:** Windows 10 or 11 (64-bit) and a graphics card with DirectX 11 or 12. The game uses
about 170 MB of disk space and has been tested on Windows 11.

### Linux (experimental)

```sh
tar -xzf "Mars 2080 <version> Linux.tar.gz"
"./Mars 2080/Mars 2080.x86_64"
```

Settings and saved games are kept in `~/.config/unity3d/MarsGame/Mars 2080`. To uninstall, delete the folder.

**System requirements:** a 64-bit x86 Linux desktop such as Ubuntu 22.04 or later, with graphics drivers for
Vulkan or OpenGL 4.5. The Linux version is built from the same code as the Windows version. It has been tested
on Ubuntu 26.04 in WSL 2 with OpenGL, including LAN matches against the Windows version in both directions, on the
graphics card through WSLg's Direct3D 12 driver (60 fps, like the Windows version) and in software rendering, but not
yet on a Linux computer with its own graphics driver. Please report what you find.

### LAN games

One player chooses *LAN Game → Host a game*. The others find the game in the list, or type the host's IP address and choose *Join*.
Everyone types a short nickname first; the others see it next to the colour, such as "Anna (Turquoise)". In the lobby each
player presses *Ready*. When everyone is ready and the host has pressed *Start Match*, the match starts after a five-second countdown.
In the match, Enter opens the chat to your allies and Shift+Enter to everyone; Alt+click on the map or the minimap marks a place
for your allies. *Surrender* in the menu gives up: your colony falls and you watch the rest with the whole map open, chatting
only with other players who are out.
All players need exactly the same version. The start page shows the version and build time at the bottom.
Windows and Linux players of the same release can play together.
When asked, allow the game through the Windows firewall. On Linux, open the ports if a firewall is active. The game uses TCP port 47820 for the match and UDP port 47821
to announce games on the local network. LAN traffic is not encrypted, so play on networks you trust.

Up to eight players fit in one game; from five players on the match is played on the huge map. The host's
computer runs every colony and every AI, while the other computers only display the match, so for big games
the fastest computer should host. The host sends each player only what changed, and a slow connection never
holds up the others: that player skips a step and catches up with the whole state.

### Controls

| Input | Action |
|---|---|
| Left click / drag | Select |
| Double click | Select all of this type |
| Right click | Move, mine, build, attack |
| F, then click | Attack-move |
| G / J / K | Aggressive, defensive, hold position |
| Shift | Add to selection, queue orders, place several buildings |
| Ctrl + 1–9, then 1–9 | Set and recall groups |
| Tab | Next idle worker |
| WASD / screen edge, mouse wheel, Q / E | Move, zoom and rotate the camera |
| C | Next building category |
| F1 / F2 / F3 | Controls help, research tree, diplomacy |
| Enter / Shift+Enter | LAN: chat to your allies / to everyone |
| Alt + click | LAN: mark a place for your allies (also on the minimap) |
| Esc | Menu |

## Building from source

### Prerequisites

- **Unity 6000.7.0f1** (Unity 6.7), installed with the Unity Hub, with *Windows Build Support (Mono)* and, for the Linux version, *Linux Build Support (Mono)*
- Windows 10 or 11 with PowerShell 5.1 or later
- Optional: **Blender 5.3**, only to rebuild the 3D models from the scripts in `Art/`

### Build

Open the project folder in the Unity Hub (*Add → Add project from disk*), then use the menu
**Mars → Build Windows and Linux versions**. Or build from a PowerShell prompt in the project folder:

```powershell
.\Tools\build.ps1                 # Windows and Linux release versions -> Build\Windows, Build\Linux
.\Tools\build.ps1 -Windows        # only Windows (-Linux: only Linux)
.\Tools\build.ps1 -Development    # test version (Windows)             -> Build\Test
.\Tools\package.ps1               # Build\Mars 2080 <version> Windows.zip and ... Linux.tar.gz
```

Built together, both versions share one build stamp, so their players can meet in LAN games. The scripts find the Unity editor in the Unity Hub's default folder. Set `UNITY_EDITOR` to the full path of
`Unity.exe` if it lives elsewhere. Unity logs go to `TestResults\`.

### Models

The models in `Assets/Art` are FBX files generated by the Python scripts in `Art/`, for example:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --factory-startup --python Art\build_rover.py
```

## Automated tests

The test version contains automated play tests. They start real matches, steer them with simulated mouse and
keyboard input, check the results and take screenshots. The release version contains none of this code.

```powershell
.\Tools\test.ps1                      # all modes: final, four, eight, weather, expansion, full, combat, ai (~55 min)
.\Tools\test.ps1 -Modes combat,final  # selected modes
.\Tools\test.ps1 -Modes vents        # steam vents on 80 maps of every size: each takes a Geothermal Plant and can be reached (~20 min)
.\Tools\lan.ps1                       # LAN match, host and guest on this computer
.\Tools\lan.ps1 -Four                 # four seats: host, two guests and an AI
.\Tools\lan.ps1 -Eight                # eight seats on the huge map: host and seven guests (needs a strong computer)
.\Tools\fuzz.ps1                      # malformed network traffic against a running LAN host (run with lan.ps1)
.\Tools\lan-linux.ps1                 # Windows host, Linux guest in WSL 2 (-LinuxHost: the other way round; -Gpu: draw on the graphics card)
.\Tools\balance.ps1                   # unit fights and nine AI-against-AI matches (~1 h)
```

Each run writes `report.txt`, `player.log` and screenshots to `TestResults\<mode>\` and ends with
`RESULT: all passed` or a list of failures. Leave the computer alone while the tests run, because the game
windows need the focus.

## Project structure

```
Assets/
  Scripts/        game code (C#), by area: AI, Audio, Combat, Control, Core, Economy, Map, Net, Research, UI, Units, View
  Scripts/Core/PlayTest*.cs   automated play tests (test version only)
  Art/            generated models (FBX)
  UI/             interface layout, style sheets and icons
  Shaders/        terrain, fog of war and effect shaders
  Editor/         project setup and build methods
Art/              Blender Python scripts that generate the models
Docs/             screenshots for this page
Tools/            build, package, test and SBOM scripts
Requirements.md   the game design: every decision about rules, units, buildings and values
Progress.md       the development log, stage by stage, with test rounds and fixes
sbom.spdx.json    software bill of materials
```

## Software bill of materials

[`sbom.spdx.json`](sbom.spdx.json) lists the components the game is built from and ships with, in SPDX 2.3 format.
These are the Unity engine and packages, the Microsoft runtime files and the Mono runtime, plus the tools used
to make the game. Regenerate it after a release build with `.\Tools\sbom.ps1`. Each release also carries the
SBOM as a download.

## License

The game's own source code, scripts and assets are licensed under the
[GNU General Public License v3.0](LICENSE), with an [additional permission](LICENSE-EXCEPTION.md) under
section 7 for the Unity engine. You may build and convey the game together with the Unity runtime, Unity
packages and the libraries Unity ships with games, without having to provide their source code.

These components are not covered by the GPL. They remain under their own terms, which are listed in the SBOM.
