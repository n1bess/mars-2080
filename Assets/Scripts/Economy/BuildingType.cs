using UnityEngine;

namespace MarsGame
{
    public enum BuildingKind
    {
        CommandCenter, PowerPylon, SolarArray, BatteryBank, Depot, Habitat, Electrolyzer, Barracks, VehicleFactory, Wall, Gate, GunTurret, TerraformingTower,
        Reactor, GeothermalPlant, AutoDrill, SupplyPad, DroneHangar, RepairBay, MedBay, MissileTurret, SensorMast, Shelter, Minefield,
        ForwardBase
    }

    /// <summary>Fixed values of a building type. Power in kW, ranges in metres.</summary>
    public sealed class BuildingType
    {
        public BuildingKind Kind;
        public string Name;
        public string Description;
        public Cost Cost;
        public float BuildSeconds;
        public int MaxHealth;

        /// <summary>Footprint: x width, y depth. Round buildings use x as the diameter.</summary>
        public Vector2 Size;
        public bool Round;
        public float Height;

        public float Power;
        public float PowerUse;
        public float Storage;

        /// <summary>Generates only while the sun is up.</summary>
        public bool Solar;

        /// <summary>Radius in which other buildings receive power. 0: passes none on.</summary>
        public float SupplyRadius;

        public int UnitSlots;
        public int Oxygen;
        public bool DropOff;

        /// <summary>How far beyond its edge the building spots enemies (and clears the fog of war).</summary>
        public float Sight = 18f;
        public Weapon Weapon;

        /// <summary>Reach drawn on the ground when selected or placed: the gun range, or how far a Sensor Mast sees.</summary>
        public float ShownRange => Weapon != null ? Weapon.Range : Kind == BuildingKind.SensorMast ? Sight : 0f;

        /// <summary>Units trained here, or null.</summary>
        public UnitKind[] Trains;

        /// <summary>Needs no pylon nearby: walls and gates.</summary>
        public bool Freestanding;

        /// <summary>Drawn as a line of equal pieces; touches walls and gates without a lane.</summary>
        public bool Segment;

        /// <summary>Seen by every faction from anywhere, fog or not.</summary>
        public bool Landmark;

        /// <summary>Only stands on a steam vent.</summary>
        public bool NeedsVent;

        /// <summary>Only stands next to a deposit, which it then mines on its own.</summary>
        public bool NeedsDeposit;

        /// <summary>Heals people (or repairs vehicles) within this distance of its edge, in health per second.</summary>
        public float CareRadius;
        public float CareRate;
        public bool CaresForVehicles;

        /// <summary>People that can take cover inside.</summary>
        public int Garrison;

        /// <summary>People that can wait out a solar storm inside, without shooting from it.</summary>
        public int Refuge;

        public int Seats => Garrison + Refuge;

        /// <summary>Invisible to the enemy unless a detector is near: minefields.</summary>
        public bool Hidden;

        /// <summary>Finds hidden minefields within its sight.</summary>
        public bool Detector;

        /// <summary>Damage dealt around it when it is destroyed.</summary>
        public float Blast;

        /// <summary>Not in the build menu: comes from a unit, like the unfolded Mobile Outpost.</summary>
        public bool Deployed;

        public bool SpreadsPower => SupplyRadius > 0f;
        public float OuterRadius => Round ? Size.x * 0.5f : Size.magnitude * 0.5f;

        public static readonly BuildingType CommandCenter = new BuildingType
        {
            Kind = BuildingKind.CommandCenter, Name = "Command Center", Description = "Heart of the colony. Trains crews, stores resources, shelters 12 people from solar storms",
            Cost = new Cost(0, 400, 100), BuildSeconds = 60f, MaxHealth = 1500, Size = new Vector2(14.6f, 14.6f), Round = true, Height = 8.5f,
            Power = 12f, SupplyRadius = 30f, UnitSlots = 12, Oxygen = 14, DropOff = true, Sight = 32f, Trains = new[] { UnitKind.Colonist }, Refuge = 12
        };

