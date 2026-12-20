# Progress, 15.12.2026

Authoritative for content: `Requirements.md`. All code, documents, tests and tools are in English.

- Stage 1 (showpiece): finished and approved
- Stage 2 (economy): finished and approved on 15.12.2026
- Stage 3 (combat): finished and approved on 15.12.2026
  - Combat logic (`Assets/Scripts/Combat`: Weapon with counter principle, Battle with sight/fog and rockets,
    Fighter with three stances, Turret for armed buildings), two factions (Colony.Team, enemy red,
    `SelfSufficient` for the dormant outpost), death with falling and sinking, vehicle wrecks (shader `_Char`),
    building collapse, attack by right click, attack-move with **F** (A is already the camera)
  - Models: Rifleman, Rocket Trooper (Art/soldier_*.py), Colonist pistol, Combat Rover (Art/build_combat_rover.py),
    Barracks, Vehicle Factory, Wall, Gate, Gun Turret (Art/build_military.py, View/MilitaryVisuals.cs)
  - Outpost: GameBootstrap.FoundOutpost; images in `Images/Combat` (start options `-showcase FOLDER -combat`)
- Stage 4 (AI opponent, victory conditions, Terraforming Tower): finished and approved on 15.12.2026 ("Passt, weiter"). Decisions are in
  `Requirements.md` sections 7 and 10. Code and documents were converted to English first.
  - Written: `Core/MatchSettings.cs` (choices before the match), `Core/Match.cs` (referee: clock, four victory paths,
    statistics, end), `AI/AiProfile.cs` (personality x difficulty values), `AI/AiPlayer.cs` (economy, base building,
    power grid, depots, walls) and `AI/AiPlayer.Army.cs` (scout, probe, muster, waves, defence, ice field guards,
    counters, Hard: focus fire, pull back, split attack)
  - UI: `UI/MatchScreens.cs` (settings screen, objective panel top right, Victory/Defeat banner, statistics with graphs)
  - Terraforming Tower: `Art/build_terraformer.py`, `View/TowerVisual.cs` (five growth stages, rings, steam),
    `View/SkyTint.cs` (sky turns blue while a tower runs); ice field flags `View/IceFieldFlag.cs`; centre ice field
  - Enemy now starts like the player; `MatchSettings.DormantOpponent` keeps the stage-3 outpost for the older tests
  - Test: `Core/PlayTestAi.cs`, run with `Tools/ai.ps1` (images with `Tools/aishow.ps1`)
