using UnityEngine;

namespace MarsGame
{
    /// <summary>Always creates the same map from a seed.</summary>
    public static class MapGenerator
    {
        public const int RockVariants = 5;

        public static MapData Generate(int seed)
        {
            var map = new MapData(seed);
            var random = new System.Random(seed);

            // Two start positions in opposite corners; with three or four players all four corners,
            // the second one always opposite the first
            bool mirrored = random.Next(2) == 0;
            float distance = 82f * MapData.Scale;
            var first = new Vector2(-distance, mirrored ? distance : -distance);
            Vector2[] starts = MapData.FourCorners
                ? new[] { first, -first, Turn(first), -Turn(first) }
                : new[] { first, -first };

            BuildHeights(map, random, starts);
            SmoothHeights(map, 2);
            foreach (Vector2 start in starts) map.Starts.Add(map.OnGround(start.x, start.y));
            PlaceDeposits(map, random);
            PlaceRocks(map, random);
            // Own random sequence, so deposits and rocks stay exactly as on maps from earlier versions
            PlaceVents(map, new System.Random(seed ^ 0x5eed));
            return map;
        }

        static void BuildHeights(MapData map, System.Random random, Vector2[] starts)
        {
            Vector2 duneOffset = Offset(random);
            Vector2 mesaOffset = Offset(random);
            Vector2 detailOffset = Offset(random);
            Vector2 wallOffset = Offset(random);

            float area = MapData.Scale * MapData.Scale;
            float spread = 110f * MapData.Scale;
            var craters = new Vector3[Mathf.RoundToInt(9 * area)];
            for (int i = 0; i < craters.Length; i++)
            {
                craters[i] = new Vector3(Range(random, -spread, spread), Range(random, -spread, spread), Range(random, 7f, 15f));
            }
            float half = MapData.HalfPlaySize;

            for (int iz = 0; iz < MapData.Vertices; iz++)
            {
                for (int ix = 0; ix < MapData.Vertices; ix++)
                {
                    float x = ix - MapData.HalfCells;
                    float z = iz - MapData.HalfCells;

                    float height = Fbm(x * 0.014f, z * 0.014f, duneOffset, 3) * 6f;
                    height += (1f - Mathf.Abs(Fbm(x * 0.03f, z * 0.018f, detailOffset, 2) * 2f - 1f)) * 1.4f;

                    // Mesas with steep walls and an intermediate step
                    float mesa = Fbm(x * 0.017f, z * 0.017f, mesaOffset, 4);
                    float mesaHeight = Smooth(0.585f, 0.625f, mesa) * 5.5f + Smooth(0.655f, 0.69f, mesa) * 4.5f;

                    foreach (Vector3 crater in craters) height += CraterHeight(x, z, crater);

                    float startBlend = 1f;
                    foreach (Vector2 start in starts)
                    {
                        float d = Vector2.Distance(start, new Vector2(x, z));
                        startBlend = Mathf.Min(startBlend, Smooth(MapData.StartRadius, MapData.StartRadius + 18f, d));
                    }
                    height = Mathf.Lerp(3.2f, height + mesaHeight, startBlend);

                    // Canyon walls around the play area
                    float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
                    float wobble = Fbm(x * 0.035f, z * 0.035f, wallOffset, 3) * 14f;
                    height += Smooth(half - 14f, half - 7f, edge + wobble - 4f) * 7f;
                    height += Smooth(half - 4f, half + 6f, edge + wobble - 4f) * 8f;
                    height += Smooth(half + 2f, half + 62f, edge) * 10f * Fbm(x * 0.02f, z * 0.02f, duneOffset, 3);

                    map.Heights[iz * MapData.Vertices + ix] = height;
                }
            }
        }

