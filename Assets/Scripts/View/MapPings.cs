using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MarsGame
{
    /// <summary>
    /// Map pings in a LAN match (stage 11): at the marked place a ring in the sender's colour stays for a few seconds
    /// while wider rings pulse out of it. The minimap draws the same pings.
    /// </summary>
    public sealed class MapPings : MonoBehaviour
    {
        public const float Seconds = 5f;
        const float Beat = 1f;
        const float Size = 3f;
        const float Reach = 11f;

        public sealed class Ping
        {
            public Vector3 Place;
            public Color Color;
            public float Age = Seconds;
            public Transform Core, Wave;
            public MeshRenderer CoreRenderer, WaveRenderer;
            public bool Active => Age < Seconds;
        }

        static readonly int ColorId = Shader.PropertyToID("_Color");

        readonly List<Ping> pings = new List<Ping>();
        MaterialPropertyBlock block;
        Material material;
        Mesh ring;
        MapData map;

        public IReadOnlyList<Ping> All => pings;

        public void Initialize(Material markerMaterial, MapData mapData)
        {
            material = markerMaterial;
            map = mapData;
            ring = ModelLibrary.Ring(0.78f);
            block = new MaterialPropertyBlock();
        }

        public void Show(Vector3 place, Color color)
        {
            Ping ping = pings.Find(p => !p.Active) ?? Create();
            ping.Place = place;
            ping.Color = color;
            ping.Age = 0f;
            Vector3 normal = map.NormalAt(place.x, place.z);
            Quaternion lying = Quaternion.FromToRotation(Vector3.up, normal);
            ping.Core.SetPositionAndRotation(place + normal * 0.25f, lying);
            ping.Wave.SetPositionAndRotation(place + normal * 0.22f, lying);
        }

        Ping Create()
        {
            var ping = new Ping();
            (ping.Core, ping.CoreRenderer) = Part("Ping");
            (ping.Wave, ping.WaveRenderer) = Part("Ping wave");
            pings.Add(ping);
            return ping;
        }

        (Transform, MeshRenderer) Part(string name)
        {
            var child = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            child.transform.SetParent(transform, false);
            child.GetComponent<MeshFilter>().sharedMesh = ring;
            var renderer = child.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.enabled = false;
            return (child.transform, renderer);
        }

        void Update()
        {
            foreach (Ping ping in pings)
            {
                if (!ping.Active)
                {
                    ping.CoreRenderer.enabled = ping.WaveRenderer.enabled = false;
                    continue;
                }
                // Real time, so a ping also shows while the match is paused
                ping.Age += Time.unscaledDeltaTime;
                float fade = Mathf.Clamp01((Seconds - ping.Age) / 0.6f);
                float beat = Mathf.Repeat(ping.Age, Beat) / Beat;
                ping.Core.localScale = Vector3.one * Size * (1f + 0.12f * Mathf.Sin(ping.Age * Mathf.PI * 4f));
                ping.Wave.localScale = Vector3.one * Mathf.Lerp(Size, Reach, beat);
                Paint(ping.CoreRenderer, ping.Color, 0.95f * fade);
                Paint(ping.WaveRenderer, ping.Color, (1f - beat) * 0.8f * fade);
                ping.CoreRenderer.enabled = ping.WaveRenderer.enabled = ping.Active;
            }
        }

        void Paint(MeshRenderer renderer, Color color, float alpha)
        {
            color.a = alpha;
            block.SetColor(ColorId, color);
            renderer.SetPropertyBlock(block);
        }
    }
}
