using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace MarsGame
{
    /// <summary>
    /// Checks every deposit against the finished navigation mesh: the places where miners stand must be reachable
    /// from the home base. A deposit on a mesa or behind a cliff moves to the nearest free reachable place
    /// (user feedback 16.12.2026). The navigation mesh is the same on both LAN computers, so the result is too.
    /// </summary>
    public static class DepositReach
    {
        const float WorkRing = 4.7f;
        // Three open places are enough for a working crew; only deposits nobody really reaches move
        const int NeededSpots = 3;

        /// <summary>Moves unreachable deposits; returns how many moved. The terrain must be rebuilt afterwards.</summary>
        public static int Repair(MapData map, Vector3 homeExit)
        {
            if (!NavMesh.SamplePosition(homeExit, out NavMeshHit homeHit, 12f, NavMesh.AllAreas)) return 0;
            Vector3 home = homeHit.position;
            int moved = 0;
            for (int i = 0; i < map.Deposits.Count; i++)
            {
                Deposit deposit = map.Deposits[i];
                if (Reachable(home, deposit.Position)) continue;
                if (!FindPlace(map, home, i, out Vector3 place))
                {
                    Debug.LogWarning($"[Mars] No reachable place for the {deposit.Kind} deposit at {deposit.Position}");
                    continue;
                }
                Debug.Log($"[Mars] {deposit.Kind} deposit moved from {deposit.Position.x:0},{deposit.Position.z:0} to {place.x:0},{place.z:0}: out of reach");
                map.Deposits[i] = new Deposit(deposit.Kind, place, deposit.Amount);
                moved++;
            }
            return moved;
        }

        public static bool Reachable(Vector3 home, Vector3 position)
        {
            int open = 0;
            var path = new NavMeshPath();
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6f;
                Vector3 spot = position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * WorkRing;
                if (!NavMesh.SamplePosition(spot, out NavMeshHit hit, 1.2f, NavMesh.AllAreas)) continue;
                if (NavMesh.CalculatePath(home, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) open++;
                if (open >= NeededSpots) return true;
                // Too few left to reach the count
                if (open + (11 - i) < NeededSpots) return false;
            }
            return false;
        }

        /// <summary>Nearest place in growing rings: flat, reachable, clear of rocks, bases and the other deposits.</summary>
        static bool FindPlace(MapData map, Vector3 home, int index, out Vector3 place)
        {
            Deposit deposit = map.Deposits[index];
            float nearestStart = float.MaxValue;
            foreach (Vector3 start in map.Starts) nearestStart = Mathf.Min(nearestStart, Flat(start - deposit.Position));
            float startDistance = Mathf.Min(30f, nearestStart - 2f);
            for (float radius = 4f; radius <= 60f; radius += 3f)
            {
                int steps = Mathf.Max(8, Mathf.RoundToInt(radius * 1.2f));
                for (int step = 0; step < steps; step++)
                {
                    float angle = step * Mathf.PI * 2f / steps;
                    Vector3 candidate = MapData.ClampToPlayArea(deposit.Position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius, 12f);
                    candidate = map.OnGround(candidate);
                    if (map.NormalAt(candidate.x, candidate.z).y < 0.95f || !Clear(map, index, candidate, startDistance)) continue;
                    if (!Reachable(home, candidate)) continue;
                    place = candidate;
                    return true;
                }
            }
            place = deposit.Position;
            return false;
        }

        static bool Clear(MapData map, int index, Vector3 candidate, float startDistance)
        {
            foreach (Vector3 start in map.Starts) if (Flat(start - candidate) < startDistance) return false;
            for (int i = 0; i < map.Deposits.Count; i++)
            {
                if (i != index && Flat(map.Deposits[i].Position - candidate) < 13f) return false;
            }
            foreach (Rock rock in map.Rocks) if (rock.Blocks && Flat(rock.Position - candidate) < 6f) return false;
            return true;
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
