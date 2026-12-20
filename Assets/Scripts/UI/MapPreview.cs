using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>
    /// Bottom right on the settings screen (1.1): a sketch of the map the settings will build, in place of the minimap.
    /// Its size follows the map size and the starts sit where the generator will put them, in the seat colours; the
    /// map itself is built only when the match starts.
    /// </summary>
    public sealed class MapPreview
    {
        const int TextureSize = 128;

        static Texture2D ground;

        readonly VisualElement map;
        readonly Label caption;
        readonly List<VisualElement> dots = new List<VisualElement>();
        readonly int seed;

        public MapPreview(VisualElement parent, int mapSeed)
        {
            seed = mapSeed;
            VisualElement frame = Ui.Add(parent, "map-preview");
            frame.name = "map-preview";
            Ui.AddLabel(frame, "Map preview", "map-preview-title");
            VisualElement area = Ui.Add(frame, "map-preview-area");
            map = Ui.Add(area, "map-preview-map");
            map.name = "map-preview-map";
            map.style.backgroundImage = new StyleBackground(Ground());
            for (int i = 0; i < MatchSettings.MaxSeats; i++)
            {
                VisualElement dot = Ui.Add(map, "map-preview-start");
                dot.name = $"map-preview-start-{i}";
                dots.Add(dot);
            }
            caption = Ui.AddLabel(frame, "", "map-preview-caption");
            caption.name = "map-preview-caption";
        }

        /// <summary>Tests: the edge of the drawn map in pixels and the starts shown.</summary>
        public float DrawnSize { get; private set; }
        public int StartsShown { get; private set; }

        public void Refresh()
        {
            int[] seats = MatchSettings.ActiveSeats();
            bool huge = MatchSettings.Huge, corners = MatchSettings.FourCorners, large = MatchSettings.LargeMap || corners;
            int size = huge ? MapData.HugeSize : large ? MapData.LargeSize : MapData.SmallSize;
            // The edge grows with the map: small 110 px, large 145 px, huge 180 px
            DrawnSize = huge ? 180f : large ? 145f : 110f;
            map.style.width = DrawnSize;
            map.style.height = DrawnSize;

            Vector2[] starts = Starts(seats.Length, huge, corners, size / (float)MapData.SmallSize);
            StartsShown = 0;
            for (int i = 0; i < dots.Count; i++)
            {
                bool shown = i < seats.Length && i < starts.Length;
                Ui.Show(dots[i], shown);
                if (!shown) continue;
                StartsShown++;
                // Map metres to pixels: x to the right, z upwards, as the minimap shows it from the south
                float x = (starts[i].x / size + 0.5f) * DrawnSize;
                float y = (0.5f - starts[i].y / size) * DrawnSize;
                dots[i].style.left = x - 8f;
                dots[i].style.top = y - 8f;
                dots[i].style.backgroundColor = MatchSettings.SeatColors[seats[i]];
                dots[i].tooltip = MatchSettings.SeatName(seats[i]);
            }
            string name = huge ? "Huge" : large ? "Large" : "Small";
            caption.text = $"{name} map · {size} m · {seats.Length} players";
        }

        /// <summary>
        /// The starts as MapGenerator places them: the first random number of the seed decides the mirroring, the rest
        /// follows from the number of players. Same numbers, without building anything.
        /// </summary>
        Vector2[] Starts(int players, bool huge, bool corners, float scale)
        {
            bool mirrored = new System.Random(seed).Next(2) == 0;
            float distance = 82f * scale;
            var first = new Vector2(-distance, mirrored ? distance : -distance);
            if (!huge)
            {
                Vector2 turned = new Vector2(-first.y, first.x);
                return corners ? new[] { first, -first, turned, -turned } : new[] { first, -first };
            }
            float radius = 96f * scale;
            float step = (mirrored ? 1f : -1f) * Mathf.PI / 4f;
            var starts = new Vector2[players];
            for (int k = 0; k < players; k++)
            {
                float angle = Mathf.PI * 1.25f + (Mathf.RoundToInt(k * 8f / players) % 8) * step;
                starts[k] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }
            return starts;
        }

        /// <summary>Rusty ground with darker patches; drawn once and kept for every preview.</summary>
        static Texture2D Ground()
        {
            if (ground != null) return ground;
            ground = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Map preview" };
            var light = new Color(0.78f, 0.45f, 0.27f);
            var dark = new Color(0.45f, 0.22f, 0.13f);
            var pixels = new Color[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    float u = x / (float)TextureSize, v = y / (float)TextureSize;
                    float noise = Mathf.PerlinNoise(u * 5f + 11.3f, v * 5f + 4.7f) * 0.7f + Mathf.PerlinNoise(u * 14f + 2.1f, v * 14f + 9.4f) * 0.3f;
                    // A little darker towards the edge, where the canyon walls rise
                    float edge = Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f)) * 2f;
                    float shade = Mathf.Clamp01(noise * 1.2f - 0.1f) * (1f - Mathf.SmoothStep(0.8f, 1f, edge) * 0.6f);
                    pixels[y * TextureSize + x] = Color.Lerp(dark, light, shade);
                }
            }
            ground.SetPixels(pixels);
            ground.Apply();
            return ground;
        }
    }
}
