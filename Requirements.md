# Mars 2080: Requirements

Status: 15.12.2026, version 11

**Legend:** ✅ decided by you · 💡 my proposal, please review · ❓ open. English names appear in the game as written.

## 1. Basics

| Topic | Decision | Status |
|---|---|---|
| Game principle | Real-time strategy like Age of Empires, on Mars in the year 2080 | ✅ |
| Platform | Windows 11, built with Unity; since 18.12.2026 also a Linux version (x86-64), built from the same code; tested 18.12.2026 on Ubuntu 26.04 in WSL 2 (OpenGL), LAN with Windows in both directions; 19.12.2026 also on the graphics card through WSLg (Direct3D 12, 60 fps) | ✅ |
| Players | One human against one AI player; LAN against a second human since stage 8; up to four players with alliances from stage 9; up to eight on a huge map from stage 10 | ✅ |
| Game mode | Skirmish, no campaign | ✅ |
| Match length | 30 to 45 minutes | ✅ |
| World | Realistic colonies, war on the ground, hardly any spaceships | ✅ |
| Graphics | Stylised 3D with loving, detailed animations | ✅ |
| Models | Made with Blender | ✅ |
| Space suits | Modern and slim, modelled on SpaceX and The Expanse, not like Apollo | ✅ |
| In-game language | Everything in English: menus, texts and voices | ✅ |
| Development language | All code, documents, tests and tools in English; conversation in German | ✅ |
| Maps | Randomly generated, two start positions, fair distribution of deposits | 💡 |

## 2. Factions

A shared base, plus their own look and specialities. You pick one before the match, the AI plays the other ✅.

| | Tharsis Consortium (corporation) | Solar Union (federation of states) | Status |
|---|---|---|---|
| Look | Smooth, white and blue, lots of glass | Rugged, sand-coloured and red, riveted | ✅ |
| Strength | Economy and drones | Fortification and heavy vehicles | ✅ |
| Speciality 1 | **Drone Swarm:** swarm of small drones, circles targets like birds | **Siege Tank:** tracked tank, slow, very strong against buildings, mighty recoil | ✅ |
| Speciality 2 | **Security Mech:** four-legged robot dog with a rotary gun on its back, strong against infantry; four legs stand safely in scree and dunes ✅ | **Mobile Outpost:** vehicle that unfolds into a forward base with power and a drop-off point | ✅ |
| Bonus | Research 15 % cheaper | Buildings and walls 15 % sturdier | 💡 |

- You choose your faction on the settings screen before the match: Tharsis Consortium, Solar Union or Random. The AI always plays the other one ✅
- Both factions share the shapes and get their own skin ✅. Friend and foe stay recognisable by team colour on selection rings, minimap and a narrow glowing stripe on every model: you blue, the enemy red ✅
- Speciality values 💡 (starting points):

| Speciality | Values |
|---|---|
| Drone Swarm | Eight small drones as one unit, flies over cliffs, strong against vehicles, weak against Riflemen and Gun Turrets. Drones drop out one by one as it takes damage |
| Security Mech | Medium speed, sturdy, rotary gun with a short spin-up, strong against infantry, weak against Rocket Troopers |
| Siege Tank | Tracked, slow, very long range, triple damage against buildings, heavy recoil; weak against infantry up close |
| Mobile Outpost | Unarmed. Unfolds in about 8 seconds into a forward base: power in a small radius, drop-off point, wide sight. Can fold up again and drive on |

Specialities are expensive; each factory trains only one at a time.

## 3. Economy

Workers visibly gather resources, buildings need power, settlers need oxygen ✅.

| Resource | Source | Used for 💡 |
|---|---|---|
| Ice | Ice fields | Oxygen, training people |
| Iron | Ore fields | Buildings, vehicles, weapons |
| Silicon | Quartz fields, rarer | Research, drones, electronics |
| Power | Solar array (daytime only), reactor, geothermal plant | Running buildings; no storage without batteries |
| Oxygen | Electrolyzer, from ice | Limits how many people can be supplied. The ice it burns shows in the resource bar as a drain per minute ✅ |

- If power runs short, all buildings work proportionally slower and the lights flicker ✅. Gun turrets shut down 💡
- With an oxygen shortage no new people arrive. Existing ones slow down and slowly lose health, at most down to half; nobody dies from it ✅
- After an order, Colonists commute on their own: drill, carry, unload ✅
- Colonists build all buildings; several together build faster ✅. There is no Construction Rover ✅
- Colonists also demolish buildings and recover part of the cost ✅ (half 💡)
- At most 120 units per player 💡. Drones and Security Mechs need no Habitat room, but each player has at most 30 of them (balance test 18.12.2026: an AI had built 77 Strike Drones) 💡

