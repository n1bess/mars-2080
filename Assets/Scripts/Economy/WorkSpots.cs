using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace MarsGame
{
    /// <summary>Work spots around a target, so workers do not crowd the same place.</summary>
    public sealed class WorkSpots
    {
        readonly List<Vector3> spots;
        readonly Dictionary<Worker, int> taken = new Dictionary<Worker, int>();

        WorkSpots(List<Vector3> positions) => spots = positions;

        public static WorkSpots Circle(Vector3 center, float radius, int count)
        {
            var positions = new List<Vector3>();
            for (int i = 0; i < count; i++) positions.Add(center + Quaternion.Euler(0f, i * 360f / count, 0f) * Vector3.forward * radius);
            return new WorkSpots(positions);
        }

        public static WorkSpots Around(Vector3 center, Quaternion rotation, Vector2 size, float distance, float spacing)
        {
            var positions = new List<Vector3>();
            Vector2 half = size * 0.5f;
            int columns = Mathf.Max(1, Mathf.FloorToInt(size.x / spacing));
            int rows = Mathf.Max(1, Mathf.FloorToInt(size.y / spacing));
            for (int i = 0; i < columns; i++)
            {
                float x = (i - (columns - 1) * 0.5f) * spacing;
                positions.Add(center + rotation * new Vector3(x, 0f, half.y + distance));
                positions.Add(center + rotation * new Vector3(x, 0f, -half.y - distance));
            }
            for (int i = 0; i < rows; i++)
            {
                float z = (i - (rows - 1) * 0.5f) * spacing;
                positions.Add(center + rotation * new Vector3(half.x + distance, 0f, z));
                positions.Add(center + rotation * new Vector3(-half.x - distance, 0f, z));
            }
            return new WorkSpots(positions);
        }

        /// <summary>Nearest reachable spot; if all are taken, one is shared.</summary>
        public Vector3 Reserve(Worker worker, Vector3 from)
        {
            taken.Remove(worker);
            int best = -1;
            float bestScore = float.MaxValue;
            Vector3 result = from;
            for (int i = 0; i < spots.Count; i++)
            {
                if (!NavMesh.SamplePosition(spots[i], out NavMeshHit hit, 2.5f, NavMesh.AllAreas)) continue;
                float score = Vector3.Distance(hit.position, from) + (taken.ContainsValue(i) ? 100f : 0f);
                if (score >= bestScore) continue;
                best = i;
                bestScore = score;
                result = hit.position;
            }
            if (best >= 0) taken[worker] = best;
            return result;
        }

        public void Release(Worker worker) => taken.Remove(worker);
    }
}