- Stage 5 (research tree and expansion): requirements agreed on 15.12.2026 (`Requirements.md` sections 2 and 6),
  built in one block. Build plan, tick off as it lands:
  - [x] A Research: `Research/ResearchType.cs` (table from section 6), `Research/ResearchBook.cs` per colony (done set,
        queue, one item per finished Research Lab, modifiers), gating in Colony.WhyNotTrain / build menu, tree window
        on F2 and a button beside the resource bar; modifiers hooked into mining, carrying, construction, damage,
        oxygen, batteries, tower, healing, reactor, trade
  - [x] B Factions: `Faction` enum, choice on the settings screen (Random allowed, AI gets the other), bonuses
        (Tharsis research -15 %, Solar Union buildings +15 % health), skin via shader values `_SkinTint`/`_SkinGloss`
        in MarsArt plus add-on parts named `Tharsis_*` / `Union_*` in the Blender models, team stripe stays blue/red
  - [x] C Buildings: Reactor, Geothermal Plant (steam vents on the map), Research Lab, Greenhouse Dome, Auto Drill,
        Supply Pad (trade), Drone Hangar, Repair Bay, Med Bay, Missile Turret, Sensor Mast, Shelter (garrison),
        Minefield (hidden until detected); models in `Art/build_stage5.py`
  - [x] D Units: Sniper, Artillery Rover, Transport Rover (load/unload), Recon/Strike/Cargo
        Drone (flying movement without the NavMesh; Cargo Drone is a flying gatherer)
  - [x] E Specialities: Drone Swarm, Security Mech (robot dog, plain sensor head, rotary gun on a back turret), Siege Tank, Mobile Outpost (unfolds into
        a forward base building); visible upgrades as optional model parts `Upg_*`
  - [x] F AI: research order per personality, builds labs and new buildings, uses the new units
  - Models: `Art/build_stage5.py` (buildings), `Art/build_stage5_units.py` (vehicles, mech, drones),
        `Art/faction_kit.py` (Tharsis glass pods/domes/solar panels, Union armour plates/sandbags), `Art/upgrade_kit.py`
        (Upg_Plating1/2 skirts), Upg_Armour1/2 in `Art/soldier_model.py`; Sniper soldier variant.
  - Views: `Units/ExpansionVisuals.cs` (WheeledVisual: artillery braces on rear legs, transport ramp, siege recoil,
        outpost dish; MechVisual: four-leg trot gait, back turret and gun aim, head looks along, barrels spin up; DroneVisual: hover bob, lean, rotors,
        swarm orbit, cargo crate, tumbling crash), `View/ExpansionBuildingVisuals.cs` (13 buildings; the Auto Drill stands still),
        faction switch repaints (`GameBootstrap.SetPlayerFaction`, `BuildingView.RefreshFaction`)
  - AI: `AI/AiPlayer.Research.cs` (lab(s), research order per personality, artillery/siege tank/mech, hangar with
        swarm/strike drones, technicians and snipers at the barracks)
  - Done in code besides A: faction property and bonuses in Colony/Building, Care.cs (healing and repair), Specials.cs
        (Auto Drill, Supply Pad trade, Minefield, riding in Transport Rover and Shelter), drone flight in Unit.cs, steam
        vents in MapGenerator (own random sequence, old maps unchanged), reactor blast, Mobile Outpost deploy/pack up,
        command panel with two building pages (C switches), locked buttons explain themselves, ResearchWindow.cs.
  - [x] H Day and night (decided 15.12.2026, pulled forward from stage 6): `Core/DayCycle.cs` (8-minute cycle,
        night from 5:00 to 8:00, match starts at 0:18), Solar Arrays follow the sun (`BuildingType.Solar`,
        `Building.Output`), Battery Bank 1800 storage at 10 per second (Battery Chemistry doubles both),
        `View/DayNight.cs` (sun arc, dusk glow, moonlit night; also applies the SkyTint of the tower),
        solar arrays fold at night, clock shows "Day, sunset in" / "Night, sunrise in", AI plans power by
        full-sun output and builds batteries for the night gap. Tests other than -ai pause the day (`DayCycle.Paused`).
        Ice drain of the electrolyzers shows under the ice stock ("Ice -14/min", `Colony.IcePerMinute`).
  - [x] I Changes from the user's review (15.12.2026): Repair Drone removed completely; robot dog redesigned (gun on the
        back, plain robot head); Auto Drill without animation; walls snap to existing walls (`BuildingManager.WallSnap`:
        past an end the line carries on, beside a piece a new line starts at a right angle towards the cursor; the drag
        then only runs that way); gates can be set into an existing wall (`GateSnap`/`WallsUnderGate`: the gate, now 6 m,
        replaces two pieces and their iron comes back in full). Placement hint says what the snap will do.
        Transport boarding retries from other sides when the way in cannot be reached; minefields no longer block paths.
  - [x] G Tests (`Core/PlayTestExpansion.cs`, run with `-expansion -playtest FOLDER`, script `Tools/expansion.ps1`;
        `Tools/alltests.ps1` builds once and runs expansion, full, combat and AI tests), images `Images/Expansion`,
        release build. AI fixes found by the tests: until its first attack the AI covers only half the night with
        batteries and builds them before the barracks only shortly before sunset; ice-field guards only take soldiers
        the first wave does not need.
  - [x] Stage 5 approved by the user on 15.12.2026 ("Passt, weiter")