## 4. Base building

Free placement within range of power pylons and generators, with walls, gates and turrets. If a pylon falls, power behind it fails ✅. Buildings only go up on a finished line: a pylon or generator in reach must be built and joined to a power source; only further pylons may be planned onto pylons still under construction, so a whole row can be laid out at once (17.12.2026) ✅. While placing, every building can be turned freely: drag the mouse, mouse wheel or R ✅.

### Buildings

25 buildings, all chosen or set by you ✅. The animations are proposals 💡.

| Building | Purpose | Animation in operation |
|---|---|---|
| **Energy** | | |
| Power Pylon | Extends the power grid | A beacon runs from pylon to pylon, no cables ✅ |
| Solar Array | Cheap power, daytime only | Turns with the sun, folds up in storms |
| Battery Bank | Bridges night and storms | Glowing charge display |
| Reactor | Power around the clock, explodes when destroyed | Glow, steam |
| Geothermal Plant | Constant power, only on rare steam vents | Pounding pistons, bursts of steam |
| **Colony** | | |
| Command Center | Trains Colonists, drop-off point, starting building | Rotating antenna, airlock opens |
| Habitat | Room for more units | In the bay window two residents sit at a table, drink, talk and look outside ✅ |
| Electrolyzer | Turns ice into oxygen | Bubbling tanks |
| Depot | Drop-off point near deposits | Cranes stack crates |
| Auto Drill | Mines slowly without workers, needs a lot of power | Stands still (decided 15.12.2026) |
| Supply Pad | Trades any resource for any other (100 away, 70 back between ice and iron; silicon is worth 1.75 times as much) | A capsule lands with retro thrust |
| **Military** | | |
| Barracks | Infantry | Soldiers drill in front |
| Vehicle Factory | Vehicles | Welding sparks, roller door |
| Drone Hangar | Drones | Launch platform rises from the roof |
| Repair Bay | Repairs nearby vehicles | Gantry crane on rails, the welding arm moves over the vehicle and throws sparks (redesigned after stage 7) |
| Med Bay | Heals nearby people | Pulsing light, a stretcher slides in |
| **Defence** | | |
| Wall and Gate | Blocks paths. Need no power, stand anywhere in the valley and over small stones | The gate slides open |
| Gun Turret | Against infantry and drones, needs power | Turns searchingly |
| Missile Turret | Long range against vehicles and drones, needs power | Hatches open, smoke trail |
| Sensor Mast | Long sight, finds minefields. Needs no power and stands anywhere; its reach shows on the ground when selected | Circling radar dish |
| Shelter | Protects people from attacks and solar storms, soldiers shoot from inside | Heavy hatch |
| Minefield | Invisible to the enemy until scouts find it | A Colonist buries mines, faint blinking |
| **Victory** | | |
| Terraforming Tower | Victory structure | Grows in five stages, tints the sky |

## 5. Units

13 shared units ✅, plus the four specialities from section 2. Combat follows a counter principle, high ground gives advantages ✅. Proposal for high ground: 25 % more damage and more range 💡.

| Unit | Role | Strong against | Weak against |
|---|---|---|---|
| **Workers** | | | |
| Colonist | Mines, builds, demolishes, repairs. Draws a small railgun pistol in combat: very weak, but not defenceless ✅ | – | everything |
| **Infantry** | | | |
| Rifleman | Cheap basic troop | Rocket Trooper, drones | Combat Rover, Artillery Rover |
| Rocket Trooper | Anti-tank | Vehicles, turrets | Infantry |
| Sniper | Long range, especially from high ground | Infantry | Vehicles, close combat |
| **Vehicles** | | | |
| Scout Rover | Fast, long sight | Artillery Rover, workers | Rocket Trooper |
| Combat Rover | Backbone of the army | Infantry, Scout Rover | Rocket Trooper, Strike Drone |
| Artillery Rover | Long range, braces itself on outriggers | Buildings, groups | Scout Rover, Strike Drone |
| Transport Rover | Carries up to eight people safely to the destination | – | Rocket Trooper |
| **Drones** | | | |
| Recon Drone | Unarmed, flies over cliffs, finds mines | – | Rifleman |
| Strike Drone | Fast air strikes | Vehicles | Infantry, turrets |
| Cargo Drone | Brings resources home from remote depots | – | everything |

So the helpers differ 💡: Repair Bay and Med Bay work strongly, but only at their location; Field Rations heal people slowly everywhere. (The Repair Drone and the Field Technician were dropped on 15.12.2026 at your request: the buildings already do the job.)

### Combat