        /// <summary>Smooths steps in the metre grid that would otherwise cast jagged shadows on cliffs.</summary>
        static void SmoothHeights(MapData map, int passes)
        {
            for (int pass = 0; pass < passes; pass++)
            {
                var source = (float[])map.Heights.Clone();
                float At(int ix, int iz) =>
                    source[Mathf.Clamp(iz, 0, MapData.Cells) * MapData.Vertices + Mathf.Clamp(ix, 0, MapData.Cells)];

                for (int iz = 0; iz < MapData.Vertices; iz++)
                {
                    for (int ix = 0; ix < MapData.Vertices; ix++)
                    {
                        float straight = At(ix - 1, iz) + At(ix + 1, iz) + At(ix, iz - 1) + At(ix, iz + 1);
                        float diagonal = At(ix - 1, iz - 1) + At(ix + 1, iz - 1) + At(ix - 1, iz + 1) + At(ix + 1, iz + 1);
                        map.Heights[iz * MapData.Vertices + ix] = At(ix, iz) * 0.25f + straight * 0.125f + diagonal * 0.0625f;
                    }
                }
            }
        }

        static float CraterHeight(
float x, float z, Vector3 crater)
        {
            float radius = crater.z;
            float t = Mathf.Sqrt((x - crater.x) * (x - crater.x) + (z - crater.y) * (z - crater.y)) / radius;
            if (t > 1.7f) return 0f;
            float depth = radius * 0.2f;
            float bowl = t < 1f ? (t * t - 1f) * depth : 0f;
            float rim = Mathf.Exp(-(t - 1f) * (t - 1f) * 14f) * depth * 0.45f;
            return bowl + rim;
        }

        const int CenterIce = 4000;
        // Silicon pays for research and the big units, so it is rare and lies in the contested middle (user, 16.12.2026)
        public const int SiliconSeam = 800;
        public const int SiliconField = 2600;
        public const float SiliconReach = 55f;

        static void PlaceDeposits(MapData map, System.Random random)
        {
            // Each base gets the same amount at the same distance, beside the headquarters
            float side = Range(random, 1.25f, 1.75f);
            for (int i = 0; i < map.Starts.Count; i++)
            {
                float forward = Mathf.Atan2(-map.Starts[i].z, -map.Starts[i].x);
                AddDeposit(map, ResourceKind.Ice, 3000, map.Starts[i], forward + side, 19f);
                AddDeposit(map, ResourceKind.Iron, 3500, map.Starts[i], forward - side, 19f);
                // Iron is common: a second field on the far side. Silicon is rare: only a small seam behind the base
                AddDeposit(map, ResourceKind.Iron, 2500, map.Starts[i], forward + Mathf.PI - side * 0.9f, 30f);
                AddDeposit(map, ResourceKind.Silicon, SiliconSeam, map.Starts[i], forward + Mathf.PI, 26f);
            }

            // A large ice field in the middle, the same distance from both bases: one of the five ice fields to hold
            Vector3 across = Vector3.Cross(map.Starts[1] - map.Starts[0], Vector3.up).normalized;
            for (int step = 0; step <= 40; step++)
            {
                Vector3 middle = across * ((step % 2 == 0 ? 1f : -1f) * (step + 1) / 2 * 2f);
                if (step < 40 && !IsFree(map, middle, 40f, 20f)) continue;
                map.Deposits.Add(new Deposit(ResourceKind.Ice, map.OnGround(middle), CenterIce));
                break;
            }

            // More ice around the middle, mirrored so both sides walk the same way. With four corners instead
            // one field between each pair of neighbours: nine ice fields in all (stage 9)
            if (MapData.FourCorners) PlaceNeighbourIce(map);
            int ring = 0;
            int rings = MapData.FourCorners ? (MapData.Plenty ? 1 : 0) : (MapData.Large ? 3 : 2) + (MapData.Plenty ? 1 : 0);
            for (int attempt = 0; attempt < 900 && ring < rings; attempt++)
            {
                float angle = Range(random, 0f, Mathf.PI * 2f), radius = Range(random, 22f, 52f * MapData.Scale);
                var position = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                if (!OrbitFree(map, position, 50f, 22f)) continue;
                AddOrbit(map, ResourceKind.Ice, position, 2800);
                ring++;
            }

            // Contested deposits mirrored in pairs in open terrain. Fewer again after the second feedback round,
            // which had too many; iron common, silicon rare but rich and only in the middle (user, 16.12.2026)
            ResourceKind[] pattern =
            {
                ResourceKind.Silicon, ResourceKind.Iron, ResourceKind.Ice, ResourceKind.Iron, ResourceKind.Silicon,
                ResourceKind.Iron, ResourceKind.Iron
            };
            // Four corners: no contested ice besides the nine fields, and each kind comes four times
            if (MapData.FourCorners) pattern = new[] { ResourceKind.Silicon, ResourceKind.Iron, ResourceKind.Iron, ResourceKind.Silicon, ResourceKind.Iron };
            // Plenty of resources: twice the contested pairs, each half as rich again
            float size = MapData.FourCorners ? 1.6f : MapData.Large ? 2f : 1f;
            var kinds = new ResourceKind[Mathf.RoundToInt(pattern.Length * size * (MapData.Plenty ? 2f : 1f))];
            float richness = MapData.Plenty ? 1.5f : 1f;
            float siliconReach = SiliconReach * MapData.Scale * (MapData.Plenty ? 1.35f : 1f);
            for (int i = 0; i < kinds.Length; i++) kinds[i] = pattern[i % pattern.Length];
            float reach = 95f * MapData.Scale;
            int placed = 0;
            for (int attempt = 0; attempt < 5000 && placed < kinds.Length; attempt++)
            {
                var position = new Vector3(Range(random, -reach, reach), 0f, Range(random, -reach, reach));
                bool silicon = kinds[placed] == ResourceKind.Silicon;
                if (silicon && attempt < 3600 && position.magnitude > siliconReach) continue;
                float spacing = attempt < 900 ? 24f : attempt < 3000 ? 17f : 13f;
                if (position.magnitude < 14f || !OrbitFree(map, position, 34f, spacing)) continue;
                int amount = Mathf.RoundToInt((silicon ? SiliconField : 3200) * richness);
                AddOrbit(map, kinds[placed], position, amount);
                placed++;
            }
        }