- Stage 6 (sandstorm, solar storm): requirements agreed on 15.12.2026 (`Requirements.md` section 8)
  - [x] Rules: `Core/Weather.cs` (storm plan per match from the map seed: sandstorms at 9-14 and 27-34 minutes,
        solar storm at 18-23 minutes; sandstorm wall 3 m/s and 270 m deep; warnings 60 s, 120 s with Weather Radar,
        solar 30 s), switches on the settings screen (`MatchSettings.Sandstorms/SolarStorms`), clock line
  - [x] Effects: `Core/StormEffects.cs` (sight and pace factors on units and buildings, drones land via
        `Unit.Grounded/Altitude`, radiation for people outdoors, announcements, colonists take cover in Command Center
        (12), Habitat (6) or Shelter and go back to work), solar output in `Building.Output`, turrets off in
        `Turret.Powered`, AI does not attack into a solar storm and leaves sheltering colonists alone
  - [x] View: `View/StormView.cs` (dust wall and gusts, wandering aurora lights; no sky curtains, because the camera
        never shows the sky), `DayNight.Storms`
        (fog closes in, light dims, aurora tint), solar arrays fold in thick dust, drones sit on the ground
  - [x] Tests (`Core/PlayTestWeather.cs`, run with `-weather`, script `Tools/weather.ps1`; `Tools/alltests.ps1` now
        runs weather, expansion, full, combat and AI), images `Images/Weather`, release build (all passed 15.12.2026)
  - [x] Stage 6 approved by the user on 15.12.2026 ("Passt so")

- After stage 6 (15.12.2026, user request): Field Technician removed (unit, art, AI, tests); build menu split into
  the tabs Energy, Infrastructure, Military and Defense (`CommandPanel.Categories`, key C cycles).
- Polish round after stage 6 (user wishes 15.12.2026, decisions in brackets):
  - [x] Auto Drill shows its nearest deposit and moves on to another one within its reach when one runs dry
  - [x] Units trained on a cliff can get down again
  - [x] Build menu hint no longer flickers (the text line keeps its space)
  - [x] Minimap turns with the camera, so up on screen is up on the map
  - [x] Units can destroy themselves (Delete)
  - [x] Top right: "Sol x / y" and the running clock, weather and ice fields on their own lines
  - [x] Notifications on the left, click to dismiss, click to jump there (warnings stay until dismissed, infos fade);
        idle colonists get one
  - [x] Research window closes with Esc
  - [x] Drone Control and Strike Drone merged into one research
  - [x] No research needs another research; the strong ones cost more
  - [x] Research also works without a lab (Command Center, expensive and slow); every lab makes it cheaper and faster
  - [x] Resource bar always shows the drain (ice too)
  - [x] Larger build reach around the Command Center
  - [x] Vehicle Factory: vehicles leave by a free side when the door is blocked
  - [x] Light fog of war in two steps (never seen: darker with a sand veil; seen before: slightly darker); buildings
        see farther
  - [x] Easy AI clearly weaker
  - [x] Greenhouse Dome removed
  - [x] Terraforming Tower shown greyed out in the build menu until researched
  Values: Command Center supply radius 21 -> 30 m and sight 22 -> 32 m, other buildings see 18 m instead of 10 m;
  Auto Drill reaches 20 m for its next deposit; units leave a building by the first free side connected to the open
  land (`Colony.ExitOf`); fog of war in `View/FogOfWarView.cs` and `MarsCommon.hlsl`; notifications in `UI/AlertFeed.cs`.
- Stage 7 (final stage): requirements agreed on 15.12.2026 (`Requirements.md` sections 11 and 12)
  - [x] Sound: `Audio/SoundBank.cs` generates every effect, the signal tones and two music loops at start;
        `Audio/Sound.cs` plays them by distance to the camera focus, radio clicks on orders, tones for messages
  - [x] Settings: `GameOptions` (music and effects volume, graphics Low/Medium/High, game speed) in the pause menu
  - [x] Save and load: `Core/SaveGame.cs`, JSON files in the user's app data folder, several saves plus an autosave
        every 5 minutes; loading rebuilds the map from its seed and puts buildings, units, stock, research,
        deposits and victory counters back. Orders and training queues start afresh
  - [x] Practice map: `Core/Practice.cs`, started from the setup screen, nine guided steps, no opponent
  - [x] Test `Core/PlayTestFinal.cs` (`-final`), now part of `Tools/alltests.ps1`
  - [x] All six test modes pass (final, weather, expansion, full, combat, AI; 15.12.2026), images `Images/Final`,
        final version `Build/Windows/Mars 2080.exe`
  - [x] Stage 7 approved by the user on 15.12.2026 ("Passt so")
  - [ ] Balance pass whenever the user reports values from playing