- Until the AI opponent arrives in stage 4, a dormant enemy outpost stands on the map. It defends itself, but never attacks on its own ✅
- Defeated people sink to the ground and are covered by sand after a while. Vehicles explode, the burnt-out wreck smokes for a while ✅
- Three stances: Aggressive (chases enemies), Defensive (returns to its spot), Hold Position; keys G, J, K. Plus attack-move with **F**, then click: fire at everything on the way ✅
  - F instead of A, because A already moves the camera with WASD
- Walls are drawn as a line of 3-metre pieces; wall and gate need no pylon 💡
- Near an existing wall the game suggests how the new wall joins it: past an end the line carries on, beside a piece a new line starts at a right angle towards the cursor ✅
- A gate can be set into an existing wall later; it replaces two pieces and their iron comes back ✅
- The gate slides open as soon as own units are near, and stays shut for the enemy ✅
- Units and turrets fire on their own at enemies in range ✅

## 6. Progress

Free research tree without ages, in four branches: Supply, Industry, Military and Terraforming ✅. The concrete tree below replaced the first rough proposal ✅.

Research should be visible, for example thicker armour plates or new carrying frames.

**Decided for stage 5 ✅**
- Research runs in the Research Lab. A tree window (key **F2** or a button next to the resource bar) shows the four branches; a click queues a research, the next free lab works on it. Each lab researches one thing at a time, several labs work in parallel
- Free from the start: **all buildings** except the Terraforming Tower, **all infantry** (Rifleman, Rocket Trooper, Sniper) and the light rovers (Scout, Combat, Transport Rover)
- Needs research: Artillery Rover, all drones, the faction specialities, upgrades and the Terraforming Tower
- In a 30 to 45 minute match about **two thirds** of the tree can be researched, so you have to pick priorities
- Upgrades come in **two levels and are visible** on the models: thicker shoulder plates, extra armour plates, bigger carrying frames
- Factions share the shapes but get their **own skin**: own colours and materials plus a few add-ons per building (Tharsis glass domes and panels, Solar Union rivets, armour plates and sandbags)
- Stage 5 is built in **one block** and ends with your feedback

**Changed after stage 7 at your request ✅** (current values in `Assets/Scripts/Research/ResearchType.cs`)
- The Research Lab is gone: every Command Center researches one entry at a time
- No research needs another one first; the strong ones cost more instead
- Only one level per upgrade; it shows the full kit on the models
- Military and Arsenal are one column. All drones, the Artillery Rover and the Cargo Drone are free from the start; only the faction specialities need research
- The Greenhouse Dome was dropped; Field Rations heal people slowly everywhere

| Branch | Research | Effect | Cost | Time |
|---|---|---|---|---|
| Supply | Efficient Electrolysis | Electrolyzers make 30 % more oxygen | 60 Si, 60 Fe | 45 s |
| Supply | Battery Chemistry | Battery Banks store twice as much | 75 Si, 75 Fe | 50 s |
| Supply | Field Rations | People heal slowly everywhere | 90 Si, 90 Fe | 50 s |
| Supply | Reactor Shielding | Reactors no longer explode when destroyed | 105 Si, 105 Fe | 60 s |
| Industry | Drill Bits | Mining 20 % faster | 60 Si, 60 Fe | 40 s |
| Industry | Carrying Frames | Workers carry 40 % more, bigger frame on the back | 120 Si, 120 Fe | 60 s |
| Industry | Prefab Modules | Construction 25 % faster | 105 Si, 105 Fe | 50 s |
| Industry | Trade Contracts | Supply Pad trades at better rates | 130 Si, 130 Fe | 60 s |
| Military | Infantry Armour | People take 25 % less damage, chest and shoulder armour | 140 Si, 100 Fe | 75 s |
| Military | Vehicle Plating | Vehicles take 25 % less damage, armour plates and side skirts | 140 Si, 160 Fe | 75 s |
| Military | Weapon Calibration | All weapons 20 % more damage, scopes and longer barrels | 200 Si, 200 Fe | 90 s |
| Military | Speciality 1 | Drone Swarm (Tharsis) or Siege Tank (Solar Union) | 300 Si, 200 Fe | 110 s |
| Military | Speciality 2 | Security Mech (Tharsis) or Mobile Outpost (Solar Union) | 300 Si, 260 Fe | 110 s |
| Terraforming | Atmosphere Processing | Unlocks the Terraforming Tower | 280 Si, 280 Fe | 90 s |
| Terraforming | Root Stock | Terraforming Tower builds 30 % faster | 210 Si, 210 Fe | 75 s |
| Terraforming | Radiation Shielding | People outdoors take half the radiation damage of solar storms | 120 Si, 120 Fe | 60 s |
| Terraforming | Weather Radar | Sandstorms are announced two minutes ahead instead of one, the Sensor Mast sees through them | 120 Si, 120 Fe | 60 s |

