using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    public enum AlertKind { Info, Warning }

    /// <summary>A faction: stock, buildings, power grid and breathing air. The AI gets the same.</summary>
    public sealed class Colony : MonoBehaviour
    {
        public const int MaxUnits = 120;

        /// <summary>Drones and mechs need no Habitat room, but there are only so many of them (balance test 18.12.2026).</summary>
        public const int MaxMachines = 30;

        readonly List<Unit> breathing = new List<Unit>();
        const float GridInterval = 0.2f;
        // Ice that each additionally supplied person uses per second
        const float IcePerPerson = 0.02f;
        const float OxygenReserveSeconds = 45f;
        const float SuffocationDamage = 0.4f;

        readonly int[] stock = new int[Cost.Kinds];
        readonly int[] gathered = new int[Cost.Kinds];
        readonly List<Building> buildings = new List<Building>();
        readonly Dictionary<string, float> lastAlerts = new Dictionary<string, float>();
        UnitManager units;
        float gridTimer;
        float iceDebt;

        public PowerGrid Grid { get; } = new PowerGrid();
        public ResearchBook Research { get; private set; }
        public Faction Faction { get; set; }

        /// <summary>Solar Union buildings and walls are sturdier.</summary>
        public float BuildingToughness => Faction == Faction.SolarUnion ? 1.15f : 1f;
        /// <summary>Place in the match: index of the start position, the records and the sight bits (0 to 3).</summary>
        public int Team { get; private set; }

        /// <summary>The seat at the table, which gives colour and name (stage 9).</summary>
        public int Seat { get; private set; }
        /// <summary>"Anna (Red)" for a LAN player, "AI Red" for an AI, else the colour.</summary>
        public string Name => MatchSettings.DisplayName(Seat);

        /// <summary>Lost its Command Center while other players fight on: out of the match (stage 9).</summary>
        public bool Defeated { get; set; }
        public Color Color { get; private set; } = UnitManager.PlayerColor;
        /// <summary>The colony played on this computer: team 0 offline and on the host, team 1 on the LAN guest.</summary>
        public bool IsPlayer => Team == NetSession.LocalTeam;

        /// <summary>The dormant outpost from stage 3 supplies itself and needs no breathing air.</summary>
        public bool SelfSufficient { get; set; }
        public IReadOnlyList<Building> Buildings => buildings;
        public int Persons { get; private set; }
        /// <summary>Units that take a slot; machines (drones, Security Mech) do not.</summary>
        public int UnitCount => units.CountCrewedBy(this);
        public int UnitLimit { get; private set; }
        public float OxygenSupply { get; private set; }
        public float PowerSupply { get; private set; }

        /// <summary>Power of all connected generators in full sun, and what is left of it at night.</summary>
        public float PowerRated { get; private set; }
        public float PowerAtNight { get; private set; }

        /// <summary>Ice the electrolyzers burn per minute right now.</summary>
        public float IcePerMinute { get; private set; }
        public float PowerDemand { get; private set; }
        public float StoredPower { get; private set; }
        public float StorageCapacity { get; private set; }
        public bool PowerShort { get; private set; }

        /// <summary>Reserve in the tanks, 1 full to 0 empty.</summary>
        public float OxygenReserve { get; private set; } = 1f;
        public bool Suffocating => OxygenReserve <= 0f;

        public event Action<string, AlertKind, Vector3?> Alert;

        /// <summary>A unit of this faction left a training building.</summary>
        public event Action<Unit> Trained;

        public void Initialize(UnitManager unitManager, Cost start, int team = 0, Color? color = null, int seat = -1)
        {
            units = unitManager;
            Research = new ResearchBook(this);
            Team = team;
            Seat = seat >= 0 ? seat : team;
            Color = color ?? UnitManager.PlayerColor;
            for (int i = 0; i < Cost.Kinds; i++) stock[i] = start[(ResourceKind)i];
        }

        // ---- Stock ----

        public int Stock(ResourceKind kind) => stock[(int)kind];

        public void Add(ResourceKind kind, int amount)
        {
            // On the LAN guest the stock comes from the host
            if (NetSession.Shadow) return;
            stock[(int)kind] += amount;
        }

        /// <summary>Resources brought in by workers since the start, for the statistics.</summary>
        public int Gathered(ResourceKind kind) => gathered[(int)kind];

        public int GatheredTotal => gathered[0] + gathered[1] + gathered[2];

        public void Gather(ResourceKind kind, int amount)
        {
            Add(kind, amount);
            gathered[(int)kind] += amount;
        }

        public bool CanAfford(Cost cost) => Missing(cost) == null;

        ResourceKind? Missing(Cost cost)
        {
            for (int i = 0; i < Cost.Kinds; i++)
            {
                if (stock[i] < cost[(ResourceKind)i]) return (ResourceKind)i;
            }
            return null;
        }

        public bool TrySpend(Cost cost)
        {
            if (Missing(cost) is ResourceKind missing)
            {
                Say($"Not enough {missing}", AlertKind.Warning, null, 1f);
                return false;
            }
            for (int i = 0; i < Cost.Kinds; i++) stock[i] -= cost[(ResourceKind)i];
            return true;
        }

        public void Refund(Cost cost, float share)
        {
            for (int i = 0; i < Cost.Kinds; i++) stock[i] += Mathf.RoundToInt(cost[(ResourceKind)i] * share);
        }

        /// <summary>Message to the player; the same one again only after a pause.</summary>
        /// <summary>LAN guest: the stock as the host has it.</summary>
        public void NetStock(int ice, int iron, int silicon)
        {
            stock[0] = ice;
            stock[1] = iron;
            stock[2] = silicon;
        }

        /// <summary>A note shown to this player whatever the network: answers to their own clicks, and the host's notes on the guest.</summary>
        public void Notify(string text, AlertKind kind, Vector3? where, float pause = 20f)
        {
            if (lastAlerts.TryGetValue(text, out float last) && Time.time - last < pause) return;
            lastAlerts[text] = Time.time;
            Alert?.Invoke(text, kind, where);
            if (IsPlayer) Sound.Signal(text, kind);
        }

        public void Say(string text, AlertKind kind, Vector3? where, float pause = 20f)
        {
            // The guest's own world only shadows the host's; its notes come from the host
            if (NetSession.Shadow) return;
            if (lastAlerts.TryGetValue(text, out float last) && Time.time - last < pause) return;
            lastAlerts[text] = Time.time;
            Alert?.Invoke(text, kind, where);
            if (IsPlayer) Sound.Signal(text, kind);
        }

        // ---- Buildings ----

        public void Register(Building building)
        {
            buildings.Add(building);
            RefreshGrid();
        }

        public void Unregister(Building building)
        {
            buildings.Remove(building);
            RefreshGrid();
        }

        /// <summary>A building goes out of service for demolition.</summary>
        public void OnShutDown(Building building) => RefreshGrid();

        public event Action<Building> Demolished;
        public event Action<Building> Destroyed;
        public event Action<Building> Finished;

        public void OnDestroyed(Building building)
        {
            Say($"{building.Type.Name} destroyed", AlertKind.Warning, building.Position, 2f);
            Destroyed?.Invoke(building);
        }

        public void OnDemolished(Building building)
        {
            Say($"{building.Type.Name} dismantled", AlertKind.Info, building.Position, 0.5f);
            Demolished?.Invoke(building);
        }

        public void OnFinished(Building building)
        {
            RefreshGrid();
            Finished?.Invoke(building);
            Say($"{building.Type.Name} complete", AlertKind.Info, building.Position, 0.5f);
            if (building.Net == null && building.Type.PowerUse > 0f)
            {
                Say($"{building.Type.Name} has no power connection", AlertKind.Warning, building.Position, 0.5f);
            }
        }

        void RefreshGrid()
        {
            Grid.Rebuild(buildings);
            gridTimer = 0f;
        }

        public Building NearestDropOff(Vector3 position)
        {
            Building best = null;
            float bestDistance = float.MaxValue;
            foreach (Building building in buildings)
            {
                if (!building.IsFinished || !building.Type.DropOff) continue;
                float distance = building.EdgeDistance(position);
                if (distance >= bestDistance) continue;
                best = building;
                bestDistance = distance;
            }
            return best;
        }

        // ---- Tick ----

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            gridTimer -= dt;
            if (gridTimer <= 0f)
            {
                gridTimer = GridInterval;
                Grid.Tick(GridInterval);
                CountPower();
                CountPeople();
                Care.Tick(this, units, GridInterval);
            }
            if (!NetSession.IsGuest) Research.Tick(dt);
            Breathe(dt);
        }

        void CountPower()
        {
            PowerSupply = PowerDemand = StoredPower = StorageCapacity = 0f;
            PowerShort = false;
            foreach (PowerNet net in Grid.Nets)
            {
                PowerSupply += net.Supply;
                PowerDemand += net.Demand;
                StorageCapacity += net.Capacity;
                PowerShort |= net.Satisfaction < 0.999f;
            }
            PowerRated = PowerAtNight = 0f;
            foreach (Building building in buildings)
            {
                if (!building.IsFinished) continue;
                StoredPower += building.Charge;
                if (building.Net == null) continue;
                PowerRated += building.Type.Power;
                if (!building.Type.Solar) PowerAtNight += building.Type.Power;
            }
            if (PowerShort) Say("Power shortage. Buildings are slowing down", AlertKind.Warning, null);
        }

        void CountPeople()
        {
            Persons = 0;
            foreach (Unit unit in units.Units) Persons += unit.Type.IsPerson && unit.Owner == this ? 1 : 0;

            int slots = 0;
            float basic = 0f, made = 0f;
            foreach (Building building in buildings)
            {
                if (!building.IsFinished) continue;
                slots += building.Type.UnitSlots;
                float factor = building.Type.Kind == BuildingKind.Electrolyzer ? Research.OxygenFactor : 1f;
                if (building.Type.PowerUse > 0f) made += building.Type.Oxygen * building.Efficiency * factor;
                else basic += building.Type.Oxygen;
            }
            UnitLimit = Mathf.Min(MaxUnits, slots);

            // Electrolyzers only run as far as people breathe, and only with ice
            float burning = Mathf.Clamp(Persons - basic, 0f, made) * IcePerPerson;
            // What the electrolyzers need, also while the stock is empty, so the bar always shows it
            IcePerMinute = burning * 60f;
            iceDebt += burning * GridInterval;
            int ice = Mathf.Min(Mathf.FloorToInt(iceDebt), Stock(ResourceKind.Ice));
            stock[(int)ResourceKind.Ice] -= ice;
            iceDebt = Mathf.Min(iceDebt - ice, 1f);
            if (made > 0f && Stock(ResourceKind.Ice) == 0)
            {
                made = 0f;
                if (Persons > basic) Say("Out of ice. Oxygen production stopped", AlertKind.Warning, null);
            }
            OxygenSupply = basic + made;
        }

        void Breathe(float dt)
        {
            if (SelfSufficient) return;
            bool enough = Persons <= OxygenSupply + 0.01f;
            float rate = enough ? 2f : -2f * (Persons - OxygenSupply) / Persons;
            OxygenReserve = Mathf.Clamp01(OxygenReserve + rate * dt / OxygenReserveSeconds);
            if (!enough && OxygenReserve < 0.5f)
            {
                Say(Suffocating ? "Oxygen depleted. Crews are weakening" : "Oxygen is running low", AlertKind.Warning, null);
            }
            // A copy: suffocation can kill, and the dead leave the list
            breathing.Clear();
            foreach (Unit unit in units.Units) if (unit.Type.IsPerson && unit.Owner == this) breathing.Add(unit);
            foreach (Unit unit in breathing) unit.Breathe(Suffocating, SuffocationDamage * dt);
        }

        // ---- Training ----

        /// <summary>Reason why nobody can join right now, or null.</summary>
        public string WhyNotTrain(UnitType type)
        {
            string locked = WhyLocked(type);
            if (locked != null) return locked;
            if (!type.IsMachine && UnitCount >= UnitLimit) return UnitLimit >= MaxUnits ? "Unit limit reached" : "Build a Habitat for more room";
            if (type.IsMachine && units.CountMachinesOf(this) >= MaxMachines) return $"Drone and mech limit reached ({MaxMachines})";
            if (type.IsPerson && Persons + 1 > OxygenSupply) return "Not enough oxygen, build an Electrolyzer";
            return null;
        }

        /// <summary>Reason why this unit type is not available to this faction yet, or null.</summary>
        public string WhyLocked(UnitType type)
        {
            if (type.Faction.HasValue && type.Faction.Value != Faction) return $"Only the {MatchSettings.Describe(type.Faction.Value)} builds this";
            if (ResearchBook.RequiredFor(type.Kind) is ResearchKind need && !Research.Has(need))
            {
                return $"Needs research: {ResearchType.Get(need).NameFor(Faction)}";
            }
            return null;
        }

        /// <summary>
        /// Where a new unit leaves the building: by the door if that is free and leads into the open land, otherwise
        /// by the first free side that does. So walls, other buildings or a cliff edge in front never trap it.
        /// </summary>
        Vector3 ExitOf(Building from, UnitType type, out float yaw)
        {
            float exit = from.Type.OuterRadius + 2.6f + type.Radius;
            float doorYaw = from.transform.eulerAngles.y;
            float height = from.Position.y;
            MapData map = units.Map;
            for (int step = 0; step < 8; step++)
            {
                // Door first, then alternating left and right around the building
                float turn = (step + 1) / 2 * 45f * (step % 2 == 1 ? 1f : -1f);
                yaw = doorYaw + turn;
                Vector3 spot = from.Position + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * exit;
                if (!NavigationMap.TryFindGround(spot, 1.5f, out Vector3 ground)) continue;
                if (Mathf.Abs(ground.y - height) > 2.5f) continue;
                if (map != null && !map.Starts.Exists(start => NavigationMap.AreConnected(ground, start))) continue;
                return ground;
            }
            yaw = doorYaw;
            return from.Position + from.transform.forward * exit;
        }

        public string WhyLocked(BuildingType type) => Research.Unlocked(type.Kind) ? null : "Needs research: Atmosphere Processing";

        public void Deliver(Building from, UnitType type)
        {
            Vector3 door = ExitOf(from, type, out float yaw);
            Unit unit = units.Spawn(type.Kind, door, yaw, this);
            Say($"{type.Name} ready", AlertKind.Info, unit.Position, 0.5f);
            Trained?.Invoke(unit);
            if (type.Kind == UnitKind.Colonist && from.RallyNode != null && !from.RallyNode.Exhausted)
            {
                unit.Worker.Gather(from.RallyNode);
                return;
            }
            Vector3 outward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 aside = outward * 4f + Vector3.Cross(Vector3.up, outward) * UnityEngine.Random.Range(-4f, 4f);
            // At the deposit vehicles would only be in the Colonists' way
            bool useRally = from.Rally.HasValue && from.RallyNode == null;
            unit.MoveTo(useRally ? from.Rally.Value : door + aside, float.MaxValue, false);
        }
    }
}
