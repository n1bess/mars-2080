#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Balance check (-balance): every combat unit against every other, each side with the same budget, on open ground in
    /// the middle of the map. Writes who survives with how much of its budget, so unit values can be compared.
    /// </summary>
    public sealed partial class PlayTest
    {
        const float BalanceBudget = 1000f;

        static readonly UnitKind[] BalanceKinds =
        {
            UnitKind.Rifleman, UnitKind.RocketTrooper, UnitKind.Rover, UnitKind.CombatRover, UnitKind.Sniper,
            UnitKind.StrikeDrone, UnitKind.ArtilleryRover, UnitKind.SecurityMech, UnitKind.DroneSwarm, UnitKind.SiegeTank
        };

        /// <summary>The worth of a cost: silicon is the rarest resource and counts double.</summary>
        static float Worth(Cost cost) => cost.Ice + cost.Iron + 2f * cost.Silicon;

        IEnumerator Balance()
        {
            Colony.SelfSufficient = true;
            Enemy.SelfSufficient = true;
            DayCycle.Paused = true;
            int n = BalanceKinds.Length;
            var score = new float[n, n];
            var lines = new List<string>();
            for (int a = 0; a < n; a++)
            {
                for (int b = a + 1; b < n; b++)
                {
                    float sum = 0f;
                    // Each pair twice, with the sides swapped, so the ground does not decide
                    for (int round = 0; round < 2; round++)
                    {
                        UnitKind left = round == 0 ? BalanceKinds[a] : BalanceKinds[b];
                        UnitKind right = round == 0 ? BalanceKinds[b] : BalanceKinds[a];
                        List<Unit> us = null, them = null;
                        float spent = 0f;
                        yield return Duel(left, right, (x, y, s) => { us = x; them = y; spent = s; });
                        float leftLeft = Remaining(us), rightLeft = Remaining(them);
                        // Share of its own starting worth each side keeps
                        float margin = leftLeft / (us.Count * Worth(UnitType.Get(left).Cost)) - rightLeft / (them.Count * Worth(UnitType.Get(right).Cost));
                        sum += round == 0 ? margin : -margin;
                        lines.Add($"{left,-15} {us.Count,2} vs {them.Count,2} {right,-15}  left {leftLeft / Worth(UnitType.Get(left).Cost) * 1f,5:0.0} / {rightLeft / Worth(UnitType.Get(right).Cost),5:0.0} units");
                        Clear(us, them);
                        yield return Seconds(0.5f);
                    }
                    score[a, b] = sum / 2f;
                    score[b, a] = -sum / 2f;
                }
            }
            report.Add("Single fights (each side about " + BalanceBudget + " worth; silicon counts double):");
            foreach (string line in lines) report.Add("  " + line);
            report.Add("Matrix: share of the budget the row unit keeps over the column unit (+ row wins, - column wins)");
            string head = "                ";
            foreach (UnitKind kind in BalanceKinds) head += $"{Short(kind),7}";
            report.Add(head + "    sum");
            for (int a = 0; a < n; a++)
            {
                string row = $"{BalanceKinds[a],-16}";
                float total = 0f;
                for (int b = 0; b < n; b++)
                {
                    row += a == b ? "      ·" : $"{score[a, b],7:+0.00;-0.00}";
                    total += score[a, b];
                }
                report.Add(row + $"  {total,5:+0.0;-0.0}");
            }
            Check("Balance fights done", lines.Count == n * (n - 1), lines.Count);
        }

        static string Short(UnitKind kind)
        {
            string name = kind.ToString();
            return name.Length > 6 ? name.Substring(0, 6) : name;
        }

        float Remaining(List<Unit> squad)
        {
            float worth = 0f;
            foreach (Unit unit in squad)
            {
                if (unit == null || !unit.Alive) continue;
                worth += Worth(unit.Type.Cost) * unit.Health / (float)unit.MaxHealth;
            }
            return worth;
        }

        IEnumerator Duel(UnitKind left, UnitKind right, System.Action<List<Unit>, List<Unit>, float> done)
        {
            Vector3 middle = Arena(0f);
            Vector3 axis = (game.Map.Starts[1] - game.Map.Starts[0]).normalized;
            float facing = Quaternion.LookRotation(axis).eulerAngles.y;
            // Counts with nearly the same worth on both sides, about the budget each
            float leftWorth = Worth(UnitType.Get(left).Cost), rightWorth = Worth(UnitType.Get(right).Cost);
            int leftCount = 1, rightCount = 1;
            float bestGap = float.MaxValue;
            for (int a = 1; a <= 16; a++)
            {
                int b = Mathf.Max(1, Mathf.RoundToInt(a * leftWorth / rightWorth));
                if (b > 16) break;
                float worth = (a * leftWorth + b * rightWorth) * 0.5f;
                float gap = Mathf.Abs(a * leftWorth - b * rightWorth) / worth + Mathf.Abs(worth - BalanceBudget) / BalanceBudget * 0.3f;
                if (gap >= bestGap) continue;
                bestGap = gap;
                leftCount = a;
                rightCount = b;
            }
            List<Unit> us = Squad(left, leftCount, game.Map.OnGround(middle - axis * 15f), Colony, facing);
            List<Unit> them = Squad(right, rightCount, game.Map.OnGround(middle + axis * 15f), Enemy, facing + 180f);
            // Both sides go for each other, firing at whatever comes in range
            foreach (Unit unit in us) unit.Fighter.AttackMove(game.Map.OnGround(middle + axis * 40f));
            foreach (Unit unit in them) unit.Fighter.AttackMove(game.Map.OnGround(middle - axis * 40f));
            yield return LookAt(middle, 70f);
            Time.timeScale = 4f;
            float end = Time.time + 150f;
            while (Living(us) > 0 && Living(them) > 0 && Time.time < end) yield return null;
            Time.timeScale = 1f;
            done(us, them, BalanceBudget);
        }
    }
}
#endif
