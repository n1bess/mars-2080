using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Light fog of war on the ground: land the player never saw lies darker under a thin sand veil, land seen before
    /// but not watched now is only slightly darker. Own units and buildings clear it within their sight. The shaders
    /// read the result as a texture (red: seen now, green: seen before), see MarsCommon.hlsl.
    /// </summary>
    public sealed class FogOfWarView : MonoBehaviour
    {
        const float MetresPerPixel = 2f;
        const float RefreshSeconds = 0.2f;
        const float SoftEdge = 5f;

        static readonly int TextureId = Shader.PropertyToID("_MarsFogOfWar");
        static readonly int RectId = Shader.PropertyToID("_MarsFogRect");
        static readonly int OnId = Shader.PropertyToID("_MarsFogOn");

        GameBootstrap game;
        Texture2D texture;
        Color32[] pixels;
        byte[] now;
        byte[] seen;
        int size;
        float origin;
        float refresh;

        public void Initialize(GameBootstrap owner)
        {
            game = owner;
            size = Mathf.CeilToInt(MapData.Cells / MetresPerPixel);
            origin = -MapData.HalfCells;
            pixels = new Color32[size * size];
            now = new byte[size * size];
            seen = new byte[size * size];
            texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                name = "Fog of war", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            Shader.SetGlobalTexture(TextureId, texture);
            Shader.SetGlobalVector(RectId, new Vector4(origin, origin, 1f / (size * MetresPerPixel), 1f / (size * MetresPerPixel)));
            Shader.SetGlobalFloat(OnId, 0f);
            Refresh();
        }

        void Update()
        {
            // A player who is out watches with the whole map open (stage 9)
            bool on = game.Match != null && game.Match.State == MatchState.Running && !game.Match.Watching;
            Shader.SetGlobalFloat(OnId, on ? 1f : 0f);
            if (!on) return;
            refresh -= Time.unscaledDeltaTime;
            if (refresh > 0f) return;
            refresh = RefreshSeconds;
            Refresh();
        }

        void Refresh()
        {
            System.Array.Clear(now, 0, now.Length);
            foreach (Unit unit in game.Units.Units)
            {
                // Allies share their view (stage 9)
                if (unit.Alive && Diplomacy.Allied(unit.Owner, game.Colony) && unit.Inside == null) Stamp(unit.Position, unit.Sight + unit.Type.Radius);
            }
            foreach (Building building in game.Buildings.All)
            {
                if (building != null && building.Alive && Diplomacy.Allied(building.Colony, game.Colony)) Stamp(building.Position, building.Sight + building.Type.OuterRadius);
            }
            for (int i = 0; i < pixels.Length; i++)
            {
                if (now[i] > seen[i]) seen[i] = now[i];
                pixels[i] = new Color32(now[i], seen[i], 0, 255);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        /// <summary>Clears a circle with a soft rim.</summary>
        void Stamp(Vector3 position, float radius)
        {
            float cx = (position.x - origin) / MetresPerPixel, cy = (position.z - origin) / MetresPerPixel;
            float reach = (radius + SoftEdge) / MetresPerPixel;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - reach)), x1 = Mathf.Min(size - 1, Mathf.CeilToInt(cx + reach));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - reach)), y1 = Mathf.Min(size - 1, Mathf.CeilToInt(cy + reach));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = (x + 0.5f - cx) * MetresPerPixel, dy = (y + 0.5f - cy) * MetresPerPixel;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float clear = Mathf.Clamp01((radius + SoftEdge - distance) / SoftEdge);
                    if (clear <= 0f) continue;
                    int index = y * size + x;
                    byte value = (byte)(clear * 255f);
                    if (value > now[index]) now[index] = value;
                }
            }
        }

        void OnDestroy()
        {
            Shader.SetGlobalFloat(OnId, 0f);
            if (texture != null) Destroy(texture);
        }
    }
}
