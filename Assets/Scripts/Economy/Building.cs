using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>A building or its construction site: progress, power and training.</summary>
    public sealed class Building : MonoBehaviour, ITarget
    {
        public const int MaxQueue = 5;
        // Each further helper adds a little less than the first
        const float HelperShare = 0.6f;
        // The airlock has an emergency battery, training never stops completely
        const float MinTrainingPace = 0.25f;
        // Taking down goes twice as fast as building up
        const float DemolishPace = 2f;

        readonly HashSet<Worker> builders = new HashSet<Worker>();
        readonly List<UnitKind> queue = new List<UnitKind>();
        GameObject ring;
        GameObject view;
        float flicker = 1f;
        float nextFlicker;

        public BuildingType Type { get; private set; }
        public Colony Colony { get; private set; }
        public float Progress { get; private set; }
        public float Health { get; private set; }

        /// <summary>Full health; Solar Union buildings are sturdier.</summary>
        public float MaxHealth => Type.MaxHealth * Colony.BuildingToughness;

        /// <summary>Power it can store, raised by Battery Chemistry.</summary>
        public float Storage => Type.Storage * Colony.Research.BatteryFactor;
        public float Charge { get; set; }

        /// <summary>Most power a battery takes in or gives out per second; Battery Chemistry doubles it with the storage.</summary>
        public float ChargeRate => PowerGrid.BaseChargeRate * Colony.Research.BatteryFactor;

        /// <summary>Power this generator makes right now: solar arrays follow the sun.</summary>
        public float Output => Type.Solar ? Type.Power * DayCycle.Sunlight * Weather.SolarFactor(Position) : Type.Power;

        /// <summary>Share of the sight left in a sandstorm; StormEffects keeps it current.</summary>
        public float SightFactor { get; set; } = 1f;

        public float Sight => Type.Sight * SightFactor;
        public PowerNet Net { get; set; }
        public WorkSpots Spots { get; private set; }
        public bool Demolishing { get; private set; }

        /// <summary>Was finished once; then cancelling only refunds half.</summary>
        public bool WasFinished { get; private set; }
        public bool IsFinished => Progress >= 1f;
        public int BuilderCount => builders.Count;
        public Vector3 Position => transform.position;
        public Colony Owner => Colony;
        public Vector3 Center => Position + Vector3.up * (Type.Height * 0.45f);
        public ArmorKind Armor => ArmorKind.Building;
        public bool Alive { get; private set; } = true;
        public int SeenBy { get; set; }
        public bool Shown { get; private set; } = true;

        public bool CanTrain => IsFinished && Alive && Type.Trains != null;
        public IReadOnlyList<UnitKind> Queue => queue;
        public float TrainingProgress { get; private set; }

        /// <summary>Last time this building healed or repaired somebody, and where that unit stood.</summary>
        public float Caring { get; set; } = -100f;
        public Vector3 CarePoint { get; set; }

        /// <summary>Reason why the finished unit cannot come out yet, or null.</summary>
        public string Waiting { get; private set; }
        public Vector3? Rally { get; private set; }
        public ResourceNode RallyNode { get; private set; }

        /// <summary>Work speed from 0 to 1 depending on power supply.</summary>
        public float Efficiency => !IsFinished ? 0f : Type.PowerUse <= 0f ? 1f : Net?.Satisfaction ?? 0f;

        /// <summary>Brightness of the lamps; they flicker during power shortage.</summary>
        public float Light { get; private set; } = 1f;

        public bool Selected
        {
            set => ring.SetActive(value && Shown);
        }

        /// <summary>The visible model, which disappears in the fog.</summary>
        /// <summary>The same number on host and guest (NetIds).</summary>
        public int NetId { get; set; } = -1;

        public void Attach(GameObject model) => view = model;

        public void Show(bool visible)
        {
            if (Shown == visible || view == null) return;
            Shown = visible;
            view.SetActive(visible);
            if (!visible) ring.SetActive(false);
        }

        /// <summary>Faction that last hit this building; credited when it falls.</summary>
        public Colony LastAttacker { get; private set; }

        public void Hit(float damage, Colony from, Vector3 source)
        {
            if (!Alive || damage <= 0f) return;
            if (NetSession.Shadow) return;
            if (from != null && from != Colony) LastAttacker = from;
            Health -= damage;
            if (Health > 0f) return;
            Health = 0f;
            Alive = false;
            builders.Clear();
            queue.Clear();
            Colony.OnDestroyed(this);
        }

        public void Initialize(BuildingType type, Colony colony, GameObject selectionRing, bool finished)
        {
            Type = type;
            Colony = colony;
            ring = selectionRing;
            ring.SetActive(false);
            Progress = finished ? 1f : 0f;
            Light = Progress;
            Health = finished ? MaxHealth : MaxHealth * 0.1f;
            Spots = MakeSpots(1.15f, 1.7f);
            WasFinished = finished;
        }

        WorkSpots MakeSpots(float distance, float spacing) => Type.Round
            ? WorkSpots.Circle(Position, Type.OuterRadius + distance, Mathf.FloorToInt(Type.OuterRadius * 6.3f / spacing))
            : WorkSpots.Around(Position, transform.rotation, Type.Size, distance, spacing);

        // ---- Location ----

        /// <summary>Distance from a point to the footprint, 0 inside.</summary>
        public float EdgeDistance(Vector3 point) => EdgeDistance(Type, Position, transform.rotation, point);

        public static float EdgeDistance(BuildingType type, Vector3 position, Quaternion rotation, Vector3 point)
        {
            Vector3 local = Quaternion.Inverse(rotation) * (point - position);
            if (type.Round) return Mathf.Max(0f, new Vector2(local.x, local.z).magnitude - type.OuterRadius);
            float x = Mathf.Max(0f, Mathf.Abs(local.x) - type.Size.x * 0.5f);
            float z = Mathf.Max(0f, Mathf.Abs(local.z) - type.Size.y * 0.5f);
            return Mathf.Sqrt(x * x + z * z);
        }

        /// <summary>Nearest point outside the footprint with some margin.</summary>
        public Vector3 OutsidePoint(Vector3 from, float distance)
        {
            Vector3 local = Quaternion.Inverse(transform.rotation) * (from - Position);
            local.y = 0f;
            if (Type.Round)
            {
                Vector3 direction = local.sqrMagnitude > 0.01f ? local.normalized : Vector3.forward;
                return Position + transform.rotation * direction * (Type.OuterRadius + distance);
            }

            Vector2 half = Type.Size * 0.5f;
            var edge = new Vector3(Mathf.Clamp(local.x, -half.x, half.x), 0f, Mathf.Clamp(local.z, -half.y, half.y));
            Vector3 outward = local - edge;
            if (outward.sqrMagnitude > 0.0001f) return Position + transform.rotation * (edge + outward.normalized * distance);

            // From the inside out to the nearest edge
            if (half.x - Mathf.Abs(edge.x) < half.y - Mathf.Abs(edge.z)) edge.x = Mathf.Sign(edge.x) * (half.x + distance);
            else edge.z = Mathf.Sign(edge.z) * (half.y + distance);
            return Position + transform.rotation * edge;
        }

        // ---- Construction ----

        public void AddBuilder(Worker worker) => builders.Add(worker);

        public void RemoveBuilder(Worker worker) => builders.Remove(worker);

        /// <summary>Shuts down operation; Colonists then take the building apart piece by piece.</summary>
        public void StartDemolition()
        {
            if (Demolishing || Type.Kind == BuildingKind.CommandCenter) return;
            bool running = IsFinished;
            Demolishing = true;
            Progress = Mathf.Min(Progress, 0.9999f);
            if (running) Colony.OnShutDown(this);
        }

        /// <summary>LAN guest: construction, health, demolition and the training queue as the host has them.</summary>
        public void NetFollow(float progress, float health, bool demolishing, IList<UnitKind> training, float trainingProgress)
        {
            if (!Alive) return;
            if (!IsFinished && progress >= 1f)
            {
                Progress = 1f;
                WasFinished = true;
                builders.Clear();
                Colony.OnFinished(this);
            }
            else if (progress < 1f) Progress = Mathf.Clamp01(progress);
            Health = Mathf.Clamp(health, 0.01f, MaxHealth);
            Demolishing = demolishing;
            queue.Clear();
            queue.AddRange(training);
            TrainingProgress = trainingProgress;
        }

        /// <summary>Loading a save: construction stage and health as they were.</summary>
        public void Restore(float progress, float health)
        {
            if (progress < 1f)
            {
                Progress = Mathf.Clamp01(progress);
                Light = Progress;
            }
            Health = Mathf.Clamp(health, 1f, MaxHealth);
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
        /// <summary>Tests only: jump an unfinished building to a construction stage.</summary>
        public void SetProgressForTest(float progress)
        {
            if (progress >= 1f)
            {
                Progress = 1f;
                Health = MaxHealth;
                WasFinished = true;
                builders.Clear();
                Colony.OnFinished(this);
                return;
            }
            Progress = Mathf.Clamp(progress, 0f, 0.999f);
            Health = Mathf.Max(Health, MaxHealth * Progress);
        }
#endif

        /// <summary>Cancels the demolition; the helpers rebuild what is already missing.</summary>
        public void StopDemolition() => Demolishing = false;

        /// <summary>Sets health as a share of full health, for a unit that turned into this building.</summary>
        public void SetHealthShare(float share) => Health = Mathf.Clamp(share, 0.05f, 1f) * MaxHealth;

        void Construct(float dt)
        {
            // An unfolding Mobile Outpost builds itself
            if (builders.Count == 0 && !Type.Deployed) return;
            float workers = Type.Deployed ? 1f : 1f + (builders.Count - 1) * HelperShare;
            if (Demolishing)
            {
                Progress = Mathf.Max(0f, Progress - dt * workers * DemolishPace / Type.BuildSeconds);
                Health = Mathf.Min(Health, MaxHealth * Mathf.Max(0.1f, Progress));
                if (Progress <= 0f) Colony.OnDemolished(this);
                return;
            }
            float speed = Colony.Research.BuildSpeed * (Type.Kind == BuildingKind.TerraformingTower ? Colony.Research.TowerSpeed : 1f);
            float step = Mathf.Min(1f - Progress, dt * workers * speed / Type.BuildSeconds);
            Progress += step;
            Health = Mathf.Min(MaxHealth, Health + step * 0.9f * MaxHealth);
            if (Progress < 0.9999f) return;
            Progress = 1f;
            Health = MaxHealth;
            WasFinished = true;
            builders.Clear();
            Colony.OnFinished(this);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || !Alive) return;
            // On the LAN guest construction and training come from the host
            if (!NetSession.IsGuest)
            {
                if (!IsFinished) Construct(dt);
                else if (queue.Count > 0) Train(dt);
            }
            MoveLight(dt);
        }

        void MoveLight(float dt)
        {
            float power = !IsFinished ? 0f : Type.PowerUse > 0f ? Efficiency : Net?.Satisfaction ?? 1f;
            if (Time.time > nextFlicker)
            {
                flicker = power >= 0.999f ? 1f : Random.value < 0.35f ? 0.15f : 0.5f + 0.5f * power;
                nextFlicker = Time.time + Random.Range(0.05f, 0.5f);
            }
            float target = power <= 0.001f ? 0.03f : flicker * Mathf.Lerp(0.45f, 1f, power);
            Light = Mathf.MoveTowards(Light, target, dt * 9f);
        }

        // ---- Training ----

        /// <summary>Each factory works on one faction speciality at a time.</summary>
        public string WhyNotTrainSpeciality(UnitType type)
        {
            if (!type.Faction.HasValue) return null;
            foreach (UnitKind kind in queue)
            {
                if (UnitType.Get(kind).Faction.HasValue) return "One speciality at a time per factory";
            }
            return null;
        }

        public bool Enqueue(UnitKind kind)
        {
            // Only what this building makes (a LAN order could name anything)
            if (Type.Trains == null || System.Array.IndexOf(Type.Trains, kind) < 0) return false;
            string locked = Colony.WhyLocked(UnitType.Get(kind));
            if (locked != null)
            {
                Colony.Say(locked, AlertKind.Warning, null, 1f);
                return false;
            }
            if (WhyNotTrainSpeciality(UnitType.Get(kind)) is string busy)
            {
                Colony.Say(busy, AlertKind.Warning, null, 1f);
                return false;
            }
            if (!CanTrain || queue.Count >= MaxQueue || !Colony.TrySpend(UnitType.Get(kind).Cost)) return false;
            queue.Add(kind);
            return true;
        }

        public void CancelTraining(int index)
        {
            if (index < 0 || index >= queue.Count) return;
            Colony.Refund(UnitType.Get(queue[index]).Cost, 1f);
            queue.RemoveAt(index);
            if (index == 0) TrainingProgress = 0f;
        }

        void Train(float dt)
        {
            UnitType type = UnitType.Get(queue[0]);
            Waiting = Colony.WhyNotTrain(type);
            float pace = Mathf.Max(MinTrainingPace, Net?.Satisfaction ?? 0f);
            TrainingProgress = Mathf.Min(1f, TrainingProgress + dt * pace / type.TrainSeconds);
            if (TrainingProgress < 1f || Waiting != null) return;
            queue.RemoveAt(0);
            TrainingProgress = 0f;
            Colony.Deliver(this, type);
        }

        /// <summary>Repairs; never above full health and not while it is still a construction site.</summary>
        public void Repair(float amount)
        {
            if (!Alive || !IsFinished) return;
            Health = Mathf.Min(MaxHealth, Health + amount);
        }

        public void SetRally(Vector3 point, ResourceNode node)
        {
            Rally = point;
            RallyNode = node;
        }
    }
}
