namespace MarsGame
{
    public enum UnitKind
    {
        Colonist, Rifleman, Rover, RocketTrooper, CombatRover,
        Sniper, ArtilleryRover, TransportRover, ReconDrone, StrikeDrone, CargoDrone,
        DroneSwarm, SecurityMech, SiegeTank, MobileOutpost
    }

    /// <summary>Fixed values of a unit type.</summary>
    public sealed class UnitType
    {
        public UnitKind Kind;
        public string Name;
        public string Plural;
        public string Description;
        public Cost Cost;
        public float TrainSeconds;
        public int MaxHealth;
        public float Speed;
        public float Acceleration;
        public float TurnSpeed;
        public float Radius;
        public float Height;

        /// <summary>How far the unit spots enemies in the fog.</summary>
        public float Sight;
        public Weapon Weapon;

        /// <summary>People need oxygen, vehicles bring their own.</summary>
        public bool IsPerson;

        /// <summary>Drones fly over cliffs and buildings instead of driving on the ground.</summary>
        public bool Flies;
        public bool IsVehicle => !IsPerson && !Flies;

        /// <summary>Drones and the Security Mech run without a crew: no unit slot, no oxygen.</summary>
        public bool IsMachine => Flies || Kind == UnitKind.SecurityMech;
        public bool IsWorker => Gathers;
        public bool Gathers => Kind == UnitKind.Colonist || Kind == UnitKind.CargoDrone;

        /// <summary>People it can carry.</summary>
        public int Seats;

        /// <summary>Finds hidden minefields within its sight.</summary>
        public bool Detector;

        /// <summary>Only this faction can build it; null for both.</summary>
        public Faction? Faction;

        public ArmorKind Armor => IsPerson ? ArmorKind.Person : Flies ? ArmorKind.Drone : ArmorKind.Vehicle;

        UnitType() { }

        static readonly UnitType Colonist = new UnitType
        {
            Kind = UnitKind.Colonist, Name = "Colonist", Plural = "Colonists", Description = "Mines resources, builds and demolishes",
            Cost = new Cost(50, 0, 0), TrainSeconds = 12f, MaxHealth = 40,
            Speed = 5f, Acceleration = 24f, TurnSpeed = 540f, Radius = 0.6f, Height = 2.5f, IsPerson = true, Sight = 12f, Weapon = Weapon.Pistol
        };

        static readonly UnitType Rifleman = new UnitType
        {
            Kind = UnitKind.Rifleman, Name = "Rifleman", Plural = "Riflemen", Description = "Basic trooper with a rail rifle. Strong against Rocket Troopers",
            Cost = new Cost(60, 20, 0), TrainSeconds = 14f, MaxHealth = 60,
            Speed = 5.5f, Acceleration = 26f, TurnSpeed = 540f, Radius = 0.65f, Height = 2.5f, IsPerson = true, Sight = 16f, Weapon = Weapon.Rifle
        };

        static readonly UnitType RocketTrooper = new UnitType
        {
            Kind = UnitKind.RocketTrooper, Name = "Rocket Trooper", Plural = "Rocket Troopers", Description = "Anti-armour rockets. Strong against vehicles and turrets",
            Cost = new Cost(60, 50, 0), TrainSeconds = 18f, MaxHealth = 55,
            Speed = 5f, Acceleration = 24f, TurnSpeed = 500f, Radius = 0.65f, Height = 2.5f, IsPerson = true, Sight = 16f, Weapon = Weapon.Rockets
        };

        static readonly UnitType Rover = new UnitType
        {
            Kind = UnitKind.Rover, Name = "Scout Rover", Plural = "Scout Rovers", Description = "Fast vehicle with a light gun and wide sight",
            Cost = new Cost(0, 100, 0), TrainSeconds = 18f, MaxHealth = 120,
            Speed = 10f, Acceleration = 12f, TurnSpeed = 170f, Radius = 1.7f, Height = 2.6f, Sight = 26f, Weapon = Weapon.LightGun
        };

        static readonly UnitType CombatRover = new UnitType
        {
            Kind = UnitKind.CombatRover, Name = "Combat Rover", Plural = "Combat Rovers", Description = "Armoured twin autocannon. Strong against infantry and scouts",
            Cost = new Cost(0, 170, 60), TrainSeconds = 26f, MaxHealth = 320,
            Speed = 7.5f, Acceleration = 8f, TurnSpeed = 120f, Radius = 1.9f, Height = 3f, Sight = 18f, Weapon = Weapon.Autocannon
        };

        static readonly UnitType Sniper = new UnitType
        {
            Kind = UnitKind.Sniper, Name = "Sniper", Plural = "Snipers", Description = "Very long range against infantry, best from high ground",
            Cost = new Cost(60, 30, 20), TrainSeconds = 20f, MaxHealth = 45,
            Speed = 5f, Acceleration = 24f, TurnSpeed = 480f, Radius = 0.65f, Height = 2.5f, IsPerson = true, Sight = 24f, Weapon = Weapon.SniperRifle
        };