Tharsis pays 15 % less.

**Economy changed after stage 7 at your request ✅**
- More deposits than at first, but fewer again after the second round had too many. About 27 fields on the small map, 43 on the large one. All fields hold more than at first
- **Iron is common, silicon is rare (16.12.2026).** Each base has an ice field, two iron fields and only a small silicon seam (800). The rich silicon fields (2600) lie only in the middle of the map, two mirrored pairs (four on the large map), next to four iron pairs and one ice pair (twice as many on the large map). Around the large ice field in the middle lie two more mirrored pairs of ice (three on the large map)
- Cheap units cost only iron (and ice for people): Rifleman, Rocket Trooper, Scout Rover, Transport Rover. Big units and all research cost a lot of iron **and** silicon, so iron stays worth mining late in the match: Combat Rover 170 Fe 60 Si, Artillery Rover 200/90, Strike Drone 80/60, Drone Swarm 200/150, Security Mech 300/120, Siege Tank 360/140, Mobile Outpost 280/100
- The ice victory needs more than half of all ice fields, since there are many more now
- Colonists carry 12 per trip instead of 8 and mine faster; the Auto Drill brings 12 every 10 seconds
- Buildings use less power: the basic ones (Depot, Habitat, Barracks, Gun Turret, Supply Pad, Med Bay) only 1, Electrolyzer 4, Vehicle Factory 3; the later big consumers (Auto Drill 6, Drone Hangar, Repair Bay and Missile Turret 3) stay higher
- People need less air: the Command Center supplies 14, every Electrolyzer 16
- Map size on the setup screen: Small (256 m, as before) or Large (400 m, about 2.4 times the area, bases further apart); a click rebuilds the same map in the other size
- Resources on the setup screen: Normal or Plenty. Plenty doubles the contested fields in the valley, each 1.5 times as rich, plus one more ice pair; the home fields stay the same, so the match is about fast, aggressive expansion (16.12.2026)
- Modern minimap: dark slate with hill shade and contour lines, glowing resource dots (16.12.2026)
- Formations: a selected group can take the shape Line (L), Block (B) or Wedge (V) in the command panel; the group keeps it. Tanks, mechs and Combat Rovers go in front, infantry behind them, snipers, drones and transports further back, artillery at the very back. The group moves at the pace of its slowest member (16.12.2026)
- Selection: a mixed selection shows a card per unit kind. A click keeps only that kind, a right click takes one unit out, Shift + right click all of that kind
- Top right, the match time sits in its own box beside the Sol
- Idle colonists next to a deposit start mining it on their own
- Machines (drones, Security Mech) need no unit place and no oxygen
- The Easy opponent is weaker again: no research, a smaller economy, a later and smaller first attack
- Round of 16.12.2026: Easy weaker a third time: at most 6 colonists and 5 soldiers, only riflemen, no Terraforming Tower, no walls,
  first attack after about 22 minutes with three riflemen. The settings screen scrolls on low windows and leads back to the start page
  (Practice Map removed there, the start page has the Tutorial). The Field Guide has a Research chapter. The LAN host sees its own
  address. Once the navigation mesh stands, every deposit is checked: one that units cannot reach (e.g. on a mesa) moves to the
  nearest reachable free place, and the ground is laid again


## 7. Victory conditions

All four are wanted ✅. Each can be switched on and off before the match on a small settings screen ✅.

| Victory path | Rule 💡 |
|---|---|
| Destroy the enemy | The enemy Command Center is destroyed (simplified after stage 7) |
| Terraforming project | Complete the tower and hold it for 5 minutes; the enemy sees it on the map |
| Hold the ice fields | Hold more than half of the ice fields for 6 minutes. A field is held when own units or buildings are nearby and no enemies. A small flag shows the holder; a change only counts after 3 seconds, contested fields show a steady amber flag ✅ |
| Points on time | After 45 minutes on the small map, 90 minutes on the large map, economy, military, research and territory are counted |

- **End of the match:** a short camera flight to the decisive place, "Victory" or "Defeat", then statistics with history graphs and "Play again" ✅
- The Terraforming Tower can be built freely in stage 4, expensive and slow; from stage 5 on it sits behind research ✅
- Implemented in stage 4 💡: the tower costs 800 iron and 250 silicon, takes 3.5 minutes with one builder and grows visibly in five stages; while it runs the light over the map slowly turns from dusty pink towards a pale blue. Five ice fields: one at each base, a contested pair and one in the centre. A panel at the top right shows the clock, the ice field holders and the tower and score timers. The score counts half of all gathered resources, the value of destroyed enemies and the value of standing buildings plus 150 per held ice field

## 8. Mars as an environment

