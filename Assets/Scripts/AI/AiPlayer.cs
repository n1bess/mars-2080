using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// The AI opponent. It plays the enemy colony by the same rules as the player: it only spends what its
    /// workers gather, builds where the player could build and only knows what its own units and buildings see.
    /// This part runs the economy and the base; AiPlayer.Army.cs commands the troops.
    /// </summary>
    public sealed partial class AiPlayer : MonoBehaviour
    {
        const float RemoteMining = 30f;
        const float BaseRadius = 46f;

        GameBootstrap game;
        Match match;
        Colony me, rival;
        AiProfile profile;

        public Personality Personality => profile.Personality;
        Vector3 home, toward;
        float baseYaw;
        float thinkTimer, buildPause;
        bool wallsDone;
        readonly List<Unit> colonists = new List<Unit>();
        readonly List<Building> sites = new List<Building>();

        public AiProfile Profile => profile;
        public Colony Colony => me;

        /// <summary>The colony the AI fights first: the nearest one still hostile (stage 9).</summary>
        public Colony Rival => rival;
        public string Plan { get; private set; } = "Starting";

        public void Initialize(GameBootstrap bootstrap, Match referee, Colony colony, AiProfile aiProfile)
        {
            game = bootstrap;
            match = referee;
            me = colony;
            profile = aiProfile;
            home = game.Map.Starts[colony.Team];
            // The nearest hostile colony is the first target
            rival = ChooseRival() ?? match.Opponent(colony);
            // The base opens towards the middle of the map, where the opponents come from
            toward = -home;
            toward.y = 0f;
            toward.Normalize();
            baseYaw = Quaternion.LookRotation(toward).eulerAngles.y;
            nextAttack = profile.FirstAttack;
            waveSize = profile.WaveSize;
            Debug.Log($"[Mars] AI opponent: {profile}");
        }

        void Update()
        {
            if (match.State != MatchState.Running || Time.deltaTime <= 0f) return;
            thinkTimer -= Time.deltaTime;
            buildPause -= Time.deltaTime;
            if (thinkTimer > 0f) return;
            thinkTimer = profile.Think;
            AnswerOffers();
            rival = ChooseRival();
            Survey();
            Economy();
            Army();
        }

        Building CommandCenter => Find(BuildingKind.CommandCenter, true);

        bool Hostile(Colony colony) => colony != null && !colony.Defeated && Diplomacy.Hostile(colony, me);

        /// <summary>Keeps the current rival while it stays hostile; else the nearest hostile colony.</summary>
        Colony ChooseRival()
        {
            if (Hostile(rival)) return rival;
            Colony best = rival;
            float nearest = float.MaxValue;
            foreach (Colony other in game.Colonies)
            {
                if (!Hostile(other)) continue;
                float distance = Flat(game.Map.Starts[other.Team], home);
                if (distance >= nearest) continue;
                nearest = distance;
                best = other;
            }
            if (best != rival) known.Clear();
            return best;
        }

        /// <summary>
        /// Accepts an alliance when another opponent is still in the game and the one offering is not its
        /// current target; answers after a short moment. It never ends an alliance by itself.
        /// </summary>
        void AnswerOffers()
        {
            foreach (Colony other in game.Colonies)
            {
                if (other == me || !Diplomacy.Offered(other, me)) continue;
                if (Diplomacy.OfferLeft(other, me) > Diplomacy.OfferSeconds - 3f) continue;
                bool anotherOpponent = false;
                foreach (Colony third in game.Colonies)
                {
                    if (third != other && Hostile(third)) anotherOpponent = true;
                }
                if (anotherOpponent && other != rival) Diplomacy.Accept(me, other);
                else Diplomacy.Decline(me, other);
            }
        }

        void Survey()
        {
            colonists.Clear();
            soldiers.Clear();
            foreach (Unit unit in game.Units.Units)
            {
                if (unit.Owner != me || !unit.Alive) continue;
                // Colonists waiting out a solar storm are left alone until it is over
                if (unit.Type.IsWorker) { if (unit.Inside == null && !unit.TakingCover) colonists.Add(unit); }
                else if (unit.Fighter != null) soldiers.Add(unit);
            }
            sites.RemoveAll(site => site == null || !site.Alive || site.IsFinished);
            Building center = CommandCenter;
            if (center != null) home = center.Position;
            Watch();
        }

        // ---- Economy ----

        void Economy()
        {
            Building next = sites.Count < profile.ParallelSites && buildPause <= 0f ? PlanBuilding() : null;
            if (next != null)
            {
                sites.Add(next);
                buildPause = profile.Hesitation * Random.Range(0.5f, 1.5f);
            }
            StaffSites();
            Study();
            TrainColonists();
            AssignWorkers();
        }

        /// <summary>How long the batteries must carry the colony: the dark part of the night plus half the twilight.</summary>
        const float NightSeconds = DayCycle.CycleSeconds - DayCycle.SunsetAt;

        /// <summary>The most urgent building the colony can afford now, ordered at a fitting place; null if none.</summary>
        Building PlanBuilding()
        {
            bool threatened = threat != null;
            int persons = me.Persons;
            if (!threatened && persons + 2 > me.OxygenSupply && !Planned(BuildingKind.Electrolyzer)) return Order(BuildingType.Electrolyzer, home, -toward, 12f, 34f);
            if (me.UnitCount + 3 >= me.UnitLimit && me.UnitLimit < Colony.MaxUnits && !Planned(BuildingKind.Habitat)) return Order(BuildingType.Habitat, home, -toward, 12f, 38f);
            float clock = match.Clock;
            // Plans by the full-sun output, so it does not panic at night; the surplus by day must also refill the batteries.
            // Until the first attack only half the night is covered: a slower night costs less than a late army.
            float cover = clock < profile.FirstAttack * 1.2f ? 0.5f : 1f;
            float nightGap = Mathf.Max(0f, me.PowerDemand + PlannedPowerUse() - me.PowerAtNight) * cover;
            if (me.PowerRated - me.PowerDemand < PlannedPowerUse() + 3f + nightGap * 0.6f && !Planned(BuildingKind.SolarArray)) return Order(BuildingType.SolarArray, home, -toward, 14f, 40f);
            bool batteryWanted = me.StorageCapacity < nightGap * NightSeconds && Count(BuildingKind.SolarArray) >= 2 && !Planned(BuildingKind.BatteryBank);
            bool nightSoon = DayCycle.IsNight || DayCycle.UntilChange < 100f;
            if (batteryWanted && nightSoon) return Order(BuildingType.BatteryBank, home, -toward, 10f, 30f);

            if (Count(BuildingKind.Barracks) == 0 && (colonists.Count >= 8 || clock > profile.FirstAttack * 0.3f || threatened))
                return Order(BuildingType.Barracks, home, toward, 14f, 32f);
            if (Count(BuildingKind.VehicleFactory) == 0 && Find(BuildingKind.Barracks, true) != null && clock > profile.FirstAttack * 0.45f)
                return Order(BuildingType.VehicleFactory, home, toward, 16f, 36f);
            if (batteryWanted) return Order(BuildingType.BatteryBank, home, -toward, 10f, 30f);

            float turretTime = profile.Walls ? profile.FirstAttack * 0.3f : profile.FirstAttack * 0.55f;
            if ((clock > turretTime || threatened) && Count(BuildingKind.GunTurret) < profile.Turrets)
                return Order(BuildingType.GunTurret, home + toward * 20f, Turn(toward, Random.Range(-60f, 60f)), 0f, 14f);
            if (threatened) return null;

            Building depot = RemoteDepot();
            if (depot != null) return depot;
            if (profile.Walls && !wallsDone && Count(BuildingKind.GunTurret) >= 2) return BuildWall();

            if (WantsHangar()) return Order(BuildingType.DroneHangar, home, Turn(toward, Random.Range(-60f, 60f)), 14f, 36f);
            if (MatchSettings.IsOn(VictoryPath.Terraforming) && clock > profile.TowerAt && Count(BuildingKind.TerraformingTower) == 0 && Find(BuildingKind.VehicleFactory, true) != null
                && me.Research.Unlocked(BuildingKind.TerraformingTower))
            {
                return Order(BuildingType.TerraformingTower, home - toward * 8f, -toward, 10f, 34f);
            }
            int military = Count(BuildingKind.Barracks) + Count(BuildingKind.VehicleFactory);
            if (military < profile.MilitaryBuildings && me.Stock(ResourceKind.Iron) > 380)
            {
                bool factory = Count(BuildingKind.VehicleFactory) < Count(BuildingKind.Barracks);
                return Order(factory ? BuildingType.VehicleFactory : BuildingType.Barracks, home, Turn(toward, Random.Range(-70f, 70f)), 16f, 40f);
            }
            if (Count(BuildingKind.SolarArray) >= 3 && Count(BuildingKind.BatteryBank) == 0) return Order(BuildingType.BatteryBank, home, -toward, 10f, 30f);
            return null;
        }

        /// <summary>A depot beside a deposit that its workers have to carry from too far, with pylons leading there first.</summary>
        Building RemoteDepot()
        {
            if (Planned(BuildingKind.Depot)) return null;
            foreach (Unit colonist in colonists)
            {
                ResourceNode node = colonist.Worker.Node;
                if (node == null || node.Exhausted) continue;
                Building drop = me.NearestDropOff(node.Position);
                if (drop != null && drop.EdgeDistance(node.Position) < RemoteMining) continue;
                Vector3 away = node.Position - home;
                away.y = 0f;
                return Order(BuildingType.Depot, node.Position, -away.normalized, 9f, 17f);
            }
            return null;
        }

        /// <summary>A gate on the way to the enemy with wall pieces to both sides.</summary>
        Building BuildWall()
        {
            wallsDone = true;
            Vector3 middle = home + toward * 34f;
            Vector3 side = Vector3.Cross(Vector3.up, toward);
            float yaw = baseYaw;
            Building gate = null;
            for (int shift = 0; shift < 6 && gate == null; shift++)
            {
                Vector3 spot = game.Map.OnGround(middle + toward * (shift * 3f));
                if (game.Buildings.CanPlace(BuildingType.Gate, spot, yaw, out _, me)) gate = game.Buildings.Order(BuildingType.Gate, spot, yaw, me);
            }
            if (gate == null) return null;
            Vector3 from = gate.Position;
            float reach = (BuildingType.Gate.Size.x + BuildingType.Wall.Size.x) * 0.5f;
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 6; i++)
                {
                    Vector3 piece = game.Map.OnGround(from + side * s * (reach + i * BuildingType.Wall.Size.x));
                    if (!me.CanAfford(BuildingType.Wall.Cost) || !game.Buildings.CanPlace(BuildingType.Wall, piece, yaw, out _, me)) break;
                    Building wall = game.Buildings.Order(BuildingType.Wall, piece, yaw, me);
                    if (wall != null) sites.Add(wall);
                }
            }
            Plan = "Walling the approach";
            return gate;
        }

        float PlannedPowerUse()
        {
            float use = 0f;
            foreach (Building site in sites) use += site.Type.PowerUse;
            return use;
        }

        /// <summary>Orders a building near anchor, preferring the given direction; builds a pylon first if power is missing.</summary>
        Building Order(BuildingType type, Vector3 anchor, Vector3 direction, float near, float far)
        {
            if (!me.CanAfford(type.Cost))
            {
                savingFor = type;
                return null;
            }
            if (FindSpot(type, anchor, direction, near, far, out Vector3 spot, out float yaw))
            {
                savingFor = null;
                if (!Defending) Plan = $"Building {type.Name}";
                return game.Buildings.Order(type, spot, yaw, me);
            }
            return ExtendPower(anchor + direction * ((near + far) * 0.5f));
        }

        /// <summary>One pylon from the nearest powered point towards a place that lies out of range.</summary>
        Building ExtendPower(Vector3 goal)
        {
            BuildingType pylon = BuildingType.PowerPylon;
            if (!me.CanAfford(pylon.Cost)) return null;
            // Buildings only go up on a finished line: wait for the pylon under construction instead of planning more
            foreach (Building building in me.Buildings)
            {
                if (building.Alive && !building.IsFinished && building.Type.Kind == BuildingKind.PowerPylon) return null;
            }
            Building source = null;
            float best = float.MaxValue;
            foreach (Building building in me.Buildings)
            {
                if (!building.Alive || !building.Type.SpreadsPower) continue;
                float distance = Flat(building.Position, goal);
                if (distance < best)
                {
                    best = distance;
                    source = building;
                }
            }
            if (source == null) return null;
            Vector3 way = goal - source.Position;
            way.y = 0f;
            float step = Mathf.Min(way.magnitude, pylon.SupplyRadius * 0.85f);
            if (FindSpot(pylon, source.Position + way.normalized * step, way.normalized, 0f, 6f, out Vector3 spot, out float yaw))
            {
                Plan = "Extending the power grid";
                return game.Buildings.Order(pylon, spot, yaw, me);
            }
            return null;
        }

        bool FindSpot(BuildingType type, Vector3 anchor, Vector3 direction, float near, float far, out Vector3 spot, out float yaw)
        {
            yaw = baseYaw + (direction.sqrMagnitude > 0.01f && Vector3.Dot(direction, toward) < -0.3f ? 180f : 0f);
            float bearing = Mathf.Atan2(direction.z, direction.x);
            for (float radius = near; radius <= far; radius += 2.5f)
            {
                int samples = Mathf.Max(6, Mathf.RoundToInt(radius * 0.9f));
                for (int i = 0; i < samples; i++)
                {
                    // Alternate to both sides of the preferred direction, widening the fan step by step
                    int k = (i + 1) / 2 * (i % 2 == 0 ? 1 : -1);
                    float angle = bearing + k * Mathf.PI * 2f / samples;
                    Vector3 candidate = anchor + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    if (Flat(candidate, home) > BaseRadius + 30f) continue;
                    candidate = game.Map.OnGround(candidate);
                    if (!game.Buildings.CanPlace(type, candidate, yaw, out _, me)) continue;
                    spot = candidate;
                    return true;
                }
            }
            spot = anchor;
            return false;
        }

        void StaffSites()
        {
            foreach (Building site in sites)
            {
                if (site.BuilderCount >= profile.Builders) continue;
                Unit worker = Nearest(site.Position, colonist => !colonist.Worker.IsBuilding && !colonist.Worker.Carrying);
                worker ??= Nearest(site.Position, colonist => !colonist.Worker.IsBuilding);
                worker?.Worker.Build(site, false);
            }
        }

        void TrainColonists()
        {
            Building center = CommandCenter;
            if (center == null || colonists.Count + center.Queue.Count >= profile.Colonists || center.Queue.Count > 0) return;
            if (Saving && colonists.Count >= 6) return;
            if (me.WhyNotTrain(UnitType.Get(UnitKind.Colonist)) != null) return;
            center.Enqueue(UnitKind.Colonist);
        }

        /// <summary>Idle colonists go where the colony is shortest of a resource.</summary>
        void AssignWorkers()
        {
            int[] working = new int[Cost.Kinds];
            foreach (Unit colonist in colonists)
            {
                if (colonist.Worker.Node != null) working[(int)colonist.Worker.MiningKind]++;
            }
            foreach (Unit colonist in colonists)
            {
                Worker worker = colonist.Worker;
                if (!worker.IsIdle || worker.IsBuilding) continue;
                ResourceKind kind = MostNeeded(working);
                ResourceNode node = NodeFor(kind, colonist.Position) ?? NodeFor(ResourceKind.Iron, colonist.Position) ?? NodeFor(ResourceKind.Ice, colonist.Position);
                if (node == null) continue;
                worker.Gather(node);
                working[(int)node.Kind]++;
            }
            Shift(working);
        }

        float nextShift;

        /// <summary>Now and then one worker moves from a resource the colony has plenty of to the one it needs most.</summary>
        void Shift(int[] working)
        {
            if (match.Clock < nextShift) return;
            nextShift = match.Clock + 15f;
            ResourceKind needed = MostNeeded(working);
            for (int k = 0; k < Cost.Kinds; k++)
            {
                var plenty = (ResourceKind)k;
                if (plenty == needed || working[k] <= 2 || me.Stock(plenty) < (plenty == ResourceKind.Ice ? 600 : 500)) continue;
                foreach (Unit colonist in colonists)
                {
                    Worker worker = colonist.Worker;
                    if (worker.Node == null || worker.MiningKind != plenty || worker.IsBuilding) continue;
                    ResourceNode node = NodeFor(needed, colonist.Position);
                    if (node == null) return;
                    worker.Gather(node);
                    return;
                }
            }
        }

        ResourceKind MostNeeded(int[] working)
        {
            bool tower = MatchSettings.IsOn(VictoryPath.Terraforming) && match.Clock > profile.TowerAt - 240f;
            float silicon = tower ? 0.3f : match.Clock > profile.FirstAttack * 0.4f ? 0.14f : 0.06f;
            // Ice only as far as the colony breathes it: a full store sends the workers to iron
            float ice = me.Persons + 4 > me.OxygenSupply || me.Stock(ResourceKind.Ice) < 120 ? 0.42f
                : me.Stock(ResourceKind.Ice) > 800 ? 0.08f : me.Stock(ResourceKind.Ice) > 400 ? 0.18f : 0.3f;
            // Research needs silicon; a full store needs none
            if (researchReserve is Cost research && me.Stock(ResourceKind.Silicon) < research.Silicon) silicon = Mathf.Max(silicon, 0.22f);
            else if (me.Stock(ResourceKind.Silicon) > 600 && !tower) silicon = 0.03f;
            float[] wanted = { ice, 1f - ice - silicon, silicon };
            int total = 1;
            foreach (int count in working) total += count;
            ResourceKind best = ResourceKind.Iron;
            float gap = float.MinValue;
            for (int k = 0; k < Cost.Kinds; k++)
            {
                float missing = wanted[k] * total - working[k];
                if (missing <= gap) continue;
                gap = missing;
                best = (ResourceKind)k;
            }
            return best;
        }

        /// <summary>Nearest deposit of that kind close to a drop-off, or any reachable one when nothing better is left.</summary>
        ResourceNode NodeFor(ResourceKind kind, Vector3 from)
        {
            // Close to home first; once the home deposits are gone, farther ones rather than idle workers
            return NodeFor(kind, from, 120f * MapData.Scale) ?? NodeFor(kind, from, float.MaxValue);
        }

        ResourceNode NodeFor(ResourceKind kind, Vector3 from, float reach)
        {
            ResourceNode best = null;
            float bestScore = float.MaxValue;
            foreach (ResourceNode node in game.Buildings.Nodes)
            {
                if (node.Kind != kind || node.Exhausted) continue;
                Building drop = me.NearestDropOff(node.Position);
                float carry = drop != null ? drop.EdgeDistance(node.Position) : 200f;
                if (Flat(node.Position, home) > reach || EnemyNear(node.Position, 26f)) continue;
                float score = carry * 2f + Flat(node.Position, from) * 0.3f;
                if (score >= bestScore) continue;
                bestScore = score;
                best = node;
            }
            return best;
        }

        /// <summary>A building is wanted but not affordable yet: hold back on units.</summary>
        bool Saving => savingFor != null && !me.CanAfford(savingFor.Cost)
            && (savingFor != BuildingType.TerraformingTower || profile.Personality == Personality.Economic);

        BuildingType savingFor;

        // ---- Helpers ----

        bool Planned(BuildingKind kind) => sites.Exists(site => site.Type.Kind == kind);

        int Count(BuildingKind kind)
        {
            int count = 0;
            foreach (Building building in me.Buildings) count += building.Alive && building.Type.Kind == kind ? 1 : 0;
            return count;
        }

        Building Find(BuildingKind kind, bool finished)
        {
            foreach (Building building in me.Buildings)
            {
                if (building.Alive && building.Type.Kind == kind && (!finished || building.IsFinished)) return building;
            }
            return null;
        }

        Unit Nearest(Vector3 point, System.Predicate<Unit> fits)
        {
            Unit best = null;
            float distance = float.MaxValue;
            foreach (Unit colonist in colonists)
            {
                if (!fits(colonist)) continue;
                float d = Flat(colonist.Position, point);
                if (d >= distance) continue;
                distance = d;
                best = colonist;
            }
            return best;
        }

        static Vector3 Turn(Vector3 direction, float degrees) => Quaternion.Euler(0f, degrees, 0f) * direction;

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }
}
