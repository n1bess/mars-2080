using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace MarsGame
{
    /// <summary>A unit: owner, orders, movement, health and selection state.</summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class Unit : MonoBehaviour, ITarget
    {
        struct MoveOrder
        {
            public Vector3 Target;
            public float Speed;
        }

        const float GiveUpAfterSeconds = 0.9f;
        const float MakeWayAfterSeconds = 1.5f;
        const float RepathAfterSeconds = 4f;
        const float GiveUpAfterStuckSeconds = 12f;
        const float BreathlessVigor = 0.65f;
        // This long a fallen unit stays on the ground, unless the view clears it earlier
        const float CorpseSeconds = 45f;

        readonly Queue<MoveOrder> orders = new Queue<MoveOrder>();
        NavMeshAgent agent;
        MapData map;
        GameObject selectionRing;
        GameObject view;
        float blockedTime;
        float nextMakeWay;
        bool repathed;
        float closest;
        bool selected;
        bool shown = true;
        float orderedSpeed;
        float loadPace = 1f;
        float vigor = 1f;
        float stormPace = 1f;
        float health;
        float choked;

        public UnitType Type { get; private set; }
        public Colony Owner { get; private set; }

        /// <summary>Only Colonists work, otherwise null.</summary>
        public Worker Worker { get; private set; }

        /// <summary>Only armed units fight, otherwise null.</summary>
        public Fighter Fighter { get; private set; }

        /// <summary>The shape this unit takes in a group (command panel).</summary>
        public FormationShape Shape = FormationShape.Block;

        /// <summary>The same number on host and guest (NetIds).</summary>
        public int NetId { get; set; } = -1;

        public int Health => Mathf.Max(0, Mathf.CeilToInt(health));
        public bool Alive { get; private set; } = true;
        public bool IsMoving { get; private set; }

        /// <summary>On the way on an explicit player order; then there is no fighting.</summary>
        public bool Commanded { get; private set; }
        public int QueuedOrders => orders.Count;
        public int SeenBy { get; set; }
        public float LastHit { get; private set; } = -100f;
        public ArmorKind Armor => Type.Armor;
        public int MaxHealth => Type.MaxHealth;

        /// <summary>Transport Rover or Shelter this person sits in, or null.</summary>
        public ITarget Inside { get; private set; }

        /// <summary>Drones hover at this height above the ground.</summary>
        public const float FlightHeight = 7f;

        /// <summary>Position on the visible terrain.</summary>
        public Vector3 Position => map.OnGround(transform.position);

        public Vector3 Center => Position + Vector3.up * (Type.Flies ? Altitude : Type.Height * 0.5f);

        /// <summary>Drones: current height above the ground; they come down when they are grounded.</summary>
        public float Altitude { get; private set; } = FlightHeight;

        /// <summary>Drones in a solar storm or thick dust land and wait; StormEffects sets it.</summary>
        public bool Grounded { get; set; }

        /// <summary>Share of the sight left in a sandstorm; StormEffects keeps it current.</summary>
        public float SightFactor { get; set; } = 1f;

        public float Sight => Type.Sight * SightFactor;

        /// <summary>Share of the speed left in a sandstorm.</summary>
        public float StormPace
        {
            set => SetPace(ref stormPace, value);
        }

        /// <summary>Set by StormEffects for colonists it sent to wait out a solar storm, so it can send them back to work.</summary>
        public bool TakingCover { get; set; }

        /// <summary>Transport Rover or Shelter this person is walking to, to get in.</summary>
        public ITarget Boarding { get; set; }

        /// <summary>How often this person tried another side of the carrier to get in.</summary>
        public int BoardingTries { get; set; }

        /// <summary>When the walk to the current way in began; a retry waits until the path had time to start.</summary>
        public float BoardingSince { get; private set; }

        public Vector3 Velocity => !Alive ? Vector3.zero : Type.Flies ? flyVelocity : agent.velocity;

        Vector3 flyTarget, flyVelocity;

        public event Action<Unit> Died;

        /// <summary>Share of the speed with a load in the hands.</summary>
        public float LoadPace
        {
            set => SetPace(ref loadPace, value);
        }

        /// <summary>Vigour: below 1 while breathing air is missing. Slows down movement and work.</summary>
        public float Vigor => vigor;

        public bool Selected
        {
            get => selected;
            set
            {
                selected = value;
                selectionRing.SetActive(value && shown);
            }
        }

        public void Initialize(UnitType type, MapData mapData, GameObject ring, Colony owner)
        {
            Type = type;
            Owner = owner;
            health = type.MaxHealth;
            map = mapData;
            selectionRing = ring;
            ring.SetActive(false);

            agent = GetComponent<NavMeshAgent>();
            agent.speed = orderedSpeed = type.Speed;
            agent.acceleration = type.Acceleration;
            agent.angularSpeed = type.TurnSpeed;
            agent.radius = type.Radius;
            agent.height = type.Height;
            agent.stoppingDistance = 0.15f;
            agent.autoRepath = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.GoodQualityObstacleAvoidance;
            // Vehicles have right of way, foot troops step aside
            agent.avoidancePriority = type.IsVehicle ? 35 : 50;
            // Drones ignore the walkable mesh and fly straight
            if (type.Flies) agent.enabled = false;
        }

        public void Employ(Colony colony, BuildingManager buildings)
        {
            Worker = gameObject.AddComponent<Worker>();
            Worker.Initialize(this, colony, buildings);
        }

        public void Arm(Battle battle)
        {
            Fighter = gameObject.AddComponent<Fighter>();
            Fighter.Initialize(this, battle);
        }

        /// <summary>The visible model, which disappears in the fog.</summary>
        public void Attach(GameObject model) => view = model;

        public void Show(bool visible)
        {
            if (shown == visible || view == null) return;
            shown = visible;
            view.SetActive(visible);
            selectionRing.SetActive(visible && selected);
        }

        public bool Shown => shown;

        /// <summary>State for test reports.</summary>
        public string Diagnose() =>
            $"moving {IsMoving}, commanded {Commanded}, to {Vector3.Distance(agent.destination, transform.position):0.0} m, velocity {agent.velocity.magnitude:0.0}, " +
            $"target {Fighter?.Target}, hp {Health}";

        // ---- Movement ----

        /// <summary>Player order, ends any running work and any fight.</summary>
        public void MoveTo(Vector3 target, float groupSpeed, bool append)
        {
            if (!Alive) return;
            var order = new MoveOrder { Target = target, Speed = Mathf.Min(groupSpeed, Type.Speed) };
            Commanded = true;
            Boarding = null;
            Fighter?.Release();
            if (append && IsMoving && (Worker == null || Worker.Action == WorkerAction.None))
            {
                orders.Enqueue(order);
                return;
            }
            if (Worker != null) Worker.Abandon();
            orders.Clear();
            Begin(order);
        }

        /// <summary>Path the unit picks itself as part of its work or in combat.</summary>
        public void GoTo(Vector3 target)
        {
            if (!Alive) return;
            orders.Clear();
            Commanded = false;
            Begin(new MoveOrder { Target = target, Speed = Type.Speed });
        }

        public void Stop()
        {
            Boarding = null;
            if (Worker != null) Worker.Abandon();
            Fighter?.Release();
            orders.Clear();
            Commanded = false;
            Halt();
        }

        void Begin(MoveOrder order)
        {
            orderedSpeed = order.Speed;
            ApplySpeed();
            if (Type.Flies)
            {
                flyTarget = MapData.ClampToPlayArea(order.Target, 2f);
                IsMoving = true;
                return;
            }
            IsMoving = agent.SetDestination(order.Target);
            blockedTime = 0f;
            repathed = false;
            closest = float.MaxValue;
        }

        /// <summary>
        /// Stuck on the way: own units that stand idle in front step aside. The paths ignore other units, so a
        /// colonist pushed for a minute against a rover parked at the end of a lane (play test 18.12.2026).
        /// </summary>
        void MakeWay()
        {
            IReadOnlyList<Unit> everyone = UnitManager.Everyone;
            if (everyone == null || NetSession.Shadow) return;
            Vector3 ahead = agent.steeringTarget - transform.position;
            ahead.y = 0f;
            if (ahead.sqrMagnitude < 0.01f) ahead = new Vector3(transform.forward.x, 0f, transform.forward.z);
            ahead.Normalize();
            foreach (Unit other in everyone)
            {
                if (other == this || other.Owner != Owner || !other.Alive || other.IsMoving || other.Inside != null || other.Type.Flies) continue;
                if (other.Worker != null && !other.Worker.IsIdle) continue;
                if (other.Fighter != null && (other.Fighter.Engaged || other.Fighter.Stance == Stance.HoldPosition)) continue;
                Vector3 to = other.Position - transform.position;
                to.y = 0f;
                float along = Vector3.Dot(to, ahead);
                if (along < 0f || along > 3f + Type.Radius + other.Type.Radius) continue;
                Vector3 across = to - ahead * along;
                if (across.magnitude > Type.Radius + other.Type.Radius + 0.8f) continue;
                // Away from the path, to the side it already stands on; otherwise on along the way
                Vector3 side = Vector3.Cross(Vector3.up, ahead);
                if (Vector3.Dot(across, side) < 0f) side = -side;
                float step = Type.Radius + other.Type.Radius + 2f;
                foreach (Vector3 place in new[] { other.Position + side * step, other.Position - side * step, other.Position + ahead * (step + 3f) })
                {
                    if (!NavigationMap.TryFindGround(place, 1.5f, out Vector3 ground)) continue;
                    other.GoTo(ground);
                    break;
                }
            }
        }

        public void Halt()
        {
            flyVelocity = Vector3.zero;
            if (agent.enabled && agent.isOnNavMesh) agent.ResetPath();
            IsMoving = false;
            blockedTime = 0f;
        }

        /// <summary>Turns on the spot towards the target, for example to shoot.</summary>
        public void Face(Vector3 point, float dt)
        {
            Vector3 direction = point - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), Type.TurnSpeed * 0.6f * dt);
        }

        void SetPace(ref float pace, float value)
        {
            if (pace == value) return;
            pace = value;
            ApplySpeed();
        }

        void ApplySpeed() => agent.speed = orderedSpeed * loadPace * vigor * stormPace;

        float CurrentSpeed => orderedSpeed * loadPace * vigor * stormPace;

        /// <summary>Drones: straight flight with gentle acceleration, braking before the goal.</summary>
        void Fly(float dt)
        {
            Vector3 offset = flyTarget - transform.position;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance < 0.4f)
            {
                if (orders.Count > 0) Begin(orders.Dequeue());
                else
                {
                    Halt();
                    Commanded = false;
                }
                return;
            }
            float wanted = Mathf.Min(CurrentSpeed, Mathf.Sqrt(2f * Type.Acceleration * distance));
            flyVelocity = Vector3.MoveTowards(flyVelocity, offset / distance * wanted, Type.Acceleration * dt);
            Vector3 next = transform.position + flyVelocity * dt;
            next.y = map.HeightAt(next.x, next.z);
            transform.position = next;
            if (flyVelocity.sqrMagnitude > 0.5f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flyVelocity), Type.TurnSpeed * dt);
            }
        }

        void Update()
        {
            if (Inside != null)
            {
                FollowCarrier();
                return;
            }
            if (Type.Flies && Alive)
            {
                // Landing takes a few seconds, taking off again as well
                Altitude = Mathf.MoveTowards(Altitude, Grounded ? 0f : FlightHeight, (Grounded ? 2.5f : 3.5f) * Time.deltaTime);
                if (Grounded) flyVelocity = Vector3.MoveTowards(flyVelocity, Vector3.zero, Type.Acceleration * Time.deltaTime);
            }
            if (!Alive || !IsMoving) return;
            if (Type.Flies)
            {
                // A landed drone keeps its order and flies on once the sky clears
                if (!Grounded && Altitude > FlightHeight * 0.6f) Fly(Time.deltaTime);
                return;
            }

            // Measured horizontally: on a slope the target often lies a little above or below the navigation mesh.
            // There the agent sometimes keeps recalculating the path; then only the distance counts.
            Vector3 offset = agent.destination - transform.position;
            float flat = new Vector2(offset.x, offset.z).magnitude;
            bool pending = agent.pathPending;
            float remaining = pending ? flat : Mathf.Min(agent.remainingDistance, flat + Mathf.Abs(offset.y));
            bool arrived = (!pending && remaining <= agent.stoppingDistance + 0.1f) || flat <= agent.stoppingDistance + 0.1f;

            // Whoever is near the goal and no longer gets noticeably closer (crowd, rocks, circling) is content
            if (remaining < closest - 0.25f)
            {
                closest = remaining;
                blockedTime = 0f;
            }
            else blockedTime += Time.deltaTime;
            bool crowded = blockedTime > GiveUpAfterSeconds && remaining < Type.Radius * 6f;
            if (!arrived && !crowded && blockedTime > MakeWayAfterSeconds && Time.time >= nextMakeWay)
            {
                nextMakeWay = Time.time + 1f;
                MakeWay();
            }

            // Far from the goal and no nearer for long: a fresh path first, then it gives up, so that its work can try
            // another way and an idle worker gets reported instead of walking on the spot for ever
            if (!arrived && !crowded && !repathed && blockedTime > RepathAfterSeconds)
            {
                repathed = true;
                agent.SetDestination(agent.destination);
            }
            bool stuck = blockedTime > GiveUpAfterStuckSeconds;

            if (!arrived && !crowded && !stuck) return;
            if (orders.Count > 0) Begin(orders.Dequeue());
            else
            {
                Halt();
                Commanded = false;
            }
        }

        // ---- Health ----

        public float EdgeDistance(Vector3 point)
        {
            Vector3 position = transform.position;
            return Mathf.Max(0f, new Vector2(point.x - position.x, point.z - position.z).magnitude - Type.Radius);
        }

        /// <summary>Faction that last hit this unit; credited when it falls.</summary>
        public Colony LastAttacker { get; private set; }

        public void Hit(float damage, Colony from, Vector3 source)
        {
            if (!Alive || damage <= 0f) return;
            // On the LAN guest only the host decides about damage; the flash still shows
            if (NetSession.Shadow)
            {
                LastHit = Time.time;
                return;
            }
            if (from != null && from != Owner) LastAttacker = from;
            health -= damage;
            LastHit = Time.time;
            if (health <= 0f) Die();
        }

        void Die()
        {
            Alive = false;
            Selected = false;
            if (Worker != null)
            {
                Worker.Abandon();
                Worker.enabled = false;
            }
            if (Fighter != null) Fighter.enabled = false;
            Halt();
            agent.enabled = false;
            orders.Clear();
            Died?.Invoke(this);
            Destroy(gameObject, CorpseSeconds);
        }

        // ---- LAN guest: the host's state ----

        /// <summary>Where the unit is heading, for the host's state.</summary>
        public Vector3 Destination => Type.Flies ? flyTarget : agent.enabled ? agent.destination : transform.position;

        public float OrderedSpeed => orderedSpeed;

        public float RawHealth => health;

        /// <summary>Follows the host: health, and a nudge or a jump when the place differs.</summary>
        public void NetFollow(Vector3 position, float newHealth, bool moving, Vector3 destination, float speed)
        {
            if (!Alive) return;
            health = newHealth;
            if (Inside != null) return;
            Vector3 here = transform.position;
            float apart = new Vector2(here.x - position.x, here.z - position.z).magnitude;
            if (Type.Flies)
            {
                if (apart > 4f) transform.position = new Vector3(position.x, here.y, position.z);
                flyTarget = destination;
                IsMoving = moving;
                return;
            }
            if (!agent.enabled || !agent.isOnNavMesh) return;
            if (apart > 3f) agent.Warp(map.OnGround(position));
            if (moving)
            {
                Vector3 goal = agent.destination - destination;
                if (!IsMoving || new Vector2(goal.x, goal.z).sqrMagnitude > 2.25f)
                {
                    orderedSpeed = speed > 0.1f ? speed : Type.Speed;
                    ApplySpeed();
                    IsMoving = agent.SetDestination(destination);
                    blockedTime = 0f;
                    closest = float.MaxValue;
                }
            }
            else if (IsMoving && apart < 1.5f) Halt();
        }

        /// <summary>The host's unit fell, or left the map quietly (packed up, stepped inside for good).</summary>
        public void NetDie(bool quietly)
        {
            if (!Alive) return;
            if (quietly)
            {
                Alive = false;
                Selected = false;
                Destroy(gameObject);
                return;
            }
            health = 0f;
            Die();
        }

        /// <summary>Healing and repair; only up to full health.</summary>
        public void Heal(float amount)
        {
            if (!Alive || amount <= 0f) return;
            health = Mathf.Min(Type.MaxHealth, health + amount);
            choked = Mathf.Max(0f, choked - amount);
        }

        // ---- Riding and taking cover ----

        /// <summary>Walks to a Transport Rover or Shelter and gets in when there.</summary>
        public void Board(ITarget carrier)
        {
            Vector3 door = carrier.Position;
            if (carrier is Building building)
            {
                // Each retry walks to the next side of the building, in case this one cannot be reached
                Vector3 from = Quaternion.Euler(0f, 90f * BoardingTries, 0f) * (Position - building.Position);
                door = building.OutsidePoint(building.Position + from, 1f);
            }
            MoveTo(door, float.MaxValue, false);
            Boarding = carrier;
            BoardingSince = Time.time;
        }

        /// <summary>Gets into a Transport Rover or a Shelter: out of sight, out of reach, no orders.</summary>
        public void Enter(ITarget carrier)
        {
            if (!Alive || Inside != null) return;
            Stop();
            Inside = carrier;
            Selected = false;
            if (agent.enabled) agent.enabled = false;
            Show(false);
        }

        /// <summary>Climbs out next to the carrier.</summary>
        public void Leave(Vector3 at)
        {
            if (Inside == null) return;
            Inside = null;
            NavigationMap.TryFindGround(map.OnGround(at), 6f, out Vector3 ground);
            transform.position = ground;
            if (!Type.Flies)
            {
                agent.enabled = true;
                agent.Warp(ground);
            }
            shown = false;
            Show(true);
        }

        void FollowCarrier()
        {
            if (Targets.Gone(Inside)) return;
            transform.position = Inside.Position;
        }

        /// <summary>Without air the strength fades down to half, with air it returns.</summary>
        public void Breathe(bool suffocating, float change)
        {
            if (!Alive) return;
            SetPace(ref vigor, suffocating ? BreathlessVigor : 1f);
            // With air only what the breathlessness took comes back; wounds do not heal from it
            float change2 = suffocating ? Mathf.Min(change, health - Type.MaxHealth * 0.5f) : -Mathf.Min(change, choked);
            if (change2 == 0f || (suffocating && change2 < 0f)) return;
            health -= change2;
            choked += change2;
        }
    }
}
