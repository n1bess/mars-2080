using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    public enum PartKind { Body, LeftLeg, RightLeg, LeftArm, RightArm }

    public readonly struct ModelPart
    {
        public readonly PartKind Kind;
        public readonly Mesh Mesh;
        public readonly Vector3 Pivot;

        public ModelPart(PartKind kind, Mesh mesh, Vector3 pivot)
        {
            Kind = kind;
            Mesh = mesh;
            Pivot = pivot;
        }
    }

    /// <summary>
    /// All models of the game. The front is +Z, the origin lies on the ground.
    /// Figures are larger than to scale so they can be recognised from above.
    /// </summary>
    public static class ModelLibrary
    {
        static readonly Color SuitGrey = new Color(0.56f, 0.58f, 0.6f);
        static readonly Color DarkMetal = new Color(0.17f, 0.18f, 0.2f);
        static readonly Color HullWhite = new Color(0.8f, 0.78f, 0.74f);
        static readonly Color Gold = new Color(0.95f, 0.6f, 0.16f);
        static readonly Color CyanLight = new Color(0.25f, 0.85f, 1f);

        static readonly Dictionary<(UnitKind, Color), List<ModelPart>> cache = new Dictionary<(UnitKind, Color), List<ModelPart>>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => cache.Clear();

        public static List<ModelPart> Unit(UnitKind kind, Color team)
        {
            if (cache.TryGetValue((kind, team), out List<ModelPart> parts)) return parts;
            parts = Humanoid(team, SuitGrey, kind == UnitKind.Rifleman);
            cache[(kind, team)] = parts;
            return parts;
        }

        static List<ModelPart> Humanoid(Color team, Color suitColor, bool soldier)
        {
            var suit = new Surface(suitColor, 0.25f, 0f, 0f, 0.55f);
            var teamSurface = new Surface(team, 0.35f, 0f, 0f, 0.5f);
            var dark = new Surface(DarkMetal, 0.35f, 0.3f, 0f, 0.6f);
            var visor = soldier ? new Surface(CyanLight, 0.9f, 0f, 1.1f, 0f) : new Surface(Gold, 0.92f, 0.65f, 0.12f, 0f);

            var body = new MeshBuilder();
            body.Box(new Vector3(0f, 1.2f, 0f), new Vector3(0.62f, 0.3f, 0.42f), dark);
            body.Box(new Vector3(0f, 1.62f, 0f), new Vector3(0.66f, 0.62f, 0.46f), suit, 1.2f, 1.05f);
            body.Box(new Vector3(0f, 1.7f, 0.25f), new Vector3(0.42f, 0.3f, 0.1f), teamSurface, 0.9f);
            body.Sphere(new Vector3(0f, 2.22f, 0.02f), new Vector3(0.33f, 0.34f, 0.34f), 14, 9, suit);
            body.Sphere(new Vector3(0f, 2.23f, 0.12f), new Vector3(0.26f, 0.22f, 0.28f), 12, 8, visor);
            body.Box(new Vector3(0f, 2.5f, -0.04f), new Vector3(0.15f, 0.16f, 0.52f), teamSurface, 0.8f, 0.6f);
            body.Box(new Vector3(0f, 1.62f, -0.36f), new Vector3(0.56f, 0.72f, 0.3f), soldier ? dark : suit, 0.85f, 0.8f);
            if (soldier)
            {
                body.Box(new Vector3(-0.47f, 1.88f, 0f), new Vector3(0.32f, 0.22f, 0.42f), teamSurface, 0.7f, 0.8f);
                body.Box(new Vector3(0.47f, 1.88f, 0f), new Vector3(0.32f, 0.22f, 0.42f), teamSurface, 0.7f, 0.8f);
            }
            else
            {
                body.Cylinder(new Vector3(-0.15f, 1.3f, -0.56f), new Vector3(-0.15f, 1.95f, -0.56f), 0.1f, 0.1f, 8, teamSurface);
                body.Cylinder(new Vector3(0.15f, 1.3f, -0.56f), new Vector3(0.15f, 1.95f, -0.56f), 0.1f, 0.1f, 8, teamSurface);
                body.Cylinder(new Vector3(0.24f, 1.95f, -0.36f), new Vector3(0.24f, 2.75f, -0.4f), 0.02f, 0.015f, 5, dark);
            }

            Mesh leg = Limb(suit, dark, 1.1f, 0.15f, 0.13f, true);
            var parts = new List<ModelPart>
            {
                new ModelPart(PartKind.Body, body.ToMesh("Body"), Vector3.zero),
                new ModelPart(PartKind.LeftLeg, leg, new Vector3(-0.19f, 1.1f, 0f)),
                new ModelPart(PartKind.RightLeg, leg, new Vector3(0.19f, 1.1f, 0f))
            };

            if (soldier)
            {
                // Both arms hold the rifle and therefore belong firmly to the torso
                var arms = new MeshBuilder();
                arms.Cylinder(new Vector3(-0.46f, 1.8f, 0f), new Vector3(-0.36f, 1.42f, 0.3f), 0.13f, 0.11f, 8, suit);
                arms.Cylinder(new Vector3(-0.36f, 1.42f, 0.3f), new Vector3(0.02f, 1.5f, 0.66f), 0.11f, 0.09f, 8, suit);
                arms.Cylinder(new Vector3(0.46f, 1.8f, 0f), new Vector3(0.44f, 1.36f, 0.12f), 0.13f, 0.11f, 8, suit);
                arms.Cylinder(new Vector3(0.44f, 1.36f, 0.12f), new Vector3(0.22f, 1.48f, 0.42f), 0.11f, 0.09f, 8, suit);
                arms.Box(new Vector3(0.16f, 1.54f, 0.5f), new Vector3(0.13f, 0.2f, 0.85f), dark);
                arms.Cylinder(new Vector3(0.16f, 1.57f, 0.9f), new Vector3(0.16f, 1.57f, 1.35f), 0.04f, 0.035f, 6, dark);
                arms.Box(new Vector3(0.16f, 1.67f, 0.48f), new Vector3(0.06f, 0.08f, 0.3f), new Surface(CyanLight, 0.6f, 0f, 1.4f, 0f));
                parts.Add(new ModelPart(PartKind.Body, arms.ToMesh("Rifle"), Vector3.zero));
            }
            else
            {
                Mesh arm = Limb(suit, dark, 0.85f, 0.13f, 0.11f, false);
                parts.Add(new ModelPart(PartKind.LeftArm, arm, new Vector3(-0.5f, 1.85f, 0f)));
                parts.Add(new ModelPart(PartKind.RightArm, arm, new Vector3(0.5f, 1.85f, 0f)));
            }
            return parts;
        }

        static Mesh Limb(in Surface suit, in Surface dark, float length, float radiusTop, float radiusBottom, bool boot)
        {
            var limb = new MeshBuilder();
            limb.Cylinder(Vector3.zero, new Vector3(0f, -length * 0.82f, 0f), radiusTop, radiusBottom, 8, suit);
            if (boot) limb.Box(new Vector3(0f, -length + 0.11f, 0.06f), new Vector3(0.27f, 0.22f, 0.44f), dark, 0.85f, 0.75f, -0.03f);
            else limb.Sphere(new Vector3(0f, -length * 0.88f, 0f), Vector3.one * 0.13f, 8, 6, dark);
            return limb.ToMesh(boot ? "Leg" : "Arm");
        }

        public static Mesh Rock(int variant)
        {
            var random = new System.Random(variant * 7919 + 13);
            var radii = new Vector3(0.85f + (float)random.NextDouble() * 0.4f, 0.6f + (float)random.NextDouble() * 0.35f, 0.85f + (float)random.NextDouble() * 0.4f);
            var b = new MeshBuilder();
            b.Boulder(variant + 101, radii, new Color(0.34f, 0.17f, 0.11f), new Color(0.52f, 0.28f, 0.18f));
            return b.ToMesh($"Rock {variant}");
        }

        /// <summary>Flat ring with radius 1 for selection and target markers.</summary>
        public static Mesh Ring(float innerRadius)
        {
            const int segments = 40;
            var vertices = new Vector3[(segments + 1) * 2];
            var colors = new Color[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float angle = (float)i / segments * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                vertices[i * 2] = d * innerRadius;
                vertices[i * 2 + 1] = d;
                colors[i * 2] = colors[i * 2 + 1] = Color.white;
                if (i == segments) continue;
                int t = i * 6;
                triangles[t] = i * 2;
                triangles[t + 1] = i * 2 + 2;
                triangles[t + 2] = i * 2 + 1;
                triangles[t + 3] = i * 2 + 1;
                triangles[t + 4] = i * 2 + 2;
                triangles[t + 5] = i * 2 + 3;
            }
            var mesh = new Mesh { name = "Ring", vertices = vertices, colors = colors, uv = uvs, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
