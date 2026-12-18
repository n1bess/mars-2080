using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MarsGame
{
    /// <summary>Briefly flashing rings at the place of a move order.</summary>
    public sealed class MoveMarkers : MonoBehaviour
    {
        const float Duration = 0.55f;

        sealed class Marker
        {
            public Transform Transform;
            public MeshRenderer Renderer;
            public float Age;
            public float Size;
        }

        static readonly int ColorId = Shader.PropertyToID("_Color");

        readonly List<Marker> markers = new List<Marker>();
        MaterialPropertyBlock block;
        Material material;
        Color baseColor;
        Mesh ring;

        public void Initialize(Material markerMaterial)
        {
            material = markerMaterial;
            baseColor = markerMaterial.GetColor(ColorId);
            ring = ModelLibrary.Ring(0.8f);
            block = new MaterialPropertyBlock();
        }

        public void Show(Vector3 position, Vector3 normal, float size = 0.5f)
        {
            Marker marker = markers.Find(m => m.Age >= Duration) ?? Create();
            marker.Age = 0f;
            marker.Size = size;
            marker.Transform.SetPositionAndRotation(position + normal * 0.18f, Quaternion.FromToRotation(Vector3.up, normal));
        }

        Marker Create()
        {
            var child = new GameObject("Target marker", typeof(MeshFilter), typeof(MeshRenderer));
            child.transform.SetParent(transform, false);
            child.GetComponent<MeshFilter>().sharedMesh = ring;
            var renderer = child.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.enabled = false;
            var marker = new Marker { Transform = child.transform, Renderer = renderer };
            markers.Add(marker);
            return marker;
        }

        void Update()
        {
            foreach (Marker marker in markers)
            {
                if (marker.Age >= Duration) continue;
                marker.Age += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(marker.Age / Duration);
                marker.Transform.localScale = Vector3.one * Mathf.Lerp(marker.Size * 1.25f + 2f, marker.Size, 1f - (1f - t) * (1f - t));
                Color color = baseColor;
                color.a *= 1f - t * t;
                block.SetColor(ColorId, color);
                marker.Renderer.SetPropertyBlock(block);
                marker.Renderer.enabled = marker.Age < Duration;
            }
        }
    }
}