        public static readonly BuildingType PowerPylon = new BuildingType
        {
            Kind = BuildingKind.PowerPylon, Name = "Power Pylon", Description = "Extends the power grid. Every building needs a pylon or generator nearby",
            Cost = new Cost(0, 15, 0), BuildSeconds = 5f, MaxHealth = 120, Size = new Vector2(1.8f, 1.8f), Height = 6.6f,
            SupplyRadius = 17f
        };

        public static readonly BuildingType SolarArray = new BuildingType
        {
            Kind = BuildingKind.SolarArray, Name = "Solar Array", Description = "Cheap power, but only by day. Nothing at night",
            Cost = new Cost(0, 50, 0), BuildSeconds = 10f, MaxHealth = 160, Size = new Vector2(6f, 3.4f), Height = 3.4f,
            Power = 8f, SupplyRadius = 9f, Solar = true
        };

        public static readonly BuildingType BatteryBank = new BuildingType
        {
            Kind = BuildingKind.BatteryBank, Name = "Battery Bank", Description = "Charges with surplus power by day and gives up to 10 power back, enough for a whole night",
            Cost = new Cost(0, 60, 20), BuildSeconds = 12f, MaxHealth = 220, Size = new Vector2(4f, 2.8f), Height = 2.6f,
            Storage = 1800f, SupplyRadius = 9f
        };

        public static readonly BuildingType Depot = new BuildingType
        {
            Kind = BuildingKind.Depot, Name = "Depot", Description = "Drop-off point. Place it close to distant deposits",
            Cost = new Cost(0, 80, 0), BuildSeconds = 16f, MaxHealth = 450, Size = new Vector2(7f, 5f), Height = 4.6f,
            PowerUse = 1f, DropOff = true
        };

        public static readonly BuildingType Habitat = new BuildingType
        {
            Kind = BuildingKind.Habitat, Name = "Habitat", Description = "Living quarters, room for 8 more units. Six people wait out a solar storm inside",
            Cost = new Cost(0, 120, 0), BuildSeconds = 28f, MaxHealth = 600, Size = new Vector2(10f, 7f), Height = 4.2f,
            PowerUse = 1f, UnitSlots = 8, Refuge = 6
        };

        public static readonly BuildingType Electrolyzer = new BuildingType
        {
            Kind = BuildingKind.Electrolyzer, Name = "Electrolyzer", Description = "Splits ice into oxygen for 12 more people",
            Cost = new Cost(0, 130, 0), BuildSeconds = 26f, MaxHealth = 500, Size = new Vector2(7.4f, 6.4f), Height = 5.4f,
            PowerUse = 4f, Oxygen = 16
        };

        public static readonly BuildingType Barracks = new BuildingType
        {
            Kind = BuildingKind.Barracks, Name = "Barracks", Description = "Trains infantry: Riflemen, Rocket Troopers and Snipers",
            Cost = new Cost(0, 150, 0), BuildSeconds = 30f, MaxHealth = 900, Size = new Vector2(10f, 8f), Height = 4f,
            PowerUse = 1f, Trains = new[] { UnitKind.Rifleman, UnitKind.RocketTrooper, UnitKind.Sniper }
        };

        public static readonly BuildingType VehicleFactory = new BuildingType
        {
            Kind = BuildingKind.VehicleFactory, Name = "Vehicle Factory", Description = "Builds rovers and the heavy faction vehicles",
            Cost = new Cost(0, 220, 40), BuildSeconds = 40f, MaxHealth = 1200, Size = new Vector2(12f, 10f), Height = 6.5f,
            PowerUse = 3f, Trains = new[] { UnitKind.Rover, UnitKind.CombatRover, UnitKind.TransportRover, UnitKind.ArtilleryRover, UnitKind.SecurityMech, UnitKind.SiegeTank, UnitKind.MobileOutpost }
        };

        public static readonly BuildingType Wall = new BuildingType
        {
            Kind = BuildingKind.Wall, Name = "Wall", Description = "Blocks the way. Drag to build a whole line, no power needed",
            Cost = new Cost(0, 8, 0), BuildSeconds = 5f, MaxHealth = 400, Size = new Vector2(3f, 1.3f), Height = 2.6f,
            Sight = 4f, Freestanding = true, Segment = true
        };