- Feedback round after stage 7 (user, 15.12.2026):
  - [x] Controls help on the right can be shown and hidden with a button
  - [x] Right click on a notification removes it
  - [x] Idle colonists near a deposit start mining it on their own
  - [x] Turret ranges shown (when selected and while placing)
  - [x] Research: level II entries removed; Military and Arsenal merged; all drones free; only the faction
        specialities need research; Research Lab removed (the Command Center researches)
  - [x] Machines (drones, Security Mech, Drone Swarm) need no unit slots and no oxygen
  - [x] More deposits, more ice fields in the middle, faster mining, so heavy units come earlier (45 min matches stay)
  - [x] Sensor Mast can be built anywhere without power; its range shows when selected
  - [x] Easy AI a little weaker again
  - [x] Buildings use less power
  - [x] Practice map explains power (night, batteries), habitats and oxygen
  - [x] Build menu categories as larger tabs with icons; no "next" button
  - [x] Softer warning tone
  - [x] Repair Bay redesigned and animated
  - [x] Walls can stand on small stones; walls and gates can be built outside the power range
  - [x] Supply Pad trades every resource for every other one
  - [x] Selected colonists show what they carry and how much
  - [x] Annihilation: destroying every enemy Command Center wins (user decision)
- Second feedback round (user, 15.12.2026), both rounds approved by the user ("Passt so"):
  - [x] Even more deposits (second iron field per base, more ice around the middle, eleven contested pairs)
  - [x] Less power use for the basic buildings, later big consumers stay higher; less oxygen need
  - [x] Map size Small / Large on the setup screen (`MapData.SetSize`, saved in save games)
  - [x] Match time top right in its own box beside the Sol
  - [x] Walls over small stones (already in the first round)
  - [x] All six test modes pass again (15.12.2026), final version rebuilt
  - [x] Third round (16.12.2026): fewer deposits again (about 25 small, 41 large); the score decides after 45 minutes
        on the small map and 90 on the large one (`Match.ScoreSeconds`)
  - [x] Ice field flags: a new holder or a fight only counts after 3 seconds (`Match.FieldSwitchSeconds`); contested shows a steady amber flag instead of blinking blue and red

Playable version (stage 7, 15.12.2026): `Build/Windows/Mars 2080.exe`. Images: `Images/Showpiece`, `Images/Economy`, `Images/Combat`, `Images/AI`, `Images/Expansion`, `Images/Weather`, `Images/Final`.
Last checks (15.12.2026): weather test, expansion test, full playtest, combat test and AI run all passed (menu, edge scroll and new-map clicks are skipped when the
test window has no focus).

## Tools
`Tools/` (rewritten 18.12.2026, no fixed paths; older entries above name the scripts of the time): `build.ps1` (release or
`-Development`), `package.ps1` (release ZIP), `test.ps1` (test modes, `-Modes`, `-NoBuild`), `lan.ps1` (`-Four`), `fuzz.ps1`,
`balance.ps1`, `sbom.ps1`. Results, logs and images go to `TestResults/<mode>`; the report is `report.txt`, its last line
reads "RESULT: all passed". Tests: `Assets/Scripts/Core/PlayTest*.cs`. How to use them: `README.md`.

## Paused 15.12.2026 – where to pick up

- [x] Fewer deposits again, match length 45 min (small map) / 90 min (large map): written and compiled, tests not yet run
- [x] Start page (`UI/TitleScreen.cs`) and Field Guide (`UI/FieldGuide.cs`, all resources, buildings, units, weather):
      written, styles in `Hud.uss`, final-test check `TitleCheck` (shots f10–f12) added; **not compiled yet**
- [x] Resource roles (agreed with the user 16.12.2026): iron common (two fields at each base, four contested pairs),
      silicon rare (small seam at home, rich fields only in the middle); cheap units iron only, big units and research iron and silicon