Sandstorms, day and night and solar storms ✅, no meteorites ✅. The values are proposals 💡.

- **Day and night** ✅ (decided 15.12.2026, built in stage 5): a full cycle lasts 8 minutes, about 5 minutes of day and 3 minutes of night including dusk and dawn. A match starts in the early morning, so the first night falls after about 5 minutes. Solar Arrays give no power at all at night, so Battery Banks, Reactor and Geothermal Plant carry the colony through it. Night changes only the look and the power: it is darker and bluer, windows glow, sight and combat stay the same. Battery Banks are sized so one bank bridges a whole night for a small load
- **Sandstorm** ✅ (decided 15.12.2026): moves across the map as a wall, about twice per match, 60 seconds of warning, lasts about 90 seconds at any one place. Inside it: half sight, hardly any solar power, drones must land, all units move 25 % slower. No damage
- **Solar storm** ✅ (decided 15.12.2026): 30 seconds of warning, about once per match, lasts about 45 seconds. The aurora shows as flickering green and violet light over the land (the camera never shows the sky). Drones must land and Gun and Missile Turrets shut down; vehicles keep driving. People outdoors lose about 40 % of their health over the whole storm (half with Radiation Shielding). Shelter, Command Center, Habitat and Transport Rover protect them; colonists run for cover on their own
- **Settings** ✅: sandstorms and solar storms can each be switched off on the settings screen; both are on by default
- **Fog of war:** the terrain is visible everywhere. You only see enemy units and buildings within sight of your units and buildings ✅

## 9. Animations and details

All four areas matter to you ✅. Concrete proposals 💡:

- **Workers and daily life:** drilling, welding, carrying crates, stretching, waving, wiping dust off the visor, running in danger
- **Buildings come alive:** construction with scaffold and crane in visible steps, steam, lights, smoke and sparks when damaged
- **Combat and destruction:** recoil, muzzle flash, shock waves, wrecks, air escaping from burst domes, collapsing buildings
- **Vehicles and nature:** suspension, tyre tracks and footprints that blow away, dust devils, drifting shadows

## 10. AI opponent

- Three levels: Easy, Normal, Hard. They differ in pace, skill and pressure: Easy hesitates, builds awkwardly and attacks small and late; Hard runs a fast economy, focuses fire, pulls back the wounded and attacks in several places ✅
- Plays by the same rules as you, without free resources or seeing through the fog ✅
- Three personalities, all from stage 4: aggressive, economic, fortress builder. Selectable before the match or random ✅
- First major attack on Normal after about 10 minutes, small scouting parties earlier. Aggressive earlier, fortress builder later; Easy about 4 minutes later, Hard about 3 minutes earlier ✅ (times 💡)
- Tries all enabled victory paths and reacts to yours 💡
- Implemented in stage 4 💡: the AI starts exactly like you. It scouts your base with its rover, sends a small probing party before the first wave, guards ice fields, attacks your tower or your ice fields first, counters the troop types it has seen, falls back below a third of its wave and always defends its base with the troops at home. The economic AI starts its Terraforming Tower after about 14 minutes, the aggressive one late, the fortress builder walls its approach with a gate

## 11. Sound

- Sound effects, atmospheric music and base warnings ✅
- Music and sound effects are generated by code (synthesizer sounds, noise, ambient pads), no downloaded files ✅ (decided 15.12.2026)
- No voices at all: base warnings are distinct signal tones together with the text message ✅ (decided 15.12.2026, replaces "only the base speaks")
- Units acknowledge orders only with radio clicks and tones ✅
- Music calm while building, more driving in combat ✅ (built: two generated loops in D minor that play in step and cross-fade when there is fighting near the camera)

## 12. Controls 💡

- Minimap, resource bar, build menu, selection panel with commands
- Build menu in four categories ✅ (decided 15.12.2026): Energy, Infrastructure, Military, Defense, as tabs above the buttons; C switches to the next one
- Save and load ✅ (decided 15.12.2026): several named save games from the pause menu, plus an automatic save every 5 minutes
- Pause, game speed ✅ (slow, normal, fast; in the pause menu under Settings)
- Settings ✅: volume for music and effects, graphics quality in three steps (Low, Medium, High); key bindings stay fixed. Kept between sessions
- Tutorial ✅ (decided 15.12.2026): its own practice map without an enemy, started from the main menu. After stage 7 extended to 14 steps: selecting and the camera, mining ice and iron, power and its range, Solar Arrays only by day, Battery Banks for the night (the night is brought forward to watch it), room in Command Center and Habitats, oxygen from the Electrolyzer, Barracks, Riflemen, a small fight and research

## 13. Deliberately not included

Online multiplayer over the internet (LAN only), campaign, meteorites, map editor, space battles, negotiations with the enemy.