        public static readonly BuildingType Gate = new BuildingType
        {
            Kind = BuildingKind.Gate, Name = "Gate", Description = "Opens for your own units, stays shut for the enemy. Can replace two pieces of an existing wall",
            Cost = new Cost(0, 40, 0), BuildSeconds = 12f, MaxHealth = 700, Size = new Vector2(6f, 1.6f), Height = 3.6f,
            Sight = 6f, Freestanding = true, Segment = true
        };

        public static readonly BuildingType GunTurret = new BuildingType
        {
            Kind = BuildingKind.GunTurret, Name = "Gun Turret", Description = "Shoots at enemies in range. Strong against infantry, needs power",
            Cost = new Cost(0, 90, 20), BuildSeconds = 20f, MaxHealth = 500, Size = new Vector2(3.2f, 3.2f), Round = true, Height = 3.6f,
            PowerUse = 1f, Sight = 20f, Weapon = Weapon.TurretGun
        };

        public static readonly BuildingType TerraformingTower = new BuildingType
        {
            Kind = BuildingKind.TerraformingTower, Name = "Terraforming Tower",
            Description = "Victory structure. Complete it and hold it for 5 minutes. Everyone can see it",
            Cost = new Cost(0, 800, 250), BuildSeconds = 210f, MaxHealth = 3500, Size = new Vector2(11f, 11f), Round = true, Height = 31f,
            Sight = 14f, Landmark = true
        };

        /// <summary>Fixed blast radius of exploding buildings.</summary>
        public const float BlastRadius = 12f;

        public static readonly BuildingType Reactor = new BuildingType
        {
            Kind = BuildingKind.Reactor, Name = "Reactor", Description = "Strong power day and night. Explodes when destroyed",
            Cost = new Cost(0, 300, 120), BuildSeconds = 50f, MaxHealth = 900, Size = new Vector2(9f, 9f), Round = true, Height = 9f,
            Power = 45f, SupplyRadius = 14f, Blast = 300f
        };

        public static readonly BuildingType GeothermalPlant = new BuildingType
        {
            Kind = BuildingKind.GeothermalPlant, Name = "Geothermal Plant", Description = "Constant power. Only stands on a steam vent",
            Cost = new Cost(0, 220, 40), BuildSeconds = 40f, MaxHealth = 900, Size = new Vector2(9f, 7f), Height = 7f,
            Power = 32f, SupplyRadius = 12f, NeedsVent = true, Freestanding = true
        };

        public static readonly BuildingType AutoDrill = new BuildingType
        {
            Kind = BuildingKind.AutoDrill, Name = "Auto Drill", Description = "Mines the deposit next to it without workers. Needs a lot of power",
            Cost = new Cost(0, 140, 30), BuildSeconds = 25f, MaxHealth = 400, Size = new Vector2(4f, 4f), Height = 5f,
            PowerUse = 6f, NeedsDeposit = true
        };

        public static readonly BuildingType SupplyPad = new BuildingType
        {
            Kind = BuildingKind.SupplyPad, Name = "Supply Pad", Description = "Trades any resource for any other. A capsule lands with the goods",
            Cost = new Cost(0, 160, 40), BuildSeconds = 30f, MaxHealth = 500, Size = new Vector2(9f, 9f), Round = true, Height = 2f,
            PowerUse = 1f
        };

        public static readonly BuildingType DroneHangar = new BuildingType
        {
            Kind = BuildingKind.DroneHangar, Name = "Drone Hangar", Description = "Builds drones once they are researched",
            Cost = new Cost(0, 200, 80), BuildSeconds = 40f, MaxHealth = 900, Size = new Vector2(10f, 9f), Height = 5.5f,
            PowerUse = 3f, Trains = new[] { UnitKind.ReconDrone, UnitKind.StrikeDrone, UnitKind.CargoDrone, UnitKind.DroneSwarm }
        };

