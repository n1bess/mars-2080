using UnityEngine;
using UnityEngine.Rendering;

namespace MarsGame
{
    /// <summary>Glowing ring under selected units, buildings and deposits.</summary>
    public static class SelectionRing
    {
        static Mesh thick, thin;

        public static GameObject Create(Transform parent, Material material, float radius)
        {
            // Large rings need a relatively narrower rim
            bool large = radius > 3.5f;
            if (thick == null) thick = ModelLibrary.Ring(0.86f);
            if (thin == null) thin = ModelLibrary.Ring(0.955f);

            var ring = new GameObject("Selection ring", typeof(MeshFilter), typeof(MeshRenderer));
            ring.transform.SetParent(parent, false);
            ring.transform.localPosition = Vector3.up * 0.15f;
            ring.transform.localScale = Vector3.one * radius;
            ring.GetComponent<MeshFilter>().sharedMesh = large ? thin : thick;
            var renderer = ring.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return ring;
        }
    }
}