## 14. Development order 💡

Every stage is playable and ends with your feedback.

| Stage | Content | New buildings and units |
|---|---|---|
| 0 ✔ | Prototype: map, camera, selection, movement | Placeholders |
| 1 ✔ | **Showpiece** in full animation quality, sets the style for everything else. Style approved by you on 14.12.2026 ✅ | Colonist, Scout Rover, Command Center |
| 2 ✔ | Economy: mining, building, power, oxygen, resource bar, minimap. Approved by you on 15.12.2026 ✅ | Pylon, Solar Array, Battery Bank, Habitat, Electrolyzer, Depot |
| 3 ✔ | Combat: counters, high ground, fog of war. The enemy is a dormant outpost. Approved by you on 15.12.2026 ✅ | Barracks, Vehicle Factory, Wall and Gate, Gun Turret, Rifleman, Rocket Trooper, Combat Rover |
| 4 ✔ | AI opponent and victory conditions. **From here on a complete match.** Approved by you on 15.12.2026 ✅ | Terraforming Tower |
| 5 ✔ | Research tree and expansion, plus day and night. Approved by you on 15.12.2026 ✅ | Research Lab, all remaining buildings, units and the faction specialities |
| 6 ✔ | Sandstorm, solar storm (day and night already came with stage 5). Approved by you on 15.12.2026 ✅ | – |
| 7 ✔ | Music and sounds (generated), signal tones, menus, saving, practice map, final version. Approved by you on 15.12.2026 ✅ | – |

## 15. Open points ❓

No open questions. Values and rules marked 💡 are starting points and can be adjusted during testing.

## Stage 8: LAN match against a second human (decisions 16.12.2026)

| Topic | Decision |
|---|---|
| Mode | Human against human, like the AI match today with a human instead of the AI ✅ |
| Network | Plain TCP from .NET, built into Windows, no download. Unity Netcode was chosen first, but its package came to 103 MB instead of the announced few MB, so it was not downloaded ✅ |
| Model | The host computer runs the match; the other one sends its orders and receives the state of units, buildings, deposits, stock and research five times a second. Moves show at once on the guest |
| Ports | 47820 (TCP, the match) and 47821 (UDP, announcing games in the LAN) |
| Finding each other | Running games in the LAN appear in a list automatically; the host's IP address can also be typed in ✅ |
| Connection lost | The match pauses for up to 60 seconds; the guest reconnects by itself and loads the match anew. Then the AI takes over the missing side (Normal). If the host is gone, the match ends for the guest. Leaving on purpose skips the wait ✅ |
| Settings | The host chooses map size, resources, victory paths, weather and its faction; the guest gets the other faction. Both can pause. No saving of LAN matches. Game speed set by the host ✅ |
| Your part | Allow the game through the Windows firewall on both computers when asked; one real test with two PCs |

## Stage 9: up to four players and alliances (decisions 17.12.2026)