- [x] Minimap restyled: dark slate with hill shade and contour lines, glowing resource dots, thin light frame (16.12.2026)
- [x] Setup option "Plenty" resources: twice the contested pairs, 1.5 × richer, one more ice pair; saved with the game
- [x] Top bar: "Controls F1" now before "Research F2"
- [x] Formations Line (L), Block (B), Wedge (V) for selected groups, kept per unit; heavy units in front, artillery at the back (16.12.2026)
- [x] Selection cards per unit kind: click keeps only that kind, right click takes one out, Shift + right click all of that kind
- [x] All six test modes pass with minimap, Plenty resources, formations and selection cards (16.12.2026); Windows version rebuilt
- [x] Round of 16.12.2026 (start page, Field Guide, resource roles, Plenty option, minimap, formations, selection cards, F1/F2) approved by the user ("Passt so")

## Stage 8: LAN match (16.12.2026)

- [x] Connection over plain TCP (`Net/NetSession.cs`, port 47820), games announced by UDP broadcast (port 47821).
      Unity Netcode was not used: its package came to 103 MB instead of the announced few MB; Unity Transport was removed again
- [x] The host runs the match. Every unit and building has a shared number (`Net/NetIds.cs`); all player commands go through
      `Net/Orders.cs` and are sent to the host on the guest. The host sends the state five times a second (`Net/LanMatch.cs`)
- [x] The guest's world only shadows the host's: damage, deaths, construction, training, stock, research and the match end come from the host
- [x] Start page "LAN Game": host a game, games found in the network, or the host's address; the host's settings screen waits for the second player
- [x] Pause for both with a notice; a lost guest reconnects by itself, otherwise the AI takes over after 60 s; no saving in LAN matches
- [x] Two-instance test `Core/PlayTestLan.cs` (`-lantest host|guest FOLDER`, runner `Tools/lan.ps1`)
- [x] LAN test passes on both sides (host 16, guest 22 checks); all six older test modes pass; Windows version rebuilt (16.12.2026). Images: `Images/Lan`
- [ ] Real test by the user with two PCs in the network (Windows firewall: allow on both)

## Round of 16.12.2026 after stage 8

- [x] Settings screen: choices scroll on low windows, larger note text, "Start page" instead of "Practice Map" (LAN: "Leave LAN game")
- [x] LAN: the host's own address shows in the LAN panel and on the settings screen
- [x] Field Guide: Research chapter with every entry and both faction specialities
- [x] Deposits always reachable: checked against the navigation mesh (`Map/DepositReach.cs`), unreachable ones move; final test checks nine maps
- [x] Easy AI weaker a third time: army cap 5, only riflemen, no tower, first attack after about 22 minutes

### Paused 16.12.2026 evening – where to pick up

- Compiled, not fully tested. Final test: the new reachability check still finds 1–3 unreachable deposits on 6 of 9 maps
  (seed 2080 small map is fine). Next: compare the walkable-ground check in `MapGenerator.CanReach` with the NavMesh
  (rocks, steeper real slopes) and make it stricter, or move such deposits after the NavMesh is built
- Done 17.12.2026: deposits checked against the navigation mesh instead; all six test modes, the LAN test and the Windows build pass
- [x] 17.12.2026: buildings only on a finished, live power line; pylons may still be planned in a row; the AI waits for its pylon under construction
- [x] 17.12.2026: app icon, a low-poly Mars with polar cap (`Assets/UI/AppIcon.png`, rendered in Blender, set in `ProjectSetup.SetAppIcon`); shows on the .exe, window and taskbar
- [x] 17.12.2026: presentation screenshots (`Images/Screenshots`), made by the gallery mode (`Core/PlayTestGallery.cs`, `ProjectSetup.BuildGallery`: a release-like player with the define GALLERY, so no development watermark)

## Stage 9a: four players and alliances (17.12.2026)

