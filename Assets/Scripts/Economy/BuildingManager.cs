using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace MarsGame
{
    /// <summary>Knows all buildings and deposits, checks building spots and creates construction sites.</summary>
    public sealed class BuildingManager : MonoBehaviour
    {
        // Demolition refunds half the cost
        const float DemolishRefund = 0.5f;
        const int DemolishCrew = 2;
        const float CrewSearch = 70f;

        const float MaxSlope = 1.5f;
        const float Gap = 1.9f;
        const float DepositGap = 5.6f;

        readonly List<ResourceNode> nodes = new List<ResourceNode>();
        MapData map;
        GameAssets assets;
        Effects effects;
        Colony colony;
        UnitManager units;

        public IReadOnlyList<ResourceNode> Nodes => nodes;

        /// <summary>Deposits keep their place in this list for the whole match; host and guest agree on it.</summary>
        public int IndexOf(ResourceNode node) => node != null ? nodes.IndexOf(node) : -1;

        public void Initialize(MapData mapData, GameAssets gameAssets, Effects sharedEffects, Colony owner, UnitManager unitManager)
        {
            map = mapData;
            assets = gameAssets;
            effects = sharedEffects;
            colony = owner;
            units = unitManager;
            AddOwner(owner);
            foreach (Deposit deposit in map.Deposits) AddNode(deposit);
        }

        readonly List<Colony> owners = new List<Colony>();

        /// <summary>Another faction whose buildings are managed here.</summary>
        public void AddOwner(Colony owner)
        {
            owners.Add(owner);
            owner.Demolished += Remove;
            owner.Destroyed += OnDestroyed;
        }

        /// <summary>Buildings of all factions.</summary>
        public IEnumerable<Building> All
        {
            get
            {
                foreach (Colony owner in owners)
                {
                    foreach (Building building in owner.Buildings) yield return building;
                }
            }
        }

        void AddNode(Deposit deposit)
        {
            var root = new GameObject(deposit.Kind.ToString());
            root.transform.SetParent(transform, false);
            root.transform.position = deposit.Position;
            var node = root.AddComponent<ResourceNode>();
            node.Initialize(deposit.Kind, deposit.Amount, SelectionRing.Create(root.transform, assets.SelectionMaterial, ResourceNode.Radius + 0.4f));
            root.AddComponent<DepositVisual>().Initialize(node, map, assets);
            nodes.Add(node);
        }

        // ---- Building spot ----

        /// <summary>Height the building stands on: the highest point under the footprint.</summary>
        public Vector3 Settle(BuildingType type, Vector3 position, float yaw, out float slope)
        {
            float low = float.MaxValue, high = float.MinValue;
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            for (int x = -2; x <= 2; x++)
            {
                for (int z = -2; z <= 2; z++)
                {
                    Vector3 point = position + rotation * new Vector3(x * type.Size.x * 0.25f, 0f, z * type.Size.y * 0.25f);
                    float height = map.HeightAt(point.x, point.z);
                    low = Mathf.Min(low, height);
                    high = Mathf.Max(high, height);
                }
            }
            slope = high - low;
            position.y = high - slope * 0.25f;
            return position;
        }

        /// <summary>Checks a building spot; if not, reason says what is in the way.</summary>
        public bool CanPlace(BuildingType type, Vector3 position, float yaw, out string reason, Colony owner = null)
        {
            owner ??= colony;
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 settled = Settle(type, position, yaw, out float slope);
            float reach = type.OuterRadius;
            reason = null;
            if (owner.WhyLocked(type) is string locked) reason = locked;
            else if (type.Deployed) reason = "Comes from a Mobile Outpost";
            else if (MapData.ClampToPlayArea(position, reach + 4f) != position) reason = "Outside the valley";
            else if (type.NeedsVent && !OnVent(settled)) reason = "Needs a steam vent";
            else if (type.NeedsDeposit && DepositNextTo(type, settled, rotation) == null) reason = "Place it right next to a deposit";
            else if (slope > MaxSlope) reason = "Ground too steep";
            else if (IsBlocked(type, settled, rotation, type.Kind == BuildingKind.Gate ? WallsUnderGate(settled, yaw, owner) : null)) reason = "Not enough space";
            else if (!HasPower(type, settled, rotation, owner, out bool planned))
            {
                reason = planned ? "The power line is not built yet. Finish the pylons first" : "Out of power range. Build a Power Pylon";
            }
            return reason == null;
        }

        public const float VentReach = 3f;
        public const float DrillReach = 9f;

        /// <summary>How far an Auto Drill reaches for the next deposit once its own one runs dry.</summary>
        public const float DrillRange = 20f;

        bool OnVent(Vector3 position) => map.Vents.Exists(vent => new Vector2(vent.x - position.x, vent.z - position.z).magnitude <= VentReach);

        /// <summary>The deposit an Auto Drill at this spot would mine, or null.</summary>
        public ResourceNode DepositNextTo(BuildingType type, Vector3 position, Quaternion rotation, float reach = DrillReach)
        {
            ResourceNode best = null;
            float nearest = reach;
            foreach (ResourceNode node in nodes)
            {
                if (node.Exhausted) continue;
                float distance = Building.EdgeDistance(type, position, rotation, node.Position);
                if (distance > nearest) continue;
                nearest = distance;
                best = node;
            }
            return best;
        }

        bool IsBlocked(BuildingType type, Vector3 position, Quaternion rotation, List<Building> replaced = null)
        {
            foreach (Building other in All)
            {
                if (replaced != null && replaced.Contains(other)) continue;
                if (Overlap(type, position, rotation, other)) return true;
                // The path in front of the Command Center airlock stays free
                if (other.Type.Kind == BuildingKind.CommandCenter
                    && Building.EdgeDistance(type, position, rotation, other.Position + other.transform.forward * 11f) < 3f) return true;
            }
            foreach (ResourceNode node in nodes)
            {
                if (!node.Exhausted && Building.EdgeDistance(type, position, rotation, node.Position) < DepositGap) return true;
            }
            foreach (Rock rock in map.Rocks)
            {
                // Stones are cleared away for a building; only boulders are in its way
                if (rock.Boulder && Building.EdgeDistance(type, position, rotation, rock.Position) < rock.Scale) return true;
            }
            return false;
        }

        /// <summary>Samples the edge of the new building, so a lane to walk through always remains.</summary>
        static bool Overlap(BuildingType type, Vector3 position, Quaternion rotation, Building other)
        {
            if (Vector3.Distance(position, other.Position) > type.OuterRadius + other.Type.OuterRadius + Gap) return false;
            // Wall pieces may come close to anything, just not into it
            bool tight = type.Segment || other.Type.Segment;
            float gap = tight ? 0.01f : Gap;
            float inset = tight ? 0.12f : 0f;
            for (int x = -3; x <= 3; x++)
            {
                for (int z = -3; z <= 3; z++)
                {
                    var local = new Vector3(x * (type.Size.x / 6f - inset / 3f), 0f, z * (type.Size.y / 6f - inset / 3f));
                    if (other.EdgeDistance(position + rotation * local) < gap) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// A building needs a finished pylon or generator in reach that is joined to a power source by finished pylons.
        /// Only a new pylon may hang on planned pylons, so a whole row can be laid out at once (user feedback 17.12.2026).
        /// </summary>
        bool HasPower(BuildingType type, Vector3 position, Quaternion rotation, Colony owner, out bool planned)
        {
            planned = false;
            if (type.Freestanding) return true;
            bool pylon = type.Kind == BuildingKind.PowerPylon;
            foreach (Building other in owner.Buildings)
            {
                if (!other.Alive || !other.Type.SpreadsPower) continue;
                bool inReach = Building.EdgeDistance(type, position, rotation, other.Position) <= other.Type.SupplyRadius
                    || (type.SpreadsPower && other.EdgeDistance(position) <= type.SupplyRadius);
                if (!inReach) continue;
                if (pylon && (!other.IsFinished || other.Type.Kind == BuildingKind.PowerPylon)) return true;
                if (other.IsFinished && Live(other.Net)) return true;
                planned = true;
            }
            return false;
        }

        /// <summary>A grid with something that makes or stores power, not a lone island of pylons.</summary>
        static bool Live(PowerNet net)
        {
            if (net == null) return false;
            foreach (Building member in net.Members) if (member.Type.Power > 0f || member.Type.Storage > 0f) return true;
            return false;
        }

        // ---- Raising ----

        /// <summary>Creates a construction site for payment. Null if space or resources are lacking.</summary>
        public Building Order(BuildingType type, Vector3 position, float yaw, Colony owner = null)
        {
            owner ??= colony;
            if (!CanPlace(type, position, yaw, out string reason, owner))
            {
                owner.Say(reason, AlertKind.Warning, null, 1f);
                return null;
            }
            List<Building> replaced = type.Kind == BuildingKind.Gate ? WallsUnderGate(position, yaw, owner) : null;
            if (!owner.TrySpend(type.Cost)) return null;
            // A gate set into a wall takes the place of the pieces under it; their iron comes back in full
            if (replaced != null) foreach (Building piece in replaced) Remove(piece, 1f);
            return Create(type, position, yaw, false, owner);
        }

        // ---- Walls and gates ----

        static float YawOf(Vector3 direction) => Mathf.Atan2(-direction.z, direction.x) * Mathf.Rad2Deg;

        static Vector3 Axis(Building piece) => piece.transform.right;

        static bool Aligned(float a, float b)
        {
            float difference = Mathf.Abs(Mathf.DeltaAngle(a, b));
            return difference < 4f || difference > 176f;
        }

        /// <summary>Own wall pieces whose middle lies inside a gate at this spot, running the same way.</summary>
        public List<Building> WallsUnderGate(Vector3 position, float yaw, Colony owner)
        {
            var pieces = new List<Building>();
            Quaternion inverse = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f));
            foreach (Building piece in owner.Buildings)
            {
                if (piece.Type.Kind != BuildingKind.Wall || !piece.Alive || !Aligned(piece.transform.eulerAngles.y, yaw)) continue;
                Vector3 local = inverse * (piece.Position - position);
                if (Mathf.Abs(local.x) < BuildingType.Gate.Size.x * 0.5f - 0.2f && Mathf.Abs(local.z) < 0.4f) pieces.Add(piece);
            }
            return pieces;
        }

        Building NearestSegment(Vector3 point, Colony owner, float reach, bool wallsOnly)
        {
            Building best = null;
            float bestDistance = reach;
            foreach (Building piece in owner.Buildings)
            {
                if (!piece.Alive || !piece.Type.Segment || (wallsOnly && piece.Type.Kind != BuildingKind.Wall)) continue;
                float distance = piece.EdgeDistance(point);
                if (distance < bestDistance)
                {
                    best = piece;
                    bestDistance = distance;
                }
            }
            return best;
        }

        bool AlignedWallAt(Vector3 spot, float yaw, Colony owner)
        {
            foreach (Building piece in owner.Buildings)
            {
                if (piece.Alive && piece.Type.Segment && Aligned(piece.transform.eulerAngles.y, yaw)
                    && new Vector2(piece.Position.x - spot.x, piece.Position.z - spot.z).magnitude < 0.6f) return true;
            }
            return false;
        }

        /// <summary>
        /// Suggests how a new wall joins the nearest existing piece: past one of its ends the line carries on
        /// that way, beside it a new line starts at the nearer end at a right angle towards the cursor.
        /// </summary>
        public bool WallSnap(Vector3 point, Colony owner, out Vector3 start, out Vector3 direction)
        {
            start = point;
            direction = Vector3.right;
            Building piece = NearestSegment(point, owner, 3.5f, false);
            if (piece == null) return false;
            Vector3 axis = Axis(piece), normal = piece.transform.forward;
            Vector3 offset = point - piece.Position;
            float along = Vector3.Dot(offset, axis), across = Vector3.Dot(offset, normal);
            float half = piece.Type.Size.x * 0.5f, length = BuildingType.Wall.Size.x, thickness = BuildingType.Wall.Size.y;
            float end = along >= 0f ? 1f : -1f;
            Vector3 onward = axis * end;
            Vector3 next = piece.Position + onward * (half + length * 0.5f);
            if (Mathf.Abs(along) >= half && !AlignedWallAt(next, piece.transform.eulerAngles.y, owner))
            {
                start = next;
                direction = onward;
                return true;
            }
            float side = across >= 0f ? 1f : -1f;
            direction = normal * side;
            start = piece.Position + onward * (half - thickness * 0.5f) + direction * (piece.Type.Size.y * 0.5f + length * 0.5f);
            return true;
        }

        /// <summary>Puts a gate exactly over two neighbouring pieces of an existing wall, the ones nearest the cursor.</summary>
        public bool GateSnap(Vector3 point, Colony owner, out Vector3 spot, out float yaw)
        {
            spot = point;
            yaw = 0f;
            Building piece = NearestSegment(point, owner, 2.5f, true);
            if (piece == null) return false;
            Vector3 axis = Axis(piece);
            float pieceYaw = piece.transform.eulerAngles.y;
            float first = Vector3.Dot(point - piece.Position, axis) >= 0f ? 1f : -1f;
            foreach (float side in new[] { first, -first })
            {
                Vector3 neighbour = piece.Position + axis * side * BuildingType.Wall.Size.x;
                if (!AlignedWallAt(neighbour, pieceYaw, owner)) continue;
                spot = piece.Position + axis * side * BuildingType.Wall.Size.x * 0.5f;
                yaw = pieceYaw;
                return true;
            }
            return false;
        }

        /// <summary>On the guest the local colony becomes the default owner.</summary>
        public void SetLocal(Colony local) => colony = local;

        public Building Create(BuildingType type, Vector3 position, float yaw, bool finished, Colony owner = null)
        {
            owner ??= colony;
            var root = new GameObject(type.Name);
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(Settle(type, position, yaw, out _), Quaternion.Euler(0f, yaw, 0f));
            var building = root.AddComponent<Building>();
            building.NetId = NetIds.Register(building);
            building.Initialize(type, owner, SelectionRing.Create(root.transform, assets.SelectionMaterial, type.OuterRadius + 0.5f), finished);
            AddObstacles(root, type);
            Scenery.ClearStones(map, rock => Building.EdgeDistance(type, root.transform.position, root.transform.rotation, rock.Position) < 0.6f);

            var model = new GameObject("Model");
            model.transform.SetParent(root.transform, false);
            AddView(model, type.Kind).Initialize(building, assets, effects, units);
            building.Attach(model);

            owner.Register(building);
            MakeRoom(building);
            switch (type.Kind)
            {
                case BuildingKind.AutoDrill:
                    root.AddComponent<AutoDrillWork>().Initialize(building, this);
                    break;
                case BuildingKind.SupplyPad:
                    root.AddComponent<SupplyPadTrade>().Initialize(building);
                    break;
                case BuildingKind.Minefield:
                    root.AddComponent<MinefieldTrap>().Initialize(building, units);
                    break;
            }
            return building;
        }

        // ---- Mobile Outpost ----

        /// <summary>Reason why the Mobile Outpost cannot unfold where it stands, or null.</summary>
        public string WhyNotDeploy(Unit outpost)
        {
            BuildingType type = BuildingType.ForwardBase;
            Vector3 position = outpost.Position;
            float yaw = outpost.transform.eulerAngles.y;
            Vector3 settled = Settle(type, position, yaw, out float slope);
            if (MapData.ClampToPlayArea(position, type.OuterRadius + 4f) != position) return "Outside the valley";
            if (slope > MaxSlope) return "Ground too steep";
            if (IsBlocked(type, settled, Quaternion.Euler(0f, yaw, 0f))) return "Not enough space here";
            return null;
        }

        /// <summary>The Mobile Outpost becomes a Forward Base that unfolds in a few seconds.</summary>
        public Building Deploy(Unit outpost)
        {
            if (WhyNotDeploy(outpost) is string reason)
            {
                outpost.Owner.Say(reason, AlertKind.Warning, outpost.Position, 1f);
                return null;
            }
            float share = outpost.Health / (float)outpost.MaxHealth;
            Building building = Create(BuildingType.ForwardBase, outpost.Position, outpost.transform.eulerAngles.y, false, outpost.Owner);
            building.SetHealthShare(share);
            units.Retire(outpost);
            return building;
        }

        /// <summary>The Forward Base folds up again and drives on as a Mobile Outpost.</summary>
        public Unit PackUp(Building forwardBase)
        {
            if (!forwardBase.IsFinished) return null;
            float share = forwardBase.Health / forwardBase.MaxHealth;
            Unit outpost = units.Spawn(UnitKind.MobileOutpost, forwardBase.Position, forwardBase.transform.eulerAngles.y, forwardBase.Colony);
            outpost.Hit(outpost.MaxHealth * (1f - share), null, outpost.Position);
            forwardBase.Colony.Unregister(forwardBase);
            Destroy(forwardBase.gameObject);
            return outpost;
        }

        static void AddObstacles(GameObject root, BuildingType type)
        {
            // Mines lie flat in the sand: units walk over them, which is the point
            if (type.Kind == BuildingKind.Minefield) return;
            if (type.Kind == BuildingKind.CommandCenter)
            {
                AddObstacle(root, NavMeshObstacleShape.Capsule, Vector3.zero, new Vector3(13.6f, 8f, 13.6f));
                AddObstacle(root, NavMeshObstacleShape.Box, new Vector3(0f, 0f, 8.1f), new Vector3(2.6f, 8f, 1.9f));
                return;
            }
            if (type.Kind == BuildingKind.Wall)
            {
                AddObstacle(root, NavMeshObstacleShape.Box, Vector3.zero, new Vector3(type.Size.x + 0.05f, 8f, type.Size.y - 0.2f));
                return;
            }
            if (type.Kind == BuildingKind.Gate)
            {
                // Posts always block; the gate leaf only while shut, and without cutting the path
                foreach (float side in new[] { -1f, 1f }) AddObstacle(root, NavMeshObstacleShape.Box, new Vector3(side * 2.95f, 0f, 0f), new Vector3(1.3f, 8f, 1.5f));
                AddObstacle(root, NavMeshObstacleShape.Box, Vector3.zero, new Vector3(4.6f, 8f, 0.6f)).carving = false;
                return;
            }
            AddObstacle(root, NavMeshObstacleShape.Box, Vector3.zero, new Vector3(type.Size.x - 0.4f, 8f, type.Size.y - 0.4f));
        }

        static NavMeshObstacle AddObstacle(GameObject root, NavMeshObstacleShape shape, Vector3 center, Vector3 size)
        {
            // Only one obstacle is allowed per object
            var child = new GameObject("Obstacle");
            child.transform.SetParent(root.transform, false);
            child.transform.localPosition = center;
            var obstacle = child.AddComponent<NavMeshObstacle>();
            obstacle.shape = shape;
            if (shape == NavMeshObstacleShape.Box) obstacle.size = size;
            else
            {
                obstacle.radius = size.x * 0.5f;
                obstacle.height = size.y;
            }
            obstacle.carving = true;
            return obstacle;
        }

        static BuildingView AddView(GameObject model, BuildingKind kind) => kind switch
        {
            BuildingKind.CommandCenter => model.AddComponent<CommandCenterVisual>(),
            BuildingKind.PowerPylon => model.AddComponent<PylonVisual>(),
            BuildingKind.SolarArray => model.AddComponent<SolarVisual>(),
            BuildingKind.BatteryBank => model.AddComponent<BatteryVisual>(),
            BuildingKind.Depot => model.AddComponent<DepotVisual>(),
            BuildingKind.Habitat => model.AddComponent<HabitatVisual>(),
            BuildingKind.Barracks => model.AddComponent<BarracksVisual>(),
            BuildingKind.VehicleFactory => model.AddComponent<FactoryVisual>(),
            BuildingKind.Wall => model.AddComponent<WallVisual>(),
            BuildingKind.Gate => model.AddComponent<GateVisual>(),
            BuildingKind.GunTurret => model.AddComponent<TurretVisual>(),
            BuildingKind.TerraformingTower => model.AddComponent<TowerVisual>(),
            BuildingKind.Electrolyzer => model.AddComponent<ElectrolyzerVisual>(),
            BuildingKind.Reactor => model.AddComponent<ReactorVisual>(),
            BuildingKind.GeothermalPlant => model.AddComponent<GeothermalVisual>(),
            BuildingKind.SupplyPad => model.AddComponent<SupplyPadVisual>(),
            BuildingKind.DroneHangar => model.AddComponent<HangarVisual>(),
            BuildingKind.RepairBay => model.AddComponent<RepairBayVisual>(),
            BuildingKind.MedBay => model.AddComponent<MedBayVisual>(),
            BuildingKind.MissileTurret => model.AddComponent<MissileTurretVisual>(),
            BuildingKind.SensorMast => model.AddComponent<SensorVisual>(),
            BuildingKind.Shelter => model.AddComponent<ShelterVisual>(),
            BuildingKind.ForwardBase => model.AddComponent<ForwardBaseVisual>(),
            _ => model.AddComponent<StaticVisual>()
        };

        /// <summary>Whoever stands on the building spot steps aside.</summary>
        void MakeRoom(Building building)
        {
            foreach (Unit unit in units.Units)
            {
                if (unit.IsMoving || building.EdgeDistance(unit.Position) > unit.Type.Radius + 0.4f) continue;
                unit.GoTo(building.OutsidePoint(unit.Position, unit.Type.Radius + 1.4f));
            }
        }

        /// <summary>Construction sites refund everything, finished buildings half.</summary>
        /// <summary>Releases a building for demolition and sends the nearest Colonists, idle ones first.</summary>
        public void Demolish(Building building)
        {
            building.StartDemolition();
            if (!building.Demolishing || building.BuilderCount > 0) return;
            var crew = new List<Unit>();
            foreach (Unit unit in units.Units)
            {
                Worker worker = unit.Worker;
                if (worker == null || !worker.CanBuild || worker.IsBuilding || unit.Owner != building.Colony) continue;
                if (Vector3.Distance(unit.Position, building.Position) < CrewSearch) crew.Add(unit);
            }
            crew.Sort((a, b) => CrewRank(a, building).CompareTo(CrewRank(b, building)));
            for (int i = 0; i < Mathf.Min(DemolishCrew, crew.Count); i++) crew[i].Worker.Help(building);
        }

        static float CrewRank(Unit unit, Building building) => Vector3.Distance(unit.Position, building.Position) + (unit.Worker.IsIdle ? 0f : 1000f);

        public void Remove(Building building) => Remove(building, building.WasFinished ? DemolishRefund : 1f);

        public void Remove(Building building, float refund)
        {
            building.Colony.Refund(building.Type.Cost, refund);
            while (building.Queue.Count > 0) building.CancelTraining(0);
            building.Colony.Unregister(building);
            effects.Dust(building.Position, building.Type.OuterRadius * 0.8f, 24, building.Type.OuterRadius * 1.4f);
            Destroy(building.gameObject);
        }

        /// <summary>Destroyed in combat: no refund, the building collapses and disappears.</summary>
        void OnDestroyed(Building building)
        {
            building.Colony.Unregister(building);
            foreach (Unit rider in new List<Unit>(units.Units))
            {
                if (rider.Inside == (ITarget)building) rider.Leave(building.OutsidePoint(rider.Position, 1.5f));
            }
            bool safe = building.Type.Kind == BuildingKind.Reactor && building.Colony.Research.ReactorSafe;
            if (building.Type.Blast > 0f && building.IsFinished && !safe)
            {
                units.Battle.Blast(building.Position, BuildingType.BlastRadius, building.Type.Blast, building.LastAttacker, building);
            }
            float size = building.Type.OuterRadius;
            effects.Explosion(building.Center, Mathf.Clamp(size * 0.3f, 1f, 3f));
            effects.Dust(building.Position, size * 0.9f, 30, size * 1.5f, 0.45f);
            bool collapses = building.GetComponentInChildren<GrowingView>() != null;
            Destroy(building.gameObject, collapses ? GrowingView.CollapseSeconds : 0.05f);
        }

        // ---- Search ----

        public Building NearestSite(Vector3 position, float radius, Worker worker)
        {
            Building best = null;
            foreach (Building building in worker.Colony.Buildings)
            {
                if (building.IsFinished || !worker.CanBuild) continue;
                float distance = building.EdgeDistance(position);
                if (distance >= radius) continue;
                best = building;
                radius = distance;
            }
            return best;
        }

        public ResourceNode NearestNode(Vector3 position, float radius)
        {
            ResourceNode best = null;
            foreach (ResourceNode node in nodes)
            {
                float distance = Vector3.Distance(node.Position, position);
                if (node.Exhausted || distance >= radius) continue;
                best = node;
                radius = distance;
            }
            return best;
        }

        /// <summary>Building or deposit under the mouse cursor, the front one wins.</summary>
        public void Pick(Ray ray, out Building building, out ResourceNode node)
        {
            building = null;
            node = null;
            float nearest = float.MaxValue;
            foreach (Building candidate in All)
            {
                if (!candidate.Shown || !candidate.Alive) continue;
                float side = candidate.Type.Round ? 0.86f : 1f;
                var size = new Vector3(candidate.Type.Size.x * side, candidate.Type.Height, candidate.Type.Size.y * side);
                if (!Hits(ray, candidate.Position, candidate.transform.rotation, size, out float distance) || distance >= nearest) continue;
                nearest = distance;
                building = candidate;
            }
            foreach (ResourceNode candidate in nodes)
            {
                if (candidate.Exhausted || !Hits(ray, candidate.Position, Quaternion.identity, new Vector3(6.2f, 2.2f, 6.2f), out float distance) || distance >= nearest) continue;
                nearest = distance;
                node = candidate;
                building = null;
            }
        }

        static bool Hits(Ray ray, Vector3 position, Quaternion rotation, Vector3 size, out float distance)
        {
            Quaternion inverse = Quaternion.Inverse(rotation);
            var local = new Ray(inverse * (ray.origin - position), inverse * ray.direction);
            return new Bounds(Vector3.up * size.y * 0.5f, size).IntersectRay(local, out distance);
        }
    }
}
