using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>Sets up the rocks and registers them as obstacles.</summary>
    public static class Scenery
    {
        const int RockCellsPerSide = 8;

        // The merged rock meshes of the current map, so stones under a new building can be taken away
        static Mesh[] variants;
        static readonly Dictionary<int, MeshFilter> cellViews = new Dictionary<int, MeshFilter>();

        public static void Build(MapData map, GameAssets assets, NavigationMap navigation, Transform parent) => BuildRocks(map, assets, navigation, parent);

        public static Quaternion FacingCenter(Vector3 position) =>
            Quaternion.LookRotation(new Vector3(-position.x, 0f, -position.z).normalized);

        /// <summary>Merges rocks per area into one mesh each, which saves draw calls.</summary>
        static void BuildRocks(MapData map, GameAssets assets, NavigationMap navigation, Transform parent)
        {
            if (variants != null) foreach (Mesh variant in variants) if (variant != null) Object.Destroy(variant);
            variants = new Mesh[MapGenerator.RockVariants];
            for (int i = 0; i < variants.Length; i++) variants[i] = ModelLibrary.Rock(i);
            cellViews.Clear();

            var keys = new HashSet<int>();
            foreach (Rock rock in map.Rocks)
            {
                keys.Add(Key(rock.Position));
                if (rock.Blocks) navigation.AddObstacle(rock.Position, rock.Rotation, new Vector3(1.9f, 4f, 1.9f) * rock.Scale);
            }
            foreach (int key in keys)
            {
                var instance = new GameObject("Rocks", typeof(MeshFilter), typeof(MeshRenderer));
                instance.transform.SetParent(parent, false);
                instance.GetComponent<MeshRenderer>().sharedMaterial = assets.RockMaterial;
                cellViews[key] = instance.GetComponent<MeshFilter>();
                Combine(map, key);
            }
        }

        /// <summary>Takes the stones (not the boulders) that a new building stands on off the map.</summary>
        public static void ClearStones(MapData map, System.Predicate<Rock> under)
        {
            var touched = new HashSet<int>();
            map.Rocks.RemoveAll(rock =>
            {
                if (rock.Boulder || !under(rock)) return false;
                touched.Add(Key(rock.Position));
                return true;
            });
            foreach (int key in touched) Combine(map, key);
        }

        /// <summary>Merges the rocks of one area into its mesh, which saves draw calls.</summary>
        static void Combine(MapData map, int key)
        {
            if (variants == null || !cellViews.TryGetValue(key, out MeshFilter view) || view == null) return;
            var list = new List<CombineInstance>();
            foreach (Rock rock in map.Rocks)
            {
                if (Key(rock.Position) != key) continue;
                list.Add(new CombineInstance
                {
                    mesh = variants[rock.Variant],
                    transform = Matrix4x4.TRS(rock.Position, rock.Rotation, Vector3.one * rock.Scale)
                });
            }
            Mesh old = view.sharedMesh;
            var mesh = new Mesh { name = $"Rocks {key}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(list.ToArray(), true, true);
            view.sharedMesh = mesh;
            if (old != null) Object.Destroy(old);
        }

        static int Key(Vector3 position) => Cell(position.z) * RockCellsPerSide + Cell(position.x);

        static int Cell(float coordinate) =>
            Mathf.Clamp((int)((coordinate + MapData.HalfPlaySize) / MapData.PlaySize * RockCellsPerSide), 0, RockCellsPerSide - 1);
    }
}
