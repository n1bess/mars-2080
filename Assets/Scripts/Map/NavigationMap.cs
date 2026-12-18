using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace MarsGame
{
    /// <summary>Builds the walkable mesh from terrain and obstacles at runtime.</summary>
    public sealed class NavigationMap : MonoBehaviour
    {
        const int NotWalkable = 1;

        readonly List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
        NavMeshDataInstance instance;

        public void AddTerrain(IEnumerable<Mesh> meshes)
        {
            foreach (Mesh mesh in meshes)
            {
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Mesh,
                    sourceObject = mesh,
                    transform = Matrix4x4.identity,
                    area = 0
                });
            }
        }

        public void AddObstacle(Vector3 center, Quaternion rotation, Vector3 size)
        {
            sources.Add(new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.ModifierBox,
                transform = Matrix4x4.TRS(center, rotation, Vector3.one),
                size = size,
                area = NotWalkable
            });
        }

        public void Build()
        {
            NavMeshBuildSettings settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = 0.8f;
            settings.agentHeight = 2f;
            settings.agentSlope = 32f;
            settings.agentClimb = 0.5f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.27f;
            settings.minRegionArea = 12f;

            var bounds = new Bounds(Vector3.zero, new Vector3(MapData.PlaySize, 120f, MapData.PlaySize));
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (instance.valid) instance.Remove();
            instance = NavMesh.AddNavMeshData(data);
        }

        public static bool AreConnected(Vector3 from, Vector3 to)
        {
            if (!TryFindGround(from, 12f, out Vector3 a) || !TryFindGround(to, 12f, out Vector3 b)) return false;
            var path = new NavMeshPath();
            return NavMesh.CalculatePath(a, b, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        public static bool TryFindGround(Vector3 position, float radius, out Vector3 result)
        {
            bool found = NavMesh.SamplePosition(position, out NavMeshHit hit, radius, NavMesh.AllAreas);
            result = found ? hit.position : position;
            return found;
        }

        void OnDestroy()
        {
            if (instance.valid) instance.Remove();
        }
    }
}