| Topic | Decision |
|---|---|
| Seats | Four seats; each is a human (LAN), an AI with its own difficulty, or closed. At least two take part. So also alone against three AIs, or two humans against two AIs ✅ |
| Alliances | Set as teams before the match and changeable during it: offer, accept, end ✅ |
| Allies share | No attacks on each other, a shared view (fog of war and minimap) and a shared victory ✅ |
| Map | From three players on always the large map, starts in the four corners. With two players everything stays as today ✅ |
| Teams before the match | Each seat has a team number 1–4; the same number means allied from the start. Default: everyone on their own. A table "Players" on the settings screen: per seat AI or closed, faction, difficulty, opponent type and team; Start needs at least two teams ✅ |
| Factions and colours | Every player picks Tharsis Consortium, Solar Union or Random; the same faction may appear twice. Seat colours blue, red, green, yellow on the stripes, selection rings, flags and minimap. Allies show their own colour, the minimap marks allies with a light ring. With two players the opponent keeps the other faction, as before ✅ |
| During the match | A Diplomacy window (F3 and a button in the top bar) lists all players with Allied/Hostile. "Offer alliance": the other side accepts or declines within 60 seconds. "End alliance": a 30-second warning to both sides, then hostile. Nobody can be attacked by surprise |
| AI and alliances | An AI accepts an offer when at least one other opponent is still in the game and the offering player is not its current target. An AI never ends an alliance itself. Alliances between AIs only come from the teams before the match. An AI's target is the nearest hostile colony ✅ |
| No friendly fire | Units and turrets never pick allies as targets; splash damage and minefields spare allies. Allied gates stay closed to allies. A right click on an ally's building only moves there ✅ |
| Victory | An alliance wins together. Annihilation: every player outside the alliance has lost their Command Center. Terraforming and ice fields: the alliance completes and holds the tower, or holds more than half of the ice fields together. Points on time: the alliance with the highest sum of its members' points. What counts is the alliance at the moment of victory; allies who are already out share it ✅ |
| Ice fields | With four corners: one field at each base, four contested ones between neighbours and one in the centre, nine in all. Allies hold a field together; enemies meeting there contest it. Iron, silicon and vents come in fours, turned by a quarter each ✅ |
| Defeated players | Whoever loses their Command Center is out: their units and buildings fall apart, they watch the rest of the match with the whole map visible, or leave ✅ |
| LAN | The host opens a lobby with four seats and sets humans, AIs and teams; guests join an open human seat. The game list shows "2 of 3 players". Connection loss as in stage 8, per guest: the match pauses up to 60 s, then an AI (Normal) takes over that seat. If the host leaves, the match ends for everyone. Everyone can pause. With three or four players each guest picks a faction; with two the guest gets the other faction ✅ |
| Saving | Matches without LAN guests (alone against AIs) can be saved as today; LAN matches cannot. Saves keep the seats, alliances and players who are out; older saves load as two-player matches ✅ |
| Load 💡 | The host computer runs all four colonies and all AIs; for four players it should have at least six cores. The guests only display |
| Not included | Chat, giving resources to allies, shared control of units |
| Order | 9a: four colonies, colours, corner map, AI opponents, alliances and diplomacy, victory by alliance, playable alone against three AIs. 9b: LAN lobby with four seats and up to three guests. Each part ends with tests and your feedback |
| Versions (17.12.2026) | The start page shows small at the bottom the version and the build time, e.g. "Version 0.9.0 RC2 · Build 18.12.2026 18:30", so players see at once whether everyone has the same build. Version = stage (0.9 = stage 9); "RC" = release candidate handed out for testing, counted up with each one. LAN games only join with exactly the same version and build; the game list marks games of another build ✅ |

## Stage 10: up to eight players on a huge map (change request 18.12.2026)

First change request for the public release candidate: LAN parties with up to eight players, Windows and Linux together.

| Topic | Decision |
|---|---|
| Seats | Eight seats; each is a human (LAN), an AI with its own difficulty, or closed, as in stage 9. At least two take part. Also offline: alone against up to seven AIs ✅ |
| Map | A new huge map, 592 × 592 m (asked for about 560; the terrain is built in 48 m pieces, and the ring needs the room), about the same room per player as the large map with four. From five players on always the huge map; with three or four players the large map stays, with two everything stays as today ✅ |
| Starts | The eight bases lie evenly in a ring around the centre, so everyone has two neighbours at the same distance. With five to seven players the seats spread over the ring as evenly as possible 💡 |
| Ice fields 💡 | One field at each base, one between each pair of neighbours and one in the centre: 17 with eight players. Holding more than half wins. Iron, silicon and vents come in eights, turned by an eighth each |
| Teams | Team numbers 1–8; the same number means allied from the start, as in stage 9 💡 |
| Colours | Blue, red, green, yellow as before, plus violet, turquoise, pink and white ✅ |
| Points on time | On the huge map the match ends after 120 minutes ✅ |
| Unit limit | Stays at 120 per player plus 30 machines. Measured 18.12.2026 with eight full armies (1200 units) fighting in the middle: first 1 fps, because sight and target searches compared every unit with every other; with a grid that only looks at the neighbourhood 83 fps, so no lower limit is needed ✅ |
| LAN | Up to seven guests; the host may hold a few more connections for reconnects. Windows and Linux versions of the same release play together (same version and build stamp) ✅ |
| Load 💡 | The host computer runs all colonies and AIs; for eight players it should have a fast processor with at least eight cores. The guests only display |
| Saving | As in stage 9: matches without LAN guests can be saved; older saves keep loading 💡 |
| Version | 0.9.0 RC4: the change request goes into the next release candidate of the public version (decided 18.12.2026) ✅ |
| Steam vents | Every map with three or more players has steam vents. RC3 had none on many corner maps, because the rocks left no room for all copies at once; the missing ones now go on cleared, levelled ground. Maps that had their vents keep them unchanged ✅ |
| Nicknames (18.12.2026) | In a LAN game every player gives a short nickname of 2 to 16 characters, filled in with the computer's name and kept for next time. It shows with the colour, e.g. "Anna (Turquoise)", in the lobby, the seat table, the Diplomacy window, the notices ("Anna paused") and the end screen; AI seats read "AI Red". The host checks every name it receives: too long, control and formatting characters are cut, so nobody can change the screen with a name ✅ |
| Ready (18.12.2026) | Every guest confirms with "Ready"; the lobby shows a ✓ for everyone who is. AI seats are always ready. When the host changes teams, map or victory conditions, everyone's ready falls back, so nobody starts with settings they have not seen. The host is ready with "Start Match" ✅ |
| Start (18.12.2026) | When everyone is ready, the host included, a countdown of 5 seconds runs for all and then the match starts. Taking back ready, a player leaving or a change of settings stops the countdown ✅ |

