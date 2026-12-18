using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    public enum WorkerAction { None, Mine, Weld, Unload }

    /// <summary>
    /// Works through jobs on its own: drill, carry, unload and repeat, or raise construction sites.
    /// </summary>
    public sealed class Worker : MonoBehaviour
    {
        enum State { Idle, ToNode, Mining, ToDropOff, Unloading, ToSite, Constructing }

        public const int CrateSize = 12;
        const float MiningSeconds = 4.5f;
        const float UnloadSeconds = 1.1f;
        const float CarryPace = 0.62f;
        const float SearchRadius = 28f;
        const int MaxTries = 4;
        // An idle colonist standing this close to a deposit starts mining it after a short while
        const float AutoMineDelay = 3f;
        const float AutoMineReach = 16f;

        readonly Queue<Building> sites = new Queue<Building>();
        Unit unit;
        Colony colony;
        BuildingManager world;
        State state;
        ResourceNode node;
        // Deposit the worker returns to after a demolition
        ResourceNode resume;
        Building site;
        Building dropOff;
        float timer;
        float idleTime;
        // Sent somewhere by the player: then it stays there instead of mining on its own
        bool parked;
        int tries;

        public WorkerAction Action { get; private set; }

        /// <summary>Point the worker faces while working.</summary>
        public Vector3 Target { get; private set; }
        public int Load { get; private set; }

        /// <summary>LAN guest: what the worker carries, as the host has it.</summary>
        public void NetLoad(int load, ResourceKind kind)
        {
            Load = load;
            LoadKind = kind;
        }
        public ResourceKind LoadKind { get; private set; }
        public ResourceKind MiningKind => node != null ? node.Kind : LoadKind;
        public ResourceNode Node => node;

        /// <summary>Construction site the worker is on or walking to, or null.</summary>
        public Building Site => site;
        public bool Carrying => Load > 0;
        public bool IsIdle => state == State.Idle && !unit.IsMoving;
        public bool CanGather => unit.Type.Gathers;

        public string Activity
        {
            get
            {
                switch (state)
                {
                    case State.ToNode:
                    case State.Mining: return $"Mining {MiningKind}";
                    case State.ToDropOff:
                    case State.Unloading: return $"Delivering {LoadKind}";
                    case State.ToSite:
                    case State.Constructing:
                        if (site == null) return "Building";
                        return site.Demolishing ? $"Demolishing {site.Type.Name}" : $"Building {site.Type.Name}";
                    default: return unit.IsMoving ? "Moving" : "Idle";
                }
            }
        }

        public void Initialize(Unit owner, Colony ownColony, BuildingManager manager)
        {
            unit = owner;
            colony = ownColony;
            world = manager;
        }

        public bool CanBuild => unit.Type.Kind == UnitKind.Colonist;
        public Colony Colony => colony;
        public bool IsBuilding => state == State.ToSite || state == State.Constructing;

        // ---- Orders ----

        public void Gather(ResourceNode target)
        {
            if (!CanGather) return;
            parked = false;
            Abandon();
            node = target;
            if (Carrying) GoDeliver();
            else GoMine();
        }

        public void Build(Building target, bool append)
        {
            if (target == null || target.IsFinished || !CanBuild) return;
            if (append && (state == State.ToSite || state == State.Constructing))
            {
                if (target != site && !sites.Contains(target)) sites.Enqueue(target);
                return;
            }
            Abandon();
            parked = false;
            GoBuild(target);
        }

        /// <summary>Helps with the demolition and then returns to its deposit.</summary>
        public void Help(Building target)
        {
            if (target == null || target.IsFinished || !CanBuild) return;
            ResourceNode before = node;
            Abandon();
            resume = before;
            GoBuild(target);
        }

        public void DeliverTo(Building target)
        {
            if (!Carrying) return;
            ResourceNode before = node;
            Abandon();
            node = before;
            dropOff = target;
            WalkToDropOff();
        }

        /// <summary>Cancels everything, for example because the player gives another order. The crate stays in hand.</summary>
        public void Abandon()
        {
            if (node != null) node.Spots.Release(this);
            LeaveSite();
            sites.Clear();
            node = null;
            resume = null;
            dropOff = null;
            tries = 0;
            Enter(State.Idle);
        }

        // ---- Flow ----

        void Enter(State next)
        {
            state = next;
            timer = 0f;
            Action = next switch
            {
                State.Mining => WorkerAction.Mine,
                State.Constructing => WorkerAction.Weld,
                State.Unloading => WorkerAction.Unload,
                _ => WorkerAction.None
            };
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            unit.LoadPace = Carrying ? CarryPace : 1f;
            timer += dt * unit.Vigor;
            switch (state)
            {
                case State.ToNode: WalkToNode(); break;
                case State.Mining: Mine(); break;
                case State.ToDropOff: ApproachDropOff(); break;
                case State.Unloading: Unload(); break;
                case State.ToSite: WalkToSite(); break;
                case State.Constructing:
                    if (site == null || site.IsFinished) NextSite();
                    break;
                case State.Idle: LookForWork(dt); break;
            }
        }

        void LookForWork(float dt)
        {
            if (unit.Commanded) parked = true;
            if (parked || !CanGather || unit.IsMoving || unit.Inside != null || unit.Boarding != null || unit.QueuedOrders > 0)
            {
                idleTime = 0f;
                return;
            }
            idleTime += dt;
            if (idleTime < AutoMineDelay) return;
            idleTime = 0f;
            ResourceNode near = world.NearestNode(unit.Position, AutoMineReach);
            if (near != null && !near.Exhausted) Gather(near);
        }

        // ---- Mining ----

        void GoMine()
        {
            if (node == null || node.Exhausted)
            {
                FieldEmpty();
                return;
            }
            Enter(State.ToNode);
            Target = node.Position;
            unit.GoTo(node.Spots.Reserve(this, unit.Position));
        }

        void FieldEmpty()
        {
            if (node != null)
            {
                node.Spots.Release(this);
                colony.Say($"{node.Name} exhausted", AlertKind.Warning, node.Position);
            }
            node = null;
            Enter(State.Idle);
        }

        void WalkToNode()
        {
            if (node.Exhausted)
            {
                unit.Halt();
                FieldEmpty();
                return;
            }
            if (unit.IsMoving) return;
            if (Flat(unit.Position, node.Position) < 6.4f) Enter(State.Mining);
            else if (TryAgain()) GoMine();
        }

        void Mine()
        {
            if (node.Exhausted)
            {
                FieldEmpty();
                return;
            }
            if (timer < MiningSeconds / colony.Research.MiningSpeed) return;
            LoadKind = node.Kind;
            Load = node.Take(Mathf.RoundToInt(CrateSize * colony.Research.CarryFactor));
            tries = 0;
            GoDeliver();
        }

        void GoDeliver()
        {
            dropOff = colony.NearestDropOff(unit.Position);
            if (dropOff == null) Enter(State.Idle);
            else WalkToDropOff();
        }

        void WalkToDropOff()
        {
            Enter(State.ToDropOff);
            Target = dropOff.Position;
            Vector3 point = dropOff.OutsidePoint(unit.Position, 1.1f);
            Vector3 side = Vector3.Cross(Vector3.up, dropOff.Position - point).normalized * Random.Range(-1.4f, 1.4f);
            NavigationMap.TryFindGround(point + side, 4f, out Vector3 ground);
            unit.GoTo(ground);
        }

        void ApproachDropOff()
        {
            if (dropOff == null)
            {
                GoDeliver();
                return;
            }
            // Even in a crowd what counts is that the crate can be handed over
            float distance = dropOff.EdgeDistance(unit.Position);
            if (distance < 1.35f || (!unit.IsMoving && distance < 2.8f))
            {
                unit.Halt();
                Enter(State.Unloading);
            }
            else if (!unit.IsMoving && TryAgain()) GoDeliver();
        }

        void Unload()
        {
            if (Carrying && timer > UnloadSeconds * 0.3f)
            {
                colony.Gather(LoadKind, Load);
                Load = 0;
                if (dropOff != null) dropOff.GetComponentInChildren<DepotVisual>()?.Receive(LoadKind);
            }
            if (timer < UnloadSeconds) return;
            tries = 0;
            if (node != null) GoMine();
            else Enter(State.Idle);
        }

        // ---- Building ----

        void GoBuild(Building target)
        {
            site = target;
            Enter(State.ToSite);
            Target = site.Position;
            unit.GoTo(site.Spots.Reserve(this, unit.Position));
        }

        void WalkToSite()
        {
            if (site == null || site.IsFinished)
            {
                NextSite();
                return;
            }
            if (unit.IsMoving) return;
            if (site.EdgeDistance(unit.Position) < unit.Type.Radius + 3f)
            {
                tries = 0;
                Enter(State.Constructing);
                site.AddBuilder(this);
            }
            else if (TryAgain()) GoBuild(site);
        }

        void LeaveSite()
        {
            if (site == null) return;
            site.RemoveBuilder(this);
            site.Spots.Release(this);
            site = null;
        }

        void NextSite()
        {
            Building finished = site;
            LeaveSite();
            tries = 0;
            while (sites.Count > 0)
            {
                Building next = sites.Dequeue();
                if (next == null || next.IsFinished) continue;
                GoBuild(next);
                return;
            }

            // Keep helping nearby, otherwise start mining right away at the new depot
            Building open = world.NearestSite(unit.Position, SearchRadius, this);
            if (open != null)
            {
                GoBuild(open);
                return;
            }
            if (resume != null && !resume.Exhausted) node = resume;
            resume = null;
            if (node == null && CanGather && finished != null && finished.Type.Kind == BuildingKind.Depot) node = world.NearestNode(finished.Position, 16f);
            if (node == null)
            {
                unit.Halt();
                Enter(State.Idle);
            }
            else if (Carrying) GoDeliver();
            else GoMine();
        }

        bool TryAgain()
        {
            if (++tries <= MaxTries) return true;
            Abandon();
            return false;
        }

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }
}
