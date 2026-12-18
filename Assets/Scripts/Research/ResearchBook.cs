using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    public enum ResearchState { Available, Queued, Running, Done }

    /// <summary>
    /// What one faction has researched, what it has paid for and which station is working on what.
    /// Every finished Command Center works on one entry at a time; paid entries wait in the queue.
    /// </summary>
    public sealed class ResearchBook
    {
        const float TharsisDiscount = 0.85f;

        readonly Colony colony;
        readonly HashSet<ResearchKind> done = new HashSet<ResearchKind>();
        readonly List<ResearchKind> queue = new List<ResearchKind>();
        readonly Dictionary<Building, ResearchKind> running = new Dictionary<Building, ResearchKind>();
        readonly float[] progress = new float[ResearchType.All.Length];
        readonly Dictionary<ResearchKind, Cost> paid = new Dictionary<ResearchKind, Cost>();

        public event Action<ResearchType> Completed;

        public ResearchBook(Colony owner) => colony = owner;

        public IReadOnlyList<ResearchKind> Queue => queue;
        public int DoneCount => done.Count;

        public bool Has(ResearchKind kind) => done.Contains(kind);

        /// <summary>Share of the research time already spent, 0 to 1.</summary>
        public float Progress(ResearchKind kind) => progress[(int)kind];

        /// <summary>Price: cheaper for the Tharsis Consortium.</summary>
        public Cost CostOf(ResearchType type)
        {
            float factor = colony.Faction == Faction.Tharsis ? TharsisDiscount : 1f;
            return new Cost(Round(type.Cost.Ice * factor), Round(type.Cost.Iron * factor), Round(type.Cost.Silicon * factor));
        }

        static int Round(float value) => Mathf.RoundToInt(value / 5f) * 5;

        public float SecondsOf(ResearchType type) => type.Seconds;

        public ResearchState StateOf(ResearchKind kind)
        {
            if (done.Contains(kind)) return ResearchState.Done;
            if (running.ContainsValue(kind)) return ResearchState.Running;
            if (queue.Contains(kind)) return ResearchState.Queued;
            return ResearchState.Available;
        }

        /// <summary>Reason why this entry cannot be ordered now, or null.</summary>
        public string WhyNot(ResearchKind kind)
        {
            ResearchState state = StateOf(kind);
            if (state == ResearchState.Done) return "Already researched";
            if (state == ResearchState.Queued || state == ResearchState.Running) return "Already ordered";
            return colony.CanAfford(CostOf(ResearchType.Get(kind))) ? null : "Not enough resources";
        }

        /// <summary>Pays and puts the entry in line for the next free lab.</summary>
        public bool Order(ResearchKind kind)
        {
            Cost price = CostOf(ResearchType.Get(kind));
            if (StateOf(kind) != ResearchState.Available || !colony.TrySpend(price)) return false;
            queue.Add(kind);
            paid[kind] = price;
            return true;
        }

        /// <summary>Takes an entry back and refunds what was paid for it.</summary>
        public void Cancel(ResearchKind kind)
        {
            if (!queue.Remove(kind))
            {
                Building lab = null;
                foreach (KeyValuePair<Building, ResearchKind> pair in running) if (pair.Value == kind) lab = pair.Key;
                if (lab == null) return;
                running.Remove(lab);
            }
            colony.Refund(paid.TryGetValue(kind, out Cost price) ? price : CostOf(ResearchType.Get(kind)), 1f);
            paid.Remove(kind);
            progress[(int)kind] = 0f;
        }

        static bool Researches(Building station) => station.Type.Kind == BuildingKind.CommandCenter;

        /// <summary>What the Command Center is working on, or null.</summary>
        public ResearchKind? WorkOf(Building lab) => running.TryGetValue(lab, out ResearchKind kind) ? kind : (ResearchKind?)null;

        public void Tick(float dt)
        {
            // Stations that fell or were taken down give their work back to the front of the line; progress is kept
            foreach (Building lab in new List<Building>(running.Keys))
            {
                if (lab != null && lab.Alive && !lab.Demolishing) continue;
                queue.Insert(0, running[lab]);
                running.Remove(lab);
            }
            foreach (Building lab in colony.Buildings)
            {
                if (!Researches(lab) || !lab.IsFinished || !lab.Alive || lab.Demolishing) continue;
                if (!running.TryGetValue(lab, out ResearchKind kind))
                {
                    if (queue.Count == 0) continue;
                    kind = queue[0];
                    queue.RemoveAt(0);
                    running[lab] = kind;
                }
                ResearchType type = ResearchType.Get(kind);
                progress[(int)kind] = Mathf.Min(1f, progress[(int)kind] + dt * lab.Efficiency / type.Seconds);
                if (progress[(int)kind] < 1f) continue;
                running.Remove(lab);
                Complete(type);
                break;
            }
        }

        /// <summary>Saving: what is done, how far everything got and what waits (running entries first).</summary>
        public void Export(out int[] finished, out float[] shares, out int[] waiting)
        {
            finished = new List<ResearchKind>(done).ConvertAll(kind => (int)kind).ToArray();
            shares = (float[])progress.Clone();
            var line = new List<int>();
            foreach (ResearchKind kind in running.Values) line.Add((int)kind);
            foreach (ResearchKind kind in queue) line.Add((int)kind);
            waiting = line.ToArray();
        }

        /// <summary>Loading: puts the saved state back; the waiting entries count as paid at today's price.</summary>
        public void Import(int[] finished, float[] shares, int[] waiting)
        {
            done.Clear();
            queue.Clear();
            running.Clear();
            paid.Clear();
            foreach (int kind in finished) done.Add((ResearchKind)kind);
            for (int i = 0; i < progress.Length && i < shares.Length; i++) progress[i] = shares[i];
            foreach (int kind in waiting)
            {
                queue.Add((ResearchKind)kind);
                paid[(ResearchKind)kind] = CostOf(ResearchType.Get((ResearchKind)kind));
            }
        }

        void Complete(ResearchType type)
        {
            done.Add(type.Kind);
            progress[(int)type.Kind] = 1f;
            colony.Say($"Research complete: {type.NameFor(colony.Faction)}", AlertKind.Info, null, 0.5f);
            Completed?.Invoke(type);
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
        /// <summary>Tests only: finish an entry at once.</summary>
        public void GrantForTest(ResearchKind kind)
        {
            queue.Remove(kind);
            if (!done.Contains(kind)) Complete(ResearchType.Get(kind));
        }
#endif

        // ---- What it unlocks ----

        public bool Unlocked(UnitKind kind) => RequiredFor(kind) is not ResearchKind need || done.Contains(need);

        public bool Unlocked(BuildingKind kind) => kind != BuildingKind.TerraformingTower || done.Contains(ResearchKind.AtmosphereProcessing);

        /// <summary>Research a unit waits for, or null if it is free from the start.</summary>
        public static ResearchKind? RequiredFor(UnitKind kind) => kind switch
        {
            UnitKind.DroneSwarm or UnitKind.SiegeTank => ResearchKind.Speciality1,
            UnitKind.SecurityMech or UnitKind.MobileOutpost => ResearchKind.Speciality2,
            _ => null,
        };

        // ---- Effects ----

        public float MiningSpeed => Has(ResearchKind.DrillBits) ? 1.2f : 1f;
        public float CarryFactor => Has(ResearchKind.CarryingFrames) ? 1.4f : 1f;
        public float BuildSpeed => Has(ResearchKind.PrefabModules) ? 1.25f : 1f;
        public float TowerSpeed => Has(ResearchKind.RootStock) ? 1.3f : 1f;
        public float OxygenFactor => Has(ResearchKind.EfficientElectrolysis) ? 1.3f : 1f;
        public float BatteryFactor => Has(ResearchKind.BatteryChemistry) ? 2f : 1f;
        public bool Healing => Has(ResearchKind.FieldRations);
        public bool ReactorSafe => Has(ResearchKind.ReactorShielding);
        public bool BetterTrade => Has(ResearchKind.TradeContracts);
        /// <summary>Armour parts shown on soldiers and vehicles: both kit levels once researched.</summary>
        public int ArmourLevel => Has(ResearchKind.InfantryArmour) ? 2 : 0;
        public int PlatingLevel => Has(ResearchKind.VehiclePlating) ? 2 : 0;
        public float DamageFactor => Has(ResearchKind.WeaponCalibration) ? 1.2f : 1f;

        /// <summary>Share of incoming damage that still hurts.</summary>
        public float Toughness(ArmorKind armor) => armor switch
        {
            ArmorKind.Person => Has(ResearchKind.InfantryArmour) ? 0.75f : 1f,
            ArmorKind.Vehicle => Has(ResearchKind.VehiclePlating) ? 0.75f : 1f,
            _ => 1f,
        };
    }
}