## Stage 11: talking in LAN matches (decisions 19.12.2026)

From the list of improvements after RC4. Snapshots filtered by sight were proposed too and set aside.

| Topic | Decision |
|---|---|
| Chat | In LAN matches only. Enter opens a chat line to your allies, Shift+Enter one to everyone; the line says whom it goes to. Enter sends, Esc closes. Up to 100 characters, cleaned of markup by the host like nicknames; the host also drops floods ✅ |
| Chat display | The last messages show on the left above the selection panel for a few seconds (above the minimap sits the key help), with the sender's name in their colour: "Anna (Turquoise): …", "[All]" in front of a message to everyone 💡 |
| Map pings | Alt+click on the ground or on the minimap: a marker in your colour blinks there for you and your allies for 5 seconds, with a short tone and a line in the chat ("Anna (Turquoise) marks a place"). Clicking the line moves the camera there. One kind only ✅ |
| Surrender | In the pause menu, with a confirmation, in every match with more than one colony. Like a fallen Command Center: everything collapses and you watch the rest with the whole map open. Allies play on; with two players the other wins ✅ |
| Players who are out | See the whole map as before; they chat only with others who are out, and cannot ping, so nobody who sees everything can tell their allies where the enemy is ✅ |
| LAN sending | Each connection sends on a thread of its own, so a slow or stuck guest never holds up the host's game. While a state still waits to go out, that guest skips the next and then gets the whole state; a connection with more than 8 MB waiting counts as lost ✅ |
| LAN state | The host sends each guest the whole state once, then five times a second only what changed, in compact numbers (positions to about 2 cm). Every message carries a checksum of the whole state; a guest whose copy differs asks for the whole state at once ✅ |
| Version | 0.9.0 RC5 ✅ |

## Release 1.0.0 (decision 19.12.2026)

| Topic | Decision |
|---|---|
| Version | RC5 has been tested and becomes the first final release, 1.0.0, with the changes below ✅ |
| Linux | Stays experimental: built from the same code and tested in WSL 2, but not yet on a Linux computer with its own graphics driver ✅ |
| Settings screen | While a new match is set up, the resource bar at the top and the notifications on the left are hidden, so nothing distracts. The settings panel is wider (900 instead of 760 px) ✅ |
| Map sizes | Three buttons: Small, Large, Huge. Only the sizes the number of players allows can be chosen, the others are greyed out: two players small or large, three or four players large, five to eight players huge ✅ |
| Steam vents | Checked on 20 maps of each kind before the release: every map has vents, as many for every player; a Geothermal Plant fits on every vent and the colonists can walk there. The check found a few vents on ground too steep for the plant (huge map) and a few nobody could walk to: the ground under a steep vent is now levelled, and an unreachable vent moves to the nearest flat, reachable place, like a deposit ✅ |
| Start page | The line at the bottom reads "Against up to seven AIs or LAN players · Windows and Linux" (it still said three players); the Diplomacy window's note says three to eight players ✅ |

## Release 1.1.0 (decision 20.12.2026)

| Topic | Decision |
|---|---|
| Version | 1.1.0, released on GitHub as the latest final release after the full test round ✅ |
| New Game screen | Covers nearly the whole screen; only the controls help and the map preview on the right stay free. Faction and number of players, map size and weather, and the victory conditions sit side by side in two columns ✅ |
| Number of players | A row of buttons from 2 to 8 instead of eight seat rows to open and close: only as many seat rows show as there are players, each seat keeps its colour. New seats come as AIs; in a LAN game the host switches a seat between player and AI ✅ |
| Map building | Changing the number of players, the seats, the map size or the resources builds nothing and takes effect at once. The map is built when Start Match is pressed, and only if the settings changed what it depends on; the match then begins right away, without the settings screen again. The LAN host builds at the start too ✅ |
| Map preview | In place of the minimap while setting up: a sketch of the map whose size follows the map size (small, large, huge), with the starts where the map will have them, in the seat colours ✅ |
| Loading screen | Whenever a map is built (Start Match with new settings, New Map, Play again, LAN start, the start page, a save game): "MARS 2080", "Building the map…" and a random tip about the game; it fades out once the world stands ✅ |
| Title | "MARS 2080" on the settings screen and in the pause menu as on the start page: MARS light, 2080 orange ✅ |
| Pause menu | New button "Start Page": back to the start page without quitting the game ✅ |
