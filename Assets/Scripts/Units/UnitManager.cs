using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace MarsGame
{
    /// <summary>Creates units and keeps the list of all living units on the map.</summary>
    public sealed class UnitManager : MonoBehaviour
    {
        public static readonly Color PlayerColor = new Color(0.1f, 0.36f, 0.85f);
        public static readonly Color EnemyColor = new Color(0.78f, 0.13f, 0.08f);

        readonly List<Unit> units = new List<Unit>();
        MapData map;
        GameAssets assets;
        Effects effects;
        Colony colony;
        BuildingManager buildings;
        Battle battle;

        public Battle Battle => battle;

        public IReadOnlyList<Unit> Units => units;

        static UnitManager current;

        /// <summary>Every unit of the running match, for units that ask others to make way.</summary>
        public static IReadOnlyList<Unit> Everyone => current != null ? current.units : null;

        /// <summary>A unit has fallen; it is then already out of the list.</summary>
        public event Action<Unit> Died;

        public MapData Map => map;

        public void Initialize(MapData mapData, GameAssets gameAssets, Effects sharedEffects, Colony owner, BuildingManager buildingManager, Battle referee)
        {
            current = this;
            map = mapData;
            assets = gameAssets;
            effects = sharedEffects;
            colony = owner;
            buildings = buildingManager;
            battle = referee;
        }

        /// <summary>New unit; without an owner it belongs to the player.</summary>
        /// <summary>On the guest the local colony becomes the default owner.</summary>
        public void SetLocal(Colony local) => colony = local;

        public Unit Spawn(UnitKind kind, Vector3 position, float yaw, Colony owner = null)
        {
            owner ??= colony;
            UnitType type = UnitType.Get(kind);
            NavigationMap.TryFindGround(map.OnGround(position), 8f, out Vector3 ground);

            var root = new GameObject(type.Name);
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(ground, Quaternion.Euler(0f, yaw, 0f));
            root.AddComponent<NavMeshAgent>();

            GameObject ring = SelectionRing.Create(root.transform, assets.SelectionMaterial, type.Radius * 1.35f + 0.25f);
            var unit = root.AddComponent<Unit>();
            unit.NetId = NetIds.Register(unit);
            unit.Initialize(type, map, ring, owner);
            if (type.IsWorker) unit.Employ(owner, buildings);
            if (type.Weapon != null) unit.Arm(battle);

            var model = new GameObject("Model");
            model.transform.SetParent(root.transform, false);
            switch (kind)
            {
                case UnitKind.Colonist:
                    model.AddComponent<ColonistVisual>().Initialize(unit, map, assets, effects, ring.transform);
                    break;
                case UnitKind.Rifleman:
                case UnitKind.RocketTrooper:
                case UnitKind.Sniper:
                    model.AddComponent<SoldierVisual>().Initialize(unit, map, assets, effects, ring.transform);
                    break;
                case UnitKind.CombatRover:
                    model.AddComponent<CombatRoverVisual>().Initialize(unit, map, assets, effects, ring.transform);
                    break;
                case UnitKind.Rover:
                    model.AddComponent<RoverVisual>().Initialize(unit, map, assets, effects, ring.transform);
                    break;
                case UnitKind.ArtilleryRover:
                case UnitKind.TransportRover:
                case UnitKind.SiegeTank:
                case UnitKind.MobileOutpost:
                    model.AddComponent<WheeledVisual>().Initialize(unit, map, assets, effects, ring.transform);
                    break;
                case UnitKind.SecurityMech:
                    model.AddComponent<MechVisual>().Initialize(unit, map, assets, effects, ring.transform);
                    break;
                case UnitKind.ReconDrone:
                case UnitKind.StrikeDrone:
                case UnitKind.CargoDrone:
                case UnitKind.DroneSwarm:
                    model.AddComponent<DroneVisual>().Initialize(unit, map, assets, effects, ring.transform);
                    break;
                default:
                    model.AddComponent<UnitVisual>().Initialize(unit, map, ModelLibrary.Unit(kind, owner.Color), assets.ModelMaterial, ring.transform);
                    break;
            }
            unit.Attach(model);
            unit.Died += OnDied;
            units.Add(unit);
            listVersion++;
            return unit;
        }

        // ---- Spatial grid (stage 10) ----

        /// <summary>Side of a grid cell in metres; sight and weapon ranges span a few cells.</summary>
        const float GridCell = 16f;

        /// <summary>Largest unit radius plus a little room for units that moved since the grid was built this frame.</summary>
        public const float UnitReach = 4f;

        List<Unit>[] grid;
        int gridSide, gridFrame = -1, gridVersion = -1, listVersion;

        /// <summary>The farthest any unit sees right now, for searches from the target's side.</summary>
        public float LargestSight { get; private set; }

        /// <summary>
        /// The units near a point: everyone in the grid cells the circle touches, so a few more than within the
        /// radius; the caller checks the exact distance. With eight armies on the map, sight and target searches
        /// look at their neighbourhood instead of every unit (stage 10).
        /// </summary>
        public void Near(Vector3 center, float radius, List<Unit> result)
        {
            BuildGrid();
            result.Clear();
            int x0 = Coord(center.x - radius), x1 = Coord(center.x + radius);
            int z0 = Coord(center.z - radius), z1 = Coord(center.z + radius);
            for (int z = z0; z <= z1; z++)
            {
                for (int x = x0; x <= x1; x++) result.AddRange(grid[z * gridSide + x]);
            }
        }

        /// <summary>Sorts the units into cells once a frame, and again when units came or went.</summary>
        void BuildGrid()
        {
            if (gridFrame == Time.frameCount && gridVersion == listVersion) return;
            gridFrame = Time.frameCount;
            gridVersion = listVersion;
            int side = Mathf.CeilToInt(MapData.Cells / GridCell) + 1;
            if (grid == null || gridSide != side)
            {
                gridSide = side;
                grid = new List<Unit>[side * side];
                for (int i = 0; i < grid.Length; i++) grid[i] = new List<Unit>();
            }
            else
            {
                foreach (List<Unit> cell in grid) cell.Clear();
            }
            float sight = 0f;
            foreach (Unit unit in units)
            {
                Vector3 position = unit.transform.position;
                grid[Coord(position.z) * gridSide + Coord(position.x)].Add(unit);
                sight = Mathf.Max(sight, unit.Sight);
            }
            LargestSight = sight;
        }

        int Coord(float value) => Mathf.Clamp((int)((value + MapData.HalfCells) / GridCell), 0, gridSide - 1);

        void OnDied(Unit unit)
        {
            units.Remove(unit);
            listVersion++;
            // Riders of a wrecked Transport Rover scramble out hurt
            if (unit.Type.Seats > 0) Riding.Unload(this, unit, 0.5f);
            Died?.Invoke(unit);
        }

        /// <summary>Takes a unit off the map without a death, for example when a Mobile Outpost unfolds.</summary>
        /// <summary>LAN guest: a unit the host's state no longer holds, already gone, leaves the list.</summary>
        public void Forget(Unit unit)
        {
            if (units.Remove(unit)) listVersion++;
        }

        public void Retire(Unit unit)
        {
            units.Remove(unit);
            listVersion++;
            unit.Selected = false;
            Destroy(unit.gameObject);
        }

        void Update()
        {
            // People that reached their Transport Rover or Shelter get in, as long as there are seats
            foreach (Unit unit in units)
            {
                ITarget carrier = unit.Boarding;
                if (carrier == null || unit.Inside != null) continue;
                if (Targets.Gone(carrier) || !Riding.CanCarry(carrier, unit))
                {
                    unit.Boarding = null;
                    continue;
                }
                if (carrier.EdgeDistance(unit.Position) > 3.2f)
                {
                    // Stuck short of the carrier: try another side, then give up
                    if (unit.IsMoving || Time.time - unit.BoardingSince < 1.5f) continue;
                    if (++unit.BoardingTries < 4) unit.Board(carrier);
                    else
                    {
                        unit.Boarding = null;
                        unit.BoardingTries = 0;
                        unit.Owner.Say("Cannot reach the way in", AlertKind.Info, carrier.Position, 2f);
                    }
                    continue;
                }
                unit.Boarding = null;
                unit.BoardingTries = 0;
                if (Riding.Riders(this, carrier) < Riding.Seats(carrier)) unit.Enter(carrier);
                else unit.Owner.Say("No more seats", AlertKind.Info, carrier.Position, 2f);
            }
        }

        public int CountOwnedBy(Colony owner)
        {
            int count = 0;
            foreach (Unit unit in units) count += unit.Owner == owner ? 1 : 0;
            return count;
        }

        /// <summary>Units that take a slot: everyone but the machines.</summary>
        /// <summary>Drones and mechs of a colony, which have their own limit.</summary>
        public int CountMachinesOf(Colony owner)
        {
            int count = 0;
            foreach (Unit unit in units) count += unit.Owner == owner && unit.Alive && unit.Type.IsMachine ? 1 : 0;
            return count;
        }

        public int CountCrewedBy(Colony owner)
        {
            int count = 0;
            foreach (Unit unit in units) count += unit.Owner == owner && !unit.Type.IsMachine ? 1 : 0;
            return count;
        }
    }
}
