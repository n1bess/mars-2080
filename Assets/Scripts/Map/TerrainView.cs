using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>Visible terrain, split into tiles so only what is visible gets drawn.</summary>
    public static class TerrainView
    {
        const int ChunkCells = 48;
        static int ChunksPerSide => MapData.Cells / ChunkCells;

        public static List<Mesh> Build(MapData map, Material material, Transform parent)
        {
            Color[] colors = BuildColors(map);
            int[] triangles = BuildTriangles();
            var meshes = new List<Mesh>();

            for (int cz = 0; cz < ChunksPerSide; cz++)
            {
                for (int cx = 0; cx < ChunksPerSide; cx++)
                {
                    Mesh mesh = BuildChunk(map, colors, triangles, cx * ChunkCells, cz * ChunkCells);
                    meshes.Add(mesh);

                    var chunk = new GameObject($"Terrain {cx}/{cz}", typeof(MeshFilter), typeof(MeshRenderer));
                    chunk.transform.SetParent(parent, false);
                    chunk.GetComponent<MeshFilter>().sharedMesh = mesh;
                    chunk.GetComponent<MeshRenderer>().sharedMaterial = material;
                }
            }
            return meshes;
        }

        static Mesh BuildChunk(MapData map, Color[] colors, int[] triangles, int startX, int startZ)
        {
            const int side = ChunkCells + 1;
            var vertices = new Vector3[side * side];
            var normals = new Vector3[side * side];
            var chunkColors = new Color[side * side];

            for (int z = 0; z < side; z++)
            {
                for (int x = 0; x < side; x++)
                {
                    int ix = startX + x;
                    int iz = startZ + z;
                    int i = z * side + x;
                    vertices[i] = new Vector3(ix - MapData.HalfCells, map.VertexHeight(ix, iz), iz - MapData.HalfCells);
                    normals[i] = new Vector3(
                        map.VertexHeight(ix - 1, iz) - map.VertexHeight(ix + 1, iz),
                        2f,
                        map.VertexHeight(ix, iz - 1) - map.VertexHeight(ix, iz + 1)).normalized;
                    chunkColors[i] = colors[iz * MapData.Vertices + ix];
                }
            }

            var mesh = new Mesh { name = $"Terrain {startX}/{startZ}" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.colors = chunkColors;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        static int[] BuildTriangles()
        {
            const int side = ChunkCells + 1;
            var triangles = new int[ChunkCells * ChunkCells * 6];
            int t = 0;
            for (int z = 0; z < ChunkCells; z++)
            {
                for (int x = 0; x < ChunkCells; x++)
                {
                    int i = z * side + x;
                    triangles[t++] = i;
                    triangles[t++] = i + side;
                    triangles[t++] = i + 1;
                    triangles[t++] = i + 1;
                    triangles[t++] = i + side;
                    triangles[t++] = i + side + 1;
                }
            }
            return triangles;
        }

        /// <summary>Red: shading in hollows, green: frost, blue: paved ground.</summary>
        static Color[] BuildColors(MapData map)
        {
            var colors = new Color[MapData.Vertices * MapData.Vertices];
            for (int iz = 0; iz < MapData.Vertices; iz++)
            {
                for (int ix = 0; ix < MapData.Vertices; ix++)
                {
                    float around = 0f;
                    for (int k = 0; k < 8; k++)
                    {
                        float angle = k * Mathf.PI * 0.25f;
                        float radius = k % 2 == 0 ? 3f : 6f;
                        around += map.VertexHeight(ix + Mathf.RoundToInt(Mathf.Cos(angle) * radius), iz + Mathf.RoundToInt(Mathf.Sin(angle) * radius));
                    }
                    float sunken = around / 8f - map.VertexHeight(ix, iz);
                    float light = Mathf.Clamp01(1f - Mathf.Max(0f, sunken) * 0.3f);

                    var here = new Vector2(ix - MapData.HalfCells, iz - MapData.HalfCells);
                    float frost = 0f;
                    foreach (Deposit deposit in map.Deposits)
                    {
                        if (deposit.Kind != ResourceKind.Ice) continue;
                        float d = Vector2.Distance(here, new Vector2(deposit.Position.x, deposit.Position.z));
                        frost = Mathf.Max(frost, Mathf.Clamp01(1.15f - d / 7.5f));
                    }
                    float pad = 0f;
                    foreach (Vector3 start in map.Starts)
                    {
                        float d = Vector2.Distance(here, new Vector2(start.x, start.z));
                        pad = Mathf.Max(pad, Mathf.Clamp01(1.35f - d / 15f));
                    }
                    colors[iz * MapData.Vertices + ix] = new Color(light, frost, pad, 1f);
                }
            }
            return colors;
        }
    }
}
