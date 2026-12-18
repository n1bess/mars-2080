using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>
    /// The in-game encyclopaedia, opened from the title screen: resources, buildings, units and weather.
    /// Numbers come straight from the game data, so they stay right when the balance changes.
    /// </summary>
    public sealed class FieldGuide
    {
        public static readonly string[] Chapters = { "Resources", "Buildings", "Units", "Research", "Weather" };

        sealed class Entry
        {
            public string Name;
            public Texture2D Picture;
            public Color Swatch;
            public string Text;
            public string Facts;
        }

        readonly VisualElement box;
        readonly VisualElement list;
        readonly VisualElement page;
        readonly GameAssets assets;
        readonly List<Button> tabs = new List<Button>();
        readonly List<Button> rows = new List<Button>();

        public FieldGuide(VisualElement parent, GameAssets assets, System.Action back)
        {
            this.assets = assets;
            box = Ui.Add(parent, "guide", true);
            box.name = "field-guide";
            VisualElement head = Ui.Add(box, "guide-head");
            Ui.AddLabel(head, "Field Guide", "menu-heading");
            VisualElement tabRow = Ui.Add(head, "guide-tabs");
            for (int i = 0; i < Chapters.Length; i++)
            {
                int chapter = i;
                tabs.Add(Ui.AddButton(tabRow, $"guide-{Chapters[i]}", Chapters[i], "setup-choice", () => Open(chapter)));
            }
            VisualElement body = Ui.Add(box, "guide-body");
            // Long names wrap; the list only scrolls up and down
            list = new ScrollView(ScrollViewMode.Vertical) { name = "guide-list", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            list.AddToClassList("guide-list");
            body.Add(list);
            page = new ScrollView { name = "guide-page" };
            page.AddToClassList("guide-page");
            body.Add(page);
            Ui.AddButton(box, "guide-back", "Back", "menu-button", back).AddToClassList("guide-back");
            Open(0);
        }

        public int EntryCount(int chapter) => EntriesOf(chapter).Count;

        public void Open(int chapter)
        {
            for (int i = 0; i < tabs.Count; i++) tabs[i].EnableInClassList("setup-choice-on", i == chapter);
            list.Clear();
            rows.Clear();
            List<Entry> entries = EntriesOf(chapter);
            for (int i = 0; i < entries.Count; i++)
            {
                Entry entry = entries[i];
                int index = i;
                Button row = Ui.AddButton(list, $"guide-entry-{i}", "", "guide-row", () => Show(entry, index));
                VisualElement thumb = Ui.Add(row, "guide-thumb");
                Paint(thumb, entry);
                Ui.AddLabel(row, entry.Name, "guide-row-name");
                rows.Add(row);
            }
            if (entries.Count > 0) Show(entries[0], 0);
        }

        void Show(Entry entry, int index)
        {
            for (int i = 0; i < rows.Count; i++) rows[i].EnableInClassList("guide-row-on", i == index);
            page.Clear();
            VisualElement top = Ui.Add(page, "guide-top");
            Paint(Ui.Add(top, "guide-picture"), entry);
            VisualElement titles = Ui.Add(top, "guide-titles");
            Ui.AddLabel(titles, entry.Name, "guide-name");
            if (!string.IsNullOrEmpty(entry.Facts)) Ui.AddLabel(titles, entry.Facts, "guide-facts");
            Ui.AddLabel(page, entry.Text, "guide-text");
        }

        static void Paint(VisualElement element, Entry entry)
        {
            if (entry.Picture != null) element.style.backgroundImage = entry.Picture;
            else element.style.backgroundColor = entry.Swatch;
        }

        List<Entry> EntriesOf(int chapter) => chapter switch
        {
            0 => ResourceEntries(),
            1 => BuildingEntries(),
            2 => UnitEntries(),
            3 => ResearchEntries(),
            _ => WeatherEntries(),
        };

        // ---- Research ----

        static readonly Dictionary<ResearchBranch, Color> BranchColours = new Dictionary<ResearchBranch, Color>
        {
            [ResearchBranch.Supply] = new Color(0.45f, 0.85f, 0.8f),
            [ResearchBranch.Industry] = new Color(0.85f, 0.55f, 0.3f),
            [ResearchBranch.Military] = new Color(0.85f, 0.32f, 0.28f),
            [ResearchBranch.Terraforming] = new Color(0.45f, 0.75f, 0.4f),
        };

        static readonly Dictionary<ResearchKind, string> ResearchLore = new Dictionary<ResearchKind, string>
        {
            [ResearchKind.EfficientElectrolysis] = "Better electrodes split more ice for the same power. The same Electrolyzers keep more people breathing, so the army can grow without new buildings.",
            [ResearchKind.BatteryChemistry] = "A new cell chemistry doubles what each Battery Bank holds. The colony gets through long nights and sandstorms on the power of the day.",
            [ResearchKind.FieldRations] = "Proper food and medicine in every pack. Wounded people slowly heal wherever they are, not only at the Repair Bay.",
            [ResearchKind.ReactorShielding] = "A heavy shield around the core. A destroyed Reactor no longer explodes and takes its neighbours with it.",
            [ResearchKind.DrillBits] = "Harder drill heads cut through rock and frozen ground faster. Every mining trip is shorter.",
            [ResearchKind.CarryingFrames] = "A bigger frame on every worker's back. Each trip brings home more, which counts most at distant fields.",
            [ResearchKind.PrefabModules] = "Walls and floors arrive ready-made from the factory. Every building goes up faster, the Terraforming Tower included.",
            [ResearchKind.TradeContracts] = "Long-term deals with the orbital traders. The Supply Pad gets more for every capsule it sends away.",
            [ResearchKind.InfantryArmour] = "Chest and shoulder plates for everyone on foot. People take a quarter less damage, and it shows on their suits.",
            [ResearchKind.VehiclePlating] = "Armour plates and side skirts for every vehicle. Rovers and tanks take a quarter less damage.",
            [ResearchKind.WeaponCalibration] = "Scopes, longer barrels and better ammunition. Every weapon of the colony, turrets included, hits a fifth harder.",
            [ResearchKind.AtmosphereProcessing] = "The plans for the Terraforming Tower. Finish the tower and hold it for five minutes to win by changing the sky of Mars.",
            [ResearchKind.RootStock] = "Hardy seeds and soil bacteria, ready before the tower stands. The Terraforming Tower is built 30 % faster.",
            [ResearchKind.RadiationShielding] = "Lead-lined helmets and suit layers. People outdoors take only half the radiation of a solar storm.",
            [ResearchKind.WeatherRadar] = "A radar that looks far over the horizon. Sandstorms are announced two minutes ahead, and Sensor Masts see through the dust.",
        };

        List<Entry> ResearchEntries()
        {
            var entries = new List<Entry>
            {
                new Entry { Name = "About research", Swatch = new Color(0.9f, 0.7f, 0.45f), Facts = "Command Center · F2 opens the research tree",
                    Text = "Research runs in the Command Center, one entry at a time; more entries wait in a queue. No entry needs another one first. " +
                           "Every entry costs iron and silicon, so the rare silicon from the middle of the map decides how fast a colony learns. " +
                           "Only the two faction specialities unlock new units; everything else makes the colony better at what it already does." },
            };
            foreach (ResearchType type in ResearchType.All)
            {
                if (type.Kind == ResearchKind.Speciality1 || type.Kind == ResearchKind.Speciality2)
                {
                    foreach (Faction faction in new[] { Faction.Tharsis, Faction.SolarUnion })
                    {
                        UnitKind unlocks = type.Kind == ResearchKind.Speciality1
                            ? (faction == Faction.Tharsis ? UnitKind.DroneSwarm : UnitKind.SiegeTank)
                            : (faction == Faction.Tharsis ? UnitKind.SecurityMech : UnitKind.MobileOutpost);
                        entries.Add(new Entry
                        {
                            Name = type.NameFor(faction), Picture = assets.IconOf(unlocks), Facts = $"{MatchSettings.Describe(faction)} only · {Describe(type)}",
                            Text = type.DescribeFor(faction) + ". A faction speciality: only this faction can research it.",
                        });
                    }
                    continue;
                }
                ResearchLore.TryGetValue(type.Kind, out string lore);
                entries.Add(new Entry
                {
                    Name = type.Name, Swatch = BranchColours[type.Branch], Facts = $"{type.Description} · {Describe(type)}",
                    Text = lore ?? type.Description,
                });
            }
            return entries;
        }

        static string Describe(ResearchType type) =>
            $"{type.Branch} · {type.Cost.Iron} iron, {type.Cost.Silicon} silicon · {type.Seconds:0} s";

        // ---- Resources ----

        static List<Entry> ResourceEntries() => new List<Entry>
        {
            new Entry { Name = "Ice", Swatch = new Color(0.55f, 0.78f, 0.95f), Facts = "Mined by Colonists and Cargo Drones · 12 per trip",
                Text = "Frozen water from the old Martian sea floor. Ice pays for people and for almost every building, and the Electrolyzer splits it into air. " +
                       "Large ice fields carry a small flag: hold more than half of them for six minutes to win the match." },
            new Entry { Name = "Iron", Swatch = new Color(0.78f, 0.42f, 0.25f), Facts = "Mined by Colonists and Cargo Drones · 12 per trip",
                Text = "Rust-red ore, the reason Mars is red, and the most common resource. Iron alone pays for the cheap units, walls and turrets; " +
                       "the big units and all research need plenty of it too. Every base has two iron fields, and more lie out in the valley." },
            new Entry { Name = "Silicon", Swatch = new Color(0.72f, 0.6f, 0.92f), Facts = "Rare · small seam at home, rich fields only in the middle · worth 1.75 at the Supply Pad",
                Text = "Glassy crystal for solar cells, sensors and electronics. Every piece of research and every big unit needs it. " +
                       "Only a small seam lies at home; the rich fields lie in the middle of the map, so whoever holds the middle gets the tanks." },
            new Entry { Name = "Power", Swatch = new Color(0.98f, 0.82f, 0.3f), Facts = "Solar Array, Reactor, Geothermal Plant · stored in Battery Banks",
                Text = "Buildings only work inside the range of a Power Pylon. Solar Arrays deliver nothing at night and little in a sandstorm, " +
                       "so Battery Banks carry the colony through the dark. When the demand is higher than the supply, every building runs slower." },
            new Entry { Name = "Oxygen", Swatch = new Color(0.45f, 0.9f, 0.85f), Facts = "Command Center 14 people · each Electrolyzer 16 more",
                Text = "Every person breathes, machines do not. Without enough air the reserve runs down; then people grow weak and no more can be trained. " +
                       "Nobody dies of it, but a breathless army loses fights." },
            new Entry { Name = "Room", Swatch = new Color(0.85f, 0.85f, 0.85f), Facts = "Each Habitat adds room for more units",
                Text = "People and vehicles need room in a Habitat. Drones and the Security Mech are pure machines and need no room at all, but a colony can run at most 30 of them." },
            new Entry { Name = "Geothermal Vent", Swatch = new Color(0.9f, 0.5f, 0.35f), Facts = "Needed for a Geothermal Plant",
                Text = "Warm cracks in the ground, a few on each side of the map. A Geothermal Plant on a vent gives steady power day and night." },
        };

        // ---- Buildings ----

        static readonly Dictionary<BuildingKind, string> BuildingLore = new Dictionary<BuildingKind, string>
        {
            [BuildingKind.CommandCenter] = "The heart of the colony and the first thing that landed. It trains Colonists, takes in resources, makes air for fourteen people and runs all research. Lose it and the match is lost.",
            [BuildingKind.PowerPylon] = "A cheap mast that carries power. Every building except walls, gates, shelters and the Sensor Mast must stand in a pylon's circle.",
            [BuildingKind.SolarArray] = "Panels that turn sunlight into power. They are cheap and silent, but give nothing at night and little in a sandstorm.",
            [BuildingKind.BatteryBank] = "Stores spare power by day and gives it back at night. Two or three of them keep the lights on until sunrise.",
            [BuildingKind.Depot] = "A drop-off point close to the mines. Shorter trips mean more resources per minute.",
            [BuildingKind.Habitat] = "Living quarters. Each one makes room for more units; without room no one new can be trained.",
            [BuildingKind.Electrolyzer] = "Splits ice into oxygen and hydrogen. Each one gives air for sixteen more people.",
            [BuildingKind.Barracks] = "Trains infantry: Riflemen, Rocket Troopers and Snipers.",
            [BuildingKind.VehicleFactory] = "Builds rovers and tanks. The big machines cost a lot of iron and silicon, so keep the mines busy.",
            [BuildingKind.Wall] = "Drag to build a whole line. Walls need no power and can stand anywhere, even over small stones.",
            [BuildingKind.Gate] = "A wall piece that opens for your own units and stays shut for the enemy.",
            [BuildingKind.GunTurret] = "A cheap machine gun against infantry and light vehicles. Select it to see its range.",
            [BuildingKind.TerraformingTower] = "A huge project that starts to give Mars an atmosphere. Finish it and keep it standing for five minutes to win. The enemy sees it on the map.",
            [BuildingKind.Reactor] = "A small nuclear reactor with plenty of power day and night. Expensive, but it frees you from the sun.",
            [BuildingKind.GeothermalPlant] = "Taps a geothermal vent for steady power. It must stand on a vent.",
            [BuildingKind.AutoDrill] = "Mines a deposit by itself, without workers. It needs a lot of power.",
            [BuildingKind.SupplyPad] = "A landing pad for supply rockets from orbit. Trade any resource for any other; the rate is worse than mining, but it is quick.",
            [BuildingKind.DroneHangar] = "Builds and services drones. Drones need no room and no air.",
            [BuildingKind.RepairBay] = "A gantry crane with a welding arm. Damaged vehicles that park beside it are repaired.",
            [BuildingKind.MedBay] = "Heals wounded people nearby.",
            [BuildingKind.MissileTurret] = "Long-range missiles against vehicles and drones. Strong, but hungry for power.",
            [BuildingKind.SensorMast] = "Sees far across the map. It needs no power and can stand anywhere; select it to see its range.",
            [BuildingKind.Shelter] = "A bunker for six people. They are safe from solar storms inside, and soldiers shoot out of the hatches.",
            [BuildingKind.Minefield] = "Hidden from the enemy until a detector finds it. It goes off once.",
            [BuildingKind.ForwardBase] = "A Mobile Outpost that has unfolded: power nearby, a drop-off point and wide sight, far from home.",
        };

        List<Entry> BuildingEntries()
        {
            var entries = new List<Entry>();
            foreach (BuildingKind kind in System.Enum.GetValues(typeof(BuildingKind)))
            {
                BuildingType type = BuildingType.Get(kind);
                if (type == null) continue;
                var facts = new List<string> { CostText(type.Cost), $"Health {type.MaxHealth}" };
                if (type.Power > 0f) facts.Add($"Gives {type.Power:0} power{(type.Solar ? " by day" : "")}");
                if (type.PowerUse > 0f) facts.Add($"Uses {type.PowerUse:0} power");
                if (type.Oxygen > 0) facts.Add($"Air for {type.Oxygen}");
                if (type.UnitSlots > 0) facts.Add($"Room for {type.UnitSlots}");
                if (type.Weapon != null) facts.Add($"Range {type.Weapon.Range:0} m");
                entries.Add(new Entry
                {
                    Name = type.Name,
                    Picture = Icon(() => assets.IconOf(kind)),
                    Facts = string.Join(" · ", facts),
                    Text = BuildingLore.TryGetValue(kind, out string lore) ? lore : type.Description,
                });
            }
            return entries;
        }

        // ---- Units ----

        static readonly Dictionary<UnitKind, string> UnitLore = new Dictionary<UnitKind, string>
        {
            [UnitKind.Colonist] = "Builds, mines and repairs. Idle Colonists next to a deposit start mining on their own. Select one to see what it carries.",
            [UnitKind.Rifleman] = "The backbone of every army: cheap, quick to train and good in numbers.",
            [UnitKind.Rover] = "A fast scout car. Good for finding the enemy and chasing down stragglers.",
            [UnitKind.RocketTrooper] = "Carries a rocket launcher that cracks vehicles and turrets. Weak against riflemen.",
            [UnitKind.CombatRover] = "An armoured six-wheeler with twin guns, the main battle vehicle.",
            [UnitKind.Sniper] = "Hits infantry from far away. Keep snipers behind the front line.",
            [UnitKind.ArtilleryRover] = "Shells buildings and turrets from beyond their range, but is helpless up close.",
            [UnitKind.TransportRover] = "Carries people safely across the map, even through a solar storm.",
            [UnitKind.ReconDrone] = "A small flying eye. It spots hidden minefields and sees over walls.",
            [UnitKind.StrikeDrone] = "A fast attack drone that harasses workers and light units.",
            [UnitKind.CargoDrone] = "Mines and carries resources like a Colonist, but needs no air and no room.",
            [UnitKind.DroneSwarm] = "Tharsis speciality: a cloud of small drones that swarms over its target. Needs research.",
            [UnitKind.SecurityMech] = "A four-legged guard machine. It needs no air and no room.",
            [UnitKind.SiegeTank] = "Solar Union speciality: a heavy tank with a long gun that breaks walls. Needs research.",
            [UnitKind.MobileOutpost] = "A truck that unfolds into a Forward Base wherever you need a second home.",
        };

        List<Entry> UnitEntries()
        {
            var entries = new List<Entry>();
            foreach (UnitType type in UnitType.All)
            {
                UnitKind kind = type.Kind;
                var facts = new List<string> { CostText(type.Cost), $"Health {type.MaxHealth}", $"Speed {type.Speed:0.#}" };
                if (type.Weapon != null) facts.Add($"Range {type.Weapon.Range:0} m");
                if (type.IsMachine) facts.Add($"Machine: no room, no air, at most {Colony.MaxMachines} per colony");
                if (type.Faction.HasValue) facts.Add(type.Faction == Faction.Tharsis ? "Tharsis only" : "Solar Union only");
                entries.Add(new Entry
                {
                    Name = type.Name,
                    Picture = Icon(() => assets.IconOf(kind)),
                    Facts = string.Join(" · ", facts),
                    Text = UnitLore.TryGetValue(kind, out string lore) ? lore : type.Description,
                });
            }
            return entries;
        }

        // ---- Weather ----

        static List<Entry> WeatherEntries() => new List<Entry>
        {
            new Entry { Name = "Day and Night", Swatch = new Color(0.25f, 0.28f, 0.5f), Facts = "A Sol has a long day and a shorter night",
                Text = "The clock top right shows the Sol and the time left until sunset. At night Solar Arrays stop and the colony lives on its batteries. " +
                       "Build Battery Banks before the first sunset, or everything slows down in the dark." },
            new Entry { Name = "Sandstorm", Swatch = new Color(0.8f, 0.55f, 0.32f),
                Facts = $"Sight −{Weather.SandSight * 100f:0} % · pace −{Weather.SandPace * 100f:0} % · solar −{Weather.SandSolar * 100f:0} %",
                Text = "A wall of dust that rolls across the map in one direction. Inside it units see less and move slower, drones are grounded and Solar Arrays nearly stop. " +
                       "A warning comes before it arrives: charge the batteries, and use the cover of the dust to attack unseen." },
            new Entry { Name = "Solar Storm", Swatch = new Color(0.95f, 0.85f, 0.4f),
                Facts = $"{Weather.SolarSeconds:0} seconds · people outdoors lose up to {Weather.SolarHarm * 100f:0} % health",
                Text = "A burst of radiation from the sun. People out in the open are hurt; inside buildings, shelters and transport rovers they are safe. " +
                       "Machines do not care. Radiation Shielding research softens the harm." },
        };

        // ---- Helpers ----

        static string CostText(Cost cost)
        {
            var parts = new List<string>();
            if (cost.Ice > 0) parts.Add($"{cost.Ice} ice");
            if (cost.Iron > 0) parts.Add($"{cost.Iron} iron");
            if (cost.Silicon > 0) parts.Add($"{cost.Silicon} silicon");
            return parts.Count > 0 ? "Costs " + string.Join(", ", parts) : "Free";
        }

        static Texture2D Icon(System.Func<Texture2D> get)
        {
            try { return get(); }
            catch (System.Exception) { return null; }
        }
    }
}