        /// <summary>A quarter turn around the map centre.</summary>
        static Vector2 Turn(Vector2 point) => new Vector2(-point.y, point.x);

        static Vector3 Turn(Vector3 point) => new Vector3(-point.z, point.y, point.x);

        /// <summary>The same place for every side: mirrored through the centre, or turned by quarters with four corners.</summary>
        static Vector3[] Orbit(Vector3 position) => MapData.FourCorners
            ? new[] { position, Turn(position), -position, -Turn(position) }
            : new[] { position, -position };

        static bool OrbitFree(MapData map, Vector3 position, float startDistance, float depositDistance)
        {
            foreach (Vector3 point in Orbit(position))
            {
                if (!IsFree(map, point, startDistance, depositDistance)) return false;
            }
            // The copies must not crowd each other near the centre
            return !MapData.FourCorners || position.magnitude * 1.41f >= depositDistance;
        }

        static void AddOrbit(MapData map, ResourceKind kind, Vector3 position, int amount)
        {
            foreach (Vector3 point in Orbit(position)) map.Deposits.Add(new Deposit(kind, map.OnGround(point), amount));
        }

        /// <summary>Four corners: an ice field between each pair of neighbours, the same distance from both.</summary>
        static void PlaceNeighbourIce(MapData map)
        {
            Vector3 between = (map.Starts[0] + map.Starts[2]) * 0.5f;
            between.y = 0f;
            for (int step = 0; step <= 30; step++)
            {
                // Walk from the middle between the two bases towards the map centre until the ground is free
                Vector3 position = between * (1f - step * 0.02f);
                if (step < 30 && !OrbitFree(map, position, 44f, 22f)) continue;
                AddOrbit(map, ResourceKind.Ice, position, 2800);
                return;
            }
        }

        static float DistanceToStart(MapData map, Vector3 position)
        {
            float distance = float.MaxValue;
            foreach (Vector3 start in map.Starts) distance = Mathf.Min(distance, FlatDistance(start, position));
            return distance;
        }

        static void AddDeposit(MapData map, ResourceKind kind, int amount, Vector3 center, float angle, float distance)
        {
            // Out-of-reach spots are moved later, once the navigation mesh stands (DepositReach)
            Vector3 position = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            map.Deposits.Add(new Deposit(kind, map.OnGround(position), amount));
        }

