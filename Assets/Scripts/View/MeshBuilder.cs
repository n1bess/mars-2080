using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>Surface of a part: colour plus smoothness, metal, glow and dust.</summary>
    public readonly struct Surface
    {
        public readonly Color Color;
        public readonly Vector4 Properties;

        public Surface(Color color, float smoothness = 0.25f, float metallic = 0f, float glow = 0f, float dust = 1f)
        {
            Color = color.linear;
            Properties = new Vector4(smoothness, metallic, glow, dust);
        }
    }

    /// <summary>Assembles stylised models from simple primitives.</summary>
    public sealed class MeshBuilder
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector4> surfaces = new List<Vector4>();
        readonly List<int> triangles = new List<int>();

        /// <summary>Is applied to all following shapes.</summary>
        public Matrix4x4 Matrix = Matrix4x4.identity;

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, surfaces);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        int AddVertex(Vector3 position, Vector3 normal, in Surface surface)
        {
            vertices.Add(Matrix.MultiplyPoint3x4(position));
            normals.Add(Matrix.MultiplyVector(normal).normalized);
            colors.Add(surface.Color);
            surfaces.Add(surface.Properties);
            return vertices.Count - 1;
        }

        /// <summary>Adds a triangle so that its front faces the normal.</summary>
        void AddFacing(int a, int b, int c)
        {
            Vector3 facing = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            bool flip = Vector3.Dot(facing, normals[a] + normals[b] + normals[c]) < 0f;
            triangles.Add(a);
            triangles.Add(flip ? c : b);
            triangles.Add(flip ? b : c);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, in Surface surface)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            if (Vector3.Dot(normal, outward) < 0f) normal = -normal;
            AddFacing(AddVertex(a, normal, surface), AddVertex(b, normal, surface), AddVertex(c, normal, surface));
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, in Surface surface)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            if (Vector3.Dot(normal, outward) < 0f) normal = -normal;
            int ia = AddVertex(a, normal, surface);
            int ib = AddVertex(b, normal, surface);
            int ic = AddVertex(c, normal, surface);
            int id = AddVertex(d, normal, surface);
            AddFacing(ia, ib, ic);
            AddFacing(ia, ic, id);
        }

        /// <summary>Box; the top can be tapered and shifted forward.</summary>
        public void Box(Vector3 center, Vector3 size, in Surface surface, float taperX = 1f, float taperZ = 1f, float topShiftZ = 0f)
        {
            Vector3 h = size * 0.5f;
            var bottom = new[]
            {
                center + new Vector3(-h.x, -h.y, -h.z), center + new Vector3(h.x, -h.y, -h.z),
                center + new Vector3(h.x, -h.y, h.z), center + new Vector3(-h.x, -h.y, h.z)
            };
            var top = new[]
            {
                center + new Vector3(-h.x * taperX, h.y, -h.z * taperZ + topShiftZ), center + new Vector3(h.x * taperX, h.y, -h.z * taperZ + topShiftZ),
                center + new Vector3(h.x * taperX, h.y, h.z * taperZ + topShiftZ), center + new Vector3(-h.x * taperX, h.y, h.z * taperZ + topShiftZ)
            };
            for (int i = 0; i < 4; i++)
            {
                int n = (i + 1) % 4;
                Vector3 outward = (bottom[i] + bottom[n] + top[i] + top[n]) * 0.25f - center;
                outward.y = 0f;
                Quad(bottom[i], bottom[n], top[n], top[i], outward, surface);
            }
            Quad(top[0], top[1], top[2], top[3], Vector3.up, surface);
            Quad(bottom[0], bottom[1], bottom[2], bottom[3], Vector3.down, surface);
        }

        /// <summary>Cylinder or truncated cone between two points.</summary>
        public void Cylinder(Vector3 from, Vector3 to, float radiusFrom, float radiusTo, int segments, in Surface surface, bool smooth = true)
        {
            Vector3 axis = (to - from).normalized;
            Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 other = Vector3.Cross(axis, side);
            float slope = (radiusFrom - radiusTo) / Mathf.Max(0.0001f, Vector3.Distance(from, to));

            Vector3 Direction(float index)
            {
                float angle = index / segments * Mathf.PI * 2f;
                return side * Mathf.Cos(angle) + other * Mathf.Sin(angle);
            }

            for (int i = 0; i < segments; i++)
            {
                Vector3 d0 = Direction(i);
                Vector3 d1 = Direction(i + 1);
                Vector3 flat = Direction(i + 0.5f);
                Vector3 n0 = ((smooth ? d0 : flat) + axis * slope).normalized;
                Vector3 n1 = ((smooth ? d1 : flat) + axis * slope).normalized;

                int a = AddVertex(from + d0 * radiusFrom, n0, surface);
                int b = AddVertex(from + d1 * radiusFrom, n1, surface);
                int c = AddVertex(to + d1 * radiusTo, n1, surface);
                int d = AddVertex(to + d0 * radiusTo, n0, surface);
                AddFacing(a, b, c);
                AddFacing(a, c, d);

                if (radiusFrom > 0.001f) Triangle(from, from + d0 * radiusFrom, from + d1 * radiusFrom, -axis, surface);
                if (radiusTo > 0.001f) Triangle(to, to + d0 * radiusTo, to + d1 * radiusTo, axis, surface);
            }
        }

        /// <summary>Sphere or dome; minLatitude 0 gives a hemisphere.</summary>
        public void Sphere(Vector3 center, Vector3 radii, int segments, int rings, in Surface surface, float minLatitude = -90f)
        {
            Vector3 Direction(int ring, int segment)
            {
                float latitude = Mathf.Lerp(minLatitude, 90f, (float)ring / rings) * Mathf.Deg2Rad;
                float longitude = (float)segment / segments * Mathf.PI * 2f;
                return new Vector3(Mathf.Cos(latitude) * Mathf.Cos(longitude), Mathf.Sin(latitude), Mathf.Cos(latitude) * Mathf.Sin(longitude));
            }

            int AddDirection(Vector3 d, in Surface s)
            {
                var normal = new Vector3(d.x / radii.x, d.y / radii.y, d.z / radii.z);
                return AddVertex(center + Vector3.Scale(d, radii), normal.normalized, s);
            }

            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = AddDirection(Direction(r, s), surface);
                    int b = AddDirection(Direction(r, s + 1), surface);
                    int c = AddDirection(Direction(r + 1, s + 1), surface);
                    int d = AddDirection(Direction(r + 1, s), surface);
                    AddFacing(a, b, c);
                    if (r < rings - 1) AddFacing(a, c, d);
                }
            }
        }

        /// <summary>Angular boulder.</summary>
        public void Boulder(int seed, Vector3 radii, Color dark, Color bright)
        {
            const int segments = 8;
            const int rings = 5;
            var random = new System.Random(seed);
            var points = new Vector3[rings + 1, segments];
            for (int r = 0; r <= rings; r++)
            {
                float latitude = Mathf.Lerp(-90f, 90f, (float)r / rings) * Mathf.Deg2Rad;
                float shared = 0.8f + (float)random.NextDouble() * 0.4f;
                for (int s = 0; s < segments; s++)
                {
                    float longitude = (s + (r % 2) * 0.5f) / segments * Mathf.PI * 2f;
                    float bump = r == 0 || r == rings ? shared : 0.72f + (float)random.NextDouble() * 0.5f;
                    var d = new Vector3(Mathf.Cos(latitude) * Mathf.Cos(longitude), Mathf.Sin(latitude), Mathf.Cos(latitude) * Mathf.Sin(longitude));
                    points[r, s] = Vector3.Scale(d * bump, radii);
                }
            }
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int n = (s + 1) % segments;
                    var surface = new Surface(Color.Lerp(dark, bright, (float)random.NextDouble()), 0.12f, 0f, 0f, 0.8f);
                    Vector3 a = points[r, s], b = points[r, n], c = points[r + 1, n], d = points[r + 1, s];
                    if (r > 0) Triangle(a, b, c, a + b + c, surface);
                    if (r < rings - 1) Triangle(a, c, d, a + c + d, surface);
                }
            }
        }

        /// <summary>Hexagonal crystal with a tip.</summary>
        public void Crystal(Vector3 root, Vector3 direction, float radius, float length, in Surface surface)
        {
            direction.Normalize();
            Vector3 shoulder = root + direction * length * 0.72f;
            Cylinder(root, shoulder, radius * 0.8f, radius, 6, surface, false);
            Cylinder(shoulder, root + direction * length, radius, 0f, 6, surface, false);
        }
    }
}