        public static readonly BuildingType RepairBay = new BuildingType
        {
            Kind = BuildingKind.RepairBay, Name = "Repair Bay", Description = "Repairs vehicles parked next to it, quickly",
            Cost = new Cost(0, 150, 30), BuildSeconds = 25f, MaxHealth = 700, Size = new Vector2(9f, 7f), Height = 4.5f,
            PowerUse = 3f, CareRadius = 7f, CareRate = 10f, CaresForVehicles = true
        };

        public static readonly BuildingType MedBay = new BuildingType
        {
            Kind = BuildingKind.MedBay, Name = "Med Bay", Description = "Heals people standing next to it, quickly",
            Cost = new Cost(40, 120, 30), BuildSeconds = 25f, MaxHealth = 600, Size = new Vector2(8f, 6f), Height = 4f,
            PowerUse = 1f, CareRadius = 7f, CareRate = 4f
        };

        public static readonly BuildingType MissileTurret = new BuildingType
        {
            Kind = BuildingKind.MissileTurret, Name = "Missile Turret", Description = "Long range against vehicles and drones, needs power",
            Cost = new Cost(0, 140, 50), BuildSeconds = 25f, MaxHealth = 550, Size = new Vector2(3.6f, 3.6f), Round = true, Height = 4.2f,
            PowerUse = 3f, Sight = 26f, Weapon = Weapon.TurretMissiles
        };

        public static readonly BuildingType SensorMast = new BuildingType
        {
            Kind = BuildingKind.SensorMast, Name = "Sensor Mast", Description = "Sees very far and finds hidden minefields. Needs no power and stands anywhere",
            Cost = new Cost(0, 80, 30), BuildSeconds = 15f, MaxHealth = 250, Size = new Vector2(2.4f, 2.4f), Round = true, Height = 12f,
            Sight = 40f, Detector = true, Freestanding = true
        };

        public static readonly BuildingType Shelter = new BuildingType
        {
            Kind = BuildingKind.Shelter, Name = "Shelter", Description = "Six people take cover inside. Soldiers shoot from the hatches",
            Cost = new Cost(0, 160, 0), BuildSeconds = 25f, MaxHealth = 1400, Size = new Vector2(8f, 6f), Height = 3.6f,
            Sight = 14f, Garrison = 6, Freestanding = true
        };

        public static readonly BuildingType Minefield = new BuildingType
        {
            Kind = BuildingKind.Minefield, Name = "Minefield", Description = "Hidden from the enemy until a detector finds it. Goes off once",
            Cost = new Cost(0, 30, 10), BuildSeconds = 6f, MaxHealth = 60, Size = new Vector2(4f, 4f), Height = 0.3f,
            Sight = 0f, Hidden = true, Freestanding = true
        };

        public static readonly BuildingType ForwardBase = new BuildingType
        {
            Kind = BuildingKind.ForwardBase, Name = "Forward Base", Description = "Unfolded Mobile Outpost: power nearby, drop-off point, wide sight",
            Cost = new Cost(0, 260, 60), BuildSeconds = 8f, MaxHealth = 600, Size = new Vector2(7f, 7f), Round = true, Height = 4.5f,
            Power = 8f, SupplyRadius = 14f, DropOff = true, Sight = 22f, Freestanding = true, Deployed = true
        };

        /// <summary>Everything the player can build, in build menu order.</summary>
        public static readonly BuildingType[] Buildable =
        {
            PowerPylon, SolarArray, BatteryBank, Reactor, GeothermalPlant, Depot, Habitat, Electrolyzer, AutoDrill, SupplyPad,
            Barracks, VehicleFactory, DroneHangar, RepairBay, MedBay, Wall, Gate, GunTurret, MissileTurret, SensorMast, Shelter, Minefield, TerraformingTower
        };

        public static BuildingType Get(BuildingKind kind) => kind switch
        {
            BuildingKind.CommandCenter => CommandCenter,
            BuildingKind.ForwardBase => ForwardBase,
            _ => System.Array.Find(Buildable, type => type.Kind == kind),
        };

        BuildingType() { }
    }
}
