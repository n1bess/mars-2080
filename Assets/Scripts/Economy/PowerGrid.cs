using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>A connected sub-grid.</summary>
    public sealed class PowerNet
    {
        public readonly List<Building> Members = new List<Building>();
        public float Supply, Demand, Capacity;

        /// <summary>Share of the demand that is covered.</summary>
        public float Satisfaction = 1f;
    }

    /// <summary>
    /// Connects buildings via pylons and generators into grids and distributes the power.
    /// If a pylon is lost, the grid behind it falls apart by itself.
    /// </summary>
    public sealed class PowerGrid
    {
        public const float BaseChargeRate = 10f;

        public List<PowerNet> Nets { get; } = new List<PowerNet>();

        /// <summary>Re-divides the grids as soon as buildings are added or removed.</summary>
        public void Rebuild(IReadOnlyList<Building> buildings)
        {
            Nets.Clear();
            var open = new List<Building>();
            foreach (Building building in buildings)
            {
                building.Net = null;
                if (building.IsFinished) open.Add(building);
            }

            while (open.Count > 0)
            {
                int start = open.FindIndex(b => b.Type.SpreadsPower);
                if (start < 0) break;
                var net = new PowerNet();
                Nets.Add(net);
                Join(net, open, start);
                // Each new member can bring further ones in range
                for (int m = 0; m < net.Members.Count; m++)
                {
                    for (int i = open.Count - 1; i >= 0; i--)
                    {
                        if (Reach(net.Members[m], open[i])) Join(net, open, i);
                    }
                }
            }
        }

        static void Join(PowerNet net, List<Building> open, int index)
        {
            open[index].Net = net;
            net.Members.Add(open[index]);
            net.Capacity += open[index].Storage;
            open.RemoveAt(index);
        }

        static bool Reach(Building a, Building b) =>
            (a.Type.SpreadsPower && b.EdgeDistance(a.Position) <= a.Type.SupplyRadius)
            || (b.Type.SpreadsPower && a.EdgeDistance(b.Position) <= b.Type.SupplyRadius);

        public void Tick(float dt)
        {
            foreach (PowerNet net in Nets)
            {
                net.Supply = net.Demand = 0f;
                foreach (Building member in net.Members)
                {
                    net.Supply += member.Output;
                    net.Demand += member.Type.PowerUse;
                }

                float missing = net.Demand - net.Supply;
                float covered = missing > 0f ? Discharge(net, missing, dt) : 0f;
                if (missing < 0f) Charge(net, -missing, dt);
                net.Satisfaction = net.Demand <= 0f ? 1f : Mathf.Clamp01((net.Supply + covered) / net.Demand);
            }
        }

        static float Discharge(PowerNet net, float missing, float dt)
        {
            float covered = 0f;
            foreach (Building member in net.Members)
            {
                if (member.Storage <= 0f || covered >= missing) continue;
                float power = Mathf.Min(missing - covered, member.ChargeRate, member.Charge / dt);
                member.Charge -= power * dt;
                covered += power;
            }
            return covered;
        }

        static void Charge(PowerNet net, float surplus, float dt)
        {
            foreach (Building member in net.Members)
            {
                if (member.Storage <= 0f || surplus <= 0f) continue;
                float power = Mathf.Min(surplus, member.ChargeRate, (member.Storage - member.Charge) / dt);
                member.Charge += power * dt;
                surplus -= power;
            }
        }
    }
}