- [x] Seats in `MatchSettings.Seats` (human, AI, closed; difficulty, opponent type, faction, team); the settings screen shows a "Players" table
- [x] One colony per open seat (`GameBootstrap.Colonies`), one AI per AI seat (`GameBootstrap.Ais`), seat colours and names Blue, Red, Green, Yellow
- [x] Corner map from three players on (`MapData.FourCorners`): starts in all four corners, deposits and vents turned by quarters, nine ice fields
- [x] `Core/Diplomacy.cs`: alliances from teams, offers (60 s), ending with a 30 s warning; Diplomacy window `UI/DiplomacyWindow.cs` (F3 and a button in the top bar)
- [x] Allies: no targeting, no splash or mine damage, shared sight (fog of war, minimap, targets), shared ice fields, tower and score
- [x] Players without a Command Center are out: their things fall apart, the AI stops, the player watches with the whole map; the alliance wins together
- [x] AI: nearest hostile colony as target, threats from every enemy, answers alliance offers
- [x] Saves with up to four colonies, alliances and players who are out
- [x] New test mode `-four` (`Core/PlayTestFour.cs`): 40 checks pass; all seven test modes, the LAN test and the Windows build pass. Images in the test folder `shots_four`
- [x] 9b: LAN lobby with four seats and up to three guests (see below)

## Stage 9b: LAN with up to four players (17.12.2026)

- [x] `Net/NetSession.cs`: the host keeps one connection per guest (`NetPeer`), each with its own loss clock and reconnect token
- [x] `Net/LanMatch.cs`: `LanLobby` gives guests the first open player seat, refuses them when the game is full or started, and sends the lobby (seats, teams, factions) to everyone; guests pick a faction with three or four players
- [x] Settings screen in a LAN game: the "Players" table with "Player" seats, showing open or taken; Start only when every player seat is taken
- [x] Game list: "name · 2 of 3 players"; a full game is no longer announced
- [x] Orders, alerts and the end text per player; alliances travel as orders (`OrderKind.Diplomacy`) and come back with the state
- [x] Per guest: lost connection holds the match up to 60 s (everyone sees who), then an AI (Normal) plays that seat; the others play on
- [x] Version line on the start page (`Core/BuildInfo.cs`, build time written by `ProjectSetup.WriteBuildStamp` into `Resources/BuildStamp.txt`); LAN only joins the same build
- [x] New test mode `-lantest ... -lan4` (`Core/PlayTestLan4.cs`): host, two guests and an AI on one computer

## Test round 18.12.2026: balance, AI, LAN security

New test modes: `-balance` (`Core/PlayTestBalance.cs`, every combat unit against every other with the same worth; silicon counts double)
and `-duel "Faction,Faction,Personality,Personality,Difficulty,Seed"` (`Core/PlayTestDuel.cs`, two AIs play a whole match at 4× speed).

- [x] Unit values (the counter table in the requirements now holds in the fights):
  Scout Rover 160 → 120 health, 90 → 100 iron, light gun 4.5 → 3 damage (it beat nearly everything, even Rocket Troopers);
  rockets ×1.5 against vehicles; cannons 0.7 → 0.4 against drones (Gun Turret keeps its old value);
  Siege Tank cannon 90 → 70, half damage against people, minimum range 7 → 10 m, ×2 against buildings, 1100 → 900 health;
  Security Mech rotary gun 5 → 4, 700 → 620 health; rail rifle 6 → 7
- [x] At most 30 drones and mechs per colony (an AI had built 77 Strike Drones; they need no Habitat room)
- [x] AI researched almost never: its research pause counted one frame per think (about 16 minutes instead of 7 s). Now it
  researches 3–14 entries per match, saves for the next entry for up to two minutes, then takes something affordable
- [x] AI over-mined ice and starved its iron: workers move from full stores to the scarcest resource; far deposits once home is mined out
- [x] AI attack waves hung when a few units were stuck: the wave goes on when 70 % have arrived, at the latest after 150 s
- [x] AI Terraforming Tower later (Economic 14 → 21 min, Fortress 19 → 25, Aggressive 25 → 30): with working research it won by terraforming after 22 minutes
- [x] Bug: a solar storm that killed someone broke the storm update (exception, rest of the tick lost); same pattern fixed for suffocation
- [x] LAN hardening: at most 8 connections, 20 s to take a seat, messages from guests at most 256 KB, counts checked against the message,
  writes give up after 5 s (a guest that stops reading cannot freeze the host), text from the network shown without markup,
  a building only trains what it makes. Attack test (`Tools/fuzz.ps1`): 2 GB header, a billion-unit order, garbage, 20 idle
  connections and fake announcements while a LAN match runs: the host and the match carry on