        static void PlaceRocks(MapData map, System.Random random)
        {
            float edge = MapData.HalfPlaySize - 10f;
            int count = Mathf.RoundToInt(2600 * MapData.Scale * MapData.Scale);
            for (int i = 0; i < count; i++)
            {
                float x = Range(random, -edge, edge);
                float z = Range(random, -edge, edge);
                bool large = i % 11 == 0;
                float scale = large ? Range(random, 1.5f, 3.4f) : Mathf.Pow(Range(random, 0.35f, 1f), 2f) * 1.1f;
                var position = new Vector3(x, 0f, z);
                if (!IsFree(map, position, large ? 30f : 26f, large ? 8f : 4.5f)) continue;

                // Rocks gather in fields and at the foot of slopes
                float field = Mathf.PerlinNoise(x * 0.05f + 300f, z * 0.05f + 300f);
                if (field < (large ? 0.58f : 0.46f)) continue;

                Vector3 normal = map.NormalAt(x, z);
                Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, Range(random, 0f, 360f), 0f);
                Vector3 ground = map.OnGround(x, z) - normal * scale * 0.22f;
                map.Rocks.Add(new Rock(ground, rotation, scale, random.Next(RockVariants)));
            }
        }

        /// <summary>Three mirrored pairs of steam vents on flat, open ground between the bases.</summary>
        static void PlaceVents(MapData map, System.Random random)
        {
            int pairs = 0;
            int wanted = MapData.FourCorners ? 3 : MapData.Large ? 5 : 3;
            float spread = 100f * MapData.Scale;
            for (int attempt = 0; attempt < 1500 && pairs < wanted; attempt++)
            {
                var position = new Vector3(Range(random, -spread, spread), 0f, Range(random, -spread, spread));
                if (position.magnitude < 20f) continue;
                Vector3[] orbit = Orbit(position);
                if (!System.Array.TrueForAll(orbit, point => VentFits(map, point)) || (MapData.FourCorners && position.magnitude < 40f)) continue;
                foreach (Vector3 point in orbit) map.Vents.Add(map.OnGround(point));
                pairs++;
            }
            // Small rocks make way for the vents
            map.Rocks.RemoveAll(rock => map.Vents.Exists(vent => FlatDistance(vent, rock.Position) < 7f));
        }

        static bool VentFits(MapData map, Vector3 position)
        {
            if (!IsFree(map, position, 40f, 16f)) return false;
            foreach (Vector3 vent in map.Vents)
            {
                if (FlatDistance(vent, position) < 45f) return false;
            }
            foreach (Rock rock in map.Rocks)
            {
                if (rock.Blocks && FlatDistance(rock.Position, position) < 9f) return false;
            }
            // Flat enough for the plant on all sides
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                Vector3 probe = position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 6f;
                if (map.NormalAt(probe.x, probe.z).y < 0.95f) return false;
            }
            return true;
        }

        static bool IsFree(MapData map, Vector3 position, float startDistance, float depositDistance)
        {
            if (map.NormalAt(position.x, position.z).y < 0.95f) return false;
            foreach (Vector3 start in map.Starts)
            {
                if (FlatDistance(start, position) < startDistance) return false;
            }
            foreach (Deposit deposit in map.Deposits)
            {
                if (FlatDistance(deposit.Position, position) < depositDistance) return false;
            }
            return true;
        }

        static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        static Vector2 Offset(System.Random random) => new Vector2(Range(random, 100f, 5000f), Range(random, 100f, 5000f));

        static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

        static float Smooth(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        static float Fbm(float x, float z, Vector2 offset, int octaves)
        {
            float sum = 0f;
            float total = 0f;
            float amplitude = 1f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Mathf.PerlinNoise(x + offset.x, z + offset.y) * amplitude;
                total += amplitude;
                amplitude *= 0.5f;
                x = x * 2.03f + 31.7f;
                z = z * 2.03f + 11.3f;
            }
            return sum / total;
        }
    }
}
