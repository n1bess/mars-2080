using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Auto Drill: mines the nearest deposit beside it on its own, as long as there is power. When that one runs dry
    /// it moves on to the nearest deposit within BuildingManager.DrillRange.
    /// </summary>
    public sealed class AutoDrillWork : MonoBehaviour
    {
        const float CycleSeconds = 10f;
        const int Batch = 12;

        Building building;
        BuildingManager buildings;
        ResourceNode node;
        float timer;

        public ResourceNode Node => node;

        /// <summary>Share of the current drilling cycle, for the pounding animation.</summary>
        public float Cycle => timer / CycleSeconds;

        public void Initialize(Building owner, BuildingManager manager)
        {
            building = owner;
            buildings = manager;
            node = buildings.DepositNextTo(owner.Type, owner.Position, owner.transform.rotation);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (NetSession.IsGuest || dt <= 0f || !building.Alive || !building.IsFinished || building.Demolishing) return;
            if (node == null || node.Exhausted)
            {
                bool hadOne = node != null;
                node = buildings.DepositNextTo(building.Type, building.Position, building.transform.rotation, BuildingManager.DrillRange);
                if (node == null)
                {
                    building.Colony.Say("Auto Drill: no deposit left in reach", AlertKind.Warning, building.Position, 30f);
                    return;
                }
                if (hadOne) building.Colony.Say($"Auto Drill moves on to the next {node.Kind} deposit", AlertKind.Info, building.Position, 10f);
            }
            timer += dt * building.Efficiency * building.Colony.Research.MiningSpeed;
            if (timer < CycleSeconds) return;
            timer = 0f;
            int amount = node.Take(Batch);
            building.Colony.Gather(node.Kind, amount);
        }
    }

    /// <summary>Supply Pad: sends one resource away, and a capsule lands with another one after a while.</summary>
    public sealed class SupplyPadTrade : MonoBehaviour
    {
        /// <summary>Every trade sends this much of one resource away.</summary>
        public const int Lot = 100;
        public const float FlightSeconds = 20f;

        Building building;
        ResourceKind given;

        public ResourceKind? Ordered { get; private set; }

        /// <summary>0 when ordered, 1 when the capsule touches down.</summary>
        public float Flight { get; private set; }

        /// <summary>Raised the moment the capsule lands, for the view.</summary>
        public event System.Action Landed;

        public void Initialize(Building owner) => building = owner;

        // Silicon is worth more than ice and iron; the trader keeps a share (less with Trade Contracts)
        static float Worth(ResourceKind kind) => kind == ResourceKind.Silicon ? 1.75f : 1f;

        /// <summary>What a capsule brings back for one lot of the given resource.</summary>
        public static int Yield(ResourceKind give, ResourceKind get, bool better)
        {
            float amount = Lot * Worth(give) / Worth(get) * (better ? 0.9f : 0.7f);
            return Mathf.RoundToInt(amount / 5f) * 5;
        }

        public static Cost Price(ResourceKind give) => give switch
        {
            ResourceKind.Ice => new Cost(Lot, 0, 0),
            ResourceKind.Iron => new Cost(0, Lot, 0),
            _ => new Cost(0, 0, Lot),
        };

        public string WhyNot(ResourceKind give)
        {
            if (!building.IsFinished) return "Still under construction";
            if (Ordered.HasValue) return "A capsule is already on its way";
            return building.Colony.Stock(give) < Lot ? $"Not enough {give}" : null;
        }

        public bool Order(ResourceKind give, ResourceKind get)
        {
            if (give == get || WhyNot(give) != null || !building.Colony.TrySpend(Price(give))) return false;
            given = give;
            Ordered = get;
            Flight = 0f;
            return true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (NetSession.IsGuest || dt <= 0f || !Ordered.HasValue || !building.Alive) return;
            Flight += dt * Mathf.Max(0.3f, building.Efficiency) / FlightSeconds;
            if (Flight < 1f) return;
            ResourceKind kind = Ordered.Value;
            int amount = Yield(given, kind, building.Colony.Research.BetterTrade);
            building.Colony.Add(kind, amount);
            building.Colony.Say($"Supply capsule landed: {amount} {kind}", AlertKind.Info, building.Position, 0.5f);
            Ordered = null;
            Flight = 0f;
            Landed?.Invoke();
        }
    }

    /// <summary>Minefield: goes off once when an enemy ground unit steps on it.</summary>
    public sealed class MinefieldTrap : MonoBehaviour
    {
        const float Trigger = 2.6f;
        const float Damage = 130f;
        const float Radius = 4.5f;

        Building building;
        UnitManager units;

        public void Initialize(Building owner, UnitManager manager)
        {
            building = owner;
            units = manager;
        }

        void Update()
        {
            if (NetSession.IsGuest || !building.Alive || !building.IsFinished) return;
            foreach (Unit unit in units.Units)
            {
                if (!Diplomacy.Hostile(unit.Owner, building.Colony) || !unit.Alive || unit.Type.Flies || unit.Inside != null) continue;
                if (building.EdgeDistance(unit.Position) > Trigger - 2f) continue;
                units.Battle.Blast(building.Position, Radius, Damage, building.Colony, building);
                building.Hit(1e6f, null, building.Position);
                return;
            }
        }
    }

    /// <summary>Getting into Transport Rovers and Shelters, and back out.</summary>
    public static class Riding
    {
        public static int Seats(ITarget carrier) => carrier switch
        {
            Unit unit => unit.Type.Seats,
            Building building => building.IsFinished ? building.Type.Seats : 0,
            _ => 0,
        };

        public static int Riders(UnitManager units, ITarget carrier)
        {
            int count = 0;
            foreach (Unit unit in units.Units) count += unit.Inside == carrier ? 1 : 0;
            return count;
        }

        public static bool CanCarry(ITarget carrier, Unit person) => person.Type.IsPerson && carrier.Owner == person.Owner && Seats(carrier) > 0;

        /// <summary>Everyone inside climbs out around the carrier.</summary>
        public static void Unload(UnitManager units, ITarget carrier, float damageShare = 0f)
        {
            var riders = new List<Unit>();
            foreach (Unit unit in units.Units)
            {
                if (unit.Inside == carrier) riders.Add(unit);
            }
            for (int i = 0; i < riders.Count; i++)
            {
                float angle = i * Mathf.PI * 2f / Mathf.Max(1, riders.Count);
                float reach = carrier is Building building ? building.Type.OuterRadius + 1.6f : 3.4f;
                Vector3 spot = carrier.Position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * reach;
                riders[i].Leave(spot);
                if (damageShare > 0f) riders[i].Hit(riders[i].MaxHealth * damageShare, null, carrier.Position);
            }
        }
    }
}