- [x] Played by hand (mouse and keyboard, release and test build), with these fixes:
  - The game drew 450–650 frames a second and kept the graphics card at full load: now in step with the screen (vertical sync, at most 165)
  - Solar Union: the opening buildings started at 1500 of 1725 health, because the random faction is settled after they stand
  - A colonist stood for a minute between Barracks and Habitat, "Building Electrolyzer", without getting anywhere. Units stuck far from
    their goal now look for a new path after 4 s and give up after 12 s (the work then tries again or the colonist is reported idle);
    own idle units in the way step aside
  - New checks: `Open view takes every click` (no part of the display swallows clicks on the map, `Core/PlayTestView.cs`),
    `Opening buildings start at full health`, `A unit gets through a narrow lane`, `A unit stuck on its way gives up`
  - Looked into, no fault of the game: right clicks that seemed lost in the upper right reached the game only partly through the remote
    control used for testing; every click that arrived was carried out
- [x] Small stones no longer block building sites: only boulders do; a new building clears the stones under it (check `The building clears the stones under it`)
- [x] Version 0.9.0 RC2

## Repository 18.12.2026
- [x] Private GitHub repository `mars-2080` with README, GPL-3.0 licence and SBOM (`sbom.spdx.json`, SPDX 2.3, made by `Tools/sbom.ps1`)
- [x] Release 0.9.0 RC2 with the ZIP and the SBOM; the ZIP no longer contains Unity's "DontShip" debug files
- [x] Licence: GPL-3.0 plus an additional permission under section 7 for the Unity engine and the libraries it ships (`LICENSE-EXCEPTION.md`)

## Linux version 18.12.2026
- [x] Linux build (x86-64, Mono, Vulkan) from the same code: `ProjectSetup.BuildLinux`, and `BuildReleases` builds Windows and Linux with one build stamp, so both can meet in LAN games
- [x] `Tools/build.ps1` builds both (or `-Windows`, `-Linux`); `Tools/package.ps1` makes `... Windows.zip` and `... Linux.tar.gz` (own tar writer, keeps the executable flags)
- [x] SBOM lists the Linux runtime files (UnityPlayer.so, Mono, libdecor)
- [x] Tested on Linux in stage 10: Ubuntu 26.04 in WSL 2 (see there)
- [x] Version 0.9.0 RC3

## Stage 10: up to eight players, huge map, nicknames 18.12.2026
First change request for the public release candidate.
- [x] Eight seats (human, AI or closed), team numbers 1–8, colours violet, turquoise, pink and white; saves keep eight seats, older saves still load
- [x] Huge map 592 m for five to eight players: eight starts in a ring (170 m between neighbours), everything eightfold, 17 ice fields with 9 to win, 120 minutes on points
- [x] Performance: eight full armies (1200 units) ran at 1 fps because sight and target searches compared every unit with every other. A grid of 16 m cells (`UnitManager.Near`) brings it to 83 fps in the fight, so the unit limit stays
- [x] Steam vents: RC3 had none on many corner maps (the rocks left no room for four copies at once). Missing vents now go on cleared, levelled ground; the ring places its vents before the deposits. Maps that had their vents are unchanged
- [x] LAN: up to seven guests, nicknames (cleaned by the host), Ready for every guest, a five-second countdown when everyone is ready; any change of the settings takes back every ready
- [x] Tests: `-eight` (seats, ring, ice fields, diplomacy, save, performance with seven AIs and eight armies), `lan.ps1 -Eight` (host and seven guests), LAN tests with nicknames, ready and countdown
- [x] `Tools/lan-linux.ps1`: LAN match between the Windows and the Linux test version, the Linux one in WSL
- [x] Linux test in WSL 2 (Ubuntu 26.04, mirrored networking, OpenGL through Mesa): LAN match with the Windows host and the Linux guest, and the other way round, all checks passed, no exceptions. The release needs no extra libraries on Ubuntu. Not yet tried: a Linux computer with its own graphics driver and Vulkan

