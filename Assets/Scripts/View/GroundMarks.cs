using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace MarsGame
{
    /// <summary>Tyre tracks and footprints in a single mesh; the oldest are overwritten.</summary>
    public sealed class GroundMarks : MonoBehaviour
    {
        const int Capacity = 8000;

        [StructLayout(LayoutKind.Sequential)]
        struct MarkVertex
        {
            public Vector3 Position;
            public Vector4 Mark;
        }

        readonly MarkVertex[] vertices = new MarkVertex[Capacity * 4];
        MapData map;
        Mesh mesh;
        int next;
        int firstDirty = int.MaxValue;
        int lastDirty = -1;

        public void Initialize(MapData mapData, Material material)
        {
            map = mapData;
            mesh = new Mesh { name = "Tracks" };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(vertices.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4));
            mesh.SetVertexBufferData(vertices, 0, 0, vertices.Length);

            var indices = new int[Capacity * 6];
            for (int i = 0; i < Capacity; i++)
            {
                int v = i * 4;
                int n = i * 6;
                indices[n] = v;
                indices[n + 1] = indices[n + 3] = v + 2;
                indices[n + 2] = indices[n + 5] = v + 1;
                indices[n + 4] = v + 3;
            }
            mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt32);
            mesh.SetIndexBufferData(indices, 0, 0, indices.Length);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices.Length), MeshUpdateFlags.DontRecalculateBounds);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(2000f, 400f, 2000f));

            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var view = gameObject.AddComponent<MeshRenderer>();
            view.sharedMaterial = material;
            view.shadowCastingMode = ShadowCastingMode.Off;
        }

        void OnDestroy() => Destroy(mesh);

        /// <summary>A piece of tyre track between two wheel positions; distance keeps the tread continuous.</summary>
        public void Track(Vector3 from, Vector3 to, Vector3 fromSide, Vector3 toSide, float distance, float length) =>
            Add(from - fromSide, from + fromSide, to - toSide, to + toSide, distance, distance + length, 0f);

        public void Footprint(Vector3 position, Vector3 forward, float width, float length)
        {
            Vector3 f = forward * length;
            Vector3 r = Vector3.Cross(Vector3.up, forward) * width;
            Add(position - f - r, position - f + r, position + f - r, position + f + r, -1f, 1f, 1f);
        }

        void Add(Vector3 backLeft, Vector3 backRight, Vector3 frontLeft, Vector3 frontRight, float v0, float v1, float kind)
        {
            int i = next * 4;
            vertices[i] = Vertex(backLeft, -1f, v0, kind);
            vertices[i + 1] = Vertex(backRight, 1f, v0, kind);
            vertices[i + 2] = Vertex(frontLeft, -1f, v1, kind);
            vertices[i + 3] = Vertex(frontRight, 1f, v1, kind);
            firstDirty = Mathf.Min(firstDirty, i);
            lastDirty = Mathf.Max(lastDirty, i + 3);
            next = (next + 1) % Capacity;
        }

        MarkVertex Vertex(Vector3 position, float u, float v, float kind) => new MarkVertex
        {
            Position = map.OnGround(position) + Vector3.up * 0.03f,
            Mark = new Vector4(u, v, Time.timeSinceLevelLoad, kind)
        };

        void LateUpdate()
        {
            if (lastDirty < 0) return;
            mesh.SetVertexBufferData(vertices, firstDirty, firstDirty, lastDirty - firstDirty + 1, 0, MeshUpdateFlags.DontRecalculateBounds);
            firstDirty = int.MaxValue;
            lastDirty = -1;
        }
    }
}