        static readonly UnitType ArtilleryRover = new UnitType
        {
            Kind = UnitKind.ArtilleryRover, Name = "Artillery Rover", Plural = "Artillery Rovers", Description = "Braces on outriggers and shells buildings and groups from afar",
            Cost = new Cost(0, 200, 90), TrainSeconds = 30f, MaxHealth = 220,
            Speed = 6.5f, Acceleration = 6f, TurnSpeed = 100f, Radius = 2f, Height = 3f, Sight = 16f, Weapon = Weapon.Howitzer
        };

        static readonly UnitType TransportRover = new UnitType
        {
            Kind = UnitKind.TransportRover, Name = "Transport Rover", Plural = "Transport Rovers", Description = "Carries up to eight people safely. Right-click it with people selected",
            Cost = new Cost(0, 120, 0), TrainSeconds = 20f, MaxHealth = 260,
            Speed = 9f, Acceleration = 9f, TurnSpeed = 130f, Radius = 2.1f, Height = 3.2f, Sight = 16f, Seats = 8
        };

        static readonly UnitType ReconDrone = new UnitType
        {
            Kind = UnitKind.ReconDrone, Name = "Recon Drone", Plural = "Recon Drones", Description = "Unarmed, flies over cliffs, sees far and finds minefields",
            Cost = new Cost(0, 40, 30), TrainSeconds = 14f, MaxHealth = 60,
            Speed = 13f, Acceleration = 14f, TurnSpeed = 260f, Radius = 0.9f, Height = 1f, Sight = 30f, Flies = true, Detector = true
        };

        static readonly UnitType StrikeDrone = new UnitType
        {
            Kind = UnitKind.StrikeDrone, Name = "Strike Drone", Plural = "Strike Drones", Description = "Fast air strikes with micro missiles. Strong against vehicles",
            Cost = new Cost(0, 80, 60), TrainSeconds = 20f, MaxHealth = 110,
            Speed = 14f, Acceleration = 16f, TurnSpeed = 240f, Radius = 1.1f, Height = 1f, Sight = 18f, Flies = true, Weapon = Weapon.DroneMissiles
        };

        static readonly UnitType CargoDrone = new UnitType
        {
            Kind = UnitKind.CargoDrone, Name = "Cargo Drone", Plural = "Cargo Drones", Description = "Flying worker: mines and carries resources home over cliffs",
            Cost = new Cost(0, 60, 30), TrainSeconds = 16f, MaxHealth = 70,
            Speed = 10f, Acceleration = 10f, TurnSpeed = 220f, Radius = 1f, Height = 1f, Sight = 12f, Flies = true
        };

        static readonly UnitType DroneSwarm = new UnitType
        {
            Kind = UnitKind.DroneSwarm, Name = "Drone Swarm", Plural = "Drone Swarms", Description = "Eight small drones that circle their target like birds. Strong against vehicles",
            Cost = new Cost(0, 200, 150), TrainSeconds = 32f, MaxHealth = 400,
            Speed = 12f, Acceleration = 14f, TurnSpeed = 260f, Radius = 2f, Height = 1f, Sight = 18f, Flies = true, Weapon = Weapon.SwarmZappers,
            Faction = MarsGame.Faction.Tharsis
        };

        static readonly UnitType SecurityMech = new UnitType
        {
            Kind = UnitKind.SecurityMech, Name = "Security Mech", Plural = "Security Mechs", Description = "Four-legged robot with a rotary gun. Strong against infantry",
            Cost = new Cost(0, 300, 120), TrainSeconds = 36f, MaxHealth = 620,
            Speed = 6.5f, Acceleration = 10f, TurnSpeed = 160f, Radius = 1.8f, Height = 3.2f, Sight = 18f, Weapon = Weapon.RotaryGun,
            Faction = MarsGame.Faction.Tharsis
        };

        static readonly UnitType SiegeTank = new UnitType
        {
            Kind = UnitKind.SiegeTank, Name = "Siege Tank", Plural = "Siege Tanks", Description = "Slow tracked tank with a huge cannon. Very strong against buildings",
            Cost = new Cost(0, 360, 140), TrainSeconds = 40f, MaxHealth = 900,
            Speed = 4.5f, Acceleration = 4f, TurnSpeed = 70f, Radius = 2.5f, Height = 3.6f, Sight = 18f, Weapon = Weapon.SiegeCannon,
            Faction = MarsGame.Faction.SolarUnion
        };

        static readonly UnitType MobileOutpost = new UnitType
        {
            Kind = UnitKind.MobileOutpost, Name = "Mobile Outpost", Plural = "Mobile Outposts", Description = "Unfolds into a forward base with power and a drop-off point",
            Cost = new Cost(0, 280, 100), TrainSeconds = 34f, MaxHealth = 600,
            Speed = 6f, Acceleration = 5f, TurnSpeed = 90f, Radius = 2.4f, Height = 3.4f, Sight = 18f,
            Faction = MarsGame.Faction.SolarUnion
        };

        static readonly UnitType[] all =
        {
            Colonist, Rifleman, Rover, RocketTrooper, CombatRover, Sniper, ArtilleryRover, TransportRover,
            ReconDrone, StrikeDrone, CargoDrone, DroneSwarm, SecurityMech, SiegeTank, MobileOutpost
        };

        public static UnitType Get(UnitKind kind) => all[(int)kind];

        public static System.Collections.Generic.IReadOnlyList<UnitType> All => all;
    }
}
