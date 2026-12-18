using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace MarsGame
{
    /// <summary>The shapes a group can march and stand in (chosen in the command panel).</summary>
    public enum FormationShape { Line, Block, Wedge }

    /// <summary>
    /// Spreads a group around a goal in its chosen shape without their paths crossing: heavy units at the front,
    /// infantry behind them, long-range support at the back. The group moves at the pace of its slowest member.
    /// </summary>
    public static class Formation
    {
        const int LineWidth = 12;

        public static void Move(IReadOnlyList<Unit> units, Vector3 target, bool append, Vector3? facing = null)
        {
            if (units.Count == 0) return;
            NavigationMap.TryFindGround(target, 10f, out target);
            float slowest = float.MaxValue;
            foreach (Unit unit in units) slowest = Mathf.Min(slowest, unit.Type.Speed);
            foreach ((Unit unit, Vector3 slot) in Plan(units, target, facing)) unit.MoveTo(Reachable(target, slot), slowest, append);
        }

        /// <summary>Where each unit of the group should stand around the target, before rocks and slopes are taken into account.</summary>
        public static List<(Unit unit, Vector3 slot)> Plan(IReadOnlyList<Unit> units, Vector3 target, Vector3? facing = null)
        {
            var plan = new List<(Unit, Vector3)>();
            if (units.Count == 0) return plan;

            float slowest = float.MaxValue;
            float widest = 0f;
            Vector3 middle = Vector3.zero;
            var shapes = new int[3];
            foreach (Unit unit in units)
            {
                slowest = Mathf.Min(slowest, unit.Type.Speed);
                widest = Mathf.Max(widest, unit.Type.Radius);
                middle += unit.Position;
                shapes[(int)unit.Shape]++;
            }
            middle /= units.Count;
            // The shape most of the group has chosen
            var shape = FormationShape.Block;
            for (int i = 0; i < shapes.Length; i++) if (shapes[i] > shapes[(int)shape]) shape = (FormationShape)i;

            Vector3 forward = facing ?? target - middle;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            var right = new Vector3(forward.z, 0f, -forward.x);

            // Heavy units first, then the ones in front, left to right within each row
            var sorted = new List<Unit>(units);
            sorted.Sort((a, b) =>
            {
                int byRole = Rank(a.Type.Kind).CompareTo(Rank(b.Type.Kind));
                return byRole != 0 ? byRole : Vector3.Dot(b.Position, forward).CompareTo(Vector3.Dot(a.Position, forward));
            });
            Comparer<Unit> leftToRight = Comparer<Unit>.Create((a, b) =>
                Vector3.Dot(a.Position, right).CompareTo(Vector3.Dot(b.Position, right)));

            List<int> rowSizes = Rows(shape, units.Count);
            float spacing = widest * 2f + 0.9f;
            int start = 0;
            for (int row = 0; row < rowSizes.Count; row++)
            {
                int count = rowSizes[row];
                sorted.Sort(start, count, leftToRight);
                for (int i = 0; i < count; i++)
                {
                    Vector3 slot = target
                        + right * ((i - (count - 1) * 0.5f) * spacing * (shape == FormationShape.Wedge ? 1.15f : 1f))
                        + forward * (((rowSizes.Count - 1) * 0.5f - row) * spacing);
                    plan.Add((sorted[start + i], slot));
                }
                start += count;
            }
            return plan;
        }

        /// <summary>Units in each row, front row first.</summary>
        public static List<int> Rows(FormationShape shape, int units)
        {
            var rows = new List<int>();
            int left = units;
            int columns = shape switch
            {
                FormationShape.Line => Mathf.Min(units, LineWidth),
                _ => Mathf.CeilToInt(Mathf.Sqrt(units * 1.6f)),
            };
            for (int row = 0; left > 0; row++)
            {
                // A wedge widens by one with every row, from a single tip
                int size = Mathf.Min(left, shape == FormationShape.Wedge ? row + 1 : columns);
                rows.Add(size);
                left -= size;
            }
            return rows;
        }

        /// <summary>0 at the front (tanks, mechs), 3 at the back (artillery).</summary>
        public static int Rank(UnitKind kind) => kind switch
        {
            UnitKind.SiegeTank or UnitKind.SecurityMech or UnitKind.CombatRover => 0,
            UnitKind.Rifleman or UnitKind.RocketTrooper or UnitKind.StrikeDrone or UnitKind.DroneSwarm or UnitKind.Rover => 1,
            UnitKind.ArtilleryRover => 3,
            _ => 2,
        };

        /// <summary>Spots behind rocks or on slopes move to the nearest free place.</summary>
        static Vector3 Reachable(Vector3 target, Vector3 slot)
        {
            return NavMesh.Raycast(target, slot, out NavMeshHit hit, NavMesh.AllAreas) ? hit.position : slot;
        }
    }
}
