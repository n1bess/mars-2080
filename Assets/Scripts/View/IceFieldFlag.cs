using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Survey flag at the edge of an ice field: pale while nobody holds it, in the holder's colour while held,
    /// blinking between both colours while contested. The cloth flutters in the thin wind.
    /// </summary>
    public sealed class IceFieldFlag : MonoBehaviour
    {
        const float PoleHeight = 3.4f;
        static readonly Color Neutral = new Color(0.86f, 0.84f, 0.8f);
        static readonly Color Contested = new Color(1f, 0.62f, 0.12f);

        IceField field;
        Mesh cloth;
        Color[] colors;
        Transform clothTransform;
        Color shown = Color.clear;
        float phase;

        public static IceFieldFlag Create(IceField field, GameAssets assets, Transform parent)
        {
            var root = new GameObject("Ice field flag");
            root.transform.SetParent(parent, false);
            Vector3 edge = field.Position + new Vector3(0.62f, 0f, -0.78f) * (ResourceNode.Radius + 1.6f);
            root.transform.position = edge;
            var flag = root.AddComponent<IceFieldFlag>();
            flag.Build(field, assets);
            return flag;
        }

        void Build(IceField iceField, GameAssets assets)
        {
            field = iceField;
            phase = Random.value * 10f;

            var pole = new MeshBuilder();
            var metal = new Surface(new Color(0.55f, 0.56f, 0.58f), 0.6f, 0.7f, 0f, 0.5f);
            var dark = new Surface(new Color(0.16f, 0.17f, 0.19f), 0.4f, 0.3f);
            pole.Cylinder(new Vector3(0f, -0.3f, 0f), new Vector3(0f, PoleHeight, 0f), 0.06f, 0.045f, 8, metal);
            pole.Cylinder(new Vector3(0f, -0.1f, 0f), new Vector3(0f, 0.25f, 0f), 0.32f, 0.22f, 10, dark);
            pole.Sphere(new Vector3(0f, PoleHeight + 0.06f, 0f), Vector3.one * 0.09f, 8, 6, new Surface(new Color(1f, 0.85f, 0.5f), 0.8f, 0f, 2.5f, 0f));
            AddMesh("Pole", pole.ToMesh("Ice field pole"), assets.ModelMaterial, transform);

            var flag = new MeshBuilder();
            var white = new Surface(Color.white, 0.2f, 0f, 0.35f, 0.3f);
            const int columns = 6;
            for (int i = 0; i < columns; i++)
            {
                float a = i / (float)columns, b = (i + 1) / (float)columns;
                float wa = Mathf.Sin(a * 4f) * 0.08f * a, wb = Mathf.Sin(b * 4f) * 0.08f * b;
                var p0 = new Vector3(a * 1.3f, 0f, wa);
                var p1 = new Vector3(b * 1.3f, 0f, wb);
                var up = new Vector3(0f, 0.85f, 0f);
                flag.Quad(p0, p1, p1 + up, p0 + up, Vector3.back, white);
                flag.Quad(p1, p0, p0 + up, p1 + up, Vector3.forward, white);
            }
            var holder = new GameObject("Cloth").transform;
            holder.SetParent(transform, false);
            holder.localPosition = new Vector3(0f, PoleHeight - 0.95f, 0f);
            clothTransform = holder;
            cloth = flag.ToMesh("Ice field flag");
            colors = cloth.colors;
            AddMesh("Flag", cloth, assets.ModelMaterial, holder);
            Paint(Neutral);
        }

        static void AddMesh(string name, Mesh mesh, Material material, Transform parent)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        void Paint(Color color)
        {
            if (color == shown) return;
            shown = color;
            for (int i = 0; i < colors.Length; i++) colors[i] = new Color(color.r, color.g, color.b, colors[i].a);
            cloth.colors = colors;
        }

        void Update()
        {
            float t = Time.time + phase;
            clothTransform.localRotation = Quaternion.Euler(0f, 205f + Mathf.Sin(t * 0.9f) * 14f + Mathf.Sin(t * 2.3f) * 4f, Mathf.Sin(t * 1.7f) * 2f);
            // Contested: a steady amber flag instead of blinking between the two colours
            Paint(field.Contested ? Contested : field.Holder != null ? field.Holder.Color : Neutral);
        }
    }
}
