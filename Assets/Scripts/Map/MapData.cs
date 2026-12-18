using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    public readonly struct Deposit
    {
        public readonly ResourceKind Kind;
        public readonly Vector3 Position;
        public readonly int Amount;

        public Deposit(ResourceKind kind, Vector3 position, int amount)
        {
            Kind = kind;
            Position = position;
            Amount = amount;
        }
    }

    public readonly struct Rock
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly float Scale;
        public readonly int Variant;

        /// <summary>Large rocks block the way, small ones are only decoration.</summary>
        public bool Blocks => Scale > 0.6f;

        /// <summary>Boulders stay in the way of buildings; smaller stones are cleared away when one is placed.</summary>
        public bool Boulder => Scale > 1.4f;

        public Rock(Vector3 position, Quaternion rotation, float scale, int variant)
        {
            Position = position;
            Rotation = rotation;
            Scale = scale;
            Variant = variant;
        }
    }

    /// <summary>
    /// Pure map data without Unity objects. The origin lies in the map centre,
    /// one height value per metre. Outside the play area follows a border of rock walls.
    /// </summary>
    public sealed class MapData
    {
        // Edge length of the play area in metres: small (the original valley) or large (about 2.4 times the area)
        public const int SmallSize = 256;
        public const int LargeSize = 400;
        // Play area plus margins must split into whole terrain chunks of 48 m (TerrainView): 592 + 128 = 15 × 48
        public const int HugeSize = 592;
        public const int Margin = 64;

        /// <summary>Chosen before a map is generated, see SetSize.</summary>
        public static int PlaySize { get; private set; } = SmallSize;
        public static int Cells => PlaySize + 2 * Margin;
        public static int Vertices => Cells + 1;
        public static float HalfPlaySize => PlaySize * 0.5f;
        public static float HalfCells => Cells * 0.5f;

        /// <summary>Edge length compared to the small map: 1, about 1.56 or about 2.31.</summary>
        public static float Scale => PlaySize / (float)SmallSize;

        /// <summary>The large map or the huge one.</summary>
        public static bool Large => PlaySize >= LargeSize;

        /// <summary>The huge map for five to eight players (stage 10).</summary>
        public static bool Huge => PlaySize == HugeSize;

        public static void SetSize(bool large, bool huge = false) => PlaySize = huge ? HugeSize : large ? LargeSize : SmallSize;

        /// <summary>
        /// How many times the map repeats around its centre: 2 (mirrored, two players), 4 (starts in the four corners,
        /// three or four players, stage 9) or 8 (starts in a ring, five to eight players, stage 10). Every deposit
        /// comes that many times, turned by the same angle; an unused start stays free for anyone to settle.
        /// </summary>
        public static int Sides { get; private set; } = 2;

        /// <summary>The players taking part; with a ring of eight it decides which starts they get.</summary>
        public static int Players { get; private set; } = 2;

        public static void SetPlayers(int players)
        {
            Players = players;
            Sides = players >= 5 ? 8 : players >= 3 ? 4 : 2;
        }

        /// <summary>A ring of eight starts for five to eight players (stage 10).</summary>
        public static bool Ring => Sides == 8;

        /// <summary>Three or more players: the map repeats four or eight times around its centre.</summary>
        public static bool FourCorners => Sides >= 4;

        /// <summary>Plenty of resources, chosen before a map is generated (MatchSettings.PlentyResources).</summary>
        public static bool Plenty { get; private set; }
        public static void SetResources(bool plenty) => Plenty = plenty;
        public const float StartRadius = 24f;

        public readonly int Seed;
        public readonly float[] Heights = new float[Vertices * Vertices];
        public readonly List<Vector3> Starts = new List<Vector3>();
        public readonly List<Deposit> Deposits = new List<Deposit>();
        public readonly List<Rock> Rocks = new List<Rock>();

        /// <summary>Steam vents, the only places for a Geothermal Plant.</summary>
        public readonly List<Vector3> Vents = new List<Vector3>();

        public MapData(int seed) => Seed = seed;

        public float VertexHeight(int ix, int iz)
        {
            ix = Mathf.Clamp(ix, 0, Cells);
            iz = Mathf.Clamp(iz, 0, Cells);
            return Heights[iz * Vertices + ix];
        }

        /// <summary>Terrain height, matching the triangles of the visible mesh.</summary>
        public float HeightAt(float x, float z)
        {
            float gx = Mathf.Clamp(x + HalfCells, 0f, Cells - 0.001f);
            float gz = Mathf.Clamp(z + HalfCells, 0f, Cells - 0.001f);
            int ix = (int)gx;
            int iz = (int)gz;
            float fx = gx - ix;
            float fz = gz - iz;

            float h00 = VertexHeight(ix, iz);
            float h10 = VertexHeight(ix + 1, iz);
            float h01 = VertexHeight(ix, iz + 1);
            float h11 = VertexHeight(ix + 1, iz + 1);

            // The cell is split along the diagonal 10-01
            return fx + fz <= 1f
                ? h00 + (h10 - h00) * fx + (h01 - h00) * fz
                : h11 + (h01 - h11) * (1f - fx) + (h10 - h11) * (1f - fz);
        }

        public Vector3 NormalAt(float x, float z)
        {
            const float d = 1f;
            float dx = HeightAt(x + d, z) - HeightAt(x - d, z);
            float dz = HeightAt(x, z + d) - HeightAt(x, z - d);
            return new Vector3(-dx, 2f * d, -dz).normalized;
        }

        public Vector3 OnGround(float x, float z) => new Vector3(x, HeightAt(x, z), z);

        public Vector3 OnGround(Vector3 position) => OnGround(position.x, position.z);

        public static Vector3 ClampToPlayArea(Vector3 position, float inset = 0f)
        {
            float limit = HalfPlaySize - inset;
            position.x = Mathf.Clamp(position.x, -limit, limit);
            position.z = Mathf.Clamp(position.z, -limit, limit);
            return position;
        }

        /// <summary>Intersection of a ray with the terrain, without physics collision.</summary>
        public bool Raycast(Ray ray, out Vector3 hit, float maxDistance = 600f)
        {
            const float step = 0.75f;
            float previous = 0f;
            for (float t = 0f; t < maxDistance; t += step)
            {
                Vector3 p = ray.GetPoint(t);
                if (p.y <= HeightAt(p.x, p.z))
                {
                    float low = previous;
                    float high = t;
                    for (int i = 0; i < 12; i++)
                    {
                        float middle = (low + high) * 0.5f;
                        Vector3 m = ray.GetPoint(middle);
                        if (m.y <= HeightAt(m.x, m.z)) high = middle;
                        else low = middle;
                    }
                    hit = ray.GetPoint(high);
                    return Mathf.Abs(hit.x) < HalfCells && Mathf.Abs(hit.z) < HalfCells;
                }
                previous = t;
            }
            hit = default;
            return false;
        }
    }
}