## Stage 11: talking in LAN matches 19.12.2026
- [x] Chat: Enter to the allies, Shift+Enter to everyone; the host cleans each line (no control or invisible characters, at most 100 characters, labels without markup) and cuts floods (6 lines or pings in 8 s per guest)
- [x] Map pings: Alt+click on the ground or the minimap; rings in the sender's colour for 5 s on the map and the minimap, a tone and a chat line that moves the camera there; only allies get them
- [x] Surrender in the pause menu with a confirmation: with two colonies the other wins at once, with more the colony falls apart like after a lost Command Center; the end text reads from each side ("You surrendered", "The enemy surrendered")
- [x] Players who are out see the whole map; they chat only with each other and cannot ping
- [x] Fix: a LAN guest kept units that vanished quietly (packed up, or killed from full health in one blow) in its unit list after destroying them; a player who was out and saw the whole map got errors from the minimap. Everything of a colony that is out now also falls visibly on the guests
- [x] Sending on a thread per connection: the host's game never waits for the network; a slow guest skips states and catches up with the whole state; the host's frames stayed at 17 ms while each message to a slowed guest took 0.8 s
- [x] Only changes: after one whole state the host sends what changed since the last one, in compact numbers, with a checksum of the whole state; a guest whose copy differs asks for the whole state. Two-player test match: 28 KB of state in all. Eight full armies (1248 units) on the huge map: 1.2 Mbit/s for seven guests instead of 15.4, the whole state 35 KB instead of 59 KB
- [x] Linux host in WSL: about 1 fps with software rendering (llvmpipe), 60 fps on the graphics card through WSLg's Direct3D 12 driver (`lan-linux.ps1 -Gpu`); the slow frames came from drawing on the CPU alone
- [x] Tests: the LAN tests write, ping, flood and surrender (two seats: the guest's lines for allies and its pings stay secret from the enemy; four seats: an ally's ping and line arrive, a surrendered ally talks only to others who are out)

## Release 1.0.0 19.12.2026
- [x] Version 1.0.0: the tested RC5 becomes the first final release
- [x] The Linux version stays marked as experimental in the README and the release notes
- [x] Settings screen: no resource bar and no notifications while setting up a match; a wider panel; three map sizes, the ones the number of players does not allow greyed out
- [x] Steam vent check (`test.ps1 -Modes vents`): 20 maps each of the small, the large, the corner and the huge map; every vent takes a Geothermal Plant and can be reached. First run: 3 of 200 vents on the huge maps too steep for the plant, 3 of 760 vents in all out of reach
- [x] Fix: the ground under a vent too steep for the plant is levelled; a vent nobody can walk to moves to the nearest flat, reachable place (like deposits); maps without such vents stay as they were. Second run: all 760 vents fit and can be reached
- [x] Start page: "Against up to seven AIs or LAN players · Windows and Linux" instead of three players; Diplomacy note: three to eight players
- [x] Tests: the settings screen with two, four and eight players shows only the allowed sizes and hides the resource bar and notifications; the final test skips its formation and card clicks, like its other clicks, when the window has no focus
- [x] Release 1.0.0 with the Windows ZIP, the Linux archive and the SBOM

## Release 1.1.0 20.12.2026
- [x] Version 1.1.0
- [x] New Game screen over nearly the whole screen, in two columns; the controls help and the map preview stay free on the right
- [x] Number of players as buttons from 2 to 8; only that many seat rows show
- [x] No map is built while setting up: players, seats, map size and resources take effect at once (before: about a second for every click); the map is built at Start Match, only when needed, and the match begins right after
- [x] Map preview in place of the minimap: the map size and the starts in the seat colours, from the map number without building the map
- [x] Loading screen with a random tip whenever a map is built; it fades out when the world stands
- [x] "MARS 2080" on the settings screen and in the pause menu coloured like the start page; "Start Page" button in the pause menu
- [x] Tests: player count, seat rows, sizes and preview change without a new map and in under 0.1 s; going back to the built settings needs no new map; Start Match with three players shows the loading screen with the same tip before and after loading and then starts the match at once
